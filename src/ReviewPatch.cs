using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;

partial class App {
 static Dictionary<string,string> subtitles=new Dictionary<string,string>();
 static string SubtitleFile(string game){
  return Path.Combine(Path.GetDirectoryName(file),"subtitles",LibraryKey(game)+".json");
 }
 static Dictionary<string,string> SubtitleMap(Extraction project){
  var map=new Dictionary<string,string>();
  foreach(var row in project.Rows.Where(x=>x.Locked)){
   if(String.IsNullOrWhiteSpace(row.Text)||String.IsNullOrWhiteSpace(row.Target)||Tokens(row.Text)!=Tokens(row.Target))
    throw new IOException("请检查锁定行："+row.Location);
   string other;
   if(map.TryGetValue(row.Text,out other)&&other!=row.Target)throw new IOException("相同原文有多个锁定译文："+row.Location);
   map[row.Text]=row.Target;
  }
  if(map.Count==0)throw new IOException("请先在校对台锁定已确认的译文。");
  return map;
 }
 static void UpdateSubtitle(string game,string project,Extraction model,bool remove,Func<string,bool> confirm){
  if(!remove&&(String.IsNullOrEmpty(project)||!String.Equals(Path.GetFullPath(project),Path.GetFullPath(JournalFile(game)),StringComparison.OrdinalIgnoreCase)))
   throw new IOException("请从当前游戏的「校对游戏记录」打开对应对白工程，防止应用到其他游戏。");
  string path=SubtitleFile(game);
  var map=remove?null:SubtitleMap(model??new Extraction());
  if(!confirm((remove?"停用字幕补丁":"应用 "+map.Count+" 条锁定字幕（覆盖旧字幕补丁）")+"\n"+game+"\n仅在本软件监听时精确匹配，不修改游戏文件。"))return;
  if(remove){if(File.Exists(path))File.Delete(path);}
  else Atomic(path,Json().Serialize(map));
  subtitles.Clear();Say("已更新，下次绑定该游戏监听时生效。");
 }
 static void SubtitleAction(bool remove){
  try{
   if(Selected==null||busy||IsListening||fetching){Say("请选择游戏并停止监听。");return;}
   UpdateSubtitle(Selected,projectFile,current,remove,message=>MessageBox.Show(message,"确认目标",MessageBoxButton.YesNo)==MessageBoxResult.Yes);
  }catch(Exception e){Say(e.Message);}
 }
 static async void CompareLine(){
  var row=focus;
  if(row==null||row.Locked||busy||fetching||IsListening){Say("请选择未锁定行并停止监听。");return;}
  if(p.Protocol>=3){Say("请先保存在线协议和模型。离线候选使用本机英中包。");return;}
  if(MessageBox.Show("本机英中翻译，并发送当前原文至 "+p.Url+" 获取候选，可能产生费用。","对照翻译",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  Flush();var before=row.Target;
  Btn("CompareLine").IsEnabled=false;
  try{
   var cfg=Context(current.Rows.IndexOf(row));
   string local=await Offline.Run(3,row.Text,System.Threading.CancellationToken.None);
   string remote=null;
   try{remote=await Request(cfg,row.Text,false);}catch(Exception e){Say("在线失败："+e.Message);}
   if(row!=focus||row.Locked||before!=row.Target||Box("ProofText").Text!=(before??""))return;
   var choice=MessageBox.Show("原文："+row.Text+"\n\n是 · 离线："+local+"\n\n否 · 在线："+(remote??"不可用，保留原译")+"\n\n取消 · 保留原译","选择译文",MessageBoxButton.YesNoCancel);
   var value=choice==MessageBoxResult.Yes?local:choice==MessageBoxResult.No?remote:null;
   if(value==null)return;
   if(Tokens(row.Text)!=Tokens(value))throw new IOException("候选控制符不一致，请手动校对。");
   Change(row,value);ShowProof();Checkpoint();proof.Items.Refresh();
  }catch(Exception e){Say(e.Message);}finally{Btn("CompareLine").IsEnabled=true;}
 }
}
