using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Collections.Generic;

partial class App {
 static string projectFile;
 static bool busy,stop;
 static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=int.MaxValue};}
 static void Atomic(string path,string content){
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  File.WriteAllText(tmp,content);
  if(File.Exists(path))File.Replace(tmp,path,path+".bak");else File.Move(tmp,path);
 }
 static bool Checkpoint(){
  if(current==null||projectFile==null)return true;
  try{Atomic(projectFile,Json().Serialize(current));return true;}
  catch(Exception e){MessageBox.Show("工程保存失败："+e.Message);return false;}
 }
 static bool Ready(){
  if(current==null||current.Rows.Count==0){Say("请先提取文本或打开工程。");return false;}
  Flush();
  if(projectFile==null){
   var d=new Microsoft.Win32.SaveFileDialog{FileName="翻译工程.vnproj",Filter="翻译工程|*.vnproj"};
   if(d.ShowDialog(w)!=true)return false;
   projectFile=d.FileName;
  }
  return Checkpoint();
 }
 static void ProgressInfo(string prefix){
  var label=Get<TextBlock>("Summary");
  label.Text=prefix+"  ·  "+current.Engine+"  ·  "+current.Rows.Count(s=>!String.IsNullOrWhiteSpace(s.Target))+" / "+current.Rows.Count+"  ·  "+Path.GetFileName(projectFile);
  label.ToolTip=projectFile;grid.Items.Refresh();
 }
 static string EditText(string title,string text){
  var dialog=new Window{Owner=w,Width=540,Height=380,Title=title,WindowStartupLocation=WindowStartupLocation.CenterOwner};
  var layout=new DockPanel{Margin=new Thickness(16)};
  var box=new TextBox{Text=text,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  var save=new Button{Content="确定",Height=36};save.Click+=delegate{dialog.DialogResult=true;};
  DockPanel.SetDock(save,Dock.Bottom);layout.Children.Add(save);layout.Children.Add(box);
  dialog.Content=layout;return dialog.ShowDialog()==true?box.Text:null;
 }
 static Profile Context(int i){
  var row=current.Rows[i];
  string terms=String.Join("\n",((p.GlobalTerms??"")+"\n"+(current.Terms??"")).Split('\n').Where(x=>x.Contains("=")&&row.Text.Contains(x.Split('=')[0].Trim())));
  var prev=current.Rows.Skip(Math.Max(0,i-2)).Take(Math.Min(2,i)).Select(x=>x.Role+" "+x.Text);
  return p.TranslationProfile(p.Prompt+"\n只翻译用户当前句，保留控制符。术语：\n"+terms+"\n前文：\n"+String.Join("\n",prev)+"\n当前角色："+row.Role);
 }
 static int batchSkipped;
 static string BatchStatus(string label){
  return batchSkipped==0?label:label+"（跳过 "+batchSkipped+" 条）";
 }
 static async Task<int> RunOfflineBatch(){
  var terms=SpeakerTerms(p.GlobalTerms,current.Terms);
  int done=0,i=0;
  while(i<current.Rows.Count&&!stop){
   var pending=new List<Segment>();
   var configs=new List<Profile>();
   string route=null;
   int examined=0;
   while(i<current.Rows.Count&&examined<64){
    var row=current.Rows[i];
    if(row.Locked||!String.IsNullOrWhiteSpace(row.Target)){i++;continue;}
    var config=Context(i);
    string next=Lang.ArgosRoute(config.SourceLang,config.TargetLang,row.Text);
    if(route!=null&&route!=next)break;
    i++;examined++;
    config.Prompt+="\n"+current.Id+" "+row.Location;
    var cached=Memory.Access(Database,config,row.Text,null);
    if(!String.IsNullOrWhiteSpace(cached)){row.Target=SpeakerTarget(row,cached,terms);done++;continue;}
    route=next;pending.Add(row);configs.Add(config);
   }
   if(pending.Count>0){
    var items=await Offline.RunBatchRoute(route,pending.Select(x=>x.Text).ToArray(),System.Threading.CancellationToken.None);
    for(int j=0;j<items.Length;j++){
     if(items[j].Error!=null||String.IsNullOrWhiteSpace(items[j].Text)){batchSkipped++;continue;}
     Memory.Access(Database,configs[j],pending[j].Text,items[j].Text);
     pending[j].Target=SpeakerTarget(pending[j],items[j].Text,terms);done++;
    }
   }
   if(!Checkpoint()){stop=true;break;}
   ProgressInfo(BatchStatus("翻译中"));
   await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
  }
  return done;
 }
 static async Task<int> RunBatch(Func<Profile,string,bool,Task<string>> request){
  batchSkipped=0;
  if(IsOfflineProtocol(p.Protocol))return await RunOfflineBatch();
  int done=0;
  for(int i=0;i<current.Rows.Count&&!stop;i++){
   var row=current.Rows[i];
   if(row.Locked||!String.IsNullOrWhiteSpace(row.Target))continue;
   var config=Context(i);
   string prompt=config.Prompt;
   config.Prompt+="\n"+current.Id+" "+row.Location;
   var data=Memory.Access(Database,config,row.Text,null);
   if(data==null){
    var cacheKey=config.Prompt;config.Prompt=prompt;
    data=await request(config,row.Text,false);
    config.Prompt=cacheKey;Memory.Access(Database,config,row.Text,data);
   }
   row.Target=data;done++;
   if(done%10==0){if(!Checkpoint()){stop=true;break;}ProgressInfo("翻译中");await Task.Yield();}
   else Get<TextBlock>("Summary").Text="正在翻译  "+(i+1)+" / "+current.Rows.Count;
  }
  return done;
 }
 static void SetupBatch(){
  UpdateUsage();
  Btn("Glossary").Click+=delegate{
   var t=EditText("全局批量翻译术语 · 每行 原文=译名",p.GlobalTerms);
   if(t!=null){p.GlobalTerms=t;Save();}
  };
  Btn("SaveProject").Click+=delegate{if(!busy&&Ready())ProgressInfo("已保存");};
  Btn("OpenProject").Click+=delegate{
   if(IsListening||fetching){Say("请先停止实时翻译。");return;}
   Flush();
   if(busy||!Checkpoint())return;
   var d=new Microsoft.Win32.OpenFileDialog{Filter="翻译工程|*.vnproj"};
   if(d.ShowDialog(w)!=true)return;
   try{
    var model=Json().Deserialize<Extraction>(File.ReadAllText(d.FileName));
    if(model==null||model.Rows==null||model.Rows.Any(x=>x==null||x.Text==null||x.Location==null||x.History==null))throw new Exception("工程格式无效");
    if(sessionFile!=null&&String.Equals(d.FileName,sessionFile,StringComparison.OrdinalIgnoreCase))ClearSession();
    focus=null;proof.ItemsSource=null;
    current=model;projectFile=d.FileName;grid.ItemsSource=current.Rows;Btn("Export").IsEnabled=true;
    TryRestoreWorkbench(d.FileName);
    ProgressInfo(String.IsNullOrEmpty(xpFolder)?"已打开":"已打开（补丁工作台）");
    UpdateWorkflowBanner();
   }catch(Exception e){Say(e.Message);}
  };
  Btn("Terms").Click+=delegate{
   if(busy||!Ready())return;
   var terms=EditText("工程术语 · 每行填写 原文=译名",current.Terms);
   if(terms!=null){current.Terms=terms;Checkpoint();}
  };
  Btn("Batch").Click+=async delegate{
   if(IsListening||fetching){Say("请先停止实时监听，再启动批量翻译。");return;}
   if(busy){stop=true;Btn("Batch").Content="正在暂停";return;}
   if(!Ready())return;
   int count=current.Rows.Count(x=>!x.Locked&&String.IsNullOrWhiteSpace(x.Target));
   if(count==0){ProgressInfo("无待译行");return;}
   if(MessageBox.Show(IsOfflineProtocol(p.Protocol)?"本机离线翻译 "+count+" 条（"+Lang.PairLabel(p.SourceLang,p.TargetLang)+"），不发送至云端。继续？":IsOnlineMtProtocol(p.Protocol)?"使用 "+ProtocolShortLabel(p.Protocol)+" 批量翻译 "+count+" 条。继续？":"最多 "+(count*(String.IsNullOrEmpty(p.Protocol==10?p.DsBackupModel:p.BackupModel)?1:2))+" 次请求，发送原文、角色、前两句和匹配术语到 "+(p.Protocol==10?(p.DsUrl+"（"+p.DsModel):(p.Url+"（"+p.Model))+" · "+Lang.PairLabel(p.SourceLang,p.TargetLang)+"），可能计费。继续？","批量续翻",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   busy=true;stop=false;Btn("Use").IsEnabled=false;Btn("Batch").Content="暂停翻译";
   foreach(var n in nav)Btn(n).IsEnabled=false;
   try{await RunBatch(Request);ProgressInfo(BatchStatus(stop?"已暂停":"完成"));}
   catch(Exception e){ProgressInfo(BatchStatus("中断："+e.Message));}
   finally{Checkpoint();busy=false;Btn("Use").IsEnabled=true;Btn("Batch").Content="批量续翻";foreach(var n in nav)Btn(n).IsEnabled=true;}
  };
 }
}
