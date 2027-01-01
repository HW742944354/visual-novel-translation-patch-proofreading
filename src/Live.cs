using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;

partial class App {
 static DispatcherTimer watcher=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(650)};
 static string streamPath,last="",sessionGame;
 static Window overlay;
 static TextBlock caption;
 static int epoch,transientErrors,candidateConf,stableTicks,movingTicks;
 static bool fetching,paused,hookListening;
 static bool IsListening {get{return watcher.IsEnabled||hookListening;}}
 static byte[] lastSig,lastOcrSig,lastSpeakerSig;
 static CancellationTokenSource liveCts,fastCts,speakerCts;
 static string inflightText,currentSpeakerSrc="",currentSpeakerTarget="",currentLineKind="spoken",lastSpokenSrc="",lastSpokenTarget="";
 static bool askRoleTag;
 static Profile liveProfile;
 static Dictionary<string,string> liveMemory=new Dictionary<string,string>();
 static Dictionary<string,string> fastMemory=new Dictionary<string,string>();
 static Dictionary<string,string> speakerMemory=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 static HashSet<string> canonicalKeys=new HashSet<string>();
 static List<string> recentLines=new List<string>();
 static void ResetSpeaker(){
  currentSpeakerSrc="";currentSpeakerTarget="";lastSpokenSrc="";lastSpokenTarget="";
  currentLineKind="spoken";askRoleTag=false;lastSpeakerSig=null;
  if(w!=null)Display();
 }
 static string CurrentRoleBadge(){
  string name=!String.IsNullOrEmpty(currentSpeakerTarget)?currentSpeakerTarget:currentSpeakerSrc;
  if(currentLineKind=="thought")return String.IsNullOrEmpty(name)?"心声":(name+" · 心声");
  if(currentLineKind=="narration")return "旁白";
  return String.IsNullOrEmpty(name)?"":name;
 }
 static string CurrentSpeakerDisplay(){return CurrentRoleBadge();}
 static string NormalizeSpeakerKey(string name){
  if(String.IsNullOrWhiteSpace(name))return "";
  string s=System.Text.RegularExpressions.Regex.Replace(name.Trim(),@"[「」『』\[\]\|:：。.\s+*~^•●◦○·€£¥¢®©™§°¤!?—–-]+","").Trim();
  // Strip single stray lowercase decoration glyph glued before capitalized name (e.g. "cYuma" -> "Yuma")
  if(s.Length>=4&&s[0]>='a'&&s[0]<='z'&&s[1]>='A'&&s[1]<='Z')s=s.Substring(1);
  // Collapse doubled speaker hook echoes (e.g. "YumaYuma" -> "Yuma", "悠马悠马" -> "悠马")
  if(s.Length>=2&&s.Length%2==0){
   int half=s.Length/2;
   if(String.Equals(s.Substring(0,half),s.Substring(half),StringComparison.OrdinalIgnoreCase))s=s.Substring(0,half);
  }
  return s;
 }
 static bool IsThoughtBracket(string text){
  string t=(text??"").Trim();
  return t.Length>=3&&((t.StartsWith("(")&&t.EndsWith(")"))||(t.StartsWith("（")&&t.EndsWith("）")));
 }
 static bool IsSpokenQuote(string text){
  string t=(text??"").Trim();
  if(t.Length==0)return false;
  if(t.StartsWith("「")||t.StartsWith("『")||t.StartsWith("┌")||t.StartsWith("“")||t.StartsWith("\""))return true;
  if(t.StartsWith("[")&&t.Contains(" ")&&!t.EndsWith("]"))return true;
  if(t.EndsWith("」")||t.EndsWith("』")||t.EndsWith("”"))return true;
  if((t.StartsWith("...")||t.StartsWith("…"))&&(t.Contains("」")||t.Contains("』")))return true;
  return false;
 }
 static string StripRoleTag(string raw,bool streaming,out string detectedKind){
  detectedKind=null;
  if(String.IsNullOrEmpty(raw))return "";
  string s=raw.TrimStart();
  if(s.StartsWith("[旁白]")||s.StartsWith("【旁白】")){detectedKind="narration";return s.Substring(4).TrimStart();}
  if(s.StartsWith("[心声]")||s.StartsWith("【心声】")){detectedKind="thought";return s.Substring(4).TrimStart();}
  if(s.StartsWith("[对白]")||s.StartsWith("【对白】")){detectedKind="spoken";return s.Substring(4).TrimStart();}
  // Hide incomplete leading tag prefix while SSE is streaming first 1-3 characters
  if(streaming&&s.Length<=4&&(s.StartsWith("[")||s.StartsWith("【")))return "";
  return raw;
 }
 static string ResolveSpeakerName(string clean,out bool needsTranslate){
  needsTranslate=false;
  string mapped=LookupSpeakerTerm(clean);
  if(String.IsNullOrEmpty(mapped))speakerMemory.TryGetValue(clean,out mapped);
  if(String.IsNullOrEmpty(mapped)&&liveProfile!=null){
   mapped=Memory.Access(Database,liveProfile,"NAME::"+clean.ToLowerInvariant(),null);
   if(String.IsNullOrEmpty(mapped))mapped=Memory.Access(Database,liveProfile,"NAME::"+clean,null);
  }
  if(!String.IsNullOrEmpty(mapped)){
   mapped=NormalizeSpeakerKey(mapped);
   speakerMemory[clean]=mapped;SaveSessionTerm(clean,mapped);
   return mapped;
  }
  needsTranslate=true;
  return clean;
 }
 static void UpdateSpeaker(string rawName){
  if(String.IsNullOrWhiteSpace(rawName))return;
  string clean=NormalizeSpeakerKey(rawName);
  if(clean.Length==0)return;
  if(String.Equals(clean,currentSpeakerSrc,StringComparison.OrdinalIgnoreCase)&&!String.IsNullOrEmpty(currentSpeakerTarget)){
   lastSpokenSrc=currentSpeakerSrc;lastSpokenTarget=currentSpeakerTarget;
   return;
  }
  bool needTr;
  currentSpeakerSrc=clean;
  currentSpeakerTarget=ResolveSpeakerName(clean,out needTr);
  lastSpokenSrc=currentSpeakerSrc;lastSpokenTarget=currentSpeakerTarget;
  if(w!=null)Display();
  if(needTr&&liveProfile!=null&&IsListening)TranslateSpeakerAsync(clean,epoch);
 }
 static void ClassifyAndApplySpeaker(string text,string capturedSpeaker){
  askRoleTag=false;
  bool hasSpk=!String.IsNullOrWhiteSpace(capturedSpeaker);
  bool thought=IsThoughtBracket(text);
  bool quote=IsSpokenQuote(text);
  if(hasSpk){
   UpdateSpeaker(capturedSpeaker);
   if(thought){currentLineKind="thought";}
   else if(quote){currentLineKind="spoken";}
   else{
    // Unquoted text while nameplate is still visible can be protagonist inner thought or fading nameplate!
    currentLineKind="spoken";
    askRoleTag=p.SmartRole;
   }
  }else if(thought){
   currentSpeakerSrc="";currentSpeakerTarget="";
   currentLineKind="thought";
  }else if(quote){
   // Only carry over the last spoken character for actual quoted dialogue continuations
   currentSpeakerSrc=lastSpokenSrc;currentSpeakerTarget=lastSpokenTarget;
   currentLineKind="spoken";
  }else{
   // Plain unquoted text with empty nameplate -> narration/inner monologue (never carry over previous speaker!)
   currentSpeakerSrc="";currentSpeakerTarget="";
   currentLineKind="narration";
   askRoleTag=p.SmartRole;
  }
  if(w!=null)Display();
 }
 static string LookupSpeakerTerm(string name){
  string norm=NormalizeSpeakerKey(name);
  if(norm.Length==0)return null;
  string all=(session!=null?session.Terms??"":"")+"\n"+(p.GlobalTerms??"");
  foreach(var ln in all.Split('\n')){
   int eq=ln.IndexOf('=');
   if(eq<=0)continue;
   string k=NormalizeSpeakerKey(ln.Substring(0,eq));
   if(String.Equals(k,norm,StringComparison.OrdinalIgnoreCase))return ln.Substring(eq+1).Trim();
  }
  return null;
 }
 static async void TranslateSpeakerAsync(string name,int id){
  CancellationTokenSource local=null;
  try{
   if(liveProfile==null||id!=epoch||(IsOfflineMode&&!IsOfflineProtocol(liveProfile.Protocol)))return;
   var snap=liveProfile;
   var old=speakerCts;if(old!=null){try{old.Cancel();}catch{}}
   local=new CancellationTokenSource();speakerCts=local;
   var prof=IsLlmProtocol(snap.Protocol)?snap.TranslationProfile("将以下视觉小说角色姓名译为固定、自然的简体中文译名（只输出中文姓名本身，如 Yuma=悠马、Yuri=由梨，不要标点、符号、解释或括号）。"):snap;
   string zh=await Request(prof,name,false,local.Token);
   if(id!=epoch||liveProfile!=snap||local.IsCancellationRequested||String.IsNullOrWhiteSpace(zh))return;
   zh=NormalizeSpeakerKey(zh);
   if(zh.Length==0||zh.Length>20)return;
   Memory.Access(Database,snap,"NAME::"+name.ToLowerInvariant(),zh);
   speakerMemory[name]=zh;
   SaveSessionTerm(name,zh);
   if(String.Equals(lastSpokenSrc,name,StringComparison.OrdinalIgnoreCase))lastSpokenTarget=zh;
   if(String.Equals(currentSpeakerSrc,name,StringComparison.OrdinalIgnoreCase)){currentSpeakerTarget=zh;Display();}
  }catch{}finally{if(local!=null){if(speakerCts==local)speakerCts=null;local.Dispose();}}
 }
 static void CancelSpeakerRequest(){
  var sOld=speakerCts;speakerCts=null;
  if(sOld!=null){try{sOld.Cancel();}catch{}}
 }
 static void CancelLiveRequest(){
  var old=liveCts;liveCts=null;inflightText=null;
  if(old!=null){try{old.Cancel();}catch{}}
  var fOld=fastCts;fastCts=null;
  if(fOld!=null){try{fOld.Cancel();}catch{}}
 }
 static void UpdateModelBadge(){
  if(w==null)return;
  string m=ProtocolShortLabel(p.Protocol);
  Get<TextBlock>("ModelLabel").Text=IsListening?(paused?"已暂停 · ":"● 监听中 · ")+m:m;
 }
 static void LiveStatus(string message){Get<TextBlock>("LiveState").Text=message;}
 static bool EndsSentence(string text){
  string t=(text??"").Trim();
  if(t.Length==0)return false;
  char c=t[t.Length-1];
  if(".!?…~—。！？」』”\"）)".IndexOf(c)>=0)return true;
  if(t.Length>=2&&c=='\''&&".!?…」。！？".IndexOf(t[t.Length-2])>=0)return true;
  return false;
 }
 static void TogglePause(){
  if(!IsListening)return;
  paused=!paused;lastSig=null;lastOcrSig=null;stableTicks=0;movingTicks=0;candidate=null;candidateConf=0;
  if(paused){CancelLiveRequest();CancelSpeakerRequest();}
  Btn("PauseWatch").Content=paused?"继续监听":"暂停监听";
  UpdateLiveEditPauseBadge();
  LiveStatus(paused?"已暂停监听（不抓图、不请求模型）":"继续监听 · 等待对白…");
  UpdateModelBadge();
 }
 static void UpdateLiveQuickWarn(){
  if(w==null)return;
  var lbl=w.FindName("LiveQuickWarn") as TextBlock;
  if(lbl==null)return;
  string msg="";
  bool isErr=false;
  if(IsOfflineProtocol(p.Protocol)){
   string r=Offline.CheckRouteReady(p.SourceLang,p.TargetLang);
   if(!String.IsNullOrEmpty(r)){msg="⚠ "+r;isErr=true;}
  }else if(p.Protocol==9&&!OnlineMt.PyInstalled){
   msg="⚠ Python 在线扩展未安装（请到「翻译设置」安装）";isErr=true;
  }else if(p.Protocol==7&&String.IsNullOrWhiteSpace(p.DeepLSecret)){
   msg="⚠ DeepL 尚未保存 Auth Key";
  }else if(p.Protocol==10&&String.IsNullOrWhiteSpace(p.DsSecret)){
   msg="⚠ DeepSeek 独立通道尚未保存 API Key";
  }else if(p.Protocol==1||p.Protocol==2){
   if(String.IsNullOrWhiteSpace(p.Secret)){msg="⚠ 当前在线 API 尚未保存密钥";}
  }else if(p.Protocol==0){
   string u=(p.Url??"").Trim();
   Uri parsed;
   bool local=Uri.TryCreate(u,UriKind.Absolute,out parsed)&&parsed.IsLoopback;
   if(String.IsNullOrWhiteSpace(u)||String.IsNullOrWhiteSpace(p.Model)){msg="⚠ 尚未配置服务地址或模型名称";}
   else if(!local&&String.IsNullOrWhiteSpace(p.Secret)){msg="⚠ 当前云端服务尚未保存密钥";}
  }
  lbl.Text=msg;
  lbl.Foreground=isErr?DevTheme.Rgb(255,130,130):DevTheme.Rgb(255,208,102);
  lbl.Visibility=msg.Length>0?Visibility.Visible:Visibility.Collapsed;
 }
 static void UpdateLiveEditPauseBadge(){
  if(w==null)return;
  var badge=w.FindName("LiveEditPauseBadge") as TextBlock;
  if(badge==null)return;
  bool focused=Box("LiveTarget").IsKeyboardFocused||Box("LiveSource").IsKeyboardFocused;
  badge.Visibility=(IsListening&&!IsHookMode&&!paused&&focused)?Visibility.Visible:Visibility.Collapsed;
 }
 static void HotSwitchLiveProfile(){
  CancelLiveRequest();CancelSpeakerRequest();
  fastMemory.Clear();DisplayFast(IsOfflineProtocol(p.Protocol)?"离线模式已禁用在线快译":"");
  if(!IsOfflineProtocol(p.Protocol))Offline.ReleaseIdle();
  if(p.Protocol!=9)OnlineMt.ReleaseIdle();
  SyncQuickSelectors();
  UpdateLiveQuickWarn();
  if(!IsListening){
   liveProfile=null;
   return;
  }
  epoch++;
  liveMemory.Clear();canonicalKeys.Clear();speakerMemory.Clear();recentLines.Clear();
  last="";lastSig=null;lastOcrSig=null;stableTicks=0;movingTicks=0;candidate=null;candidateConf=0;
  var next=p.TranslationProfile(p.Prompt);
  if((IsBound||IsHookMode)&&!String.IsNullOrEmpty(boundGame))next.MemoryScope=LibraryKey(boundGame);
  liveProfile=next;
  string flushWarn="";
  try{
   FlushSession();
   if((IsBound||IsHookMode)&&!String.IsNullOrEmpty(boundGame)&&!String.IsNullOrEmpty(sessionFile)){
    string wantFile=JournalFile(boundGame);
    if(!String.Equals(sessionFile,wantFile,StringComparison.OrdinalIgnoreCase)){
     ClearSession();
     LoadJournal(boundGame);
    }
   }
  }catch(Exception e){flushWarn="（记录落盘/切换失败："+e.Message+"）";}
  UpdateModelBadge();
  string label=ProtocolShortLabel(p.Protocol);
  LiveStatus("已无感热切至 "+label+flushWarn+(paused?"（当前已暂停，点「继续监听」恢复）":" · 保持监听中，等待新对白…"));
 }
 static void StopLive(){
  hookListening=false;hookDebounce.Stop();
  pendingHookText="";pendingHookSpeaker="";
  if(IsHookMode)HookEngine.Stop();
  CancelLiveRequest();CancelSpeakerRequest();FlushSession();
  sessionGame=null;candidate=null;candidateConf=0;transientErrors=0;paused=false;lastSig=null;lastOcrSig=null;stableTicks=0;movingTicks=0;
  watcher.Stop();epoch++;last="";recentLines.Clear();ResetSpeaker();
  Btn("Watch").Content="开始监听";
  Btn("PauseWatch").IsEnabled=false;Btn("PauseWatch").Content="暂停监听";
  UpdateLiveEditPauseBadge();
  UpdateModelBadge();
  LiveStatus("已停止");
 }
 static bool IsFuzzyMatch(string a,string b){
  if(String.IsNullOrEmpty(a)||String.IsNullOrEmpty(b))return false;
  int max=Math.Max(a.Length,b.Length);
  if(max<12)return false;
  if(Math.Abs(a.Length-b.Length)>4)return false;
  int d=OutlinedText.EditDistance(a,b);
  double sim=1.0-(double)d/max;
  return (d<=2&&sim>=0.90)||(max>=36&&sim>=0.92);
 }
 static string FindFuzzyMemory(string text){
  if(String.IsNullOrEmpty(text)||text.Length<12)return null;
  string best=null;double bestSim=0.90;
  foreach(var key in canonicalKeys){
   if(!IsFuzzyMatch(key,text))continue;
   string val;
   if(!liveMemory.TryGetValue(key,out val))continue;
   double sim=OutlinedText.Similarity(key,text);
   if(sim>=bestSim){bestSim=sim;best=val;}
  }
  return best;
 }
 static Profile LiveRequestProfile(string text){
  if(liveProfile==null||!IsLlmProtocol(liveProfile.Protocol))return liveProfile;
  if(!(IsBound||IsHookMode||streamPath=="OCR"))return liveProfile;
  var terms=String.Join("\n",((p.GlobalTerms??"")+"\n"+(session!=null?session.Terms??"":"")).Split('\n').Where(x=>x.Contains("=")&&text.Contains(x.Split('=')[0].Trim())));
  string dstName=Lang.DstName(liveProfile.TargetLang);
  var hint=IsHookMode?"输入来自游戏文本，请保留控制符。":"输入来自视觉小说 OCR，可能因阴影或花哨字体存在少量误识（如破损引号、| 误作 I、背景噪点符号或个别字母错漏）。请结合语境与前文静默推测正确原文后再译为自然"+dstName+"，仅输出"+dstName+"译文。";
  var ctx=recentLines.Count>0?"\n前文（仅供参考，不要翻译）：\n"+String.Join("\n",recentLines):"";
  var spk=!String.IsNullOrEmpty(currentSpeakerSrc)?"\n说话人："+currentSpeakerSrc+(!String.IsNullOrEmpty(currentSpeakerTarget)&&currentSpeakerTarget!=currentSpeakerSrc?"（译名："+currentSpeakerTarget+"）":""):"";
  var roleTag=askRoleTag?"\n此句无引号，请根据语境判断归属并在译文最开头输出一个标签：[旁白]（客观环境/动作/时间叙述）、[心声]（第一人称内心独白/心理活动/自言自语/情绪疑问）或 [对白]（角色直接开口说出的话），紧接着输出自然"+dstName+"译文，并完整保留原文的感叹号、问号、省略号等情绪标点，不要额外解释。":"";
  var t=terms.Length>0?"\n术语：\n"+terms:"";
  return liveProfile.TranslationProfile(liveProfile.Prompt+"\n"+hint+spk+roleTag+t+ctx);
 }
 static string Latest(string path){
  using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
   if(f.Length>65536)f.Seek(-65536,SeekOrigin.End);
   using(var reader=new StreamReader(f,Encoding.UTF8)){
    return reader.ReadToEnd().TrimEnd('\r','\n').Split('\n').Last().Trim();
   }
  }
 }
 static Task Receive(string text,int id,Func<Profile,string,bool,Task<string>> request){
  return Receive(text,id,request==null?(Func<Profile,string,bool,CancellationToken,Task<string>>)null:((cfg,s,t,c)=>request(cfg,s,t)),CancellationToken.None);
 }
 static Task Receive(string text,int id,Func<Profile,string,bool,CancellationToken,Task<string>> request,CancellationToken ct){
  return Receive(text,id,request,null,ct);
 }
 static async Task Receive(string text,int id,Func<Profile,string,bool,CancellationToken,Task<string>> request,Action<string> onDelta,CancellationToken ct){
  if(String.IsNullOrWhiteSpace(text)||text==last||id!=epoch||ct.IsCancellationRequested)return;
  if(!subtitles.ContainsKey(text)&&(IsBound||streamPath=="OCR")&&!String.IsNullOrEmpty(last)&&IsFuzzyMatch(last,text))return;
  last=text;Box("LiveSource").Text=text;Box("LiveTarget").Clear();Display();
  string value;bool fuzzyHit=false;
  if(Lang.IsDefaultToZh(liveProfile.SourceLang,liveProfile.TargetLang)&&subtitles.TryGetValue(text,out value)){
   Box("LiveTarget").Text=value;Display();LiveStatus("已命中锁定字幕");return;
  }
  if(!liveMemory.TryGetValue(text,out value)){
   if(IsBound||streamPath=="OCR"){value=FindFuzzyMemory(text);fuzzyHit=value!=null;}
   if(value==null)value=Memory.Access(Database,liveProfile,text,null);
  }
  bool fromCache=true;long elapsedMs=0;
  var recvSw=System.Diagnostics.Stopwatch.StartNew();
  if(value==null){
   fromCache=false;
   LiveStatus("正在翻译…");
   var reqProfile=LiveRequestProfile(text);
   try{
    if(onDelta!=null)value=await RequestStream(reqProfile,text,onDelta,ct);
    else value=await request(reqProfile,text,false,ct);
   }
   catch(OperationCanceledException){if(ct.IsCancellationRequested||id!=epoch)return;last="";throw;}
   catch{if(id==epoch&&!ct.IsCancellationRequested)last="";throw;}
   if(id!=epoch||ct.IsCancellationRequested)return;
   if(askRoleTag&&IsLlmProtocol(liveProfile.Protocol)){
    string kind;
    value=StripRoleTag(value,false,out kind);
    if(kind!=null)currentLineKind=kind;
   }
   Memory.Access(Database,liveProfile,text,value);
  }
  recvSw.Stop();elapsedMs=recvSw.ElapsedMilliseconds;
  string lockedTarget;
  if(!fuzzyHit&&!StoreLine(text,value,false,out lockedTarget)&&lockedTarget!=null)value=lockedTarget;
  liveMemory[text]=value;
  if(!fuzzyHit)canonicalKeys.Add(text);
  if(recentLines.Count==0||OutlinedText.Similarity(recentLines[recentLines.Count-1],text)<0.90){
   recentLines.Add(text);if(recentLines.Count>2)recentLines.RemoveAt(0);
  }
  Box("LiveTarget").Text=value;Display();LiveStatus("正在监听 · "+ProtocolShortLabel(liveProfile.Protocol)+(fuzzyHit?" · 相似复用":fromCache?" · 缓存命中":" · "+elapsedMs+" ms"));
 }
 static async void DispatchFastTranslate(string text,int id,CancellationTokenSource owner){
  try{
  var ct=owner.Token;
  if(liveProfile==null)return;
  if(!p.FastMtEnabled&&fastOverlay==null)return;
  if(IsOfflineMode||IsOfflineProtocol(liveProfile.Protocol)){
   if(p.FastMtEngine==2)DisplayFast("主译已为离线 Argos");
   return;
  }
  string cached;
  if(fastMemory.TryGetValue(text,out cached)){DisplayFast(cached);return;}
  DisplayFast("快译中…");
  try{
   string result=await FastMt.Translate(text,p.FastMtEngine,p.SourceLang,p.TargetLang,ct);
   if(ct.IsCancellationRequested||id!=epoch||String.IsNullOrWhiteSpace(result))return;
   fastMemory[text]=result;
   DisplayFast(result);
  }catch(OperationCanceledException){}
  catch{if(!ct.IsCancellationRequested&&id==epoch)DisplayFast("快译暂不可用");}
  }finally{if(fastCts==owner)fastCts=null;owner.Dispose();}
 }
 static async void DispatchLiveTranslate(string text,int id){
  if(String.IsNullOrWhiteSpace(text)||id!=epoch)return;
  if(text==last)return;
  if(!subtitles.ContainsKey(text)&&(IsBound||streamPath=="OCR")&&!String.IsNullOrEmpty(last)&&IsFuzzyMatch(last,text))return;
  if(inflightText!=null&&(text==inflightText||(!IsHookMode&&!subtitles.ContainsKey(text)&&IsFuzzyMatch(inflightText,text))))return;
  CancelLiveRequest();
  if(IsBound&&speakerCrop!=null){
   string spk="";
   try{
    spk=await CaptureSpeakerName(true);
    if(id!=epoch)return;
   }catch{}
   ClassifyAndApplySpeaker(text,spk);
  }else if(!IsHookMode)ClassifyAndApplySpeaker(text,"");
  var local=new CancellationTokenSource();var requestToken=local.Token;
  liveCts=local;inflightText=text;
  if(!subtitles.ContainsKey(text)){
   var fOld=fastCts;if(fOld!=null){try{fOld.Cancel();}catch{}}
   fastCts=new CancellationTokenSource();
   DispatchFastTranslate(text,id,fastCts);
  }
  DateTime lastUi=DateTime.MinValue;
  Action<string> onDelta=partial=>{
   if(requestToken.IsCancellationRequested||id!=epoch)return;
   string kind=null;
   string clean=(askRoleTag&&liveProfile!=null&&IsLlmProtocol(liveProfile.Protocol))?StripRoleTag(partial,true,out kind):partial;
   if(kind==null&&clean.Length==0)return;
   var now=DateTime.UtcNow;
   if(kind==null&&(now-lastUi).TotalMilliseconds<35)return;
   lastUi=now;
   w.Dispatcher.BeginInvoke(new Action(delegate{
    if(requestToken.IsCancellationRequested||id!=epoch)return;
    if(kind!=null)currentLineKind=kind;
    Box("LiveTarget").Text=clean;Display();
   }));
  };
  try{
   await Receive(text,id,Request,onDelta,requestToken);
  }catch(OperationCanceledException){
  }catch(Exception e){
   if(id==epoch&&!requestToken.IsCancellationRequested){StopLive();LiveStatus("已停止 · "+(e.InnerException!=null?e.Message+"（"+e.InnerException.Message+"）":e.Message));}
  }finally{
   if(liveCts==local){liveCts=null;inflightText=null;}
   try{local.Dispose();}catch{}
  }
 }
 static async Task<CaptureResult> SourceResult(){
  if(IsBound){
   // Allow a safety read after ~2.4s of continuous animated CG motion so dynamic backgrounds never deadlock OCR without cutting slow typewriters
   bool force=movingTicks>=12;
   return await GameTextResult(false,lastSig,lastOcrSig,force);
  }
  if(streamPath=="OCR")return new CaptureResult{Text=await ReadScreen()};
  await Task.Yield();
  return new CaptureResult{Text=Latest(streamPath)};
 }
 static void StartLive(bool launch){
  if(IsListening){StopLive();return;}
  if(launch&&Selected==null){Say("请先在游戏库选择未运行的游戏。");return;}
  if(fetching)return;
  if(IsBound){if(Selected!=boundGame){LiveStatus("请重新绑定当前游戏。");return;}try{ApplyCrop();}catch(Exception e){LiveStatus(e.Message);return;}}
  if(IsHookMode){
   if(Selected!=boundGame){LiveStatus("请重新绑定 HOOK 游戏。");return;}
   if(String.IsNullOrEmpty(hookTextKey)){LiveStatus("请先点「选择 HOOK 线程」绑定正文线程。");return;}
   try{HookEngine.Attach(boundGame);}catch(Exception e){LiveStatus(e.Message);return;}
  }
  if(streamPath==null){LiveStatus("请先选择来源。");return;}
  if(IsOfflineProtocol(p.Protocol)){
   string preErr=Offline.CheckRouteReady(p.SourceLang,p.TargetLang);
   if(preErr!=""){LiveStatus(preErr);return;}
  }
  if(!p.SkipLiveConfirm&&MessageBox.Show(IsOfflineProtocol(p.Protocol)?"仅用本机离线模型（"+Lang.PairLabel(p.SourceLang,p.TargetLang)+"），已禁用在线快译。":IsOnlineMtProtocol(p.Protocol)?"启动后，新识别且未缓存的对白会自动通过 "+ProtocolShortLabel(p.Protocol)+" 翻译。\n"+(IsBound?boundGame+" "+Box("Crop").Text:streamPath):"启动后，新识别且未缓存的对白会自动发送给 "+(p.Protocol==10?(p.DsUrl+" / "+p.DsModel):(p.Url+" / "+p.Model))+"（"+Lang.PairLabel(p.SourceLang,p.TargetLang)+"），可能持续计费。只选择可信的游戏对白来源。\n"+(IsBound?boundGame+" "+Box("Crop").Text:streamPath),"实时翻译",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  sessionGame=launch?Selected:null;
  if(launch&&!running.ContainsKey(Selected)){Launch();if(!running.ContainsKey(Selected))return;}
  try{PrepareLive();}catch(Exception e){LiveStatus(e.Message);return;}
  epoch++;last="";candidate=null;candidateConf=0;transientErrors=0;paused=false;lastSig=null;lastOcrSig=null;stableTicks=0;movingTicks=0;
  watcher.Interval=TimeSpan.FromMilliseconds((IsBound&&IsRapid(Stats(boundGame).Ocr))?200:650);
  if(IsHookMode)hookListening=true;else watcher.Start();
  Btn("Watch").Content="停止监听";
  Btn("PauseWatch").IsEnabled=true;Btn("PauseWatch").Content="暂停监听";
  UpdateLiveEditPauseBadge();
  UpdateModelBadge();
  LiveStatus(IsHookMode?"HOOK 监听中 · 等待正文线程…":"等待对白…");if(overlay==null&&streamPath!="OCR")Floating();
 }
 static void RefreshSourceOptions(){
  Get<System.Windows.FrameworkElement>("WindowOptions").Visibility=IsBound?System.Windows.Visibility.Visible:System.Windows.Visibility.Collapsed;
  Btn("HookThreads").Visibility=IsHookMode?System.Windows.Visibility.Visible:System.Windows.Visibility.Collapsed;
  Btn("TranslateOnce").Visibility=IsBound?System.Windows.Visibility.Visible:System.Windows.Visibility.Collapsed;
 }
 static void ResetSourceView(string path,string label){
  StopLive();ClearSession();liveProfile=null;Box("LiveSource").Clear();Box("LiveTarget").Clear();
  HidePreviews();
  boundGame=null;streamPath=path;RefreshSourceOptions();Get<TextBlock>("StreamName").Text=label;
 }
 static void SetupLive(){
  RefreshSourceOptions();
  SetupTranscript();SetupCapture();SetupOcr();SetupHook();Btn("LivePage").Click+=delegate{Page(5);};
  Btn("SelectStream").Click+=delegate{
   if(fetching){LiveStatus("请等待当前请求结束后再切换来源。");return;}
   var d=new Microsoft.Win32.OpenFileDialog{Filter="对白文件|*.txt;*.log"};
   if(d.ShowDialog(w)==true)ResetSourceView(d.FileName,d.FileName);
  };
  Btn("Bridge").Click+=delegate{
   if(fetching){LiveStatus("请等待当前请求结束后再切换来源。");return;}
   var d=new Microsoft.Win32.SaveFileDialog{Filter="Ren’Py 开发工程接口|*.rpy",FileName="vntranslate_bridge.rpy"};
   if(d.ShowDialog(w)!=true)return;
   try{
    string path=Path.Combine(Path.GetDirectoryName(d.FileName),"vntranslate_dialogue.txt");
    if(File.Exists(path))throw new IOException("同名对白文件已存在。");
    using(var output=new StreamWriter(new FileStream(d.FileName,FileMode.CreateNew)))output.Write(Bridge);
    using(new FileStream(path,FileMode.CreateNew)){}ResetSourceView(path,path);
   }catch(Exception e){LiveStatus(e.Message);}
  };
  Btn("Watch").Click+=delegate{StartLive(false);};
  Btn("PauseWatch").Click+=delegate{TogglePause();};
  Btn("PlayLive").Click+=delegate{if(fetching){LiveStatus("请等待当前请求结束。");return;}if(IsListening)StopLive();StartLive(true);};
  Btn("Float").Click+=delegate{Floating();};
  Get<CheckBox>("Dual").Click+=delegate{Display();};
  Get<CheckBox>("SkipLiveConfirm").IsChecked=p.SkipLiveConfirm;
  Get<CheckBox>("SkipLiveConfirm").Click+=delegate{p.SkipLiveConfirm=Get<CheckBox>("SkipLiveConfirm").IsChecked==true;Save();};
  Box("LiveSource").GotKeyboardFocus+=delegate{UpdateLiveEditPauseBadge();};
  Box("LiveSource").LostKeyboardFocus+=delegate{UpdateLiveEditPauseBadge();};
  Box("LiveTarget").GotKeyboardFocus+=delegate{UpdateLiveEditPauseBadge();};
  Box("LiveTarget").LostKeyboardFocus+=delegate{UpdateLiveEditPauseBadge();};
  UpdateLiveQuickWarn();
  Btn("Correct").Click+=delegate{
   if(fetching){LiveStatus("请等待当前请求结束后再保存纠错。");return;}
   if(liveProfile==null||(IsBound&&session==null)){LiveStatus("请先开始监听或翻译一句，再保存纠错。");return;}
   if(String.IsNullOrWhiteSpace(Box("LiveSource").Text)||String.IsNullOrWhiteSpace(Box("LiveTarget").Text)){LiveStatus("原文和译文均不能为空。");return;}
   try{
    CancelLiveRequest();
    string source=Box("LiveSource").Text,target=Box("LiveTarget").Text;
    if(!StoreLine(source,target,true))return;Memory.Access(Database,liveProfile,source,target);liveMemory[source]=target;canonicalKeys.Add(source);Display();LiveStatus(IsBound?"已保存并锁定当前行。":"已保存至本地翻译记忆");
   }catch(Exception e){LiveStatus(e.Message);}
  };
  watcher.Tick+=async delegate{
   if(sessionGame!=null&&!running.ContainsKey(sessionGame)){StopLive();return;}
   if(paused||fetching||Box("LiveTarget").IsKeyboardFocused||Box("LiveSource").IsKeyboardFocused)return;
   fetching=true;int id=epoch;
   try{
    var res=await SourceResult();
    if(id!=epoch)return;
    transientErrors=0;
    if(res.Skipped){
     if(IsBound&&res.Changed){
      lastSig=res.Sig;lastOcrSig=null;stableTicks=0;movingTicks++;
      candidate=null;candidateConf=0;
      LiveStatus("等待文字显示完成…");
      return;
     }
     if(IsBound){
      movingTicks=0;stableTicks++;
      if(candidate!=null&&stableTicks>=2){
       // Held unpunctuated line stayed static for >=2 ticks (~400 ms): flush it cleanly now
       string ready=candidate;candidate=null;candidateConf=0;lastOcrSig=res.Sig;
       DispatchLiveTranslate(ready,id);
       return;
      }
      if(speakerCrop!=null){
       try{
        string spk=await CaptureSpeakerName(false);
        if(id==epoch&&spk!=null)ClassifyAndApplySpeaker(last,spk);
       }catch{}
      }
     }
     return;
    }
    var input=res.Text;
    if(IsBound||streamPath=="OCR"){
     int conf=Stats(boundGame)!=null&&IsBound?CurrentOcrConfidence(Stats(boundGame).Ocr):80;
     if(IsBound){lastSig=res.Sig;movingTicks=0;stableTicks=Math.Max(1,stableTicks+1);}
     if(String.IsNullOrWhiteSpace(input)){
      lastOcrSig=res.Sig;candidate=null;candidateConf=0;
      if(caption!=null)caption.Text="";last="";LiveStatus("等待对白…");return;
     }
     if(IsBound){
      // Smart typewriter gate: fire immediately when sentence ends with terminal punctuation;
      // otherwise hold 1 extra static tick (~200 ms) so mid-typewriter fragments don't waste API calls.
      if(!EndsSentence(input)&&stableTicks<2){
       candidate=input;candidateConf=conf;lastOcrSig=res.Sig;
       LiveStatus("等待文字显示完成…");return;
      }
      candidate=null;candidateConf=0;lastOcrSig=res.Sig;
     }else{
      bool nearMatch=candidate!=null&&OutlinedText.EditDistance(input,candidate)<=2&&OutlinedText.Similarity(input,candidate)>=0.88;
      if(input!=candidate&&!nearMatch){candidate=input;candidateConf=conf;LiveStatus("等待画面稳定…");return;}
      if(nearMatch){
       int curScore=conf-OutlinedText.OddPenalty(input);
       int prevScore=candidateConf-OutlinedText.OddPenalty(candidate);
       if(prevScore>curScore)input=candidate;else{candidate=input;candidateConf=conf;}
      }
     }
    }
    DispatchLiveTranslate(input,id);
   }
   catch(IOException e){
    if(id==epoch){
     bool waiting=IsBound&&(e.Message.StartsWith("游戏窗口未就绪")||e.Message.StartsWith("等待选定游戏启动"));
     bool transient=IsBound&&(e.Message.StartsWith("无法获取游戏画面")||e.Message.StartsWith("无法获取游戏客户区"));
     if(waiting){transientErrors=0;LiveStatus(e.Message);}
     else if(transient&&++transientErrors<5){LiveStatus(e.Message+"（重试 "+transientErrors+"/5）");}
     else{StopLive();LiveStatus(e.Message);}
    }
   }
   catch(Exception e){if(id==epoch){StopLive();LiveStatus("已停止 · "+(e.InnerException!=null?e.Message+"（"+e.InnerException.Message+"）":e.Message));}}
   finally{fetching=false;}
  };
 }
 static string Bridge {get{using(var r=new StreamReader(typeof(App).Assembly.GetManifestResourceStream("bridge.rpy")))return r.ReadToEnd();}}
}
