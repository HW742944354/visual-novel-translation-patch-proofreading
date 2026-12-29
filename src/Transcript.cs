using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;

partial class App {
 static Extraction session;
 static string sessionFile,sessionKey;
 static string LibraryKey(string path){
  return Hash(Encoding.UTF8.GetBytes(path.ToUpperInvariant())).Replace('/','_').Replace('+','-').TrimEnd('=');
 }
 static string JournalFile(string path){
  return Path.Combine(Path.GetDirectoryName(file),"dialogues",LibraryKey(path)+".vnproj");
 }
 static void LoadJournal(string path){
  string target=JournalFile(path);
  if(projectFile==target&&current!=null){
   if(!Checkpoint())throw new IOException("工程尚未保存。");
   current=null;projectFile=null;grid.ItemsSource=null;
   Btn("Export").IsEnabled=false;Get<TextBlock>("Summary").Text="结束监听后，点击「校对游戏记录」查看。";
  }
  var model=File.Exists(target)?Json().Deserialize<Extraction>(File.ReadAllText(target)):
   new Extraction{Engine="窗口对白 · "+Path.GetFileNameWithoutExtension(path)};
  if(model==null||model.Rows==null||model.Rows.Any(x=>x==null||x.History==null||x.Text==null))throw new IOException("记录格式无效。");
  session=model;sessionFile=target;sessionKey=path;
  foreach(var r in model.Rows.Where(x=>!String.IsNullOrWhiteSpace(x.Target)))liveMemory[r.Text]=r.Target;
  JournalStatus();
 }
 static void JournalStatus(){
  Get<TextBlock>("JournalCount").Text=session==null?"":session.Rows.Count+" 条游戏记录";
 }
 static bool StoreLine(string source,string target,bool manual){
  if(session==null||!IsBound||sessionKey!=boundGame)return true;
  var row=session.Rows.LastOrDefault(x=>x.Text==source);
  if(row!=null&&row.Locked){LiveStatus("该译文已锁定，请到校对工作台解锁。");return false;}
  if(row==null){
   row=new Segment{Location="OCR/"+(session.Rows.Count+1).ToString("D6"),Role="对白",Text=source,Target=target};
   session.Rows.Add(row);
  }else if(manual||String.IsNullOrWhiteSpace(row.Target))Change(row,target);
  else return true;
  if(manual)row.Locked=true;
  Atomic(sessionFile,Json().Serialize(session));JournalStatus();return true;
 }
 static void ReviewGame(){
  if(fetching||busy){LiveStatus("请等当前请求结束。");return;}
  if(!IsBound||boundGame==null){LiveStatus("请先绑定游戏。");return;}
  StopLive();
  try{
   string path=JournalFile(boundGame);
   if(!File.Exists(path)){LiveStatus("暂无游戏记录，请先翻译一条对白。");return;}
   if(current!=null&&current.Rows.Count>0&&!Ready())return;
   var saved=Json().Deserialize<Extraction>(File.ReadAllText(path));
   session=null;current=saved;projectFile=path;grid.ItemsSource=current.Rows;Btn("Export").IsEnabled=true;
   ProgressInfo("游戏记录");Box("Query").Clear();Get<CheckBox>("OnlyOpen").IsChecked=false;
   Page(1);
  }catch(Exception e){LiveStatus(e.Message);}
 }
 static void SetupTranscript(){
  Btn("Journal").Click+=delegate{ReviewGame();};
  Btn("TranslateOnce").Click+=async delegate{
   if(fetching||watcher.IsEnabled||!IsBound||String.IsNullOrWhiteSpace(Box("LiveSource").Text)){LiveStatus("请先停止监听并预览游戏对白。");return;}
   if(MessageBox.Show("仅发送预览框中的文字到 "+p.Url+"（"+p.Model+"），结果存入本地游戏记录。","翻译这一句",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   try{
    fetching=true;PrepareLive();last="";
    await Receive(Box("LiveSource").Text.Trim(),epoch,Request);
    LiveStatus("单句翻译完成，未开启连续请求。");
   }catch(Exception e){LiveStatus(e.Message);}
   finally{fetching=false;}
  };
 }
 static void PrepareLive(){
  liveProfile=new Profile{Url=p.Url,Protocol=p.Protocol,BackupModel=p.BackupModel,Model=p.Model,Secret=p.Secret,Prompt=p.Prompt};
  session=null;sessionKey=null;liveMemory.Clear();
  if(IsBound){
   LoadJournal(boundGame);
   liveProfile.MemoryScope=LibraryKey(boundGame);
  }else if(current!=null)foreach(var row in current.Rows.Where(r=>!String.IsNullOrWhiteSpace(r.Target)).OrderBy(r=>r.Locked))liveMemory[row.Text]=row.Target;
 }
}
