using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

public class DiscoveredScript {
 public bool Selected {get;set;}
 public bool Recommended {get;set;}
 public bool IsExcludedHint {get;set;}
 public bool IsEngineConfig {get;set;}
 public bool Referenced {get;set;}
 public bool IsEntry {get;set;}
 public bool IsRpgData {get;set;}
 public int Score {get;set;}
 public long SizeBytes {get;set;}
 public int DialogueRows {get;set;}
 public int SpeechCount {get;set;}
 public int NarrationCount {get;set;}
 public int ThoughtCount {get;set;}
 public int ChoiceCount {get;set;}
 public int FilteredCount {get;set;}
 public int DensityPct {get;set;}
 public string FullPath {get;set;}
 public string RelativePath {get;set;}
 public string Ext {get;set;}
 public string EncodingLabel {get;set;}
 public string TopSpeakers {get;set;}
 public string Error {get;set;}
 public List<string> PreviewLines {get;set;}
 public string StatusTag {
  get{
   if(!String.IsNullOrEmpty(Error))return "异常";
   if(IsEngineConfig)return "配置跳过";
   if(IsExcludedHint)return "疑似非目标";
   if(DialogueRows==0)return "无对白";
   if(IsEntry)return "入口 · 推荐";
   if(Referenced&&Recommended)return "已引用 · 推荐";
   if(Recommended)return "推荐(未见引用)";
   if(Referenced)return "已引用";
   return "低分待确认";
  }
 }
 public string ElementBreakdown {
  get{
   return String.Format("共{0} | 话{1} 旁{2} 心{3} 选{4}",DialogueRows,SpeechCount,NarrationCount,ThoughtCount,ChoiceCount);
  }
 }
 public string DensityLabel {get{return DensityPct+"%";}}
 public DiscoveredScript(){
  FullPath="";RelativePath="";Ext="";EncodingLabel="";TopSpeakers="";Error="";
  PreviewLines=new List<string>();
 }
}

public class DiscoveryReport {
 public string RootDir {get;set;}
 public int MediaSkipped {get;set;}
 public int TjsSkipped {get;set;}
 public int DirSkipped {get;set;}
 public bool Truncated {get;set;}
 public List<DiscoveredScript> Scripts {get;set;}
 public int RecommendedCount {get{return Scripts.Count(s=>s.Recommended);}}
 public int TotalDialogue {get{return Scripts.Where(s=>s.Selected).Sum(s=>s.DialogueRows);}}
 public int TotalSpeech {get{return Scripts.Where(s=>s.Selected).Sum(s=>s.SpeechCount);}}
 public int TotalNarration {get{return Scripts.Where(s=>s.Selected).Sum(s=>s.NarrationCount);}}
 public int TotalThought {get{return Scripts.Where(s=>s.Selected).Sum(s=>s.ThoughtCount);}}
 public int TotalChoice {get{return Scripts.Where(s=>s.Selected).Sum(s=>s.ChoiceCount);}}
 public DiscoveryReport(){RootDir="";Scripts=new List<DiscoveredScript>();}
}

