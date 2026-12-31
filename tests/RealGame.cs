using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

partial class App {
 static void ClickTest(string id){Btn(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
 static int RealGame(string game){
  string original=JournalFile(game);
  string before=Hash(File.ReadAllBytes(original));
  file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"profile.xml");
  var app=new Application();Init();
  p.Protocol=3;
  AddGame(game);
  if(Selected!=game)return 100;
  string journal=JournalFile(game);
  if(String.Equals(Path.GetFullPath(original),Path.GetFullPath(journal),StringComparison.OrdinalIgnoreCase)||File.Exists(journal+".bak")||File.Exists(SubtitleFile(game)))return 126;
  Directory.CreateDirectory(Path.GetDirectoryName(journal));
  File.Copy(original,journal);
  try{
   if(Environment.GetEnvironmentVariable("VN_JOURNAL_ONLY")=="1"){
    string report=InspectArchives(Path.GetDirectoryName(game));
    Console.WriteLine(report);
    if(!report.StartsWith("XP3 "))return 124;
    Page(2);ClickTest("RecordedLines");
    if(current==null||current.Rows.Count==0||projectFile!=journal||streamPath!=null)return 125;
    Console.WriteLine("PASS recorded lines="+current.Rows.Count+" without binding");
    return Hash(File.ReadAllBytes(original))==before?0:126;
   }
   ClickTest("LiveGo");
   if(streamPath!=null||IsListening||HookEngine.Running)return 101;
   p.SkipLiveConfirm=true;
   ClickTest("Watch");ClickTest("PlayLive");
   if(IsListening||streamPath!=null||running.Count!=0)return 117;
   ClickTest("Bind");
   ClickTest("LiveGo");
   if(streamPath!=null||IsListening)return 118;
   ClickTest("Bind");
   ClickTest("Watch");
   if(!IsListening||!IsBound)return 119;
   ClickTest("LiveGo");
   if(!IsListening||!IsBound)return 120;
   ClickTest("Watch");
   if(IsListening)return 121;
   if(!IsBound||boundGame!=game)return 102;
   using(var capture=GameCapture.Grab(game,new int[]{20,82,86,98})){
    if(capture.Width<10)return 103;
   }
   PrepareLive();
   if(session.Rows.Count==0)return 104;
   int count=session.Rows.Count;
   var map=SubtitleMap(session);
   var key=map.Keys.First();
   var other=session.Rows.First(r=>!map.ContainsKey(r.Text)&&!String.IsNullOrWhiteSpace(r.Target));
   string expected=liveMemory[other.Text];
   var patch=SubtitleFile(game);
   try{UpdateSubtitle(game,journal+".other",session,false,message=>true);return 114;}catch(IOException){}
   if(File.Exists(patch))return 115;
   UpdateSubtitle(game,journal,session,false,message=>false);
   if(File.Exists(patch))return 116;
   UpdateSubtitle(game,journal,session,false,message=>true);
   PrepareLive();last="";
   Receive(key,epoch,null).Wait();
   if(Box("LiveTarget").Text!=map[key]||!Get<TextBlock>("LiveState").Text.Contains("锁定字幕"))return 105;
   last="";Receive(other.Text,epoch,null).Wait();
   if(Box("LiveTarget").Text!=expected)return 106;
   UpdateSubtitle(game,journal,session,true,message=>true);PrepareLive();last="";
   if(subtitles.Count!=0||session.Rows.Count!=count)return 107;
   Receive(key,epoch,null).Wait();
   if(Box("LiveTarget").Text!=map[key]||Get<TextBlock>("LiveState").Text.Contains("锁定字幕"))return 108;
   ClickTest("HookMode");
   ClickTest("Preview");
   if(IsBound||Get<FrameworkElement>("WindowOptions").Visibility!=Visibility.Collapsed)return 109;
   bool connected=IsHookMode&&HookEngine.Running;
   if(HookEngine.Installed&&!connected)return 110;
   if(connected){
    ClickTest("Watch");
    if(String.IsNullOrEmpty(hookTextKey)){
     if(IsListening)return 122;
    }else{
     if(!IsListening)return 123;
     ClickTest("LiveGo");
     if(!IsHookMode||!hookListening)return 111;
    }
    StopLive();
   }
   ClickTest("Bind");
   if(!IsBound||HookEngine.Running||IsListening)return 112;
   if(Hash(File.ReadAllBytes(original))!=before)return 113;
   Console.WriteLine("PASS real journal rows="+count+" locked="+map.Count+" exact/miss/disable original unchanged; OCR capture, HOOK connected="+connected+" (thread output unverified)");
   return 0;
  }finally{
   StopLive();HookEngine.Stop();w.Close();
   foreach(var target in new[]{journal,journal+".bak",SubtitleFile(game)})if(File.Exists(target))File.Delete(target);
  }
 }
 [STAThread] public static int RealMain(string game){return RealGame(game);}
}
class RealVerify {
 [STAThread] static int Main(string[] args){return App.RealMain(args[0]);}
}
