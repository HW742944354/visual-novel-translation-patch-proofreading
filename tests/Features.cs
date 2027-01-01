using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Threading.Tasks;
partial class App {
 static int FeatureTests(){
  var map187=SpeakerTerms("役名=全局","役名=工程\n忽略=[p]");
  var role187=new Segment{Text="【役名】『本文』"};
  if(SpeakerTarget(role187,"【候选】『本文』",map187)!="【工程】『本文』"||map187.ContainsKey("忽略"))return 187;
  role187.Locked=true;
  if(SpeakerTarget(role187,"【既定】『本文』",map187)!="【既定】『本文』")return 188;
  if(w.FindName("Editor")!=null||w.FindName("Demo")!=null||w.FindName("TranslatePage")!=null||w.FindName("Draft")!=null||w.FindName("Lines")!=null)return 19;
  if(Get<FrameworkElement>("ProofPanel")==null||Get<System.Windows.Controls.Panel>("Translator")==null)return 19;
  var area=GameCapture.Crop(1280,720,8,73,92,93);
  if(area.X!=102||area.Y!=525||area.Width!=1075||area.Height!=144)return 26;
  if(GameCapture.Clean("One\n  word.")!="One word.")return 27;
  projectFile=Path.Combine(Path.GetDirectoryName(file),"sample.vnproj");
  grid.ItemsSource=null;current.Terms="明天=明日";
  current.Rows.Add(new Segment{Text="a",Location="2",Locked=true,Target="A"});
  current.Rows.Add(new Segment{Text="b",Location="3"});
  grid.ItemsSource=current.Rows;int calls=0;
  Func<Profile,string,bool,Task<string>> mock=(c,s,t)=>{
   calls++;if(calls==1){if(!c.Prompt.Contains("明日"))throw new Exception();stop=true;}
   if(calls==2&&!c.Prompt.Contains("明天见"))throw new Exception();
   return Task.FromResult("译"+s);
  };
  if(RunBatch(mock).Result!=1||!Checkpoint())return 10;
  stop=false;current=Json().Deserialize<Extraction>(File.ReadAllText(projectFile));
  if(RunBatch(mock).Result!=1||calls!=2||current.Rows[1].Target!="A")return 11;
  current.Rows[0].Target=null;
  if(RunBatch(mock).Result!=1||calls!=2)return 12;
  Page(3);proof.SelectedIndex=0;Box("ProofText").Text="校对，\"好\"";
  Flush();var output=Path.Combine(Path.GetDirectoryName(file),"test.csv");WriteRows(output);
  Change(current.Rows[0],"临时");Change(current.Rows[1],"覆盖");
  if(Merge(output)!=1||current.Rows[1].Target!="A"||Issue(new Segment{Text="[a]",Target="b"})=="")return 13;
  Book(output+".xlsx");Change(current.Rows[0],"修订");if(MergeBook(output+".xlsx")!=1)return 21;
  ShowProof();Btn("ExtractPage").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));if(projectFile==null||focus!=null)return 20;
  var root=Path.GetDirectoryName(file);
  var model=Extraction.Scan(root);model.Rows[0].Target="再见";
  var patch=Build(root,model);Install(root,patch,false);
  var fixture=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Selected){WorkingDirectory=root,UseShellExecute=false});
  if(!fixture.WaitForExit(6000)||!File.Exists(Path.Combine(root,"patched.txt")))return 14;
  Install(root,patch,true);
  if(Extraction.Scan(root).Rows[0].Text!="明天见")return 15;
  var data=Directory.CreateDirectory(Path.Combine(root,"data")).FullName;
  File.WriteAllText(Path.Combine(data,"System.json"),"{}");
  File.WriteAllText(Path.Combine(data,"Map001.json"),"[{\"code\":401,\"parameters\":[\"hello\"]}]");
  model=Extraction.Scan(root);model.Rows[0].Target="好";
  patch=Build(root,model);Install(root,patch,false);
  if(Extraction.Scan(root).Rows[0].Text!="好")return 16;
  Install(root,patch,true);
  string game=Selected;
  if(String.IsNullOrEmpty(game))return 28;
  Btn("LiveGo").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(streamPath!=null||IsListening||Get<FrameworkElement>("WindowOptions").Visibility!=Visibility.Collapsed)return 93;
  Btn("Preview").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(streamPath!=null)return 94;
  Btn("Bind").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(!IsBound||Get<FrameworkElement>("WindowOptions").Visibility!=Visibility.Visible)return 95;
  PrepareLive();
  Receive("Today's the day.",epoch,(c,s,t)=>Task.FromResult("就是今天。")).Wait();
  if(!File.Exists(JournalFile(game))||session.Rows.Count!=1)return 29;
  if(!StoreLine("Today's the day.","就在今天。",true)||StoreLine("Today's the day.","错误",true))return 30;
  PrepareLive();last="";Receive("Today's the day.",epoch,null).Wait();
  if(Box("LiveTarget").Text!="就在今天。"||session.Rows.Count!=1)return 31;
  var subtitlePath=SubtitleFile(game);
  var locked=new Extraction();
  locked.Rows.Add(new Segment{Locked=true,Text="Today's the day.",Target="今天到了。"});
  Atomic(subtitlePath,Json().Serialize(SubtitleMap(locked)));
  PrepareLive();last="";Receive("Today's the day.",epoch,null).Wait();
  if(Box("LiveTarget").Text!="今天到了。"||session.Rows[0].Target!="就在今天。")return 91;
  File.Delete(subtitlePath);
  PrepareLive();last="";Receive("Today's the day.",epoch,null).Wait();
  if(Box("LiveTarget").Text!="就在今天。")return 92;
  ReviewGame();
  if(!current.Rows[0].Locked||!Box("ProofText").IsReadOnly)return 32;
  // Verify unsaved proofread edit is flushed and preserved across ReviewGame / LoadJournal
  Btn("ProofLock").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  Box("ProofText").Text="已修订且未失焦";
  ReviewGame();
  if(current.Rows[0].Target!="已修订且未失焦")return 33;
  Box("ProofText").Text="切换监听前编辑";
  PrepareLive();
  if(session==null||session.Rows[0].Target!="切换监听前编辑"||liveMemory["Today's the day."]!="切换监听前编辑")return 34;
  // Verify locked row is not overwritten in liveMemory on API miss & Receive resets last on error
  StoreLine("Today's the day.","锁定译文",true);
  liveMemory.Remove("Today's the day.");
  last="";
  Receive("Today's the day.",epoch,(c,s,t)=>Task.FromResult("不应覆盖")).Wait();
  if(session.Rows[0].Target!="锁定译文"||Box("LiveTarget").Text!="锁定译文"||liveMemory["Today's the day."]!="锁定译文")return 35;
  last="";bool failed=false;
  try{Receive("Retry line.",epoch,(c,s,t)=>{throw new IOException("temp net error");}).GetAwaiter().GetResult();}catch{failed=true;}
  if(!failed||last!="")return 36;
  Receive("Retry line.",epoch,(c,s,t)=>Task.FromResult("重试成功")).Wait();
  if(Box("LiveTarget").Text!="重试成功")return 37;
  // Verify fuzzy dedup reuses existing memory without firing a second API request and keeps typo out of canonicalKeys
  last="";
  int fuzzyCalls=0;
  Receive("Today's the day!",epoch,(c,s,t)=>{fuzzyCalls++;return Task.FromResult("误发");}).Wait();
  if(fuzzyCalls!=0||Box("LiveTarget").Text!="锁定译文"||canonicalKeys.Contains("Today's the day!"))return 39;
  // Verify long-line fuzzy dedup (sim >= 0.92 even with dist 3) and FrameSignature diff gate
  string longA="The cherry blossoms drifted softly down across the courtyard today.";
  string longB="The cherry blossoms drifted softly down across the courtyard today...";
  if(!IsFuzzyMatch(longA,longB)||!IsFuzzyMatch(longA,"[The cherry blossoms drifted softly down across the courtyard today."))return 42;
  using(var f1=new System.Drawing.Bitmap(128,32))
  using(var f2=new System.Drawing.Bitmap(128,32)){
   using(var g=System.Drawing.Graphics.FromImage(f1))g.Clear(System.Drawing.Color.SteelBlue);
   using(var g=System.Drawing.Graphics.FromImage(f2)){g.Clear(System.Drawing.Color.SteelBlue);g.FillRectangle(System.Drawing.Brushes.White,10,8,90,16);}
   var s1=GameCapture.FrameSignature(f1);var s1b=GameCapture.FrameSignature(f1);var s2=GameCapture.FrameSignature(f2);
   if(GameCapture.SignatureDiff(s1,s1b)>=0.1||GameCapture.SignatureDiff(s1,s2)<10.0)return 43;
  }
  // Verify ResetSourceView clears stale journal session
  ResetSourceView(null,"未选择文件");
  if(session!=null||sessionFile!=null||sessionKey!=null||liveProfile!=null)return 38;
  // Restore clean state before stream latency check
  Page(5);streamPath=null;session=null;liveMemory.Clear();
  var stream=Path.Combine(root,"stream.txt");File.WriteAllText(stream,"test\n雨");
  liveProfile=p;Floating();
  Receive(Latest(stream),epoch,(c,s,t)=>Task.FromResult("rain")).Wait();
  if(!caption.Text.Contains("rain"))return 17;
  var watch=System.Diagnostics.Stopwatch.StartNew();
  for(int i=0;i<100;i++){last="";Receive("雨",epoch,null).Wait();}
  watch.Stop();File.WriteAllText(Path.Combine(root,"latency.txt"),(watch.Elapsed.TotalMilliseconds/100).ToString());
  Floating();
  // Verify overlay parameter clamping, click-through toggle, and font size updates
  p.OverlayFontSize=99;p.OverlayOpacity=0.01;ClampOverlaySettings();
  if(p.OverlayFontSize!=21||p.OverlayOpacity!=0.80)return 44;
  ToggleClickThrough();if(!p.OverlayClickThrough)return 44;
  ToggleClickThrough();if(p.OverlayClickThrough)return 44;
  // Verify superseded CancellationToken aborts stale request cleanly & RectToCrop rounds accurately
  using(var cts=new System.Threading.CancellationTokenSource()){
   cts.Cancel();last="";Box("LiveTarget").Text="保持不变";
   Receive("Canceled line.",epoch,async (cfg,s,t,c)=>{await Task.Delay(50,c);return "不应写入";},cts.Token).Wait();
   if(Box("LiveTarget").Text!="保持不变")return 45;
  }
  var rc=GameCapture.RectToCrop(256,590,844,115,1280,720);
  if(rc==null||rc[0]!=20||rc[1]!=82||rc[2]!=86||rc[3]!=98)return 46;
  // Verify speaker carryover when current screenshot has no speaker name
  ResetSpeaker();UpdateSpeaker("Sakura");
  if(CurrentSpeakerDisplay()!="Sakura")return 47;
  UpdateSpeaker("");
  if(CurrentSpeakerDisplay()!="Sakura")return 48;
  ResetSpeaker();
  if(CurrentSpeakerDisplay()!="")return 49;
  // Verify persistent term save & case-insensitive/punctuation-stripped speaker lookup
  session=new Extraction();sessionFile=null;SaveSessionTerm("Yuma","悠马");
  if(LookupSpeakerTerm("yuma:")!="悠马")return 50;
  session=null;
  // Verify auto-fit font shrinks smoothly for super-long lines and fills box for short lines
  double fsShort=FitFontSize("你好",new System.Windows.Media.FontFamily("Microsoft YaHei UI"),FontWeights.Medium,400,110,9,38);
  double fsLong=FitFontSize(new String('测',140),new System.Windows.Media.FontFamily("Microsoft YaHei UI"),FontWeights.Medium,400,110,9,38);
  if(fsShort<=fsLong||fsLong<9.0)return 51;
  // Verify FastMt JSON parsers
  if(FastMt.ParseGoogle("[[[\"你好！\",\"Hello!\",null,null,1]]]")!="你好！")return 52;
  if(FastMt.ParseMyMemory("{\"responseData\":{\"translatedText\":\"早上好\"}}")!="早上好")return 52;
  // Verify v1.5.7 role classification state machine, trailing + cleanup, and LLM role tag stripping
  if(NormalizeSpeakerKey("Yuri+ ")!="Yuri"||NormalizeSpeakerKey("由梨+")!="由梨")return 53;
  ResetSpeaker();
  ClassifyAndApplySpeaker("「Hello!」","Yuma");
  if(currentLineKind!="spoken"||CurrentRoleBadge()!="Yuma")return 54;
  ClassifyAndApplySpeaker("...and we walked home.」","");
  if(currentLineKind!="spoken"||CurrentRoleBadge()!="Yuma")return 54;
  ClassifyAndApplySpeaker("The breeze felt cool along the river.","");
  if(currentLineKind!="narration"||CurrentRoleBadge()!="旁白")return 54;
  ClassifyAndApplySpeaker("(Did she notice me?)","");
  if(currentLineKind!="thought"||CurrentRoleBadge()!="心声")return 54;
  string dk;
  if(StripRoleTag("[心声]我有点担心。",false,out dk)!="我有点担心。"||dk!="thought")return 55;
  if(StripRoleTag("[心",true,out dk)!=""||dk!=null)return 55;
  if(StripRoleTag("你好！",false,out dk)!="你好！"||dk!=null)return 56;
  // Verify typewriter sentence-end detector
  if(!EndsSentence("Good morning.")||!EndsSentence("「Hello!」")||!EndsSentence("Wait...")||!EndsSentence("你好！"))return 57;
  if(EndsSentence("She walked toward the")||EndsSentence("Wait, I"))return 57;
  // Verify v1.5.9 expressive symbol-only lines, stray lowercase speaker prefix strip, and spoken quote aliases
  if(!IsExpressiveLine("!")||!IsExpressiveLine("!?")||!IsExpressiveLine("...")||!IsExpressiveLine("「…!」")||IsExpressiveLine("."))return 58;
  if(NormalizeSpeakerKey("cYuma")!="Yuma"||NormalizeSpeakerKey("cyuma")!="cyuma")return 59;
  if(!IsSpokenQuote("┌Wait!")||!IsSpokenQuote("[Hello world."))return 60;
  // Verify v1.6.0 HOOK line parser, internal thread filtering, and OCR prefix-merge continuation
  if(HookEngine.ParseLine("[0:0:FFFF:FFFF:FFFF:Console:HB0@0] ignored")!=null)return 61;
  if(HookEngine.ParseLine("[1:0:0:FFFF:FFFF:FFFF:Clipboard:HB0@0] ignored")!=null)return 61;
  var ht=HookEngine.ParseLine("[2:1234:401000:ABCD:0:KiriKiri:HS-4@401000] 「Hello!」");
  if(ht==null||ht.Name!="KiriKiri"||ht.LastText!="「Hello!」"||ht.Key!="KiriKiri|HS-4@401000|ABCD")return 62;
  if(!IsPrefixContinuation("She walked down the","She walked down the cherry-lined street."))return 63;
  if(IsPrefixContinuation("Hello world.","Completely different line."))return 63;
  // Verify v1.6.1 inline speaker split, thread auto-scoring, and doubled speaker echo collapse
  string isp,idlg;
  if(!HookEngine.SplitInlineSpeaker("Yuma「Hello!」",out isp,out idlg)||isp!="Yuma"||idlg!="「Hello!」")return 64;
  if(!HookEngine.SplitInlineSpeaker("[Mio]「Wait!」",out isp,out idlg)||isp!="Mio"||idlg!="「Wait!」")return 64;
  if(HookEngine.ScoreThread(new HookThread{Name="GetTextExtentPoint32W",LastText="Yuma「Good morning everyone.」"})<55)return 65;
  if(HookEngine.ScoreThread(new HookThread{Name="FileOpen",LastText="C:\\game\\data.xp3"})>=0)return 65;
  if(NormalizeSpeakerKey("YumaYuma")!="Yuma"||NormalizeSpeakerKey("悠马悠马")!="悠马")return 66;
  // Verify v1.6.2 auto-fit font scales above 40pt for large boxes and never rounds up past availH
  var ff=new System.Windows.Media.FontFamily("Microsoft YaHei UI");
  double fsBigShort=FitFontSize("你好",ff,FontWeights.Medium,836,112,9,72);
  double fsBigMed=FitFontSize(new String('测',18),ff,FontWeights.Medium,836,112,9,72);
  double fsWrap=FitFontSize(new String('a',53)+"\n"+new String('测',18),ff,FontWeights.Medium,836,95.2,9,72);
  var chkTb=new System.Windows.Controls.TextBlock{Text=new String('a',53)+"\n"+new String('测',18),FontFamily=ff,FontWeight=FontWeights.Medium,TextWrapping=TextWrapping.Wrap,FontSize=fsWrap,LineHeight=fsWrap*1.25};
  chkTb.Measure(new Size(836,Double.PositiveInfinity));
  if(fsBigShort<=40.0||fsBigShort<=fsBigMed||chkTb.DesiredSize.Height>95.2)return 67;
  // Verify v1.7.1 offline guard blocks stale online Request/RequestStream snapshots once global Protocol >= 3
  int savedProto=p.Protocol;
  try{
   p.Protocol=3;
   var stale=new Profile{Url="https://127.0.0.1:1",Protocol=0,Model="stale",Secret=""};
   bool blockedReq=false,blockedStream=false;
   try{Request(stale,"hello",false,System.Threading.CancellationToken.None).GetAwaiter().GetResult();}catch(OperationCanceledException){blockedReq=true;}
   try{RequestStream(stale,"hello",null,System.Threading.CancellationToken.None).GetAwaiter().GetResult();}catch(OperationCanceledException){blockedStream=true;}
   if(!blockedReq||!blockedStream)return 68;
  }finally{p.Protocol=savedProto;}
  // Verify v1.7.3 HOOK Location prefix vs OCR prefix alignment (and non-default direction doesn't pollute default journal)
  string savedStream=streamPath;var savedSession=session;string savedSessionFile=sessionFile;string savedSessionKey=sessionKey;string savedBound=boundGame;int savedS69=p.SourceLang,savedD69=p.TargetLang;
  try{
   p.SourceLang=2;p.TargetLang=0;
   boundGame="hook-test.exe";streamPath="HOOK";sessionKey=boundGame;
   sessionFile=Path.Combine(Path.GetDirectoryName(file),"hook-align.vnproj");
   session=new Extraction{Engine="hook-test"};
   StoreLine("「Hello there.」","「你好。」",false);
   if(session.Rows.Count!=1||!session.Rows[0].Location.StartsWith("HOOK/"))return 69;
   p.SourceLang=3;p.TargetLang=2;
   string lk;
   session.Rows[0].Locked=true;
   if(!StoreLine("「Hello there.」","「こんにちは。」",false,out lk)||lk!=null||session.Rows.Count!=1)return 69;
  }finally{p.SourceLang=savedS69;p.TargetLang=savedD69;streamPath=savedStream;session=savedSession;sessionFile=savedSessionFile;sessionKey=savedSessionKey;boundGame=savedBound;}
  // Verify v1.7.4 seamless hot-switch keeps HOOK listening, refreshes liveProfile/MemoryScope, and clears stale caches
  string swStream=streamPath,swBound=boundGame,swModel=p.Model;bool swHook=hookListening,swPaused=paused;int swProto=p.Protocol;var swProf=liveProfile;var swSess=session;string swSessFile=sessionFile;
  try{
   streamPath="HOOK";boundGame="hot.exe";hookListening=true;paused=true;p.Protocol=3;p.Model="deepseek-flash";
   session=new Extraction{Engine="hot"};session.Rows.Add(new Segment{Location="HOOK/000001",Text="a",Target="b"});sessionFile=null;
   liveMemory["stale"]="old";canonicalKeys.Add("stale");fastMemory["stale"]="old";speakerMemory["Yuma"]="悠马";int ep0=epoch;
   HotSwitchLiveProfile();
   if(!hookListening||!paused||epoch<=ep0||liveProfile==null||liveProfile.Protocol!=3||liveProfile.Secret!=""||liveMemory.Count!=0||canonicalKeys.Count!=0||fastMemory.Count!=0||speakerMemory.Count!=0||session.Rows.Count!=1||liveProfile.MemoryScope!=LibraryKey("hot.exe"))return 70;
   p.Protocol=0;int ep1=epoch;
   HotSwitchLiveProfile();
   if(!hookListening||!paused||epoch<=ep1||liveProfile.Protocol!=0||liveProfile.Model!="deepseek-flash"||liveProfile.MemoryScope!=LibraryKey("hot.exe"))return 70;
  }finally{streamPath=swStream;boundGame=swBound;hookListening=swHook;paused=swPaused;p.Protocol=swProto;p.Model=swModel;liveProfile=swProf;session=swSess;sessionFile=swSessFile;}
  // Verify v1.8.0 configurable language routes, swap, script detection, and cache-key compatibility
  if(Lang.DetectScript("今日はいい天気")!="ja"||Lang.DetectScript("今天天气真好")!="zh"||Lang.DetectScript("Good morning")!="en")return 71;
  if(!Lang.IsDefaultToZh(0,0)||!Lang.IsDefaultToZh(1,0)||!Lang.IsDefaultToZh(2,0)||Lang.IsDefaultToZh(3,1)||Lang.IsDefaultToZh(3,2)||Lang.IsDefaultToZh(0,3))return 71;
  if(!Lang.IsSupportedArgosRoute(1,0)||!Lang.IsSupportedArgosRoute(2,0)||!Lang.IsSupportedArgosRoute(3,1)||!Lang.IsSupportedArgosRoute(3,2)||Lang.IsSupportedArgosRoute(1,2))return 71;
  int nSrc,nDst;
  Lang.Swap(1,0,out nSrc,out nDst);if(nSrc!=3||nDst!=2)return 71;
  Lang.Swap(3,1,out nSrc,out nDst);if(nSrc!=2||nDst!=0)return 71;
  if(Lang.DeepLCode("zt",false)!="ZH-HANT"||Lang.GoogleCode("zt")!="zh-TW"||Lang.LibreCode("zt")!="zh-Hant")return 71;
  // Verify v1.8.0 TranslationProfile separates non-default directions, keeps legacy cache keys, and classifies protocols cleanly
  if(!IsOfflineProtocol(3)||!IsOfflineProtocol(4)||IsOfflineProtocol(5)||!IsOnlineMtProtocol(5)||!IsOnlineMtProtocol(9)||!IsLlmProtocol(0)||IsLlmProtocol(5))return 72;
  var lp=new Profile{Protocol=0,Url="https://api.deepseek.com",Model="deepseek-flash",SourceLang=0,TargetLang=0,LangConfigured=1};
  if(lp.TranslationProfile("p").Model!="deepseek-flash"||lp.TranslationProfile("p").CacheKeyPrefix!="")return 72;
  lp.SourceLang=3;lp.TargetLang=2;
  var lpRev=lp.TranslationProfile("p");
  if(lpRev.Model!="deepseek-flash"||lpRev.CacheKeyPrefix!="zh-ja|")return 72;
  // Calling TranslationProfile twice must never double-prefix CacheKeyPrefix or pollute Model
  if(lpRev.TranslationProfile("p2").Model!="deepseek-flash"||lpRev.TranslationProfile("p2").CacheKeyPrefix!="zh-ja|")return 72;
  lp.Protocol=3;lp.SourceLang=2;lp.TargetLang=0;
  if(lp.TranslationProfile("p").Model!="en-zh"||lp.TranslationProfile("p").Url!="offline://argos"||lp.TranslationProfile("p").CacheKeyPrefix!="")return 72;
  lp.SourceLang=3;lp.TargetLang=1;
  if(lp.TranslationProfile("p").Model!="zh-en"||lp.TranslationProfile("p").Secret!="")return 72;
  lp.Protocol=5;lp.SourceLang=3;lp.TargetLang=2;
  if(lp.TranslationProfile("p").Model!="google"||lp.TranslationProfile("p").CacheKeyPrefix!="zh-ja|"||lp.TranslationProfile("p").Secret!="")return 72;
  // Verify v1.8.0 offline isolation blocks OnlineMt and online FastMt, and UI quick controls exist & switch cleanly
  int savedP8=p.Protocol,savedS8=p.SourceLang,savedD8=p.TargetLang;
  try{
   p.Protocol=3;
   bool blockMt=false,blockFast=false;
   try{OnlineMt.Translate(new Profile{Protocol=5}, "hello", 2, 0, 0, 10, System.Threading.CancellationToken.None).GetAwaiter().GetResult();}catch(OperationCanceledException){blockMt=true;}
   try{FastMt.Translate("hello", 0, 2, 0, System.Threading.CancellationToken.None).GetAwaiter().GetResult();}catch(OperationCanceledException){blockFast=true;}
   if(!blockMt||!blockFast)return 73;
   Btn("DirZhJa").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
   if(Get<System.Windows.Controls.ComboBox>("SrcLang").SelectedIndex!=3||Get<System.Windows.Controls.ComboBox>("DstLang").SelectedIndex!=2)return 73;
   Btn("SwapLang").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
   if(Get<System.Windows.Controls.ComboBox>("SrcLang").SelectedIndex!=1||Get<System.Windows.Controls.ComboBox>("DstLang").SelectedIndex!=0)return 73;
   if(Get<System.Windows.Controls.ComboBox>("Protocol").Items.Count!=10||Get<System.Windows.Controls.ComboBox>("FastEngine").Items.Count!=3)return 73;
  }finally{p.Protocol=savedP8;p.SourceLang=savedS8;p.TargetLang=savedD8;SyncQuickSelectors();SetDirection(savedS8,savedD8);ClearSettingsDirty();}
  // Verify v1.8.1 DeepSeek (Protocol=10) separation from OpenAI (Protocol=0) & DeepL/Libre secret isolation
  if(!IsLlmProtocol(10)||IsOfflineProtocol(10)||IsOnlineMtProtocol(10))return 74;
  var sep=new Profile{
   Protocol=10,DsUrl="https://api.deepseek.com",DsModel="deepseek-flash",DsSecret="DS_SECRET",
   Url="https://api.openai.com/v1",Model="gpt-4o-mini",Secret="OAI_SECRET",
   DeepLUrl="",DeepLSecret="",LibreUrl="http://127.0.0.1:5000",LibreSecret="",
   SourceLang=2,TargetLang=0,LangConfigured=1,DsSeparated=1
  };
  var dsProf=sep.TranslationProfile("p");
  if(dsProf.Url!="https://api.deepseek.com"||dsProf.Model!="deepseek-flash"||dsProf.Secret!="DS_SECRET"||dsProf.CacheKeyPrefix!="")return 74;
  sep.Protocol=0;var oaiProf=sep.TranslationProfile("p");
  if(oaiProf.Url!="https://api.openai.com/v1"||oaiProf.Model!="gpt-4o-mini"||oaiProf.Secret!="OAI_SECRET")return 74;
  sep.Protocol=7;var dlProf=sep.TranslationProfile("p");
  if(dlProf.Secret!=""||dlProf.Url!="")return 74;
  sep.Protocol=8;var lbProf=sep.TranslationProfile("p");
  if(lbProf.Secret!=""||lbProf.Url!="http://127.0.0.1:5000")return 74;
  sep.Protocol=9;sep.OnlineMtSub=1;var pyProf=sep.TranslationProfile("p");
  if(pyProf.Secret!=""||pyProf.Url!="mt://pymt:mymemory")return 74;
  // Verify Memory.Access keeps Protocol=10 cache key free of "10|" prefix so legacy Saku DeepSeek cache stays intact
  string mDb=Path.Combine(Path.GetDirectoryName(file),"ds-compat.db");
  var oldKeyProf=new Profile{Protocol=0,Url="https://api.deepseek.com",Model="deepseek-flash",Prompt="p"};
  Memory.Access(mDb,oldKeyProf,"hello","你好");
  if(Memory.Access(mDb,dsProf,"hello",null)!="你好")return 74;
  // Verify DsSeparated=0 migration separates DeepSeek out of Protocol=0 without losing credentials
  var oldP=p;
  try{
   string migXml=Path.Combine(Path.GetDirectoryName(file),"mig.xml");
   var legacy=new Profile{Protocol=0,Url="https://api.deepseek.com",Model="deepseek-flash",Secret="LEGACY_DS",DsSeparated=0};
   using(var fs=File.Create(migXml))xml.Serialize(fs,legacy);
   string savedFile=file;file=migXml;
   try{Load();}finally{file=savedFile;}
   if(p.Protocol!=10||p.DsUrl!="https://api.deepseek.com"||p.DsModel!="deepseek-flash"||p.DsSecret!="LEGACY_DS"||p.Url!=""||p.Secret!="")return 74;
  }finally{p=oldP;}
  // Verify v1.8.2 offline preflight diagnostic differentiates unsupported directions cleanly
  if(!Offline.CheckRouteReady(3,3).Contains("暂不支持")||Offline.CheckRouteReady(2,0)==null)return 75;
  // Verify v1.8.3 encoding round-trip (UTF-16LE BOM, cp932, strict unencodable rejection) & KAG candidate denoise
  string encRoot=Path.Combine(Path.GetDirectoryName(file),"ks-enc");
  Directory.CreateDirectory(Path.Combine(encRoot,"scenario"));
  string u16Path=Path.Combine(encRoot,"scenario","u16.ks");
  byte[] u16Orig=Extraction.EncodeText("#Hero\r\n...\r\n[font]早上好[r]……[p]\r\nbg.png\r\nfoo=bar\r\n//note\r\nvar x=1;\r\n","utf-16-le-bom");
  File.WriteAllBytes(u16Path,u16Orig);
  string jpPath=Path.Combine(encRoot,"scenario","jp.ks");
  byte[] jpOrig=Extraction.EncodeText("#Hero\r\nこんにちは[p]\r\n","cp932");
  File.WriteAllBytes(jpPath,jpOrig);
  var autoScan=Extraction.Scan(encRoot);
  if(autoScan.Errors.Count!=1||autoScan.Rows.Count!=1||autoScan.Rows[0].Location!=@"scenario\u16.ks:3.2"||autoScan.FilteredCandidates!=6)return 76;
  var jpScan=Extraction.Scan(encRoot,"cp932");
  if(jpScan.Errors.Count!=0||jpScan.Rows.Count!=2||jpScan.FileEncodings[@"scenario\u16.ks"]!="utf-16-le-bom"||jpScan.FileEncodings[@"scenario\jp.ks"]!="cp932")return 76;
  foreach(var rr in jpScan.Rows)rr.Target=rr.Text;
  var jpRow=jpScan.Rows.Find(rr=>rr.Location.EndsWith(@"jp.ks:2.0"));
  jpRow.Target="おはよう";
  var jpPatch=Build(encRoot,jpScan);
  byte[] jpOut=Render(encRoot,jpPatch[0]);
  string outEnc;
  if(!Extraction.DecodeText(jpOut,"cp932",out outEnc).Contains("おはよう")||outEnc!="cp932")return 76;
  jpRow.Target="这是简体字测试";
  bool rejected=false;
  try{Build(encRoot,jpScan);}catch(IOException ex){rejected=ex.Message.Contains("无法表示");}
  if(!rejected)return 76;
  if(Get<System.Windows.Controls.ComboBox>("XpLegacy")==null||Get<System.Windows.Controls.ComboBox>("XpLegacy").Items.Count!=3||Get<System.Windows.Controls.CheckBox>("XpFlat")==null||Get<System.Windows.Controls.CheckBox>("XpFlat").IsChecked!=true)return 76;
  // Verify v1.8.9 Textractor per-character doubled echo collapse (single or double spaces)
  if(HookEngine.CollapseCharEcho("「「HHeelllloo!!」」")!="「Hello!」")return 77;
  if(HookEngine.CollapseCharEcho("「「HHiiss,, MMoorrnniinngg..」」")!="「His, Morning.」")return 77;
  if(HookEngine.CollapseCharEcho("「「HHiiss,,  MMoorrnniinngg..」」")!="「His, Morning.」")return 77;
  if(HookEngine.CollapseCharEcho("Good morning, everyone!")!="Good morning, everyone!")return 77;
  if(HookEngine.CollapseCharEcho("........")!="........")return 77;
  var parsedEcho=HookEngine.ParseLine("[1:2:3:4:5:GetTextExtentPoint32W:HS1] 「「HHiiss,, MMoorrnniinngg..」」");
  if(parsedEcho==null||parsedEcho.LastText!="「His, Morning.」")return 77;
  // Verify v1.8.10: BuildSystemPrompt respects [旁白] role tags, ScoreThread prefers ExtTextOut over GetTextExtentPoint, and LoadJournal skips unlocked Argos/MT poisoning on LLM
  string spRole=BuildSystemPrompt(new Profile{SourceLang=2,TargetLang=0,Prompt="请在译文最开头输出一个标签：[旁白]"},false);
  if(spRole.Contains("Return only the translation."))return 78;
  var tGep=new HookThread{Name="GetTextExtentPoint32W",LastText="「Hello there.」"};
  var tEto=new HookThread{Name="ExtTextOutW",LastText="「Hello there.」"};
  if(HookEngine.ScoreThread(tEto)<=HookEngine.ScoreThread(tGep))return 78;
  string pDb=Path.Combine(Path.GetDirectoryName(file),"translations.db");
  Memory.Access(pDb,new Profile{Protocol=3,Url="offline://argos",Model="en-zh",Prompt="p"},"childhod","小孩子的朋友");
  if(!Memory.IsMtCached(pDb,"childhod","小孩子的朋友")||Memory.IsMtCached(pDb,"childhod","青梅竹马"))return 78;
  // Verify v1.8.11 generalized k-way char/whole echo collapse (KiriKiri1 2x/3x/4x) and lossless thread ranking
  if(HookEngine.CollapseCharEcho("「「IItt  llooookkss  lliikkee  wwee  rreeaallllyy  aarree  hheerree..」」")!="「It looks like we really are here.」")return 79;
  if(HookEngine.CollapseCharEcho("「「......NNooww  iitt''ss  cclleeaarr..」」")!="「...Now it's clear.」")return 79;
  if(HookEngine.CollapseCharEcho("「「「IIIttt   lllooooookkksss   llliiikkkeee   rrreeeaaallllllyyy.........」」」")!="「It looks like really...」")return 79;
  if(HookEngine.CollapseCharEcho("「「「「YYYYuuuummmmaaaa」」」」")!="「Yuma」")return 79;
  if(HookEngine.CollapseCharEcho("「「??」」")!="「?」")return 79;
  if(HookEngine.CollapseCharEcho("YumaYuma")!="Yuma"||HookEngine.CollapseCharEcho("YumaYumaYuma")!="Yuma"||HookEngine.CollapseCharEcho("MioMio")!="Mio"||HookEngine.CollapseCharEcho("由梨由梨")!="由梨")return 79;
  if(HookEngine.CollapseCharEcho("Haha")!="Haha"||HookEngine.CollapseCharEcho("aabbcc")!="aabbcc")return 79;
  var tK1=new HookThread{Name="KiriKiri1",LastText="「Hello there.」"};
  var tK2=new HookThread{Name="KiriKiri2",LastText="「Hello there.」"};
  if(!(HookEngine.ScoreThread(tK1)>HookEngine.ScoreThread(tEto)&&HookEngine.ScoreThread(tEto)>HookEngine.ScoreThread(tK2)&&HookEngine.ScoreThread(tK2)>HookEngine.ScoreThread(tGep)))return 79;
  var parsedK1=HookEngine.ParseLine("[8:AB80:5240D0:52A905:16:KiriKiri1:HW-4*14:-4*0@1240D0:sakusaku.exe] 「「TThheerree''ss  aa  nnaaggggiinngg  qquueessttiioonn..」」");
  if(parsedK1==null||parsedK1.LastText!="「There's a nagging question.」"||parsedK1.Key!="KiriKiri1|HW-4*14:-4*0@1240D0:sakusaku.exe|52A905")return 79;
  // Verify v1.9.0 PatchWorkbench filters, meta safety, backfill hash/source checks, and per-direction journals
  if(!PatchWorkbench.ContainsScOnly("这是测试")||PatchWorkbench.ContainsScOnly("文芷の物語")||PatchWorkbench.ContainsScOnly("日本語テスト"))return 80;
  if(!PatchWorkbench.IsHanOnly("漢字表現")||PatchWorkbench.IsHanOnly("かな漢字")||PatchWorkbench.IsHanOnly("Hello"))return 80;
  if(!PatchWorkbench.HasPunctMismatch("「你好？」","「こんにちは。」")||!PatchWorkbench.HasPunctMismatch("【甲】乙","乙")||PatchWorkbench.HasPunctMismatch("「你好？」","「こんにちは？」"))return 80;
  var wbSegSame=new Segment{Location="s:1",Text="ABC",Target="ABC",History=new System.Collections.Generic.List<string>()};
  var wbSegSc=new Segment{Location="s:2",Text="你好",Target="这是测试",Locked=true,History=new System.Collections.Generic.List<string>{"旧"}};
  var wbSegEmpty=new Segment{Location="s:3",Text="早安",Target="",History=new System.Collections.Generic.List<string>()};
  if(!PatchWorkbench.FilterMatch(wbSegSame,4,Issue)||!PatchWorkbench.FilterMatch(wbSegSc,5,Issue)||!PatchWorkbench.FilterMatch(wbSegSc,2,Issue)||!PatchWorkbench.FilterMatch(wbSegSc,9,Issue)||!PatchWorkbench.FilterMatch(wbSegEmpty,3,Issue))return 80;
  if(PatchWorkbench.FilterMatch(wbSegSc,1,Issue)||PatchWorkbench.FilterMatch(wbSegSame,3,Issue))return 80;
  string wbRoot=Path.Combine(Path.GetDirectoryName(file),"wb-test");
  string wbWork=Path.Combine(wbRoot,"extracted");
  Directory.CreateDirectory(Path.Combine(wbWork,"scenario"));
  string wbKs=Path.Combine(wbWork,"scenario","t.ks");
  byte[] wbBytes=Extraction.EncodeText("早安[p]\r\n晚安[p]\r\n","utf-16-le-bom");
  File.WriteAllBytes(wbKs,wbBytes);
  string wbProjPath=Path.Combine(wbRoot,"project.vnproj");
  var wbModel=Extraction.Scan(wbWork);
  var wbPatchItems=new System.Collections.Generic.List<PatchFile>{
   new PatchFile{Name=@"scenario\t.ks",Hash=App.HashBytes(wbBytes),Encoding="utf-16-le-bom",Lines=new System.Collections.Generic.Dictionary<string,string>{{@"scenario\t.ks:1.0","おはよう"}}}
  };
  var wbBf=PatchWorkbench.BackfillFromPatch(wbWork,wbModel,wbPatchItems);
  if(wbBf.Matched!=1||wbBf.HashMismatch!=0||wbModel.Rows[0].Target!="おはよう")return 80;
  var wbBadHash=new System.Collections.Generic.List<PatchFile>{
   new PatchFile{Name=@"scenario\t.ks",Hash="BADHASH",Encoding="utf-16-le-bom",Lines=new System.Collections.Generic.Dictionary<string,string>{{@"scenario\t.ks:2.0","こんばんは"}}}
  };
  var wbBfBad=PatchWorkbench.BackfillFromPatch(wbWork,wbModel,wbBadHash);
  if(wbBfBad.Matched!=0||wbBfBad.HashMismatch!=1||!String.IsNullOrEmpty(wbModel.Rows[1].Target))return 80;
  var wbCrossFile=new System.Collections.Generic.List<PatchFile>{
   new PatchFile{Name=@"scenario\t.ks",Hash=App.HashBytes(wbBytes),Encoding="utf-16-le-bom",Lines=new System.Collections.Generic.Dictionary<string,string>{{@"scenario\other.ks:2.0","injected"}}}
  };
  var wbBfCross=PatchWorkbench.BackfillFromPatch(wbWork,wbModel,wbCrossFile);
  if(wbBfCross.Matched!=0||wbBfCross.SourceMismatch!=1)return 80;
  if(PatchWorkbench.FilterMatch(wbSegEmpty,8,Issue))return 80;
  PatchWorkbench.SaveMeta(wbProjPath,new WorkbenchMeta{Version=1,ProjectId=wbModel.Id,XpFolder=wbWork,LegacyEncoding="auto"});
  string wbErr;
  var wbLoaded=PatchWorkbench.LoadMeta(wbProjPath,wbModel.Id,out wbErr);
  if(wbLoaded==null||!String.Equals(wbLoaded.XpFolder,wbWork,StringComparison.OrdinalIgnoreCase))return 80;
  if(PatchWorkbench.LoadMeta(wbProjPath,"WRONG_ID",out wbErr)!=null||wbErr=="")return 80;
  PatchWorkbench.SaveMeta(wbProjPath,new WorkbenchMeta{Version=1,ProjectId=wbModel.Id,XpFolder=Path.GetPathRoot(wbRoot),LegacyEncoding="auto"});
  if(PatchWorkbench.LoadMeta(wbProjPath,wbModel.Id,out wbErr)!=null||wbErr=="")return 80;
  string jDef=JournalFileFor("saku.exe",2,0);
  string jJa=JournalFileFor("saku.exe",3,2);
  string jEn=JournalFileFor("saku.exe",3,1);
  if(jDef==jJa||jJa==jEn||!jJa.EndsWith(".zh-ja.vnproj")||!jEn.EndsWith(".zh-en.vnproj")||jDef.EndsWith(".en-zh.vnproj"))return 80;
  if(Get<System.Windows.Controls.ComboBox>("ProofFilter")==null||Get<System.Windows.Controls.ComboBox>("ProofFilter").Items.Count!=10)return 80;
  // Verify v1.9.1 WorkflowWizard: XP3 filtering, .sig detection, project discovery, journal backfill, step banner & tooltips
  string wzRoot=Path.Combine(Path.GetDirectoryName(file),"wz-test");
  string wzGame=Path.Combine(wzRoot,"game");
  string wzData=Path.Combine(wzRoot,"data");
  Directory.CreateDirectory(wzGame);
  string wzExe=Path.Combine(wzGame,"demo.exe");
  File.WriteAllBytes(wzExe,new byte[]{0x4D,0x5A});
  foreach(var fn in new[]{"data.xp3","append_animate.xp3","patch5.xp3","bgm.xp3","video2.xp3","voice.xp3"})
   File.WriteAllBytes(Path.Combine(wzGame,fn),new byte[]{1});
  var wzXp3s=WorkflowWizard.DiscoverSourceXp3s(wzGame);
  if(wzXp3s.Length!=2||Path.GetFileName(wzXp3s[0])!="data.xp3"||Path.GetFileName(wzXp3s[1])!="append_animate.xp3")return 81;
  if(WorkflowWizard.HasSigProtection(wzXp3s))return 81;
  File.WriteAllBytes(Path.Combine(wzGame,"data.xp3.sig"),new byte[]{1});
  if(!WorkflowWizard.HasSigProtection(wzXp3s))return 81;
  string wzDlgDir=Path.Combine(wzData,"dialogues");
  Directory.CreateDirectory(wzDlgDir);
  string wzKey=LibraryKey(wzExe);
  var wzJModel=new Extraction{Engine="journal"};
  wzJModel.Rows.Add(new Segment{Location="HOOK/000001",Role="Yuma",Text="Hello",Target="你好",History=new System.Collections.Generic.List<string>()});
  File.WriteAllText(Path.Combine(wzDlgDir,wzKey+".vnproj"),Json().Serialize(wzJModel),new System.Text.UTF8Encoding(false));
  File.WriteAllText(Path.Combine(wzDlgDir,wzKey+".zh-ja.vnproj"),Json().Serialize(wzJModel),new System.Text.UTF8Encoding(false));
  string wzPwDir=Path.Combine(wzData,"patch-work-20261230-000001");
  Directory.CreateDirectory(Path.Combine(wzPwDir,"extracted","scenario"));
  var wzPwModel=new Extraction{Engine="KAG"};
  wzPwModel.Rows.Add(new Segment{Location="scenario\\a.ks:1.0",Text="Hello",Target="",History=new System.Collections.Generic.List<string>()});
  string wzPwProj=Path.Combine(wzPwDir,"project.vnproj");
  File.WriteAllText(wzPwProj,Json().Serialize(wzPwModel),new System.Text.UTF8Encoding(false));
  PatchWorkbench.SaveMeta(wzPwProj,new WorkbenchMeta{Version=1,ProjectId=wzPwModel.Id,XpFolder=Path.Combine(wzPwDir,"extracted"),SourceArchives=new[]{Path.Combine(wzGame,"data.xp3")}});
  var wzFound=WorkflowWizard.DiscoverProjects(wzExe,wzData);
  if(wzFound.Count!=3||wzFound[0].Kind!="patch-workbench"||!wzFound[0].MatchesGame||!wzFound[0].HasWorkbench)return 81;
  if(!wzFound.Exists(x=>x.Kind=="journal"&&x.DirectionTag=="zh-ja"))return 81;
  var wzTarget=new Extraction{Engine="KAG"};
  wzTarget.Rows.Add(new Segment{Location="s:1",Text="Hello",Target="",History=new System.Collections.Generic.List<string>()});
  wzTarget.Rows.Add(new Segment{Location="s:2",Text="Keep",Target="已有",History=new System.Collections.Generic.List<string>()});
  wzTarget.Rows.Add(new Segment{Location="s:3",Text="Dup",Target="",History=new System.Collections.Generic.List<string>()});
  wzTarget.Rows.Add(new Segment{Location="s:4",Text="Tag[r]",Target="",History=new System.Collections.Generic.List<string>()});
  var wzSrcJ=new Extraction{Engine="journal"};
  wzSrcJ.Rows.Add(new Segment{Location="HOOK/1",Text="Hello",Target="你好",History=new System.Collections.Generic.List<string>()});
  wzSrcJ.Rows.Add(new Segment{Location="HOOK/2",Text="Keep",Target="不要覆盖",History=new System.Collections.Generic.List<string>()});
  wzSrcJ.Rows.Add(new Segment{Location="HOOK/3",Text="Dup",Target="甲",History=new System.Collections.Generic.List<string>()});
  wzSrcJ.Rows.Add(new Segment{Location="HOOK/4",Text="Dup",Target="乙",History=new System.Collections.Generic.List<string>()});
  wzSrcJ.Rows.Add(new Segment{Location="HOOK/5",Text="Tag[r]",Target="坏控制符",History=new System.Collections.Generic.List<string>()});
  if(WorkflowWizard.BackfillFromJournal(wzTarget,wzSrcJ,Tokens)!=1||wzTarget.Rows[0].Target!="你好"||wzTarget.Rows[1].Target!="已有"||wzTarget.Rows[2].Target!=""||wzTarget.Rows[3].Target!="")return 81;
  int stp;
  WorkflowWizard.DescribeActiveStep(false,0,false,false,out stp);if(stp!=1)return 81;
  WorkflowWizard.DescribeActiveStep(true,5,true,false,out stp);if(stp!=2)return 81;
  WorkflowWizard.DescribeActiveStep(true,0,false,true,out stp);if(stp!=3)return 81;
  WorkflowWizard.DescribeActiveStep(true,0,true,false,out stp);if(stp!=4)return 81;
  if(Btn("PatchWizardLib")==null||Btn("WizS1Ex")==null||Btn("WizS4Pr")==null||String.IsNullOrWhiteSpace(Btn("OpenProject").ToolTip as string)||String.IsNullOrWhiteSpace(Btn("RebuildPatch").ToolTip as string))return 81;
  // Verify v1.9.2 integrated ProofPanel batch-translation bar, selector sync, and strict XP3 media filtering
  if(Get<System.Windows.Controls.ComboBox>("ProofEngineQuick")==null||Get<System.Windows.Controls.ComboBox>("ProofEngineQuick").Items.Count!=10)return 82;
  if(Get<System.Windows.Controls.ComboBox>("ProofDirQuick")==null||Get<System.Windows.Controls.ComboBox>("ProofDirQuick").Items.Count!=7)return 82;
  if(Btn("ProofBatch")==null||Get<System.Windows.Controls.TextBlock>("ProofBatchStatus")==null)return 82;
  int svP82=p.Protocol,svS82=p.SourceLang,svD82=p.TargetLang;
  try{
   p.Protocol=3;p.SourceLang=3;p.TargetLang=2;
   SyncQuickSelectors();
   var pei=Get<System.Windows.Controls.ComboBox>("ProofEngineQuick").SelectedItem as System.Windows.Controls.ComboBoxItem;
   var pdi=Get<System.Windows.Controls.ComboBox>("ProofDirQuick").SelectedItem as System.Windows.Controls.ComboBoxItem;
   if(pei==null||pei.Tag.ToString()!="3"||pdi==null||pdi.Tag.ToString()!="zh-ja")return 82;
  }finally{p.Protocol=svP82;p.SourceLang=svS82;p.TargetLang=svD82;SyncQuickSelectors();}
  string wzMediaDir=Path.Combine(wzRoot,"media-check");
  Directory.CreateDirectory(wzMediaDir);
  foreach(var fn in new[]{"data.xp3","append_animate.xp3","bgimage1.xp3","bgimage2.xp3","bgminfo.xp3","others.xp3","rule.xp3","sysui.xp3","sysui1.xp3","title.xp3","video1_en.xp3","video2_en.xp3","video_en.xp3","voice1.xp3","voice2.xp3","patch5.xp3"})
   File.WriteAllBytes(Path.Combine(wzMediaDir,fn),new byte[]{1});
  var wzMediaOut=WorkflowWizard.DiscoverSourceXp3s(wzMediaDir);
  if(wzMediaOut.Length!=2||Path.GetFileName(wzMediaOut[0])!="data.xp3"||Path.GetFileName(wzMediaOut[1])!="append_animate.xp3")return 82;
  var svCur82=current;
  try{
   current=wzTarget;
   UpdateProofBatchSummary();
   if(!Get<System.Windows.Controls.TextBlock>("ProofBatchStatus").Text.Contains("待译空行：2 / 4"))return 82;
  }finally{current=svCur82;UpdateProofBatchSummary();}
  // Verify v1.9.3: KAG nested/case-insensitive blocks & # reset, URL filter, recursive scopes, FastMt SQLite cache safety, dual-candidate adopt & batch failure retry
  string kag83=Path.Combine(wzRoot,"kag83.ks");
  File.WriteAllText(kag83,"#Hero\r\n[ISCRIPT]\r\n[iscript]\r\nvar x = 1;\r\n[endscript]\r\nstill_script\r\n[ENDSCRIPT]\r\n[iscript]a=1;[endscript]\r\nFirst line\r\n#\r\nNarrator line\r\nhttps://example.com/ignored\r\n",new System.Text.UTF8Encoding(false));
  var ex83=new Extraction();ex83.Read(kag83,"scenario\\kag83.ks",false);
  if(ex83.Rows.Count!=2||ex83.Rows[0].Role!="Hero"||ex83.Rows[0].Text!="First line"||ex83.Rows[1].Role!="旁白"||ex83.Rows[1].Text!="Narrator line")return 83;
  var scProj=new Extraction{Engine="KAG"};
  scProj.Rows.Add(new Segment{Location="scenario\\ch1\\00a.ks:1.0",Text="Hello",Target="",History=new System.Collections.Generic.List<string>()});
  scProj.Rows.Add(new Segment{Location="scenario\\ch1\\00a.ks2:1.0",Text="World",Target="",History=new System.Collections.Generic.List<string>()});
  scProj.Rows.Add(new Segment{Location="scenario\\ch2\\01a.ks:1.0",Text="Done",Target="完成",History=new System.Collections.Generic.List<string>()});
  scProj.Rows.Add(new Segment{Location="My Route.csv R1C1",Text="CsvRow",Target="",History=new System.Collections.Generic.List<string>()});
  var scFail=new System.Collections.Generic.Dictionary<string,string>{{"scenario\\ch1\\00a.ks:1.0","timeout"},{"scenario\\ch2\\01a.ks:1.0","stale"}};
  var scopes83=PatchWorkbench.CollectScopes(scProj,scFail);
  if(scopes83.Count<6||scopes83[0].Total!=4||scopes83[0].Empty!=3)return 83;
  if(!scopes83.Exists(s=>s.Prefix=="scenario\\"&&s.Total==3&&s.Empty==2))return 83;
  if(!scopes83.Exists(s=>s.Prefix=="My Route.csv"&&s.Total==1&&s.Empty==1))return 83;
  var dsExact=PatchWorkbench.CountDraftSummary(scProj,"scenario\\ch1\\00a.ks",scFail);
  if(dsExact.Total!=1||dsExact.Empty!=1||dsExact.Failed!=1||dsExact.EstChars!=5)return 83;
  var dsFilledFail=PatchWorkbench.CountDraftSummary(scProj,"scenario\\ch2\\01a.ks",scFail);
  if(dsFilledFail.Failed!=0)return 83;
  var dsDir=PatchWorkbench.CountDraftSummary(scProj,"scenario\\",scFail);
  if(dsDir.Total!=3||dsDir.Empty!=2||dsDir.EstChars!=10)return 83;
  string fmDb=Path.Combine(wzRoot,"fastmt-cache.db");
  int fmCalls=0,svP83=p.Protocol;
  try{
   p.Protocol=10;
   Func<string,System.Threading.CancellationToken,Task<string>> fakeFetch=(url,ct)=>{
    fmCalls++;
    if(url.Contains("translate.googleapis.com"))return Task.FromResult("[[[\"你好\",\"Hello\"]]]");
    return Task.FromResult("{\"responseData\":{\"translatedText\":\"你好(MM)\"},\"responseStatus\":200}");
   };
   string fm1=FastMt.TranslateWithCache("Hello",0,2,0,fmDb,fakeFetch,System.Threading.CancellationToken.None).GetAwaiter().GetResult();
   string fm2=FastMt.TranslateWithCache("Hello",0,2,0,fmDb,fakeFetch,System.Threading.CancellationToken.None).GetAwaiter().GetResult();
   if(fm1!="你好"||fm2!="你好"||fmCalls!=1)return 83;
   string fmAuto=FastMt.TranslateWithCache("Hello",0,0,0,fmDb,fakeFetch,System.Threading.CancellationToken.None).GetAwaiter().GetResult();
   if(fmAuto!="你好"||fmCalls!=2)return 83;
   string fmMm=FastMt.TranslateWithCache("Hello",1,2,0,fmDb,fakeFetch,System.Threading.CancellationToken.None).GetAwaiter().GetResult();
   if(fmMm!="你好(MM)"||fmCalls!=3)return 83;
   Func<string,System.Threading.CancellationToken,Task<string>> errMmFetch=(url,ct)=>{fmCalls++;return Task.FromResult("{\"responseData\":{\"translatedText\":\"MYMEMORY WARNING: QUOTA EXCEEDED\"},\"responseStatus\":429}");};
   string fmErr=FastMt.TranslateWithCache("QuotaCheck",1,2,0,fmDb,errMmFetch,System.Threading.CancellationToken.None).GetAwaiter().GetResult();
   if(fmErr!=""||Memory.AccessRaw(fmDb,"mt://fast-mymemory","en-zh","fastmt","QuotaCheck",null)!=null)return 83;
   var cts83=new System.Threading.CancellationTokenSource();cts83.Cancel();
   bool canceled83=false;
   try{FastMt.TranslateWithCache("Hello",0,2,0,fmDb,fakeFetch,cts83.Token).GetAwaiter().GetResult();}
   catch(OperationCanceledException){canceled83=true;}
   if(!canceled83)return 83;
  }finally{p.Protocol=svP83;}
  var adRow=new Segment{Location="s:1",Text="Hi [r]",Target="旧",Locked=false,History=new System.Collections.Generic.List<string>()};
  string adErr;
  if(TryAdoptCandidate(adRow,"旧","坏控制符",out adErr)||adRow.Target!="旧")return 83;
  if(TryAdoptCandidate(adRow,"过期","你好 [r]",out adErr)||adRow.Target!="旧")return 83;
  if(!TryAdoptCandidate(adRow,"旧","你好 [r]",out adErr)||adRow.Target!="你好 [r]"||adRow.Locked||adRow.History.Count!=1||adRow.History[0]!="旧")return 83;
  adRow.Locked=true;
  if(TryAdoptCandidate(adRow,"你好 [r]","新 [r]",out adErr))return 83;
  var svCur83=current;bool svStop83=stop;
  try{
   p.Protocol=10;stop=false;
   ResetBatchState();
   current=new Extraction{Engine="KAG"};
   current.Rows.Add(new Segment{Location="a.ks:1",Text="One",Target="",History=new System.Collections.Generic.List<string>()});
   current.Rows.Add(new Segment{Location="a.ks:2",Text="Two [r]",Target="",History=new System.Collections.Generic.List<string>()});
   current.Rows.Add(new Segment{Location="a.ks:3",Text="Three",Target="",History=new System.Collections.Generic.List<string>()});
   current.Rows.Add(new Segment{Location="a.ks:4",Text="Four",Target="",History=new System.Collections.Generic.List<string>()});
   int pass83=0;
   Func<Profile,string,bool,Task<string>> req83=(cfg,txt,test)=>{
    if(txt=="One")return Task.FromResult("一");
    if(txt=="Two [r]")return Task.FromResult(pass83==0?"二缺符":"二 [r]");
    if(txt=="Three"&&pass83==0)throw new Exception("HTTP 500 transient");
    if(txt=="Three")return Task.FromResult("三");
    if(txt=="Four")return Task.FromResult(pass83==0?"":"四");
    return Task.FromResult(txt);
   };
   int d1=RunBatchEx(req83,"",false).GetAwaiter().GetResult();
   if(d1!=1||batchFailed.Count!=3||current.Rows[0].Target!="一"||!String.IsNullOrEmpty(current.Rows[1].Target))return 83;
   pass83=1;
   int d2=RunBatchEx(req83,"",true).GetAwaiter().GetResult();
   if(d2!=3||batchFailed.Count!=0||current.Rows[1].Target!="二 [r]"||current.Rows[2].Target!="三"||current.Rows[3].Target!="四")return 83;
   // Retry with no eligible failed rows must NOT translate unrelated empty rows
   current.Rows.Add(new Segment{Location="a.ks:5",Text="Unapproved",Target="",History=new System.Collections.Generic.List<string>()});
   batchFailed["a.ks:1"]="stale";
   int dStale=RunBatchEx((cfg,txt,test)=>Task.FromResult("不应该"),"",true).GetAwaiter().GetResult();
   if(dStale!=0||!String.IsNullOrEmpty(current.Rows[4].Target))return 83;
   // Fatal HTTP 401 aborts immediately
   batchFailed.Clear();
   bool saw401=false;
   try{RunBatchEx((cfg,txt,test)=>{throw new Exception("HTTP 401 unauthorized");},"",false).GetAwaiter().GetResult();}
   catch(Exception ex){saw401=ex.Message.Contains("401");}
   if(!saw401||!batchFailed.ContainsKey("a.ks:5"))return 83;
   // Cross-project candidate isolation
   loadedCandidates[AlignedPatch.AlignmentKey(1,"Unapproved","")]=new AlignedEntry{Order=1,Text="Unapproved",OnlineCandidate="串工程"};
   loadedCandidatesProject="other.vnproj";
   loadedCandidatesProjRef=new Extraction();
   if(CandidatesMatchCurrent())return 83;
  }finally{p.Protocol=svP83;current=svCur83;stop=svStop83;ResetBatchState();ClearLoadedCandidates();}
  if(Get<System.Windows.Controls.ComboBox>("ProofScope")==null||Btn("ProofRetryFailed")==null||Btn("ProofFailedList")==null)return 83;
  if(Get<System.Windows.Controls.Expander>("DualCandExpander")==null||Btn("GenDualCand")==null||Btn("AdoptOffline")==null||Btn("AdoptOnline")==null)return 83;
  if(Get<System.Windows.Controls.ComboBox>("ProofFilter").Items.Count!=10)return 83;
  // Verify v1.9.4 ScriptDiscovery: element classification, density/scoring, call-chain refs, exclude hints & selective import
  if(ScriptDiscovery.ClassifyKagRole("旁白","","【澪】今天天气不错")!="澪")return 84;
  if(ScriptDiscovery.ClassifyKagRole("旁白","","悠马「早上好」")!="悠马")return 84;
  if(ScriptDiscovery.ClassifyKagRole("旁白","","「无名对白」")!="对白")return 84;
  if(ScriptDiscovery.ClassifyKagRole("旁白","","（内心独白）")!="心声")return 84;
  if(ScriptDiscovery.ClassifyKagRole("樱","","（樱的心声）")!="樱·心声")return 84;
  if(ScriptDiscovery.ClassifyKagRole("樱","","你好")!="樱")return 84;
  if(ScriptDiscovery.ClassifyKagRole("旁白","[link target=\"*a\"]","选项一")!="选项")return 84;
  if(ScriptDiscovery.ClassifyKagRole("旁白","[font size=20]",true,"嵌套标签选项")!="选项")return 84;
  if(ScriptDiscovery.ClassifyKagRole("旁白","","【澪】（心声测试）")!="澪·心声")return 84;
  if(ScriptDiscovery.ClassifyKagRole("旁白","","普通旁白句子")!="旁白")return 84;
  if(ScriptDiscovery.IsThoughtWrapped("(笑)")||ScriptDiscovery.IsThoughtWrapped("(笑) 你好 (再见)"))return 84;
  string sdRoot=Path.Combine(wzRoot,"sd-test");
  Directory.CreateDirectory(Path.Combine(sdRoot,"scenario"));
  Directory.CreateDirectory(Path.Combine(sdRoot,"scenario_en"));
  Directory.CreateDirectory(Path.Combine(sdRoot,"scenario_en_US"));
  Directory.CreateDirectory(Path.Combine(sdRoot,"backup_2026"));
  Directory.CreateDirectory(Path.Combine(sdRoot,"bgimage"));
  Directory.CreateDirectory(Path.Combine(sdRoot,"misc"));
  Directory.CreateDirectory(Path.Combine(sdRoot,"system"));
  File.WriteAllBytes(Path.Combine(sdRoot,"misc","bg01.png"),new byte[]{1,2,3});
  File.WriteAllText(Path.Combine(sdRoot,"scenario","first.ks"),"[call storage=\"ch1.ks\"]\r\n; [call storage=\"unused_draft.ks\"]\r\n[call storage=\"bad<>path.ks\"]\r\n标题旁白\r\n",new System.Text.UTF8Encoding(false));
  File.WriteAllText(Path.Combine(sdRoot,"scenario","ch1.ks"),"【澪】早上好\r\n悠马「早啊」\r\n（好困啊）\r\n我们出发吧[link target=\"*a\"][font size=20]走左边[endlink]\r\n",new System.Text.UTF8Encoding(false));
  File.WriteAllText(Path.Combine(sdRoot,"scenario","unused_draft.ks"),"「这是未被引用的废案」\r\n",new System.Text.UTF8Encoding(false));
  File.WriteAllText(Path.Combine(sdRoot,"scenario_en","ch1.ks"),"\"Morning\"\r\n",new System.Text.UTF8Encoding(false));
  File.WriteAllText(Path.Combine(sdRoot,"scenario_en_US","ch1.ks"),"\"Morning US\"\r\n",new System.Text.UTF8Encoding(false));
  File.WriteAllText(Path.Combine(sdRoot,"backup_2026","old.ks"),"「旧备份」\r\n",new System.Text.UTF8Encoding(false));
  File.WriteAllText(Path.Combine(sdRoot,"system","cfg.ks"),"[iscript]\r\nvar x=1;\r\n[endscript]\r\n",new System.Text.UTF8Encoding(false));
  var sdRep=ScriptDiscovery.AnalyzeDirectory(sdRoot,null);
  if(sdRep.MediaSkipped!=1||sdRep.DirSkipped<1)return 84;
  var sdFirst=sdRep.Scripts.Find(x=>x.RelativePath.EndsWith("first.ks"));
  var sdCh1=sdRep.Scripts.Find(x=>x.RelativePath=="scenario\\ch1.ks");
  var sdUnused=sdRep.Scripts.Find(x=>x.RelativePath.EndsWith("unused_draft.ks"));
  var sdEn=sdRep.Scripts.Find(x=>x.RelativePath.Contains("scenario_en\\"));
  var sdEnUs=sdRep.Scripts.Find(x=>x.RelativePath.Contains("scenario_en_US"));
  var sdBak=sdRep.Scripts.Find(x=>x.RelativePath.Contains("backup_2026"));
  var sdCfg=sdRep.Scripts.Find(x=>x.RelativePath.EndsWith("cfg.ks"));
  if(sdFirst==null||!sdFirst.IsEntry||!sdFirst.Referenced)return 84;
  if(sdCh1==null||!sdCh1.Referenced||!sdCh1.Recommended||!sdCh1.Selected)return 84;
  if(sdCh1.SpeechCount!=2||sdCh1.ThoughtCount!=1||sdCh1.NarrationCount!=1||sdCh1.ChoiceCount!=1)return 84;
  if(!sdCh1.TopSpeakers.Contains("澪")||!sdCh1.TopSpeakers.Contains("悠马"))return 84;
  if(sdUnused==null||sdUnused.Referenced)return 84;
  if(sdEn==null||!sdEn.IsExcludedHint||sdEn.Selected)return 84;
  if(sdEnUs==null||!sdEnUs.IsExcludedHint||sdEnUs.Selected)return 84;
  if(sdBak==null||!sdBak.IsExcludedHint||sdBak.Selected)return 84;
  if(sdCfg==null||sdCfg.DialogueRows!=0||sdCfg.Recommended)return 84;
  var sdEscape=new DiscoveredScript{FullPath=Path.Combine(wzRoot,"kag83.ks"),RelativePath="..\\kag83.ks",Ext=".ks",DialogueRows=1};
  var sdEscapeBuilt=ScriptDiscovery.BuildExtractionFromSelection(sdRep,new[]{sdEscape},null);
  if(sdEscapeBuilt.Rows.Count!=0||sdEscapeBuilt.Errors.Count!=1)return 84;
  var sdBuilt=ScriptDiscovery.BuildExtractionFromSelection(sdRep,new[]{sdCh1},null);
  if(sdBuilt.Rows.Count!=5||sdBuilt.Rows[0].Role!="澪"||sdBuilt.Rows[4].Role!="选项"||sdBuilt.FileEncodings.Count!=1)return 84;
  if(Btn("SmartScan")==null||Get<System.Windows.Controls.ComboBox>("ProofFilter").Items.Count!=10)return 84;
  // Verify v1.9.5 & v1.9.6: 4-stage reorganization + untouched Live Translation + read-only search + precheck + backup scan
  if(nav.Length!=7||panels.Length!=7)return 86;
  var qte85=Get<System.Windows.Controls.Expander>("QuickTranslateExpander");
  if(qte85==null||Btn("SendFocusToQuick")==null||Btn("Go")==null||Btn("Manual")==null||Box("Input")==null||Box("Output")==null)return 85;
  var svCur85=current;string svPf85=projectFile;
  try{
   current=null;projectFile=null;
   Page(2);
   if(Get<FrameworkElement>("ProjectPanel").Visibility!=Visibility.Visible||!qte85.IsExpanded)return 85;
   current=sdBuilt;projectFile=Path.Combine(wzRoot,"sd85.vnproj");
   Page(2);
   if(Get<FrameworkElement>("ProjectPanel").Visibility!=Visibility.Visible||qte85.IsExpanded)return 85;
   Page(3);
   if(Get<FrameworkElement>("ProofPanel").Visibility!=Visibility.Visible)return 85;
   proof.SelectedIndex=0;ShowProof();
   Box("Input").Clear();Box("Output").Clear();
   Btn("SendFocusToQuick").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
   if(!qte85.IsExpanded||Box("Input").Text!=sdBuilt.Rows[0].Text||Get<FrameworkElement>("ProjectPanel").Visibility!=Visibility.Visible)return 85;
   Page(1);if(Get<FrameworkElement>("ExtractionPanel").Visibility!=Visibility.Visible)return 86;
   Page(4);if(Get<FrameworkElement>("PackPanel").Visibility!=Visibility.Visible)return 86;
   Page(5);if(Get<FrameworkElement>("LiveScroll").Visibility!=Visibility.Visible)return 86;
   Page(6);if(Get<FrameworkElement>("ConfigScroll").Visibility!=Visibility.Visible)return 86;
  }finally{current=svCur85;projectFile=svPf85;Page(0);}
  var sr86=StageWorkbench.SearchUnpackedFolder(sdRoot,"早上好",null,50);
  if(sr86.Hits.Count!=1||!sr86.Hits[0].Location.Contains("ch1.ks"))return 86;
  var pcProj86=new Extraction{Engine="KAG"};
  pcProj86.Rows.Add(new Segment{Location="scenario\\a.ks:1.0",Text="Hi [r]",Target="你好",History=new System.Collections.Generic.List<string>()});
  pcProj86.Rows.Add(new Segment{Location="scenario\\a.ks:2.0",Text="Bye",Target="坏[tag]",History=new System.Collections.Generic.List<string>()});
  pcProj86.Rows.Add(new Segment{Location="scenario\\a.ks:2.0",Text="Dup",Target="",History=new System.Collections.Generic.List<string>()});
  var pc86=StageWorkbench.RunProjectPrecheck(pcProj86,"",Tokens);
  if(pc86.CanPackPatch||pc86.TokenErrors!=2||pc86.KagForbidden!=1||pc86.DuplicateLocations!=1||pc86.Empty!=1)return 86;
  string bkDir86=Path.Combine(wzRoot,"bk86");Directory.CreateDirectory(bkDir86);
  File.WriteAllText(Path.Combine(bkDir86,"a.ks.vn-original"),"orig");
  if(!StageWorkbench.ScanBackupStatus(bkDir86).Contains("备份文件：1 个"))return 86;
  if(Btn("UnpackSearchBtn")==null||Btn("PackPrecheck")==null||Btn("PackVerifyBackup")==null||Get<System.Windows.Controls.ComboBox>("ProofFilter").Items.Count!=10)return 86;
  // Verify v1.9.7: step numbers removed from 4 stage titles, ProjectPanel & PackPanel have full 4-chip flow bars, BlueKiri & compliant ArchiveWorkshop
  foreach(var navName in new[]{"ExtractPage","ProjectPage","Review","PackPage"}){
   string tagStr=Btn(navName).Tag as string;
   if(String.IsNullOrEmpty(tagStr)||System.Text.RegularExpressions.Regex.IsMatch(tagStr,@"^\d+\."))return 87;
  }
  foreach(var chipName in new[]{"WizS1Ex","WizS2Ex","WizS3Ex","WizS4Ex","GoUnpackFromProj","WizS2Pj","GoProofFromProj","GoPackFromProj","WizS1Pr","WizS2Pr","WizS3Pr","WizS4Pr","WizS1Pk","WizS2Pk","WizS3Pk","WizS4Pk"}){
   var chip=Btn(chipName);
   if(chip==null||System.Text.RegularExpressions.Regex.IsMatch(chip.Content as string??"",@"^\d+\."))return 87;
  }
  if(Btn("OpenArchiveWorkshop")==null||Btn("OpenBlueKiri")==null||Btn("OpenBlueKiriProj")==null)return 87;
  if(Get<System.Windows.Controls.CheckBox>("XpSaveTime")==null||Get<System.Windows.Controls.CheckBox>("XpIncludeTerm")==null)return 87;
  SetBatchControlsEnabled(false);
  if(Btn("GoPackFromProj").IsEnabled||Btn("WizS4Pk").IsEnabled||Btn("OpenArchiveWorkshop").IsEnabled||Get<System.Windows.Controls.CheckBox>("XpFlat").IsEnabled||Get<System.Windows.Controls.CheckBox>("XpSaveTime").IsEnabled||Get<System.Windows.Controls.CheckBox>("XpIncludeTerm").IsEnabled){SetBatchControlsEnabled(true);return 87;}
  SetBatchControlsEnabled(true);
  string bkRoot=Path.Combine(wzRoot,"bk87");Directory.CreateDirectory(bkRoot);
  string bkSrc=Path.Combine(bkRoot,"scene.ks");
  string bkContent="[cm]\r\n;comment\r\n「おはよう」\r\n[namebox name=\"Hero\"]\r\n元気？\r\n";
  var utf8Bom=new System.Text.UTF8Encoding(false);
  byte[] pre87=System.Text.Encoding.UTF8.GetPreamble();byte[] body87=utf8Bom.GetBytes(bkContent);
  byte[] bomRaw=new byte[pre87.Length+body87.Length];
  Buffer.BlockCopy(pre87,0,bomRaw,0,pre87.Length);Buffer.BlockCopy(body87,0,bomRaw,pre87.Length,body87.Length);
  File.WriteAllBytes(bkSrc,bomRaw);
  var bkSplit=BlueKiriCore.SplitKs(bkSrc,bkRoot);
  if(bkSplit.TextLines!=3||bkSplit.Placeholders!=3)return 87;
  string bkReOut=Path.Combine(bkRoot,"re.ks");
  var bkRe=BlueKiriCore.ReinsertText(bkSplit.ScriptPath,bkSplit.TextPath,bkReOut);
  if(bkRe.Filled!=3||bkRe.Leftover!=0)return 87;
  byte[] reRaw=File.ReadAllBytes(bkReOut);
  if(BlueKiriCore.ReadText(bkReOut)!=bkContent.Replace("\r\n","\n")||System.Text.Encoding.Unicode.GetString(reRaw).IndexOf("\r\n",StringComparison.Ordinal)<0)return 87;
  // Verify BOM-less UTF-16LE/BE decode & missing-trailing-LF preservation & source-overwrite refusal
  if(BlueKiriCore.DecodeText(System.Text.Encoding.Unicode.GetBytes("abc\n"))!="abc\n")return 87;
  if(BlueKiriCore.DecodeText(System.Text.Encoding.BigEndianUnicode.GetBytes("abc\n"))!="abc\n")return 87;
  string bkNoLf=Path.Combine(bkRoot,"no_lf.txt");
  File.WriteAllBytes(bkNoLf,new System.Text.UTF8Encoding(false).GetBytes("L1\nL2\nL3"));
  string bkNoLfOut=Path.Combine(bkRoot,"re_nolf.ks");
  var bkNoLfRe=BlueKiriCore.ReinsertText(bkSplit.ScriptPath,bkNoLf,bkNoLfOut);
  if(bkNoLfRe.Filled!=3||!BlueKiriCore.ReadText(bkNoLfOut).EndsWith("L3\n"))return 87;
  bool selfOverwriteBlocked=false;
  try{BlueKiriCore.ReinsertText(bkSplit.ScriptPath,bkSplit.TextPath,bkSplit.ScriptPath);}catch{selfOverwriteBlocked=true;}
  if(!selfOverwriteBlocked)return 87;
  string bkTlTgt=Path.Combine(bkRoot,"tgt.txt");
  BlueKiriCore.WriteText(bkTlTgt,"「早安」\n[namebox name=\"Hero\"]\n你好吗？");
  string bkMix=Path.Combine(bkRoot,"mix.txt");
  var bkTl=BlueKiriCore.TlRead(bkSplit.TextPath,bkTlTgt,bkMix);
  if(bkTl.ChLines!=3||bkTl.EnLines!=3||bkTl.Missing!=0||bkTl.Extra!=0)return 87;
  string bkTlOut=Path.Combine(bkRoot,"tl_out.ks");
  var bkTlr=BlueKiriCore.TlReinsert(bkMix,bkSplit.ScriptPath,bkTlOut);
  if(bkTlr.Filled!=3||!BlueKiriCore.ReadText(bkTlOut).Contains("「早安」\n"))return 87;
  string awSrc=Path.Combine(bkRoot,"aw_src");Directory.CreateDirectory(Path.Combine(awSrc,"scenario"));
  string awSample=Path.Combine(awSrc,"scenario","ch1.ks");
  File.WriteAllText(awSample,"*start\r\nこんにちは\r\n",new System.Text.UTF8Encoding(false));
  File.WriteAllBytes(Path.Combine(awSrc,"bin.dat"),new byte[]{1,2,3,4,5});
  string awXp3=Path.Combine(bkRoot,"test_ts.xp3");
  int awCnt=ArchiveWorkshopCore.RepackDirectoryToXp3(awSrc,awXp3,new Xp3RepackOptions{Flatten=false,SaveTimestamps=true,OmitPathTerminators=false});
  if(awCnt!=2)return 87;
  string awFmt;
  var awIdx=ArchiveWorkshopCore.LoadArchiveIndex(awXp3,out awFmt);
  if(awIdx.Count!=2||awIdx[0].TimestampMs<=0||!awFmt.Contains("XP3"))return 87;
  var awExtOut=Path.Combine(bkRoot,"aw_ext");
  var awRes=ArchiveWorkshopCore.ExtractEntries(awXp3,awIdx,awExtOut,false,null,System.Threading.CancellationToken.None);
  if(awRes.Written.Count!=2||awRes.Errors.Count!=0||File.ReadAllText(Path.Combine(awExtOut,"scenario","ch1.ks")).Contains("こんにちは")==false)return 87;
  // Overwrite rejected by default & batch .. stem rejected
  var awReExt=ArchiveWorkshopCore.ExtractEntries(awXp3,awIdx,awExtOut,false,false,null,System.Threading.CancellationToken.None);
  if(awReExt.Written.Count!=0||awReExt.Errors.Count!=2)return 87;
  bool badStem=false;
  try{ArchiveWorkshopCore.SafeBatchSubdir(awExtOut,"...xp3");}catch{badStem=true;}
  if(!badStem)return 87;
  string awCsv=Path.Combine(bkRoot,"manifest.csv");
  ArchiveWorkshopCore.ExportManifestCsv(awCsv,new System.Collections.Generic.List<ArchiveEntryItem>{new ArchiveEntryItem{Path="=cmd|calc",UncompressedSize=1,CompressedSize=1}});
  if(!File.ReadAllText(awCsv).Contains("\"'=cmd|calc\""))return 87;
  // Verify KiriKiri built-in descramble mode 0, 1, 2 (keyless) & corrupted zlib CINFO rejection & path safety
  if(ArchiveWorkshopCore.IsSafeMemberPath("../evil.ks")||ArchiveWorkshopCore.IsSafeMemberPath("C:/win.ini")||ArchiveWorkshopCore.IsSafeMemberPath("$$$ This is a protected archive. $$$"))return 87;
  byte[] plainU16=System.Text.Encoding.Unicode.GetBytes("テスト");
  byte[] scr0=new byte[5+plainU16.Length];scr0[0]=0xFE;scr0[1]=0xFE;scr0[2]=0;scr0[3]=0xFF;scr0[4]=0xFE;
  Array.Copy(plainU16,0,scr0,5,plainU16.Length);
  for(int i=5;i<scr0.Length;i+=2){if(scr0[i+1]==0&&scr0[i]<0x20)continue;scr0[i]^=1;scr0[i+1]^=(byte)(scr0[i]&0xFE);}
  if(System.Text.Encoding.UTF8.GetString(ArchiveWorkshopCore.DescrambleKirikiriText(scr0))!="テスト")return 87;
  byte[] scr1=new byte[5+plainU16.Length];scr1[0]=0xFE;scr1[1]=0xFE;scr1[2]=1;scr1[3]=0xFF;scr1[4]=0xFE;
  for(int i=0;i<plainU16.Length;i+=2){ushort c=(ushort)(plainU16[i]|(plainU16[i+1]<<8));c=(ushort)(((c&0xAAAA)>>1)|((c&0x5555)<<1));scr1[5+i]=(byte)(c&0xFF);scr1[5+i+1]=(byte)((c>>8)&0xFF);}
  if(System.Text.Encoding.UTF8.GetString(ArchiveWorkshopCore.DescrambleKirikiriText(scr1))!="テスト")return 87;
  byte[] compU16=ArchiveWorkshopCore.ZlibCompress(plainU16);
  byte[] scr2=new byte[21+compU16.Length];scr2[0]=0xFE;scr2[1]=0xFE;scr2[2]=2;scr2[3]=0xFF;scr2[4]=0xFE;
  Array.Copy(BitConverter.GetBytes((ulong)compU16.Length),0,scr2,5,8);
  Array.Copy(BitConverter.GetBytes((ulong)plainU16.Length),0,scr2,13,8);
  Array.Copy(compU16,0,scr2,21,compU16.Length);
  if(System.Text.Encoding.UTF8.GetString(ArchiveWorkshopCore.DescrambleKirikiriText(scr2))!="テスト")return 87;
  bool badZlib=false;
  try{ArchiveWorkshopCore.ZlibDecompress(new byte[]{0x88,0x19,0,0,0,0},0);}catch{badZlib=true;}
  if(!badZlib)return 87;
  // Verify real parser-level encrypted XP3 flag & duplicate info rejection (zero cracking/bypass)
  Func<uint,bool,string> buildFlagXp3=(flags,dupInfo)=>{
   string xpPath=Path.Combine(bkRoot,"flag_"+Guid.NewGuid().ToString("N")+".xp3");
   byte[] nameB=System.Text.Encoding.Unicode.GetBytes("a.ks");
   using(var idxMs=new MemoryStream())
   using(var fc=new MemoryStream()){
    using(var im=new MemoryStream()){im.Write(BitConverter.GetBytes(flags),0,4);im.Write(BitConverter.GetBytes((ulong)1),0,8);im.Write(BitConverter.GetBytes((ulong)1),0,8);im.Write(BitConverter.GetBytes((ushort)(nameB.Length/2)),0,2);im.Write(nameB,0,nameB.Length);byte[] ib=im.ToArray();fc.Write(System.Text.Encoding.ASCII.GetBytes("info"),0,4);fc.Write(BitConverter.GetBytes((ulong)ib.Length),0,8);fc.Write(ib,0,ib.Length);if(dupInfo){fc.Write(System.Text.Encoding.ASCII.GetBytes("info"),0,4);fc.Write(BitConverter.GetBytes((ulong)ib.Length),0,8);fc.Write(new byte[4],0,4);fc.Write(ib,4,ib.Length-4);}}
    using(var sm=new MemoryStream()){sm.Write(BitConverter.GetBytes((uint)0),0,4);sm.Write(BitConverter.GetBytes((ulong)19),0,8);sm.Write(BitConverter.GetBytes((ulong)1),0,8);sm.Write(BitConverter.GetBytes((ulong)1),0,8);byte[] sb=sm.ToArray();fc.Write(System.Text.Encoding.ASCII.GetBytes("segm"),0,4);fc.Write(BitConverter.GetBytes((ulong)sb.Length),0,8);fc.Write(sb,0,sb.Length);}
    fc.Write(System.Text.Encoding.ASCII.GetBytes("adlr"),0,4);fc.Write(BitConverter.GetBytes((ulong)4),0,8);fc.Write(BitConverter.GetBytes(ArchiveWorkshopCore.ComputeAdler32(new byte[]{0x41})),0,4);
    byte[] fcb=fc.ToArray();idxMs.Write(System.Text.Encoding.ASCII.GetBytes("File"),0,4);idxMs.Write(BitConverter.GetBytes((ulong)fcb.Length),0,8);idxMs.Write(fcb,0,fcb.Length);
    byte[] idxb=idxMs.ToArray();
    using(var fs=new FileStream(xpPath,FileMode.CreateNew)){fs.Write(ArchiveWorkshopCore.Xp3Signature,0,ArchiveWorkshopCore.Xp3Signature.Length);fs.Write(BitConverter.GetBytes((ulong)20),0,8);fs.WriteByte(0x41);fs.WriteByte(0);fs.Write(BitConverter.GetBytes((ulong)idxb.Length),0,8);fs.Write(idxb,0,idxb.Length);}
   }
   return xpPath;
  };
  string encXp3=buildFlagXp3(1u<<31,false);
  var encParsed=ArchiveWorkshopCore.ParseXp3Index(encXp3);
  if(encParsed.Count!=1||!encParsed[0].IsEncrypted)return 87;
  bool encNeedsKey=false;
  try{ArchiveWorkshopCore.ReadXp3EntryData(encXp3,encParsed[0],false);}catch(IOException ex){encNeedsKey=ex.Message.Contains("XP3 加密方式");}
  if(!encNeedsKey)return 87;
  bool dupInfoRejected=false;
  try{ArchiveWorkshopCore.ParseXp3Index(buildFlagXp3(1u<<31,true));}catch(IOException){dupInfoRejected=true;}
  if(!dupInfoRejected)return 87;
  // Verify ZIP read-only browse, duplicate-name index precision & safe extract
  string awZip=Path.Combine(bkRoot,"sample.zip");
  using(var zfs=new FileStream(awZip,FileMode.CreateNew))
  using(var za=new System.IO.Compression.ZipArchive(zfs,System.IO.Compression.ZipArchiveMode.Create)){
   var ze1=za.CreateEntry("doc/hello.txt");
   using(var sw=new StreamWriter(ze1.Open(),new System.Text.UTF8Encoding(false)))sw.Write("zip-first");
   var ze2=za.CreateEntry("doc/hello.txt");
   using(var sw=new StreamWriter(ze2.Open(),new System.Text.UTF8Encoding(false)))sw.Write("zip-second");
  }
  var zItems=ArchiveWorkshopCore.LoadArchiveIndex(awZip,out awFmt);
  if(zItems.Count!=2||System.Text.Encoding.UTF8.GetString(ArchiveWorkshopCore.ReadEntryData(awZip,zItems[0],false))!="zip-first"||System.Text.Encoding.UTF8.GetString(ArchiveWorkshopCore.ReadEntryData(awZip,zItems[1],false))!="zip-second")return 87;
  string zExt=Path.Combine(bkRoot,"z_ext");
  var zRes=ArchiveWorkshopCore.ExtractEntries(awZip,new System.Collections.Generic.List<ArchiveEntryItem>{zItems[0]},zExt,false,false,null,System.Threading.CancellationToken.None);
  if(zRes.Written.Count!=1||File.ReadAllText(Path.Combine(zExt,"doc","hello.txt"))!="zip-first")return 87;
  // Verify v1.9.8: encrypted XP3 selection/extraction/repack, GARbro scheme library and generic archive bridge
  if(ArchiveExternal.Xp3Encryptions.Length!=5)return 88;
  if(!ArchiveExternal.IsArchiveName("a.7z")||!ArchiveExternal.IsArchiveName("a.xp3")||ArchiveExternal.IsArchiveName("a.txt"))return 88;
  if(!ArchiveExternal.IsQuickArchiveName("a.7z")||ArchiveExternal.IsQuickArchiveName("a.exe"))return 88;
  bool badEncRejected=false;
  try{ArchiveExternal.NormalizeEncryption("neko_vol9");}catch(ArgumentException){badEncRejected=true;}
  if(!badEncRejected)return 88;
  if(!ArchiveExternal.GarbroAvailable||!ArchiveExternal.KrkrXp3Available)return 88;
  string encDir88=Path.Combine(bkRoot,"enc88");Directory.CreateDirectory(encDir88);
  string encPlain88="加密回归明文：hello-neko";
  File.WriteAllBytes(Path.Combine(encDir88,"note.txt"),System.Text.Encoding.UTF8.GetBytes(encPlain88));
  string[] encNames88=new[]{"neko_vol0","neko_vol0_steam","neko_vol1","neko_vol1_steam"};
  foreach(string encName88 in encNames88){
   string encFile88=Path.Combine(bkRoot,"enc_"+encName88+".xp3");
   int rc88=ArchiveWorkshopCore.RepackDirectoryToXp3(encDir88,encFile88,new Xp3RepackOptions{Flatten=false,SaveTimestamps=false,OmitPathTerminators=true,Encryption=encName88});
   if(rc88!=1)return 88;
   var parsed88=ArchiveWorkshopCore.ParseXp3Index(encFile88);
   if(parsed88.Count!=1||!parsed88[0].IsEncrypted)return 88;
   string dec88=System.Text.Encoding.UTF8.GetString(ArchiveWorkshopCore.ReadXp3EntryData(encFile88,parsed88[0],false,encName88));
   if(dec88!=encPlain88)return 88;
   bool noneNeedsKey88=false;
   try{ArchiveWorkshopCore.ReadXp3EntryData(encFile88,parsed88[0],false);}catch(IOException ex){noneNeedsKey88=ex.Message.Contains("XP3 加密方式");}
   if(!noneNeedsKey88)return 88;
  }
  string encFile0=Path.Combine(bkRoot,"enc_neko_vol0.xp3");
  var encParsed0=ArchiveWorkshopCore.ParseXp3Index(encFile0);
  string encExt88=Path.Combine(bkRoot,"enc_ext88");
  var encOut88=ArchiveWorkshopCore.ExtractEntries(encFile0,encParsed0,encExt88,false,false,"neko_vol0",null,System.Threading.CancellationToken.None);
  if(encOut88.Written.Count!=1||File.ReadAllText(Path.Combine(encExt88,"note.txt"))!=encPlain88)return 88;
  var encSkip88=ArchiveWorkshopCore.ExtractEntries(encFile0,encParsed0,Path.Combine(bkRoot,"enc_skip88"),false,false,null,System.Threading.CancellationToken.None);
  if(encSkip88.SkippedEncrypted.Count!=1||encSkip88.Written.Count!=0)return 88;
  string garOut88=Path.Combine(bkRoot,"gar_ext88");
  string garZip88=Path.Combine(bkRoot,"gar88.zip");
  using(var gzfs=new FileStream(garZip88,FileMode.CreateNew))
  using(var gza=new System.IO.Compression.ZipArchive(gzfs,System.IO.Compression.ZipArchiveMode.Create)){
   var gze=gza.CreateEntry("doc/hello.txt");
   using(var gsw=new StreamWriter(gze.Open(),new System.Text.UTF8Encoding(false)))gsw.Write("gar-zip-first");
  }
  var garList88=ArchiveExternal.ListGarbro(garZip88,"");
  if(garList88.Entries.Count!=1||garList88.Entries[0].Path!="doc/hello.txt")return 88;
  byte[] garBytes88=ArchiveExternal.ReadGarbroEntryData(garZip88,garList88.Entries[0].Path,"");
  if(System.Text.Encoding.UTF8.GetString(garBytes88)!="gar-zip-first")return 88;
  var garEx88=ArchiveExternal.ExtractGarbro(garZip88,garOut88,"",new System.Collections.Generic.List<string>{garList88.Entries[0].Path},180000);
  if(garEx88.OkCount!=1||garEx88.FailedCount!=0||!File.Exists(Path.Combine(garOut88,"doc","hello.txt")))return 88;
  var schemes88=ArchiveExternal.LoadGarbroSchemes(false);
  if(schemes88.Count<100)return 88;
  // v1.9.8 review: a ZIP whose built-in parse yields no entries must fall back to GARbro, not show an empty archive.
  string prefixZip88=Path.Combine(bkRoot,"prefixed88.zip");
  byte[] goodZipBytes88=File.ReadAllBytes(garZip88);
  byte[] prefixZipBytes88=new byte[goodZipBytes88.Length+102];
  prefixZipBytes88[0]=0x4D;prefixZipBytes88[1]=0x5A;
  for(int j=2;j<102;j++)prefixZipBytes88[j]=0x30;
  Buffer.BlockCopy(goodZipBytes88,0,prefixZipBytes88,102,goodZipBytes88.Length);
  File.WriteAllBytes(prefixZip88,prefixZipBytes88);
  bool builtinEmpty88=false;
  try{string fmtTmp88;builtinEmpty88=ArchiveWorkshopCore.LoadArchiveIndex(prefixZip88,out fmtTmp88).Count==0;}catch{builtinEmpty88=true;}
  if(!builtinEmpty88)return 88;
  var aw88=new ArchiveWorkshopWindow(w,Path.GetDirectoryName(prefixZip88));
  aw88.Show();
  var openMi88=typeof(ArchiveWorkshopWindow).GetMethod("OpenArchive",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
  if(openMi88==null)return 88;
  openMi88.Invoke(aw88,new object[]{prefixZip88});
  var busyF88=typeof(ArchiveWorkshopWindow).GetField("busy",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
  var garbroF88=typeof(ArchiveWorkshopWindow).GetField("curGarbroMode",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
  var schemeF88=typeof(ArchiveWorkshopWindow).GetField("curGarbroScheme",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
  var allF88=typeof(ArchiveWorkshopWindow).GetField("allEntries",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
  var until88=DateTime.UtcNow.AddSeconds(12);
  while(DateTime.UtcNow<until88){
   aw88.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.Background,new Action(delegate{}));
   System.Threading.Thread.Sleep(30);
   if(!(bool)busyF88.GetValue(aw88)&&(bool)garbroF88.GetValue(aw88))break;
  }
  bool fallback88=(bool)garbroF88.GetValue(aw88)&&((System.Collections.IList)allF88.GetValue(aw88)).Count==1&&String.IsNullOrEmpty(schemeF88.GetValue(aw88) as string);
  aw88.Close();
  if(!fallback88)return 88;
  // Verify v1.9.9: Saku Saku scenario .txt block parsing, UTF-16LE BOM patch write-back and exact restore.
  string saku89root=Path.Combine(bkRoot,"saku89");
  string saku89dir=Path.Combine(saku89root,"data","scenario");
  Directory.CreateDirectory(saku89dir);
  string saku89file=Path.Combine(saku89dir,"Scenario_test.txt");
  string saku89src="; comment\r\n*start|\r\n@initscene\r\n【テスト子】\r\n「こんにちは、世界。」\r\n　二行目です。\r\n@msgoff\r\n　地の文です。\r\n\r\n【テスト子】\r\n「二つ目だよ」\r\n\r\n「…………」\r\n\r\n[振動]\r\n";
  byte[] saku89orig=Extraction.EncodeText(saku89src,"cp932");
  File.WriteAllBytes(saku89file,saku89orig);
  File.WriteAllText(Path.Combine(saku89dir,"notes.txt"),"just notes\r\n@not saku");
  var saku89model=Extraction.Scan(saku89root,"cp932");
  if(saku89model.Engine!="TyranoScript / KAG"||saku89model.Rows.Count!=4||
      !saku89model.Rows[0].Text.Contains("\n　二行目です。")||saku89model.Rows[0].Location.IndexOf(".txt:")<0||
      saku89model.Rows[1].Role!="旁白"||saku89model.Rows[2].Text!="「二つ目だよ」"||
      saku89model.Rows[3].Text!="「…………」")return 89;
  saku89model.Rows[0].Target="「你好，世界。」\n　第二行。";
  var saku89patch=BuildEx(saku89root,saku89model,true);
  if(saku89patch.Count!=1||saku89patch[0].Name!="data\\scenario\\Scenario_test.txt")return 89;
  Install(saku89root,saku89patch,false);
  byte[] saku89patched=File.ReadAllBytes(saku89file);
  if(saku89patched.Length<2||saku89patched[0]!=0xFF||saku89patched[1]!=0xFE)return 89;
  var saku89again=Extraction.Scan(saku89root,"cp932");
  if(saku89again.Rows.Count!=4||saku89again.Rows[0].Text.Contains("こんにちは")||!saku89again.Rows[0].Text.Contains("你好，世界。"))return 89;
  Install(saku89root,saku89patch,true);
  if(Hash(File.ReadAllBytes(saku89file))!=Hash(saku89orig))return 89;
  // Verify v1.9.10: Saku scenario patches take the Cx-encrypted patch2.xp3 override path,
  // with backup/restore markers and no fallback to loose UTF-16 files.
  if(!IsSakuCxPatch(saku89patch))return 90;
  if(IsSakuCxPatch(new List<PatchFile>{new PatchFile{Name="game\\script.rpy"}}))return 90;
  if(IsSakuCxPatch(new List<PatchFile>()))return 90;
  if(!ArchiveExternal.GarbroCxRepackAvailable)return 90;
  File.WriteAllBytes(Path.Combine(saku89root,"sakusaku.exe"),new byte[]{0});
  string saku90target=Path.Combine(saku89root,"patch2.xp3");
  string saku90backup=saku90target+".vn-original";
  string saku90marker=saku90target+".vn-created";
  File.WriteAllBytes(saku90target,new byte[]{1,2,3});
  string saku90msg=InstallSakuCxPatch(saku89root,saku89patch);
  if(!File.Exists(saku90target)||!File.Exists(saku90backup)||File.Exists(saku90marker)||new FileInfo(saku90target).Length<64||saku90msg.IndexOf("Cx",StringComparison.OrdinalIgnoreCase)<0)return 90;
  bool saku90againRejected=false;
  try{InstallSakuCxPatch(saku89root,saku89patch);}catch(IOException){saku90againRejected=true;}
  if(!saku90againRejected)return 90;
  byte[] installed90=File.ReadAllBytes(saku90target);
  File.WriteAllText(saku90target,"changed");
  try{RestoreSakuCxPatch(saku89root);return 190;}catch(IOException){}
  if(File.ReadAllText(saku90target)!="changed")return 191;
  File.WriteAllBytes(saku90target,installed90);
  File.WriteAllText(saku90backup,"changed");
  try{RestoreSakuCxPatch(saku89root);return 192;}catch(IOException){}
  File.WriteAllBytes(saku90backup,new byte[]{1,2,3});
  RestoreSakuCxPatch(saku89root);
  if(!File.Exists(saku90target)||new FileInfo(saku90target).Length!=3||File.Exists(saku90backup))return 90;
  byte[] saku90bytes=File.ReadAllBytes(saku90target);
  if(saku90bytes.Length!=3||saku90bytes[0]!=1||saku90bytes[1]!=2||saku90bytes[2]!=3)return 90;
  File.Delete(saku90target);
  InstallSakuCxPatch(saku89root,saku89patch);
  if(!File.Exists(saku90marker)||File.Exists(saku90backup)||!File.Exists(saku90target))return 90;
  RestoreSakuCxPatch(saku89root);
  if(File.Exists(saku90target)||File.Exists(saku90marker))return 90;
  if(AutoVerifyInputDir(@"C:\")!=""||AutoVerifyInputDir("C:")!="")return 193;
  string fixtureSrc=Path.Combine(bkRoot,"fake-src"),fixtureDst=Path.Combine(bkRoot,"unmanaged");
  Directory.CreateDirectory(fixtureSrc);Directory.CreateDirectory(fixtureDst);
  foreach(var n in new[]{"sakusaku.exe","data.xp3","patch.xp3"})File.WriteAllText(Path.Combine(fixtureSrc,n),"fixture");
  string keep=Path.Combine(fixtureDst,"keep.txt");File.WriteAllText(keep,"keep");
  try{AutoVerifyCreateTestCopy(fixtureSrc,fixtureDst,delegate{},System.Threading.CancellationToken.None);return 195;}
  catch(IOException ex){if(!ex.Message.Contains("副本标记"))throw;}
  if(File.ReadAllText(keep)!="keep")return 196;
  try{ArchiveExternal.ExtractGarbro(keep,fixtureDst,"",new[]{"bad\nname"},1000);return 197;}catch(IOException){}
  try{ReadPatch(keep);return 198;}catch(ArgumentException){}catch(IOException){}
  if(ArchiveExternal.Quote(@"C:\")!="\"C:\\\\\"")return 194;
  // Verify v1.9.11: auto-verify screen clf + CJK helpers (no game needed).
  if(!AutoVerifyContainsCjk("话题的后续……啊，对了"))return 91;
  if(AutoVerifyCountCjk("话题的后续……啊，对了")!=8)return 91;
  if(AutoVerifyContainsCjk("plain ascii only"))return 91;
  using(var clsBmp=new System.Drawing.Bitmap(200,200)){
   using(var cg1=System.Drawing.Graphics.FromImage(clsBmp))cg1.Clear(System.Drawing.Color.FromArgb(248,221,221));
   if(AutoVerifyClassify(clsBmp)!="warning")return 91;
   using(var cg2=System.Drawing.Graphics.FromImage(clsBmp))cg2.Clear(System.Drawing.Color.FromArgb(220,200,150));
   if(AutoVerifyClassify(clsBmp)!="load")return 91;
   using(var cg3=System.Drawing.Graphics.FromImage(clsBmp))cg3.Clear(System.Drawing.Color.FromArgb(160,160,170));
   if(AutoVerifyClassify(clsBmp)!="dim")return 91;
   using(var cg4=System.Drawing.Graphics.FromImage(clsBmp))cg4.Clear(System.Drawing.Color.FromArgb(245,245,245));
   if(AutoVerifyClassify(clsBmp)!="white")return 91;
  }
  // Verify v1.9.12: workflow orchestrator report/state helpers (no game needed).
  var flowRep=new WorkflowReport{Result="通过",StartedAt="2027-01-01 03:00:00",FinishedAt="2027-01-01 03:01:00",RowsTotal=49721,RowsTranslated=49721,PatchFiles=172,Restored=true};
  flowRep.Steps.Add(new WorkflowStepInfo{Id="preflight",Title="预检",Status="done",Detail="ok"});
  flowRep.Steps.Add(new WorkflowStepInfo{Id="verify",Title="实机验收",Status="done",Detail="OCR ok"});
  flowRep.Verification=new AutoVerifyReport{Passed=true,CjkCount=8,CjkRatio=0.727,OcrText="话题的后续"};
  flowRep.Log.Add("preflight ok");
  string flowMd=WorkflowMarkdown(flowRep);
  if(flowMd.IndexOf("Saku 全流程自动任务报告",StringComparison.Ordinal)<0||flowMd.IndexOf("preflight")<0||flowMd.IndexOf("| 实机验收 | done |",StringComparison.Ordinal)<0)return 92;
  string flowJs=Json().Serialize(flowRep);
  var flowBack=Json().Deserialize<WorkflowReport>(flowJs);
  if(flowBack.Steps.Count!=2||flowBack.Verification==null||!flowBack.Verification.Passed||flowBack.Verification.CjkCount!=8||flowBack.RowsTotal!=49721||flowBack.PatchFiles!=172||!flowBack.Restored)return 92;
  var flowStep=WorkflowStep(flowBack,"preflight","预检");
  if(flowStep!=flowBack.Steps[0]||!WorkflowDone(flowBack,"preflight")||WorkflowDone(flowBack,"missing"))return 92;
  if(WorkflowSafeFile(" \"C:\\temp\\a.vnpatch\" ")!="C:\\temp\\a.vnpatch")return 92;
  var flowProf=new WorkflowGameProfile();
  if(flowProf.ExeName!="sakusaku.exe"||flowProf.WindowTitleContains!="Saku Saku"||flowProf.OverlayName!="patch2.xp3"||flowProf.Scheme!="Koi ga Saku Koro Sakura Doki"||!flowProf.RebuildCopy||!flowProf.CloseGame||!flowProf.RestoreAfterSuccess)return 92;
  // Verify v2.0.1: Concept C-v2 app icon embedded, sidebar badge bound, window icons applied, SplashWindow renders cleanly, version 2.0.1.
  var ic93=AppIconImage as System.Windows.Media.Imaging.BitmapSource;
  if(ic93==null||ic93.PixelWidth!=256||ic93.PixelHeight!=256||w.Icon==null)return 93;
  var bi93=w.FindName("BrandIcon") as System.Windows.Controls.Image;
  if(bi93==null||bi93.Source==null)return 93;
  string ver93=(string)typeof(SplashWindow).GetField("DisplayVersion").GetValue(null);
  if(ver93!="v2.1.1")return 93;
  var assocIc93=System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location);
  if(assocIc93==null)return 93;
  assocIc93.Dispose();
  var splash93=new SplashWindow();
  splash93.SettleForPreview();
  var spRoot93=(FrameworkElement)splash93.Content;
  spRoot93.Measure(new Size(468,316));spRoot93.Arrange(new Rect(0,0,468,316));spRoot93.UpdateLayout();
  if(Environment.GetEnvironmentVariable("VN_PREVIEW_SPLASH")=="yes"){
   var spOut=Environment.GetEnvironmentVariable("VN_PREVIEW_SPLASH_PATH");
   if(!String.IsNullOrEmpty(spOut)){
    var spDv=new System.Windows.Media.DrawingVisual();
    using(var spDc=spDv.RenderOpen()){
     spDc.DrawRectangle(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(10,16,24)),null,new Rect(0,0,468,316));
     spDc.DrawRectangle(new System.Windows.Media.VisualBrush(spRoot93){Stretch=System.Windows.Media.Stretch.None},null,new Rect(0,0,468,316));
    }
    var spRtb=new System.Windows.Media.Imaging.RenderTargetBitmap(468,316,96,96,System.Windows.Media.PixelFormats.Pbgra32);
    spRtb.Render(spDv);
    var spEnc=new System.Windows.Media.Imaging.PngBitmapEncoder();spEnc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(spRtb));
    using(var spFs=File.Create(spOut))spEnc.Save(spFs);
   }
  }
  splash93.Close();
  // Verify v2.1.0: developer UX shell, dark ComboBox/ToolTip/ContextMenu styles, non-destructive QuickTranslate,
  // scoped batch replace + undo, live row lint, glossary validator, 150-file scope list, WorkflowWindow checkbox binding,
  // LogBus history, and unsaved in-memory Review persistence.
  if(w.TryFindResource(typeof(System.Windows.Controls.ComboBox))==null||w.TryFindResource(typeof(System.Windows.Controls.ToolTip))==null||w.TryFindResource(typeof(System.Windows.Controls.ContextMenu))==null)return 9401;
  if(Get<System.Windows.Controls.ComboBox>("ProofFilter").Items.Count!=10)return 9402;
  foreach(string uxName in new[]{"ContextBar","OpenProjectDirBtn","LogDrawerPanel","LogDrawerBox","CopyStatusBtn","ToggleLogDrawerBtn","ToastHost","GlobalDropOverlay","BatchProgressPanel","BatchProgressBar","BatchMetricsText","ProofSample5","UndoReplaceBatch","BatchLockSel","BatchUnlockSel","ProofPrevLine","ProofNextLine","ProofLintBar","ProofSaveState","UnpackPickDirBtn","UnpackPreviewBox","SettingsDirtyBadge","RefreshEngineBtn","QuickDirtyHint"}){
   if(w.FindName(uxName)==null)return 9403;
  }
  // Input change keeps Output intact and shows dirty hint
  lastTranslatedInput="hello";
  Box("Input").Text="hello";Box("Output").Text="你好";
  Box("Input").Text="hello ";
  if(Box("Output").Text!="你好"||Get<System.Windows.Controls.TextBlock>("QuickDirtyHint").Visibility!=Visibility.Visible)return 9404;
  Box("Input").Clear();Box("Output").Clear();lastTranslatedInput=null;
  // Scoped batch replace + undo skips locked rows
  var svCur94=current;string svPf94=projectFile;bool svPd94=projectDirty;
  try{
   var uxProj=new Extraction{Engine="ux-test"};
   uxProj.FileEncodings["data\\scenario\\a.ks"]="cp932";
   var r94a=new Segment{Location="data\\scenario\\a.ks:1.0",Role="Hero",Text="[r]Hello",Target="[r]你好旧词",Locked=false};
   var r94b=new Segment{Location="data\\scenario\\a.ks:2.0",Role="Hero",Text="World",Target="旧词世界",Locked=true};
   var r94c=new Segment{Location="data\\scenario\\a.ks:3.0",Role="Hero",Text="End",Target="旧词结束",Locked=false};
   uxProj.Rows.Add(r94a);uxProj.Rows.Add(r94b);uxProj.Rows.Add(r94c);
   batchReplaceUndo.Clear();
   int rep94=ApplyBatchReplace(new[]{r94a,r94b},"旧词","新词",true);
   if(rep94!=1||r94a.Target!="[r]你好新词"||r94b.Target!="旧词世界"||r94c.Target!="旧词结束")return 9405;
   UndoLastBatchReplace();
   if(r94a.Target!="[r]你好旧词"||r94b.Target!="旧词世界"||batchReplaceUndo.Count!=0)return 9406;
   // Live row lint checks
   current=uxProj;projectFile=null;
   string lv94;
   ComputeRowLint(r94a,"",out lv94);if(lv94!="Warn")return 9407;
   ComputeRowLint(r94a,"你好",out lv94);if(lv94!="Err")return 9408;
   ComputeRowLint(r94a,"[r]好[cmd]",out lv94);if(lv94!="Err")return 9409;
   ComputeRowLint(r94a,"[r]这是测试",out lv94);if(lv94!="Err")return 9410;
   ComputeRowLint(r94c,"終わり",out lv94);if(lv94!="Ok")return 9411;
   // In-memory Review entry without SaveFileDialog + preserves ItemsSource across page switch
   if(proof!=null)proof.ItemsSource=null;
   Page(3,false);
   if(proof==null||proof.Items.Count!=3)return 9412;
   var srcRef94=proof.ItemsSource;
   Page(0,false);
   if(!Object.ReferenceEquals(proof.ItemsSource,srcRef94))return 9413;
   Page(3,false);
   if(!Object.ReferenceEquals(proof.ItemsSource,srcRef94))return 9414;
   // Optional ProofPanel visual preview capture
   if(Environment.GetEnvironmentVariable("VN_PREVIEW_PROOF")=="yes"){
    var prOut=Environment.GetEnvironmentVariable("VN_PREVIEW_PROOF_PATH");
    if(!String.IsNullOrEmpty(prOut)){
     w.UpdateLayout();
     var prRoot94=(FrameworkElement)w.Content;
     prRoot94.Measure(new Size(1190,790));prRoot94.Arrange(new Rect(0,0,1190,790));prRoot94.UpdateLayout();
     var prRtb=new System.Windows.Media.Imaging.RenderTargetBitmap(1190,790,96,96,System.Windows.Media.PixelFormats.Pbgra32);
     prRtb.Render(prRoot94);
     var prEnc=new System.Windows.Media.Imaging.PngBitmapEncoder();prEnc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(prRtb));
     using(var prFs=File.Create(prOut))prEnc.Save(prFs);
    }
   }
  }finally{current=svCur94;projectFile=svPf94;projectDirty=svPd94;batchReplaceUndo.Clear();if(proof!=null)proof.ItemsSource=null;Page(0,false);}
  // Glossary line validator
  int gv94,gb94,gd94;
  ValidateTermsLines("Hero=主角\n#comment\nbadline\nHero=英雄\nYuma=悠马",out gv94,out gb94,out gd94);
  if(gv94!=3||gb94!=1||gd94!=1)return 9415;
  // 150-file scope list must NOT truncate at 90
  var many94=new Extraction{Engine="many-files"};
  for(int fi94=0;fi94<150;fi94++)many94.Rows.Add(new Segment{Location=String.Format("scenario\\s{0:D3}.ks:1.0",fi94),Text="hi",Target=""});
  var scopes94=PatchWorkbench.CollectScopes(many94,null);
  if(!scopes94.Exists(sc=>sc.Prefix=="scenario\\s149.ks"))return 9416;
  // WorkflowReport version synced to SplashWindow.DisplayVersion & WorkflowWindow reads saved checkboxes
  var wr94=new WorkflowReport();
  if(wr94.Version!="2.1.1")return 9417;
  // Verify B5 dark ComboBox XAML template instantiates cleanly + M16 log redaction
  var testCb94=new System.Windows.Controls.ComboBox();testCb94.Items.Add("a");
  DevTheme.ApplyDarkCombo(testCb94);
  if(testCb94.Style==null||!testCb94.ApplyTemplate())return 9418;
  if(RedactForLog("https://example.com/api?api_key=SECRET123").Contains("SECRET123"))return 9419;
  if(RedactForLog("error Bearer mytoken123456").Contains("mytoken123456"))return 9420;
  // Verify M14 truncated marker never matches Prefix=""
  var over94=new Extraction{Engine="over"};
  for(int oi94=0;oi94<2010;oi94++)over94.Rows.Add(new Segment{Location=String.Format("sc\\f{0:D4}.ks:1.0",oi94),Text="x",Target=""});
  var overScopes94=PatchWorkbench.CollectScopes(over94,null);
  if(!overScopes94.Exists(sc=>sc.Prefix=="__TRUNCATED__"))return 9421;
  var wp94=new WorkflowGameProfile{CloseGame=false,RestoreAfterSuccess=false};
  var ww94=new WorkflowWindow(w,wp94,null);
  var closeF94=typeof(WorkflowWindow).GetField("closeChk",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
  var restF94=typeof(WorkflowWindow).GetField("restoreChk",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
  if(((System.Windows.Controls.CheckBox)closeF94.GetValue(ww94)).IsChecked==true||((System.Windows.Controls.CheckBox)restF94.GetValue(ww94)).IsChecked==true){ww94.Close();return 9422;}
  ww94.Close();
  // LogBus preserves error level & history count
  PushLog("模拟严重错误：测试保留","Err");
  if(lastStatusLevel!="Err"||logHistory.Count<1||logHistory[logHistory.Count-1].Level!="Err")return 9423;
  if(!Get<System.Windows.Controls.Button>("ToggleLogDrawerBtn").Content.ToString().Contains(logHistory.Count.ToString()))return 9424;
  PushLog("状态测试恢复","Ok");
  // Verify v2.0.3 Module E: BlueKiri output naming, chronological PackLog, PackPanel controls, sanitized config roundtrip (no secrets)
  if(BlueKiriWindow.DeriveOutputName("C:\\tmp\\ch01_script.txt","_out.ks")!="ch01_out.ks")return 9501;
  if(BlueKiriWindow.DeriveOutputName("C:\\tmp\\ch01_text.txt","_mix.txt")!="ch01_mix.txt")return 9502;
  foreach(string eName in new[]{"PackOpenOutDirBtn","PackLogCopyBtn","PackLogClearBtn","ExportConfigBtn","ImportConfigBtn","ResetDefaultsBtn","OpenAutoVerify","OpenFullFlow"}){
   if(w.FindName(eName)==null)return 9503;
  }
  var pl95=Get<System.Windows.Controls.TextBox>("PackLog");
  pl95.Text="等待操作：reset";
  AppendPackLog("FIRST_LINE");
  AppendPackLog("SECOND_LINE");
  if(pl95.Text.IndexOf("FIRST_LINE")<0||pl95.Text.IndexOf("SECOND_LINE")<=pl95.Text.IndexOf("FIRST_LINE"))return 9504;
  var cfgSrc95=new Profile{Protocol=10,SourceLang=1,TargetLang=0,Temperature=0.4,RequestTimeoutSec=90,RequestLimit=50,Secret="TOPSECRET",DsSecret="DSSECRET",DeepLSecret="DLSECRET",LibreSecret="LBSECRET",GlobalTerms="a=b"};
  var cfgDict95=BuildSanitizedConfigDict(cfgSrc95);
  string cfgJson95=Json().Serialize(cfgDict95);
  if(cfgJson95.Contains("TOPSECRET")||cfgJson95.Contains("DSSECRET")||cfgJson95.Contains("DLSECRET")||cfgJson95.Contains("LBSECRET")||cfgJson95.Contains("Games"))return 9505;
  var cfgDst95=new Profile{Secret="KEEP_ME"};
  ApplySanitizedConfigDict(cfgDst95,cfgDict95);
  if(cfgDst95.Secret!="KEEP_ME"||cfgDst95.Temperature!=0.4||cfgDst95.RequestTimeoutSec!=90||cfgDst95.GlobalTerms!="a=b")return 9506;
  // Negative checks from Longlong v2.0.3 audit: URL query stripping, invalid version rejection, invalid URL rejection
  var cfgTok95=new Profile{Url="https://example.com/v1?api_key=LEAK999",Prompt="use sk-abcdef1234567890"};
  string tokJs95=Json().Serialize(BuildSanitizedConfigDict(cfgTok95));
  if(tokJs95.Contains("LEAK999")||tokJs95.Contains("sk-abcdef1234567890"))return 9507;
  bool badVer95=false;try{ApplySanitizedConfigDict(new Profile(),new System.Collections.Generic.Dictionary<string,object>{{"version",99}});}catch{badVer95=true;}
  if(!badVer95)return 9508;
  bool badUrl95=false;try{ApplySanitizedConfigDict(new Profile(),new System.Collections.Generic.Dictionary<string,object>{{"version",1},{"url","http://evil.example.com/v1"}});}catch{badUrl95=true;}
  if(!badUrl95)return 9509;
  // Verify v2.0.4 Module F: UI-only live status badges (missing-key warning, click-through badge, edit-pause badge)
  foreach(string fName in new[]{"LiveQuickWarn","ClickThroughBadge","LiveEditPauseBadge"}){
   if(w.FindName(fName)==null)return 9601;
  }
  int svProto96=p.Protocol;string svDsSec96=p.DsSecret;bool svCt96=p.OverlayClickThrough;
  try{
   p.Protocol=10;p.DsSecret="";UpdateLiveQuickWarn();
   if(Get<System.Windows.Controls.TextBlock>("LiveQuickWarn").Visibility!=Visibility.Visible||!Get<System.Windows.Controls.TextBlock>("LiveQuickWarn").Text.Contains("DeepSeek"))return 9602;
   p.DsSecret="DUMMY_DPAPI_MARKER";UpdateLiveQuickWarn();
   if(Get<System.Windows.Controls.TextBlock>("LiveQuickWarn").Visibility!=Visibility.Collapsed)return 9603;
   p.OverlayClickThrough=true;ApplyOverlayStyle();
   if(((FrameworkElement)w.FindName("ClickThroughBadge")).Visibility!=Visibility.Visible)return 9604;
   p.OverlayClickThrough=false;ApplyOverlayStyle();
   if(((FrameworkElement)w.FindName("ClickThroughBadge")).Visibility!=Visibility.Collapsed)return 9605;
   // Spoofed localhost host must NOT be treated as loopback; real loopback HTTP requires no key
   string svUrl96=p.Url,svMod96=p.Model,svSec96=p.Secret,svDl96=p.DeepLSecret;
   try{
    p.Protocol=0;p.Url="http://localhost.example.com/v1";p.Model="m";p.Secret="";UpdateLiveQuickWarn();
    if(Get<System.Windows.Controls.TextBlock>("LiveQuickWarn").Visibility!=Visibility.Visible)return 9606;
    p.Url="http://127.0.0.1:11434/v1";p.Model="m";p.Secret="";UpdateLiveQuickWarn();
    if(Get<System.Windows.Controls.TextBlock>("LiveQuickWarn").Visibility!=Visibility.Collapsed)return 9607;
    p.Protocol=7;p.DeepLSecret="";UpdateLiveQuickWarn();
    if(Get<System.Windows.Controls.TextBlock>("LiveQuickWarn").Visibility!=Visibility.Visible)return 9608;
    p.Protocol=5;UpdateLiveQuickWarn();
    if(Get<System.Windows.Controls.TextBlock>("LiveQuickWarn").Visibility!=Visibility.Collapsed)return 9609;
    // HOOK mode suppresses OCR-only edit pause badge even if called directly
    string svSp96=streamPath;streamPath="HOOK";UpdateLiveEditPauseBadge();
    if(((FrameworkElement)w.FindName("LiveEditPauseBadge")).Visibility!=Visibility.Collapsed){streamPath=svSp96;return 9610;}
    streamPath=svSp96;
   }finally{p.Url=svUrl96;p.Model=svMod96;p.Secret=svSec96;p.DeepLSecret=svDl96;}
  }finally{p.Protocol=svProto96;p.DsSecret=svDsSec96;p.OverlayClickThrough=svCt96;ApplyOverlayStyle();UpdateLiveQuickWarn();}
  // Verify v2.0.5 closure fixes: B2 deferred dirty clear, B-01 non-flushing refresh (Undo & batch),
  // H2 URL userinfo/key/fragment redaction, key-drop slot detection, ArchiveWorkshop busy nav lock + restore,
  // PackLog ultra-long single-line truncation + full state restore.
  var svCur97=current;string svPf97=projectFile;bool svPd97=projectDirty;var svHook97=unsavedProjectPromptHook;
  var svFocus97=focus;var svPs97=savedProofSource;int svPi97=savedProofIndex;var svPo97=savedProofOwner;
  var svItems97=proof!=null?proof.ItemsSource:null;
  int svSel97=proof!=null?proof.SelectedIndex:-1;
  string svPText97=Box("ProofText").Text,svPSrc97=Box("ProofSource").Text;
  var svPfIdx97=Get<System.Windows.Controls.ComboBox>("ProofFilter").SelectedIndex;
  bool svOo97=Get<System.Windows.Controls.CheckBox>("OnlyOpen").IsChecked==true;
  string svQ97=Box("Query").Text;
  var pl97=Get<System.Windows.Controls.TextBox>("PackLog");
  string svPackLog97=pl97.Text;
  bool svChanging97=changing;
  try{
   var mem97=new Extraction{Engine="v205-test"};
   var seg97=new Segment{Location="a.ks:1.0",Text="hi",Target="B",Locked=false};
   seg97.History.Add("A");
   mem97.Rows.Add(seg97);
   current=mem97;projectFile=null;projectDirty=true;
   unsavedProjectPromptHook=()=>MessageBoxResult.Cancel;
   if(ConfirmUnsavedProject()||!projectDirty)return 9701;
   unsavedProjectPromptHook=()=>MessageBoxResult.No;
   if(!ConfirmUnsavedProject()||!projectDirty)return 9702;
   // 9703: positive + negative SanitizeConfigUrl checks (must keep valid HTTPS & loopback HTTP, strip creds/query/frag, reject public HTTP & secret paths)
   string sanHttps97=SanitizeConfigUrl("https://user:pass@api.example.com/v1?api_key=SECRET#frag");
   if(sanHttps97!="https://api.example.com/v1")return 9703;
   if(SanitizeConfigUrl("http://127.0.0.1:11434/v1?k=1")!="http://127.0.0.1:11434/v1")return 9703;
   if(SanitizeConfigUrl("http://evil.example.com/v1")!="")return 9703;
   if(SanitizeConfigUrl("https://api.example.com/sk-abcdef1234567890/v1")!="")return 9703;
   if(SanitizeConfigUrl("https://example.com/api_key/TESTSECRET123/v1")!="")return 9703;
   // 9704: exact RedactForLog outputs (must preserve safe text while redacting user:pass@, query, #fragment, standalone #token=, Bearer%20, Bearer +/=, sk- +/=)
   if(RedactForLog("https://alice:hunter2@api.example.com/v1?api_key=QSECRET")!="https://***@api.example.com/v1?***")return 9704;
   if(RedactForLog("https://example.com/v1#token=FSECRET")!="https://example.com/v1#***")return 9704;
   if(RedactForLog("#token=TESTSECRET")!="#token=***")return 9704;
   string red97c=RedactForLog("msg Bearer%20encTok123456 ok Bearer raw+tok/123= sk-abc+def/123= end");
   if(red97c!="msg Bearer *** ok Bearer *** *** end")return 9704;
   // 9705: URL-changed DPAPI slot detection
   var oldSlot97=new Profile{Url="https://api.openai.com/v1",Secret="s1",DsUrl="https://api.deepseek.com",DsSecret=""};
   var newSlot97=new Profile{Url="https://other.example.com/v1",Secret="s1",DsUrl="https://alt.deepseek.com",DsSecret=""};
   var chg97=FindUrlChangedSecretSlots(oldSlot97,newSlot97);
   if(chg97.Count!=1||chg97[0]!="通用 API")return 9705;
   // 9706: B-01 regression — real Undo button click & batch mutation under filter must NOT be overwritten by stale ProofText via Flush()
   Get<System.Windows.Controls.ComboBox>("ProofFilter").SelectedIndex=0;
   Get<System.Windows.Controls.CheckBox>("OnlyOpen").IsChecked=true;
   Box("Query").Clear();
   FilterProof();
   if(proof.Items.Count!=1||focus!=seg97)return 9706;
   changing=true;Box("ProofText").Text="B";changing=false;
   Btn("Undo").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
   if(seg97.Target!="A"||seg97.History.Count!=0||Box("ProofText").Text!="A")return 9706;
   // Batch filling current empty unlocked row under filter must persist
   seg97.Target="";changing=true;Box("ProofText").Text="";changing=false;
   seg97.Target="批翻结果";
   RefreshProofViewAfterMutation();
   if(seg97.Target!="批翻结果"||Box("ProofText").Text!="批翻结果")return 9706;
   seg97.Locked=true;
   RefreshProofViewAfterMutation();
   if(proof.Items.Count!=0)return 9706;
   // 9707: ArchiveWorkshop busy lock disables & properly restores non-empty history buttons
   var aw97=new ArchiveWorkshopWindow(w,root);
   try{
    var nb97=(System.Collections.Generic.List<string>)typeof(ArchiveWorkshopWindow).GetField("navBack",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(aw97);
    var nf97=(System.Collections.Generic.List<string>)typeof(ArchiveWorkshopWindow).GetField("navFwd",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(aw97);
    nb97.Add(root);nf97.Add(root);
    var setBusy97=typeof(ArchiveWorkshopWindow).GetMethod("SetBusy",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
    var drv97=(System.Windows.Controls.ComboBox)typeof(ArchiveWorkshopWindow).GetField("driveBox",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(aw97);
    var pb97=(System.Windows.Controls.TextBox)typeof(ArchiveWorkshopWindow).GetField("pathBox",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(aw97);
    var bk97=(System.Windows.Controls.Button)typeof(ArchiveWorkshopWindow).GetField("bBack",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(aw97);
    var fw97=(System.Windows.Controls.Button)typeof(ArchiveWorkshopWindow).GetField("bFwd",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(aw97);
    setBusy97.Invoke(aw97,new object[]{false,null});
    bool preReady97=drv97.IsEnabled&&pb97.IsEnabled&&bk97.IsEnabled&&fw97.IsEnabled;
    setBusy97.Invoke(aw97,new object[]{true,null});
    bool busyLocked97=!drv97.IsEnabled&&!pb97.IsEnabled&&!bk97.IsEnabled&&!fw97.IsEnabled;
    setBusy97.Invoke(aw97,new object[]{false,null});
    bool postRestored97=drv97.IsEnabled&&pb97.IsEnabled&&bk97.IsEnabled&&fw97.IsEnabled;
    if(!preReady97||!busyLocked97||!postRestored97)return 9707;
   }finally{aw97.Close();}
   // 9708: PackLog ultra-long single line + subsequent append
   pl97.Text="等待操作：reset";
   AppendPackLog(new string('A',26000));
   if(!pl97.Text.Contains("超长单行")||pl97.Text.Length>24700)return 9708;
   AppendPackLog("TAIL_AFTER_TRUNC");
   if(!pl97.Text.Contains("TAIL_AFTER_TRUNC"))return 9708;
  }finally{
   unsavedProjectPromptHook=svHook97;focus=null;changing=true;current=null;
   Get<System.Windows.Controls.ComboBox>("ProofFilter").SelectedIndex=svPfIdx97;
   Get<System.Windows.Controls.CheckBox>("OnlyOpen").IsChecked=svOo97;
   Box("Query").Text=svQ97;
   if(proof!=null){proof.ItemsSource=svItems97;proof.SelectedIndex=svSel97;}
   current=svCur97;projectFile=svPf97;projectDirty=svPd97;
   Box("ProofText").Text=svPText97;Box("ProofSource").Text=svPSrc97;
   savedProofSource=svPs97;savedProofIndex=svPi97;savedProofOwner=svPo97;
   focus=svFocus97;changing=svChanging97;
   pl97.Text=svPackLog97;
   UpdateContextBar();
  }
  // Verify v2.1.1: GARbro writable archive formats, XP3 scheme repack parity, WARN extraction, and risk downgrades
  string lbl98;
  if(ArchiveExternal.GetXp3RepackSupport("",out lbl98))return 9801;
  if(ArchiveExternal.GetXp3RepackSupport("null",out lbl98))return 9801;
  if(ArchiveExternal.GetXp3RepackSupport("HxCrypt",out lbl98))return 9801;
  if(ArchiveExternal.GetXp3RepackSupport("ChainReactionCrypt",out lbl98))return 9801;
  if(!ArchiveExternal.GetXp3RepackSupport("SeitenCrypt",out lbl98)||!lbl98.Contains("不对称"))return 9801;
  if(!ArchiveExternal.GetXp3RepackSupport("RhapsodyCrypt",out lbl98)||!lbl98.Contains("文件名"))return 9801;
  if(!ArchiveExternal.GetXp3RepackSupport("PureMoreCrypt",out lbl98)||!lbl98.Contains("⚠")||!lbl98.Contains("混淆"))return 9801;
  if(!ArchiveExternal.GetXp3RepackSupport("NoCryptAlgorithm",out lbl98)||!lbl98.Contains("无加密"))return 9801;
  if(!ArchiveExternal.GetXp3RepackSupport("YuzuCrypt",out lbl98)||!lbl98.Contains("已通过"))return 9801;
  if(!ArchiveExternal.GetXp3RepackSupport("FutureUnknownCrypt",out lbl98)||!lbl98.Contains("未经验证"))return 9801;
  if(!ArchiveExternal.GetXp3RepackSupport("FutureNoCryptVariant",out lbl98)||!lbl98.Contains("未经验证"))return 9801;
  // 9807: ParseBridgeRepackCount extracts WARN lines & rejects malformed/duplicate DONE, size=0, or mismatched path
  string protoDir98=Path.Combine(root,"proto98");Directory.CreateDirectory(protoDir98);
  string protoFile98=Path.Combine(protoDir98,"ok.xp3");File.WriteAllBytes(protoFile98,new byte[]{1,2,3,4});
  string protoB64=Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(protoFile98));
  List<string> w98;
  int pCnt98=ArchiveExternal.ParseBridgeRepackCount("DONE\t4\t2\t"+protoB64+"\n","WARN\t清理暂存目录失败: test\n",0,protoFile98,"测试",out w98);
  if(pCnt98!=2||w98.Count!=1||!w98[0].Contains("清理暂存目录失败"))return 9807;
  bool dupDone98=false;try{ArchiveExternal.ParseBridgeRepackCount("DONE\t4\t1\t"+protoB64+"\nDONE\t4\t1\t"+protoB64+"\n","",0,protoFile98,"测试",out w98);}catch{dupDone98=true;}
  bool zeroSz98=false;try{ArchiveExternal.ParseBridgeRepackCount("DONE\t0\t1\t"+protoB64+"\n","",0,protoFile98,"测试",out w98);}catch{zeroSz98=true;}
  string badB64=Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(Path.Combine(protoDir98,"other.xp3")));
  bool badPath98=false;try{ArchiveExternal.ParseBridgeRepackCount("DONE\t4\t1\t"+badB64+"\n","",0,protoFile98,"测试",out w98);}catch{badPath98=true;}
  bool emptyB6498=false;try{ArchiveExternal.ParseBridgeRepackCount("DONE\t4\t1\t\n","",0,protoFile98,"测试",out w98);}catch(IOException){emptyB6498=true;}
  if(!dupDone98||!zeroSz98||!badPath98||!emptyB6498)return 9807;
  bool conRej98=false;try{ArchiveWorkshopCore.SafeMemberParts("CON.txt");}catch(IOException){conRej98=true;}
  bool nulRej98=false;try{ArchiveWorkshopCore.SafeMemberParts("dir/nul");}catch(IOException){nulRej98=true;}
  if(!conRej98||!nulRej98)return 9807;
  bool expectGar98=Directory.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"runtime","GARbro"))||Environment.GetEnvironmentVariable("VN_REQUIRE_GARBRO")=="1";
  if(expectGar98&&!ArchiveExternal.GarbroAvailable)return 9802;
  if(ArchiveExternal.GarbroAvailable){
   var wf98=ArchiveExternal.LoadGarbroWritableFormats(true);
   int direct98=0,gated98=0;
   foreach(var f98 in wf98){if(f98.RequiresParams)gated98++;else direct98++;}
   if(direct98!=19||gated98!=3)return 9802;
   string tmp98=Path.Combine(root,"repack98");
   string src98=Path.Combine(tmp98,"src");
   Directory.CreateDirectory(src98);
   byte[] body98=new System.Text.UTF8Encoding(false).GetBytes("hello v2.1.1 repack parity!\r\n日本語テスト 中文测试\r\n");
   File.WriteAllBytes(Path.Combine(src98,"sample.txt"),body98);
   // 9803: GARbro XP3 encrypted scheme round-trip (YuzuCrypt AND CxEncryption)
   string xp3Out98=Path.Combine(tmp98,"yuzu.xp3");
   List<string> rw98;
   if(ArchiveExternal.RepackXp3WithGarbroScheme(src98,xp3Out98,"Sanoba Witch",new Xp3RepackOptions{CompressIndex=true,CompressContents=false},out rw98)!=1||!File.Exists(xp3Out98)||rw98.Count!=0)return 9803;
   if(!System.Linq.Enumerable.SequenceEqual(ArchiveExternal.ReadGarbroEntryData(xp3Out98,"sample.txt","Sanoba Witch"),body98))return 9803;
   string cxOut98=Path.Combine(tmp98,"cx.xp3");
   if(ArchiveExternal.RepackXp3WithGarbroScheme(src98,cxOut98,ArchiveExternal.SakuCxScheme,new Xp3RepackOptions{CompressIndex=true,CompressContents=false},out rw98)!=1||!File.Exists(cxOut98)||rw98.Count!=0)return 9803;
   if(!System.Linq.Enumerable.SequenceEqual(ArchiveExternal.ReadGarbroEntryData(cxOut98,"sample.txt",ArchiveExternal.SakuCxScheme),body98))return 9803;
   // 9804: Generic writable archive round-trip (ZIP + RPA)
   string zipOut98=Path.Combine(tmp98,"test.zip");
   if(ArchiveExternal.RepackGenericArchive("ZIP",src98,zipOut98,false,out rw98)!=1||rw98.Count!=0)return 9804;
   byte[] zipOrigBytes98=File.ReadAllBytes(zipOut98);
   if(!System.Linq.Enumerable.SequenceEqual(ArchiveExternal.ReadGarbroEntryData(zipOut98,"sample.txt",""),body98))return 9804;
   string rpaOut98=Path.Combine(tmp98,"test.rpa");
   if(ArchiveExternal.RepackGenericArchive("RPA",src98,rpaOut98,false,out rw98)!=1||rw98.Count!=0)return 9804;
   if(!System.Linq.Enumerable.SequenceEqual(ArchiveExternal.ReadGarbroEntryData(rpaOut98,"sample.txt",""),body98))return 9804;
   // 9805: Refuses overwrite, existing directory target, and output-inside-source
   bool ov98=false;try{ArchiveExternal.RepackGenericArchive("ZIP",src98,zipOut98,false);}catch(Exception ex){ov98=ex.Message.Contains("已存在");}
   if(!ov98||!System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(zipOut98),zipOrigBytes98))return 9805;
   string existingDir98=Path.Combine(tmp98,"dir_target");Directory.CreateDirectory(existingDir98);
   bool dir98=false;try{ArchiveExternal.RepackGenericArchive("ZIP",src98,existingDir98,false);}catch(Exception ex){dir98=ex.Message.Contains("目录");}
   if(!dir98||!Directory.Exists(existingDir98))return 9805;
   string inSrcPath98=Path.Combine(src98,"bad.zip");
   bool inSrc98=false;try{ArchiveExternal.RepackGenericArchive("ZIP",src98,inSrcPath98,false);}catch(Exception ex){inSrc98=ex.Message.Contains("源打包目录内");}
   if(!inSrc98||File.Exists(inSrcPath98))return 9805;
   // 9806: Bridge-enforced unsupported Encrypt scheme fails with exact guard reason & leaves zero output/.tmp files
   string badXp3=Path.Combine(tmp98,"hx_fail.xp3");
   bool hxFail98=false;try{ArchiveExternal.RepackXp3WithGarbroScheme(src98,badXp3,"AMBITIOUS MISSION After Episode 1",new Xp3RepackOptions());}catch(Exception ex){hxFail98=ex.Message.Contains("在 GARbro 上游未实现 Encrypt，暂不支持重打包");}
   if(!hxFail98||Directory.GetFiles(tmp98,"hx_fail.xp3*").Length!=0)return 9806;
  }
  ResetSpeaker();
  using(var image=new System.Drawing.Bitmap(960,150)){
   using(var g=System.Drawing.Graphics.FromImage(image)){
    g.Clear(System.Drawing.Color.White);
    using(var font=new System.Drawing.Font("Microsoft YaHei",36))g.DrawString("测试游戏文字",font,System.Drawing.Brushes.Black,12,12);
   }
   var task=Task.Run(()=>Recognize(image,"zh-Hans-CN"));
   if(!task.Wait(12000)||!task.Result.Contains("游"))return 18;
   File.WriteAllText(Path.Combine(root,"ocr.txt"),task.Result);
   if(Japanese.HasEnglish){
    using(var g=System.Drawing.Graphics.FromImage(image)){
     g.Clear(System.Drawing.Color.White);
     using(var font=new System.Drawing.Font("Arial",28))g.DrawString("Spring is here.",font,System.Drawing.Brushes.Black,12,12);
    }
    var en=Japanese.ReadEnglish(image);File.AppendAllText(Path.Combine(root,"ocr.txt")," / "+en);
    if(!en.Contains("Spring is here"))return 25;
   }
   if(Japanese.Installed){
    using(var g=System.Drawing.Graphics.FromImage(image)){
     g.Clear(System.Drawing.Color.White);
     using(var font=new System.Drawing.Font("Yu Gothic",36))g.DrawString("今日はいい天気です",font,System.Drawing.Brushes.Black,12,12);
    }
    var ja=Japanese.Read(image);File.AppendAllText(Path.Combine(root,"ocr.txt")," / "+ja);
    if(!ja.Contains("天気"))return 24;
   }
   if(RapidOcr.Installed){
    try{
     using(var g=System.Drawing.Graphics.FromImage(image)){
      g.Clear(System.Drawing.Color.FromArgb(140,175,205));
      using(var font=new System.Drawing.Font("Arial",26)){
       foreach(int dx in new[]{-1,0,1})foreach(int dy in new[]{-1,0,1})if(dx!=0||dy!=0)g.DrawString("Morning station.",font,System.Drawing.Brushes.Black,16+dx,30+dy);
       g.DrawString("Morning station.",font,System.Drawing.Brushes.White,16,30);
      }
     }
     var ren=RapidOcr.Read(image,"en");File.AppendAllText(Path.Combine(root,"ocr.txt")," / R-EN:"+ren+"("+RapidOcr.Confidence+","+RapidOcr.LastMs+"ms)");
     if(!ren.Contains("Morning station")||RapidOcr.Confidence<80)return 40;
     if(RapidOcr.HasJapanese){
      using(var g=System.Drawing.Graphics.FromImage(image)){
       g.Clear(System.Drawing.Color.FromArgb(140,175,205));
       using(var font=new System.Drawing.Font("Yu Gothic",28)){
        foreach(int dx in new[]{-1,0,1})foreach(int dy in new[]{-1,0,1})if(dx!=0||dy!=0)g.DrawString("「今日はいい天気です」",font,System.Drawing.Brushes.Black,16+dx,30+dy);
        g.DrawString("「今日はいい天気です」",font,System.Drawing.Brushes.White,16,30);
       }
      }
      var rja=RapidOcr.Read(image,"ja");File.AppendAllText(Path.Combine(root,"ocr.txt")," / R-JA:"+rja+"("+RapidOcr.Confidence+","+RapidOcr.LastMs+"ms)");
      if(!rja.Contains("天気")||!rja.Contains("「")||RapidOcr.Confidence<85)return 41;
     }
    }finally{RapidOcr.Close();}
   }
  }
  return 0;
 }
}
