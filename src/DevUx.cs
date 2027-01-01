using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

public class LogEntry {
 public DateTime Time;
 public string Level; // Info | Ok | Warn | Err
 public string Text;
 public string FormatLine(){
  string tag=Level=="Err"?"[错误]":Level=="Warn"?"[警告]":Level=="Ok"?"[完成]":"[信息]";
  return "["+Time.ToString("HH:mm:ss")+"] "+tag+" "+(Text??"");
 }
}

public static class DevTheme {
 public static SolidColorBrush Rgb(byte r,byte g,byte b){return new SolidColorBrush(Color.FromRgb(r,g,b));}
 public static readonly Brush BgWindow=Rgb(17,27,41);
 public static readonly Brush BgSurface=Rgb(20,33,51);
 public static readonly Brush BgInput=Rgb(25,42,64);
 public static readonly Brush BgHeader=Rgb(35,59,86);
 public static readonly Brush BgAltRow=Rgb(32,51,74);
 public static readonly Brush BgRow=Rgb(24,41,62);
 public static readonly Brush BorderSubtle=Rgb(53,75,100);
 public static readonly Brush TextPrimary=Rgb(235,244,255);
 public static readonly Brush TextAccent=Rgb(158,219,255);
 public static readonly Brush TextMuted=Rgb(145,173,204);

 static Style cachedComboStyle;

 public static void ApplyDarkCombo(ComboBox cb){
  if(cb==null)return;
  if(cachedComboStyle==null){
   const string xaml=
    "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ComboBox'>" +
    "<Setter Property='Background' Value='#192A40'/><Setter Property='Foreground' Value='#EEF5FF'/><Setter Property='BorderBrush' Value='#354B64'/><Setter Property='BorderThickness' Value='1'/>" +
    "<Setter Property='Padding' Value='8,4'/><Setter Property='VerticalContentAlignment' Value='Center'/>" +
    "<Setter Property='ItemContainerStyle'><Setter.Value><Style TargetType='ComboBoxItem'><Setter Property='Background' Value='#142133'/><Setter Property='Foreground' Value='#EBF4FF'/><Setter Property='Padding' Value='8,5'/><Setter Property='Cursor' Value='Hand'/>" +
    "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'><Border Name='Bd' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'><ContentPresenter/></Border>" +
    "<ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Bd' Property='Background' Value='#244162'/></Trigger><Trigger Property='IsSelected' Value='True'><Setter TargetName='Bd' Property='Background' Value='#194E7A'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style></Setter.Value></Setter>" +
    "<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'><Grid>" +
    "<ToggleButton Name='ToggleButton' Focusable='False' ClickMode='Press' IsChecked='{Binding Path=IsDropDownOpen,Mode=TwoWay,RelativeSource={RelativeSource TemplatedParent}}'>" +
    "<ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border Name='Tbd' CornerRadius='4' Background='#192A40' BorderBrush='#354B64' BorderThickness='1'>" +
    "<TextBlock Text='▾' Foreground='#9EDBFF' FontSize='11' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,7,0'/>" +
    "</Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Tbd' Property='BorderBrush' Value='#51BFE7'/></Trigger></ControlTemplate.Triggers></ControlTemplate></ToggleButton.Template></ToggleButton>" +
    "<ContentPresenter IsHitTestVisible='False' Margin='8,3,24,3' VerticalAlignment='Center' HorizontalAlignment='Left' Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' ContentTemplateSelector='{TemplateBinding ItemTemplateSelector}'/>" +
    "<Popup Name='PART_Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'>" +
    "<Border Background='#142133' BorderBrush='#354B64' BorderThickness='1' CornerRadius='4' MinWidth='{TemplateBinding ActualWidth}' MaxHeight='340'>" +
    "<ScrollViewer VerticalScrollBarVisibility='Auto'><StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Contained'/></ScrollViewer></Border></Popup>" +
    "</Grid><ControlTemplate.Triggers><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.45'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>";
   cachedComboStyle=(Style)System.Windows.Markup.XamlReader.Parse(xaml);
  }
  cb.Style=cachedComboStyle;
  cb.Foreground=TextPrimary;
  cb.Background=BgInput;
 }

 public static void ApplyDarkDataGrid(DataGrid dg){
  if(dg==null)return;
  dg.Background=BgSurface;
  dg.Foreground=TextPrimary;
  dg.RowBackground=BgRow;
  dg.AlternatingRowBackground=BgAltRow;
  dg.BorderBrush=BorderSubtle;
  dg.BorderThickness=new Thickness(1);
  dg.GridLinesVisibility=DataGridGridLinesVisibility.Horizontal;
  dg.HorizontalGridLinesBrush=Rgb(49,70,94);
  dg.VerticalGridLinesBrush=Rgb(49,70,94);
  dg.HeadersVisibility=DataGridHeadersVisibility.Column;
  var hs=new Style(typeof(DataGridColumnHeader));
  hs.Setters.Add(new Setter(Control.ForegroundProperty,TextAccent));
  hs.Setters.Add(new Setter(Control.BackgroundProperty,BgHeader));
  hs.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(7,5,7,5)));
  hs.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(0,0,1,1)));
  hs.Setters.Add(new Setter(Control.BorderBrushProperty,BorderSubtle));
  dg.ColumnHeaderStyle=hs;
 }

 public static void AttachEscClose(Window win){
  if(win==null)return;
  win.PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.Escape&&!(Keyboard.FocusedElement is ComboBox)&&!(Keyboard.FocusedElement is ComboBoxItem)){
    e.Handled=true;win.Close();
   }
  };
 }
}

