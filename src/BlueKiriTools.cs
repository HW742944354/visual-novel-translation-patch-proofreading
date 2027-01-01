using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public class BlueKiriSplitResult {
 public string TextPath;
 public string ScriptPath;
 public int TextLines;
 public int Placeholders;
 public int TotalLines;
}

public class BlueKiriReinsertResult {
 public int Filled;
 public int Leftover;
 public int Lines;
}

public class BlueKiriTlReadResult {
 public int ChLines;
 public int EnLines;
 public int Missing;
 public int Extra;
}

public class BlueKiriTlReinsertResult {
 public int Filled;
 public int MixedLines;
}

public static class BlueKiriCore {
 static readonly UTF8Encoding Utf8Strict=new UTF8Encoding(false,true);
 static readonly UnicodeEncoding Utf16LeNoBom=new UnicodeEncoding(false,false,true);
 static readonly UnicodeEncoding Utf16BeNoBom=new UnicodeEncoding(true,false,true);

 public static string DecodeText(byte[] raw){
  if(raw==null||raw.Length==0)return "";
  if(raw.Length>=3&&raw[0]==0xEF&&raw[1]==0xBB&&raw[2]==0xBF)
   return Utf8Strict.GetString(raw,3,raw.Length-3);
  if(raw.Length>=2&&raw[0]==0xFF&&raw[1]==0xFE)
   return Utf16LeNoBom.GetString(raw,2,raw.Length-2);
  if(raw.Length>=2&&raw[0]==0xFE&&raw[1]==0xFF)
   return Utf16BeNoBom.GetString(raw,2,raw.Length-2);
  int probe=Math.Min(raw.Length,4096);
  int evenZero=0,oddZero=0;
  for(int i=0;i<probe;i++){
   if(raw[i]==0){if((i&1)==0)evenZero++;else oddZero++;}
  }
  int zeroCount=evenZero+oddZero;
  if(zeroCount>0){
   if((raw.Length%2)!=0)throw new IOException("含空字节且字节长度为奇数，无法可靠判断 UTF-16 编码，请补充 BOM。");
   if(oddZero>evenZero)return Utf16LeNoBom.GetString(raw);
   if(evenZero>oddZero)return Utf16BeNoBom.GetString(raw);
   throw new IOException("无法可靠区分无 BOM 的 UTF-16LE 与 UTF-16BE，请先保存为带 BOM 的 UTF-16 或 UTF-8。");
  }
  try{return Utf8Strict.GetString(raw);}
  catch{throw new IOException("无法按 UTF-8 解码且未检测到 UTF-16 BOM/特征，已中止以防乱码。");}
 }

 public static string ReadText(string path){
  PatchWorkbench.RejectReparseChain(path);
  string s=DecodeText(File.ReadAllBytes(path));
  return s.Replace("\r\n","\n").Replace("\r","\n");
 }

 public static void WriteText(string path,string text){
  PatchWorkbench.RejectReparseChain(path);
  string full=Path.GetFullPath(path);
  string dir=Path.GetDirectoryName(full);
  if(!String.IsNullOrEmpty(dir))Directory.CreateDirectory(dir);
  string normalized=(text??"").Replace("\r\n","\n").Replace("\r","\n").Replace("\n","\r\n");
  byte[] bytes=Utf16LeNoBom.GetBytes(normalized);
  string tmp=full+"."+Guid.NewGuid().ToString("N")+".tmp";
  bool done=false;
  try{
   File.WriteAllBytes(tmp,bytes);
   if(File.Exists(full))File.Replace(tmp,full,null);
   else File.Move(tmp,full);
   done=true;
  }finally{
   if(!done){try{if(File.Exists(tmp))File.Delete(tmp);}catch{}}
  }
 }

 static void EnsureDistinctFromInputs(string outPath,params string[] inputs){
  string outFull=Path.GetFullPath(outPath);
  foreach(string inp in inputs){
   if(String.IsNullOrWhiteSpace(inp))continue;
   if(String.Equals(outFull,Path.GetFullPath(inp),StringComparison.OrdinalIgnoreCase))
    throw new IOException("输出路径不能与输入源文件相同："+outFull);
  }
 }

