using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;


partial class App {
 sealed class CapturedHookLine {
  public string Key;
  public string Text;
  public int Score;
 }

 [STAThread] public static int MainHook(string[] args){
  int minLines=3,durSec=120;string scene="default";
  if(args.Length>=3)int.TryParse(args[2],out minLines);
  if(args.Length>=4)int.TryParse(args[3],out durSec);
  if(args.Length>=5&&!String.IsNullOrWhiteSpace(args[4]))scene=args[4];
  return CaptureGame(args[0],args[1],Math.Max(1,minLines),Math.Max(10,durSec),scene);
 }
 static int CaptureGame(string game,string dir,int minLines,int durSec,string scene){
  var sw=Stopwatch.StartNew();
  var captured=new List<Segment>();
  var seenTexts=new HashSet<string>(StringComparer.Ordinal);
  var seenRoles=new HashSet<string>(StringComparer.Ordinal);
  var incoming=new Queue<CapturedHookLine>();
  var qLock=new object();
  int totalEvents=0,matchedEvents=0,overflows=0,duplicates=0;
  bool bound=false;
  int code=1;
  string oldFile=file;
  string tmpProfile=null;
  bool hadProfile=false;
  string spkPending="";
  DispatcherTimer timer=null;
  Action<HookThread,string> handler=delegate(HookThread thread,string text){
   if(thread==null||String.IsNullOrEmpty(thread.Key)||String.IsNullOrWhiteSpace(text))return;
   var snapshot=new CapturedHookLine{
    Key=thread.Key,
    Text=text,
    Score=HookEngine.ScoreThread(thread)
   };
   lock(qLock){
    totalEvents++;
    if(incoming.Count>=512){incoming.Dequeue();overflows++;}
    incoming.Enqueue(snapshot);
   }
  };
  try{
   if(String.IsNullOrWhiteSpace(game)||!File.Exists(game)||String.IsNullOrWhiteSpace(dir)){
    code=1;
    return code;
   }
   Directory.CreateDirectory(dir);
   tmpProfile=Path.Combine(dir,"profile.xml");
   hadProfile=File.Exists(tmpProfile);if(hadProfile)return 126;
   string outPath=Path.Combine(dir,"capture.vnproj");
   file=tmpProfile;
   if(Application.Current==null)new Application();
   Init();
   p.Protocol=3;p.SourceLang=2;p.TargetLang=0;p.LangConfigured=1;
   p.SkipLiveConfirm=true;
   AddGame(game);
   if(Selected!=game){
    code=100;
    return code;
   }
   HookEngine.TextReceived+=handler;
   Btn("HookMode").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   bound=IsHookMode&&HookEngine.Running;
   if(!bound){
    code=HookEngine.Installed?110:109;
    return code;
   }
   var frame=new DispatcherFrame();
   timer=new DispatcherTimer(DispatcherPriority.Background,w.Dispatcher){
    Interval=TimeSpan.FromMilliseconds(40)
   };
   timer.Tick+=delegate{
    if(!IsHookMode||!HookEngine.Running){
     code=111;
     frame.Continue=false;
     return;
    }
    if(String.IsNullOrEmpty(hookTextKey)){
     lock(qLock){
      var keep=new Queue<CapturedHookLine>();
      while(incoming.Count>0){
       var pending=incoming.Dequeue();
       if(pending.Score>=55||(!String.IsNullOrEmpty(hookSpeakerKey)&&pending.Key==hookSpeakerKey)){
        keep.Enqueue(pending);
       }
      }
      while(keep.Count>0)incoming.Enqueue(keep.Dequeue());
     }
    }else{
     while(captured.Count<64||captured.Count<minLines){
      CapturedHookLine item=null;
      lock(qLock){
       if(incoming.Count>0)item=incoming.Dequeue();
      }
      if(item==null)break;
      if(!String.IsNullOrEmpty(hookSpeakerKey)&&item.Key==hookSpeakerKey){
       spkPending=item.Text;
       continue;
      }
      if(item.Key!=hookTextKey)continue;
      matchedEvents++;
      string rawTxt=GameCapture.Clean(item.Text);
      string spk=String.IsNullOrWhiteSpace(spkPending)?"":spkPending;
      spkPending="";
      string inlineSpk;
      string dialogue;
      if(HookEngine.SplitInlineSpeaker(rawTxt,out inlineSpk,out dialogue)){
       spk=inlineSpk;
       rawTxt=dialogue;
      }
      string txt=OutlinedText.Normalize(rawTxt);
      if(String.IsNullOrWhiteSpace(txt))continue;
      if(captured.Count>0&&captured[captured.Count-1].Text==txt){duplicates++;continue;}
      seenTexts.Add(txt);
      ClassifyAndApplySpeaker(txt,spk);
      string role=CurrentRoleBadge()??"";
      seenRoles.Add(role);
      string location="HOOK:"+(captured.Count+1)+"|"+item.Key;
      captured.Add(new Segment{Text=txt,Role=role,Location=location});
     }
    }
    if(captured.Count>=minLines&&seenTexts.Count>=minLines){
     code=0;
     frame.Continue=false;
    }else if(sw.ElapsedMilliseconds>=durSec*1000L){
     code=124;
     frame.Continue=false;
    }
   };
   timer.Start();
   Dispatcher.PushFrame(frame);
   if(captured.Count>0){
    Atomic(outPath,Json().Serialize(new Extraction{Engine="HOOK",Rows=captured}));
   }
   return code;
  }catch(Exception ex){Console.Error.WriteLine("Hook test: "+ex.GetType().Name+" "+ex.Message);
   code=125;
   return code;
  }finally{
   if(timer!=null){try{timer.Stop();}catch{}}
   try{HookEngine.TextReceived-=handler;}catch{}
   try{StopLive();}catch{}
   try{HookEngine.Stop();}catch{}
   if(w!=null){try{w.Close();}catch{}}
   file=oldFile;
   if(!hadProfile&&tmpProfile!=null){try{if(File.Exists(tmpProfile))File.Delete(tmpProfile);}catch{}}
   int totalSnapshot;
   lock(qLock)totalSnapshot=totalEvents;
   sw.Stop();
   Console.WriteLine("scene="+scene+" rows="+captured.Count+" events="+totalSnapshot+" matched="+matchedEvents+" distinct="+seenTexts.Count+" dup="+duplicates+" overflow="+overflows+" roles="+seenRoles.Count+" ms="+sw.ElapsedMilliseconds+" bound="+(bound?1:0)+" exit="+code);
  }
 }
}
class CaptureVerify { [STAThread] static int Main(string[] args){return App.MainHook(args);} }
