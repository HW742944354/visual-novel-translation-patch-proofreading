using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;

partial class App {
 static DispatcherTimer watcher=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(650)};
 static string streamPath,last="",sessionGame;
 static Window overlay;
 static TextBlock caption;
 static int epoch,transientErrors,candidateConf;
 static bool fetching;
 static Profile liveProfile;
 static Dictionary<string,string> liveMemory=new Dictionary<string,string>();
 static List<string> recentLines=new List<string>();
 static void LiveStatus(string message){Get<TextBlock>("LiveState").Text=message;}
 static void StopLive(){
  sessionGame=null;candidate=null;candidateConf=0;transientErrors=0;watcher.Stop();epoch++;last="";recentLines.Clear();Btn("Watch").Content="开始监听";LiveStatus("已停止");
 }
 static string FindFuzzyMemory(string text){
  if(String.IsNullOrEmpty(text)||text.Length<12)return null;
  string best=null;double bestSim=0.90;
  foreach(var kv in liveMemory){
   if(Math.Abs(kv.Key.Length-text.Length)>2)continue;
   int d=OutlinedText.EditDistance(kv.Key,text);
   if(d<=2){
    double sim=1.0-(double)d/Math.Max(kv.Key.Length,text.Length);
    if(sim>=bestSim){bestSim=sim;best=kv.Value;}
   }
  }
  return best;
 }
 static Profile LiveRequestProfile(string text){
  if(!(IsBound||streamPath=="OCR"))return liveProfile;
  var terms=String.Join("\n",((p.GlobalTerms??"")+"\n"+(session!=null?session.Terms??"":"")).Split('\n').Where(x=>x.Contains("=")&&text.Contains(x.Split('=')[0].Trim())));
  var hint="输入来自视觉小说 OCR，可能因阴影或花哨字体存在少量误识（如破损引号、| 误作 I、背景噪点符号或个别字母错漏）。请结合语境与前文静默推测正确原文后再译为自然简体中文，仅输出中文译文。";
  var ctx=recentLines.Count>0?"\n前文（仅供参考，不要翻译）：\n"+String.Join("\n",recentLines):"";
  var t=terms.Length>0?"\n术语：\n"+terms:"";
  return new Profile{Url=liveProfile.Url,Protocol=liveProfile.Protocol,BackupModel=liveProfile.BackupModel,Model=liveProfile.Model,Secret=liveProfile.Secret,MemoryScope=liveProfile.MemoryScope,Prompt=liveProfile.Prompt+"\n"+hint+t+ctx};
 }
 static string Latest(string path){
  using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
   if(f.Length>65536)f.Seek(-65536,SeekOrigin.End);
   using(var reader=new StreamReader(f,Encoding.UTF8)){
    return reader.ReadToEnd().TrimEnd('\r','\n').Split('\n').Last().Trim();
   }
  }
 }
 static void Display(){
  if(caption!=null)caption.Text=(Get<CheckBox>("Dual").IsChecked==true?Box("LiveSource").Text+"\n":"")+Box("LiveTarget").Text;
 }
 static void Floating(){
  if(overlay!=null){overlay.Close();return;}
  caption=new TextBlock{Foreground=Brushes.White,FontSize=21,Margin=new Thickness(12),TextWrapping=TextWrapping.Wrap};
  overlay=new Window{ShowActivated=false,Topmost=true,Width=630,Height=165,Title="VNTranslate · 双击切换双语",Background=Brushes.MidnightBlue,Opacity=.93,Content=new ScrollViewer{Content=caption,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
  overlay.MouseDoubleClick+=delegate{var dual=Get<CheckBox>("Dual");dual.IsChecked=dual.IsChecked!=true;Display();};
  overlay.Closed+=delegate{overlay=null;caption=null;};Display();overlay.Show();
 }
 static async Task Receive(string text,int id,Func<Profile,string,bool,Task<string>> request){
  if(String.IsNullOrWhiteSpace(text)||text==last||id!=epoch)return;
  if((IsBound||streamPath=="OCR")&&!String.IsNullOrEmpty(last)&&text.Length>=12&&OutlinedText.EditDistance(last,text)<=2&&OutlinedText.Similarity(last,text)>=0.90)return;
  last=text;Box("LiveSource").Text=text;Box("LiveTarget").Clear();Display();
  string value;bool fuzzyHit=false;
  if(!liveMemory.TryGetValue(text,out value)){
   if(IsBound||streamPath=="OCR"){value=FindFuzzyMemory(text);fuzzyHit=value!=null;}
   if(value==null)value=Memory.Access(Database,liveProfile,text,null);
  }
  if(value==null){
   LiveStatus("正在翻译…");
   var reqProfile=LiveRequestProfile(text);
   try{value=await request(reqProfile,text,false);}
   catch{if(id==epoch)last="";throw;}
   if(id!=epoch)return;
   Memory.Access(Database,liveProfile,text,value);
  }
  string lockedTarget;
  if(!fuzzyHit&&!StoreLine(text,value,false,out lockedTarget)&&lockedTarget!=null)value=lockedTarget;
  liveMemory[text]=value;
  if(recentLines.Count==0||OutlinedText.Similarity(recentLines[recentLines.Count-1],text)<0.90){
   recentLines.Add(text);if(recentLines.Count>2)recentLines.RemoveAt(0);
  }
  Box("LiveTarget").Text=value;Display();LiveStatus("正在监听 · "+liveProfile.Model+(fuzzyHit?" · 相似复用":""));
 }
 static async Task<string> SourceText(){if(IsBound)return await GameText(false);if(streamPath=="OCR")return await ReadScreen();await Task.Yield();return Latest(streamPath);}
 static void StartLive(bool launch){
  if(watcher.IsEnabled){StopLive();return;}
  if(launch&&Selected==null){Say("请先在游戏库选择未运行的游戏。");return;}
  if(fetching)return;
  if(IsBound){if(Selected!=boundGame){LiveStatus("请重新绑定当前游戏。");return;}try{ApplyCrop();}catch(Exception e){LiveStatus(e.Message);return;}}
  if(streamPath==null){LiveStatus("请先选择来源。");return;}
  if(MessageBox.Show("启动后，新识别且未缓存的对白会自动发送给 "+p.Url+" / "+p.Model+"，可能持续计费。只选择可信的游戏对白来源。\n"+(IsBound?boundGame+" "+Box("Crop").Text:streamPath),"实时翻译",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  sessionGame=launch?Selected:null;
  if(launch&&!running.ContainsKey(Selected)){Launch();if(!running.ContainsKey(Selected))return;}
  try{PrepareLive();}catch(Exception e){LiveStatus(e.Message);return;}
  epoch++;last="";candidate=null;transientErrors=0;watcher.Start();Btn("Watch").Content="停止监听";LiveStatus("等待对白…");if(overlay==null&&streamPath!="OCR")Floating();
 }
 static void ResetSourceView(string path,string label){
  StopLive();ClearSession();liveProfile=null;Box("LiveSource").Clear();Box("LiveTarget").Clear();
  HidePreviews();
  streamPath=path;Get<TextBlock>("StreamName").Text=label;
 }
 static void SetupLive(){
  SetupTranscript();SetupCapture();SetupOcr();Btn("LivePage").Click+=delegate{Page(5);};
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
  Btn("PlayLive").Click+=delegate{if(fetching){LiveStatus("请等待当前请求结束。");return;}if(watcher.IsEnabled)StopLive();StartLive(true);};
  Btn("Float").Click+=delegate{Floating();};
  Get<CheckBox>("Dual").Click+=delegate{Display();};
  Btn("Correct").Click+=delegate{
   if(fetching){LiveStatus("请等待当前请求结束后再保存纠错。");return;}
   if(liveProfile==null||(IsBound&&session==null)){LiveStatus("请先开始监听或翻译一句，再保存纠错。");return;}
   if(String.IsNullOrWhiteSpace(Box("LiveSource").Text)||String.IsNullOrWhiteSpace(Box("LiveTarget").Text)){LiveStatus("原文和译文均不能为空。");return;}
   try{
    string source=Box("LiveSource").Text,target=Box("LiveTarget").Text;
    if(!StoreLine(source,target,true))return;Memory.Access(Database,liveProfile,source,target);liveMemory[source]=target;Display();LiveStatus(IsBound?"已保存并锁定当前行。":"已保存至本地翻译记忆");
   }catch(Exception e){LiveStatus(e.Message);}
  };
  watcher.Tick+=async delegate{
   if(sessionGame!=null&&!running.ContainsKey(sessionGame)){StopLive();return;}
   if(fetching||Box("LiveTarget").IsKeyboardFocused||Box("LiveSource").IsKeyboardFocused)return;
   fetching=true;int id=epoch;
   try{
    var input=await SourceText();
    if(id!=epoch)return;
    transientErrors=0;
    if(IsBound||streamPath=="OCR"){
     int conf=Stats(boundGame)!=null&&IsBound&&Stats(boundGame).Ocr==Japanese.English?Japanese.Confidence:80;
     if(String.IsNullOrWhiteSpace(input)){
      if(!String.IsNullOrWhiteSpace(candidate)){candidate=null;candidateConf=0;LiveStatus("等待画面稳定…");return;}
      if(caption!=null)caption.Text="";last="";LiveStatus("等待对白…");return;
     }
     bool nearMatch=candidate!=null&&OutlinedText.EditDistance(input,candidate)<=2&&OutlinedText.Similarity(input,candidate)>=0.88;
     if(input!=candidate&&!nearMatch){candidate=input;candidateConf=conf;LiveStatus("等待画面稳定…");return;}
     if(nearMatch){
      int curScore=conf-OutlinedText.OddPenalty(input);
      int prevScore=candidateConf-OutlinedText.OddPenalty(candidate);
      if(prevScore>curScore)input=candidate;else{candidate=input;candidateConf=conf;}
     }
    }
    await Receive(input,id,Request);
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
