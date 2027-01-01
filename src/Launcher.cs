using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

public class PlayRecord {
 public string Region,SpeakerRegion,Ocr,HookTextKey,HookSpeakerKey;public bool White=true,Outlined;public string Path,Title,Cover;public bool Favorite;
 public long Milliseconds;
 public int Starts;
 public DateTime LastUtc;
}

partial class App {
 class Session {
  public Process Game;
  public PlayRecord Record;
  public DateTime Start;
  public long Previous;
 }
 static Dictionary<string,Session> running=new Dictionary<string,Session>(StringComparer.OrdinalIgnoreCase);
 static DispatcherTimer timer=new DispatcherTimer();
 static DateTime checkpoint;
 static string Selected {get{return titles.SelectedItem==null?null:(string)((ListBoxItem)titles.SelectedItem).Tag;}}
 static PlayRecord Stats(string path){
  var record=p.Stats.Find(x=>String.Equals(x.Path,path,StringComparison.OrdinalIgnoreCase));
  if(record==null){record=new PlayRecord{Path=path};p.Stats.Add(record);}
  return record;
 }
 static string Duration(long ms){
  var time=TimeSpan.FromMilliseconds(ms);
  return String.Format("{0:00}:{1:00}:{2:00}",(long)time.TotalHours,time.Minutes,time.Seconds);
 }
 static void RenderGame(){
  string path=Selected;
  bool active=path!=null&&running.ContainsKey(path);
  Btn("Launch").IsEnabled=path!=null&&!active;
  Btn("Remove").IsEnabled=path!=null&&!active;
  Btn("Launch").Content=active?"运行中":"▶  启动游戏";
  Get<TextBlock>("GameName").Text=path==null?"我的游戏库":GameTitle(Stats(path));
  var label=Get<TextBlock>("Stats");
  if(path==null){label.Text="添加游戏后可在这里查看启动次数和游玩时长。";return;}
  var record=Stats(path);
  label.Text="累计 "+Duration(record.Milliseconds)+"    ·    启动 "+record.Starts+" 次    ·    "+
    (active?"本次 "+Duration(record.Milliseconds-running[path].Previous):
     record.Starts==0?"尚未启动":"上次 "+record.LastUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"));
 }
 static void AddGame(string path){
  if(!File.Exists(path)||!String.Equals(Path.GetExtension(path),".exe",StringComparison.OrdinalIgnoreCase)){Say("请选择本地 EXE 文件。");return;}
  int index=p.Games.FindIndex(x=>String.Equals(x,path,StringComparison.OrdinalIgnoreCase));
  Box("SearchGames").Clear();Get<CheckBox>("FavOnly").IsChecked=false;if(index>=0){LibraryList(p.Games[index]);Say("游戏已在列表中");return;}
  p.Games.Add(path);LibraryList(path);Save();
 }
 static void Launch(){
  string path=Selected;
  if(path==null||running.ContainsKey(path))return;
  if(!File.Exists(path)){Say("找不到游戏文件，请确认路径或重新添加。");return;}
  if(!String.Equals(Path.GetExtension(path),".exe",StringComparison.OrdinalIgnoreCase)||!Path.IsPathRooted(path)){Say("请选择本地 EXE。");return;}
  try{
   var start=DateTime.UtcNow;
   var game=GameCapture.Find(path);bool attached=game!=null;
   if(!attached)game=Process.Start(new ProcessStartInfo(path){WorkingDirectory=Path.GetDirectoryName(path),UseShellExecute=false});
   if(game==null){Say("未获得游戏进程。");return;}
   var record=Stats(path);
   if(!attached){record.Starts++;record.LastUtc=start;}
   running.Add(path,new Session{Game=game,Record=record,Start=start,Previous=record.Milliseconds});
   RenderGame();timer.Start();
   if(Save())Say(attached?"已连接运行中的游戏，从现在开始计时。":"已启动，正在记录游戏进程运行时间。");
  }catch(Exception e){Say("启动失败："+e.Message);}
 }
 static void Tick(){
  bool ended=false;
  foreach(var entry in new List<KeyValuePair<string,Session>>(running)){
   var session=entry.Value;
   bool done=true;DateTime end=DateTime.UtcNow;
   try{done=session.Game.HasExited;if(done)end=session.Game.ExitTime.ToUniversalTime();}
   catch(InvalidOperationException){done=true;}
   catch(System.ComponentModel.Win32Exception){done=true;}
   session.Record.Milliseconds=session.Previous+Math.Max(0L,(long)(end-session.Start).TotalMilliseconds);
   if(done){
    running.Remove(entry.Key);session.Game.Dispose();ended=true;
   }
  }
  RenderGame();
  if(ended)LibraryList();if(running.Count==0)timer.Stop();
  if(ended||DateTime.UtcNow>=checkpoint){
   checkpoint=DateTime.UtcNow.AddSeconds(30);
   if(!Save())return;
   if(Get<FrameworkElement>("Games").IsVisible&&lastStatusLevel!="Err"&&lastStatusLevel!="Warn")Say("已记录游玩时长 · 运行中 "+running.Count+" 款");
  }
 }
 static void SetupLauncher(){
  timer.Interval=TimeSpan.FromSeconds(1);
  timer.Tick+=delegate{Tick();};
  titles.SelectionChanged+=delegate{Details();RenderGame();};
  titles.MouseDoubleClick+=delegate(object sender,System.Windows.Input.MouseButtonEventArgs e){
   if(ItemsControl.ContainerFromElement(titles,e.OriginalSource as DependencyObject)!=null)Launch();
  };
  Btn("Launch").Click+=delegate{Launch();};
  Btn("Add").Click+=delegate{
   var d=new Microsoft.Win32.OpenFileDialog{Filter="游戏程序|*.exe",Multiselect=true};
   if(d.ShowDialog(w)==true)foreach(string path in d.FileNames)AddGame(path);
  };
  Btn("Remove").Click+=delegate{
   if(Selected==null||running.ContainsKey(Selected))return;
   string name=GameTitle(Stats(Selected));
   if(MessageBox.Show(w,"确定将「"+name+"」移出游戏库吗？\n\n（不会删除游戏文件，且保留历史游玩时长记录。）","移出游戏",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
   p.Games.Remove(Selected);ListGames();Save();UpdateContextBar();ShowToast("已移出："+name,"Ok");
  };
 }
}
