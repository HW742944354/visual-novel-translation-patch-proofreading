using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public class DiscoveredProject {
 public string ProjectPath {get;set;}
 public string Kind {get;set;}
 public string DisplayName {get;set;}
 public string DirectionTag {get;set;}
 public int RowsTotal {get;set;}
 public int RowsTranslated {get;set;}
 public bool HasWorkbench {get;set;}
 public bool MatchesGame {get;set;}
 public DateTime LastWriteUtc {get;set;}
 public string Summary {
  get{
   string k=Kind=="patch-workbench"?"补丁工作台":Kind=="journal"?"实时记录":"普通工程";
   string dir=String.IsNullOrEmpty(DirectionTag)?"":" · "+DirectionTag;
   string wb=HasWorkbench?" · 含源副本":"";
   string m=MatchesGame?"[当前游戏] ":"";
   return String.Format("{0}{1}（{2}{3}{4}） · 已译 {5}/{6} · {7:MM-dd HH:mm}",m,DisplayName,k,dir,wb,RowsTranslated,RowsTotal,LastWriteUtc.ToLocalTime());
  }
 }
}

public static class WorkflowWizard {
 static readonly Regex MediaXp3Rx=new Regex(@"^(?:patch\d*|bgm(?:info)?|bgimage\d*|evimage\d*|fgimage\d*|image\d*|se\d*|sound\d*|voice\d*|video\w*|movie\w*|sysui\d*|rule|title|others)\.xp3$",RegexOptions.IgnoreCase);
 static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=int.MaxValue};}

 public static string[] DiscoverSourceXp3s(string gameDir){
  if(String.IsNullOrWhiteSpace(gameDir)||!Directory.Exists(gameDir))return new string[0];
  try{
   PatchWorkbench.RejectReparseChain(gameDir);
   var list=new List<string>();
   foreach(string f in Directory.GetFiles(gameDir,"*.xp3",SearchOption.TopDirectoryOnly)){
    string name=Path.GetFileName(f);
    if(MediaXp3Rx.IsMatch(name))continue;
    try{PatchWorkbench.RejectReparseChain(f);}catch{continue;}
    list.Add(f);
   }
   return list.OrderBy(p=>String.Equals(Path.GetFileName(p),"data.xp3",StringComparison.OrdinalIgnoreCase)?0:1).ThenBy(p=>p,StringComparer.OrdinalIgnoreCase).ToArray();
  }catch{return new string[0];}
 }
 public static bool HasSigProtection(string[] xp3Paths){
  if(xp3Paths==null)return false;
  foreach(var p in xp3Paths)if(File.Exists(p+".sig"))return true;
  return false;
 }
 static DiscoveredProject InspectProjectFile(string path,string kind,string dirTag,bool matchesGame,string gameDir){
  try{
   PatchWorkbench.RejectReparseChain(path);
   var fi=new FileInfo(path);
   if(!fi.Exists||fi.Length>32*1024*1024)return null;
   var model=Json().Deserialize<Extraction>(File.ReadAllText(path,new UTF8Encoding(false,true)));
   if(model==null||model.Rows==null)return null;
   string err;
   var meta=PatchWorkbench.LoadMeta(path,model.Id,out err);
   bool hasWb=meta!=null;
   if(hasWb){
    kind="patch-workbench";
    if(!matchesGame&&!String.IsNullOrEmpty(gameDir)&&meta.SourceArchives!=null){
     string gd=Path.GetFullPath(gameDir).TrimEnd('\\')+"\\";
     matchesGame=meta.SourceArchives.Any(a=>!String.IsNullOrEmpty(a)&&Path.GetFullPath(a).StartsWith(gd,StringComparison.OrdinalIgnoreCase));
    }
   }
   string parent=Path.GetFileName(Path.GetDirectoryName(path));
   string name=String.Equals(Path.GetFileName(path),"project.vnproj",StringComparison.OrdinalIgnoreCase)?parent:Path.GetFileNameWithoutExtension(path);
   return new DiscoveredProject{
    ProjectPath=Path.GetFullPath(path),
    Kind=kind,
    DirectionTag=dirTag??"",
    DisplayName=String.IsNullOrWhiteSpace(name)?Path.GetFileName(path):name,
    RowsTotal=model.Rows.Count,
    RowsTranslated=model.Rows.Count(r=>r!=null&&!String.IsNullOrWhiteSpace(r.Target)),
    HasWorkbench=hasWb,
    MatchesGame=matchesGame,
    LastWriteUtc=fi.LastWriteTimeUtc
   };
  }catch{return null;}
 }
 public static List<DiscoveredProject> DiscoverProjects(string gameExe,string dataRoot){
  var results=new List<DiscoveredProject>();
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  string gameDir=!String.IsNullOrWhiteSpace(gameExe)&&File.Exists(gameExe)?Path.GetDirectoryName(Path.GetFullPath(gameExe)):null;
  string key=!String.IsNullOrWhiteSpace(gameExe)?App.LibraryKeyForWizard(gameExe):null;
  // 1. Scan dataRoot/patch-work-*/project.vnproj
  if(!String.IsNullOrWhiteSpace(dataRoot)&&Directory.Exists(dataRoot)){
   try{
    PatchWorkbench.RejectReparseChain(dataRoot);
    foreach(string dir in Directory.GetDirectories(dataRoot,"patch-work-*",SearchOption.TopDirectoryOnly)){
     string proj=Path.Combine(dir,"project.vnproj");
     if(!File.Exists(proj)||!seen.Add(Path.GetFullPath(proj)))continue;
     var item=InspectProjectFile(proj,"patch-workbench","",false,gameDir);
     if(item!=null)results.Add(item);
    }
   }catch{}
   // 2. Scan dataRoot/dialogues/<gameKey>*.vnproj (default + per-direction journals)
   string dlgDir=Path.Combine(dataRoot,"dialogues");
   if(!String.IsNullOrEmpty(key)&&Directory.Exists(dlgDir)){
    try{
     PatchWorkbench.RejectReparseChain(dlgDir);
     foreach(string proj in Directory.GetFiles(dlgDir,key+"*.vnproj",SearchOption.TopDirectoryOnly)){
      if(!seen.Add(Path.GetFullPath(proj)))continue;
      string baseName=Path.GetFileNameWithoutExtension(proj);
      string tag=baseName.Length>key.Length+1?baseName.Substring(key.Length+1):"";
      var item=InspectProjectFile(proj,"journal",tag,true,gameDir);
      if(item!=null)results.Add(item);
     }
    }catch{}
   }
  }
  // 3. Scan gameDir/*.vnproj (top-level only, max 10)
  if(!String.IsNullOrEmpty(gameDir)&&Directory.Exists(gameDir)){
   try{
    PatchWorkbench.RejectReparseChain(gameDir);
    int n=0;
    foreach(string proj in Directory.GetFiles(gameDir,"*.vnproj",SearchOption.TopDirectoryOnly)){
     if(++n>10)break;
     if(!seen.Add(Path.GetFullPath(proj)))continue;
     var item=InspectProjectFile(proj,"project","",true,gameDir);
     if(item!=null)results.Add(item);
    }
   }catch{}
  }
  return results.OrderByDescending(x=>x.MatchesGame).ThenByDescending(x=>x.Kind=="patch-workbench").ThenByDescending(x=>x.LastWriteUtc).ToList();
 }
 public static int BackfillFromJournal(Extraction target,Extraction journal,Func<string,string> tokensFn){
  if(target==null||target.Rows==null||journal==null||journal.Rows==null)return 0;
  var map=new Dictionary<string,string>(StringComparer.Ordinal);
  var conflict=new HashSet<string>(StringComparer.Ordinal);
  foreach(var jr in journal.Rows){
   if(jr==null||String.IsNullOrWhiteSpace(jr.Text)||String.IsNullOrWhiteSpace(jr.Target))continue;
   if(conflict.Contains(jr.Text))continue;
   string prev;
   if(map.TryGetValue(jr.Text,out prev)){
    if(prev!=jr.Target){map.Remove(jr.Text);conflict.Add(jr.Text);}
   }else map[jr.Text]=jr.Target;
  }
  int filled=0;
  foreach(var r in target.Rows){
   if(r==null||r.Locked||!String.IsNullOrWhiteSpace(r.Target)||String.IsNullOrEmpty(r.Text))continue;
   string candidate;
   if(!map.TryGetValue(r.Text,out candidate))continue;
   if(tokensFn!=null&&tokensFn(r.Text)!=tokensFn(candidate))continue;
   r.Target=candidate;
   filled++;
  }
  return filled;
 }
 public static string DescribeActiveStep(bool hasProject,int emptyCount,bool hasXpFolder,bool isJournal,out int activeStep){
  if(!hasProject){activeStep=1;return "点「补丁向导」自动检测游戏类型与旧工程，或使用「归档浏览器」浏览/解包 XP3、ZIP 与 GARbro 支持的归档。";}
  if(emptyCount>0){activeStep=2;return "还有 "+emptyCount+" 条未译，可在「工程与翻译」选引擎并点「批量翻译初稿」，或先跳过开始人工精修。";}
  if(isJournal){activeStep=3;return "这是实时翻译记录，校对锁定后点「应用实时锁定字幕」（不改游戏文件）。";}
  if(hasXpFolder){activeStep=4;return "校对筛选完成后，前往「重打包验证」导出扁平 patchN.xp3 并自动回读校验。";}
  activeStep=4;return "校对完成后，前往「重打包验证」生成 .vnpatch 补丁。";
 }
}

