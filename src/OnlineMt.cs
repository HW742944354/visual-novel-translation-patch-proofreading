using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

static class OnlineMt {
 public static readonly string[] SubEngines={"google","mymemory","pons","linguee","libre"};
 public static readonly string[] SubEngineNames={"Google（deep-translator）","MyMemory（deep-translator）","PONS（词汇/短句）","Linguee（词汇/短句）","LibreTranslate（deep-translator）"};
 static readonly string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"VNTranslate\mt");
 static readonly HttpClient http=CreateHttp();
 static readonly SemaphoreSlim gate=new SemaphoreSlim(1);
 static readonly object stateLock=new object();
 static readonly List<Task> pendingCleanups=new List<Task>();
 static readonly List<Process> cleaningProcs=new List<Process>();
 static Process worker;
 static bool busyRun,releasePending,exiting;

 static HttpClient CreateHttp(){
  var c=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(60)};
  c.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");
  return c;
 }
 public static string SubEngineId(int idx){
  return idx>=0&&idx<SubEngines.Length?SubEngines[idx]:SubEngines[0];
 }
 public static bool PyInstalled {
  get{return File.Exists(Path.Combine(root,@"online_runtime\Scripts\python.exe"));}
 }
 public static string Extract(string name){
  Directory.CreateDirectory(root);
  string path=Path.Combine(root,name);
  using(var s=typeof(OnlineMt).Assembly.GetManifestResourceStream(name))
  using(var f=File.Create(path))s.CopyTo(f);
  return path;
 }
 public static void Install(){
  Process.Start(new ProcessStartInfo("powershell.exe","-NoProfile -ExecutionPolicy Bypass -NoExit -File \""+Extract("install-online-mt.ps1")+"\""){WorkingDirectory=root});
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
 static OnlineMt(){
  AppDomain.CurrentDomain.ProcessExit+=delegate{
   Task[] tasks;Process[] procs;Process cur;
   lock(stateLock){
    exiting=true;
    cur=Interlocked.Exchange(ref worker,null);
    tasks=pendingCleanups.ToArray();procs=cleaningProcs.ToArray();
   }
   TerminateProcess(cur,true);
   bool allDone=true;
   if(tasks.Length>0){try{allDone=Task.WaitAll(tasks,2500);}catch{allDone=false;}}
   if(!allDone){foreach(var pr in procs){try{TerminateProcess(pr,true);}catch{}}}
  };
 }
 static string UnprotectKey(Profile config){
  if(String.IsNullOrEmpty(config.Secret))return "";
  return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(config.Secret),Encoding.UTF8.GetBytes(config.Url??""),DataProtectionScope.CurrentUser));
 }
 static string FriendlyPyError(string code){
  if(String.IsNullOrEmpty(code))return "Python 在线翻译扩展返回空响应。";
  if(code.StartsWith("MISSING_DEPS"))return "未检测到 deep-translator 依赖，请在翻译设置点击「安装在线翻译扩展」。";
  if(code.StartsWith("RATE_LIMITED:"))return "Python 子引擎（"+code.Substring(13)+"）触发网站限流（429），建议改用内置「Google 翻译（gtx）」、「MyMemory」或离线 Argos。";
  if(code.StartsWith("NEED_API_KEY:"))return "当前在线引擎（"+code.Substring(13)+"）需要 API Key，请填入密钥或改用本地自建 LibreTranslate（http://127.0.0.1:5000）。";
  if(code.StartsWith("ENGINE_UNAVAILABLE:"))return "第三方库中 "+code.Substring(19)+" 网页结构已改版暂不可用，请改选 MyMemory、内置 Google gtx 或离线 Argos。";
  if(code=="LANG_UNSUPPORTED")return "当前子引擎不支持此语言方向（或不支持自动检测），请改用 MyMemory / Google 或明确源语言。";
  if(code=="BAD_ENGINE")return "不支持的在线翻译子引擎。";
  if(code=="EMPTY_INPUT")return "原文不能为空。";
  if(code=="EMPTY_OUTPUT")return "在线翻译引擎返回空译文。";
  return "Python 在线翻译引擎异常（"+code+"），请检查网络或切换引擎。";
 }
 static void ValidateEndpoint(string url){
  Uri address;
  if(!Uri.TryCreate(url,UriKind.Absolute,out address)||address.UserInfo!=""||address.Query!=""||address.Fragment!=""||
    (address.Scheme!="https"&&!(address.Scheme=="http"&&address.IsLoopback)))
    throw new Exception("请填写 HTTPS 服务根地址，HTTP 仅限本机。");
 }
 static async Task<string> WriteAndReadAsync(Process p,string data){
  await p.StandardInput.WriteLineAsync(data).ConfigureAwait(false);
  await p.StandardInput.FlushAsync().ConfigureAwait(false);
  return await p.StandardOutput.ReadLineAsync().ConfigureAwait(false);
 }
 static async Task<string> RunPython(string subEngine,string srcCode,string dstCode,string text,string url,string key,int timeoutSec,CancellationToken ct){
  if(App.IsOfflineMode)throw new OperationCanceledException("已切换至离线模式，已拦截在线翻译请求。");
  if(!PyInstalled)throw new Exception("尚未安装 Python 在线翻译扩展，请在翻译设置点击「安装在线翻译扩展」。");
  await gate.WaitAsync(ct).ConfigureAwait(false);
  try{
   lock(stateLock){
    if(exiting)throw new OperationCanceledException("程序正在退出，已取消在线翻译请求。");
    if(App.IsOfflineMode)throw new OperationCanceledException("已切换至离线模式，已拦截在线翻译请求。");
    ct.ThrowIfCancellationRequested();
    busyRun=true;releasePending=false;
   }
   var json=new JavaScriptSerializer();
   Process curWorker;
   lock(stateLock){
    if(exiting)throw new OperationCanceledException("程序正在退出，已取消在线翻译请求。");
    if(App.IsOfflineMode)throw new OperationCanceledException("已切换至离线模式，已拦截在线翻译请求。");
    ct.ThrowIfCancellationRequested();
    curWorker=worker;
   }
   if(curWorker==null||curWorker.HasExited){
    Stop(true);
    var exe=Path.Combine(root,@"online_runtime\Scripts\python.exe");
    Extract("online_mt_worker.py");
    var started=Process.Start(new ProcessStartInfo(exe,"-I -X utf8 -u online_mt_worker.py"){WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,StandardOutputEncoding=new UTF8Encoding(false)});
    if(started==null)throw new IOException("无法启动 Python 在线翻译进程。");
    bool abort=false;
    lock(stateLock){
     if(exiting||App.IsOfflineMode||ct.IsCancellationRequested){abort=true;cleaningProcs.Add(started);}
     else{worker=started;curWorker=started;}
    }
    if(abort){
     try{TerminateProcess(started,true);}finally{lock(stateLock){cleaningProcs.Remove(started);}}
     throw new OperationCanceledException("已切换模式或取消请求，已中止在线翻译进程。");
    }
   }
   string payload=json.Serialize(new {
    engine=subEngine,
    src=Lang.DeepTranslatorCode(srcCode),
    dst=Lang.DeepTranslatorCode(dstCode),
    text=text,
    url=url??"",
    key=key??""
   });
   string data=Convert.ToBase64String(Encoding.UTF8.GetBytes(payload));
   using(var linked=CancellationTokenSource.CreateLinkedTokenSource(ct)){
    linked.CancelAfter(Math.Max(5,Math.Min(180,timeoutSec))*1000);
    lock(stateLock){
     if(exiting||App.IsOfflineMode||ct.IsCancellationRequested||curWorker!=worker)throw new OperationCanceledException("已切换至离线模式或已取消请求，已拦截写入。");
    }
    var ioTask=WriteAndReadAsync(curWorker,data);
    var waitTask=Task.Delay(Timeout.Infinite,linked.Token);
    if(await Task.WhenAny(ioTask,waitTask).ConfigureAwait(false)!=ioTask){
     Stop(true);
     if(ct.IsCancellationRequested)throw new OperationCanceledException(ct);
     throw new TimeoutException("在线翻译扩展超时（已重置进程）。");
    }
    string line=await ioTask.ConfigureAwait(false);
    if(line==null)throw new Exception("Python 在线翻译进程意外退出。");
    object parsed=json.DeserializeObject(line);
    var errMap=parsed as Dictionary<string,object>;
    if(errMap!=null&&errMap.ContainsKey("error")){
     string code=Convert.ToString(errMap["error"]);
     if(code.StartsWith("MISSING_DEPS"))Stop(true);
     throw new Exception(FriendlyPyError(code));
    }
    var result=parsed as string;
    if(String.IsNullOrWhiteSpace(result))throw new Exception(FriendlyPyError("EMPTY_OUTPUT"));
    return result;
   }
  }catch{Stop(true);throw;}finally{
   Task t=null;
   lock(stateLock){
    busyRun=false;
    if(releasePending){releasePending=false;t=ScheduleCleanupLocked(Interlocked.Exchange(ref worker,null));}
   }
   if(t!=null)t.Start();
   gate.Release();
  }
 }
 public static async Task<string> Translate(Profile config,string text,int srcLang,int dstLang,int subEngine,int timeoutSec,CancellationToken ct){
  if(App.IsOfflineMode)throw new OperationCanceledException("已切换至离线模式，已拦截在线翻译请求。");
  if(String.IsNullOrWhiteSpace(text))throw new ArgumentException("原文不能为空。");
  App.EnsureTls();
  int ms=Math.Max(5,Math.Min(180,timeoutSec))*1000;
  string srcCode=Lang.ResolveSrcCode(srcLang,text);
  string dstCode=Lang.DstCode(dstLang);
  if(srcCode==dstCode)return text;
  using(var linked=CancellationTokenSource.CreateLinkedTokenSource(ct)){
   linked.CancelAfter(ms);
   var token=linked.Token;
   var json=new JavaScriptSerializer();
   if(config.Protocol==5){
    // Google gtx
    string sl=srcLang==0?"auto":Lang.GoogleCode(srcCode);
    string tl=Lang.GoogleCode(dstCode);
    string url="https://translate.googleapis.com/translate_a/single?client=gtx&sl="+Uri.EscapeDataString(sl)+"&tl="+Uri.EscapeDataString(tl)+"&dt=t&q="+Uri.EscapeDataString(text);
    using(var resp=await http.GetAsync(url,token)){
     int code=(int)resp.StatusCode;
     if(!resp.IsSuccessStatusCode)throw new Exception("Google 翻译 HTTP "+code+(code==429?"（当前网络限流，可切换 MyMemory / DeepL / 离线 Argos / 在线 API）":" · 请检查网络或代理设置"));
     string body=await resp.Content.ReadAsStringAsync();
     string outText=FastMt.ParseGoogle(body);
     if(String.IsNullOrWhiteSpace(outText))throw new Exception("Google 翻译未返回有效文本。");
     return outText;
    }
   }
   if(config.Protocol==6){
    // MyMemory
    string sl=Lang.MyMemoryCode(srcCode);
    string tl=Lang.MyMemoryCode(dstCode);
    string url="https://api.mymemory.translated.net/get?q="+Uri.EscapeDataString(text)+"&langpair="+Uri.EscapeDataString(sl+"|"+tl);
    using(var resp=await http.GetAsync(url,token)){
     int code=(int)resp.StatusCode;
     if(!resp.IsSuccessStatusCode)throw new Exception("MyMemory HTTP "+code+(code==429?"（免费额度暂限流，可切换其他引擎或稍后重试）":" · 请检查网络或语言方向"));
     string body=await resp.Content.ReadAsStringAsync();
     string outText=FastMt.ParseMyMemory(body);
     if(String.IsNullOrWhiteSpace(outText))throw new Exception("MyMemory 翻译未返回有效文本。");
     return outText;
    }
   }
   if(config.Protocol==7){
    // DeepL API
    string key=UnprotectKey(config);
    if(String.IsNullOrWhiteSpace(key))throw new Exception("请在服务与密钥区填写 DeepL API Auth Key。");
    string baseUrl=String.IsNullOrWhiteSpace(config.Url)?(key.EndsWith(":fx")?"https://api-free.deepl.com":"https://api.deepl.com"):config.Url.TrimEnd('/');
    ValidateEndpoint(baseUrl);
    string endpoint=baseUrl.EndsWith("/v2",StringComparison.OrdinalIgnoreCase)?baseUrl+"/translate":baseUrl+"/v2/translate";
    var payload=new Dictionary<string,object>();
    payload["text"]=new[]{text};
    payload["target_lang"]=Lang.DeepLCode(dstCode,false);
    if(srcLang!=0)payload["source_lang"]=Lang.DeepLCode(srcCode,true);
    using(var req=new HttpRequestMessage(HttpMethod.Post,endpoint)){
     req.Headers.Authorization=new AuthenticationHeaderValue("DeepL-Auth-Key",key);
     req.Content=new StringContent(json.Serialize(payload),Encoding.UTF8,"application/json");
     using(var resp=await http.SendAsync(req,token)){
      int code=(int)resp.StatusCode;
      if(!resp.IsSuccessStatusCode)throw new Exception("DeepL HTTP "+code+" · "+(code==403?"请检查 Auth Key":code==456?"本月额度已耗尽":"请检查端点或语言方向"));
      string body=await resp.Content.ReadAsStringAsync();
      var root=json.Deserialize<Dictionary<string,object>>(body);
      if(root!=null&&root.ContainsKey("translations")){
       var list=root["translations"] as System.Collections.ArrayList;
       if(list!=null&&list.Count>0){
        var first=list[0] as Dictionary<string,object>;
        if(first!=null&&first.ContainsKey("text")&&first["text"]!=null)return first["text"].ToString().Trim();
       }
      }
      throw new Exception("DeepL 未返回有效译文。");
     }
    }
   }
   if(config.Protocol==8){
    // LibreTranslate
    string baseUrl=String.IsNullOrWhiteSpace(config.Url)?"http://127.0.0.1:5000":config.Url.TrimEnd('/');
    ValidateEndpoint(baseUrl);
    string endpoint=baseUrl.EndsWith("/translate",StringComparison.OrdinalIgnoreCase)?baseUrl:baseUrl+"/translate";
    string key=UnprotectKey(config);
    var payload=new Dictionary<string,object>();
    payload["q"]=text;
    payload["source"]=srcLang==0?"auto":Lang.LibreCode(srcCode);
    payload["target"]=Lang.LibreCode(dstCode);
    payload["format"]="text";
    if(!String.IsNullOrWhiteSpace(key))payload["api_key"]=key;
    using(var req=new HttpRequestMessage(HttpMethod.Post,endpoint)){
     req.Content=new StringContent(json.Serialize(payload),Encoding.UTF8,"application/json");
     using(var resp=await http.SendAsync(req,token)){
      int code=(int)resp.StatusCode;
      if(!resp.IsSuccessStatusCode)throw new Exception("LibreTranslate HTTP "+code+" · 请检查服务地址、语言包或密钥");
      string body=await resp.Content.ReadAsStringAsync();
      var root=json.Deserialize<Dictionary<string,object>>(body);
      if(root!=null&&root.ContainsKey("translatedText")&&root["translatedText"]!=null){
       string val=root["translatedText"].ToString().Trim();
       if(val.Length>0)return val;
      }
      throw new Exception("LibreTranslate 未返回有效译文。");
     }
    }
   }
   if(config.Protocol==9){
    string key=UnprotectKey(config);
    string sub=SubEngineId(subEngine);
    string url=sub=="libre"?(config.Url??""):"";
    if(sub=="libre"&&url!="")ValidateEndpoint(url);
    return await RunPython(sub,srcLang==0?"auto":srcCode,dstCode,text,url,key,timeoutSec,token);
   }
   throw new ArgumentOutOfRangeException("Protocol","不支持的在线翻译引擎。");
  }
 }
}