 static string EnsureTrailingLf(string line){
  if(String.IsNullOrEmpty(line))return "\n";
  return line.EndsWith("\n",StringComparison.Ordinal)?line:(line+"\n");
 }

 static List<string> SplitLinesKeepEnds(string text){
  var list=new List<string>();
  if(String.IsNullOrEmpty(text))return list;
  int start=0;
  for(int i=0;i<text.Length;i++){
   if(text[i]=='\n'){
    list.Add(text.Substring(start,i-start+1));
    start=i+1;
   }
  }
  if(start<text.Length)list.Add(text.Substring(start));
  return list;
 }

 public static bool IsScriptLine(string line){
  if(line=="\n")return true;
  return (line.StartsWith("[",StringComparison.Ordinal)&&line.IndexOf("namebox",StringComparison.Ordinal)<0)
   ||line.StartsWith(";",StringComparison.Ordinal)
   ||line.StartsWith("var ",StringComparison.Ordinal)
   ||line.StartsWith("]",StringComparison.Ordinal)
   ||line.IndexOf("];",StringComparison.Ordinal)>=0
   ||line.StartsWith("ShowSelection(",StringComparison.Ordinal)
   ||(line.StartsWith("\t",StringComparison.Ordinal)&&line.IndexOf('%')<0)
   ||line.StartsWith("{",StringComparison.Ordinal)
   ||line.StartsWith("kag.",StringComparison.Ordinal)
   ||line.StartsWith("//",StringComparison.Ordinal)
   ||line.StartsWith("}",StringComparison.Ordinal)
   ||line.StartsWith("for (",StringComparison.Ordinal)
   ||line.StartsWith("global.",StringComparison.Ordinal)
   ||line.StartsWith("*|",StringComparison.Ordinal);
 }

 public static BlueKiriSplitResult SplitKs(string srcPath,string outDir){
  if(String.IsNullOrWhiteSpace(srcPath)||!File.Exists(srcPath))throw new IOException("源 .ks 文件不存在："+srcPath);
  string srcFull=Path.GetFullPath(srcPath);
  string text=ReadText(srcFull);
  string dir=String.IsNullOrWhiteSpace(outDir)?Path.GetDirectoryName(srcFull):Path.GetFullPath(outDir);
  string stem=Path.GetFileNameWithoutExtension(srcFull);
  string textPath=Path.Combine(dir,stem+"_text.txt");
  string scriptPath=Path.Combine(dir,stem+"_script.txt");
  EnsureDistinctFromInputs(textPath,srcFull);
  EnsureDistinctFromInputs(scriptPath,srcFull);
  PatchWorkbench.RejectReparseChain(textPath);
  PatchWorkbench.RejectReparseChain(scriptPath);
  var orig=SplitLinesKeepEnds(text);
  var textOut=new StringBuilder();
  var scriptOut=new StringBuilder();
  int textLines=0;
  foreach(string line in orig){
   if(line=="\n"){scriptOut.Append("\n");}
   else if(IsScriptLine(line)){scriptOut.Append(line);}
   else{
    textOut.Append(EnsureTrailingLf(line)).Append("\n");
    scriptOut.Append("$$\n");
    textLines++;
   }
  }
  Directory.CreateDirectory(dir);
  string tmpT=textPath+"."+Guid.NewGuid().ToString("N")+".tmp";
  string tmpS=scriptPath+"."+Guid.NewGuid().ToString("N")+".tmp";
  string bakT=textPath+"."+Guid.NewGuid().ToString("N")+".bak";
  bool replacedT=false,hadT=File.Exists(textPath),committed=false;
  try{
   byte[] bt=Utf16LeNoBom.GetBytes(textOut.ToString().Replace("\n","\r\n"));
   byte[] bs=Utf16LeNoBom.GetBytes(scriptOut.ToString().Replace("\n","\r\n"));
   File.WriteAllBytes(tmpT,bt);
   File.WriteAllBytes(tmpS,bs);
   if(hadT){File.Replace(tmpT,textPath,bakT);replacedT=true;}
   else{File.Move(tmpT,textPath);replacedT=true;}
   if(File.Exists(scriptPath))File.Replace(tmpS,scriptPath,null);
   else File.Move(tmpS,scriptPath);
   committed=true;
   if(File.Exists(bakT))File.Delete(bakT);
  }finally{
   if(!committed){
    try{
     if(replacedT){
      if(hadT&&File.Exists(bakT))File.Replace(bakT,textPath,null);
      else if(!hadT&&File.Exists(textPath))File.Delete(textPath);
     }
    }catch{}
    try{if(File.Exists(tmpT))File.Delete(tmpT);}catch{}
    try{if(File.Exists(tmpS))File.Delete(tmpS);}catch{}
    try{if(File.Exists(bakT))File.Delete(bakT);}catch{}
   }
  }
  return new BlueKiriSplitResult{
   TextPath=textPath,ScriptPath=scriptPath,TextLines=textLines,Placeholders=textLines,TotalLines=orig.Count
  };
 }