partial class App {
 static readonly List<LogEntry> logHistory=new List<LogEntry>();
 static string lastStatusLevel="Info";
 static int currentPage;
 static int savedProofIndex=-1;
 static System.Collections.IEnumerable savedProofSource;
 static Extraction savedProofOwner;
 static bool settingsDirty;
 static bool projectDirty;
 static bool suppressDirtyEvents;
 static string lastTranslatedInput;
 static DispatcherTimer toastTimer;
 static ArchiveWorkshopWindow activeArchiveWindow;
 static BlueKiriWindow activeBlueKiriWindow;
 static string lastUnpackSearchDir="";
 static bool dualCandPrefExpanded;

 static string DetectStatusLevel(string s){
  if(String.IsNullOrEmpty(s))return "Info";
  if(s.Contains("失败")||s.Contains("错误")||s.Contains("异常")||s.Contains("拒绝")||s.Contains("无法")||s.Contains("无效")||s.Contains("超时")||s.Contains("冲突")||s.Contains("HTTP 4")||s.Contains("HTTP 5"))return "Err";
  if(s.Contains("警告")||s.Contains("注意")||s.Contains("⚠")||s.Contains("暂不可用")||s.Contains("缺少")||s.Contains("请先")||s.Contains("尚未")||s.Contains("中断"))return "Warn";
  if(s.Contains("已保存")||s.Contains("完成")||s.Contains("通过")||s.Contains("成功")||s.Contains("✅")||s.Contains("已导出")||s.Contains("已恢复")||s.Contains("已更新")||s.Contains("已复制")||s.Contains("已移出")||s.Contains("已撤销"))return "Ok";
  return "Info";
 }
 static Brush StatusBrush(string level){
  if(level=="Err")return new SolidColorBrush(Color.FromRgb(255,112,112));
  if(level=="Warn")return new SolidColorBrush(Color.FromRgb(255,204,102));
  if(level=="Ok")return new SolidColorBrush(Color.FromRgb(82,224,180));
  return new SolidColorBrush(Color.FromRgb(135,212,245));
 }
 static string RedactForLog(string s){
  if(String.IsNullOrEmpty(s))return "";
  string r=Regex.Replace(s,@"(https?://)[^/\s@""']+@","$1***@",RegexOptions.IgnoreCase);
  r=Regex.Replace(r,@"(https?://[^\s?#""']+)([?#][^\s""']*)",m=>m.Groups[1].Value+(m.Groups[2].Value.StartsWith("?")?"?***":"#***"),RegexOptions.IgnoreCase);
  r=Regex.Replace(r,@"(#(?:token|access_token|api[_-]?key|secret|key)=)[^\s""'&#;,)]+","$1***",RegexOptions.IgnoreCase);
  r=Regex.Replace(r,@"\bBearer(?:\s+|%20)[^\s""'&#;,)]+","Bearer ***",RegexOptions.IgnoreCase);
  r=Regex.Replace(r,@"\bsk-[A-Za-z0-9_\-+/=]{8,}","***",RegexOptions.IgnoreCase);
  return r;
 }
 internal static Func<MessageBoxResult> unsavedProjectPromptHook=null;
 static bool ConfirmUnsavedProject(){
  if(current==null||current.Rows==null||current.Rows.Count==0)return true;
  Flush();
  if(projectFile!=null)return Checkpoint();
  if(!projectDirty)return true;
  var ans=unsavedProjectPromptHook!=null
   ?unsavedProjectPromptHook()
   :MessageBox.Show(w,"当前内存工程尚未保存到磁盘，继续操作将丢失已做的修改。\n\n点击「是」保存工程，\n点击「否」放弃当前修改，\n点击「取消」留在当前工程。","未保存工程",MessageBoxButton.YesNoCancel,MessageBoxImage.Warning);
  if(ans==MessageBoxResult.Cancel)return false;
  if(ans==MessageBoxResult.Yes)return Ready();
  // Keep projectDirty set until the replacement project actually commits or window closes.
  return true;
 }
 internal static void PushLog(string s,string level=null){
  string text=RedactForLog(s??"");
  string lv=String.IsNullOrEmpty(level)?DetectStatusLevel(text):level;
  lastStatusLevel=lv;
  var entry=new LogEntry{Time=DateTime.Now,Level=lv,Text=text};
  logHistory.Add(entry);
  if(logHistory.Count>300)logHistory.RemoveAt(0);
  if(w==null)return;
  var st=w.FindName("Status") as TextBlock;
  if(st!=null){
   st.Text=text;
   st.ToolTip=text;
   st.Foreground=lv=="Err"?new SolidColorBrush(Color.FromRgb(255,158,158)):
    lv=="Warn"?new SolidColorBrush(Color.FromRgb(255,218,140)):
    lv=="Ok"?new SolidColorBrush(Color.FromRgb(154,238,210)):
    new SolidColorBrush(Color.FromRgb(155,179,206));
  }
  var dot=w.FindName("StatusDot") as Border;
  if(dot!=null)dot.Background=StatusBrush(lv);
  var btn=w.FindName("ToggleLogDrawerBtn") as Button;
  if(btn!=null)btn.Content="消息 ("+logHistory.Count+")";
  var drawer=w.FindName("LogDrawerBox") as TextBox;
  if(drawer!=null&&drawer.Visibility==Visibility.Visible){
   drawer.Text=BuildLogDrawerText();
   drawer.ScrollToEnd();
  }
 }
 static string BuildLogDrawerText(){
  var sb=new StringBuilder();
  foreach(var e in logHistory)sb.AppendLine(e.FormatLine());
  return sb.ToString();
 }
 static void ShowToast(string msg,string level="Ok"){
  if(w==null)return;
  var host=w.FindName("ToastHost") as Border;
  var txt=w.FindName("ToastText") as TextBlock;
  if(host==null||txt==null)return;
  txt.Text=msg??"";
  host.BorderBrush=StatusBrush(level);
  host.Visibility=Visibility.Visible;
  host.BeginAnimation(UIElement.OpacityProperty,null);
  host.Opacity=1;
  if(toastTimer==null){
   toastTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(2400)};
   toastTimer.Tick+=delegate{
    toastTimer.Stop();
    var anim=new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(280));
    anim.Completed+=delegate{if(host.Opacity<=0.02)host.Visibility=Visibility.Collapsed;};
    host.BeginAnimation(UIElement.OpacityProperty,anim);
   };
  }
  toastTimer.Stop();toastTimer.Start();
 }
 static void MarkProjectDirty(){
  if(!projectDirty){projectDirty=true;UpdateContextBar();}
 }
 static void ClearProjectDirty(){
  if(projectDirty){projectDirty=false;UpdateContextBar();}
 }
 static void MarkSettingsDirty(){
  if(suppressDirtyEvents)return;
  settingsDirty=true;
  UpdateSettingsDirtyUi();
 }
 static void ClearSettingsDirty(){
  settingsDirty=false;
  UpdateSettingsDirtyUi();
 }
 static void UpdateSettingsDirtyUi(){
  if(w==null)return;
  var badge=w.FindName("SettingsDirtyBadge") as TextBlock;
  if(badge!=null)badge.Visibility=settingsDirty?Visibility.Visible:Visibility.Collapsed;
  var saveBtn=w.FindName("Save") as Button;
  if(saveBtn!=null)saveBtn.Content=settingsDirty?"● 保存设置*":"保存设置";
 }
 static void UpdateContextBar(){
  if(w==null)return;
  var bar=w.FindName("ContextBar") as Border;
  var text=w.FindName("ContextBarText") as TextBlock;
  var openBtn=w.FindName("OpenProjectDirBtn") as Button;
  if(bar==null||text==null)return;
  bool hasProj=current!=null&&current.Rows!=null&&current.Rows.Count>0;
  if(!hasProj){
   string g=Selected!=null?Path.GetFileNameWithoutExtension(Selected):"未选择游戏";
   text.Text=String.Format("游戏：{0}  ·  未加载翻译工程  ·  引擎：{1}",g,ProtocolShortLabel(p.Protocol));
   if(openBtn!=null)openBtn.IsEnabled=Selected!=null&&File.Exists(Selected);
   return;
  }
  int total=current.Rows.Count;
  int filled=current.Rows.Count(r=>r!=null&&!String.IsNullOrWhiteSpace(r.Target));
  int locked=current.Rows.Count(r=>r!=null&&r.Locked);
  string name=projectFile!=null?Path.GetFileName(projectFile):"未保存内存工程";
  string star=projectDirty||projectFile==null?"*":"";
  string copyTag=String.IsNullOrEmpty(xpFolder)?"":" · 已绑 XP3 副本";
  text.Text=String.Format("工程：{0}{1}{2}  ·  已译 {3}/{4} · 锁 {5}  ·  {6}",name,star,copyTag,filled,total,locked,ProtocolShortLabel(p.Protocol));
  if(openBtn!=null)openBtn.IsEnabled=!String.IsNullOrEmpty(projectFile)||(!String.IsNullOrEmpty(xpFolder)&&Directory.Exists(xpFolder));
 }
 static void CopyStatusText(){
  string txt=logHistory.Count>0?logHistory[logHistory.Count-1].FormatLine():((w.FindName("Status") as TextBlock)!=null?Get<TextBlock>("Status").Text:"");
  if(String.IsNullOrEmpty(txt))return;
  try{Clipboard.SetText(txt);ShowToast("已复制状态消息","Ok");}catch{}
 }
 static void ToggleLogDrawer(){
  var drawerBox=w.FindName("LogDrawerBox") as TextBox;
  var drawerPanel=w.FindName("LogDrawerPanel") as FrameworkElement;
  if(drawerBox==null||drawerPanel==null)return;
  bool show=drawerPanel.Visibility!=Visibility.Visible;
  drawerPanel.Visibility=show?Visibility.Visible:Visibility.Collapsed;
  if(show){
   drawerBox.Visibility=Visibility.Visible;
   drawerBox.Text=BuildLogDrawerText();
   drawerBox.ScrollToEnd();
  }
 }
 static void OpenArchiveWorkshopSingleton(string initDir){
  if(activeArchiveWindow!=null&&activeArchiveWindow.IsLoaded){
   activeArchiveWindow.Activate();
   return;
  }
  var win=new ArchiveWorkshopWindow(w,initDir);
  activeArchiveWindow=win;
  win.Closed+=delegate{if(activeArchiveWindow==win)activeArchiveWindow=null;};
  win.Show();
 }
 static void OpenBlueKiriSingleton(){
  if(activeBlueKiriWindow!=null&&activeBlueKiriWindow.IsLoaded){
   activeBlueKiriWindow.Activate();
   return;
  }
  var win=new BlueKiriWindow(w);
  activeBlueKiriWindow=win;
  win.Closed+=delegate{if(activeBlueKiriWindow==win)activeBlueKiriWindow=null;};
  win.Show();
 }
 static void OpenPathInExplorer(string path){
  try{
   if(String.IsNullOrEmpty(path))return;
   if(File.Exists(path))Process.Start("explorer.exe","/select,\""+path+"\"");
   else if(Directory.Exists(path))Process.Start("explorer.exe","\""+path+"\"");
  }catch(Exception ex){Say("打开目录失败："+ex.Message);}
 }
 static bool ConfirmDiscardSettings(){
  if(!settingsDirty)return true;
  var ans=MessageBox.Show(w,"「翻译设置」有未保存的改动。\n\n点击「是」保存并离开，\n点击「否」放弃改动并离开，\n点击「取消」留在设置页。","未保存设置",MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
  if(ans==MessageBoxResult.Cancel)return false;
  if(ans==MessageBoxResult.Yes)return Configure();
  // Discard: reload saved profile into UI
  suppressDirtyEvents=true;
  try{
   SelectProtocolId(p.Protocol);
   Get<ComboBox>("SrcLang").SelectedIndex=Lang.ClampSrc(p.SourceLang);
   Get<ComboBox>("DstLang").SelectedIndex=Lang.ClampDst(p.TargetLang);
   Get<ComboBox>("OnlineMtSub").SelectedIndex=Math.Max(0,Math.Min(OnlineMt.SubEngines.Length-1,p.OnlineMtSub));
   Get<CheckBox>("UseStream").IsChecked=p.UseStream;
   Box("Temperature").Text=p.Temperature.ToString("0.0#",System.Globalization.CultureInfo.InvariantCulture);
   Box("TimeoutSec").Text=p.RequestTimeoutSec.ToString();
   Box("Limit").Text=p.RequestLimit.ToString();
   Box("Prompt").Text=p.Prompt;
   UpdateSettingsVisibility(true);
  }finally{suppressDirtyEvents=false;}
  ClearSettingsDirty();
  return true;
 }
 static string ValidateTermsLines(string text,out int validCount,out int badCount,out int dupCount){
  validCount=0;badCount=0;dupCount=0;
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var issues=new List<string>();
  var lines=(text??"").Replace("\r\n","\n").Replace('\r','\n').Split('\n');
  for(int i=0;i<lines.Length;i++){
   string ln=lines[i].Trim();
   if(ln.Length==0||ln.StartsWith("#"))continue;
   int eq=ln.IndexOf('=');
   if(eq<=0||eq==ln.Length-1){badCount++;if(issues.Count<6)issues.Add("第 "+(i+1)+" 行缺少「=」或键/值为空："+ln);continue;}
   string k=ln.Substring(0,eq).Trim();
   if(k.Length==0){badCount++;continue;}
   if(!seen.Add(k)){dupCount++;if(issues.Count<6)issues.Add("第 "+(i+1)+" 行重复键："+k);}
   validCount++;
  }
  return issues.Count==0?"格式正常（共 "+validCount+" 条）":String.Join("；",issues);
 }
 static string EditTermsDialog(string title,string text){
  var dlg=new Window{
   Title=title,Owner=w,Width=680,Height=500,MinWidth=520,MinHeight=380,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,
   Background=DevTheme.BgWindow,Foreground=DevTheme.TextPrimary,
   FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=13
  };
  ApplyAppIcon(dlg);DevTheme.AttachEscClose(dlg);
  var root=new DockPanel{Margin=new Thickness(16)};
  var top=new WrapPanel{Margin=new Thickness(0,0,0,8),VerticalAlignment=VerticalAlignment.Center};
  var search=new TextBox{Width=220,Padding=new Thickness(6,4,6,4),Margin=new Thickness(0,0,8,0),Background=DevTheme.BgInput,Foreground=DevTheme.TextPrimary,CaretBrush=Brushes.White,BorderBrush=DevTheme.BorderSubtle,ToolTip="高亮/查找关键字（不影响保存内容）"};
  var btnFind=new Button{Content="查找下一处",Padding=new Thickness(10,4,10,4),Margin=new Thickness(0,0,8,0),Background=DevTheme.Rgb(50,72,96),Foreground=Brushes.White};
  var btnImp=new Button{Content="导入 CSV",Padding=new Thickness(10,4,10,4),Margin=new Thickness(0,0,6,0),Background=DevTheme.Rgb(36,108,180),Foreground=Brushes.White};
  var btnExp=new Button{Content="导出 CSV",Padding=new Thickness(10,4,10,4),Background=DevTheme.Rgb(36,108,180),Foreground=Brushes.White};
  top.Children.Add(new TextBlock{Text="检索：",VerticalAlignment=VerticalAlignment.Center,Foreground=DevTheme.TextAccent});
  top.Children.Add(search);top.Children.Add(btnFind);top.Children.Add(btnImp);top.Children.Add(btnExp);
  DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);

  var lint=new TextBlock{FontSize=12,Margin=new Thickness(0,6,0,8),TextWrapping=TextWrapping.Wrap,Foreground=DevTheme.TextAccent};
  var bot=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
  var ok=new Button{Content="保存术语",Padding=new Thickness(16,7,16,7),Margin=new Thickness(0,0,8,0),Background=DevTheme.Rgb(19,127,112),Foreground=Brushes.White};
  var cancel=new Button{Content="取消",Padding=new Thickness(14,7,14,7),Background=DevTheme.Rgb(64,78,96),Foreground=Brushes.White};
  bot.Children.Add(ok);bot.Children.Add(cancel);
  var footer=new DockPanel{Margin=new Thickness(0,6,0,0)};
  DockPanel.SetDock(bot,Dock.Right);footer.Children.Add(bot);footer.Children.Add(lint);
  DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);

  var box=new TextBox{
   Text=text??"",AcceptsReturn=true,TextWrapping=TextWrapping.NoWrap,
   HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
   Background=DevTheme.BgSurface,Foreground=DevTheme.TextPrimary,CaretBrush=Brushes.White,
   BorderBrush=DevTheme.BorderSubtle,FontFamily=new FontFamily("Consolas, Microsoft YaHei UI"),FontSize=13,Padding=new Thickness(10)
  };
  root.Children.Add(box);
  dlg.Content=root;

  Action refreshLint=()=>{
   int valid,bad,dup;
   string msg=ValidateTermsLines(box.Text,out valid,out bad,out dup);
   lint.Text="有效 "+valid+" · 格式异常 "+bad+" · 重复键 "+dup+" | "+msg;
   lint.Foreground=(bad>0||dup>0)?DevTheme.Rgb(255,204,102):DevTheme.Rgb(130,230,190);
  };
  box.TextChanged+=delegate{refreshLint();};
  btnFind.Click+=delegate{
   string kw=search.Text??"";
   if(kw.Length==0)return;
   int start=box.SelectionStart+box.SelectionLength;
   int idx=(box.Text??"").IndexOf(kw,start,StringComparison.OrdinalIgnoreCase);
   if(idx<0)idx=(box.Text??"").IndexOf(kw,0,StringComparison.OrdinalIgnoreCase);
   if(idx>=0){box.Focus();box.Select(idx,kw.Length);}
  };
  btnImp.Click+=delegate{
   var d=new Microsoft.Win32.OpenFileDialog{Filter="术语 CSV|*.csv|文本|*.txt"};
   if(d.ShowDialog(dlg)!=true)return;
   try{
    var added=new List<string>();
    using(var parser=new Microsoft.VisualBasic.FileIO.TextFieldParser(d.FileName,Encoding.UTF8,true)){
     parser.SetDelimiters(",");
     while(!parser.EndOfData){
      var f=parser.ReadFields();
      if(f==null||f.Length<2)continue;
      if(f[0]=="Source"&&f[1]=="Target")continue;
      string k=(f[0]??"").Trim(),v=(f[1]??"").Trim();
      if(k.Length>0&&v.Length>0)added.Add(k+"="+v);
     }
    }
    if(added.Count>0)box.Text=(String.IsNullOrWhiteSpace(box.Text)?"":box.Text.TrimEnd('\r','\n')+"\r\n")+String.Join("\r\n",added);
   }catch(Exception ex){MessageBox.Show(dlg,"导入失败："+ex.Message,"术语表");}
  };
  btnExp.Click+=delegate{
   var d=new Microsoft.Win32.SaveFileDialog{Filter="术语 CSV|*.csv",FileName="glossary.csv"};
   if(d.ShowDialog(dlg)!=true)return;
   try{
    var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var sb=new StringBuilder("Source,Target\r\n");
    foreach(var raw in (box.Text??"").Replace("\r\n","\n").Replace('\r','\n').Split('\n')){
     string ln=raw.Trim();if(ln.Length==0||ln.StartsWith("#"))continue;
     int eq=ln.IndexOf('=');if(eq<=0||eq==ln.Length-1)continue;
     string k=ln.Substring(0,eq).Trim(),v=ln.Substring(eq+1).Trim();
     if(k.Length==0||v.Length==0||!seen.Add(k))continue;
     sb.AppendLine(Csv(k)+","+Csv(v));
    }
    File.WriteAllText(d.FileName,sb.ToString(),new UTF8Encoding(true));
    ShowToast("已导出术语 CSV","Ok");
   }catch(Exception ex){MessageBox.Show(dlg,"导出失败："+ex.Message,"术语表");}
  };
  ok.Click+=delegate{
   int valid,bad,dup;
   ValidateTermsLines(box.Text,out valid,out bad,out dup);
   if(bad>0&&MessageBox.Show(dlg,"存在 "+bad+" 行格式异常（缺少「=」），仍要保存吗？","术语检查",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
   dlg.DialogResult=true;
  };
  cancel.Click+=delegate{dlg.DialogResult=false;};
  refreshLint();
  return dlg.ShowDialog()==true?box.Text:null;
 }
 static void HandleGlobalDrop(string[] paths){
  if(paths==null||paths.Length==0)return;
  if(busy||IsListening||fetching){Say("请先停止监听或等待当前任务结束。");return;}
  if(paths.Length==1&&Directory.Exists(paths[0])){
   Page(1);
   lastUnpackSearchDir=paths[0];
   Say("已拖入目录，可在「智能发现文本」或「文本搜索」中分析："+paths[0]);
   OpenSmartExtractDialogWithDir(paths[0]);
   return;
  }
  var exes=paths.Where(x=>File.Exists(x)&&String.Equals(Path.GetExtension(x),".exe",StringComparison.OrdinalIgnoreCase)).ToList();
  var projs=paths.Where(x=>File.Exists(x)&&String.Equals(Path.GetExtension(x),".vnproj",StringComparison.OrdinalIgnoreCase)).ToList();
  var arcs=paths.Where(x=>File.Exists(x)&&ArchiveExternal.IsQuickArchiveName(x)).ToList();
  var txts=paths.Where(x=>File.Exists(x)&&Regex.IsMatch(Path.GetExtension(x),@"^\.(ks|rpy|json|csv|txt)$",RegexOptions.IgnoreCase)).ToList();
  if(projs.Count>0){
   if(!ConfirmUnsavedProject())return;
   if(currentPage==6&&!ConfirmDiscardSettings())return;
   try{LoadProjectFileDirect(projs[0]);Page(2,false);ShowToast("已打开工程："+Path.GetFileName(projs[0]),"Ok");}
   catch(Exception ex){Say("打开拖入工程失败："+ex.Message);}
   return;
  }
  if(arcs.Count>0){
   Page(1);
   OpenArchiveWorkshopSingleton(Path.GetDirectoryName(arcs[0]));
   if(activeArchiveWindow!=null)activeArchiveWindow.OpenArchiveExternal(arcs[0]);
   return;
  }
  if(exes.Count>0){
   Page(0);
   foreach(var exe in exes)AddGame(exe);
   ShowToast("已添加 "+exes.Count+" 个游戏","Ok");
   return;
  }
  if(txts.Count>0){
   if(!ConfirmUnsavedProject())return;
   if(currentPage==6&&!ConfirmDiscardSettings())return;
   try{
    string legacy=SelectedLegacyEncoding();
    var ex=new Extraction();
    foreach(var fp in txts)ex.Read(fp,Path.GetFileName(fp),false,legacy);
    if(ex.Rows.Count==0){Say("拖入的文件未提取到有效对白。");return;}
    focus=null;proof.ItemsSource=null;xpFolder=null;projectFile=null;
    ResetBatchState();ClearLoadedCandidates();
    current=ex;grid.ItemsSource=current.Rows;Btn("Export").IsEnabled=true;
    MarkProjectDirty();Page(1,false);RefreshStagePanels();UpdateWorkflowBanner();
    ShowToast("已导入 "+txts.Count+" 个文本文件（"+ex.Rows.Count+" 条）· 注：散装拖入不含目录结构，构建补丁请导入游戏根目录","Ok");
   }catch(Exception ex){Say("导入拖入文件失败："+ex.Message);}
  }
 }
 static void HandleShortcut(KeyEventArgs e){
  var mods=Keyboard.Modifiers;
  bool ctrl=(mods&ModifierKeys.Control)!=0;
  bool alt=(mods&ModifierKeys.Alt)!=0;
  bool shift=(mods&ModifierKeys.Shift)!=0;
  var key=e.Key==Key.System?e.SystemKey:e.Key;
  var focused=Keyboard.FocusedElement;
  var focusedCombo=focused as ComboBox;
  if(focusedCombo!=null&&focusedCombo.IsDropDownOpen)return;
  if(ctrl&&!alt&&!shift&&key==Key.S){
   if(currentPage==6){Configure();e.Handled=true;return;}
   if(current!=null&&current.Rows!=null&&current.Rows.Count>0){
    if(busy){Say("批量翻译进行中，稍后自动保存。");e.Handled=true;return;}
    Flush();
    if(projectFile==null){if(Ready()){ClearProjectDirty();ShowToast("工程已保存","Ok");}}
    else if(Checkpoint()){ClearProjectDirty();ShowToast("工程已保存","Ok");}
    e.Handled=true;return;
   }
  }
  if(ctrl&&!alt&&!shift&&key==Key.O){
   if(!busy&&!(focused is PasswordBox))Btn("OpenProject").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   e.Handled=true;return;
  }
  if(ctrl&&!alt&&!shift&&key==Key.F){
   if(currentPage==0){Box("SearchGames").Focus();Box("SearchGames").SelectAll();e.Handled=true;return;}
   if(currentPage==1){var sb=w.FindName("UnpackSearchBox") as TextBox;if(sb!=null){sb.Focus();sb.SelectAll();e.Handled=true;return;}}
   if(currentPage==3){Box("Query").Focus();Box("Query").SelectAll();e.Handled=true;return;}
  }
  if(ctrl&&!alt&&!shift&&key>=Key.D1&&key<=Key.D7&&!(focused is TextBoxBase)&&!(focused is PasswordBox)){
   int target=(int)(key-Key.D1);
   if(!busy&&target>=0&&target<nav.Length){Page(target);e.Handled=true;return;}
  }
  if(currentPage==3&&!busy){
   if(ctrl&&!alt&&!shift&&key==Key.Enter){Btn("ProofNext").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;return;}
   if(ctrl&&!alt&&!shift&&key==Key.L){Btn("ProofLock").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;return;}
   if(ctrl&&!alt&&shift&&key==Key.Z){UndoLastBatchReplace();e.Handled=true;return;}
   if(alt&&!ctrl&&!shift&&key==Key.Up){MoveProofRow(-1);e.Handled=true;return;}
   if(alt&&!ctrl&&!shift&&key==Key.Down){MoveProofRow(1);e.Handled=true;return;}
   if(alt&&!ctrl&&!shift&&key==Key.D1){var b=w.FindName("AdoptOffline") as Button;if(b!=null&&b.IsEnabled){AdoptFromPanel(true);e.Handled=true;return;}}
   if(alt&&!ctrl&&!shift&&key==Key.D2){var b=w.FindName("AdoptOnline") as Button;if(b!=null&&b.IsEnabled){AdoptFromPanel(false);e.Handled=true;return;}}
  }
 }
 static void SetupDevUx(){
  var copyBtn=w.FindName("CopyStatusBtn") as Button;if(copyBtn!=null)copyBtn.Click+=delegate{CopyStatusText();};
  var togBtn=w.FindName("ToggleLogDrawerBtn") as Button;if(togBtn!=null)togBtn.Click+=delegate{ToggleLogDrawer();};
  var clrBtn=w.FindName("ClearLogDrawerBtn") as Button;if(clrBtn!=null)clrBtn.Click+=delegate{
   logHistory.Clear();
   var db=w.FindName("LogDrawerBox") as TextBox;if(db!=null)db.Clear();
   var tb=w.FindName("ToggleLogDrawerBtn") as Button;if(tb!=null)tb.Content="消息 (0)";
   var st=w.FindName("Status") as TextBlock;if(st!=null)st.Text="消息已清空";
  };
  var expBtn=w.FindName("ExportLogDrawerBtn") as Button;if(expBtn!=null)expBtn.Click+=delegate{
   var d=new Microsoft.Win32.SaveFileDialog{Filter="文本日志|*.log;*.txt",FileName="vntranslate-session.log"};
   if(d.ShowDialog(w)!=true)return;
   try{File.WriteAllText(d.FileName,BuildLogDrawerText(),new UTF8Encoding(true));ShowToast("已导出消息日志","Ok");}
   catch(Exception ex){Say("导出日志失败："+ex.Message);}
  };
  var openDirBtn=w.FindName("OpenProjectDirBtn") as Button;if(openDirBtn!=null)openDirBtn.Click+=delegate{
   if(!String.IsNullOrEmpty(projectFile)&&File.Exists(projectFile))OpenPathInExplorer(projectFile);
   else if(!String.IsNullOrEmpty(xpFolder)&&Directory.Exists(xpFolder))OpenPathInExplorer(xpFolder);
   else if(!String.IsNullOrEmpty(Selected)&&File.Exists(Selected))OpenPathInExplorer(Selected);
  };
  w.PreviewKeyDown+=(s,e)=>{HandleShortcut(e);};
  var dropOverlay=w.FindName("GlobalDropOverlay") as FrameworkElement;
  w.AllowDrop=true;
  w.DragOver+=(s,e)=>{
   if(e.Data.GetDataPresent(DataFormats.FileDrop)){
    e.Effects=DragDropEffects.Copy;e.Handled=true;
    if(dropOverlay!=null)dropOverlay.Visibility=Visibility.Visible;
   }else e.Effects=DragDropEffects.None;
  };
  w.DragLeave+=(s,e)=>{if(dropOverlay!=null)dropOverlay.Visibility=Visibility.Collapsed;};
  w.Drop+=(s,e)=>{
   if(dropOverlay!=null)dropOverlay.Visibility=Visibility.Collapsed;
   var paths=e.Data.GetData(DataFormats.FileDrop) as string[];
   if(paths!=null&&paths.Length>0){e.Handled=true;HandleGlobalDrop(paths);}
  };
  // Track settings dirty flags across all editable controls in Settings page
  foreach(string nm in new[]{"Url","Model","Backup","Prompt","Temperature","TimeoutSec","Limit"}){
   var tb=w.FindName(nm) as TextBox;if(tb!=null)tb.TextChanged+=delegate{MarkSettingsDirty();};
  }
  foreach(string nm in new[]{"Protocol","OnlineMtSub","SrcLang","DstLang"}){
   var cb=w.FindName(nm) as ComboBox;if(cb!=null)cb.SelectionChanged+=delegate{if(!syncingSettings)MarkSettingsDirty();};
  }
  foreach(string nm in new[]{"UseStream","ClearKey"}){
   var ck=w.FindName(nm) as CheckBox;if(ck!=null)ck.Click+=delegate{MarkSettingsDirty();};
  }
  var keyBox=w.FindName("Key") as PasswordBox;if(keyBox!=null)keyBox.PasswordChanged+=delegate{if(keyBox.Password.Length>0)MarkSettingsDirty();};
  foreach(string nm in new[]{"SwapLang","DirJaZh","DirEnZh","DirZhJa","DirZhEn","DirAutoZh","PromptNatural","PromptLiterary","PromptHonorific","PromptLiteral"}){
   var bt=w.FindName(nm) as Button;if(bt!=null)bt.Click+=delegate{MarkSettingsDirty();};
  }
  var refEng=w.FindName("RefreshEngineBtn") as Button;if(refEng!=null)refEng.Click+=delegate{RefreshEngineStatus();ShowToast("已刷新组件状态","Ok");};
  var qdh=w.FindName("QuickDirtyHint") as TextBlock;
  Box("Input").TextChanged+=delegate{
   if(qdh==null)return;
   bool hasOut=!String.IsNullOrWhiteSpace(Box("Output").Text);
   qdh.Visibility=(hasOut&&lastTranslatedInput!=null&&Box("Input").Text!=lastTranslatedInput)?Visibility.Visible:Visibility.Collapsed;
  };
  // Game library context menu
  var cm=new ContextMenu();
  var miLaunch=new MenuItem{Header="启动游戏"};miLaunch.Click+=delegate{Launch();};
  var miDir=new MenuItem{Header="打开游戏目录"};miDir.Click+=delegate{if(Selected!=null)OpenPathInExplorer(Selected);};
  var miWiz=new MenuItem{Header="补丁向导"};miWiz.Click+=delegate{RunPatchWizard();};
  var miFav=new MenuItem{Header="切换收藏"};miFav.Click+=delegate{if(Selected!=null)Btn("Favorite").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));};
  var miRen=new MenuItem{Header="重命名…"};miRen.Click+=delegate{if(Selected!=null)Btn("RenameGame").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));};
  var miRem=new MenuItem{Header="移出列表…"};miRem.Click+=delegate{if(Selected!=null)Btn("Remove").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));};
  cm.Items.Add(miLaunch);cm.Items.Add(miDir);cm.Items.Add(miWiz);cm.Items.Add(new Separator());cm.Items.Add(miFav);cm.Items.Add(miRen);cm.Items.Add(miRem);
  titles.ContextMenu=cm;
  UpdateContextBar();
 }
}
