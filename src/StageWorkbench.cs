using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

public class SearchHitItem {
 public string Location {get;set;}
 public string Snippet {get;set;}
 public string EncodingLabel {get;set;}
 public override string ToString(){return Location+"  ·  "+Snippet;}
}

public class FolderSearchReport {
 public int FilesSearched,EncodingSkipped,ReadErrors,DirSkipped;
 public bool Truncated;
 public List<SearchHitItem> Hits=new List<SearchHitItem>();
}

public class PrecheckReport {
 public bool IsJournal,HasXpFolder;
 public int Total,Filled,Empty,Locked,Changed,TokenErrors,KagForbidden,DuplicateLocations,EncodingErrors;
 public string MetaWarning="";
 public List<string> Samples=new List<string>();
 bool NoHardErrors {get{return Total>0&&Changed>0&&TokenErrors==0&&KagForbidden==0&&DuplicateLocations==0&&EncodingErrors==0;}}
 public bool CanPackWorkbench {get{return !IsJournal&&HasXpFolder&&NoHardErrors&&String.IsNullOrEmpty(MetaWarning);}}
 public bool CanBuildStrictPatch {get{return !IsJournal&&Empty==0&&NoHardErrors;}}
 public bool CanPackPatch {get{return CanPackWorkbench||CanBuildStrictPatch;}}
 public string FormatReport(){
  var sb=new StringBuilder();
  sb.AppendLine("=== 全量预检报告（只读行级静态校验，未修改任何文件） ===");
  sb.AppendLine(String.Format("类型：{0}  |  工作副本：{1}",IsJournal?"实时翻译记录":HasXpFolder?"XP3 补丁工作台":"普通明文工程",HasXpFolder?"已绑定":"未绑定"));
  sb.AppendLine(String.Format("总条数：{0}  |  已译：{1}  |  待译空行：{2}  |  已锁定：{3}  |  实际改动行：{4}",Total,Filled,Empty,Locked,Changed));
  sb.AppendLine(String.Format("控制符不符：{0}  |  KAG 禁用字符：{1}  |  位置重复：{2}  |  编码回写冲突：{3}",TokenErrors,KagForbidden,DuplicateLocations,EncodingErrors));
  if(!String.IsNullOrEmpty(MetaWarning))sb.AppendLine("编码清单警告："+MetaWarning);
  if(IsJournal)sb.AppendLine("结论：ℹ 实时记录仅用于「应用实时锁定字幕」，不改写或重打包游戏文件。");
  else if(CanBuildStrictPatch)sb.AppendLine("结论：✅ 校验通过，可生成严格 .vnpatch 或导出扁平 patchN.xp3（导出时将再次校验源文件哈希与位置并回读验证）。");
  else if(CanPackWorkbench)sb.AppendLine("结论：✅ XP3 工作台可安全导出（未译空行 "+Empty+" 条将保留原文）；若要生成普通严格 .vnpatch 需先补齐空行。");
  else if(Empty>0&&NoHardErrors)sb.AppendLine("结论：⚠ 普通 .vnpatch 需补齐 "+Empty+" 条空行；若为 XP3 工程请先绑定源工作副本。");
  else sb.AppendLine("结论：⚠ 存在需修复项或尚无可应用改动，请处理后再导出。");
  if(Samples.Count>0){
   sb.AppendLine("问题样例（最多 12 条）：");
   foreach(var s in Samples)sb.AppendLine("  - "+s);
  }
  return sb.ToString();
 }
}

public static class StageWorkbench {
 static readonly HashSet<string> SearchExts=new HashSet<string>(StringComparer.OrdinalIgnoreCase){".ks",".rpy",".json",".csv",".txt"};
 static readonly Regex SkipSearchDirs=new Regex(@"^(?:tl|cache|saves|bgimage\d*|fgimage\d*|evimage\d*|image\d*|voice\d*|bgm(?:info)?|se\d*|sound\d*|video\d*(?:_en)?|movie\d*|sysui\d*|rule|node_modules|\.git)$",RegexOptions.IgnoreCase);

