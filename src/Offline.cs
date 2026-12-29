using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

static class Offline {
 static readonly SemaphoreSlim gate=new SemaphoreSlim(1);
 static readonly string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"VNTranslate\mt");
 static Process worker;
 static void Stop(){
  if(worker==null)return;
  try{worker.StandardInput.Close();if(!worker.WaitForExit(500))worker.Kill();}catch{}
  worker.Dispose();worker=null;
 }
 static Offline(){AppDomain.CurrentDomain.ProcessExit+=delegate{Stop();};}
 static string Extract(string name){
  Directory.CreateDirectory(root);
  string path=Path.Combine(root,name);
  using(var s=typeof(Offline).Assembly.GetManifestResourceStream(name))
  using(var f=File.Create(path))s.CopyTo(f);
  return path;
 }
 public static void Install(bool japanese){
  Process.Start(new ProcessStartInfo("powershell.exe","-NoProfile -ExecutionPolicy Bypass -NoExit -File \""+Extract("install-mt.ps1")+"\""+(japanese?" -Japanese":"")){WorkingDirectory=root});
 }
 public static async Task<string> Run(int mode,string text,CancellationToken ct){
  await gate.WaitAsync(ct).ConfigureAwait(false);
  try{
   var json=new JavaScriptSerializer();
   if(worker==null||worker.HasExited){
    Stop();
    var exe=Path.Combine(root,@"runtime\Scripts\python.exe");
    if(!File.Exists(exe))throw new Exception("请先在模型页安装离线翻译包。");
    Extract("mt_worker.py");
    worker=Process.Start(new ProcessStartInfo(exe,"-I -X utf8 -u mt_worker.py"){WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true});
   }
   var data=Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(json.Serialize(new object[]{mode,text})));
   await worker.StandardInput.WriteLineAsync(data).ConfigureAwait(false);
   var read=worker.StandardOutput.ReadLineAsync();
   if(await Task.WhenAny(read,Task.Delay(60000,ct)).ConfigureAwait(false)!=read){
    ct.ThrowIfCancellationRequested();throw new TimeoutException("离线翻译超时");
   }
   var result=json.Deserialize<string>(await read.ConfigureAwait(false)??"null");
   if(String.IsNullOrWhiteSpace(result))throw new Exception("离线翻译失败，请检查语言包或缩短原文。");
   return result;
  }catch{Stop();throw;}finally{gate.Release();}
 }
}
