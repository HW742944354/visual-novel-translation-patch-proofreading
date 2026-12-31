using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

public class OfflineBatchItem {
 public string Text;
 public string Error;
 public bool Sanitized;
}

static class Offline {
 static readonly SemaphoreSlim gate=new SemaphoreSlim(1);
 static readonly object stateLock=new object();
 static readonly List<Task> pendingCleanups=new List<Task>();
 static readonly List<Process> cleaningProcs=new List<Process>();
 static readonly string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"VNTranslate\mt");
 static Process worker;
 static bool busyRun,releasePending;
 static bool HasBadGlyph(string s){
  if(String.IsNullOrEmpty(s))return true;
  foreach(char ch in s){if((ch>='\ue000'&&ch<='\uf8ff')||ch=='\ufffd')return true;}
  return false;
 }
 public static bool RuntimeInstalled {
  get{return File.Exists(Path.Combine(root,@"runtime\Scripts\python.exe"));}
 }
 public static bool ModelInstalled(string folder){
  return File.Exists(Path.Combine(root,folder,"sentencepiece.model"))&&Directory.Exists(Path.Combine(root,folder,"model"));
 }
 public static bool RouteInstalled(string route){
  if(!RuntimeInstalled)return false;
  var req=Lang.RequiredArgosFolders(route);
  if(req.Length==0)return false;
  foreach(var f in req)if(!ModelInstalled(f))return false;
  return true;
 }
 public static string CheckRouteReady(int srcLang,int dstLang){
  if(!RuntimeInstalled)return "离线运行环境未安装，请先到「翻译设置 → 可选组件管理」安装 Argos 离线包。";
  srcLang=Lang.ClampSrc(srcLang);dstLang=Lang.ClampDst(dstLang);
  string sc=Lang.SrcCode(srcLang),dc=Lang.DstCode(dstLang);
  if(sc==dc)return "";
  if(sc=="auto"){
   if(dc=="zh"){
    if(!ModelInstalled("translate-en_zh-1_9"))return "缺少离线英中模型包（translate-en_zh-1_9），请先在「翻译设置」点击「安装英中包」。";
    return "";
   }
   if(dc=="en"){
    if(!ModelInstalled("ja_en")&&!ModelInstalled("translate-zh_en-1_9"))return "自动检测→英语需至少安装日→英（ja_en）或中→英（translate-zh_en-1_9）模型包。";
    return "";
   }
   if(dc=="ja"){
    if(!ModelInstalled("en_ja"))return "自动检测→日语缺少中转包（en_ja），请先点击「安装中英/中日反向包」。";
    return "";
   }
   return "离线 Argos 暂不支持自动检测→"+Lang.DstName(dstLang)+"，请切换在线 API 或在线翻译引擎。";
  }
  if(!Lang.IsSupportedArgosRoute(srcLang,dstLang))return "离线 Argos 暂不支持 "+Lang.PairLabel(srcLang,dstLang)+"，请切换为在线 API 或 Google/MyMemory。";
  string r=Lang.PairKey(srcLang,dstLang);
  var req=Lang.RequiredArgosFolders(r);
  var missing=new List<string>();
  foreach(var f in req)if(!ModelInstalled(f))missing.Add(f);
  if(missing.Count>0){
   string hint=missing.Contains("ja_en")?"安装日中包（含英中）":(missing.Contains("translate-zh_en-1_9")||missing.Contains("en_ja"))?"安装中英/中日反向包":"安装英中包";
   return "缺少离线模型包（"+String.Join(" + ",missing)+"），请到「翻译设置 → 可选组件管理」点击「"+hint+"」。";
  }
  return "";
 }
 static void KillTree(int pid){
  if(pid<=0)return;
  try{
   using(var tk=Process.Start(new ProcessStartInfo("taskkill","/PID "+pid+" /T /F"){CreateNoWindow=true,UseShellExecute=false})){
    if(tk!=null)tk.WaitForExit(2000);
   }
  }catch{}
 }
 static void TerminateProcess(Process p,bool forceFirst){
  if(p==null)return;
  int pid=0;try{pid=p.Id;}catch{}
  if(forceFirst){
   // Kill tree BEFORE touching potentially blocked stdin pipe
   KillTree(pid);
   try{if(!p.HasExited)p.Kill();}catch{}
   try{p.WaitForExit(500);}catch{}
   try{p.StandardInput.Close();}catch{}
   try{p.Dispose();}catch{}
   return;
  }
  var closeTask=Task.Run(()=>{try{p.StandardInput.Close();}catch{}});
  closeTask.Wait(400);
  bool exited=false;
  try{exited=p.WaitForExit(500);}catch{}
  if(!exited){
   KillTree(pid);
   try{if(!p.HasExited)p.Kill();}catch{}
   try{p.WaitForExit(500);}catch{}
  }
  try{p.Dispose();}catch{}
 }
 static void Stop(){Stop(false);}
 static void Stop(bool forceFirst){
  var p=Interlocked.Exchange(ref worker,null);
  TerminateProcess(p,forceFirst);
 }
 static Task ScheduleCleanupLocked(Process p){
  if(p==null)return null;
  cleaningProcs.Add(p);
  Task t=null;
  t=new Task(()=>{
   try{TerminateProcess(p,true);}
   finally{lock(stateLock){cleaningProcs.Remove(p);pendingCleanups.Remove(t);}}
  });
  pendingCleanups.Add(t);
  return t;
 }
 public static void ReleaseIdle(){
  Task t=null;
  lock(stateLock){
   if(busyRun){releasePending=true;return;}
   releasePending=false;
   t=ScheduleCleanupLocked(Interlocked.Exchange(ref worker,null));
  }
  if(t!=null)t.Start();
 }
 static Offline(){
  AppDomain.CurrentDomain.ProcessExit+=delegate{
   Stop(true);
   Task[] tasks;Process[] procs;
   lock(stateLock){tasks=pendingCleanups.ToArray();procs=cleaningProcs.ToArray();}
   bool allDone=true;
   if(tasks.Length>0){try{allDone=Task.WaitAll(tasks,2500);}catch{allDone=false;}}
   if(!allDone){foreach(var pr in procs){try{TerminateProcess(pr,true);}catch{}}}
  };
 }
 // Parallel chapter builds must never truncate another process's running worker.
 internal static string PublishWorker(string resource="mt_worker.py"){
  Directory.CreateDirectory(root);
  var assembly=typeof(Offline).Assembly;
  var name=Path.GetFileNameWithoutExtension(resource)+"_"+assembly.ManifestModule.ModuleVersionId.ToString("N")+Path.GetExtension(resource);
  var path=Path.Combine(root,name);
  PatchWorkbench.RejectReparseChain(path);
  var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  byte[] bytes;
  using(var s=assembly.GetManifestResourceStream(resource))
  using(var data=new MemoryStream()){s.CopyTo(data);bytes=data.ToArray();}
  try{
   if(!File.Exists(path)){
    File.WriteAllBytes(tmp,bytes);
    try{File.Move(tmp,path);}catch(IOException){if(!File.Exists(path))throw;}
   }
   if(new FileInfo(path).Length!=bytes.Length||!System.Linq.Enumerable.SequenceEqual(bytes,File.ReadAllBytes(path)))
    throw new IOException("离线工作脚本校验失败。");
   return name;
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static string Extract(string name){
  return Path.Combine(root,PublishWorker(name));
 }
 static string FriendlyError(string code){
  if(String.IsNullOrEmpty(code))return "离线翻译失败，请检查语言包。";
  if(code=="MISSING_DEPS"||code.StartsWith("MISSING_DEPS:"))return "离线依赖缺失或无法初始化（ctranslate2 / sentencepiece），请在翻译设置重新安装离线翻译包。";
  if(code.StartsWith("MISSING_MODEL:"))return "缺少离线模型目录（"+code.Substring(14)+"），请在翻译设置安装对应离线语言包（英中 / 日中 / 中英日反向）。";
  if(code.StartsWith("CORRUPT_MODEL:"))return "离线模型已损坏或无法加载（"+code.Substring(14)+"），请删除对应模型目录后重新安装。";
  if(code.StartsWith("BAD_ROUTE:"))return "离线 Argos 暂不支持该语言方向（"+code.Substring(10)+"），请切换为在线 API 或在线翻译引擎。";
  if(code=="INPUT_TOO_LONG")return "原文（或转译中间句）过长（超过 400 分词），请分句后重试。";
  if(code=="INVALID_OUTPUT")return "离线模型输出异常（含未知词、私用区乱码或被截断），建议缩短原文或改用在线模型复核。";
  if(code=="EMPTY_INPUT")return "原文不能为空。";
  if(code=="BAD_REQUEST")return "离线翻译请求格式无效。";
  return "离线翻译运行异常（"+code+"），请重试或重新安装离线组件。";
 }
 static async Task<string> WriteAndReadAsync(Process p,string data){
  await p.StandardInput.WriteLineAsync(data).ConfigureAwait(false);
  await p.StandardInput.FlushAsync().ConfigureAwait(false);
  return await p.StandardOutput.ReadLineAsync().ConfigureAwait(false);
 }
 public static void Install(bool japanese){
  Install(japanese?"-Japanese":"");
 }
 public static void Install(string flags){
  Process.Start(new ProcessStartInfo("powershell.exe","-NoProfile -ExecutionPolicy RemoteSigned -NoExit -File \""+Extract("install-mt.ps1")+"\""+(String.IsNullOrEmpty(flags)?"":" "+flags)){WorkingDirectory=root});
 }
 public static Task<string> Run(int mode,string text,CancellationToken ct){
  if(mode!=3&&mode!=4)throw new ArgumentOutOfRangeException("mode","不支持的离线翻译模式。");
  return RunRoute(mode==4?"ja-zh":"en-zh",text,ct);
 }
 public static async Task<string> RunRoute(string route,string text,CancellationToken ct){
  if(String.IsNullOrWhiteSpace(route))throw new ArgumentOutOfRangeException("route","不支持的离线语言方向。");
  if(String.IsNullOrWhiteSpace(text))throw new ArgumentException("原文不能为空。");
  string r=route.Trim().ToLowerInvariant();
  if(r=="en-en"||r=="ja-ja"||r=="zh-zh"||r=="zt-zt")return text;
  if(Lang.RequiredArgosFolders(r).Length==0)throw new ArgumentOutOfRangeException("route",FriendlyError("BAD_ROUTE:"+r));
  return await Exchange(new object[]{r,text},60000,ct,parsed=>{
   var result=parsed as string;
   if(HasBadGlyph(result)||String.IsNullOrWhiteSpace(result))throw new Exception(FriendlyError("INVALID_OUTPUT"));
   return result;
  }).ConfigureAwait(false);
 }
 public static Task<OfflineBatchItem[]> RunBatchRoute(string route,IList<string> texts,CancellationToken ct){
  return RunBatchCore(route,texts,ct,false);
 }
 public static Task<OfflineBatchItem[]> RunBatchWithStats(string route,IList<string> texts,CancellationToken ct){
  return RunBatchCore(route,texts,ct,true);
 }
 static async Task<OfflineBatchItem[]> RunBatchCore(string route,IList<string> texts,CancellationToken ct,bool stats){
  if(texts==null)throw new ArgumentNullException("texts");
  string r=(route??"").Trim().ToLowerInvariant();
  bool same=r=="en-en"||r=="ja-ja"||r=="zh-zh"||r=="zt-zt";
  if(!same&&(r=="auto-zh"||Lang.RequiredArgosFolders(r).Length==0))throw new ArgumentOutOfRangeException("route",FriendlyError("BAD_ROUTE:"+r));
  var results=new OfflineBatchItem[texts.Count];
  ct.ThrowIfCancellationRequested();
  for(int start=0;start<results.Length;start+=128){
   ct.ThrowIfCancellationRequested();
   var chunk=new List<string>();
   var indices=new List<int>();
   for(int i=start;i<Math.Min(start+128,results.Length);i++){
    string s=texts[i];
    if(same||String.IsNullOrWhiteSpace(s)){results[i]=new OfflineBatchItem{Text=s??""};continue;}
    indices.Add(i);chunk.Add(s);
   }
   if(chunk.Count==0)continue;
   await Exchange(new object[]{stats?"batch_stats":"batch",r,chunk},180000,ct,parsed=>{
    var items=parsed as object[];
    if(items==null||items.Length!=chunk.Count)throw new IOException(FriendlyError("BAD_REQUEST"));
    for(int j=0;j<items.Length;j++){
     var error=items[j] as Dictionary<string,object>;
     string value=items[j] as string;
     bool sanitized=false;
     if(stats && error!=null && error.ContainsKey("text")){
      value=error["text"] as string;
      sanitized=Object.Equals(error["sanitized"],true);
     }
     if(error!=null&&error.ContainsKey("error"))results[indices[j]]=new OfflineBatchItem{Error=Convert.ToString(error["error"])};
     else if(String.IsNullOrWhiteSpace(value)||HasBadGlyph(value))results[indices[j]]=new OfflineBatchItem{Error="INVALID_OUTPUT"};
     else results[indices[j]]=new OfflineBatchItem{Text=value,Sanitized=sanitized};
    }
    return true;
   }).ConfigureAwait(false);
  }
  return results;
 }
 static async Task<T> Exchange<T>(object[] request,int timeout,CancellationToken ct,Func<object,T> parse){
  await gate.WaitAsync(ct).ConfigureAwait(false);
  lock(stateLock){busyRun=true;releasePending=false;}
  try{
   var json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
   if(worker==null||worker.HasExited){
    Stop(true);
    var exe=Path.Combine(root,@"runtime\Scripts\python.exe");
    if(!File.Exists(exe))throw new Exception("请先在翻译设置安装离线翻译包。");
    string script=PublishWorker();
    worker=Process.Start(new ProcessStartInfo(exe,"-I -X utf8 -u "+script){WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,StandardOutputEncoding=new System.Text.UTF8Encoding(false)});
    if(worker==null)throw new IOException("无法启动离线翻译进程。");
   }
   var data=Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(json.Serialize(request)));
   using(var linked=CancellationTokenSource.CreateLinkedTokenSource(ct)){
    linked.CancelAfter(timeout);
    var ioTask=WriteAndReadAsync(worker,data);
    var waitTask=Task.Delay(Timeout.Infinite,linked.Token);
    if(await Task.WhenAny(ioTask,waitTask).ConfigureAwait(false)!=ioTask){
     Stop(true);
     if(ct.IsCancellationRequested)throw new OperationCanceledException(ct);
     throw new TimeoutException("离线翻译超时（已重置引擎）。");
    }
    string line=await ioTask.ConfigureAwait(false);
    if(line==null)throw new Exception("离线翻译进程意外退出，请检查依赖或模型。");
    object parsed=json.DeserializeObject(line);
    var errMap=parsed as Dictionary<string,object>;
    if(errMap!=null&&errMap.ContainsKey("error")){
     string code=Convert.ToString(errMap["error"]);
     if(code.StartsWith("MISSING_DEPS"))Stop(true);
     throw new Exception(FriendlyError(code));
    }
    return parse(parsed);
   }
  }catch{Stop(true);throw;}finally{
   Task t=null;
   lock(stateLock){
    busyRun=false;
    if(releasePending){releasePending=false;t=ScheduleCleanupLocked(Interlocked.Exchange(ref worker,null));}
   }
   try{if(t!=null)t.Start();}finally{gate.Release();}
  }
 }
}
