using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;

static class RapidOcr {
 public const string English="RapidOCR · 离线中英";
 public const string Japanese="RapidOCR · 离线日文";
 static readonly string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VNTranslate","ocr-rapid");
 static readonly string pythonExe=Path.Combine(root,"venv","Scripts","python.exe");
 static readonly string modelsDir=Path.Combine(root,"models");
 static readonly string jpModel=Path.Combine(modelsDir,"ch_PP-OCRv5_rec_mobile.onnx");
 static readonly string workerFile=Path.Combine(root,"ocr_worker.py");
 static readonly object gate=new object();
 static Process proc;
 static StreamWriter input;
 static StreamReader output;
 static int seq;
 public static bool Installed {get{return File.Exists(pythonExe);}}
 public static bool HasJapanese {get{return Installed&&File.Exists(jpModel);}}
 public static int Confidence {get;private set;}
 public static int LastMs {get;private set;}
 public static void SetConfidence(int value){Confidence=value;}
 static string EnsureWorkerScript(){
  Directory.CreateDirectory(root);
  byte[] embedded;
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("ocr_worker.py")){
   if(s==null)throw new IOException("缺少内置 RapidOCR 工作脚本。");
   using(var ms=new MemoryStream()){s.CopyTo(ms);embedded=ms.ToArray();}
  }
  bool needWrite=!File.Exists(workerFile);
  if(!needWrite){
   byte[] existing=File.ReadAllBytes(workerFile);
   if(existing.Length!=embedded.Length)needWrite=true;
   else for(int i=0;i<existing.Length;i++)if(existing[i]!=embedded[i]){needWrite=true;break;}
  }
  if(needWrite){
   string tmp=workerFile+".tmp";
   File.WriteAllBytes(tmp,embedded);
   if(File.Exists(workerFile))File.Replace(tmp,workerFile,null);else File.Move(tmp,workerFile);
  }
  return workerFile;
 }
 static void KillLocked(){
  try{if(input!=null)input.Dispose();}catch{}
  try{if(output!=null)output.Dispose();}catch{}
  try{
   if(proc!=null&&!proc.HasExited){
    // Kill entire process tree so venv launcher stub cannot orphan the real Python child process
    try{
     using(var tk=Process.Start(new ProcessStartInfo{FileName="taskkill",Arguments="/T /F /PID "+proc.Id,CreateNoWindow=true,UseShellExecute=false})){
      if(tk!=null)tk.WaitForExit(2000);
     }
    }catch{}
    if(!proc.HasExited)proc.Kill();
   }
  }catch{}
  try{if(proc!=null)proc.Dispose();}catch{}
  input=null;output=null;proc=null;
 }
 static string ReadLineTimed(int timeoutMs){
  var task=output.ReadLineAsync();
  if(!task.Wait(timeoutMs))throw new TimeoutException("RapidOCR 响应超时。");
  return task.Result;
 }
 static void EnsureStarted(){
  if(proc!=null&&!proc.HasExited&&input!=null&&output!=null)return;
  KillLocked();
  if(!Installed)throw new IOException("未安装 RapidOCR 离线组件，请运行 scripts/install-rapidocr.ps1。");
  string script=EnsureWorkerScript();
  // Windows 环境里可能同时存在大小写两份代理变量；ProcessStartInfo.EnvironmentVariables
  // 内部用大小写不敏感的字典复制，会因此抛 ArgumentException。启动前清理重复项。
  try{
   foreach(string n in new[]{"http_proxy","https_proxy","no_proxy"}){
    for(int ci=0;ci<4;ci++){Environment.SetEnvironmentVariable(n,null);Environment.SetEnvironmentVariable(n.ToUpperInvariant(),null);}
   }
  }catch{}
  var psi=new ProcessStartInfo{
   FileName=pythonExe,
   Arguments="-u \""+script+"\"",
   WorkingDirectory=root,
   UseShellExecute=false,
   CreateNoWindow=true,
   RedirectStandardInput=true,
   RedirectStandardOutput=true,
   RedirectStandardError=true,
   StandardOutputEncoding=Encoding.UTF8,
   StandardErrorEncoding=Encoding.UTF8
  };
  psi.EnvironmentVariables["PYTHONUTF8"]="1";
  psi.EnvironmentVariables["PYTHONIOENCODING"]="utf-8";
  psi.EnvironmentVariables["VNT_RAPID_MODELS"]=modelsDir;
  var p=new Process{StartInfo=psi};
  p.ErrorDataReceived+=delegate{};
  if(!p.Start())throw new IOException("无法启动 RapidOCR 离线进程。");
  p.BeginErrorReadLine();
  proc=p;
  input=new StreamWriter(p.StandardInput.BaseStream,new UTF8Encoding(false)){AutoFlush=true};
  output=p.StandardOutput;
  string banner=ReadLineTimed(20000);
  if(String.IsNullOrEmpty(banner)||!banner.Contains("\"ready\"")){
   KillLocked();
   throw new IOException("RapidOCR 离线进程启动失败。");
  }
 }
 public static void Close(){
  lock(gate){
   try{
    if(proc!=null&&!proc.HasExited&&input!=null){
     input.WriteLine("{\"cmd\":\"quit\"}");
     proc.WaitForExit(1500);
    }
   }catch{}
   KillLocked();
  }
 }
 public static string Read(Bitmap image,string mode){
  return Read(image,mode,false);
 }
 public static string Read(Bitmap image,string mode,bool speaker){
  if(mode=="ja"&&!HasJapanese)throw new IOException("未安装 RapidOCR 日文模型（ch_PP-OCRv5_rec_mobile.onnx）。");
  string pngB64;
  using(var ms=new MemoryStream()){
   image.Save(ms,ImageFormat.Png);
   pngB64=Convert.ToBase64String(ms.ToArray());
  }
  var serializer=new JavaScriptSerializer{MaxJsonLength=10485760};
  lock(gate){
   for(int attempt=0;attempt<2;attempt++){
    try{
     EnsureStarted();
     int id=++seq;
     var req=new Dictionary<string,object>{{"id",id},{"mode",mode},{"speaker",speaker},{"png",pngB64}};
     input.WriteLine(serializer.Serialize(req));
     string line=ReadLineTimed(15000);
     if(String.IsNullOrEmpty(line))throw new IOException("RapidOCR 进程已中断。");
     var resp=serializer.Deserialize<Dictionary<string,object>>(line);
     if(resp==null)throw new IOException("RapidOCR 返回无效结果。");
     object okObj;
     if(!resp.TryGetValue("ok",out okObj)||!(okObj is bool)||!(bool)okObj){
      object errObj;
      string err=resp.TryGetValue("error",out errObj)?Convert.ToString(errObj):"未知错误";
      throw new IOException("RapidOCR 识别失败："+err);
     }
     object idObj;
     if(resp.TryGetValue("id",out idObj)&&Convert.ToInt32(idObj)!=id)throw new IOException("RapidOCR 响应序列不匹配。");
     object confObj,msObj,textObj;
     Confidence=resp.TryGetValue("confidence",out confObj)?Convert.ToInt32(confObj):0;
     LastMs=resp.TryGetValue("ms",out msObj)?Convert.ToInt32(msObj):0;
     return resp.TryGetValue("text",out textObj)&&textObj!=null?Convert.ToString(textObj).Trim():"";
    }catch(Exception){
     KillLocked();
     if(attempt==1)throw;
    }
   }
   return "";
  }
 }
}
