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
 static int epoch;
 static bool fetching;
 static Profile liveProfile;
 static Dictionary<string,string> liveMemory=new Dictionary<string,string>();
 static void LiveStatus(string message){Get<TextBlock>("LiveState").Text=message;}
 static void StopLive(){
  sessionGame=null;watcher.Stop();epoch++;last="";Btn("Watch").Content="开始监听";LiveStatus("已停止");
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
  overlay=new Window{Topmost=true,Width=630,Height=165,Title="VNTranslate · 双击切换双语",Background=Brushes.MidnightBlue,Opacity=.93,Content=caption,Owner=w};
  overlay.MouseDoubleClick+=delegate{var dual=Get<CheckBox>("Dual");dual.IsChecked=dual.IsChecked!=true;Display();};
  overlay.Closed+=delegate{overlay=null;caption=null;};Display();overlay.Show();
 }
 static async Task Receive(string text,int id,Func<Profile,string,bool,Task<string>> request){
  if(String.IsNullOrWhiteSpace(text)||text==last||id!=epoch)return;
  last=text;Box("LiveSource").Text=text;Box("LiveTarget").Clear();Display();
  string value;
  if(!liveMemory.TryGetValue(text,out value))value=Memory.Access(Database,liveProfile,text,null);
  if(value==null){
   LiveStatus("正在翻译…");value=await request(liveProfile,text,false);
   if(id!=epoch)return;
   Memory.Access(Database,liveProfile,text,value);
  }
  liveMemory[text]=value;Box("LiveTarget").Text=value;Display();LiveStatus("正在监听 · "+liveProfile.Model);
 }
 static async Task<string> SourceText(){if(streamPath=="OCR")return await ReadScreen();await Task.Yield();return Latest(streamPath);}
 static void StartLive(bool launch){
  if(watcher.IsEnabled){StopLive();return;}
  if(launch&&(Selected==null||running.ContainsKey(Selected))){Say("请先在游戏库选择未运行的游戏。");return;}
  if(streamPath==null){LiveStatus("请先选择来源。");return;}
  if(MessageBox.Show("启动后，新识别且未缓存的对白会自动发送给 "+p.Url+" / "+p.Model+"，可能持续计费。只选择可信的游戏对白来源。\n"+streamPath,"实时翻译",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  sessionGame=launch?Selected:null;
  if(launch){Launch();if(!running.ContainsKey(Selected))return;}
  liveProfile=new Profile{Url=p.Url,Model=p.Model,Secret=p.Secret,Prompt=p.Prompt};
  liveMemory.Clear();
  if(current!=null)foreach(var row in current.Rows.Where(r=>!String.IsNullOrWhiteSpace(r.Target)).OrderBy(r=>r.Locked))liveMemory[row.Text]=row.Target;
  epoch++;last="";watcher.Start();Btn("Watch").Content="停止监听";LiveStatus("等待对白…");if(overlay==null&&streamPath!="OCR")Floating();
 }
 static void SetupLive(){
  SetupOcr();Btn("LivePage").Click+=delegate{Page(5);};
  Btn("SelectStream").Click+=delegate{
   var d=new Microsoft.Win32.OpenFileDialog{Filter="对白文件|*.txt;*.log"};
   if(d.ShowDialog(w)==true){StopLive();streamPath=d.FileName;Get<TextBlock>("StreamName").Text=streamPath;}
  };
  Btn("Bridge").Click+=delegate{
   var d=new Microsoft.Win32.SaveFileDialog{Filter="Ren’Py 开发工程接口|*.rpy",FileName="vntranslate_bridge.rpy"};
   if(d.ShowDialog(w)!=true)return;
   try{
    string path=Path.Combine(Path.GetDirectoryName(d.FileName),"vntranslate_dialogue.txt");
    if(File.Exists(path))throw new IOException("同名对白文件已存在。");
    using(var output=new StreamWriter(new FileStream(d.FileName,FileMode.CreateNew)))output.Write(Bridge);
    using(File.Create(path)){}StopLive();streamPath=path;Get<TextBlock>("StreamName").Text=path;
   }catch(Exception e){LiveStatus(e.Message);}
  };
  Btn("Watch").Click+=delegate{StartLive(false);};
  Btn("PlayLive").Click+=delegate{if(watcher.IsEnabled)StopLive();StartLive(true);};
  Btn("Float").Click+=delegate{Floating();};
  Get<CheckBox>("Dual").Click+=delegate{Display();};
  Btn("Correct").Click+=delegate{
   if(liveProfile==null||Box("LiveSource").Text==""||fetching||String.IsNullOrWhiteSpace(Box("LiveTarget").Text))return;
   try{
    string source=Box("LiveSource").Text,target=Box("LiveTarget").Text;
    Memory.Access(Database,liveProfile,source,target);liveMemory[source]=target;Display();LiveStatus("已保存至本地翻译记忆");
   }catch(Exception e){LiveStatus(e.Message);}
  };
  watcher.Tick+=async delegate{
   if(sessionGame!=null&&!running.ContainsKey(sessionGame)){StopLive();return;}
   if(fetching||Box("LiveTarget").IsKeyboardFocused)return;
   fetching=true;int id=epoch;
   try{await Receive(await SourceText(),id,Request);}
   catch(Exception e){if(id==epoch){StopLive();LiveStatus("已停止 · "+e.Message);}}
   finally{fetching=false;}
  };
 }
 const string Bridge=@"init 990 python:
    def vntranslate_output(text):
        import os, io
        try:
            with io.open(os.path.join(config.gamedir, 'vntranslate_dialogue.txt'), 'w', encoding='utf-8') as out:
                out.write(text.replace('\n', ' '))
        except IOError:
            pass
        return text
    config.say_menu_text_filters.append(vntranslate_output)
";
}