 public static BlueKiriReinsertResult ReinsertText(string scriptPath,string textPath,string outPath){
  if(String.IsNullOrWhiteSpace(scriptPath)||!File.Exists(scriptPath))throw new IOException("脚本模板不存在："+scriptPath);
  if(String.IsNullOrWhiteSpace(textPath)||!File.Exists(textPath))throw new IOException("译文文本不存在："+textPath);
  EnsureDistinctFromInputs(outPath,scriptPath,textPath);
  var textMem=SplitLinesKeepEnds(ReadText(textPath)).Where(l=>l!="\n").ToList();
  var scriptMem=SplitLinesKeepEnds(ReadText(scriptPath));
  var outSb=new StringBuilder();
  int count=0;
  for(int i=0;i<scriptMem.Count;i++){
   string line=scriptMem[i];
   if(line=="$$\n"){
    if(count>=textMem.Count)
     throw new IOException("占位符比文本多：脚本第 "+(i+1)+" 行的 $$ 没有对应的文本行。请检查 *_text.txt 是否误删了非空行。");
    outSb.Append(EnsureTrailingLf(textMem[count++]));
   }else outSb.Append(line);
  }
  WriteText(outPath,outSb.ToString());
  return new BlueKiriReinsertResult{Filled=count,Leftover=textMem.Count-count,Lines=scriptMem.Count};
 }

 public static BlueKiriTlReadResult TlRead(string srcTextPath,string tgtTextPath,string outPath){
  if(String.IsNullOrWhiteSpace(srcTextPath)||!File.Exists(srcTextPath))throw new IOException("原文文本不存在："+srcTextPath);
  if(String.IsNullOrWhiteSpace(tgtTextPath)||!File.Exists(tgtTextPath))throw new IOException("译文文本不存在："+tgtTextPath);
  EnsureDistinctFromInputs(outPath,srcTextPath,tgtTextPath);
  var ch=SplitLinesKeepEnds(ReadText(srcTextPath)).Where(l=>l!="\n").ToList();
  var en=SplitLinesKeepEnds(ReadText(tgtTextPath)).Where(l=>l!="\n").ToList();
  var outSb=new StringBuilder();
  for(int i=0;i<ch.Count;i++){
   outSb.Append(EnsureTrailingLf(ch[i]));
   if(i<en.Count)outSb.Append(EnsureTrailingLf(en[i]));
   outSb.Append("\n");
  }
  WriteText(outPath,outSb.ToString());
  return new BlueKiriTlReadResult{
   ChLines=ch.Count,EnLines=en.Count,Missing=Math.Max(0,ch.Count-en.Count),Extra=Math.Max(0,en.Count-ch.Count)
  };
 }

