using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Xml.Serialization;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;

public class Profile { public bool OverlayClickThrough,SkipLiveConfirm,OverlayAutoFont=true,FastMtEnabled,SmartRole=true;
 public int FastMtEngine;
 public double OverlayFontSize=21,OverlayOpacity=0.80,OverlayLeft=double.NaN,OverlayTop=double.NaN,OverlayWidth=760,OverlayHeight=155;
 public double FastLeft=double.NaN,FastTop=double.NaN,FastWidth=660,FastHeight=115;
 public bool LibraryList;public int Order;
 public List<PlayRecord> Stats=new List<PlayRecord>();
 public List<string> Games=new List<string>();
 [XmlIgnore] public string MemoryScope="";
 public Profile TranslationProfile(string prompt){
  return new Profile{Url=Protocol>=3?"offline://argos":Url,Protocol=Protocol,
   BackupModel=Protocol>=3?"":BackupModel,Model=Protocol>=3?(Protocol==3?"en-zh":"ja-en-zh"):Model,
   Secret=Protocol>=3?"":Secret,MemoryScope=MemoryScope,Prompt=prompt};
 }
 public string BackupModel="";public int Protocol;
 public string GlobalTerms="";
 public int RequestLimit=0;
 public string Secret="",Url="",Model="",Prompt="译为自然的简体中文，保留变量和控制符。";
 public string[] Draft={"雨停了。","赶得上末班车吗？","我们跑过去吧。"};
 public bool[] Locked=new bool[3];
}
partial class App {
 static System.Threading.Mutex instance;
 static Window w;
 static Profile p=new Profile();
 static string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VNTranslate","profile.xml");
 static XmlSerializer xml=new XmlSerializer(typeof(Profile));
 static T Get<T>(string name) where T:class {return (T)w.FindName(name);}
 static TextBox Box(string n){return Get<TextBox>(n);}
 static Button Btn(string n){return Get<Button>(n);}
 static void Say(string s){Get<TextBlock>("Status").Text=s;}
 static ListBox lines,titles;
 static int row=-1;
 static string[] source={"澪    雨、やんだね。","悠    終電に間に合うかな？","澪    走ろう。"};
 static bool Save(){
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(file));
   using(var stream=File.Create(file+".tmp"))xml.Serialize(stream,p);
   if(File.Exists(file)) File.Replace(file+".tmp",file,file+".bak");
   else File.Move(file+".tmp",file);
   Say("已保存到本机");return true;
  }catch(Exception e){Say("保存失败，请检查目录权限。"+e.Message);return false;}
 }
 static void Load(){
  if(File.Exists(file))using(var stream=File.OpenRead(file))p=(Profile)xml.Deserialize(stream);
 }
 static void ListGames(){LibraryList();} static void Refresh(){
  int count=0;
  for(int i=0;i<3;i++){
   if(p.Locked[i])count++;
   ((ListBoxItem)lines.Items[i]).Content=new TextBlock{Text=(p.Locked[i]?"已锁定    ":"草稿        ")+source[i]+"\n              "+p.Draft[i],TextWrapping=TextWrapping.Wrap,Padding=new Thickness(10)};
  }
  Get<TextBlock>("Count").Text="雨后的车站    /    示例工程        已锁定 "+count+" / 3";
  Box("Draft").IsReadOnly=p.Locked[row];
  Btn("Lock").Content=p.Locked[row]?"解锁译文":"锁定译文";
 }
 static void Capture(){
  if(row>=0&&!p.Locked[row])p.Draft[row]=Box("Draft").Text;
 }
 static string[] nav={"Library","Review","Settings","TranslatePage","ExtractPage","LivePage"}, panels={"Games","ProofPanel","ConfigScroll","Translator","ExtractionPanel","LiveScroll"};
 static void Page(int n,bool demo=false){
  if(n==1&&!demo&&current!=null&&current.Rows.Count>0&&projectFile==null&&!Ready())return;
  if(focus!=null){Flush();if(!Checkpoint())return;focus=null;proof.ItemsSource=null;grid.Items.Refresh();}
  Get<FrameworkElement>("Editor").Visibility=Visibility.Collapsed;
  for(int i=0;i<nav.Length;i++){
   Get<FrameworkElement>(panels[i]).Visibility=i==n?Visibility.Visible:Visibility.Collapsed;
   Btn(nav[i]).Background=new System.Windows.Media.SolidColorBrush(i==n?System.Windows.Media.Color.FromRgb(31,78,119):System.Windows.Media.Color.FromRgb(12,21,34));
  }
  if(n==1){
   if(demo||current==null||current.Rows.Count==0){Get<FrameworkElement>("ProofPanel").Visibility=Visibility.Collapsed;Get<FrameworkElement>("Editor").Visibility=Visibility.Visible;}
   else FilterProof();
  }
  Get<TextBlock>("Heading").Text=Btn(nav[n]).Tag.ToString();UpdateModelBadge();
  Say(new[]{"双击启动游戏。移出列表会保留历史时长，不删除游戏文件。","切换行或关闭窗口时自动保存译文。",p.Secret==""?"尚未保存密钥":"已保存密钥",p.Protocol>=3?"离线翻译 · Argos":"缓存未命中时将发送原文和翻译偏好至 "+(p.Url==""?"尚未配置的服务，请先保存设置":p.Url+" · "+p.Model),"仅本地读取。导出结果包含原文及来源，请留意隐私。","仅在开始监听后读取所选来源。"}[n]);
 }
 static void Init(){
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Shell.xaml"))w=(Window)XamlReader.Load(s);
  lines=Get<ListBox>("Lines");titles=Get<ListBox>("Titles");
  for(int i=0;i<3;i++){
   int j=i;Btn(nav[i]).Click+=delegate{Page(j);};
   lines.Items.Add(new ListBoxItem());
  }
  Btn("TranslatePage").Click+=delegate{Page(3);};Btn("Demo").Click+=delegate{Page(1,true);};
  SetupLive();SetupOverlay();SetupPatch();SetupProof();SetupExtraction();SetupRenpy();SetupLibrary();SetupLauncher();lines.SelectionChanged+=delegate{
   if(lines.SelectedIndex<0)return;
   if(row>=0){Capture();Save();}
   row=lines.SelectedIndex;
   Get<TextBlock>("Original").Text=source[row];Box("Draft").Text=p.Draft[row];Refresh();
  };
  Btn("Next").Click+=delegate{
   Capture();Refresh();if(Save()&&row<2)lines.SelectedIndex=row+1;
  };
  Btn("Lock").Click+=delegate{Capture();p.Locked[row]=!p.Locked[row];Refresh();Save();};
  Btn("MtEn").Click+=delegate{try{Offline.Install(false);}catch(Exception e){Say(e.Message);}};
  Btn("MtJa").Click+=delegate{try{Offline.Install(true);}catch(Exception e){Say(e.Message);}};
  Get<ComboBox>("Protocol").SelectionChanged+=delegate{
   var mode=Get<ComboBox>("Protocol").SelectedIndex;
   Get<Expander>("CloudSettings").IsExpanded=mode<3;
   Get<TextBlock>("AddressHint").Text=mode>=3?"离线模式 · 无需密钥，忽略下方服务配置和提示词":"服务地址示例  "+new[]{"https://api.deepseek.com","https://api.anthropic.com/v1","https://generativelanguage.googleapis.com/v1beta"}[mode];
  };
  Get<ComboBox>("Protocol").SelectedIndex=p.Protocol;Box("Backup").Text=p.BackupModel;Box("Limit").Text=p.RequestLimit.ToString();Box("Url").Text=p.Url;Box("Model").Text=p.Model;Box("Prompt").Text=p.Prompt;
  Btn("Save").Click+=delegate{Configure();};
  Get<PasswordBox>("Key").PasswordChanged+=delegate{if(Get<PasswordBox>("Key").Password.Length>0)Get<CheckBox>("ClearKey").IsChecked=false;};
  Btn("Test").Click+=async delegate{await Translate(true,false);};
  Btn("Go").Click+=async delegate{await Translate(false,false);};
  Btn("Manual").Click+=async delegate{await Translate(false,true);};
  Box("Input").TextChanged+=delegate{Box("Output").Clear();};
  w.Closing+=(s,e)=>{Flush();if(busy){stop=true;Say("等待当前请求结束后再退出。");e.Cancel=true;return;}if(!Checkpoint()){e.Cancel=true;return;}
   if(running.Count>0)Tick();
   if(running.Count>0){
    if(MessageBox.Show("退出助手将停止计时，游戏继续运行。仍要退出吗？","VNTranslate",MessageBoxButton.YesNo)!=MessageBoxResult.Yes){e.Cancel=true;return;}
    Tick();
   }
   Capture();if(!Save())e.Cancel=MessageBox.Show("保存失败，仍要退出吗？","VNTranslate",MessageBoxButton.YesNo)!=MessageBoxResult.Yes;};
  w.SourceInitialized+=delegate{RegisterGlobalHotkeys();};
  w.PreviewKeyDown+=(s,e)=>{
   if(e.Key==System.Windows.Input.Key.F8&&!registeredHotkeys.Contains(HK_DUAL)){ToggleDual();e.Handled=true;}
   if(e.Key==System.Windows.Input.Key.F9&&!registeredHotkeys.Contains(HK_PAUSE)){Page(5);Box("LiveTarget").Focus();e.Handled=true;}
   if(e.Key==System.Windows.Input.Key.F10&&!registeredHotkeys.Contains(HK_OVERLAY)){Floating();e.Handled=true;}
  };
  w.Closed+=delegate{UnregisterGlobalHotkeys();StopLive();HookEngine.Stop();FlushSession();if(fastOverlay!=null){SaveOverlayBounds();fastOverlay.Close();}if(overlay!=null){SaveOverlayBounds();overlay.Close();}Japanese.Close();RapidOcr.Close();};lines.SelectedIndex=0;ListGames();Page(0);
 }
 static bool IsLowIntegrity(){
  IntPtr tok=IntPtr.Zero;IntPtr buf=IntPtr.Zero;
  try{
   if(!OpenProcessToken(System.Diagnostics.Process.GetCurrentProcess().Handle,8,out tok))return false;
   int len=0;GetTokenInformation(tok,25,IntPtr.Zero,0,out len);
   if(len<=0)return false;
   buf=Marshal.AllocHGlobal(len);
   if(!GetTokenInformation(tok,25,buf,len,out len))return false;
   IntPtr sid=Marshal.ReadIntPtr(buf);
   int cnt=Marshal.ReadByte(sid,1);
   int il=Marshal.ReadInt32(sid,8+4*(cnt-1));
   return il<0x2000;
  }catch{return false;}
  finally{if(buf!=IntPtr.Zero)Marshal.FreeHGlobal(buf);if(tok!=IntPtr.Zero)CloseHandle(tok);}
 }
 [DllImport("advapi32.dll",SetLastError=true)] static extern bool OpenProcessToken(IntPtr h,uint acc,out IntPtr tok);
 [DllImport("advapi32.dll",SetLastError=true)] static extern bool GetTokenInformation(IntPtr tok,int cls,IntPtr info,int len,out int ret);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
 [STAThread] static int Main(string[] args){
  EnsureTls();
  bool test=args.Length>0&&args[0]=="--test";
  try{
   if(!test){
    bool first;instance=new System.Threading.Mutex(true,"Local\\VNTranslate.Desktop",out first);
    if(instance==null||!first){MessageBox.Show("VNTranslate 已在运行。");return 0;}
   }
   if(test)file=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString(),"test.xml");
   var app=new Application();Load();Init();
   if(!test&&IsLowIntegrity()){
    string warn="检测到当前程序正以低完整性级别运行（常见于从受沙盒保护的仓库 dist\\ 目录直接启动），无法写入 %LOCALAPPDATA%\\VNTranslate 下的配置与 SQLite 缓存。\n请使用安装版（%LOCALAPPDATA%\\Programs\\VNTranslate）或将便携包解压至普通目录后再启动。";
    Say(warn.Replace("\n"," "));
    MessageBox.Show(warn,"VNTranslate 权限提示",MessageBoxButton.OK,MessageBoxImage.Warning);
   }
   if(test){
    w.Show();p.Games.Add("sample.exe");ListGames();Page(1);Box("Draft").Text="测试";
    Btn("Lock").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    lines.SelectedIndex=1;Page(2);Box("Model").Text="local";
    Btn("Save").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Page(3);Box("Input").Text="it's 雨。";
    Box("Output").Text="下雨了。";Translate(false,true).Wait();Box("Output").Clear();Translate(false,false).Wait();
    if(Box("Output").Text!="下雨了。")return 3;
    if(args.Length==2){
     var settings=new Profile{Url=args[1],Model="local",Secret=Protect("demo-key",args[1])};
     System.Threading.SynchronizationContext.SetSynchronizationContext(null);
     Request(settings,"",true).GetAwaiter().GetResult();
     string result=Request(settings,"こんにちは",false).GetAwaiter().GetResult();
     if(result!="你好")return 4;
     Memory.Access(Database,settings,"こんにちは",result);
     if(Memory.Access(Database,settings,"こんにちは",null)!=result)return 5;
     try{Request(settings,"",true).GetAwaiter().GetResult();return 6;}
     catch(Exception error){if(!error.Message.Contains("401"))throw;}
     for(int mode=1;mode<=2;mode++){
      settings.Protocol=mode;
      if(Request(settings,"test",false).GetAwaiter().GetResult()!="ok")return 7;
      if(RequestStream(settings,"test",null,System.Threading.CancellationToken.None).GetAwaiter().GetResult()!="ok")return 9;
     }
     settings.Protocol=0;settings.BackupModel="reserve";
     if(Request(settings,"fallback",false).GetAwaiter().GetResult()!="ok")return 8;
    }
    w.Close();p=new Profile();Load();
    return p.Games.Count==1&&p.Locked[0]&&p.Draft[0]=="测试"&&p.Model=="local"?0:2;
   }
   return app.Run(w);
  }catch(Exception ex){if(test)File.WriteAllText("test-error.log",ex.ToString());else MessageBox.Show(ex.Message+"\n配置路径："+file);return 1;}
 }
}