partial class App {
 internal static string LibraryKeyForWizard(string path){return LibraryKey(path);}
 static bool IsActiveProjectJournal(){
  if(String.IsNullOrEmpty(projectFile))return false;
  return PatchWorkbench.IsUnderDirectory(projectFile,Path.Combine(PatchWorkbench.DataRoot,"dialogues"));
 }
 static void UpdateWorkflowBanner(){
  int empty=current==null||current.Rows==null?0:current.Rows.Count(r=>!r.Locked&&String.IsNullOrWhiteSpace(r.Target));
  bool hasProj=current!=null&&current.Rows!=null&&current.Rows.Count>0;
  bool isJ=IsActiveProjectJournal();
  int step;
  string hint=WorkflowWizard.DescribeActiveStep(hasProj,empty,!String.IsNullOrEmpty(xpFolder),isJ,out step);
  foreach(string suffix in new[]{"Ex","Pj","Pr","Pk"}){
   var h=w.FindName("WizHint"+suffix) as TextBlock;
   if(h!=null)h.Text=hint;
   string[] names=suffix=="Pj"?new[]{"GoUnpackFromProj","WizS2Pj","GoProofFromProj","GoPackFromProj"}:new[]{"WizS1"+suffix,"WizS2"+suffix,"WizS3"+suffix,"WizS4"+suffix};
   for(int i=1;i<=4;i++){
    var btn=w.FindName(names[i-1]) as Button;
    if(btn==null)continue;
    btn.Background=new SolidColorBrush(i==step?Color.FromRgb(19,127,112):i<step?Color.FromRgb(36,92,138):Color.FromRgb(40,56,76));
   }
  }
 }
 static void LoadProjectFileDirect(string path){
  PatchWorkbench.RejectReparseChain(path);
  var model=Json().Deserialize<Extraction>(File.ReadAllText(path,new UTF8Encoding(false,true)));
  if(model==null||model.Rows==null||model.Rows.Any(x=>x==null||x.Text==null||x.Location==null||x.History==null))
   throw new IOException("工程格式无效。");
  if(sessionFile!=null&&String.Equals(path,sessionFile,StringComparison.OrdinalIgnoreCase))ClearSession();
  focus=null;proof.ItemsSource=null;
  ResetBatchState();ClearLoadedCandidates();
  current=model;projectFile=path;grid.ItemsSource=current.Rows;Btn("Export").IsEnabled=true;
  TryRestoreWorkbench(path);
  ClearProjectDirty();UpdateContextBar();
  ProgressInfo(String.IsNullOrEmpty(xpFolder)?"已打开":"已打开（补丁工作台）");
  UpdateWorkflowBanner();
 }
 static async void RunDraftStepDialog(string gameExe){
  if(busy||fetching||IsListening){Say("请先停止实时监听或等待当前任务结束。");return;}
  if(current==null||current.Rows==null||current.Rows.Count==0){Say("请先打开或生成工程。");return;}
  Flush();
  int empty=current.Rows.Count(r=>!r.Locked&&String.IsNullOrWhiteSpace(r.Target));
  if(empty==0){Page(3);UpdateWorkflowBanner();Say("当前工程已无空行，可直接开始筛选与人工修正。");return;}
  string curDirTag=DirectionTag(p.SourceLang,p.TargetLang);
  string journalOwner=gameExe;
  if(!String.IsNullOrEmpty(projectFile)){
   string mErr;
   var m=PatchWorkbench.LoadMeta(projectFile,current.Id,out mErr);
   if(m!=null&&m.SourceArchives!=null&&m.SourceArchives.Length>0){
    string arcDir=Path.GetDirectoryName(m.SourceArchives[0]);
    string libMatch=p.Games.FirstOrDefault(g=>!String.IsNullOrEmpty(g)&&String.Equals(Path.GetDirectoryName(g),arcDir,StringComparison.OrdinalIgnoreCase));
    journalOwner=libMatch;
   }
  }
  var dlg=new Window{
   Title="生成基础翻译稿",Owner=w,Width=580,SizeToContent=SizeToContent.Height,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=new SolidColorBrush(Color.FromRgb(17,27,41))
  };
  ApplyAppIcon(dlg);DevTheme.AttachEscClose(dlg);
  var sp=new StackPanel{Margin=new Thickness(18)};
  sp.Children.Add(new TextBlock{Text="当前工程还有 "+empty+" / "+current.Rows.Count+" 条未译空行",FontSize=17,FontWeight=FontWeights.Bold,Foreground=Brushes.White});
  sp.Children.Add(new TextBlock{
   Text="建议先生成一版基础译稿再人工修正；也可以跳过直接看原文。当前引擎："+ProtocolShortLabel(p.Protocol),
   Foreground=new SolidColorBrush(Color.FromRgb(161,188,214)),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,14)
  });
  int choice=0;
  var bBatch=new Button{Content="用当前引擎批量生成初稿（"+ProtocolShortLabel(p.Protocol)+"）",Background=new SolidColorBrush(Color.FromRgb(19,127,112)),HorizontalContentAlignment=HorizontalAlignment.Left,Padding=new Thickness(14,10,14,10)};
  bBatch.ToolTip="调用现有批量续翻（支持暂停和断点续跑），只翻译未锁定空行。";
  bBatch.Click+=delegate{choice=1;dlg.Close();};
  bool canPatch=!String.IsNullOrEmpty(xpFolder);
  var bPatch=new Button{Content=canPatch?"导入已有 .vnpatch 补丁回填译文":"导入已有 .vnpatch（仅 XP3 工作台可用）",Background=new SolidColorBrush(Color.FromRgb(36,108,180)),HorizontalContentAlignment=HorizontalAlignment.Left,Padding=new Thickness(14,10,14,10),IsEnabled=canPatch};
  bPatch.ToolTip="按位置、所属文件与文件哈希严格校验，把已有补丁译文填入 XP3 工作台工程。";
  bPatch.Click+=delegate{choice=2;dlg.Close();};
  var journals=String.IsNullOrEmpty(journalOwner)?new List<DiscoveredProject>():WorkflowWizard.DiscoverProjects(journalOwner,PatchWorkbench.DataRoot).Where(x=>x.Kind=="journal"&&String.Equals(x.DirectionTag??"",curDirTag,StringComparison.OrdinalIgnoreCase)).ToList();
  var bJournal=new Button{Content="用当前方向实时记录填充匹配空行（发现 "+journals.Count+" 份）",Background=new SolidColorBrush(Color.FromRgb(50,72,96)),HorizontalContentAlignment=HorizontalAlignment.Left,Padding=new Thickness(14,10,14,10),IsEnabled=journals.Count>0};
  bJournal.ToolTip="仅按当前语言方向与精确原文匹配填充空行（跨记录冲突自动跳过，绝不覆盖已有译文或锁定行）。";
  bJournal.Click+=delegate{choice=3;dlg.Close();};
  var bSkip=new Button{Content="跳过，直接进入人工校对工作台",Background=new SolidColorBrush(Color.FromRgb(70,84,102)),HorizontalContentAlignment=HorizontalAlignment.Left,Padding=new Thickness(14,10,14,10)};
  bSkip.Click+=delegate{choice=4;dlg.Close();};
  sp.Children.Add(bBatch);sp.Children.Add(bPatch);sp.Children.Add(bJournal);sp.Children.Add(bSkip);
  dlg.Content=sp;dlg.ShowDialog();
  if(choice==1){
   Page(2);SyncQuickSelectors();UpdateProofBatchSummary();UpdateWorkflowBanner();
   StartBatchTranslate();
  }else if(choice==2){
   if(String.IsNullOrEmpty(xpFolder)){Say("回填 .vnpatch 需要关联源 XP3 工作副本，请先从「补丁向导」解包 XP3。");return;}
   var pDlg=new Microsoft.Win32.OpenFileDialog{Title="选择已有 .vnpatch",Filter="差异补丁|*.vnpatch"};
   if(pDlg.ShowDialog(w)!=true)return;
   busy=true;
   try{
    var projSnap=current;string xpSnap=xpFolder;
    var items=Json().Deserialize<List<PatchFile>>(File.ReadAllText(pDlg.FileName,new UTF8Encoding(false,true)));
    var bf=await Task.Run(()=>PatchWorkbench.BackfillFromPatch(xpSnap,projSnap,items));
    Checkpoint();Page(3);UpdateWorkflowBanner();
    Say(String.Format("已回填 {0} 条（哈希不符 {1} / 缺位 {2} / 源不符 {3} / 歧义 {4}）。",bf.Matched,bf.HashMismatch,bf.MissingLocation,bf.SourceMismatch,bf.Ambiguous));
   }catch(Exception ex){Say("回填失败："+ex.Message);}
   finally{busy=false;}
  }else if(choice==3){
   try{
    var merged=new Extraction{Engine="merged-journals"};
    foreach(var j in journals){
     PatchWorkbench.RejectReparseChain(j.ProjectPath);
     var jm=Json().Deserialize<Extraction>(File.ReadAllText(j.ProjectPath,new UTF8Encoding(false,true)));
     if(jm!=null&&jm.Rows!=null)merged.Rows.AddRange(jm.Rows);
    }
    int total=WorkflowWizard.BackfillFromJournal(current,merged,Tokens);
    Checkpoint();Page(3);UpdateWorkflowBanner();
    Say("已从当前方向实时记录精确填充 "+total+" 条空行（已自动跳过冲突与锁定行）。");
   }catch(Exception ex){Say("填充失败："+ex.Message);}
  }else if(choice==4){
   Page(3);UpdateWorkflowBanner();
  }
 }
 static async void RunNewProjectFromWizard(string gameExe,string[] autoXp3s,string gameType){
  string gameDir=!String.IsNullOrEmpty(gameExe)&&File.Exists(gameExe)?Path.GetDirectoryName(gameExe):null;
  if(gameType.Contains("XP3")){
   string[] picks=autoXp3s;
   if(picks==null||picks.Length==0){
    var xpDlg=new Microsoft.Win32.OpenFileDialog{Title="选择源 XP3 脚本包（可多选，如 data.xp3 与 append_animate.xp3）",Filter="XP3 包|*.xp3",Multiselect=true,InitialDirectory=gameDir??""};
    if(xpDlg.ShowDialog(w)!=true||xpDlg.FileNames.Length==0)return;
    picks=xpDlg.FileNames;
   }
   string sigNote=WorkflowWizard.HasSigProtection(picks)?"\n注意：检测到同名 .sig 签名保护文件，本软件不会破解或绕过文件保护；仅支持导入无保护封包或已授权明文脚本。受保护游戏请改用「实时翻译」。":"";
   var msg=MessageBox.Show("将只读解包以下源 XP3 到全新隔离目录（绝不修改原游戏）：\n"+String.Join("\n",picks.Select(Path.GetFileName))+sigNote+"\n\n点击「是」立即开始解包，点击「否」手动重新选择 XP3 包。","新建 XP3 补丁工程",MessageBoxButton.YesNoCancel);
   if(msg==MessageBoxResult.Cancel)return;
   if(msg==MessageBoxResult.No){
    var xpDlg=new Microsoft.Win32.OpenFileDialog{Title="手动选择源 XP3 脚本包（可多选）",Filter="XP3 包|*.xp3",Multiselect=true,InitialDirectory=gameDir??""};
    if(xpDlg.ShowDialog(w)!=true||xpDlg.FileNames.Length==0)return;
    picks=xpDlg.FileNames;
   }
   string stamp=DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6);
   string projRoot=Path.Combine(PatchWorkbench.DataRoot,"patch-work-"+stamp);
   string workDir=Path.Combine(projRoot,"extracted");
   string projPath=Path.Combine(projRoot,"project.vnproj");
   string legacy=SelectedLegacyEncoding();
   bool created=false;
   busy=true;Say("向导：正在只读解包并合并 XP3 脚本…");
   try{
    int arcCount=0;Extraction model=null;
    await Task.Run(delegate{model=PatchWorkbench.ExtractAndMergeArchives(picks,workDir,legacy,out arcCount);});
    Atomic(projPath,Json().Serialize(model));
    PatchWorkbench.SaveMeta(projPath,new WorkbenchMeta{
     Version=1,ProjectId=model.Id,XpFolder=workDir,SourceArchives=picks,BasePatch="",LegacyEncoding=legacy??"auto",CreatedUtc=DateTime.UtcNow.ToString("o")
    });
    focus=null;proof.ItemsSource=null;ClearSession();
    ResetBatchState();ClearLoadedCandidates();
    current=model;projectFile=projPath;xpFolder=workDir;
    grid.ItemsSource=current.Rows;Btn("Export").IsEnabled=current.Rows.Count>0;
    ClearProjectDirty();UpdateContextBar();
    UpdateWorkflowBanner();
    Say("已生成新工程："+arcCount+" 个 XP3 / "+model.FilesScanned+" 份脚本 / "+model.Rows.Count+" 条。");
    created=true;
   }catch(Exception ex){
    Say("解包失败：本软件仅支持标准无保护封包（UTF-8 / UTF-16 BOM / 所选 cp932 或 gbk 编码）。如提示编码不明确请切换「旧编码回退」；若为受保护/加密封包，请改用「实时翻译」。详情："+ex.Message);
   }finally{busy=false;}
   if(created)RunDraftStepDialog(gameExe);
   return;
  }
  if(gameType.Contains("Ren’Py")||gameType.Contains("RPG Maker")||gameType.Contains("明文")){
   Extract(true,null,true);
   Say("已启动扫描，完成后前往「工程与翻译」选择批量初稿或导入记录。");
   return;
  }
  var goLive=MessageBox.Show("当前游戏类型（"+gameType+"）暂无可直接识别的明文脚本。\n- 若你已有解包后的明文目录，点「否」后再点「智能发现文本」即可自动筛查并识别对白/旁白/心声/选项；\n- 若为受保护封包，推荐点「是」跳转「实时翻译」（OCR 或 HOOK）。","未发现明文脚本",MessageBoxButton.YesNo);
  if(goLive==MessageBoxResult.Yes)Page(5);
 }
 static void RunPatchWizard(){
  if(busy||IsListening||fetching){Say("请先停止实时监听或等待当前任务结束。");return;}
  if(!ConfirmUnsavedProject())return;
  string gameExe=Selected;
  string gameType=String.IsNullOrEmpty(gameExe)?"未选择游戏":Detect(gameExe);
  string gameDir=!String.IsNullOrEmpty(gameExe)&&File.Exists(gameExe)?Path.GetDirectoryName(gameExe):null;
  var found=WorkflowWizard.DiscoverProjects(gameExe,PatchWorkbench.DataRoot);
  var autoXp3s=gameDir!=null?WorkflowWizard.DiscoverSourceXp3s(gameDir):new string[0];
  if(found.Count==0){
   if(String.IsNullOrEmpty(gameExe)){
    var q=MessageBox.Show("请先在「游戏库」选中一款游戏（自动识别类型与旧工程），或直接选择源 XP3 包建新工程。\n\n是否现在选择源 XP3 包？","补丁向导",MessageBoxButton.YesNo);
    if(q==MessageBoxResult.Yes)ImportPatchWorkbench(true);
    return;
   }
   RunNewProjectFromWizard(gameExe,autoXp3s,gameType);
   return;
  }
  var dlg=new Window{
   Title="补丁向导（检测旧工程与游戏类型）",Owner=w,Width=720,SizeToContent=SizeToContent.Height,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=new SolidColorBrush(Color.FromRgb(17,27,41))
  };
  ApplyAppIcon(dlg);DevTheme.AttachEscClose(dlg);
  var sp=new StackPanel{Margin=new Thickness(18)};
  sp.Children.Add(new TextBlock{Text="已检测到 "+found.Count+" 个可用工程 / 实时记录",FontSize=17,FontWeight=FontWeights.Bold,Foreground=Brushes.White});
  sp.Children.Add(new TextBlock{
   Text="当前游戏："+(String.IsNullOrEmpty(gameExe)?"未选定":Path.GetFileNameWithoutExtension(gameExe))+" · 类型："+gameType+(autoXp3s.Length>0?"（脚本包："+String.Join(", ",autoXp3s.Select(Path.GetFileName))+"）":"")+(WorkflowWizard.HasSigProtection(autoXp3s)?" · ⚠ 检测到 .sig 保护（不支持破解，仅支持无保护包或实时翻译）":""),
   Foreground=new SolidColorBrush(Color.FromRgb(135,212,245)),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,10)
  });
  var lb=new ListBox{Height=190,Background=new SolidColorBrush(Color.FromRgb(20,33,51)),Foreground=Brushes.White,Margin=new Thickness(0,0,0,12)};
  foreach(var item in found)lb.Items.Add(new ListBoxItem{Content=item.Summary,Tag=item,Padding=new Thickness(8,6,8,6)});
  lb.SelectedIndex=0;
  sp.Children.Add(lb);
  int action=0;DiscoveredProject picked=null;
  var bar=new WrapPanel();
  var bOpen=new Button{Content="读取选中旧工程继续",Background=new SolidColorBrush(Color.FromRgb(19,127,112)),ToolTip="打开选中的 .vnproj，并自动恢复关联的 XP3 工作副本。"};
  bOpen.Click+=delegate{var li=lb.SelectedItem as ListBoxItem;if(li==null)return;picked=li.Tag as DiscoveredProject;action=1;dlg.Close();};
  var bNew=new Button{Content="解包 / 扫描生成新工程",Background=new SolidColorBrush(Color.FromRgb(36,108,180)),ToolTip="在全新的隔离目录重新解包或扫描，不覆盖旧工程。"};
  bNew.Click+=delegate{action=2;dlg.Close();};
  var bManual=new Button{Content="手动浏览 .vnproj",Background=new SolidColorBrush(Color.FromRgb(50,72,96))};
  bManual.Click+=delegate{action=3;dlg.Close();};
  var bCancel=new Button{Content="取消",Background=new SolidColorBrush(Color.FromRgb(70,84,102))};
  bCancel.Click+=delegate{dlg.Close();};
  bar.Children.Add(bOpen);bar.Children.Add(bNew);bar.Children.Add(bManual);bar.Children.Add(bCancel);
  sp.Children.Add(bar);dlg.Content=sp;dlg.ShowDialog();
  if(action==1&&picked!=null){
   try{
    LoadProjectFileDirect(picked.ProjectPath);
    if(picked.RowsTranslated<picked.RowsTotal)RunDraftStepDialog(gameExe);
    else{Page(3);UpdateWorkflowBanner();Say("已打开工程，可直接筛选精修并导出。");}
   }catch(Exception ex){Say("打开工程失败："+ex.Message);}
  }else if(action==2){
   RunNewProjectFromWizard(gameExe,autoXp3s,gameType);
  }else if(action==3){
   OpenProjectInteractive(true);
   UpdateWorkflowBanner();
  }
 }
 static void RunSmartExportStep(){
  if(current==null||current.Rows==null||current.Rows.Count==0){Say("请先通过「补丁向导」打开或创建工程。");return;}
  if(IsActiveProjectJournal()){SubtitleAction(false);return;}
  if(!String.IsNullOrEmpty(xpFolder)){RebuildPatchWorkbench();return;}
  PatchAction(0);
 }
 static void SetupWorkflowWizard(){
  var libBtn=w.FindName("PatchWizardLib") as Button;
  if(libBtn!=null)libBtn.Click+=delegate{RunPatchWizard();};
  foreach(string suffix in new[]{"Ex","Pr","Pk"}){
   var s1=w.FindName("WizS1"+suffix) as Button;if(s1!=null)s1.Click+=delegate{Page(1);UpdateWorkflowBanner();};
   var s2=w.FindName("WizS2"+suffix) as Button;if(s2!=null)s2.Click+=delegate{Page(2);UpdateWorkflowBanner();};
   var s3=w.FindName("WizS3"+suffix) as Button;if(s3!=null)s3.Click+=delegate{Page(3);UpdateWorkflowBanner();};
   var s4=w.FindName("WizS4"+suffix) as Button;if(s4!=null)s4.Click+=delegate{Page(4);UpdateWorkflowBanner();};
  }
  UpdateWorkflowBanner();
 }
}