public static class ScriptDiscovery {
 public const int MaxFiles=2000;
 public const long MaxFileBytes=32L*1024*1024;
 static readonly HashSet<string> TextExts=new HashSet<string>(StringComparer.OrdinalIgnoreCase){".ks",".rpy",".json",".csv",".txt"};
 static readonly HashSet<string> MediaExts=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
  ".png",".jpg",".jpeg",".bmp",".tlg",".webp",".gif",".psd",
  ".ogg",".wav",".mp3",".flac",".m4a",".opus",".wma",
  ".mp4",".wmv",".ogv",".mpg",".mpeg",".avi",".mkv",".webm",
  ".ttf",".otf",".ttc",".woff",".woff2",".dll",".exe",".bin",".pak",".xp3",".rpa",".rpyc",".rpyb"
 };
 static readonly Regex SkipDirRx=new Regex(@"^(?:tl|cache|saves|bgimage\d*|fgimage\d*|evimage\d*|image\d*|voice\d*|bgm(?:info)?|se\d*|sound\d*|video\d*(?:_en)?|movie\d*|sysui\d*|rule|node_modules|\.git)$",RegexOptions.IgnoreCase);
 static readonly Regex ExcludeHintRx=new Regex(@"(?:^|[\\/])(?:[^\\/]*_en(?:_[a-z]{2})?|en|test\d*|debug\d*|demo\d*|bak\d*|backup[^\\/]*|old\d*|readme|credits)(?:[\\/.]|$)|(?:readme|credits|changelog|license)\.(?:txt|md|json)$",RegexOptions.IgnoreCase);
 static readonly Regex EntryNameRx=new Regex(@"^(?:first|title|start|main|opening)\.ks$|^script\.rpy$|^System\.json$|^Map001\.json$",RegexOptions.IgnoreCase);
 static readonly Regex RpgDialogueJsonRx=new Regex(@"^(?:Map\d+|CommonEvents|Troops|Actors|Classes|Skills|Items|Weapons|Armors|Enemies|States)\.json$",RegexOptions.IgnoreCase);
 static readonly Regex RpgConfigJsonRx=new Regex(@"^(?:System|Animations|Tilesets|MapInfos)\.json$",RegexOptions.IgnoreCase);
 static readonly Regex ChoiceTagRx=new Regex(@"^\[(?:link|glink|select)\b",RegexOptions.IgnoreCase);
 static readonly Regex LenticularSpeakerRx=new Regex(@"^【([^【】\r\n]{1,16})】(.*)$");
 static readonly Regex QuoteSpeakerRx=new Regex(@"^([^\s「『」』“”【】()（）：:。！？，,!?；;]{1,16})[「『]");
 static readonly Regex KsStorageRefRx=new Regex(@"(?:storage|file)\s*=\s*[""']?([^""'\s\]>]{1,180}?\.ks)\b",RegexOptions.IgnoreCase,TimeSpan.FromSeconds(1));
 static readonly Regex RpyLabelRx=new Regex(@"^[ \t]*label[ \t]+([A-Za-z_]\w*)[ \t]*:",RegexOptions.Multiline,TimeSpan.FromSeconds(1));
 static readonly Regex RpyJumpRx=new Regex(@"\b(?:jump|call)[ \t]+([A-Za-z_]\w*)\b",RegexOptions.None,TimeSpan.FromSeconds(1));

 static int CountLinguisticChars(string s){
  if(String.IsNullOrEmpty(s))return 0;
  int n=0;
  for(int i=0;i<s.Length;i++){
   char c=s[i];
   if(Char.IsLetter(c)||(c>=0x3040&&c<=0x30FF)||(c>=0x4E00&&c<=0x9FFF)||(c>=0xAC00&&c<=0xD7AF))n++;
  }
  return n;
 }
 static int CountNonWhitespace(string s){
  if(String.IsNullOrEmpty(s))return 0;
  int n=0;
  for(int i=0;i<s.Length;i++)if(!Char.IsWhiteSpace(s[i]))n++;
  return n;
 }
 static string SafeRefFileName(string raw){
  if(String.IsNullOrWhiteSpace(raw))return "";
  string norm=raw.Replace('/','\\').Trim();
  if(norm.IndexOfAny(Path.GetInvalidPathChars())>=0)return "";
  int slash=norm.LastIndexOf('\\');
  string leaf=slash>=0?norm.Substring(slash+1):norm;
  if(leaf.Length==0||leaf.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return "";
  return leaf;
 }
 public static bool IsOuterWrapped(string s,char open,char close){
  if(String.IsNullOrEmpty(s)||s.Length<4||s[0]!=open||s[s.Length-1]!=close)return false;
  int depth=0;
  for(int i=0;i<s.Length;i++){
   char c=s[i];
   if(c==open)depth++;
   else if(c==close){
    depth--;
    if(depth==0&&i<s.Length-1)return false;
    if(depth<0)return false;
   }
  }
  return depth==0&&s.Substring(1,s.Length-2).Trim().Length>=2;
 }
 public static bool IsThoughtWrapped(string s){
  if(String.IsNullOrWhiteSpace(s))return false;
  string t=s.Trim();
  return IsOuterWrapped(t,'（','）')||IsOuterWrapped(t,'(',')');
 }
 public static string ClassifyKagRole(string currentSpeaker,string prevTag,string trimmedSeg){
  return ClassifyKagRole(currentSpeaker,prevTag,false,trimmedSeg);
 }
 public static string ClassifyKagRole(string currentSpeaker,string prevTag,bool inChoice,string trimmedSeg){
  if(inChoice||(!String.IsNullOrEmpty(prevTag)&&ChoiceTagRx.IsMatch(prevTag.Trim())))return "选项";
  string sp=String.IsNullOrWhiteSpace(currentSpeaker)?"旁白":currentSpeaker.Trim();
  string t=(trimmedSeg??"").Trim();
  if(sp!="旁白"){
   if(IsThoughtWrapped(t))return sp+"·心声";
   return sp;
  }
  var ml=LenticularSpeakerRx.Match(t);
  if(ml.Success){
   string who=ml.Groups[1].Value.Trim();
   string rest=ml.Groups[2].Value.Trim();
   if(who.Length>0&&who.IndexOfAny(new[]{'。','！','？','，',',','!','?','；',';'})<0){
    if(IsThoughtWrapped(rest))return who+"·心声";
    return who;
   }
  }
  var mq=QuoteSpeakerRx.Match(t);
  if(mq.Success)return mq.Groups[1].Value.Trim();
  if(t.StartsWith("「")||t.StartsWith("『")||t.StartsWith("“"))return "对白";
  if(IsThoughtWrapped(t))return "心声";
  return "旁白";
 }
 public static string ClassifyRowKind(Segment r){
  if(r==null)return "旁白";
  string role=(r.Role??"").Trim();
  string text=(r.Text??"").Trim();
  if(role=="选项")return "选项";
  if(role=="心声"||role.EndsWith("·心声",StringComparison.Ordinal)||IsThoughtWrapped(text))return "心声";
  if(role=="旁白"||role=="滚动文本"||role=="文本"||role=="单元格"||role==""){
   if(text.StartsWith("「")||text.StartsWith("『")||text.StartsWith("“"))return "对白";
   return "旁白";
  }
  return "对白";
 }
 static bool IsGenericRole(string role){
  return String.IsNullOrWhiteSpace(role)||role=="旁白"||role=="对白"||role=="选项"||role=="心声"||role=="文本"||role=="滚动文本"||role=="单元格";
 }
 static bool HasRpgSystemSibling(string filePath){
  string dir=Path.GetDirectoryName(filePath);
  return !String.IsNullOrEmpty(dir)&&File.Exists(Path.Combine(dir,"System.json"));
 }
 static string NormalizeRel(string rootFull,string path){
  string pFull=Path.GetFullPath(path);
  return pFull.Substring(rootFull.Length).TrimStart(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
 }
 public static DiscoveryReport AnalyzeDirectory(string rootDir,string legacy){
  if(String.IsNullOrWhiteSpace(rootDir)||!Directory.Exists(rootDir))
   throw new IOException("目录不存在："+rootDir);
  PatchWorkbench.RejectReparseChain(rootDir);
  string rootFull=Path.GetFullPath(rootDir);
  var report=new DiscoveryReport{RootDir=rootFull};
  var files=new List<string>();
  var dirs=new Stack<string>();
  dirs.Push(rootFull);
  while(dirs.Count>0&&!report.Truncated){
   string cur=dirs.Pop();
   try{
    if((File.GetAttributes(cur)&FileAttributes.ReparsePoint)!=0){report.DirSkipped++;continue;}
    foreach(string child in Directory.GetDirectories(cur)){
     string dn=Path.GetFileName(child);
     if(SkipDirRx.IsMatch(dn)){report.DirSkipped++;continue;}
     if((File.GetAttributes(child)&FileAttributes.ReparsePoint)!=0){report.DirSkipped++;continue;}
     dirs.Push(child);
    }
    foreach(string fp in Directory.GetFiles(cur)){
     string ext=Path.GetExtension(fp);
     if(MediaExts.Contains(ext)){report.MediaSkipped++;continue;}
     if(String.Equals(ext,".tjs",StringComparison.OrdinalIgnoreCase)){report.TjsSkipped++;continue;}
     if(!TextExts.Contains(ext))continue;
     if(files.Count>=MaxFiles){report.Truncated=true;break;}
     files.Add(fp);
    }
   }catch{report.DirSkipped++;}
  }
  files.Sort(StringComparer.OrdinalIgnoreCase);

  var ksByName=new Dictionary<string,List<DiscoveredScript>>(StringComparer.OrdinalIgnoreCase);
  var ksByRel=new Dictionary<string,DiscoveredScript>(StringComparer.OrdinalIgnoreCase);
  var rpyLabelOwners=new Dictionary<string,List<DiscoveredScript>>(StringComparer.Ordinal);
  var outKsRefs=new Dictionary<DiscoveredScript,HashSet<string>>();
  var outRpyJumps=new Dictionary<DiscoveredScript,HashSet<string>>();

  foreach(string fp in files){
   string rel=NormalizeRel(rootFull,fp);
   string ext=Path.GetExtension(fp).ToLowerInvariant();
   string name=Path.GetFileName(fp);
   var item=new DiscoveredScript{
    FullPath=fp,RelativePath=rel,Ext=ext,
    IsExcludedHint=ExcludeHintRx.IsMatch(rel),
    IsEntry=EntryNameRx.IsMatch(name)
   };
   try{
    PatchWorkbench.RejectReparseChain(fp);
    var fi=new FileInfo(fp);
    item.SizeBytes=fi.Length;
    if(fi.Length>MaxFileBytes){item.Error="超过单文件 32 MB 限制";report.Scripts.Add(item);continue;}
    if(ext==".json"&&HasRpgSystemSibling(fp)){
     if(RpgConfigJsonRx.IsMatch(name)){item.IsEngineConfig=true;report.Scripts.Add(item);continue;}
     if(RpgDialogueJsonRx.IsMatch(name))item.IsRpgData=true;
    }
    byte[] rawBytes=File.ReadAllBytes(fp);
    string enc;
    string decoded=Extraction.DecodeText(rawBytes,legacy,out enc);
    item.EncodingLabel=enc;
    if(!item.IsExcludedHint&&(ext==".ks"||ext==".rpy")){
     try{
      if(ext==".ks"){
       var refs=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
       foreach(string line in Extraction.SplitLines(decoded)){
        string lt=line.TrimStart();
        if(lt.StartsWith(";")||lt.StartsWith("//"))continue;
        foreach(Match m in KsStorageRefRx.Matches(line)){
         string rNorm=m.Groups[1].Value.Replace('/','\\').Trim();
         if(rNorm.Length>0&&rNorm.IndexOfAny(Path.GetInvalidPathChars())<0)refs.Add(rNorm);
        }
       }
       if(refs.Count>0)outKsRefs[item]=refs;
      }else{
       foreach(Match lm in RpyLabelRx.Matches(decoded)){
        string lbl=lm.Groups[1].Value;
        List<DiscoveredScript> owners;
        if(!rpyLabelOwners.TryGetValue(lbl,out owners)){owners=new List<DiscoveredScript>();rpyLabelOwners[lbl]=owners;}
        if(!owners.Contains(item))owners.Add(item);
       }
       var jumps=new HashSet<string>(StringComparer.Ordinal);
       foreach(string line in Extraction.SplitLines(decoded)){
        if(line.TrimStart().StartsWith("#"))continue;
        foreach(Match jm in RpyJumpRx.Matches(line))jumps.Add(jm.Groups[1].Value);
       }
       if(jumps.Count>0)outRpyJumps[item]=jumps;
      }
     }catch{}
    }
    var ex=new Extraction();
    ex.Read(fp,rel,item.IsRpgData,legacy);
    if(ex.Errors.Count>0){item.Error=ex.Errors[0];report.Scripts.Add(item);continue;}
    item.DialogueRows=ex.Rows.Count;
    item.FilteredCount=ex.FilteredCandidates;
    int lingChars=0;
    var speakers=new Dictionary<string,int>(StringComparer.Ordinal);
    foreach(var r in ex.Rows){
     string kind=ClassifyRowKind(r);
     if(kind=="选项")item.ChoiceCount++;
     else if(kind=="心声")item.ThoughtCount++;
     else if(kind=="对白")item.SpeechCount++;
     else item.NarrationCount++;
     string cleanRole=(r.Role??"").Replace("·心声","");
     if(!IsGenericRole(cleanRole)){
      int c;speakers.TryGetValue(cleanRole,out c);speakers[cleanRole]=c+1;
     }
     lingChars+=CountLinguisticChars(r.Text);
     if(item.PreviewLines.Count<12){
      string snippet=r.Text??"";
      if(snippet.Length>120)snippet=snippet.Substring(0,120)+"…";
      item.PreviewLines.Add("["+kind+(IsGenericRole(r.Role)?"":":"+r.Role)+"] "+snippet);
     }
    }
    int totalNonWs=Math.Max(1,CountNonWhitespace(decoded));
    item.DensityPct=Math.Min(100,(int)Math.Round(lingChars*100.0/totalNonWs));
    item.TopSpeakers=String.Join("、",speakers.OrderByDescending(kv=>kv.Value).Take(3).Select(kv=>kv.Key));
    if(ext==".ks"){
     ksByRel[rel]=item;
     List<DiscoveredScript> bucket;
     if(!ksByName.TryGetValue(name,out bucket)){bucket=new List<DiscoveredScript>();ksByName[name]=bucket;}
     bucket.Add(item);
    }
   }catch(Exception ex){
    item.Error=ex.Message;
   }
   report.Scripts.Add(item);
  }

  // Resolve read-only entry / call-chain references from non-excluded scripts (no raw text kept in memory)
  foreach(var item in report.Scripts){
   if(item.IsEntry&&!item.IsExcludedHint)item.Referenced=true;
  }
  foreach(var kv in outKsRefs){
   foreach(string refStr in kv.Value){
    DiscoveredScript relHit;
    if(ksByRel.TryGetValue(refStr,out relHit)){
     if(!ReferenceEquals(relHit,kv.Key))relHit.Referenced=true;
     continue;
    }
    string leaf=SafeRefFileName(refStr);
    if(leaf.Length==0)continue;
    List<DiscoveredScript> hits;
    if(ksByName.TryGetValue(leaf,out hits)&&hits.Count==1){
     if(!ReferenceEquals(hits[0],kv.Key))hits[0].Referenced=true;
    }else if(hits!=null){
     var nonEx=hits.Where(h=>!h.IsExcludedHint&&!ReferenceEquals(h,kv.Key)).ToList();
     if(nonEx.Count==1)nonEx[0].Referenced=true;
    }
   }
  }
  foreach(var kv in outRpyJumps){
   foreach(string lbl in kv.Value){
    List<DiscoveredScript> hits;
    if(rpyLabelOwners.TryGetValue(lbl,out hits)){
     foreach(var h in hits)if(!ReferenceEquals(h,kv.Key))h.Referenced=true;
    }
   }
  }

  // Score usefulness (0..100) and default selection
  foreach(var item in report.Scripts){
   if(!String.IsNullOrEmpty(item.Error)||item.IsEngineConfig||item.DialogueRows==0){
    item.Score=0;item.Recommended=false;item.Selected=false;continue;
   }
   int score=0;
   if(item.Ext==".ks"||item.Ext==".rpy"||item.IsRpgData)score+=25;
   else if(item.Ext==".json"||item.Ext==".csv")score+=12;
   else score+=8;
   if(item.DialogueRows>=100)score+=25;
   else if(item.DialogueRows>=20)score+=18;
   else if(item.DialogueRows>=5)score+=12;
   else score+=6;
   if(item.SpeechCount>0)score+=12;
   if(item.ChoiceCount>0)score+=8;
   if(item.ThoughtCount>0)score+=5;
   if(item.DensityPct>=35)score+=15;
   else if(item.DensityPct>=15)score+=8;
   if(item.Referenced)score+=15;
   if(item.IsExcludedHint)score-=50;
   item.Score=Math.Max(0,Math.Min(100,score));
   item.Recommended=item.Score>=35&&!item.IsExcludedHint&&!item.IsEngineConfig&&item.DialogueRows>0;
   item.Selected=item.Recommended;
  }

  report.Scripts=report.Scripts
   .OrderByDescending(s=>s.Recommended)
   .ThenByDescending(s=>s.Referenced)
   .ThenByDescending(s=>s.Score)
   .ThenBy(s=>s.RelativePath,StringComparer.OrdinalIgnoreCase)
   .ToList();
  return report;
 }
 public static Extraction BuildExtractionFromSelection(DiscoveryReport report,IEnumerable<DiscoveredScript> selected,string legacy){
  var result=new Extraction{Engine="智能发现导入"};
  if(report==null||selected==null)return result;
  PatchWorkbench.RejectReparseChain(report.RootDir);
  var picked=selected.Where(s=>s!=null&&String.IsNullOrEmpty(s.Error)&&!s.IsEngineConfig&&s.DialogueRows>0).ToList();
  if(picked.Count==0)return result;
  if(picked.All(s=>s.Ext==".ks"))result.Engine="TyranoScript / KAG（智能发现）";
  else if(picked.All(s=>s.Ext==".rpy"))result.Engine="Ren'Py（智能发现）";
  else if(picked.All(s=>s.IsRpgData))result.Engine="RPG Maker（智能发现）";
  foreach(var s in picked){
   try{
    PatchWorkbench.RejectReparseChain(s.FullPath);
    if(!PatchWorkbench.IsUnderDirectory(s.FullPath,report.RootDir))throw new IOException("路径越界，已拒绝："+s.RelativePath);
    if(!File.Exists(s.FullPath))throw new IOException("文件已移除："+s.RelativePath);
    result.Read(s.FullPath,s.RelativePath,s.IsRpgData,legacy);
   }catch(Exception ex){
    result.Errors.Add(s.RelativePath+" · "+ex.Message);
   }
  }
  return result;
 }
}

partial class App {
 static void OpenSmartExtractDialog(){OpenSmartExtractDialogWithDir(null);}
 static async void OpenSmartExtractDialogWithDir(string preselectedDir){
  if(busy||IsListening||fetching||!Btn("Scan").IsEnabled){Say("请先停止实时监听或等待当前任务结束。");return;}
  Flush();
  if(projectFile!=null&&!Checkpoint())return;
  string rootDir=preselectedDir;
  if(String.IsNullOrWhiteSpace(rootDir)||!Directory.Exists(rootDir)){
   string initDir=!String.IsNullOrEmpty(lastUnpackSearchDir)&&Directory.Exists(lastUnpackSearchDir)?lastUnpackSearchDir:!String.IsNullOrEmpty(Selected)&&File.Exists(Selected)?Path.GetDirectoryName(Selected):PatchWorkbench.DataRoot;
   var fbd=new System.Windows.Forms.FolderBrowserDialog{
    Description="选择已解包/无保护的明文游戏目录（仅只读分析脚本与要素，绝不破解受保护封包）",
    ShowNewFolderButton=false
   };
   if(Directory.Exists(initDir))fbd.SelectedPath=initDir;
   if(fbd.ShowDialog()!=System.Windows.Forms.DialogResult.OK||String.IsNullOrWhiteSpace(fbd.SelectedPath))return;
   rootDir=fbd.SelectedPath;
  }
  lastUnpackSearchDir=rootDir;
  string legacy=SelectedLegacyEncoding();
  busy=true;
  Btn("OpenProject").IsEnabled=Btn("Scan").IsEnabled=Btn("Import").IsEnabled=Btn("SmartScan").IsEnabled=false;
  Say("正在扫描并分析文本密度、调用链与对话/旁白/心声/选项要素…");
  DiscoveryReport report=null;
  try{
   report=await Task.Run(()=>ScriptDiscovery.AnalyzeDirectory(rootDir,legacy));
  }catch(Exception ex){
   Say("智能发现失败："+ex.Message);return;
  }finally{
   busy=false;
   Btn("OpenProject").IsEnabled=Btn("Scan").IsEnabled=Btn("Import").IsEnabled=Btn("SmartScan").IsEnabled=true;
  }
  if(report==null||report.Scripts.Count==0){
   Say("未在该目录发现可读的明文文本文件（已跳过媒体 "+ (report==null?0:report.MediaSkipped) +" 个）。如为受保护封包请改用「实时翻译」。");
   return;
  }

  var dlg=new Window{
   Title="智能剧本发现与要素识别预览 · "+Path.GetFileName(rootDir.TrimEnd('\\','/')),
   Owner=w,Width=1040,Height=680,MinWidth=820,MinHeight=520,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,
   Background=new SolidColorBrush(Color.FromRgb(17,27,41)),
   Foreground=Brushes.White
  };
  App.ApplyAppIcon(dlg);
  var root=new DockPanel{Margin=new Thickness(16)};
  var summary=new TextBlock{
   Foreground=new SolidColorBrush(Color.FromRgb(135,212,245)),FontSize=13,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)
  };
  Action refreshSummary=()=>{
   summary.Text=String.Format(
    "候选 {0} 个（跳过媒体 {1} / TJS {2} / 忽略目录 {3}{4}）· 推荐 {5} 个 · 当前勾选 {6} 个，共 {7} 条（对白 {8} / 旁白 {9} / 心声 {10} / 选项 {11}）",
    report.Scripts.Count,report.MediaSkipped,report.TjsSkipped,report.DirSkipped,report.Truncated?"，已达2000文件上限":"",
    report.RecommendedCount,report.Scripts.Count(s=>s.Selected),
    report.TotalDialogue,report.TotalSpeech,report.TotalNarration,report.TotalThought,report.TotalChoice);
  };
  DockPanel.SetDock(summary,Dock.Top);root.Children.Add(summary);

  var bar=new WrapPanel{Margin=new Thickness(0,0,0,8)};
  var filterBox=new TextBox{Width=180,Margin=new Thickness(0,2,8,2),Padding=new Thickness(6,4,6,4),Background=new SolidColorBrush(Color.FromRgb(25,42,64)),Foreground=Brushes.White,ToolTip="按相对路径或角色名筛选"};
  var onlyRec=new CheckBox{Content="仅看推荐",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,10,0),Foreground=Brushes.White};
  var bRec=new Button{Content="全选推荐",Padding=new Thickness(10,4,10,4),Margin=new Thickness(0,2,6,2),Background=new SolidColorBrush(Color.FromRgb(19,127,112))};
  var bAll=new Button{Content="全选可读",Padding=new Thickness(10,4,10,4),Margin=new Thickness(0,2,6,2),Background=new SolidColorBrush(Color.FromRgb(50,72,96))};
  var bNone=new Button{Content="全不选",Padding=new Thickness(10,4,10,4),Margin=new Thickness(0,2,6,2),Background=new SolidColorBrush(Color.FromRgb(50,72,96))};
  var extFilter=new ComboBox{Width=100,Margin=new Thickness(4,2,6,2),SelectedIndex=0,ToolTip="按扩展名快速筛选"};
  foreach(string exName in new[]{"全部后缀",".ks",".rpy",".json",".txt",".csv"})extFilter.Items.Add(new ComboBoxItem{Content=exName});
  DevTheme.ApplyDarkCombo(extFilter);
  var encNote=new TextBlock{Text="旧编码回退："+(legacy??"自动严格"),VerticalAlignment=VerticalAlignment.Center,Foreground=new SolidColorBrush(Color.FromRgb(161,188,214)),Margin=new Thickness(8,0,0,0)};
  bar.Children.Add(filterBox);bar.Children.Add(onlyRec);bar.Children.Add(extFilter);bar.Children.Add(bRec);bar.Children.Add(bAll);bar.Children.Add(bNone);bar.Children.Add(encNote);
  DevTheme.AttachEscClose(dlg);
  DockPanel.SetDock(bar,Dock.Top);root.Children.Add(bar);

  var footer=new DockPanel{Margin=new Thickness(0,8,0,0)};
  var btnPanel=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
  var bImport=new Button{Content="导入勾选文件并进入工作台",Padding=new Thickness(16,8,16,8),Background=new SolidColorBrush(Color.FromRgb(19,127,112)),Foreground=Brushes.White,Margin=new Thickness(0,0,8,0)};
  var bCancel=new Button{Content="取消",Padding=new Thickness(14,8,14,8),Background=new SolidColorBrush(Color.FromRgb(70,84,102)),Foreground=Brushes.White};
  btnPanel.Children.Add(bImport);btnPanel.Children.Add(bCancel);
  DockPanel.SetDock(btnPanel,Dock.Right);
  footer.Children.Add(btnPanel);
  footer.Children.Add(new TextBlock{Text="提示：点击任一行可在下方预览识别出的 [对白/旁白/心声/选项] 样句，不会改动任何源游戏文件。",VerticalAlignment=VerticalAlignment.Center,Foreground=new SolidColorBrush(Color.FromRgb(161,188,214)),FontSize=12});
  DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);

  var previewBox=new TextBox{
   IsReadOnly=true,Height=135,Margin=new Thickness(0,8,0,0),Padding=new Thickness(8),
   TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
   Background=new SolidColorBrush(Color.FromRgb(12,21,34)),Foreground=new SolidColorBrush(Color.FromRgb(220,235,250)),
   FontSize=12
  };
  DockPanel.SetDock(previewBox,Dock.Bottom);root.Children.Add(previewBox);

  var dg=new DataGrid{
   AutoGenerateColumns=false,CanUserAddRows=false,SelectionMode=DataGridSelectionMode.Single,
   HeadersVisibility=DataGridHeadersVisibility.Column,RowHeight=30,
   Background=new SolidColorBrush(Color.FromRgb(20,33,51)),Foreground=new SolidColorBrush(Color.FromRgb(235,244,255)),
   RowBackground=new SolidColorBrush(Color.FromRgb(24,41,62)),AlternatingRowBackground=new SolidColorBrush(Color.FromRgb(32,51,74)),
   GridLinesVisibility=DataGridGridLinesVisibility.Horizontal,BorderThickness=new Thickness(0)
  };
  dg.Columns.Add(new DataGridCheckBoxColumn{Header="导入",Binding=new Binding("Selected"){Mode=BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged},Width=52});
  dg.Columns.Add(new DataGridTextColumn{Header="评分",Binding=new Binding("Score"),IsReadOnly=true,Width=52});
  dg.Columns.Add(new DataGridTextColumn{Header="状态",Binding=new Binding("StatusTag"),IsReadOnly=true,Width=105});
  dg.Columns.Add(new DataGridTextColumn{Header="文件路径",Binding=new Binding("RelativePath"),IsReadOnly=true,Width=new DataGridLength(2,DataGridLengthUnitType.Star)});
  dg.Columns.Add(new DataGridTextColumn{Header="编码",Binding=new Binding("EncodingLabel"),IsReadOnly=true,Width=100});
  dg.Columns.Add(new DataGridTextColumn{Header="密度",Binding=new Binding("DensityLabel"),IsReadOnly=true,Width=58});
  dg.Columns.Add(new DataGridTextColumn{Header="要素分布",Binding=new Binding("ElementBreakdown"),IsReadOnly=true,Width=new DataGridLength(1.6,DataGridLengthUnitType.Star)});
  dg.Columns.Add(new DataGridTextColumn{Header="主要说话人",Binding=new Binding("TopSpeakers"),IsReadOnly=true,Width=130});
  root.Children.Add(dg);

  Action applyFilter=()=>{
   string q=filterBox.Text??"";
   bool rec=onlyRec.IsChecked==true;
   var ei=extFilter.SelectedItem as ComboBoxItem;
   string extWant=(ei!=null&&extFilter.SelectedIndex>0)?(ei.Content as string??""):"";
   var view=report.Scripts.Where(s=>(!rec||s.Recommended)&&
    (extWant.Length==0||String.Equals(s.Ext,extWant,StringComparison.OrdinalIgnoreCase))&&
    (q.Length==0||s.RelativePath.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0||s.TopSpeakers.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0||s.StatusTag.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0)).ToList();
   dg.ItemsSource=view;
   if(view.Count>0)dg.SelectedIndex=0;
   refreshSummary();
  };
  extFilter.SelectionChanged+=delegate{applyFilter();};
  dg.SelectionChanged+=delegate{
   var sel=dg.SelectedItem as DiscoveredScript;
   if(sel==null){previewBox.Text="";return;}
   if(!String.IsNullOrEmpty(sel.Error)){previewBox.Text="读取异常："+sel.Error;return;}
   if(sel.PreviewLines.Count==0){previewBox.Text="（未提取到有效对白样句）";return;}
   previewBox.Text="前 "+sel.PreviewLines.Count+" 条识别预览 · "+sel.RelativePath+"\n"+String.Join("\n",sel.PreviewLines);
  };
  dg.CellEditEnding+=delegate{dlg.Dispatcher.BeginInvoke(new Action(refreshSummary));};
  filterBox.TextChanged+=delegate{applyFilter();};
  onlyRec.Click+=delegate{applyFilter();};
  bRec.Click+=delegate{dg.CommitEdit(DataGridEditingUnit.Row,true);foreach(var s in report.Scripts)s.Selected=s.Recommended;dg.Items.Refresh();refreshSummary();};
  bAll.Click+=delegate{dg.CommitEdit(DataGridEditingUnit.Row,true);foreach(var s in report.Scripts)s.Selected=String.IsNullOrEmpty(s.Error)&&!s.IsEngineConfig&&s.DialogueRows>0;dg.Items.Refresh();refreshSummary();};
  bNone.Click+=delegate{dg.CommitEdit(DataGridEditingUnit.Row,true);foreach(var s in report.Scripts)s.Selected=false;dg.Items.Refresh();refreshSummary();};

  bool confirmed=false;
  bImport.Click+=delegate{
   dg.CommitEdit(DataGridEditingUnit.Row,true);
   if(!report.Scripts.Any(s=>s.Selected&&String.IsNullOrEmpty(s.Error)&&!s.IsEngineConfig&&s.DialogueRows>0)){MessageBox.Show(dlg,"请至少勾选一个包含有效对白的可读文本文件。","智能发现");return;}
   confirmed=true;dlg.Close();
  };
  bCancel.Click+=delegate{dlg.Close();};
  applyFilter();
  dlg.Content=root;
  dlg.ShowDialog();
  if(!confirmed)return;

  var chosen=report.Scripts.Where(s=>s.Selected&&String.IsNullOrEmpty(s.Error)&&!s.IsEngineConfig&&s.DialogueRows>0).ToList();
  busy=true;
  Btn("OpenProject").IsEnabled=Btn("Scan").IsEnabled=Btn("Import").IsEnabled=Btn("SmartScan").IsEnabled=false;
  Say("正在按勾选结果提取 "+chosen.Count+" 个文件…");
  try{
   var model=await Task.Run(()=>ScriptDiscovery.BuildExtractionFromSelection(report,chosen,legacy));
   if(model==null||model.Rows.Count==0){
    Say("所选文件未提取到有效条目，已保留原有工程。"+(model!=null&&model.Errors.Count>0?"（异常："+String.Join("；",model.Errors.Take(2))+"）":""));
    return;
   }
   Flush();
   if(!ConfirmUnsavedProject())return;
   if(sessionFile!=null)ClearSession();
   focus=null;proof.ItemsSource=null;xpFolder=null;projectFile=null;
   ResetBatchState();ClearLoadedCandidates();
   current=model;grid.ItemsSource=current.Rows;Btn("Export").IsEnabled=true;
   var summaryLabel=Get<TextBlock>("Summary");
   if(summaryLabel!=null)summaryLabel.Text=Path.GetFileName(rootDir.TrimEnd('\\','/'))+" · "+model.Engine+" · 勾选 "+chosen.Count+" 文件 / "+model.Rows.Count+" 条"+(model.Errors.Count>0?" · "+model.Errors.Count+" 项异常":"");
   MarkProjectDirty();
   UpdateWorkflowBanner();
   UpdateContextBar();
   Page(2,false);
   ShowToast("已导入 "+chosen.Count+" 个文件（"+model.Rows.Count+" 条），按 Ctrl+S 保存工程","Ok");
  }catch(Exception ex){Say("导入失败："+ex.Message);}
  finally{
   busy=false;
   Btn("OpenProject").IsEnabled=Btn("Scan").IsEnabled=Btn("Import").IsEnabled=Btn("SmartScan").IsEnabled=true;
  }
 }
}
