using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class App {
 public class AutoVerifyOptions {
  public string OriginalRoot="",TestRoot="",PatchPath="";
  public bool VerifyOnly,CloseGame=true,RestoreAfterSuccess=true;
  public string ExeName="sakusaku.exe",WindowTitleContains="Saku Saku";
 }
 public class AutoVerifyReport {
  public bool Passed,Installed,WasAlreadyInstalled,Restored,GameClosed;
  public string Result="",Reason="",StartedAt="",FinishedAt="";
  public string OriginalRoot="",TestRoot="",PatchPath="",Screenshot="",ReportDir="",LogPath="",LogTail="",OcrText="";
  public int CjkCount,OcrConfidence;
  public double CjkRatio;
  public List<string> Steps=new List<string>();
 }
 public class AutoVerifyLast { public string OriginalRoot="",TestRoot="",PatchPath=""; }

 static AutoVerifyWindow autoVerifyWindow;

 static void SetupAutoVerify(){
  var b=w.FindName("OpenAutoVerify") as Button;
  if(b!=null)b.Click+=delegate{OpenAutoVerifyWindow();};
 }

 static void OpenAutoVerifyWindow(){
  if(autoVerifyWindow!=null){autoVerifyWindow.Activate();return;}
  string orig="",test="",patch="";
  try{
   var last=AutoVerifyLoadLast();
   if(last!=null){orig=last.OriginalRoot??"";test=last.TestRoot??"";patch=last.PatchPath??"";}
  }catch{}
  if(orig.Length==0&&Selected!=null&&File.Exists(Selected))orig=Path.GetDirectoryName(Selected);
  if(test.Length==0&&orig.Length>0&&!String.IsNullOrEmpty(Path.GetDirectoryName(orig)))test=Path.Combine(Path.GetDirectoryName(orig),"SakuSaku_Test_v1911");
  if(patch.Length==0&&orig.Length>0){
   string p=Path.Combine(orig,"Saku Saku 中文翻译.vnpatch");
   if(File.Exists(p))patch=p;
  }
  autoVerifyWindow=new AutoVerifyWindow(w,orig,test,patch);
  autoVerifyWindow.Closed+=delegate{autoVerifyWindow=null;};
  autoVerifyWindow.Show();
 }

 static string AutoVerifyBaseDir(){
  string d=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VNTranslate","auto-verify");
  Directory.CreateDirectory(d);return d;
 }
 static string AutoVerifyLastPath(){return Path.Combine(AutoVerifyBaseDir(),"last.json");}
 static JavaScriptSerializer AutoVerifyJson(){return new JavaScriptSerializer{MaxJsonLength=int.MaxValue};}
 static AutoVerifyLast AutoVerifyLoadLast(){
  string p=AutoVerifyLastPath();
  if(!File.Exists(p))return null;
  try{return AutoVerifyJson().Deserialize<AutoVerifyLast>(File.ReadAllText(p));}catch{return null;}
 }
 static AutoVerifyLast AutoVerifyCurrentSettings(string orig,string test,string patch){
  return new AutoVerifyLast{OriginalRoot=orig??"",TestRoot=test??"",PatchPath=patch??""};
 }
 static void AutoVerifySaveLast(string orig,string test,string patch){
  try{WriteWorkflowFile(AutoVerifyLastPath(),AutoVerifyJson().Serialize(AutoVerifyCurrentSettings(orig,test,patch)),new UTF8Encoding(true),false);}catch{}
 }

 static string AutoVerifyInputDir(string s){
  if(String.IsNullOrWhiteSpace(s))return "";
  s=s.Trim().Trim('"');
  try{
   if(!System.Text.RegularExpressions.Regex.IsMatch(s,@"^[A-Za-z]:[\\/]"))return "";
   string full=Path.GetFullPath(s).TrimEnd('\\');
   if(full.Length<=2||File.Exists(full))return "";
   PatchWorkbench.RejectReparseChain(full);
   return full;
  }catch{return "";}
 }

 static string AutoVerifyFileSha256(string path){
  using(var sha=SHA256.Create())
  using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
   byte[] h=sha.ComputeHash(fs);
   return BitConverter.ToString(h).Replace("-","");
  }
 }

 static IEnumerable<FileInfo> CopyFiles(string root,CancellationToken token){
  var pending=new Stack<DirectoryInfo>();pending.Push(new DirectoryInfo(root));
  while(pending.Count>0){
   foreach(var entry in pending.Pop().EnumerateFileSystemInfos()){
    token.ThrowIfCancellationRequested();
    if((entry.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("副本不支持链接："+entry.FullName);
    if(entry is DirectoryInfo)pending.Push((DirectoryInfo)entry);
    else yield return (FileInfo)entry;
   }
  }
 }
 static string AutoVerifyCreateTestCopy(string original,string test,Action<string> log,CancellationToken token){
  string orig=AutoVerifyInputDir(original),dst=AutoVerifyInputDir(test);
  if(orig.Length==0||!Directory.Exists(orig))throw new IOException("原版目录不存在："+original);
  if(dst.Length==0)throw new IOException("请填写测试副本目录。");
  if(String.Equals(orig,dst,StringComparison.OrdinalIgnoreCase))throw new IOException("测试副本不能与原版目录相同。");
  string op=orig+Path.DirectorySeparatorChar,dp=dst+Path.DirectorySeparatorChar;
  if(dst.StartsWith(op,StringComparison.OrdinalIgnoreCase))throw new IOException("测试副本不能放在原版目录内部。");
  if(orig.StartsWith(dp,StringComparison.OrdinalIgnoreCase))throw new IOException("原版目录不能在测试副本内部。");
  foreach(string n in new[]{"sakusaku.exe","data.xp3","patch.xp3"})
   if(!File.Exists(Path.Combine(orig,n)))throw new IOException("原版目录缺少 "+n+"，请选择 Saku Saku 原版目录。");

  string owner=Path.Combine(dst,".vntranslate-copy");
  if(Directory.Exists(dst)&&Directory.EnumerateFileSystemEntries(dst).Any()){
   PatchWorkbench.RejectReparseChain(owner);
   if(!File.Exists(owner)||new FileInfo(owner).Length>4096||File.ReadAllText(owner)!=orig+"|"+dst)
    throw new IOException("目录非空且没有匹配的副本标记，请选择新目录。");
   AutoVerifyStopGames(dst,log,token);
  }

  long need=0;long count=0;
  foreach(var fi in CopyFiles(orig,token)){need+=fi.Length;count++;}
  try{
   string rootPath=Path.GetPathRoot(dst);
   if(!String.IsNullOrEmpty(rootPath)){
    var drive=new DriveInfo(rootPath);
    if(drive.IsReady&&drive.AvailableFreeSpace<need+1024L*1024*1024)
     throw new IOException("测试副本所在磁盘空间不足：需要约 "+Math.Round(need/1024.0/1024.0/1024.0,1)+" GB，可用 "+(drive.AvailableFreeSpace/1024.0/1024.0/1024.0).ToString("0.0")+" GB。");
   }
  }catch(IOException){throw;}
  catch{}

  string finalDir=dst;
  dst=finalDir+".new-"+Guid.NewGuid().ToString("N");
  Directory.CreateDirectory(dst);
  log("暂存副本："+dst);
  log("开始 robocopy 复制原版 → 测试副本（"+count+" 个文件，约 "+Math.Round(need/1024.0/1024.0/1024.0,2)+" GB），请稍候…");
  string args=ArchiveExternal.Quote(orig)+" "+ArchiveExternal.Quote(dst)+" /E /XJ /COPY:DAT /DCOPY:DAT /R:2 /W:1 /NFL /NDL /NJH /NJS /NP";
  var so=new StringBuilder();var se=new StringBuilder();
  var psi=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"robocopy.exe"),args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
  using(var proc=Process.Start(psi)){
   if(proc==null)throw new IOException("无法启动 robocopy。");
   proc.OutputDataReceived+=delegate(object s,DataReceivedEventArgs e){if(e.Data!=null&&so.Length<65536)so.AppendLine(e.Data);};
   proc.ErrorDataReceived+=delegate(object s,DataReceivedEventArgs e){if(e.Data!=null&&se.Length<65536)se.AppendLine(e.Data);};
   proc.BeginOutputReadLine();proc.BeginErrorReadLine();
   while(!proc.WaitForExit(300)){
    if(token.IsCancellationRequested){try{proc.Kill();}catch{}throw new OperationCanceledException(token);}
   }
   proc.WaitForExit();
   if(proc.ExitCode>=8){
    string tail=(so.ToString()+"\n"+se.ToString()).Trim();
    if(tail.Length>1800)tail=tail.Substring(tail.Length-1800);
    throw new IOException("robocopy 失败（退出码 "+proc.ExitCode+"）："+tail);
   }
  }
  foreach(string n in new[]{"sakusaku.exe","data.xp3","patch.xp3"})
   if(!File.Exists(Path.Combine(dst,n)))throw new IOException("复制完成后缺少 "+n+"。");
  long got=0;long gotCount=0;
  foreach(var fi in CopyFiles(dst,token)){got+=fi.Length;gotCount++;}
  log("复制完成："+gotCount+" 个文件，"+Math.Round(got/1024.0/1024.0/1024.0,2)+" GB。");
  if(gotCount!=count||got!=need)throw new IOException("副本文件数/大小与原版不一致（原版 "+count+" / "+need+"，副本 "+gotCount+" / "+got+"）。");

  var hashes=new Dictionary<string,string>();
  foreach(string n in new[]{"sakusaku.exe","data.xp3","patch.xp3"}){
   token.ThrowIfCancellationRequested();
   hashes[n]=AutoVerifyFileSha256(Path.Combine(dst,n));
  }
  token.ThrowIfCancellationRequested();
  using(var writer=new StreamWriter(new FileStream(Path.Combine(dst,".vntranslate-copy"),FileMode.CreateNew)))writer.Write(orig+"|"+finalDir);
  PatchWorkbench.RejectReparseChain(finalDir);
  string previous=finalDir+".old-"+Guid.NewGuid().ToString("N");
  bool existed=Directory.Exists(finalDir);
  if(existed){
   PatchWorkbench.RejectReparseChain(owner);
   if(Directory.EnumerateFileSystemEntries(finalDir).Any()&&(!File.Exists(owner)||new FileInfo(owner).Length>4096||File.ReadAllText(owner)!=orig+"|"+finalDir))throw new IOException("目标目录已变化");
   Directory.Move(finalDir,previous);
  }
  try{Directory.Move(dst,finalDir);}
  catch{if(existed)Directory.Move(previous,finalDir);throw;}
  if(existed)log("已保留旧副本："+previous);
  dst=finalDir;
  var manifest=new Dictionary<string,object>();
  manifest["createdAt"]=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
  manifest["originalRoot"]=orig;manifest["testRoot"]=dst;
  manifest["fileCount"]=gotCount;manifest["totalBytes"]=got;
  manifest["sha256"]=hashes;
  string mdir=Path.Combine(AutoVerifyBaseDir(),"manifests");Directory.CreateDirectory(mdir);
  string mpath=Path.Combine(mdir,"copy-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".json");
  File.WriteAllText(mpath,AutoVerifyJson().Serialize(manifest),new UTF8Encoding(true));
  log("原版版本清单已写入："+mpath);
  return "测试副本已创建（"+dst+"）；原版目录未改动。";
 }

 static bool AutoVerifyContainsCjk(string text){
  if(String.IsNullOrEmpty(text))return false;
  int n=0,total=0;
  foreach(char c in text){
   if(char.IsWhiteSpace(c))continue;total++;
   if((c>=0x4E00&&c<=0x9FFF)||(c>=0x3400&&c<=0x4DBF))n++;
  }
  return n>=4&&total>0&&((double)n/total)>=0.2;
 }
 static int AutoVerifyCountCjk(string text){
  int n=0;if(String.IsNullOrEmpty(text))return 0;
  foreach(char c in text)if((c>=0x4E00&&c<=0x9FFF)||(c>=0x3400&&c<=0x4DBF))n++;
  return n;
 }
 static int AutoVerifyNonSpace(string text){int n=0;if(String.IsNullOrEmpty(text))return 0;foreach(char c in text)if(!char.IsWhiteSpace(c))n++;return n;}

 // ---- Win32 window/screenshot automation ----
 [StructLayout(LayoutKind.Sequential)] struct AutoRect{public int Left,Top,Right,Bottom;}
 delegate bool AutoEnumWindowsProc(IntPtr hWnd,IntPtr lParam);
 [DllImport("user32.dll")] static extern bool EnumWindows(AutoEnumWindowsProc cb,IntPtr lParam);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
 [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr hWnd);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hWnd,StringBuilder sb,int max);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd,out uint pid);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd,out AutoRect r);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd,int n);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd,IntPtr after,int x,int y,int cx,int cy,uint flags);
 [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint dx,uint dy,uint data,UIntPtr extra);
 [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hWnd,uint msg,IntPtr w,IntPtr l);

 static void AutoVerifyWait(int ms,CancellationToken token){
  if(token.WaitHandle.WaitOne(ms))throw new OperationCanceledException(token);
 }
 static AutoRect AutoVerifyRect(IntPtr hwnd){
  AutoRect r;GetWindowRect(hwnd,out r);return r;
 }
 static IntPtr AutoVerifyFindWindow(int pid,string titleContains){
  IntPtr found=IntPtr.Zero;
  string want=String.IsNullOrWhiteSpace(titleContains)?"Saku Saku":titleContains;
  AutoEnumWindowsProc cb=delegate(IntPtr h,IntPtr lp){
   uint p;GetWindowThreadProcessId(h,out p);
   if(p!=(uint)pid||!IsWindowVisible(h))return true;
   int n=GetWindowTextLength(h);if(n<=0)return true;
   var sb=new StringBuilder(n+2);GetWindowText(h,sb,n+2);
   if(sb.ToString().IndexOf(want,StringComparison.OrdinalIgnoreCase)<0)return true;
   AutoRect r=AutoVerifyRect(h);
   if(r.Right-r.Left>500&&r.Bottom-r.Top>400){found=h;return false;}
   return true;
  };
  EnumWindows(cb,IntPtr.Zero);return found;
 }
 static IntPtr AutoVerifyWaitWindow(int pid,int timeoutMs,CancellationToken token,string titleContains){
  var sw=Stopwatch.StartNew();
  while(sw.ElapsedMilliseconds<timeoutMs){
   IntPtr h=AutoVerifyFindWindow(pid,titleContains);if(h!=IntPtr.Zero)return h;
   AutoVerifyWait(300,token);
  }
  throw new IOException("等待 Saku 主窗口超时（45 秒）。");
 }
 static void AutoVerifyBringFront(IntPtr hwnd){
  ShowWindow(hwnd,9);
  SetWindowPos(hwnd,new IntPtr(-1),0,0,0,0,0x0003);
  SetForegroundWindow(hwnd);Thread.Sleep(500);
 }
 static void AutoVerifyClick(IntPtr hwnd,int rx,int ry){
  AutoRect r=AutoVerifyRect(hwnd);
  SetForegroundWindow(hwnd);
  Thread.Sleep(250);
  SetCursorPos(r.Left+rx,r.Top+ry);
  Thread.Sleep(200);
  mouse_event(0x0002,0,0,0,UIntPtr.Zero);Thread.Sleep(60);mouse_event(0x0004,0,0,0,UIntPtr.Zero);
  Thread.Sleep(120);
 }
 static System.Drawing.Bitmap AutoVerifyShot(IntPtr hwnd){
  AutoRect r=AutoVerifyRect(hwnd);
  int w=Math.Max(1,r.Right-r.Left),h=Math.Max(1,r.Bottom-r.Top);
  var bmp=new System.Drawing.Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
  using(var g=System.Drawing.Graphics.FromImage(bmp))
   g.CopyFromScreen(r.Left,r.Top,0,0,new System.Drawing.Size(w,h),System.Drawing.CopyPixelOperation.SourceCopy);
  return bmp;
 }
 static string AutoVerifyClassify(System.Drawing.Bitmap bmp){
  double r,g,b;int n;
  AutoVerifyAvgRegion(bmp,out r,out g,out b,out n);
  if(n==0)return "other";
  if(r>=235&&(r-b)>=12)return "warning";
  if(r>=200&&(r-b)>=28)return "load";
  if(r<235&&b>=r-12&&b>=140)return "dim";
  if(r>=238&&g>=238&&b>=238)return "white";
  return "other";
 }
 static void AutoVerifyAvgRegion(System.Drawing.Bitmap bmp,out double r,out double g,out double b,out int n){
  int x0=Math.Min(bmp.Width-1,10),x1=Math.Min(bmp.Width,120),y0=Math.Min(bmp.Height-1,30),y1=Math.Min(bmp.Height,150);
  double sr=0,sg=0,sb=0;int cnt=0;
  for(int y=y0;y<y1;y+=2)for(int x=x0;x<x1;x+=2){var c=bmp.GetPixel(x,y);sr+=c.R;sg+=c.G;sb+=c.B;cnt++;}
  n=cnt;r=cnt>0?sr/cnt:0;g=cnt>0?sg/cnt:0;b=cnt>0?sb/cnt:0;
 }
 static System.Drawing.Bitmap AutoVerifyCropDialogue(System.Drawing.Bitmap src){
  int x=(int)(src.Width*0.03),y=(int)(src.Height*0.70),w=(int)(src.Width*0.82),h=(int)(src.Height*0.24);
  if(x<0)x=0;if(y<0)y=0;if(x+w>src.Width)w=src.Width-x;if(y+h>src.Height)h=src.Height-y;
  var dst=new System.Drawing.Bitmap(Math.Max(1,w),Math.Max(1,h));
  using(var g=System.Drawing.Graphics.FromImage(dst))
   g.DrawImage(src,new System.Drawing.Rectangle(0,0,dst.Width,dst.Height),new System.Drawing.Rectangle(x,y,w,h),System.Drawing.GraphicsUnit.Pixel);
  return dst;
 }
 static string AutoVerifyNewLog(string logPath,long preLen){
  if(String.IsNullOrEmpty(logPath)||!File.Exists(logPath))return "";
  try{
   using(var fs=new FileStream(logPath,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
    long start=preLen>0&&preLen<=fs.Length?preLen:Math.Max(0,fs.Length-4000);
    fs.Seek(start,SeekOrigin.Begin);
    using(var sr=new StreamReader(fs,Encoding.UTF8,true)){
     string s=sr.ReadToEnd();
     if(s.Length>4000)s=s.Substring(s.Length-4000);
     return s;
    }
   }
  }catch(Exception ex){return "日志读取失败："+ex.Message;}
 }
 static void AutoVerifyStopGames(string root,Action<string> log,CancellationToken token,string exeName="sakusaku.exe"){
  if(String.IsNullOrWhiteSpace(root))return;
  string pre=Path.GetFullPath(root).TrimEnd('\\')+"\\";
  foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exeName))){
   try{
    if(p.HasExited)continue;
    string exe="";try{exe=p.MainModule.FileName??"";}catch{}
    if(exe.Length==0||!exe.StartsWith(pre,StringComparison.OrdinalIgnoreCase))continue;
    log("关闭测试副本现有进程："+p.Id);
    try{p.CloseMainWindow();}catch{}
    if(!p.WaitForExit(2000)){try{p.Kill();}catch{}}
    try{p.WaitForExit(3000);}catch{}
   }catch{}finally{p.Dispose();}
  }
 }
 static void AutoVerifyStopGame(Process game,IntPtr hwnd,Action<string> log){
  if(game==null||game.HasExited)return;
  log("正在关闭测试游戏进程…");
  try{if(hwnd!=IntPtr.Zero)PostMessage(hwnd,0x0010,IntPtr.Zero,IntPtr.Zero);}catch{}
  if(!game.WaitForExit(3500)){try{game.Kill();}catch{}try{game.WaitForExit(3000);}catch{}}
  log(game.HasExited?"测试游戏进程已关闭。":"警告：测试游戏进程未能关闭。");
 }
 static void AutoVerifyWriteReport(AutoVerifyReport r){
  try{
   Directory.CreateDirectory(r.ReportDir);
   File.WriteAllText(Path.Combine(r.ReportDir,"report.json"),AutoVerifyJson().Serialize(r),new UTF8Encoding(true));
   var sb=new StringBuilder();
   sb.AppendLine("# Saku 自动验收报告");sb.AppendLine();
   sb.AppendLine("- 结果："+(r.Passed?"通过":"未通过"));if(r.Reason.Length>0)sb.AppendLine("- 原因："+r.Reason);
   sb.AppendLine("- 开始："+r.StartedAt);sb.AppendLine("- 结束："+r.FinishedAt);
   sb.AppendLine("- 测试副本："+r.TestRoot);sb.AppendLine("- 补丁："+r.PatchPath);
   sb.AppendLine("- 已安装本次补丁："+(r.Installed?"是":"否")+"；验收后已还原："+(r.Restored?"是":"否"));
   sb.AppendLine("- 中文字符："+r.CjkCount+" / "+(r.CjkRatio*100).ToString("0.0")+"%");
   sb.AppendLine();sb.AppendLine("## OCR 文本");sb.AppendLine();sb.AppendLine(r.OcrText);
   sb.AppendLine();sb.AppendLine("## 新增日志末尾");sb.AppendLine();sb.AppendLine(r.LogTail);
   if(!String.IsNullOrEmpty(r.Screenshot)){sb.AppendLine();sb.AppendLine("![最终画面]("+Path.GetFileName(r.Screenshot)+")");}
   File.WriteAllText(Path.Combine(r.ReportDir,"report.md"),sb.ToString(),new UTF8Encoding(true));
  }catch{}
 }

 static AutoVerifyReport RunAutoVerify(AutoVerifyOptions opts,Action<string> log,CancellationToken token){
  var report=new AutoVerifyReport();report.StartedAt=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
  string reportDir=Path.Combine(AutoVerifyBaseDir(),"reports",DateTime.Now.ToString("yyyyMMdd-HHmmss"));
  Directory.CreateDirectory(reportDir);report.ReportDir=reportDir;
  string test="";string logPath=null;long preLen=0;Process game=null;IntPtr hwnd=IntPtr.Zero;
  bool mayNeedRestore=false;
  try{
   test=AutoVerifyInputDir(opts.TestRoot);report.TestRoot=test;report.OriginalRoot=AutoVerifyInputDir(opts.OriginalRoot);report.PatchPath=String.IsNullOrWhiteSpace(opts.PatchPath)?"":Path.GetFullPath(opts.PatchPath.Trim().Trim('"'));
   if(test.Length==0||!Directory.Exists(test))throw new IOException("测试副本目录不存在："+opts.TestRoot);
   string exeName=String.IsNullOrWhiteSpace(opts.ExeName)?"sakusaku.exe":opts.ExeName;
   if(Path.GetFileName(exeName)!=exeName||!exeName.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))throw new IOException("无效的程序名");
   string original=report.OriginalRoot;
   if(original.Length==0||(test+"\\").StartsWith(original+"\\",StringComparison.OrdinalIgnoreCase)||(original+"\\").StartsWith(test+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("请选择互相独立的原版与测试目录");
   PatchWorkbench.RejectReparseChain(Path.Combine(test,exeName));
   if(!File.Exists(Path.Combine(test,exeName)))throw new IOException("测试副本缺少 "+exeName+"："+test);
   if(!opts.VerifyOnly){
    if(report.PatchPath.Length==0||!File.Exists(report.PatchPath))throw new IOException("补丁文件不存在："+opts.PatchPath);
   }
   log("开始自动验收；测试目录："+test);
   AutoVerifyStopGames(test,log,token,exeName);
   logPath=Path.Combine(test,@"savedata\krkr.console.log");report.LogPath=logPath;
   if(File.Exists(logPath)){try{preLen=new FileInfo(logPath).Length;}catch{}}

   if(!opts.VerifyOnly){
    var items=ReadPatch(report.PatchPath);
    if(items==null||items.Count==0)throw new IOException("补丁为空或格式无效。");
    if(!IsSakuCxPatch(items))throw new IOException("该 .vnpatch 不是 172 个 data\\scenario\\*.txt 的 Saku 文本补丁，不能做 Cx patch2 验收。");
    log("补丁包含 "+items.Count+" 个 Saku 场景文件。");
    if(File.Exists(SakuCxBackup(test))||File.Exists(SakuCxMarker(test))){
     log("检测到测试副本先前已安装：先还原到原版…");log(RestoreSakuCxPatch(test));
    }
    mayNeedRestore=true;
    string im=InstallSakuCxPatch(test,items);report.Installed=true;log(im);
    if(!File.Exists(SakuCxTarget(test)))throw new IOException("安装后未找到 patch2.xp3。");
   }else{
    if(!File.Exists(SakuCxTarget(test)))throw new IOException("测试副本中未找到 patch2.xp3；无法“只验收当前已安装”。");
    report.WasAlreadyInstalled=true;mayNeedRestore=true;log("只验收当前已安装的 patch2.xp3；不重新安装。");
   }

   log("启动 sakusaku.exe…");
   var psi=new ProcessStartInfo(Path.Combine(test,exeName)){WorkingDirectory=test,UseShellExecute=false};
   game=Process.Start(psi);if(game==null)throw new IOException("无法启动 sakusaku.exe。");
   log("已启动 PID="+game.Id+"，等待游戏窗口…");
   hwnd=AutoVerifyWaitWindow(game.Id,45000,token,opts.WindowTitleContains);
   AutoRect wr=AutoVerifyRect(hwnd);log("已找到主窗口："+(wr.Right-wr.Left)+" × "+(wr.Bottom-wr.Top)+"，置顶并检测界面。");
   AutoVerifyBringFront(hwnd);AutoVerifyWait(800,token);

   bool atLoad=false;
   for(int i=0;i<45&&!atLoad;i++){
    token.ThrowIfCancellationRequested();
    using(var shot=AutoVerifyShot(hwnd)){
     string cls=AutoVerifyClassify(shot);
     if(i==0){try{string pp=Path.Combine(reportDir,"probe-0.png");shot.Save(pp,ImageFormat.Png);}catch{}}
     if(i<8){double rr,gg,bb;int nn;AutoVerifyAvgRegion(shot,out rr,out gg,out bb,out nn);log("界面检测["+i+"]："+cls+" 平均色("+rr.ToString("0")+","+gg.ToString("0")+","+bb.ToString("0")+")");}
     if(cls=="load"){atLoad=true;break;}
     if(cls=="warning"){log("检测到 WARNING 界面，点击继续…");AutoVerifyClick(hwnd,650,450);AutoVerifyWait(15000,token);continue;}
    }
    AutoVerifyClick(hwnd,385,670);
    AutoVerifyWait(2500,token);
    using(var shot2=AutoVerifyShot(hwnd)){if(AutoVerifyClassify(shot2)=="load"){atLoad=true;break;}}
   }
   if(!atLoad)throw new IOException("未能在超时内到达 Load 界面。");
   log("已到 Load 界面，选择存档 1…");
   AutoVerifyWait(800,token);
   AutoVerifyClick(hwnd,230,220);
   AutoVerifyWait(6000,token);
   try{using(var cs=AutoVerifyShot(hwnd)){string cp=Path.Combine(reportDir,"confirm.png");cs.Save(cp,ImageFormat.Png);}}catch{}
   log("点击读档确认 YES…");
   AutoVerifyClick(hwnd,542,423);

   string text="";int cjk=0,non=0;double ratio=0;bool passed=false;
   for(int i=0;i<8&&!passed;i++){
    AutoVerifyWait(i==0?3500:3000,token);
    using(var shot=AutoVerifyShot(hwnd)){
     if(i==0){
      string cp=Path.Combine(reportDir,"confirm2.png");shot.Save(cp,ImageFormat.Png);
      log("已显示二次确认框（标签位置变化），点击 YES 继续…");
     }
     string sp=Path.Combine(reportDir,"dialogue.png");shot.Save(sp,ImageFormat.Png);report.Screenshot=sp;
     using(var crop=AutoVerifyCropDialogue(shot)){
      try{
       int conf;string t=RapidOcr.ReadWithConfidence(crop,"en",out conf);
       if(t!=null&&t.Trim().Length>0)text=t.Trim();
       if(conf>report.OcrConfidence)report.OcrConfidence=conf;
       cjk=AutoVerifyCountCjk(text);non=AutoVerifyNonSpace(text);ratio=non>0?(double)cjk/non:0;
       log("OCR("+i+")："+(text.Length>160?text.Substring(0,160)+"…":text)+"  [汉字 "+cjk+"/"+non+"]");
       if(cjk>=4&&ratio>=0.2){passed=true;break;}
      }catch(Exception ox){log("OCR 未就绪/失败："+ox.Message);}
     }
    }
    if(!passed&&i<4){
     if(i==0)log("二次确认框已确认，继续读档…");
     else log("尚未检测到中文，补点一次 YES…");
     AutoVerifyClick(hwnd,542,423);
    }
   }
   report.OcrText=text;report.CjkCount=cjk;report.CjkRatio=ratio;
   if(!passed)throw new IOException("OCR 未在对话栏检测到足够中文（汉字 "+cjk+"，占比 "+(ratio*100).ToString("0.0")+"%）。");
   report.Passed=true;log("截图/OCR 验收通过：检测到中文对话。");
  }catch(OperationCanceledException){report.Passed=false;report.Reason="用户取消";log("自动验收已取消。");}
  catch(Exception ex){report.Passed=false;report.Reason=ex.Message;log("验收失败："+ex.Message);}
  finally{
   try{report.LogTail=AutoVerifyNewLog(logPath,preLen);}catch{}
   bool stillRunning=game!=null;try{if(stillRunning)stillRunning=!game.HasExited;}catch{}
   if(report.Screenshot.Length==0&&hwnd!=IntPtr.Zero&&game!=null&&!game.HasExited){
    try{using(var shot=AutoVerifyShot(hwnd)){if(shot.Width>10&&shot.Height>10){string sp=Path.Combine(reportDir,"final.png");shot.Save(sp,ImageFormat.Png);report.Screenshot=sp;}}}catch{}
   }
   if(stillRunning&&(opts.CloseGame||!report.Passed)){
    try{AutoVerifyStopGame(game,hwnd,log);}catch{}
   }
   try{if(game!=null)report.GameClosed=game.HasExited;}catch{}
   stillRunning=game!=null;try{if(stillRunning)stillRunning=!game.HasExited;}catch{}

   bool restoreWanted=mayNeedRestore&&(!report.Passed||(opts.RestoreAfterSuccess&&!stillRunning));
   if(restoreWanted){
    try{log(RestoreSakuCxPatch(test));report.Restored=true;}
    catch(Exception ex){log("还原原版失败："+ex.Message);if(report.Passed){report.Passed=false;report.Reason="验收通过但还原原版失败："+ex.Message;}}
   }else if(report.Passed&&stillRunning&&opts.RestoreAfterSuccess){
    log("游戏仍在运行，未自动还原；关闭后请点击「校验并还原原版」。");
   }else if(report.Passed&&!opts.RestoreAfterSuccess){log("按设置保留已安装补丁，不自动还原。");}

   report.FinishedAt=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
   report.Result=report.Passed?"通过":"未通过";
   AutoVerifyWriteReport(report);
   log("验收报告已保存："+reportDir);
  }
  return report;
 }

 class AutoVerifyWindow : Window {
  readonly TextBox origBox,testBox,patchBox,logBox;
  readonly TextBlock status;
  readonly CheckBox closeChk,restoreChk;
  readonly Button createBtn,runBtn,verifyBtn,restoreBtn,reportBtn,cancelBtn;
  CancellationTokenSource cts;bool busy;string reportDir="";
  readonly Window owner;
  static Brush B(byte r,byte g,byte b){return new SolidColorBrush(Color.FromRgb(r,g,b));}

  public AutoVerifyWindow(Window ownerWin,string orig,string test,string patch){
   owner=ownerWin;
   Title="Saku 全自动验收 · 原版副本隔离";
   App.ApplyAppIcon(this);
   Width=1040;Height=780;MinWidth=900;MinHeight=620;
   Background=B(10,18,28);Foreground=B(220,235,250);
   FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=13;
   WindowStartupLocation=WindowStartupLocation.CenterOwner;
   if(owner!=null)Owner=owner;
   var root=new DockPanel{Margin=new Thickness(14)};

   var head=new StackPanel{Margin=new Thickness(0,0,0,8)};
   head.Children.Add(new TextBlock{Text="Saku 全自动验收（原版隔离副本）",FontSize=21,FontWeight=FontWeights.Bold,Foreground=B(158,219,255)});
   head.Children.Add(new TextBlock{Margin=new Thickness(0,4,0,0),TextWrapping=TextWrapping.Wrap,Foreground=B(145,170,195),Text="自动完成：创建/重建独立测试副本 → 安装 Cx 加密 patch2 → 启动 Saku → WARNING/标题/Load 存档 → 截图 OCR 验中文 → 失败自动还原。原版目录只读。"});
   DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);

   var grid=new Grid{Margin=new Thickness(0,2,0,2)};
   grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(88)});
   grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
   grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(108)});
   for(int i=0;i<3;i++)grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(36)});
   origBox=new TextBox{Text=orig??"",Background=B(12,21,34),Foreground=B(232,240,251),BorderBrush=B(42,65,88),VerticalContentAlignment=VerticalAlignment.Center};
   testBox=new TextBox{Text=test??"",Background=B(12,21,34),Foreground=B(232,240,251),BorderBrush=B(42,65,88),VerticalContentAlignment=VerticalAlignment.Center};
   patchBox=new TextBox{Text=patch??"",Background=B(12,21,34),Foreground=B(232,240,251),BorderBrush=B(42,65,88),VerticalContentAlignment=VerticalAlignment.Center};
   AddField(grid,0,"原版目录",origBox,"选择原版…",delegate{string d=PickFolder("选择 Saku Saku 原版目录",origBox.Text);if(d!=null)origBox.Text=d;});
   AddField(grid,1,"测试副本",testBox,"选择副本…",delegate{string d=PickFolder("选择独立测试副本目录",testBox.Text);if(d!=null)testBox.Text=d;});
   AddField(grid,2,".vnpatch",patchBox,"选择补丁…",delegate{string d=PickPatch(patchBox.Text);if(d!=null)patchBox.Text=d;});
   DockPanel.SetDock(grid,Dock.Top);root.Children.Add(grid);

   var optWrap=new WrapPanel{Margin=new Thickness(0,6,0,4)};
   closeChk=new CheckBox{Content="验收结束自动关闭测试游戏",IsChecked=true,Foreground=B(220,235,250),Margin=new Thickness(0,0,18,0)};
   restoreChk=new CheckBox{Content="验收成功后自动还原原版",IsChecked=true,Foreground=B(220,235,250)};
   optWrap.Children.Add(closeChk);optWrap.Children.Add(restoreChk);
   optWrap.Children.Add(new TextBlock{Text="（失败时始终尝试还原）",Foreground=B(125,148,170),FontSize=12,Margin=new Thickness(4,4,0,0)});
   DockPanel.SetDock(optWrap,Dock.Top);root.Children.Add(optWrap);

   var buttons=new WrapPanel{Margin=new Thickness(0,4,0,4)};
   createBtn=MakeButton("① 创建/重建测试副本",B(36,108,180),"robocopy 只读复制原版目录到测试副本，保留原版不动");
   runBtn=MakeButton("② 安装并全自动验收",B(19,127,112),"安装 .vnpatch 为 Cx patch2 → 自动启动/读档/OCR 验收 → 失败自动还原");
   verifyBtn=MakeButton("只验收当前已安装",B(50,72,96),"不重新安装；直接启动当前测试副本并自动验收/还原");
   restoreBtn=MakeButton("校验并还原原版",B(138,90,25),"校验 .vn-original 备份或移除 .vn-created 的 patch2.xp3");
   reportBtn=MakeButton("打开报告文件夹",B(50,72,96),"");reportBtn.IsEnabled=false;
   cancelBtn=MakeButton("取消",B(87,36,45),"");cancelBtn.IsEnabled=false;
   buttons.Children.Add(createBtn);buttons.Children.Add(runBtn);buttons.Children.Add(verifyBtn);buttons.Children.Add(restoreBtn);buttons.Children.Add(reportBtn);buttons.Children.Add(cancelBtn);
   DockPanel.SetDock(buttons,Dock.Top);root.Children.Add(buttons);

   status=new TextBlock{Text="就绪：确认路径后建议先「创建/重建测试副本」，再「安装并全自动验收」。",Foreground=B(135,212,245),FontSize=12,Margin=new Thickness(0,3,0,6),TextWrapping=TextWrapping.Wrap};
   DockPanel.SetDock(status,Dock.Top);root.Children.Add(status);

   logBox=new TextBox{IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=B(12,21,34),Foreground=B(220,235,250),FontFamily=new FontFamily("Consolas, Microsoft YaHei UI"),FontSize=12,BorderBrush=B(42,65,88)};
   logBox.Text="等待操作。提示：先确认「原版目录」是未修改的 Saku Saku，测试副本可以是新目录；若测试副本已存在，仅重建有标记的副本，旧目录另存。\r\n";
   root.Children.Add(logBox);
   Content=root;

   createBtn.Click+=CreateClicked;
   runBtn.Click+=delegate{StartRun(false);};
   verifyBtn.Click+=delegate{StartRun(true);};
   restoreBtn.Click+=RestoreClicked;
   reportBtn.Click+=delegate{OpenReport();};
   cancelBtn.Click+=delegate{if(cts!=null){try{cts.Cancel();}catch{}Log("已请求取消，等待当前步骤收尾…");}};
   Closing+=delegate(object s,System.ComponentModel.CancelEventArgs e){if(busy){e.Cancel=true;MessageBox.Show(this,"自动验收进行中，请等结束或先点「取消」。","Saku 自动验收",MessageBoxButton.OK,MessageBoxImage.Information);}};
  }

  static Button MakeButton(string text,Brush bg,string tip){
   var b=new Button{Content=text,Background=bg,Foreground=Brushes.White,BorderThickness=new Thickness(0),Padding=new Thickness(10,5,10,5),Margin=new Thickness(0,2,8,2),ToolTip=tip};
   return b;
  }
  static string PickFolder(string title,string initial){
   var d=new System.Windows.Forms.FolderBrowserDialog{Description=title,ShowNewFolderButton=true};
   if(!String.IsNullOrWhiteSpace(initial)){try{if(Directory.Exists(initial))d.SelectedPath=initial;else if(Directory.Exists(Path.GetDirectoryName(initial)))d.SelectedPath=Path.GetDirectoryName(initial);}catch{}}
   return d.ShowDialog()==System.Windows.Forms.DialogResult.OK?d.SelectedPath:null;
  }
  static string PickPatch(string initial){
   var d=new Microsoft.Win32.OpenFileDialog{Filter="差异补丁|*.vnpatch|所有文件|*.*",Title="选择 Saku .vnpatch 补丁"};
   try{if(!String.IsNullOrWhiteSpace(initial)&&File.Exists(initial)){d.InitialDirectory=Path.GetDirectoryName(initial);d.FileName=Path.GetFileName(initial);}}catch{}
   return d.ShowDialog()==true?d.FileName:null;
  }
  static void AddField(Grid g,int row,string label,TextBox tb,string btnText,Action onClick){
   var l=new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center,Foreground=B(145,170,195),FontSize=12};
   Grid.SetRow(l,row);Grid.SetColumn(l,0);g.Children.Add(l);
   tb.Margin=new Thickness(0,3,8,3);Grid.SetRow(tb,row);Grid.SetColumn(tb,1);g.Children.Add(tb);
   var b=new Button{Content=btnText,Background=B(50,72,96),Foreground=Brushes.White,BorderThickness=new Thickness(0),Height=27,Margin=new Thickness(0,3,0,3)};
   b.Click+=delegate{try{onClick();}catch(Exception ex){MessageBox.Show(ex.Message);}};
   Grid.SetRow(b,row);Grid.SetColumn(b,2);g.Children.Add(b);
  }
  void Log(string s){
   if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(new Action<string>(Log),s);return;}
   if(logBox.Text.Length>180000)logBox.Text=logBox.Text.Substring(logBox.Text.Length-120000);
   logBox.AppendText("["+DateTime.Now.ToString("HH:mm:ss")+"] "+s.Replace("\r"," ").TrimEnd()+"\r\n");
   logBox.ScrollToEnd();
  }
  void SetStatus(string s){if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(new Action<string>(SetStatus),s);return;}status.Text=s;}
  void SetBusy(bool value){
   busy=value;
   if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(new Action<bool>(SetBusy),value);return;}
   createBtn.IsEnabled=!value;runBtn.IsEnabled=!value;verifyBtn.IsEnabled=!value;restoreBtn.IsEnabled=!value;
   reportBtn.IsEnabled=!value&&reportDir.Length>0&&Directory.Exists(reportDir);cancelBtn.IsEnabled=value;
   origBox.IsEnabled=!value;testBox.IsEnabled=!value;patchBox.IsEnabled=!value;closeChk.IsEnabled=!value;restoreChk.IsEnabled=!value;
  }
  void Remember(){AutoVerifySaveLast(origBox.Text.Trim(),testBox.Text.Trim(),patchBox.Text.Trim());}

  async void CreateClicked(object sender, RoutedEventArgs e){
   if(busy)return;
   string orig=AutoVerifyInputDir(origBox.Text),test=AutoVerifyInputDir(testBox.Text);
   if(orig.Length==0||!Directory.Exists(orig)){MessageBox.Show(this,"原版目录不存在，请选择 Saku Saku 原版目录。","创建测试副本");return;}
   if(test.Length==0){MessageBox.Show(this,"请填写测试副本目录。","创建测试副本");return;}
   if(String.Equals(orig,test,StringComparison.OrdinalIgnoreCase)){MessageBox.Show(this,"测试副本目录不能与原版目录相同。","创建测试副本");return;}
   if(Directory.Exists(test)){
    if(MessageBox.Show(this,"测试副本已存在：\n"+test+"\n\n重建会另存旧副本和存档，需额外约 10 GB。继续？","重建测试副本",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
   }
   Remember();cts=new CancellationTokenSource();SetBusy(true);SetStatus("正在创建测试副本（robocopy 复制中，约几分钟）…");
   try{string m=await Task.Run(delegate{return AutoVerifyCreateTestCopy(orig,test,Log,cts.Token);});Log(m);SetStatus("测试副本已就绪："+test);}
   catch(OperationCanceledException){Log("已取消创建测试副本。");SetStatus("已取消。");}
   catch(Exception ex){Log("创建测试副本失败："+ex.Message);SetStatus("创建失败："+ex.Message);}
   finally{SetBusy(false);cts.Dispose();cts=null;}
  }
  async void StartRun(bool verifyOnly){
   if(busy)return;
   string orig=AutoVerifyInputDir(origBox.Text),test=AutoVerifyInputDir(testBox.Text),patch=patchBox.Text.Trim().Trim('"');
   if(test.Length==0||!Directory.Exists(test)){MessageBox.Show(this,"测试副本目录不存在，请先创建。","Saku 自动验收");return;}
   if(!verifyOnly&&(patch.Length==0||!File.Exists(patch))){MessageBox.Show(this,"请选择 .vnpatch 补丁文件。","Saku 自动验收");return;}
   Remember();var opts=new AutoVerifyOptions{OriginalRoot=orig,TestRoot=test,PatchPath=patch,VerifyOnly=verifyOnly,CloseGame=closeChk.IsChecked==true,RestoreAfterSuccess=restoreChk.IsChecked==true};
   cts=new CancellationTokenSource();SetBusy(true);SetStatus("自动验收进行中，请勿操作游戏窗口…");
   try{
    AutoVerifyReport r=await Task.Run(delegate{return RunAutoVerify(opts,Log,cts.Token);});
    reportDir=r.ReportDir;reportBtn.IsEnabled=Directory.Exists(reportDir);
    if(r.Passed)SetStatus("✓ 验收通过：已检测到中文对话。"+(r.Restored?"原版已还原。":"")+"报告："+reportDir);
    else SetStatus("✗ 验收未通过："+r.Reason+"  报告："+reportDir);
   }catch(Exception ex){Log("自动验收异常："+ex.Message);SetStatus("自动验收异常："+ex.Message);}
   finally{SetBusy(false);cts.Dispose();cts=null;}
  }
  void RestoreClicked(object sender,RoutedEventArgs e){
   if(busy)return;
   string test=AutoVerifyInputDir(testBox.Text);
   if(test.Length==0||!Directory.Exists(test)){MessageBox.Show(this,"测试副本目录不存在。","还原原版");return;}
   if(MessageBox.Show(this,"将校验测试副本的备份并还原 patch2.xp3 原版状态：\n"+test+"\n\n继续？","校验并还原原版",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
   try{string m=RestoreSakuCxPatch(test);Log(m);SetStatus(m);}
   catch(Exception ex){Log("还原失败："+ex.Message);SetStatus("还原失败："+ex.Message);MessageBox.Show(this,ex.Message,"还原原版");}
  }
  void OpenReport(){
   try{if(reportDir.Length>0&&Directory.Exists(reportDir))Process.Start("explorer.exe","\""+reportDir+"\"");else MessageBox.Show(this,"还没有生成报告。","Saku 自动验收");}catch(Exception ex){Log(ex.Message);}
  }
 }
}