 public static BlueKiriTlReinsertResult TlReinsert(string mixedPath,string scriptPath,string outPath){
  if(String.IsNullOrWhiteSpace(mixedPath)||!File.Exists(mixedPath))throw new IOException("对照文本不存在："+mixedPath);
  if(String.IsNullOrWhiteSpace(scriptPath)||!File.Exists(scriptPath))throw new IOException("脚本模板不存在："+scriptPath);
  EnsureDistinctFromInputs(outPath,mixedPath,scriptPath);
  var mixed=SplitLinesKeepEnds(ReadText(mixedPath)).Where(l=>l!="\n").ToList();
  if((mixed.Count%2)!=0)throw new IOException("对照文本非空行数不是偶数（当前 "+mixed.Count+" 行），存在缺行或多余行，请核对。");
  var scriptMem=SplitLinesKeepEnds(ReadText(scriptPath));
  int placeholderCount=scriptMem.Count(l=>l=="$$\n");
  if(mixed.Count/2!=placeholderCount)
   throw new IOException("对照文本句对数（"+(mixed.Count/2)+"）与脚本模板 $$ 占位符数（"+placeholderCount+"）不一致。");
  var outSb=new StringBuilder();
  int count=1,used=0;
  for(int i=0;i<scriptMem.Count;i++){
   string line=scriptMem[i];
   if(line=="$$\n"){
    outSb.Append(EnsureTrailingLf(mixed[count]));
    count+=2;used++;
   }else outSb.Append(line);
  }
  WriteText(outPath,outSb.ToString());
  return new BlueKiriTlReinsertResult{Filled=used,MixedLines=mixed.Count};
 }
}

public class BlueKiriWindow : Window {
 readonly Dictionary<string,TextBox> boxes=new Dictionary<string,TextBox>();
 readonly Dictionary<string,TextBlock> statuses=new Dictionary<string,TextBlock>();
 readonly Dictionary<string,string> outDirs=new Dictionary<string,string>();
 readonly Dictionary<string,Button> openBtns=new Dictionary<string,Button>();

 public static string DeriveOutputName(string srcPath,string suffix){
  string stem=String.IsNullOrWhiteSpace(srcPath)?"krkr":Path.GetFileNameWithoutExtension(srcPath);
  foreach(string s in new[]{"_script","_text","_mix"}){
   if(stem.EndsWith(s,StringComparison.OrdinalIgnoreCase)){stem=stem.Substring(0,stem.Length-s.Length);break;}
  }
  if(String.IsNullOrWhiteSpace(stem))stem="krkr";
  return stem+suffix;
 }

 public BlueKiriWindow(Window owner){
  Title="BlueKiri 文本工具（拆分 · 回填 · TL 对照）";
  App.ApplyAppIcon(this);
  DevTheme.AttachEscClose(this);
  Owner=owner;Width=920;Height=600;MinWidth=760;MinHeight=480;
  WindowStartupLocation=WindowStartupLocation.CenterOwner;
  Background=new SolidColorBrush(Color.FromRgb(17,27,41));
  Foreground=new SolidColorBrush(Color.FromRgb(232,240,251));
  FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=13;

  var root=new DockPanel{Margin=new Thickness(16)};
  var head=new StackPanel{Margin=new Thickness(0,0,0,10)};
  head.Children.Add(new TextBlock{Text="BlueKiri 文本工具",FontSize=20,FontWeight=FontWeights.Bold,Foreground=Brushes.White});
  head.Children.Add(new TextBlock{Text="纯本地 UTF-16 / UTF-8 自动识别处理（输出统一为 UTF-16LE · CRLF，与原版 BlueKiri 0.6 规则一致）。",Foreground=new SolidColorBrush(Color.FromRgb(145,173,204)),FontSize=12,Margin=new Thickness(0,4,0,0)});
  DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);

