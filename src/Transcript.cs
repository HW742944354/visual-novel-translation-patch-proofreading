using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;

partial class App {
 static Extraction session;
 static string sessionFile,sessionKey,sessionDirTag="";
 static bool sessionDirty;
 static DateTime nextSessionFlush,lastStoreUtc;
 static bool IsPrefixContinuation(string prev,string next){
  if(String.IsNullOrEmpty(prev)||String.IsNullOrEmpty(next))return false;
  string p=prev.Trim(),n=next.Trim();
  if(p.Length<8||n.Length<=p.Length+2)return false;
  string core=p.TrimEnd('.','…','!','?','」','』','"', ' ');
  if(core.Length<8)return false;
  int prefixLen=Math.Min(core.Length,18);
  return n.StartsWith(core,StringComparison.Ordinal)||n.StartsWith(core.Substring(0,prefixLen),StringComparison.Ordinal);
 }
 static void FlushSession(){
  if(!sessionDirty||session==null||String.IsNullOrEmpty(sessionFile))return;
  Atomic(sessionFile,Json().Serialize(session));
  sessionDirty=false;
 }
 static string LibraryKey(string path){
  return Hash(Encoding.UTF8.GetBytes(path.ToUpperInvariant())).Replace('/','_').Replace('+','-').TrimEnd('=');
 }
 static string DirectionTag(int srcLang,int dstLang){
  if(Lang.IsDefaultToZh(srcLang,dstLang))return "";
  string pair=Lang.PairKey(srcLang,dstLang);
  if(!System.Text.RegularExpressions.Regex.IsMatch(pair,@"^[a-z]{2,3}-[a-z]{2,3}$"))
   throw new ArgumentException("无效的语言方向键："+pair);
  return pair;
 }
 static string JournalFile(string path){
  return JournalFileFor(path,p.SourceLang,p.TargetLang);
 }
 static string JournalFileFor(string path,int srcLang,int dstLang){
  string baseKey=LibraryKey(path);
  string dir=Path.Combine(Path.GetDirectoryName(file),"dialogues");
  string tag=DirectionTag(srcLang,dstLang);
  return Path.Combine(dir,tag==""?(baseKey+".vnproj"):(baseKey+"."+tag+".vnproj"));
 }
 static void SaveSessionTerm(string key,string value){
  if(String.IsNullOrWhiteSpace(key)||String.IsNullOrWhiteSpace(value))return;
  key=key.Trim();value=value.Trim();
  if(session==null)return;
  var lines=String.IsNullOrEmpty(session.Terms)?new System.Collections.Generic.List<string>():new System.Collections.Generic.List<string>(session.Terms.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries));
  bool replaced=false;
  for(int i=0;i<lines.Count;i++){
   int eq=lines[i].IndexOf('=');
   if(eq>0&&String.Equals(lines[i].Substring(0,eq).Trim(),key,StringComparison.OrdinalIgnoreCase)){
    lines[i]=key+"="+value;replaced=true;break;
   }
  }
  if(!replaced)lines.Add(key+"="+value);
  session.Terms=String.Join("\n",lines);
  if(session.Rows!=null&&session.Rows.Count>0){
   var tail=session.Rows[session.Rows.Count-1];
   if(String.Equals(tail.Role,key,StringComparison.OrdinalIgnoreCase))tail.Role=value;
  }
  if(!String.IsNullOrEmpty(sessionFile))Atomic(sessionFile,Json().Serialize(session));
 }
 static void EditCurrentSpeaker(){
  if(String.IsNullOrWhiteSpace(currentSpeakerSrc)){LiveStatus("当前尚无识别到的说话人。");return;}
  string next=EditText("固定说话人译名 · 同步写入本游戏术语表\n原文："+currentSpeakerSrc,String.IsNullOrEmpty(currentSpeakerTarget)?currentSpeakerSrc:currentSpeakerTarget);
  if(String.IsNullOrWhiteSpace(next))return;
  next=next.Trim();
  currentSpeakerTarget=next;
  if(String.Equals(lastSpokenSrc,currentSpeakerSrc,StringComparison.OrdinalIgnoreCase))lastSpokenTarget=next;
  speakerMemory[currentSpeakerSrc]=next;
  if(liveProfile!=null)Memory.Access(Database,liveProfile,"NAME::"+currentSpeakerSrc.ToLowerInvariant(),next);
  SaveSessionTerm(currentSpeakerSrc,next);
  Display();
  LiveStatus("已固定角色译名："+currentSpeakerSrc+" = "+next);
 }
 static void ClearSession(){
  FlushSession();
  session=null;sessionFile=null;sessionKey=null;sessionDirTag="";sessionDirty=false;JournalStatus();
 }
 static void LoadJournal(string path){
  string target=JournalFile(path);
  if(current!=null&&String.Equals(projectFile,target,StringComparison.OrdinalIgnoreCase)){
   Flush();
   if(!Checkpoint())throw new IOException("工程尚未保存。");
   focus=null;proof.ItemsSource=null;
   ResetBatchState();ClearLoadedCandidates();
   current=null;projectFile=null;grid.ItemsSource=null;
   Btn("Export").IsEnabled=false;Get<TextBlock>("Summary").Text="结束监听后，点击「校对游戏记录」查看。";
  }
  var model=File.Exists(target)?Json().Deserialize<Extraction>(File.ReadAllText(target)):
   new Extraction{Engine="窗口对白 · "+Path.GetFileNameWithoutExtension(path)+(Lang.IsDefaultToZh(p.SourceLang,p.TargetLang)?"":" · "+Lang.PairKey(p.SourceLang,p.TargetLang))};
  if(model==null||model.Rows==null||model.Rows.Any(x=>x==null||x.History==null||x.Text==null||x.Location==null))throw new IOException("记录格式无效。");
  session=model;sessionFile=target;sessionKey=path;sessionDirTag=DirectionTag(p.SourceLang,p.TargetLang);
  bool isLlm=IsLlmProtocol(p.Protocol);
  foreach(var r in model.Rows.Where(x=>!String.IsNullOrWhiteSpace(x.Target)).OrderBy(x=>x.Locked)){
   // Never let old unlocked offline/MT rows poison LLM live translation cache after switching back to DeepSeek/OpenAI
   if(isLlm&&!r.Locked&&Memory.IsMtCached(Database,r.Text,r.Target))continue;
   liveMemory[r.Text]=r.Target;canonicalKeys.Add(r.Text);
  }
  JournalStatus();
 }
 static void JournalStatus(){
  Get<TextBlock>("JournalCount").Text=session==null?"":session.Rows.Count+" 条游戏记录";
 }
 static bool StoreLine(string source,string target,bool manual){
  string ignored;
  return StoreLine(source,target,manual,out ignored);
 }
 static bool StoreLine(string source,string target,bool manual,out string lockedTarget){
  lockedTarget=null;
  if(session==null||!(IsBound||IsHookMode)||sessionKey!=boundGame)return true;
  if(sessionDirTag!=DirectionTag(p.SourceLang,p.TargetLang))return true;
  if(current!=null&&String.Equals(projectFile,sessionFile,StringComparison.OrdinalIgnoreCase))throw new IOException("该游戏记录正在校对工作台打开，请先切换工程或重新开始监听。");
  var row=session.Rows.LastOrDefault(x=>x.Text==source);
  if(row!=null&&row.Locked){lockedTarget=row.Target;LiveStatus("该译文已锁定，请到校对工作台解锁。");return false;}
  if(row==null){
   // Prefix-merge: if OCR/HOOK captured a mid-typewriter fragment within the last 6s, replace it in place!
   if(!manual&&session.Rows.Count>0&&(DateTime.UtcNow-lastStoreUtc).TotalSeconds<=6){
    var tail=session.Rows[session.Rows.Count-1];
    if(!tail.Locked&&IsPrefixContinuation(tail.Text,source)){
     tail.Text=source;
     Change(tail,target);
     string mrole=String.IsNullOrEmpty(CurrentSpeakerDisplay())?"对白":CurrentSpeakerDisplay();
     tail.Role=mrole;
     lastStoreUtc=DateTime.UtcNow;
     if(session.Rows.Count<=200||DateTime.UtcNow>=nextSessionFlush){
      Atomic(sessionFile,Json().Serialize(session));sessionDirty=false;nextSessionFlush=DateTime.UtcNow.AddSeconds(5);
     }else sessionDirty=true;
     JournalStatus();return true;
    }
   }
   string role=String.IsNullOrEmpty(CurrentSpeakerDisplay())?"对白":CurrentSpeakerDisplay();
   row=new Segment{Location=(IsHookMode?"HOOK/":"OCR/")+(session.Rows.Count+1).ToString("D6"),Role=role,Text=source,Target=target};
   session.Rows.Add(row);
  }else if(manual||String.IsNullOrWhiteSpace(row.Target))Change(row,target);
  else return true;
  lastStoreUtc=DateTime.UtcNow;
  if(manual)row.Locked=true;
  if(manual||session.Rows.Count<=200||DateTime.UtcNow>=nextSessionFlush){
   Atomic(sessionFile,Json().Serialize(session));sessionDirty=false;nextSessionFlush=DateTime.UtcNow.AddSeconds(5);
  }else sessionDirty=true;
  JournalStatus();return true;
 }
 static void ReviewGame(){
  if(fetching||busy){LiveStatus("请等当前请求结束。");return;}
  if(!(IsBound||IsHookMode)||boundGame==null){LiveStatus("请先绑定游戏。");return;}
  StopLive();OpenRecordedLines(boundGame);
 }
 static void OpenRecordedLines(string game){
  try{
   string path=JournalFile(game);
   if(!File.Exists(path)){Say(Lang.IsDefaultToZh(p.SourceLang,p.TargetLang)?"暂无游戏记录，请先用 OCR 或 HOOK 记录对白。":"当前方向（"+Lang.PairLabel(p.SourceLang,p.TargetLang)+"）暂无游戏记录，请先监听记录对白。");return;}
   Flush();
   if(current!=null&&current.Rows.Count>0&&!Ready())return;
   var saved=Json().Deserialize<Extraction>(File.ReadAllText(path));
   if(saved==null||saved.Rows==null||saved.Rows.Any(x=>x==null||x.History==null||x.Text==null||x.Location==null))throw new IOException("记录格式无效。");
   focus=null;proof.ItemsSource=null;
   ResetBatchState();ClearLoadedCandidates();
   ClearSession();xpFolder=null;current=saved;projectFile=path;grid.ItemsSource=current.Rows;Btn("Export").IsEnabled=true;
   ClearProjectDirty();UpdateContextBar();
   ProgressInfo("游戏记录");Box("Query").Clear();Get<CheckBox>("OnlyOpen").IsChecked=false;
   Page(3);UpdateWorkflowBanner();
  }catch(Exception e){Say(e.Message);}
 }
 static void EditLiveTerms(){
  if(fetching||busy){LiveStatus("请等当前请求结束。");return;}
  if(!(IsBound||IsHookMode)||boundGame==null){LiveStatus("请先绑定游戏。");return;}
  try{
   string path=JournalFile(boundGame);
   if(current!=null&&String.Equals(projectFile,path,StringComparison.OrdinalIgnoreCase)){
    var updated=EditTermsDialog("本游戏术语 · 每行填写 原文=译名",current.Terms);
    if(updated!=null){current.Terms=updated;Checkpoint();LiveStatus("已保存本游戏术语（立即生效）。");}
    return;
   }
   Extraction model=session!=null&&sessionKey==boundGame?session:
    (File.Exists(path)?Json().Deserialize<Extraction>(File.ReadAllText(path)):new Extraction{Engine="窗口对白 · "+Path.GetFileNameWithoutExtension(boundGame)});
   if(model==null||model.Rows==null)throw new IOException("记录格式无效。");
   var next=EditTermsDialog("本游戏术语 · 每行填写 原文=译名",model.Terms);
   if(next==null)return;
   model.Terms=next;
   if(session!=null&&sessionKey==boundGame){session.Terms=next;sessionDirty=false;}
   Atomic(path,Json().Serialize(model));
   LiveStatus("已保存本游戏术语（立即生效）。");
  }catch(Exception e){LiveStatus(e.Message);}
 }
 static void SetupTranscript(){
  Btn("Journal").Click+=delegate{ReviewGame();};
  Btn("LiveTerms").Click+=delegate{EditLiveTerms();};
  Btn("TranslateOnce").Click+=async delegate{
   if(fetching||IsListening||!IsBound||String.IsNullOrWhiteSpace(Box("LiveSource").Text)){LiveStatus("请先停止监听并预览游戏对白。");return;}
   if(MessageBox.Show(IsOfflineProtocol(p.Protocol)?"使用本机离线模型并保存至本地记录。":"仅发送预览框中的文字到 "+ProtocolShortLabel(p.Protocol)+"，结果存入本地游戏记录。","翻译这一句",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   try{
    fetching=true;PrepareLive();last="";
    await Receive(Box("LiveSource").Text.Trim(),epoch,Request);
    LiveStatus("单句翻译完成，未开启连续请求。");
   }catch(Exception e){LiveStatus(e.InnerException!=null?e.Message+"（"+e.InnerException.Message+"）":e.Message);}
   finally{fetching=false;}
  };
 }
 static void PrepareLive(){
  liveProfile=p.TranslationProfile(p.Prompt);
  subtitles.Clear();
  ClearSession();liveMemory.Clear();canonicalKeys.Clear();speakerMemory.Clear();fastMemory.Clear();
  if(IsBound||IsHookMode){
   LoadJournal(boundGame);
   string patch=SubtitleFile(boundGame);
   if(File.Exists(patch))subtitles=Json().Deserialize<System.Collections.Generic.Dictionary<string,string>>(File.ReadAllText(patch))??new System.Collections.Generic.Dictionary<string,string>();
   liveProfile.MemoryScope=LibraryKey(boundGame);
  }else if(current!=null&&Lang.IsDefaultToZh(p.SourceLang,p.TargetLang))foreach(var row in current.Rows.Where(r=>!String.IsNullOrWhiteSpace(r.Target)).OrderBy(r=>r.Locked)){liveMemory[row.Text]=row.Target;canonicalKeys.Add(row.Text);}
 }
}