 public static FolderSearchReport SearchUnpackedFolder(string rootDir,string keyword,string legacy,int maxHits){
  var rep=new FolderSearchReport();
  if(String.IsNullOrWhiteSpace(rootDir)||!Directory.Exists(rootDir))throw new IOException("目录不存在："+rootDir);
  if(String.IsNullOrWhiteSpace(keyword))return rep;
  if(maxHits<=0)maxHits=200;
  PatchWorkbench.RejectReparseChain(rootDir);
  string rootFull=Path.GetFullPath(rootDir);
  var dirs=new Stack<string>();
  dirs.Push(rootFull);
  while(dirs.Count>0&&!rep.Truncated){
   string cur=dirs.Pop();
   try{
    if((File.GetAttributes(cur)&FileAttributes.ReparsePoint)!=0){rep.DirSkipped++;continue;}
    foreach(string child in Directory.GetDirectories(cur)){
     if(SkipSearchDirs.IsMatch(Path.GetFileName(child))){rep.DirSkipped++;continue;}
     if((File.GetAttributes(child)&FileAttributes.ReparsePoint)!=0){rep.DirSkipped++;continue;}
     dirs.Push(child);
    }
    foreach(string fp in Directory.GetFiles(cur)){
     if(!SearchExts.Contains(Path.GetExtension(fp)))continue;
     try{
      PatchWorkbench.RejectReparseChain(fp);
      var fi=new FileInfo(fp);
      if(fi.Length>ScriptDiscovery.MaxFileBytes){rep.ReadErrors++;continue;}
      rep.FilesSearched++;
      string enc;
      string txt;
      try{txt=Extraction.DecodeText(File.ReadAllBytes(fp),legacy,out enc);}
      catch{rep.EncodingSkipped++;continue;}
      string rel=fp.Substring(rootFull.Length).TrimStart(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
      using(var sr=new StringReader(txt)){
       string line;int lineNo=0;
       while((line=sr.ReadLine())!=null){
        lineNo++;
        if(line.IndexOf(keyword,StringComparison.OrdinalIgnoreCase)<0)continue;
        if(rep.Hits.Count>=maxHits){rep.Truncated=true;return rep;}
        string snip=line.Trim();
        if(snip.Length>140)snip=snip.Substring(0,140)+"…";
        rep.Hits.Add(new SearchHitItem{Location=rel+":"+lineNo,Snippet=snip,EncodingLabel=enc});
       }
      }
     }catch{rep.ReadErrors++;}
    }
   }catch{rep.DirSkipped++;}
  }
  return rep;
 }

 public static PrecheckReport RunProjectPrecheck(Extraction project,string workDir,Func<string,string> tokensFn){
  return RunProjectPrecheck(project,workDir,false,tokensFn);
 }
 public static PrecheckReport RunProjectPrecheck(Extraction project,string workDir,bool isJournal,Func<string,string> tokensFn){
  var rep=new PrecheckReport{IsJournal=isJournal,HasXpFolder=!String.IsNullOrEmpty(workDir)&&Directory.Exists(workDir)};
  if(project==null||project.Rows==null)return rep;
  rep.Total=project.Rows.Count;
  var encMap=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  if(project.FileEncodings!=null){
   foreach(var kv in project.FileEncodings)encMap[kv.Key]=kv.Value;
  }
  if(rep.HasXpFolder){
   try{
    foreach(var kv in PatchWorkbench.LoadEncodingMeta(workDir))if(!encMap.ContainsKey(kv.Key))encMap[kv.Key]=kv.Value;
   }catch(Exception ex){rep.MetaWarning=ex.Message;}
  }
  var seenLocs=new HashSet<string>(StringComparer.Ordinal);
  foreach(var r in project.Rows){
   if(r==null)continue;
   if(r.Locked)rep.Locked++;
   if(!String.IsNullOrEmpty(r.Location)&&!seenLocs.Add(r.Location)){
    rep.DuplicateLocations++;
    if(rep.Samples.Count<12)rep.Samples.Add("位置重复："+r.Location);
   }
   if(String.IsNullOrWhiteSpace(r.Target)){rep.Empty++;continue;}
   rep.Filled++;
   if(r.Text==r.Target)continue;
   rep.Changed++;
   if(tokensFn!=null&&tokensFn(r.Text??"")!=tokensFn(r.Target)){
    rep.TokenErrors++;
    if(rep.Samples.Count<12)rep.Samples.Add("控制符不符："+r.Location);
   }
   if(r.Location!=null&&r.Location.IndexOf(".ks:",StringComparison.OrdinalIgnoreCase)>=0){
    string tr=r.Target.TrimStart();
    if(r.Target.IndexOfAny(new[]{'\r','\n','[',']'})>=0||(tr.Length>0&&";*@#".IndexOf(tr[0])>=0)){
     rep.KagForbidden++;
     if(rep.Samples.Count<12)rep.Samples.Add("KAG 禁用字符："+r.Location);
    }
   }
   string encLabel=null;
   if(r.Location!=null){
    int cut=r.Location.IndexOf("#/",StringComparison.Ordinal);
    if(cut<0)cut=r.Location.LastIndexOf(':');
    if(cut>0)encMap.TryGetValue(r.Location.Substring(0,cut),out encLabel);
   }
   if(encLabel=="cp932"||encLabel=="gbk"){
    try{Extraction.EncodeText(r.Target,encLabel);}
    catch(EncoderFallbackException){
     rep.EncodingErrors++;
     if(rep.Samples.Count<12)rep.Samples.Add("编码 "+encLabel+" 无法无损表示："+r.Location);
    }
   }
  }
  return rep;
 }

 public static string ScanBackupStatus(string rootDir){
  if(String.IsNullOrWhiteSpace(rootDir)||!Directory.Exists(rootDir))return "目标目录不存在或未绑定。";
  PatchWorkbench.RejectReparseChain(rootDir);
  string rootFull=Path.GetFullPath(rootDir);
  var found=new List<string>();
  int skippedDirs=0;
  var dirs=new Stack<string>();
  dirs.Push(rootFull);
  while(dirs.Count>0&&found.Count<500){
   string cur=dirs.Pop();
   try{
    if((File.GetAttributes(cur)&FileAttributes.ReparsePoint)!=0){skippedDirs++;continue;}
    foreach(string child in Directory.GetDirectories(cur)){
     if(SkipSearchDirs.IsMatch(Path.GetFileName(child))){skippedDirs++;continue;}
     if((File.GetAttributes(child)&FileAttributes.ReparsePoint)!=0){skippedDirs++;continue;}
     dirs.Push(child);
    }
    foreach(string fp in Directory.GetFiles(cur,"*.vn-original")){
     found.Add(fp.Substring(rootFull.Length).TrimStart(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar));
     if(found.Count>=500)break;
    }
   }catch{skippedDirs++;}
  }
  var sb=new StringBuilder();
  sb.AppendLine("目录："+rootFull);
  sb.AppendLine("发现 .vn-original 备份文件："+found.Count+(found.Count>=500?"+":"")+" 个（跳过目录 "+skippedDirs+"）");
  if(found.Count==0){
   sb.AppendLine(skippedDirs>0
    ?"已扫描可访问目录未发现 .vn-original（跳过 "+skippedDirs+" 个目录，未能完整检查）。"
    :"当前目录处于未安装明文差异补丁的干净状态（或尚未在本软件执行安装）。");
  }else{
   foreach(var f in found.Take(10))sb.AppendLine("  - "+f);
   if(found.Count>10)sb.AppendLine("  …共 "+found.Count+" 个备份");
   sb.AppendLine("如需还原，请使用上方「校验并恢复原版」并选择对应的 .vnpatch。");
  }
  return sb.ToString();
 }
}

partial class App {
 static DataGrid projectRowsGrid;
 static int unpackSearchSeq;
 static string lastPackOutDir="";
 internal static void OpenSmartExtractFromWorkshop(string dir){
  if(String.IsNullOrWhiteSpace(dir)||!Directory.Exists(dir))return;
  if(w!=null)w.Dispatcher.BeginInvoke(new Action(delegate{
   if(busy||IsListening||fetching){Say("请先停止实时监听或等待当前任务结束。");return;}
   w.Activate();
   Page(1);
   if(currentPage!=1)return;
   lastUnpackSearchDir=dir;
   OpenSmartExtractDialogWithDir(dir);
  }));
 }
 static void SetLastPackOutDir(string dir){
  lastPackOutDir=dir??"";
  var b=w!=null?w.FindName("PackOpenOutDirBtn") as Button:null;
  if(b!=null)b.IsEnabled=!String.IsNullOrEmpty(lastPackOutDir)&&Directory.Exists(lastPackOutDir);
 }
 static void RefreshStagePanels(){
  if(w==null)return;
  bool hasProj=current!=null&&current.Rows!=null&&current.Rows.Count>0;
  if(projectRowsGrid!=null){
   projectRowsGrid.ItemsSource=hasProj?current.Rows:null;
   if(hasProj)projectRowsGrid.Items.Refresh();
  }
  var pi=w.FindName("ProjectStageInfo") as TextBlock;
  if(pi!=null){
   if(!hasProj)pi.Text="尚未加载工程：请先在「解包与搜索」扫描/导入，或点击上方「导入补丁工作台」/「打开工程」。";
   else{
    var ds=PatchWorkbench.CountDraftSummary(current,"",batchFailed);
    string encDist=current.FileEncodings!=null&&current.FileEncodings.Count>0
     ?" · 编码 "+String.Join(", ",current.FileEncodings.Values.GroupBy(x=>x).OrderByDescending(g=>g.Count()).Select(g=>g.Key+":"+g.Count()))
     :"";
    pi.Text=String.Format("当前工程：{0}  ·  {1}  ·  总 {2} / 已译 {3} / 空行 {4} / 锁定 {5}{6}{7}",
     projectFile!=null?Path.GetFileName(projectFile):"未保存内存工程",
     current.Engine,ds.Total,ds.Filled,ds.Empty,ds.Locked,
     String.IsNullOrEmpty(xpFolder)?"":" · 已绑 XP3 工作副本",encDist);
   }
  }
  var ps=w.FindName("PackStatus") as TextBlock;
  if(ps!=null){
   if(!hasProj)ps.Text="尚未加载工程：请先完成「工程与翻译」并保存工程，再执行全量预检与重打包。";
   else{
    var ds=PatchWorkbench.CountDraftSummary(current,"",batchFailed);
    string mode=IsActiveProjectJournal()?"实时记录（仅支持应用实时锁定字幕，不改游戏文件）":
     !String.IsNullOrEmpty(xpFolder)?"XP3 工作台（可导出扁平 patchN.xp3 并自动回读校验）":
     "普通明文工程（可导出 .vnpatch 并备份/还原验证）";
    ps.Text=String.Format("当前工程：{0}  ·  模式：{1}\n统计：总 {2} / 已译 {3} / 未译空行 {4} / 已锁定 {5}  ·  关联工作副本：{6}",
     projectFile!=null?Path.GetFileName(projectFile):"未保存（建议先保存）",mode,
     ds.Total,ds.Filled,ds.Empty,ds.Locked,String.IsNullOrEmpty(xpFolder)?"无":xpFolder);
   }
  }
 }
 static void AppendPackLog(string text){
  var box=w!=null?w.FindName("PackLog") as TextBox:null;
  if(box==null)return;
  string entry="["+DateTime.Now.ToString("HH:mm:ss")+"] "+RedactForLog(text.TrimEnd());
  string prev=box.Text??"";
  if(prev.StartsWith("等待操作："))prev="";
  string combined=prev.Length==0?entry:(prev+"\n\n"+entry);
  if(combined.Length>24576){
   int tailStart=combined.Length-20000;
   int cut=combined.IndexOf('\n',tailStart);
   if(cut>=0&&cut+1<combined.Length){
    combined="…（早期日志已截断）\n\n"+combined.Substring(cut+1);
   }else{
    int entryStart=combined.LastIndexOf("\n\n",Math.Max(0,tailStart));
    if(entryStart>=0&&combined.Length-(entryStart+2)<=24000){
     combined="…（早期日志已截断）\n\n"+combined.Substring(entryStart+2);
    }else{
     combined="…（早期日志及超长单行前部已截断，仅保留尾部）\n\n"+combined.Substring(tailStart);
    }
   }
  }
  box.Text=combined;
  box.ScrollToEnd();
 }
 static void SetupStageWorkbench(){
  projectRowsGrid=w.FindName("ProjectRowsGrid") as DataGrid;
  var pOut=w.FindName("PackOpenOutDirBtn") as Button;if(pOut!=null)pOut.Click+=delegate{if(!String.IsNullOrEmpty(lastPackOutDir)&&Directory.Exists(lastPackOutDir))OpenPathInExplorer(lastPackOutDir);};
  var pCpy=w.FindName("PackLogCopyBtn") as Button;if(pCpy!=null)pCpy.Click+=delegate{var b=w.FindName("PackLog") as TextBox;if(b!=null&&!String.IsNullOrEmpty(b.Text)&&!b.Text.StartsWith("等待操作：")){try{Clipboard.SetText(b.Text);ShowToast("已复制打包日志","Ok");}catch{}}};
  var pClr=w.FindName("PackLogClearBtn") as Button;if(pClr!=null)pClr.Click+=delegate{var b=w.FindName("PackLog") as TextBox;if(b!=null)b.Text="等待操作：日志已清空。";};
  var gp=w.FindName("GoProjectBtn") as Button;if(gp!=null)gp.Click+=delegate{Page(2);};
  var gk=w.FindName("GoPackBtn") as Button;if(gk!=null)gk.Click+=delegate{Page(4);};
  var g1p=w.FindName("GoUnpackFromProj") as Button;if(g1p!=null)g1p.Click+=delegate{Page(1);};
  var g2p=w.FindName("WizS2Pj") as Button;if(g2p!=null)g2p.Click+=delegate{Page(2);};
  var g3p=w.FindName("GoProofFromProj") as Button;if(g3p!=null)g3p.Click+=delegate{Page(3);};
  var g4p=w.FindName("GoPackFromProj") as Button;if(g4p!=null)g4p.Click+=delegate{Page(4);};
  var oaw=w.FindName("OpenArchiveWorkshop") as Button;if(oaw!=null)oaw.Click+=delegate{
   string init=!String.IsNullOrEmpty(xpFolder)&&Directory.Exists(xpFolder)?xpFolder:!String.IsNullOrEmpty(Selected)&&File.Exists(Selected)?Path.GetDirectoryName(Selected):"";
   OpenArchiveWorkshopSingleton(init);
  };
  var obk=w.FindName("OpenBlueKiri") as Button;if(obk!=null)obk.Click+=delegate{OpenBlueKiriSingleton();};
  var obkp=w.FindName("OpenBlueKiriProj") as Button;if(obkp!=null)obkp.Click+=delegate{OpenBlueKiriSingleton();};
  if(projectRowsGrid!=null){
   projectRowsGrid.MouseDoubleClick+=delegate{
    var seg=projectRowsGrid.SelectedItem as Segment;
    if(seg==null||busy)return;
    Page(3,false);
    JumpProofToSegment(seg);
   };
  }
  var prevBox=w.FindName("UnpackPreviewBox") as TextBox;
  grid.SelectionChanged+=delegate{
   if(prevBox==null||grid.Visibility!=Visibility.Visible)return;
   var seg=grid.SelectedItem as Segment;
   prevBox.Text=seg==null?"":(seg.Text??"");
  };
  var wdb=w.FindName("WizDraftBtn") as Button;if(wdb!=null)wdb.Click+=delegate{RunDraftStepDialog(Selected);};
  var sb=w.FindName("UnpackSearchBtn") as Button;
  var spick=w.FindName("UnpackPickDirBtn") as Button;
  var sc=w.FindName("UnpackSearchClear") as Button;
  var sbox=w.FindName("UnpackSearchBox") as TextBox;
  var sscope=w.FindName("UnpackSearchScope") as ComboBox;
  var shint=w.FindName("UnpackSearchHint") as TextBlock;
  var slist=w.FindName("UnpackSearchList") as ListBox;
  Action pickSearchDir=()=>{
   var fbd=new System.Windows.Forms.FolderBrowserDialog{Description="选择已解包/无保护的明文目录（仅只读搜索，自动记忆）",ShowNewFolderButton=false};
   string init=!String.IsNullOrEmpty(lastUnpackSearchDir)&&Directory.Exists(lastUnpackSearchDir)?lastUnpackSearchDir:!String.IsNullOrEmpty(xpFolder)&&Directory.Exists(xpFolder)?xpFolder:!String.IsNullOrEmpty(Selected)&&File.Exists(Selected)?Path.GetDirectoryName(Selected):"";
   if(!String.IsNullOrEmpty(init)&&Directory.Exists(init))fbd.SelectedPath=init;
   if(fbd.ShowDialog()==System.Windows.Forms.DialogResult.OK&&!String.IsNullOrWhiteSpace(fbd.SelectedPath)){
    unpackSearchSeq++;
    lastUnpackSearchDir=fbd.SelectedPath;
    if(slist!=null){slist.ItemsSource=null;if(slist.Visibility==Visibility.Visible&&prevBox!=null)prevBox.Clear();}
    if(shint!=null)shint.Text="当前搜索目录："+lastUnpackSearchDir+"（已清空旧结果）";
   }
  };
  if(spick!=null)spick.Click+=delegate{pickSearchDir();};
  if(slist!=null){
   slist.SelectionChanged+=delegate{
    if(prevBox==null||slist.Visibility!=Visibility.Visible)return;
    var hit=slist.SelectedItem as SearchHitItem;
    prevBox.Text=hit==null?"":("[搜索命中 · "+hit.EncodingLabel+"] "+hit.Location+"\n"+hit.Snippet);
   };
   slist.MouseDoubleClick+=delegate{
    var hit=slist.SelectedItem as SearchHitItem;
    if(hit==null||String.IsNullOrEmpty(lastUnpackSearchDir))return;
    int col=hit.Location.LastIndexOf(':');
    string rel=col>0?hit.Location.Substring(0,col):hit.Location;
    string full=Path.Combine(lastUnpackSearchDir,rel);
    if(File.Exists(full))OpenPathInExplorer(full);
   };
  }
  if(sbox!=null&&sb!=null){
   sbox.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter&&sb.IsEnabled){e.Handled=true;sb.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}};
  }
  if(sb!=null&&sbox!=null&&shint!=null&&slist!=null){
   sb.Click+=async delegate{
    string kw=sbox.Text??"";
    if(String.IsNullOrWhiteSpace(kw)){shint.Text="请输入搜索关键词。";return;}
    int mode=sscope!=null?sscope.SelectedIndex:0;
    if(mode==0){
     unpackSearchSeq++;
     if(current==null||current.Rows==null||current.Rows.Count==0){shint.Text="当前列表为空，请先解包/扫描，或切换为「指定明文目录」。";return;}
     var matched=current.Rows.Where(r=>String.Join(" ",r.Location,r.Role,r.Text,r.Target).IndexOf(kw,StringComparison.OrdinalIgnoreCase)>=0).ToList();
     grid.ItemsSource=matched;
     slist.Visibility=Visibility.Collapsed;grid.Visibility=Visibility.Visible;
     if(prevBox!=null){var seg=grid.SelectedItem as Segment;prevBox.Text=seg==null?"":(seg.Text??"");}
     shint.Text="在当前列表中命中 "+matched.Count+" / "+current.Rows.Count+" 条。";
     return;
    }
    if(String.IsNullOrEmpty(lastUnpackSearchDir)||!Directory.Exists(lastUnpackSearchDir)){
     pickSearchDir();
     if(String.IsNullOrEmpty(lastUnpackSearchDir)||!Directory.Exists(lastUnpackSearchDir))return;
    }
    string dir=lastUnpackSearchDir,legacy=SelectedLegacyEncoding();
    int mySeq=++unpackSearchSeq;
    sb.IsEnabled=false;shint.Text="正在只读搜索明文目录…";
    try{
     var rep=await Task.Run(()=>StageWorkbench.SearchUnpackedFolder(dir,kw,legacy,200));
     if(mySeq!=unpackSearchSeq)return;
     slist.ItemsSource=rep.Hits;slist.Visibility=Visibility.Visible;grid.Visibility=Visibility.Collapsed;
     if(rep.Hits.Count>0)slist.SelectedIndex=0;else if(prevBox!=null)prevBox.Text="";
     shint.Text=String.Format("目录 {0}：已搜索 {1} 个文件，命中 {2} 条{3}（编码跳过 {4} / 异常 {5} / 跳过目录 {6}）· 双击结果定位文件。",Path.GetFileName(dir.TrimEnd('\\','/')),rep.FilesSearched,rep.Hits.Count,rep.Truncated?"（超过 200 条已截断）":"",rep.EncodingSkipped,rep.ReadErrors,rep.DirSkipped);
    }catch(Exception ex){if(mySeq==unpackSearchSeq)shint.Text="搜索失败："+ex.Message;}
    finally{sb.IsEnabled=true;}
   };
  }
  if(sc!=null&&sbox!=null&&shint!=null&&slist!=null){
   sc.Click+=delegate{
    unpackSearchSeq++;
    sbox.Clear();slist.ItemsSource=null;slist.Visibility=Visibility.Collapsed;
    grid.Visibility=Visibility.Visible;
    grid.ItemsSource=current!=null?current.Rows:null;
    if(prevBox!=null){var seg=grid.SelectedItem as Segment;prevBox.Text=seg==null?"":(seg.Text??"");}
    shint.Text=String.IsNullOrEmpty(lastUnpackSearchDir)?"已清空搜索。":("已清空搜索（已记忆目录："+lastUnpackSearchDir+"）。");
   };
  }
  var pc=w.FindName("PackPrecheck") as Button;
  if(pc!=null)pc.Click+=async delegate{
   if(busy){Say("批量翻译进行中，请先暂停。");return;}
   if(current==null||current.Rows==null||current.Rows.Count==0){AppendPackLog("请先打开或制作工程，再执行全量预检。");return;}
   Flush();
   var projRef=current;
   var projSnap=Json().Deserialize<Extraction>(Json().Serialize(current));
   string workSnap=xpFolder;
   bool isJ=IsActiveProjectJournal();
   pc.IsEnabled=false;
   try{
    var rep=await Task.Run(()=>StageWorkbench.RunProjectPrecheck(projSnap,workSnap,isJ,Tokens));
    if(!Object.ReferenceEquals(current,projRef))return;
    AppendPackLog(rep.FormatReport());
    Say(rep.IsJournal?"实时记录预检完成（仅限字幕覆盖）。":rep.CanPackPatch?"全量预检通过，可按报告建议导出。":"全量预检发现待处理项，请查看日志。");
   }catch(Exception ex){AppendPackLog("预检失败："+ex.Message);}
   finally{pc.IsEnabled=true;}
  };
  var vb=w.FindName("PackVerifyBackup") as Button;
  if(vb!=null)vb.Click+=async delegate{
   string target=!String.IsNullOrEmpty(xpFolder)&&Directory.Exists(xpFolder)?xpFolder:!String.IsNullOrEmpty(Selected)&&File.Exists(Selected)?Path.GetDirectoryName(Selected):"";
   if(String.IsNullOrEmpty(target)){
    var fbd=new System.Windows.Forms.FolderBrowserDialog{Description="选择要检查 .vn-original 备份状态的明文目录",ShowNewFolderButton=false};
    if(fbd.ShowDialog()!=System.Windows.Forms.DialogResult.OK||String.IsNullOrWhiteSpace(fbd.SelectedPath))return;
    target=fbd.SelectedPath;
   }
   vb.IsEnabled=false;
   try{
    string msg=await Task.Run(()=>StageWorkbench.ScanBackupStatus(target));
    AppendPackLog(msg);Say("已检查备份状态。");
   }catch(Exception ex){AppendPackLog("检查失败："+ex.Message);}
   finally{vb.IsEnabled=true;}
  };
  RefreshStagePanels();
 }
}