  var foot=new TextBlock{Text="提示：仅在本机读写，不联网、不改源文件（拒绝覆盖输入文件）；覆盖已有输出前会弹出确认。",Foreground=new SolidColorBrush(Color.FromRgb(129,154,186)),FontSize=12,Margin=new Thickness(0,8,0,0)};
  DockPanel.SetDock(foot,Dock.Bottom);root.Children.Add(foot);

  var tabs=new TabControl{Background=new SolidColorBrush(Color.FromRgb(20,33,51)),BorderBrush=new SolidColorBrush(Color.FromRgb(53,75,100))};
  tabs.Items.Add(BuildTab("拆分 .ks",BuildSplitPage()));
  tabs.Items.Add(BuildTab("回填 .ks",BuildReinsertPage()));
  tabs.Items.Add(BuildTab("TL 读取",BuildTlReadPage()));
  tabs.Items.Add(BuildTab("TL 回填",BuildTlReinsertPage()));
  tabs.Items.Add(BuildTab("使用说明",BuildHelpPage()));
  root.Children.Add(tabs);
  Content=root;
 }

 static TabItem BuildTab(string header,UIElement body){
  return new TabItem{Header=header,Content=body,Padding=new Thickness(12,6,12,6)};
 }

 static UIElement Card(StackPanel inner){
  return new Border{
   Background=new SolidColorBrush(Color.FromRgb(20,33,51)),
   Padding=new Thickness(18),CornerRadius=new CornerRadius(6),Child=inner
  };
 }

 static void AddHeadline(StackPanel sp,string title,string hint){
  sp.Children.Add(new TextBlock{Text=title,FontSize=16,FontWeight=FontWeights.Bold,Foreground=new SolidColorBrush(Color.FromRgb(158,219,255))});
  sp.Children.Add(new TextBlock{Text=hint,TextWrapping=TextWrapping.Wrap,Foreground=new SolidColorBrush(Color.FromRgb(161,188,214)),FontSize=12,Margin=new Thickness(0,4,0,14)});
 }

 void AddFileRow(StackPanel sp,string label,string key,int mode,string filter){
  var grid=new Grid{Margin=new Thickness(0,0,0,10)};
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(190)});
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  var lbl=new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center,Foreground=new SolidColorBrush(Color.FromRgb(220,235,250))};
  var tb=new TextBox{Margin=new Thickness(8,0,8,0),Padding=new Thickness(8,6,8,6),Background=new SolidColorBrush(Color.FromRgb(25,42,64)),Foreground=Brushes.White,CaretBrush=Brushes.White,BorderBrush=new SolidColorBrush(Color.FromRgb(53,75,100)),AllowDrop=true};
  tb.PreviewDragOver+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop)){e.Effects=DragDropEffects.Copy;e.Handled=true;}};
  tb.PreviewDrop+=(s,e)=>{var arr=e.Data.GetData(DataFormats.FileDrop) as string[];if(arr!=null&&arr.Length>0){e.Handled=true;tb.Text=arr[0];}};
  var btn=MakeBtn("浏览…",Color.FromRgb(40,56,76));
  btn.Margin=new Thickness(0);btn.Padding=new Thickness(12,6,12,6);
  btn.Click+=delegate{
   if(mode==0){
    var d=new Microsoft.Win32.OpenFileDialog{Title="选择文件",Filter=filter};
    if(d.ShowDialog(this)==true)tb.Text=d.FileName;
   }else if(mode==1){
    var d=new Microsoft.Win32.SaveFileDialog{Title="保存为",Filter=filter,OverwritePrompt=true};
    if(d.ShowDialog(this)==true)tb.Text=d.FileName;
   }else{
    var d=new System.Windows.Forms.FolderBrowserDialog{Description="选择输出目录"};
    if(d.ShowDialog()==System.Windows.Forms.DialogResult.OK)tb.Text=d.SelectedPath;
   }
  };
  Grid.SetColumn(lbl,0);Grid.SetColumn(tb,1);Grid.SetColumn(btn,2);
  grid.Children.Add(lbl);grid.Children.Add(tb);grid.Children.Add(btn);
  boxes[key]=tb;
  sp.Children.Add(grid);
 }

 static Button MakeBtn(string text,Color bg){
  return new Button{
   Content=text,Background=new SolidColorBrush(bg),Foreground=Brushes.White,
   Padding=new Thickness(14,8,14,8),Margin=new Thickness(0,4,8,4),BorderThickness=new Thickness(0),Cursor=System.Windows.Input.Cursors.Hand
  };
 }

 void AddActionRow(StackPanel sp,string btnText,string statusKey,Action action){
  var bar=new WrapPanel{Margin=new Thickness(0,12,0,0),VerticalAlignment=VerticalAlignment.Center};
  var run=MakeBtn(btnText,Color.FromRgb(19,127,112));
  run.Click+=delegate{action();};
  var open=MakeBtn("打开输出文件夹",Color.FromRgb(50,72,96));
  open.IsEnabled=false;
  openBtns[statusKey]=open;
  open.Click+=delegate{
   string dir;
   if(outDirs.TryGetValue(statusKey,out dir)&&!String.IsNullOrEmpty(dir)&&Directory.Exists(dir)){
    try{Process.Start("explorer.exe","\""+dir+"\"");}catch{}
   }
  };
  var st=new TextBlock{Text="就绪",VerticalAlignment=VerticalAlignment.Center,Foreground=new SolidColorBrush(Color.FromRgb(135,212,245)),Margin=new Thickness(8,0,0,0),TextWrapping=TextWrapping.Wrap};
  statuses[statusKey]=st;
  bar.Children.Add(run);bar.Children.Add(open);bar.Children.Add(st);
  sp.Children.Add(bar);
 }

 bool ConfirmOverwrite(params string[] paths){
  var existing=paths.Where(x=>!String.IsNullOrEmpty(x)&&File.Exists(x)).ToList();
  if(existing.Count==0)return true;
  return MessageBox.Show(this,"以下输出文件已存在，是否覆盖？\n"+String.Join("\n",existing),"确认覆盖",MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes;
 }

 string Val(string key){return (boxes[key].Text??"").Trim().Trim('"');}

 UIElement BuildSplitPage(){
  var sp=new StackPanel();
  AddHeadline(sp,"拆分 .ks 为 文本 + 脚本模板","读入 .ks，把可翻译正文行提取到 *_text.txt，其余脚本行留在 *_script.txt 并以 $$ 占位。翻译完 *_text.txt 后用「回填 .ks」还原。");
  AddFileRow(sp,"源 .ks 文件","split_src",0,"KiriKiri 脚本|*.ks|所有文件|*.*");
  AddFileRow(sp,"输出目录（留空=同目录）","split_dir",2,"");
  AddActionRow(sp,"开始拆分","split",delegate{
   string src=Val("split_src");
   if(!File.Exists(src)){MessageBox.Show(this,"请先选择有效的源 .ks 文件。","拆分 .ks");return;}
   string outDir=Val("split_dir");
   if(String.IsNullOrEmpty(outDir))outDir=Path.GetDirectoryName(Path.GetFullPath(src));
   string stem=Path.GetFileNameWithoutExtension(src);
   if(!ConfirmOverwrite(Path.Combine(outDir,stem+"_text.txt"),Path.Combine(outDir,stem+"_script.txt")))return;
   try{
    var r=BlueKiriCore.SplitKs(src,outDir);
    outDirs["split"]=Path.GetDirectoryName(r.TextPath);
    openBtns["split"].IsEnabled=true;
    boxes["re_script"].Text=r.ScriptPath;
    boxes["re_text"].Text=r.TextPath;
    boxes["re_out"].Clear();
    boxes["tl_ch"].Text=r.TextPath;
    boxes["tl_out"].Clear();
    boxes["tlr_script"].Text=r.ScriptPath;
    boxes["tlr_out"].Clear();
    statuses["split"].Text=String.Format("完成：{0} 段文本 / {1} 个 $$ 占位符（已自动预填至「回填 .ks」「TL 读取」「TL 回填」，输出路径已重置）",r.TextLines,r.Placeholders);
   }catch(Exception ex){MessageBox.Show(this,"拆分失败："+ex.Message,"拆分 .ks",MessageBoxButton.OK,MessageBoxImage.Error);}
  });
  return Card(sp);
 }

 UIElement BuildReinsertPage(){
  var sp=new StackPanel();
  AddHeadline(sp,"把译文填回脚本模板","选择拆分得到的 *_script.txt 与翻译后的 *_text.txt，按顺序替换每一个 $$ 占位符生成新的 .ks。");
  AddFileRow(sp,"脚本模板 *_script.txt","re_script",0,"文本文件|*.txt|所有文件|*.*");
  AddFileRow(sp,"译文文本 *_text.txt","re_text",0,"文本文件|*.txt|所有文件|*.*");
  AddFileRow(sp,"输出 .ks（留空=同目录）","re_out",1,"KiriKiri 脚本|*.ks|所有文件|*.*");
  AddActionRow(sp,"开始回填","reinsert",delegate{
   string script=Val("re_script"),text=Val("re_text");
   if(!File.Exists(script)||!File.Exists(text)){MessageBox.Show(this,"请选择有效的脚本模板和译文文本。","回填 .ks");return;}
   string outPath=Val("re_out");
   if(String.IsNullOrEmpty(outPath)){outPath=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(script)),DeriveOutputName(script,"_out.ks"));boxes["re_out"].Text=outPath;}
   if(!ConfirmOverwrite(outPath))return;
   try{
    var r=BlueKiriCore.ReinsertText(script,text,outPath);
    outDirs["reinsert"]=Path.GetDirectoryName(Path.GetFullPath(outPath));
    openBtns["reinsert"].IsEnabled=true;
    statuses["reinsert"].Text=String.Format("完成：填入 {0} 段（剩余未用 {1} 段） → {2}",r.Filled,r.Leftover,Path.GetFileName(outPath));
   }catch(Exception ex){MessageBox.Show(this,"回填失败："+ex.Message,"回填 .ks",MessageBoxButton.OK,MessageBoxImage.Error);}
  });
  return Card(sp);
 }

 UIElement BuildTlReadPage(){
  var sp=new StackPanel();
  AddHeadline(sp,"生成逐行对照文本（TL 读取）","把原文文本与译文文本逐段交替拼接（每段原文后紧跟对应译文），再用「TL 回填」填回脚本模板。");
  AddFileRow(sp,"原文文本 *_text.txt","tl_ch",0,"文本文件|*.txt|所有文件|*.*");
  AddFileRow(sp,"译文文本（纯文本）","tl_en",0,"文本文件|*.txt|所有文件|*.*");
  AddFileRow(sp,"输出对照文本","tl_out",1,"文本文件|*.txt|所有文件|*.*");
  AddActionRow(sp,"生成对照文件","tl_read",delegate{
   string ch=Val("tl_ch"),en=Val("tl_en");
   if(!File.Exists(ch)||!File.Exists(en)){MessageBox.Show(this,"请选择有效的原文文本和译文文本。","TL 读取");return;}
   string outPath=Val("tl_out");
   if(String.IsNullOrEmpty(outPath)){outPath=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(ch)),DeriveOutputName(ch,"_mix.txt"));boxes["tl_out"].Text=outPath;}
   if(!ConfirmOverwrite(outPath))return;
   try{
    var r=BlueKiriCore.TlRead(ch,en,outPath);
    outDirs["tl_read"]=Path.GetDirectoryName(Path.GetFullPath(outPath));
    openBtns["tl_read"].IsEnabled=true;
    boxes["tlr_mix"].Text=outPath;
    boxes["tlr_out"].Clear();
    statuses["tl_read"].Text=String.Format("完成：原文 {0} / 译文 {1}（缺 {2} / 多 {3}）· 已预填至「TL 回填」",r.ChLines,r.EnLines,r.Missing,r.Extra);
   }catch(Exception ex){MessageBox.Show(this,"生成失败："+ex.Message,"TL 读取",MessageBoxButton.OK,MessageBoxImage.Error);}
  });
  return Card(sp);
 }

 UIElement BuildTlReinsertPage(){
  var sp=new StackPanel();
  AddHeadline(sp,"从对照文本回填脚本（TL 回填）","选择「TL 读取」生成的对照文件和 *_script.txt，严格校验句对数后取每第二行填入 $$ 占位符输出 .ks。");
  AddFileRow(sp,"对照文本","tlr_mix",0,"文本文件|*.txt|所有文件|*.*");
  AddFileRow(sp,"脚本模板 *_script.txt","tlr_script",0,"文本文件|*.txt|所有文件|*.*");
  AddFileRow(sp,"输出 .ks","tlr_out",1,"KiriKiri 脚本|*.ks|所有文件|*.*");
  AddActionRow(sp,"开始回填","tl_reinsert",delegate{
   string mix=Val("tlr_mix"),script=Val("tlr_script");
   if(!File.Exists(mix)||!File.Exists(script)){MessageBox.Show(this,"请选择有效的对照文本和脚本模板。","TL 回填");return;}
   string outPath=Val("tlr_out");
   if(String.IsNullOrEmpty(outPath)){outPath=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(script)),DeriveOutputName(script,"_tl_out.ks"));boxes["tlr_out"].Text=outPath;}
   if(!ConfirmOverwrite(outPath))return;
   try{
    var r=BlueKiriCore.TlReinsert(mix,script,outPath);
    outDirs["tl_reinsert"]=Path.GetDirectoryName(Path.GetFullPath(outPath));
    openBtns["tl_reinsert"].IsEnabled=true;
    statuses["tl_reinsert"].Text=String.Format("完成：填入 {0} 段译文 → {1}",r.Filled,Path.GetFileName(outPath));
   }catch(Exception ex){MessageBox.Show(this,"回填失败："+ex.Message,"TL 回填",MessageBoxButton.OK,MessageBoxImage.Error);}
  });
  return Card(sp);
 }

 UIElement BuildHelpPage(){
  var box=new TextBox{
   IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
   Background=new SolidColorBrush(Color.FromRgb(12,21,34)),Foreground=new SolidColorBrush(Color.FromRgb(220,235,250)),
   BorderThickness=new Thickness(0),Padding=new Thickness(14),
   Text="BlueKiri 文本工具说明（原生 C# 实现，规则兼容 BlueKiri 0.6）\n\n"+
    "常规流程：\n"+
    "  1) 拆分 .ks → 得到 foo_text.txt（正文）与 foo_script.txt（脚本模板 + $$ 占位符）。\n"+
    "  2) 翻译 foo_text.txt（仅改文字，不要增删非空行数量）。\n"+
    "  3) 回填 .ks → 选择模板与译文本，输出新 .ks（自动保留行尾换行，防合并下一行指令）。\n\n"+
    "TL 对照流程：\n"+
    "  1) TL 读取：原文文本 + 译文文本 → 交替对照文本。\n"+
    "  2) TL 回填：严格校验偶行数与 $$ 占位符数量一致后输出新 .ks。\n\n"+
    "编码与安全：\n"+
    "  • 自动识别带 BOM 的 UTF-8 / UTF-16LE / UTF-16BE，以及可判别零字节分布的无 BOM UTF-16（歧义输入明确报错）；输出统一为 UTF-16LE / CRLF。\n"+
    "  • 拒绝重解析点路径、拒绝输出路径覆盖输入源文件；拆分操作双文件临时写完后发布。\n"+
    "  • 提示：原版第 7 项「行尾断行」上游未实现，故不提供未完成按钮；XP3 解包/打包请使用「归档浏览器」或主界面「重打包与验证」。"
  };
  return box;
 }
}
