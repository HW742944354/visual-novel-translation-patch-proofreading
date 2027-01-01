using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;

partial class App {
 static Dictionary<string,string> subtitles=new Dictionary<string,string>();
 static string SubtitleFile(string game){
  return Path.Combine(Path.GetDirectoryName(file),"subtitles",LibraryKey(game)+".json");
 }
 static Dictionary<string,string> SubtitleMap(Extraction project){
  var map=new Dictionary<string,string>();
  foreach(var row in project.Rows.Where(x=>x.Locked)){
   if(String.IsNullOrWhiteSpace(row.Text)||String.IsNullOrWhiteSpace(row.Target)||Tokens(row.Text)!=Tokens(row.Target))
    throw new IOException("请检查锁定行："+row.Location);
   string other;
   if(map.TryGetValue(row.Text,out other)&&other!=row.Target)throw new IOException("相同原文有多个锁定译文："+row.Location);
   map[row.Text]=row.Target;
  }
  if(map.Count==0)throw new IOException("请先在校对台锁定已确认的译文。");
  return map;
 }
 static void UpdateSubtitle(string game,string project,Extraction model,bool remove,Func<string,bool> confirm){
  if(!remove&&(String.IsNullOrEmpty(project)||!String.Equals(Path.GetFullPath(project),Path.GetFullPath(JournalFile(game)),StringComparison.OrdinalIgnoreCase)))
   throw new IOException("请从当前游戏的「校对游戏记录」打开对应对白工程，防止应用到其他游戏。");
  string path=SubtitleFile(game);
  var map=remove?null:SubtitleMap(model??new Extraction());
  if(!confirm((remove?"停用字幕补丁":"应用 "+map.Count+" 条锁定字幕（覆盖旧字幕补丁）")+"\n"+game+"\n仅在本软件监听时精确匹配，不修改游戏文件。"))return;
  if(remove){if(File.Exists(path))File.Delete(path);}
  else Atomic(path,Json().Serialize(map));
  subtitles.Clear();Say("已更新，下次绑定该游戏监听时生效。");
 }
 static void SubtitleAction(bool remove){
  try{
   if(Selected==null||busy||IsListening||fetching){Say("请选择游戏并停止监听。");return;}
   UpdateSubtitle(Selected,projectFile,current,remove,message=>MessageBox.Show(message,"确认目标",MessageBoxButton.YesNo)==MessageBoxResult.Yes);
  }catch(Exception e){Say(e.Message);}
 }
 static Dictionary<string,AlignedEntry> loadedCandidates=new Dictionary<string,AlignedEntry>(StringComparer.Ordinal);
 static string loadedCandidatesProject;
 static Extraction loadedCandidatesProjRef;
 static int candGenSeq;
 static void ClearLoadedCandidates(){
  candGenSeq++;
  loadedCandidates.Clear();loadedCandidatesProject=null;loadedCandidatesProjRef=null;
  RefreshDualCandidatePanel();
 }
 static bool CandidatesMatchCurrent(){
  if(current==null)return false;
  if(loadedCandidatesProjRef!=null&&!Object.ReferenceEquals(loadedCandidatesProjRef,current))return false;
  if(!String.IsNullOrEmpty(loadedCandidatesProject)&&!String.Equals(loadedCandidatesProject,projectFile,StringComparison.OrdinalIgnoreCase))return false;
  return true;
 }
 static string CurrentFocusCandidateKey(out Segment row,out int index){
  row=focus;index=-1;
  if(row==null||current==null||current.Rows==null)return null;
  index=current.Rows.IndexOf(row);
  if(index<0)return null;
  return AlignedPatch.AlignmentKey(index+1,row.Text,row.Role);
 }
 static bool TryAdoptCandidate(Segment row,string expectedBefore,string candidateValue,out string error){
  error="";
  if(row==null){error="未选中任何行。";return false;}
  if(row.Locked){error="该行已锁定，请先解锁后再采纳候选。";return false;}
  if((row.Target??"")!=(expectedBefore??"")){error="译文已变化，已取消采纳以免覆盖。";return false;}
  if(String.IsNullOrWhiteSpace(candidateValue)){error="该候选为空，无法采纳。";return false;}
  if(Tokens(row.Text)!=Tokens(candidateValue)){error="候选控制符与原文不一致，请手动校对。";return false;}
  Change(row,candidateValue);
  return true;
 }
 static void RefreshDualCandidatePanel(){
  if(w==null)return;
  var offBox=w.FindName("CandOfflineText") as TextBox;
  var onBox=w.FindName("CandOnlineText") as TextBox;
  var st=w.FindName("CandStatus") as TextBlock;
  var btnOff=w.FindName("AdoptOffline") as Button;
  var btnOn=w.FindName("AdoptOnline") as Button;
  if(offBox==null||onBox==null||st==null)return;
  Segment row;int idx;
  string key=CurrentFocusCandidateKey(out row,out idx);
  AlignedEntry entry=null;
  if(key!=null&&CandidatesMatchCurrent())loadedCandidates.TryGetValue(key,out entry);
  string failNote=(row!=null&&row.Location!=null&&batchFailed.ContainsKey(row.Location))?("批量失败："+batchFailed[row.Location]):"";
  if(entry==null){
   offBox.Text="";onBox.Text="";
   st.Text=failNote.Length>0?failNote:(CandidatesMatchCurrent()&&loadedCandidates.Count>0?"当前行暂无候选（已加载 "+loadedCandidates.Count+" 条）":"未加载候选，可点「生成当前行双候选」或「加载双候选」");
   if(btnOff!=null)btnOff.IsEnabled=false;
   if(btnOn!=null)btnOn.IsEnabled=false;
   return;
  }
  string offText=String.IsNullOrWhiteSpace(entry.OfflineCandidate)?null:entry.OfflineCandidate;
  string onText=String.IsNullOrWhiteSpace(entry.OnlineCandidate)?null:entry.OnlineCandidate;
  offBox.Text=offText??MissingCandidate(entry.OfflineError);
  onBox.Text=onText??MissingCandidate(entry.OnlineError);
  bool canEdit=!busy&&row!=null&&!row.Locked;
  if(btnOff!=null)btnOff.IsEnabled=canEdit&&offText!=null;
  if(btnOn!=null)btnOn.IsEnabled=canEdit&&onText!=null;
  var notes=new List<string>();
  if(failNote.Length>0)notes.Add(failNote);
  if(row!=null&&!String.Equals(row.Target??"",entry.ExistingTarget??"",StringComparison.Ordinal))notes.Add("注意：译文自生成候选后已变动");
  if(offText!=null&&row!=null&&Tokens(row.Text)!=Tokens(offText))notes.Add("离线候选控制符不符");
  if(onText!=null&&row!=null&&Tokens(row.Text)!=Tokens(onText))notes.Add("在线候选控制符不符");
  st.Text=notes.Count>0?String.Join(" · ",notes):"已对齐第 "+(idx+1)+" 行（点击采纳不会自动锁定，保留撤销记录）";
 }
 static void AdoptFromPanel(bool useOffline){
  try{
   if(busy||IsListening||fetching){Say("请先停止监听或等待批量任务结束。");return;}
   if(!CandidatesMatchCurrent()){Say("候选与当前工程不匹配，请重新加载双候选。");return;}
   Segment row;int idx;
   string key=CurrentFocusCandidateKey(out row,out idx);
   if(key==null||row==null){Say("请先选中一行。");return;}
   AlignedEntry entry;
   if(!loadedCandidates.TryGetValue(key,out entry)||entry==null){Say("当前行没有可采纳的候选。");return;}
   Flush();
   string before=Box("ProofText").Text;
   string value=useOffline?entry.OfflineCandidate:entry.OnlineCandidate;
   string err;
   if(!TryAdoptCandidate(row,before,value,out err)){Say(err);return;}
   ShowProof();Checkpoint();proof.Items.Refresh();
   Say("已采纳"+(useOffline?"离线":"在线")+"候选（未锁定，可撤销）。");
  }catch(Exception e){Say(e.Message);}
 }
 static async void CompareLine(){
  var row=focus;
  if(row==null||row.Locked||busy||fetching||IsListening){Say("请选择未锁定行并停止监听。");return;}
  if(current==null||current.Rows==null){Say("请先打开工程。");return;}
  int rowIdx=current.Rows.IndexOf(row);
  if(rowIdx<0){Say("当前行不属于当前工程。");return;}
  bool offlineOnly=IsOfflineProtocol(p.Protocol);
  string confirmMsg=offlineOnly
   ?"当前处于离线模式，将仅使用本机 Argos 生成离线候选（不联网）。"
   :"将用本机 Argos 生成离线候选，并发送当前原文至 "+ProtocolShortLabel(p.Protocol)+" 生成在线候选，填入下方并排对比面板。";
  if(MessageBox.Show(confirmMsg,"生成双候选",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  Flush();
  var projSnap=current;
  string projFileSnap=projectFile;
  int mySeq=++candGenSeq;
  Btn("CompareLine").IsEnabled=false;
  var gdc=w.FindName("GenDualCand") as Button;if(gdc!=null)gdc.IsEnabled=false;
  var exp=w.FindName("DualCandExpander") as Expander;if(exp!=null){dualCandPrefExpanded=true;exp.IsExpanded=true;}
  var st=w.FindName("CandStatus") as TextBlock;if(st!=null)st.Text="正在生成双候选…";
  try{
   var cfg=Context(rowIdx);
   var entry=new AlignedEntry{Order=rowIdx+1,Location=row.Location??"",Text=row.Text??"",Role=row.Role??"",ExistingTarget=row.Target??"",ExistingLocked=row.Locked};
   try{
    string route=Lang.ArgosRoute(cfg.SourceLang,cfg.TargetLang,row.Text);
    string sc=Lang.ResolveSrcCode(cfg.SourceLang,row.Text),dc=Lang.DstCode(cfg.TargetLang);
    if(sc==dc)entry.OfflineError="源与目标语言相同";
    else if(Lang.RequiredArgosFolders(route).Length>0&&Offline.RouteInstalled(route))
     entry.OfflineCandidate=await Offline.RunRoute(route,row.Text,System.Threading.CancellationToken.None);
    else{
     string readyMsg=Offline.CheckRouteReady(cfg.SourceLang,cfg.TargetLang);
     entry.OfflineError=String.IsNullOrEmpty(readyMsg)?"对应方向离线模型包未就绪":readyMsg;
    }
   }catch(Exception oe){entry.OfflineError=oe.Message;}
   if(!offlineOnly){
    var nowProf=p.TranslationProfile(p.Prompt);
    if(mySeq!=candGenSeq||!Object.ReferenceEquals(current,projSnap)||IsOfflineProtocol(p.Protocol)||
       nowProf.Protocol!=cfg.Protocol||nowProf.Url!=cfg.Url||nowProf.Model!=cfg.Model||
       nowProf.SourceLang!=cfg.SourceLang||nowProf.TargetLang!=cfg.TargetLang){
     entry.OnlineError="工程、协议、模型或语言方向已切换，已取消在线候选";
    }else{
     try{entry.OnlineCandidate=await Request(cfg,row.Text,false);}
     catch(Exception re){entry.OnlineError=re.Message;}
    }
   }else entry.OnlineError="当前为离线模式";
   if(mySeq!=candGenSeq||!Object.ReferenceEquals(current,projSnap))return;
   if(!CandidatesMatchCurrent()){loadedCandidates.Clear();}
   loadedCandidates[AlignedPatch.AlignmentKey(entry.Order,entry.Text,entry.Role)]=entry;
   loadedCandidatesProject=projFileSnap;
   loadedCandidatesProjRef=projSnap;
   RefreshDualCandidatePanel();
   Say("双候选已填入并排对比面板，请手动选择采纳（不会自动覆盖或锁定）。");
  }catch(Exception e){Say(e.Message);}
  finally{
   if(!busy){Btn("CompareLine").IsEnabled=true;if(gdc!=null)gdc.IsEnabled=true;}
  }
 }
 static void ExportLockedMap(){
  try{
   if(current==null||current.Rows==null||current.Rows.Count==0){Say("请先打开工程。");return;}
   Flush();
   var map=AlignedPatch.ExportSubtitleMap(current);
   string data=AlignedPatch.ExportSubtitlePatch(current);
   var d=new Microsoft.Win32.SaveFileDialog{Filter="纯映射 JSON|*.json",FileName="locked-subtitles.json",DefaultExt=".json",AddExtension=true,OverwritePrompt=false};
   if(d.ShowDialog(w)!=true)return;
   string target=Path.GetFullPath(d.FileName);
   if(File.Exists(target)){Say("请选择未占用的新文件名，导出不会覆盖已有文件。");return;}
   try{
    using(var stream=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))
    using(var writer=new StreamWriter(stream,new UTF8Encoding(false,true)))writer.Write(data);
   }catch(IOException){
    Say("请选择未占用的新文件名，导出不会覆盖已有文件。");
    return;
   }
   Say("已导出 "+map.Count+" 条锁定条目到新文件："+Path.GetFileName(target)+"。");
  }catch(Exception e){Say(e.Message);}
 }
 static string MissingCandidate(string error){
  return String.IsNullOrWhiteSpace(error)?"不可用，保留当前译文":"不可用："+error;
 }
 static void LoadAlignedCandidates(){
  try{
   if(busy||fetching||IsListening){Say("请先停止监听或等待批量任务结束。");return;}
   if(current==null||current.Rows==null||String.IsNullOrWhiteSpace(projectFile)){Say("请先打开并保存当前工程。");return;}
   Flush();
   var review=AlignedPatch.LoadReview(projectFile);
   AlignedPatch.VerifyAlignment(current,review);
   candGenSeq++;
   loadedCandidates.Clear();
   foreach(var item in review.Rows){
    if(item==null)continue;
    loadedCandidates[AlignedPatch.AlignmentKey(item.Order,item.Text,item.Role)]=item;
   }
   loadedCandidatesProject=projectFile;
   loadedCandidatesProjRef=current;
   var exp=w.FindName("DualCandExpander") as Expander;if(exp!=null){dualCandPrefExpanded=true;exp.IsExpanded=true;}
   RefreshDualCandidatePanel();
   Say("已加载 "+loadedCandidates.Count+" 条对齐双候选，切换行即可在下方并排对比与手动采纳。");
  }catch(Exception e){Say(e.Message);}
 }
}
