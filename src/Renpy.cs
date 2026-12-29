using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;

partial class App {
 static string GameDir(){
  if(Selected==null||running.ContainsKey(Selected))throw new IOException("请在游戏库选择已关闭的自有 Ren’Py 8 工程。");
  string dir=Path.Combine(Path.GetDirectoryName(Selected),"game");
  if(!Directory.Exists(dir)||(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException("找不到可写的 game 目录。");
  return dir;
 }
 static Dictionary<string,string> MakeMap(Extraction project,Extraction source){
  if(source.Engine!="Ren’Py 接口"||project.Engine!=source.Engine)throw new IOException("请先通过接口提取或打开对应工程。");
  var lookup=source.Rows.ToDictionary(s=>s.Location);
  var map=new Dictionary<string,string>();
  foreach(var row in project.Rows){
   Segment original;
   if(!lookup.TryGetValue(row.Location,out original)||original.Text!=row.Text)throw new IOException("游戏版本或工程不匹配。");
   if(String.IsNullOrWhiteSpace(row.Target))continue;
   if(Tokens(row.Text)!=Tokens(row.Target)||row.Target.IndexOf('\0')>=0)throw new IOException("请校对控制符："+row.Location);
   string previous;
   if(map.TryGetValue(row.Text,out previous)&&previous!=row.Target)throw new IOException("同文存在不同译文，请统一："+row.Text);
   map[row.Text]=row.Target;
  }
  if(map.Count==0)throw new IOException("没有可应用的译文。");
  return map;
 }
 static void ManageBridge(int mode){
  if(busy||IsListening){Say("请先暂停翻译和监听。");return;}
  try{
   var dir=GameDir();
   var script=Path.Combine(dir,"vntranslate_bridge.rpy");
   var map=Path.Combine(dir,"vntranslate_map.json");
   var text=Path.Combine(dir,"vntranslate_dialogue.txt");
   var files=new[]{script,script+"c",map,text,Path.Combine(dir,"vntranslate_lines.vnt"),Path.Combine(dir,"vntranslate_error.txt")};
   var exists=File.Exists(script)&&File.ReadAllText(script)==Bridge;
   if(mode==0){
    if(!exists){
     if(files.Any(File.Exists))throw new IOException("接口文件名冲突，未覆盖原有文件。");
     if(MessageBox.Show("将在自有 Ren’Py 8 工程中新增脚本。游戏下次启动时会在本地导出对白。仅对可信且允许修改的工程使用。\n"+dir,"启用接口",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
     using(var writer=new StreamWriter(new FileStream(script,FileMode.CreateNew)))writer.Write(Bridge);
     using(new FileStream(text,FileMode.CreateNew)){}
    }
    streamPath=text;RefreshSourceOptions();Get<TextBlock>("StreamName").Text=text;
    Say("接口已就绪。启动一次游戏再关闭，然后点击「识别并提取」。");return;
   }
   if(!exists)throw new IOException("未找到匹配的 VNTranslate 接口。");
   if(mode==1){
    if(current==null)throw new IOException("请先打开游戏对应的接口工程。");
    var values=MakeMap(current,Extraction.Scan(Path.GetDirectoryName(dir)));
    if(MessageBox.Show("应用 "+values.Count+" 条译文并备份旧映射。重新启动游戏生效。\n"+dir,"写入映射",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
    Atomic(map,Json().Serialize(values));Say("已保存游戏内映射。重启后生效。");return;
   }
   if(MessageBox.Show("将接口、对白和映射移至游戏根目录下的独立备份文件夹，保留原游戏文件。\n"+dir,"停用接口",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   string backup=Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(dir),"VNT-disabled-"+Guid.NewGuid().ToString("N"))).FullName;
   foreach(var f in files.Concat(new[]{map+".bak"}))if(File.Exists(f))File.Move(f,Path.Combine(backup,Path.GetFileName(f)));
   if(streamPath==text){streamPath=null;Get<TextBlock>("StreamName").Text="未选择文件";}
   Say("已停用接口。备份位置 "+backup);
  }catch(Exception e){Say(e.Message);}
 }
 static void SetupRenpy(){
  Btn("EnableRP").Click+=delegate{ManageBridge(0);};
  Btn("ApplyRP").Click+=delegate{ManageBridge(1);};
  Btn("DisableRP").Click+=delegate{ManageBridge(2);};
 }
}
