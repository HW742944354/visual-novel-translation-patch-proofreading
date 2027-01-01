using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class App {
 public class WorkflowGameProfile {
  public string Id="saku_saku";
  public string DisplayName="Saku Saku";
  public string OriginalRoot="",TestRoot="",ProjectPath="",PatchPath="";
  public string ExeName="sakusaku.exe";
  public string WindowTitleContains="Saku Saku";
  public string OverlayName="patch2.xp3";
  public string Scheme="Koi ga Saku Koro Sakura Doki";
  public bool RebuildCopy=true,CloseGame=true,RestoreAfterSuccess=true;
 }
 public class WorkflowStepInfo {
  public string Id="",Title="",Status="pending",StartedAt="",FinishedAt="",Detail="";
 }
 public class WorkflowReport {
  public string Version=SplashWindow.DisplayVersion.TrimStart('v'),StartedAt="",FinishedAt="",Result="",Reason="";
  public string RunDir="",PatchSha256="",Screenshot="",AutoVerifyReportPath="";
  public string OriginalRoot="",TestRoot="",ProjectPath="",PatchPath="";
  public int RowsTotal,RowsTranslated,RowsEmpty,RowsLocked,PatchFiles;
  public bool CopyCreated,Resumed,Restored,AutoVerifyPassed,AutoVerifyInstalled,AutoVerifyGameClosed;
  public WorkflowGameProfile Profile=new WorkflowGameProfile();
  public AutoVerifyReport Verification;
  public List<WorkflowStepInfo> Steps=new List<WorkflowStepInfo>();
  public List<string> Log=new List<string>();
 }

 static WorkflowWindow workflowWindow;

 static void SetupWorkflowOrchestrator(){
  var b=w.FindName("OpenFullFlow") as Button;
  if(b!=null)b.Click+=delegate{OpenWorkflowOrchestrator();};
 }

 static void OpenWorkflowOrchestrator(){
  if(workflowWindow!=null){workflowWindow.Activate();return;}
  WorkflowGameProfile prof=WorkflowLoadProfile();
  if(prof==null)prof=WorkflowDefaultProfile();
  WorkflowReport st=WorkflowLoadState();
  if(st!=null&&(st.Result=="通过"||st.Steps==null||st.Steps.Count==0))st=null;
  workflowWindow=new WorkflowWindow(w,prof,st);
  workflowWindow.Closed+=delegate{workflowWindow=null;};
  workflowWindow.Show();
 }

 static string WorkflowBaseDir(){
  string d=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VNTranslate","workflow");
  Directory.CreateDirectory(d);return d;
 }
 static string WorkflowProfilePath(){return Path.Combine(WorkflowBaseDir(),"game-profiles","saku_saku.json");}
 static string WorkflowStatePath(){return Path.Combine(WorkflowBaseDir(),"state.json");}

 static WorkflowGameProfile WorkflowLoadProfile(){
  try{string p=WorkflowProfilePath();if(!File.Exists(p))return null;return Json().Deserialize<WorkflowGameProfile>(File.ReadAllText(p,new UTF8Encoding(false,true)));}catch{return null;}
 }
 static void WorkflowSaveProfile(WorkflowGameProfile p){
  try{string path=WorkflowProfilePath();Directory.CreateDirectory(Path.GetDirectoryName(path));WriteWorkflowFile(path,Json().Serialize(p),new UTF8Encoding(true),false);}catch{}
 }
 static WorkflowReport WorkflowLoadState(){
  try{string p=WorkflowStatePath();if(!File.Exists(p))return null;return Json().Deserialize<WorkflowReport>(File.ReadAllText(p,new UTF8Encoding(false,true)));}catch{return null;}
 }

 static WorkflowGameProfile WorkflowDefaultProfile(){
  var p=new WorkflowGameProfile();
  try{
   var last=AutoVerifyLoadLast();
   if(last!=null){p.OriginalRoot=last.OriginalRoot??"";p.TestRoot=last.TestRoot??"";p.PatchPath=last.PatchPath??"";}
  }catch{}
  if(p.OriginalRoot.Length==0&&Selected!=null&&File.Exists(Selected))p.OriginalRoot=Path.GetDirectoryName(Selected);
  if(p.TestRoot.Length==0&&p.OriginalRoot.Length>0&&!String.IsNullOrEmpty(Path.GetDirectoryName(p.OriginalRoot)))p.TestRoot=Path.Combine(Path.GetDirectoryName(p.OriginalRoot),"SakuSaku_Test_v1912");
  if(p.ProjectPath.Length==0&&p.OriginalRoot.Length>0){
   try{
    string[] files=Directory.GetFiles(p.OriginalRoot,"*.vnproj");
    if(files.Length>0)p.ProjectPath=files.OrderByDescending(delegate(string f){return File.GetLastWriteTimeUtc(f);}).First();
   }catch{}
  }
  if(p.PatchPath.Length==0&&p.OriginalRoot.Length>0)p.PatchPath=Path.Combine(WorkflowBaseDir(),"Saku Saku 中文翻译.vnpatch");
  return p;
 }

 static WorkflowStepInfo WorkflowStep(WorkflowReport rep,string id,string title){
  WorkflowStepInfo s=rep.Steps.FirstOrDefault(delegate(WorkflowStepInfo x){return x.Id==id;});
  if(s==null){s=new WorkflowStepInfo{Id=id,Title=title};rep.Steps.Add(s);}
  return s;
 }
 static bool WorkflowDone(WorkflowReport rep,string id){
  WorkflowStepInfo s=rep.Steps.FirstOrDefault(delegate(WorkflowStepInfo x){return x.Id==id;});
  return s!=null&&s.Status=="done";
 }
 static string WorkflowNow(){return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");}

 static string WorkflowMarkdown(WorkflowReport r){
  var sb=new StringBuilder();
  sb.AppendLine("# Saku 全流程自动任务报告（VNTranslate v"+r.Version+"）");
  sb.AppendLine();
  sb.AppendLine("- 结果："+r.Result+(r.Reason.Length>0?" — "+r.Reason:""));
  sb.AppendLine("- 开始："+r.StartedAt);
  sb.AppendLine("- 结束："+r.FinishedAt);
  sb.AppendLine("- 预计工作目录："+r.RunDir);
  sb.AppendLine("- 原版目录："+r.OriginalRoot);
  sb.AppendLine("- 测试副本："+r.TestRoot);
  sb.AppendLine("- 翻译工程："+r.ProjectPath);
  sb.AppendLine("- .vnpatch："+r.PatchPath);
  sb.AppendLine("- 补丁 SHA256："+r.PatchSha256);
  sb.AppendLine("- 工程行数："+r.RowsTotal+"（已译 "+r.RowsTranslated+"，空 "+r.RowsEmpty+"，锁定 "+r.RowsLocked+"）");
  sb.AppendLine("- 补丁场景数："+r.PatchFiles);
  sb.AppendLine("- 自动验收报告："+(r.AutoVerifyReportPath.Length>0?r.AutoVerifyReportPath:"（未执行）"));
  sb.AppendLine("- 验后已还原："+(r.Restored?"是":"否"));
  sb.AppendLine("- 续跑："+(r.Resumed?"是":"否"));
  sb.AppendLine();
  sb.AppendLine("## 步骤");
  sb.AppendLine();
  sb.AppendLine("| 步骤 | 状态 | 开始 | 结束 | 说明 |");
  sb.AppendLine("|---|---|---|---|---|");
  foreach(var s in r.Steps){
   string d=(s.Detail??"").Replace("|","/").Replace("\r"," ").Replace("\n"," ");
   sb.AppendLine("| "+s.Title+" | "+s.Status+" | "+s.StartedAt+" | "+s.FinishedAt+" | "+d+" |");
  }
  if(r.Verification!=null){
   var v=r.Verification;
   sb.AppendLine();
   sb.AppendLine("## 自动验收明细");
   sb.AppendLine();
   sb.AppendLine("- 通过："+(v.Passed?"是":"否"));
   sb.AppendLine("- OCR 文本："+v.OcrText);
   sb.AppendLine("- 汉字："+v.CjkCount+"，占比："+(v.CjkRatio*100).ToString("0.0")+"%");
   sb.AppendLine("- 已安装："+v.Installed+"，原本已有："+v.WasAlreadyInstalled+"，已还原："+v.Restored+"，游戏已关闭："+v.GameClosed);
   sb.AppendLine("- 截图："+v.Screenshot);
   sb.AppendLine("- 验收目录："+v.ReportDir);
  }
  if(r.Log!=null&&r.Log.Count>0){
   sb.AppendLine();
   sb.AppendLine("## 运行日志");
   sb.AppendLine();
   sb.AppendLine("```");
   foreach(var l in r.Log)sb.AppendLine(l);
   sb.AppendLine("```");
  }
  return sb.ToString();
 }

 static void WorkflowWriteReport(WorkflowReport r){
  if(String.IsNullOrEmpty(r.RunDir))return;
  Directory.CreateDirectory(r.RunDir);
  string j=Json().Serialize(r);
  File.WriteAllText(Path.Combine(r.RunDir,"report.json"),j,new UTF8Encoding(true));
  File.WriteAllText(Path.Combine(r.RunDir,"report.md"),WorkflowMarkdown(r),new UTF8Encoding(true));
  WriteWorkflowFile(WorkflowStatePath(),j,new UTF8Encoding(true),false);
 }
 static void WriteWorkflowFile(string path,string content,Encoding encoding,bool backup){
  PatchWorkbench.RejectReparseChain(path);
  string id=Guid.NewGuid().ToString("N"),tmp=path+".tmp-"+id;
  try{
   File.WriteAllText(tmp,content,encoding);
   if(File.Exists(path))File.Replace(tmp,path,backup?path+".bak-"+id:null);
   else File.Move(tmp,path);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }

 static string WorkflowSafeFile(string s){
  if(String.IsNullOrWhiteSpace(s))return "";
  s=s.Trim().Trim('"');
  try{return Path.GetFullPath(s);}catch{return s;}
 }

 static WorkflowReport RunWorkflow(WorkflowGameProfile profile,WorkflowReport resumeFrom,bool resume,Action<string> log,CancellationToken token){
  bool resumed=resume&&resumeFrom!=null;
  WorkflowReport rep=resumed?resumeFrom:new WorkflowReport();
  if(!resumed){rep.StartedAt=WorkflowNow();rep.Steps.Clear();rep.Log.Clear();}
  rep.Resumed=resumed;rep.Version=SplashWindow.DisplayVersion.TrimStart('v');rep.FinishedAt="";rep.Result="";rep.Reason="";
  rep.Profile=profile;
  rep.RunDir=Path.Combine(WorkflowBaseDir(),"reports",DateTime.Now.ToString("yyyyMMdd-HHmmss"));
  Directory.CreateDirectory(rep.RunDir);
  Action<string> L=delegate(string s){rep.Log.Add("["+DateTime.Now.ToString("HH:mm:ss")+"] "+s);log(s);};
  WorkflowStepInfo sPre=WorkflowStep(rep,"preflight","1. 预检：路径 / 原版文件 / 翻译工程");
  WorkflowStepInfo sCopy=WorkflowStep(rep,"copy","2. 创建或复用隔离测试副本");
  WorkflowStepInfo sBuild=WorkflowStep(rep,"build","3. 基于工程构建并校验 .vnpatch");
  WorkflowStepInfo sVerify=WorkflowStep(rep,"verify","4. 安装 Cx patch2 → 实机 OCR 验收 → 还原");
  string orig="",test="",proj="",patchPath="";
  try{
   token.ThrowIfCancellationRequested();
   if(resumed)L("从上次中断处继续…");else L("开始 Saku 全流程自动任务（"+SplashWindow.DisplayVersion+"）。");

   {
    sPre.Status="running";sPre.StartedAt=WorkflowNow();sPre.FinishedAt="";sPre.Detail="";
    orig=AutoVerifyInputDir(profile.OriginalRoot);test=AutoVerifyInputDir(profile.TestRoot);
    proj=WorkflowSafeFile(profile.ProjectPath);patchPath=WorkflowSafeFile(profile.PatchPath);
    if(orig.Length==0||!Directory.Exists(orig))throw new IOException("原版目录不存在："+profile.OriginalRoot);
    string[] exes={String.IsNullOrWhiteSpace(profile.ExeName)?"sakusaku.exe":profile.ExeName,"data.xp3","patch.xp3"};
    foreach(string n in exes)if(!File.Exists(Path.Combine(orig,n)))throw new IOException("原版目录缺少 "+n+"："+orig);
    if(test.Length==0)throw new IOException("请填写测试副本目录。");
    if(String.Equals(orig,test,StringComparison.OrdinalIgnoreCase))throw new IOException("测试副本不能与原版目录相同。");
    string op=orig+Path.DirectorySeparatorChar,dp=test+Path.DirectorySeparatorChar;
    if(test.StartsWith(op,StringComparison.OrdinalIgnoreCase)||orig.StartsWith(dp,StringComparison.OrdinalIgnoreCase))
     throw new IOException("测试副本与原版目录不能互相包含。");
    if(proj.Length==0||!File.Exists(proj))throw new IOException("翻译工程 .vnproj 不存在："+profile.ProjectPath);
    if(!String.Equals(Path.GetExtension(proj),".vnproj",StringComparison.OrdinalIgnoreCase))throw new IOException("翻译工程必须是 .vnproj 文件："+proj);
    if(patchPath.Length==0||!String.Equals(Path.GetExtension(patchPath),".vnpatch",StringComparison.OrdinalIgnoreCase))throw new IOException("请填写 .vnpatch 输出文件路径。");
    string patchDir=Path.GetDirectoryName(patchPath);
    if(String.IsNullOrEmpty(patchDir))throw new IOException(".vnpatch 输出路径没有目录。");
    PatchWorkbench.RejectReparseChain(proj);PatchWorkbench.RejectReparseChain(patchPath);
    if(patchPath.StartsWith(op,StringComparison.OrdinalIgnoreCase)||patchPath.StartsWith(dp,StringComparison.OrdinalIgnoreCase))throw new IOException("补丁输出必须位于原版和测试目录之外");
    if(resumed&&(orig!=rep.OriginalRoot||test!=rep.TestRoot||proj!=rep.ProjectPath||patchPath!=rep.PatchPath))throw new IOException("路径已改变，请重新开始工作流");
    if(resumed&&WorkflowDone(rep,"copy")&&!File.Exists(Path.Combine(test,exes[0])))throw new IOException("测试副本已变化，请重新开始工作流");
    Directory.CreateDirectory(patchDir);
    rep.OriginalRoot=orig;rep.TestRoot=test;rep.ProjectPath=proj;rep.PatchPath=patchPath;
    sPre.Status="done";sPre.FinishedAt=WorkflowNow();sPre.Detail="预检通过";
    L("预检通过：原版 "+orig+" → 测试副本 "+test);
   }

   if(!(resumed&&WorkflowDone(rep,"copy"))){
    sCopy.Status="running";sCopy.StartedAt=WorkflowNow();sCopy.FinishedAt="";sCopy.Detail="";
    if(!Directory.Exists(test)||profile.RebuildCopy){
     L("创建独立测试副本（原版只读，robocopy 约数分钟）…");
     string msg=AutoVerifyCreateTestCopy(orig,test,L,token);
     rep.CopyCreated=true;L(msg);
    }else{
     L("保留现有测试副本（未勾选重建）："+test);
    }
    if(!Directory.Exists(test)||!File.Exists(Path.Combine(test,String.IsNullOrWhiteSpace(profile.ExeName)?"sakusaku.exe":profile.ExeName)))throw new IOException("测试副本缺少 "+profile.ExeName+"："+test);
    sCopy.Status="done";sCopy.FinishedAt=WorkflowNow();sCopy.Detail=profile.RebuildCopy?"已重建副本":"复用现有副本";
    token.ThrowIfCancellationRequested();
   }else{L("断点续跑：复用已创建好的测试副本。");}

   if(!(resumed&&WorkflowDone(rep,"build"))){
    sBuild.Status="running";sBuild.StartedAt=WorkflowNow();sBuild.FinishedAt="";sBuild.Detail="";
    L("读取翻译工程："+proj);
    Extraction project;
    try{project=Json().Deserialize<Extraction>(File.ReadAllText(proj,new UTF8Encoding(false,true)));}
    catch(Exception ex){throw new IOException("读取翻译工程失败："+ex.Message);}
    if(project==null||project.Rows==null||project.Rows.Count==0)throw new IOException("翻译工程为空或格式无效。");
    rep.RowsTotal=project.Rows.Count;
    rep.RowsTranslated=project.Rows.Count(delegate(Segment r){return !String.IsNullOrWhiteSpace(r.Target);});
    rep.RowsEmpty=rep.RowsTotal-rep.RowsTranslated;
    rep.RowsLocked=project.Rows.Count(delegate(Segment r){return r.Locked;});
    L("翻译工程："+rep.RowsTotal+" 行，已译 "+rep.RowsTranslated+"，空 "+rep.RowsEmpty+"，锁定 "+rep.RowsLocked+"。");
    token.ThrowIfCancellationRequested();
    L("对照原版扫描并构建补丁（只读原版）…");
    List<PatchFile> items=Build(orig,project);
    if(items==null||items.Count==0)throw new IOException("没有可生成的补丁条目（请检查工程译文与行是否为空）。");
    if(!IsSakuCxPatch(items))throw new IOException("生成的补丁不是 Saku Cx patch2 结构（需要 data\\scenario\\*.txt 场景文件）。");
    rep.PatchFiles=items.Count;
    WriteWorkflowFile(patchPath,Json().Serialize(items),new UTF8Encoding(false),true);
    rep.PatchSha256=AutoVerifyFileSha256(patchPath);
    L("已生成 .vnpatch："+patchPath+"（"+items.Count+" 个场景，"+(new FileInfo(patchPath)).Length+" 字节，SHA256="+rep.PatchSha256+"）");
    sBuild.Status="done";sBuild.FinishedAt=WorkflowNow();sBuild.Detail=rep.PatchFiles+" 个场景；"+rep.RowsTranslated+"/"+rep.RowsTotal+" 行有译文";
    token.ThrowIfCancellationRequested();
   }else{
    if(!File.Exists(patchPath))throw new IOException("断点续跑需要已生成的 .vnpatch，但文件不存在："+patchPath);
    if(AutoVerifyFileSha256(patchPath)!=rep.PatchSha256)throw new IOException("补丁已变化，请重新构建");
    L("断点续跑：复用已生成补丁 "+patchPath+"。");
   }

   if(!(resumed&&WorkflowDone(rep,"verify"))){
    sVerify.Status="running";sVerify.StartedAt=WorkflowNow();sVerify.FinishedAt="";sVerify.Detail="";
    var opts=new AutoVerifyOptions{OriginalRoot=orig,TestRoot=test,PatchPath=patchPath,VerifyOnly=false,CloseGame=profile.CloseGame,RestoreAfterSuccess=profile.RestoreAfterSuccess,ExeName=profile.ExeName,WindowTitleContains=profile.WindowTitleContains};
    L("安装 Cx 加密 patch2 并进入实机自动验收（请勿操作游戏窗口）…");
    AutoVerifyReport vr=RunAutoVerify(opts,L,token);
    rep.Verification=vr;rep.Screenshot=vr.Screenshot;rep.AutoVerifyReportPath=vr.ReportDir;
    rep.AutoVerifyPassed=vr.Passed;rep.AutoVerifyInstalled=vr.Installed;rep.AutoVerifyGameClosed=vr.GameClosed;rep.Restored=vr.Restored;
    if(vr.Passed){
     sVerify.Status="done";sVerify.FinishedAt=WorkflowNow();sVerify.Detail="OCR「"+vr.OcrText+"」；汉字 "+vr.CjkCount+"，占比 "+(vr.CjkRatio*100).ToString("0.0")+"%";
     L("自动验收通过。");
    }else{
     throw new IOException(String.IsNullOrWhiteSpace(vr.Reason)?"自动验收未通过。":vr.Reason);
    }
   }else{L("断点续跑：自动验收步骤已完成。");}

   rep.Result="通过";rep.Reason="";L("全流程完成：预检 → 副本 → 补丁 → 实机验收 全部通过。");
  }catch(OperationCanceledException){
   rep.Result="已取消";rep.Reason="用户取消";L("全流程已取消（可稍后从上次中断处继续）。");
  }catch(Exception ex){
   rep.Result="未通过";rep.Reason=ex.Message;L("全流程失败："+ex.Message);
  }finally{
   if(rep.Result!="通过"){
    foreach(var s in rep.Steps)if(s.Status=="running"){s.Status="failed";s.FinishedAt=WorkflowNow();s.Detail=rep.Reason;}
    if(!rep.Steps.Any(delegate(WorkflowStepInfo s){return s.Status=="failed";})){sPre.Status="failed";sPre.FinishedAt=WorkflowNow();sPre.Detail=rep.Reason;}
   }
   rep.FinishedAt=WorkflowNow();
   try{WorkflowWriteReport(rep);}catch(Exception ex){try{log("写入全流程报告失败："+ex.Message);}catch{}}
  }
  return rep;
 }

 class WorkflowWindow : Window {
  readonly TextBox origBox,testBox,projBox,patchBox,logBox;
  readonly TextBlock status;
  readonly CheckBox rebuildChk,restoreChk,closeChk;
  readonly Button runBtn,resumeBtn,cancelBtn,reportBtn;
  readonly Window owner;
  CancellationTokenSource cts;bool busy;string reportDir="";
  WorkflowReport resumeState;
  static Brush B(byte r,byte g,byte b){return new SolidColorBrush(Color.FromRgb(r,g,b));}

  public WorkflowWindow(Window ownerWin,WorkflowGameProfile prof,WorkflowReport state){
   owner=ownerWin;resumeState=state;
   Title="Saku 全流程自动任务";Width=1100;Height=820;MinWidth=930;MinHeight=650;
   App.ApplyAppIcon(this);
   Background=B(10,18,28);Foreground=B(220,235,250);FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=13;
   WindowStartupLocation=WindowStartupLocation.CenterOwner;if(owner!=null)Owner=owner;
   var root=new DockPanel{Margin=new Thickness(14)};

   var head=new StackPanel{Margin=new Thickness(0,0,0,8)};
   head.Children.Add(new TextBlock{Text="Saku 全流程自动任务（"+SplashWindow.DisplayVersion+"）",FontSize=21,FontWeight=FontWeights.Bold,Foreground=B(190,170,255)});
   head.Children.Add(new TextBlock{Margin=new Thickness(0,4,0,0),TextWrapping=TextWrapping.Wrap,Foreground=B(145,170,195),Text="预检 → （可选）创建隔离测试副本 → 构建并校验 .vnpatch → 安装 Cx patch2 → 启动游戏自动读档 OCR 验收 → 自动还原/报告。原版目录只读；失败或取消可断点续跑。"});
   DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);

   var grid=new Grid{Margin=new Thickness(0,2,0,2)};
   grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(88)});
   grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
   grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(112)});
   for(int i=0;i<4;i++)grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(36)});
   origBox=new TextBox{Text=prof.OriginalRoot??"",Background=B(12,21,34),Foreground=B(232,240,251),BorderBrush=B(42,65,88),VerticalContentAlignment=VerticalAlignment.Center};
   testBox=new TextBox{Text=prof.TestRoot??"",Background=B(12,21,34),Foreground=B(232,240,251),BorderBrush=B(42,65,88),VerticalContentAlignment=VerticalAlignment.Center};
   projBox=new TextBox{Text=prof.ProjectPath??"",Background=B(12,21,34),Foreground=B(232,240,251),BorderBrush=B(42,65,88),VerticalContentAlignment=VerticalAlignment.Center};
   patchBox=new TextBox{Text=prof.PatchPath??"",Background=B(12,21,34),Foreground=B(232,240,251),BorderBrush=B(42,65,88),VerticalContentAlignment=VerticalAlignment.Center};
   WorkflowAddField(grid,0,"原版目录",origBox,"选择原版…",delegate{string d=WorkflowPickFolder("选择 Saku Saku 原版目录",origBox.Text);if(d!=null)origBox.Text=d;});
   WorkflowAddField(grid,1,"测试副本",testBox,"选择副本…",delegate{string d=WorkflowPickFolder("选择独立测试副本目录",testBox.Text);if(d!=null)testBox.Text=d;});
   WorkflowAddField(grid,2,"翻译工程",projBox,"选择工程…",delegate{string d=WorkflowPickFile("选择 VNTranslate 翻译工程",projBox.Text,"VNTranslate 工程|*.vnproj|所有文件|*.*");if(d!=null)projBox.Text=d;});
   WorkflowAddField(grid,3,"输出补丁",patchBox,"另存为…",delegate{string d=WorkflowPickSave(patchBox.Text);if(d!=null)patchBox.Text=d;});
   DockPanel.SetDock(grid,Dock.Top);root.Children.Add(grid);

   var optWrap=new WrapPanel{Margin=new Thickness(0,6,0,4)};
   rebuildChk=new CheckBox{Content="重建测试副本（robocopy，约数分钟；另存已标记的旧副本与存档）",IsChecked=prof.RebuildCopy,Foreground=B(220,235,250),Margin=new Thickness(0,0,16,0)};
   closeChk=new CheckBox{Content="结束后关闭游戏",IsChecked=prof.CloseGame,Foreground=B(220,235,250),Margin=new Thickness(0,0,16,0)};
   restoreChk=new CheckBox{Content="验证后还原原版",IsChecked=prof.RestoreAfterSuccess,Foreground=B(220,235,250)};
   optWrap.Children.Add(rebuildChk);optWrap.Children.Add(closeChk);optWrap.Children.Add(restoreChk);
   DockPanel.SetDock(optWrap,Dock.Top);root.Children.Add(optWrap);

   var buttons=new WrapPanel{Margin=new Thickness(0,4,0,4)};
   runBtn=WorkflowButton("▶ 开始全流程",B(95,60,170),"预检 → 建/复用副本 → 构建补丁 → 自动实机验收 → 报告");
   resumeBtn=WorkflowButton("从上次中断继续",B(124,90,25),"复用上次已完成的步骤（测试副本 / 补丁），继续未完成步骤");
   resumeBtn.IsEnabled=(state!=null);
   cancelBtn=WorkflowButton("取消",B(87,36,45),"");cancelBtn.IsEnabled=false;
   reportBtn=WorkflowButton("打开报告文件夹",B(50,72,96),"");reportBtn.IsEnabled=false;
   buttons.Children.Add(runBtn);buttons.Children.Add(resumeBtn);buttons.Children.Add(cancelBtn);buttons.Children.Add(reportBtn);
   DockPanel.SetDock(buttons,Dock.Top);root.Children.Add(buttons);

   status=new TextBlock{Text=(state==null?"就绪。建议先保留默认路径，确认无误后点「开始全流程」或「从上次中断继续」。":"检测到上次未完成的流程："+(state.FinishedAt??"")+" — "+(state.Reason??"")),Foreground=B(160,218,248),FontSize=12,Margin=new Thickness(0,3,0,6),TextWrapping=TextWrapping.Wrap};
   DockPanel.SetDock(status,Dock.Top);root.Children.Add(status);

   logBox=new TextBox{IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=B(12,21,34),Foreground=B(220,235,250),FontFamily=new FontFamily("Consolas, Microsoft YaHei UI"),FontSize=12,BorderBrush=B(42,65,88)};
   logBox.Text="等待操作。\r\n";
   root.Children.Add(logBox);Content=root;

   runBtn.Click+=delegate{StartFlow(false);};
   resumeBtn.Click+=delegate{StartFlow(true);};
   cancelBtn.Click+=delegate{if(cts!=null){try{cts.Cancel();}catch{}Log("已请求取消，等待当前步骤收尾…");}};
   reportBtn.Click+=delegate{OpenReport();};
   Closing+=delegate(object s,System.ComponentModel.CancelEventArgs e){if(busy){e.Cancel=true;MessageBox.Show(this,"全流程正在执行中，请等结束或先点「取消」。","Saku 全流程",MessageBoxButton.OK,MessageBoxImage.Information);}};
  }

  static Button WorkflowButton(string text,Brush bg,string tip){
   return new Button{Content=text,Background=bg,Foreground=Brushes.White,BorderThickness=new Thickness(0),Padding=new Thickness(10,5,10,5),Margin=new Thickness(0,2,8,2),ToolTip=tip};
  }
  static void WorkflowAddField(Grid g,int row,string label,TextBox tb,string btnText,Action onClick){
   var l=new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center,Foreground=B(145,170,195),FontSize=12};
   Grid.SetRow(l,row);Grid.SetColumn(l,0);g.Children.Add(l);
   tb.Margin=new Thickness(0,3,8,3);Grid.SetRow(tb,row);Grid.SetColumn(tb,1);g.Children.Add(tb);
   var b=new Button{Content=btnText,Background=B(50,72,96),Foreground=Brushes.White,BorderThickness=new Thickness(0),Height=27,Margin=new Thickness(0,3,0,3)};
   b.Click+=delegate{try{onClick();}catch(Exception ex){MessageBox.Show(ex.Message);}};
   Grid.SetRow(b,row);Grid.SetColumn(b,2);g.Children.Add(b);
  }
  static string WorkflowPickFolder(string title,string initial){
   var d=new System.Windows.Forms.FolderBrowserDialog{Description=title,ShowNewFolderButton=true};
   if(!String.IsNullOrWhiteSpace(initial)){try{if(Directory.Exists(initial))d.SelectedPath=initial;else if(Directory.Exists(Path.GetDirectoryName(initial)))d.SelectedPath=Path.GetDirectoryName(initial);}catch{}}
   return d.ShowDialog()==System.Windows.Forms.DialogResult.OK?d.SelectedPath:null;
  }
  static string WorkflowPickFile(string title,string initial,string filter){
   var d=new Microsoft.Win32.OpenFileDialog{Title=title,Filter=filter};
   try{if(!String.IsNullOrWhiteSpace(initial)&&File.Exists(initial)){d.InitialDirectory=Path.GetDirectoryName(initial);d.FileName=Path.GetFileName(initial);}}catch{}
   return d.ShowDialog()==true?d.FileName:null;
  }
  static string WorkflowPickSave(string initial){
   var d=new Microsoft.Win32.SaveFileDialog{Title="保存 Saku .vnpatch 补丁",Filter="差异补丁|*.vnpatch|所有文件|*.*",DefaultExt=".vnpatch"};
   try{if(!String.IsNullOrWhiteSpace(initial)){d.InitialDirectory=Path.GetDirectoryName(initial);d.FileName=Path.GetFileName(initial);}}catch{}
   return d.ShowDialog()==true?d.FileName:null;
  }
  WorkflowGameProfile ReadProfile(){
   return new WorkflowGameProfile{
    OriginalRoot=origBox.Text.Trim(),TestRoot=testBox.Text.Trim(),ProjectPath=projBox.Text.Trim(),PatchPath=patchBox.Text.Trim(),
    RebuildCopy=rebuildChk.IsChecked==true,CloseGame=closeChk.IsChecked==true,RestoreAfterSuccess=restoreChk.IsChecked==true,
    ExeName="sakusaku.exe",WindowTitleContains="Saku Saku",OverlayName="patch2.xp3",Scheme="Koi ga Saku Koro Sakura Doki"
   };
  }
  void Log(string s){
   if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(new Action<string>(Log),s);return;}
   if(logBox.Text.Length>200000)logBox.Text=logBox.Text.Substring(logBox.Text.Length-140000);
   logBox.AppendText("["+DateTime.Now.ToString("HH:mm:ss")+"] "+s.Replace("\r"," ").TrimEnd()+"\r\n");logBox.ScrollToEnd();
  }
  void SetStatus(string s){if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(new Action<string>(SetStatus),s);return;}status.Text=s;}
  void SetBusy(bool value){
   busy=value;if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(new Action<bool>(SetBusy),value);return;}
   runBtn.IsEnabled=!value;resumeBtn.IsEnabled=!value&&resumeState!=null;restoreChk.IsEnabled=!value;closeChk.IsEnabled=!value;rebuildChk.IsEnabled=!value;
   origBox.IsEnabled=!value;testBox.IsEnabled=!value;projBox.IsEnabled=!value;patchBox.IsEnabled=!value;cancelBtn.IsEnabled=value;
   reportBtn.IsEnabled=!value&&reportDir.Length>0&&Directory.Exists(reportDir);
  }
  void OpenReport(){try{if(reportDir.Length>0&&Directory.Exists(reportDir))Process.Start("explorer.exe","\""+reportDir+"\"");else MessageBox.Show(this,"还没有生成报告。","Saku 全流程");}catch(Exception ex){Log(ex.Message);}}

  async void StartFlow(bool resume){
   if(busy)return;
   WorkflowReport from=null;
   if(resume){
    from=resumeState??WorkflowLoadState();
    if(from==null||from.Steps==null||from.Steps.Count==0){MessageBox.Show(this,"没有可续跑的上次任务。","Saku 全流程");return;}
   }
   WorkflowGameProfile prof=ReadProfile();
   if(String.IsNullOrWhiteSpace(prof.OriginalRoot)||String.IsNullOrWhiteSpace(prof.TestRoot)||String.IsNullOrWhiteSpace(prof.ProjectPath)||String.IsNullOrWhiteSpace(prof.PatchPath)){
    MessageBox.Show(this,"请填写完整：原版目录、测试副本、翻译工程 .vnproj、输出 .vnpatch。","Saku 全流程");return;
   }
   string orig=AutoVerifyInputDir(prof.OriginalRoot),test=AutoVerifyInputDir(prof.TestRoot);
   if(!resume){
    if(prof.RebuildCopy&&Directory.Exists(test)){
     if(MessageBox.Show(this,"测试副本已存在：\n"+test+"\n\n重建会另存旧副本和存档，需额外约 10 GB。继续？","重建测试副本",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
    }
    if(File.Exists(prof.PatchPath)&&MessageBox.Show(this,"输出补丁已存在：\n"+prof.PatchPath+"\n\n继续会先备份旧补丁再覆盖它。继续？","覆盖 .vnpatch",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
    from=null;
   }
   WorkflowSaveProfile(prof);
   AutoVerifySaveLast(orig,test,prof.PatchPath);
   cts=new CancellationTokenSource();SetBusy(true);SetStatus(resume?"正在从上次中断处继续…":"全流程执行中，请勿操作游戏窗口…");
   if(resume&&from!=null)Log("续跑："+from.RunDir);
   try{
    WorkflowReport r=await Task.Run(delegate{return RunWorkflow(prof,from,resume,Log,cts.Token);});
    reportDir=r.RunDir;reportBtn.IsEnabled=Directory.Exists(reportDir);
    resumeState=(r.Result=="通过")?null:r;
    SetStatus((r.Result=="通过"?"✓ 全流程通过：":"✗ 全流程"+r.Result+"：")+(r.Reason??"")+"  报告："+reportDir);
   }catch(Exception ex){Log("全流程异常："+ex.Message);SetStatus("全流程异常："+ex.Message);}
   finally{SetBusy(false);if(cts!=null){try{cts.Dispose();}catch{}cts=null;}}
  }
 }
}
