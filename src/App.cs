using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Xml.Serialization;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;

public class Profile {
 public bool OverlayClickThrough,SkipLiveConfirm,OverlayAutoFont=true,FastMtEnabled,SmartRole=true,UseStream=true;
 public int FastMtEngine,SourceLang,TargetLang,LangConfigured,OnlineMtSub=1,RequestTimeoutSec=60,DsSeparated;
 public double Temperature=0.2;
 public double OverlayFontSize=21,OverlayOpacity=0.80,OverlayLeft=double.NaN,OverlayTop=double.NaN,OverlayWidth=760,OverlayHeight=155;
 public double FastLeft=double.NaN,FastTop=double.NaN,FastWidth=660,FastHeight=115;
 public bool LibraryList;public int Order;
 public List<PlayRecord> Stats=new List<PlayRecord>();
 public List<string> Games=new List<string>();
 [XmlIgnore] public string MemoryScope="";
 [XmlIgnore] public string CacheKeyPrefix="";
 public Profile TranslationProfile(string prompt){
  int sl=Lang.ClampSrc(SourceLang),dl=Lang.ClampDst(TargetLang);
  int effSrc=sl;
  if(LangConfigured==0&&Protocol==3&&sl==0)effSrc=2;
  else if(LangConfigured==0&&Protocol==4&&sl==0)effSrc=1;
  bool off=Protocol==3||Protocol==4;
  bool mt=Protocol>=5&&Protocol<=9;
  string pairPrefix=Lang.IsDefaultToZh(sl,dl)?"":(Lang.PairKey(sl,dl)+"|");
  string outUrl=Url,outModel=Model,outSecret=Secret,outBackup=BackupModel,outCachePrefix=pairPrefix;
  if(Protocol==10){
   outUrl=String.IsNullOrWhiteSpace(DsUrl)?"https://api.deepseek.com":DsUrl;
   outModel=String.IsNullOrWhiteSpace(DsModel)?"deepseek-flash":DsModel;
   outSecret=DsSecret;outBackup=DsBackupModel;
  }else if(off){
   outUrl="offline://argos";outSecret="";outBackup="";outCachePrefix="";
   if(Lang.IsDefaultToZh(sl,dl))outModel=Protocol==4?"ja-en-zh":(effSrc==1?"ja-en-zh":"en-zh");
   else outModel=Lang.PairKey(effSrc,dl);
  }else if(mt){
   string tag=Protocol==5?"google":Protocol==6?"mymemory":Protocol==7?"deepl":Protocol==8?"libre":("pymt:"+OnlineMt.SubEngineId(OnlineMtSub));
   if(Protocol==7){outUrl=DeepLUrl??"";outSecret=DeepLSecret??"";}
   else if(Protocol==8){outUrl=String.IsNullOrWhiteSpace(LibreUrl)?"http://127.0.0.1:5000":LibreUrl;outSecret=LibreSecret??"";}
   else if(Protocol==9&&OnlineMt.SubEngineId(OnlineMtSub)=="libre"){outUrl=LibreUrl??"";outSecret=LibreSecret??"";}
   else{outUrl="mt://"+tag;outSecret="";}
   outBackup="";outCachePrefix=Lang.PairKey(sl,dl)+"|";
   outModel=tag;
  }
  return new Profile{
   Url=outUrl,Protocol=Protocol,BackupModel=outBackup,Model=outModel,Secret=outSecret,
   DsUrl=DsUrl,DsModel=DsModel,DsBackupModel=DsBackupModel,DsSecret=DsSecret,
   DeepLUrl=DeepLUrl,DeepLSecret=DeepLSecret,LibreUrl=LibreUrl,LibreSecret=LibreSecret,DsSeparated=1,
   MemoryScope=MemoryScope,CacheKeyPrefix=outCachePrefix,Prompt=prompt,SourceLang=effSrc,TargetLang=dl,LangConfigured=1,
   OnlineMtSub=OnlineMtSub,Temperature=Temperature,RequestTimeoutSec=RequestTimeoutSec,UseStream=UseStream
  };
 }
 public string BackupModel="";public int Protocol;
 public string GlobalTerms="";
 public int RequestLimit=0;
 public string Secret="",Url="",Model="",Prompt="译为自然的简体中文，保留变量和控制符。";
 public string DsUrl="https://api.deepseek.com",DsModel="deepseek-flash",DsBackupModel="",DsSecret="";
 public string DeepLUrl="",DeepLSecret="",LibreUrl="http://127.0.0.1:5000",LibreSecret="";
 public string[] Draft=new string[0];
 public bool[] Locked=new bool[0];
}
partial class App {
 internal static bool IsOfflineProtocol(int proto){return proto==3||proto==4;}
 internal static bool IsOnlineMtProtocol(int proto){return proto>=5&&proto<=9;}
 internal static bool IsLlmProtocol(int proto){return proto==0||proto==1||proto==2||proto==10;}
 internal static string ProtocolShortLabel(int proto){
  if(proto==10)return "DeepSeek · "+(String.IsNullOrWhiteSpace(p.DsModel)?"deepseek-flash":p.DsModel);
  if(proto==3||proto==4)return "离线 · Argos "+Lang.PairLabel(p.SourceLang,p.TargetLang);
  if(proto==5)return "Google 翻译 · "+Lang.PairLabel(p.SourceLang,p.TargetLang);
  if(proto==6)return "MyMemory · "+Lang.PairLabel(p.SourceLang,p.TargetLang);
  if(proto==7)return "DeepL API · "+Lang.PairLabel(p.SourceLang,p.TargetLang);
  if(proto==8)return "LibreTranslate · "+Lang.PairLabel(p.SourceLang,p.TargetLang);
  if(proto==9)return "Py扩展("+OnlineMt.SubEngineId(p.OnlineMtSub)+") · "+Lang.PairLabel(p.SourceLang,p.TargetLang);
  return String.IsNullOrWhiteSpace(p.Model)?"未选择模型":p.Model;
 }
 static System.Threading.Mutex instance;
 static Window w;
 static Profile p=new Profile();
 static string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VNTranslate","profile.xml");
 static XmlSerializer xml=new XmlSerializer(typeof(Profile));
 static T Get<T>(string name) where T:class {return (T)w.FindName(name);}
 static TextBox Box(string n){return Get<TextBox>(n);}
 static Button Btn(string n){return Get<Button>(n);}
 static void Say(string s){PushLog(s);}
 static ListBox titles;
 static bool Save(){
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(file));
   string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
    using(var stream=new FileStream(tmp,FileMode.CreateNew))xml.Serialize(stream,p);
    if(File.Exists(file))File.Replace(tmp,file,file+".bak");else File.Move(tmp,file);
   }finally{if(File.Exists(tmp))File.Delete(tmp);}
  }catch(Exception e){try{Say("保存失败，请检查目录权限。"+e.Message);}catch{}return false;}
  try{Say("已保存到本机");}catch{}
  return true;
 }
 static void Load(){
  if(File.Exists(file))using(var stream=File.OpenRead(file))p=(Profile)xml.Deserialize(stream);
  if(p.LangConfigured==0){
   if(p.Protocol==3){p.SourceLang=2;p.TargetLang=0;}
   else if(p.Protocol==4){p.Protocol=3;p.SourceLang=1;p.TargetLang=0;}
  }
  if(p.Protocol==4){p.Protocol=3;p.SourceLang=1;p.TargetLang=0;}
  if(p.DsSeparated==0){
   if((p.Url??"").IndexOf("deepseek",StringComparison.OrdinalIgnoreCase)>=0){
    p.DsUrl=p.Url;
    if(!String.IsNullOrWhiteSpace(p.Model))p.DsModel=p.Model;
    p.DsBackupModel=p.BackupModel??"";
    p.DsSecret=p.Secret??"";
    if(p.Protocol==0)p.Protocol=10;
    p.Url="";p.Model="";p.BackupModel="";p.Secret="";
   }
   p.DsSeparated=1;
  }
  if(String.IsNullOrWhiteSpace(p.DsUrl))p.DsUrl="https://api.deepseek.com";
  if(String.IsNullOrWhiteSpace(p.DsModel))p.DsModel="deepseek-flash";
  if(p.LibreUrl==null)p.LibreUrl="http://127.0.0.1:5000";
  if(p.DeepLUrl==null)p.DeepLUrl="";
  p.SourceLang=Lang.ClampSrc(p.SourceLang);
  p.TargetLang=Lang.ClampDst(p.TargetLang);
  if(p.OnlineMtSub<0||p.OnlineMtSub>=OnlineMt.SubEngines.Length)p.OnlineMtSub=1;
  if(p.FastMtEngine<0||p.FastMtEngine>2)p.FastMtEngine=0;
  if(p.RequestTimeoutSec<5||p.RequestTimeoutSec>180)p.RequestTimeoutSec=60;
  if(Double.IsNaN(p.Temperature)||p.Temperature<0||p.Temperature>1.5)p.Temperature=0.2;
 }
 static void ListGames(){LibraryList();}
 static string[] nav={"Library","ExtractPage","ProjectPage","Review","PackPage","LivePage","Settings"};
 static string[] panels={"Games","ExtractionPanel","ProjectPanel","ProofPanel","PackPanel","LiveScroll","ConfigScroll"};
 static void Page(int n,bool promptSave=true){
  if(currentPage==6&&n!=6&&promptSave&&settingsDirty&&!ConfirmDiscardSettings())return;
  if(focus!=null){
   Flush();
   if(projectFile!=null&&!Checkpoint())return;
   if(currentPage==3&&proof!=null){savedProofSource=proof.ItemsSource;savedProofIndex=proof.SelectedIndex;savedProofOwner=current;}
   focus=null;
  }else if(currentPage==3&&n!=3&&proof!=null&&proof.ItemsSource!=null){
   savedProofSource=proof.ItemsSource;savedProofIndex=proof.SelectedIndex;savedProofOwner=current;
  }
  currentPage=n;
  for(int i=0;i<nav.Length;i++){
   Get<FrameworkElement>(panels[i]).Visibility=i==n?Visibility.Visible:Visibility.Collapsed;
   Btn(nav[i]).Background=new System.Windows.Media.SolidColorBrush(i==n?System.Windows.Media.Color.FromRgb(31,78,119):System.Windows.Media.Color.FromRgb(12,21,34));
  }
  if(n==2){
   bool hasSaved=current!=null&&current.Rows.Count>0&&projectFile!=null;
   var qte=w.FindName("QuickTranslateExpander") as Expander;
   if(qte!=null)qte.IsExpanded=!hasSaved;
   var qth=w.FindName("QuickTranslateHint") as TextBlock;
   if(qth!=null)qth.Text=hasSaved?"已加载工程：需要单句试译可点击展开":"未加载工程：可直接在此单句翻译，或导入/打开工程执行自动批量翻译";
   SyncQuickSelectors();RefreshBatchScopes();UpdateProofBatchSummary();RefreshStagePanels();
  }
  if(n==3){
   bool hasRows=current!=null&&current.Rows.Count>0;
   if(hasRows){
    var dce=w.FindName("DualCandExpander") as Expander;if(dce!=null)dce.IsExpanded=dualCandPrefExpanded;
    bool sameOwner=Object.ReferenceEquals(savedProofOwner,current);
    if(!sameOwner){savedProofSource=null;savedProofIndex=-1;}
    if(proof!=null&&proof.ItemsSource==null&&savedProofSource!=null){
     proof.ItemsSource=savedProofSource;
     if(savedProofIndex>=0&&savedProofIndex<proof.Items.Count)proof.SelectedIndex=savedProofIndex;
     else if(proof.Items.Count>0)proof.SelectedIndex=0;
     if(proof.SelectedItem!=null)proof.ScrollIntoView(proof.SelectedItem);
     ShowProof();
    }else if(proof!=null&&proof.ItemsSource==null||!sameOwner)FilterProof();
    else if(proof!=null){
     proof.Items.Refresh();
     if(savedProofIndex>=0&&savedProofIndex<proof.Items.Count)proof.SelectedIndex=savedProofIndex;
     else if(proof.SelectedIndex<0&&proof.Items.Count>0)proof.SelectedIndex=0;
     ShowProof();
    }
   }else{
    if(proof!=null)proof.ItemsSource=null;
    savedProofSource=null;savedProofIndex=-1;savedProofOwner=null;
    focus=null;ShowProof();
    var cnt=Get<TextBlock>("ProofCount");
    if(cnt!=null)cnt.Text="未加载工程";
   }
   UpdateWorkflowBanner();
  }
  if(n==1||n==4){RefreshStagePanels();UpdateWorkflowBanner();}
  if(n==5){UpdateLiveQuickWarn();UpdateLiveEditPauseBadge();}
  if(n==6){RefreshEngineStatus();UpdateSettingsDirtyUi();}
  Get<TextBlock>("Heading").Text=Btn(nav[n]).Tag.ToString();UpdateModelBadge();UpdateContextBar();
  string trHint=IsOfflineProtocol(p.Protocol)?("离线翻译 · Argos（"+Lang.PairLabel(p.SourceLang,p.TargetLang)+"）"):
   IsOnlineMtProtocol(p.Protocol)?("在线翻译引擎 · "+ProtocolShortLabel(p.Protocol)):
   p.Protocol==10?("缓存未命中时将发送至 DeepSeek · "+p.DsUrl+" · "+p.DsModel):
   ("缓存未命中时将发送原文和翻译偏好至 "+(p.Url==""?"尚未配置的服务，请先保存设置":p.Url+" · "+p.Model));
  string curSec=p.Protocol==10?p.DsSecret:p.Protocol==7?p.DeepLSecret:p.Protocol==8?p.LibreSecret:p.Secret;
  Say(new[]{
   "双击启动游戏。移出列表会保留历史时长，不删除游戏文件。",
   "本地归档浏览与解包：支持 XP3（含加密）/ZIP 等、GARbro 方案库与明文脚本搜索。",
   "统一管理工程、术语、范围自动批量翻译与单句即时翻译。"+trHint,
   (current!=null&&current.Rows.Count>0&&projectFile==null?"当前为未保存内存工程（Ctrl+S 保存到磁盘）；":"")+"支持 Ctrl+Enter 下一条 · Ctrl+L 锁定 · Alt+↑/↓ 切行 · Alt+1/2 采纳候选。",
   "建议先运行「全量预检（只读）」，再执行扁平 XP3 回读校验导出或明文还原验证。",
   "仅在开始监听后读取所选来源。",
   String.IsNullOrEmpty(curSec)?"当前通道尚未保存密钥":"当前通道已保存密钥"
  }[n]);
 }
 static System.Windows.Media.ImageSource cachedAppIcon;
 internal static System.Windows.Media.ImageSource AppIconImage {
  get{
   if(cachedAppIcon!=null)return cachedAppIcon;
   try{
    using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("app-icon.png")){
     if(s==null)return null;
     var bmp=new System.Windows.Media.Imaging.BitmapImage();
     bmp.BeginInit();bmp.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
     bmp.StreamSource=s;bmp.EndInit();bmp.Freeze();
     cachedAppIcon=bmp;
    }
   }catch{}
   return cachedAppIcon;
  }
 }
 internal static void ApplyAppIcon(Window target){
  if(target==null)return;
  var ic=AppIconImage;
  if(ic!=null)target.Icon=ic;
 }
 static void Init(){
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Shell.xaml"))w=(Window)XamlReader.Load(s);
  ApplyAppIcon(w);
  var brandIcon=w.FindName("BrandIcon") as Image;if(brandIcon!=null)brandIcon.Source=AppIconImage;
  titles=Get<ListBox>("Titles");
  foreach(int j in new[]{0,2,3,4,6}){int idx=j;Btn(nav[idx]).Click+=delegate{Page(idx);};}
  SetupLive();SetupOverlay();SetupPatch();SetupWorkflowOrchestrator();SetupProof();SetupExtraction();SetupRenpy();SetupLibrary();SetupLauncher();SetupSettingsUi();SetupWorkflowWizard();SetupStageWorkbench();SetupDevUx();
  Btn("Save").Click+=delegate{Configure();};
  Get<PasswordBox>("Key").PasswordChanged+=delegate{if(Get<PasswordBox>("Key").Password.Length>0)Get<CheckBox>("ClearKey").IsChecked=false;};
  Btn("Test").Click+=async delegate{await Translate(true,false);};
  Btn("Go").Click+=async delegate{await Translate(false,false);};
  Btn("Manual").Click+=async delegate{await Translate(false,true);};
  w.Closing+=(s,e)=>{Flush();if(busy){stop=true;if(batchCancel!=null)batchCancel.Cancel();Say("等待当前请求结束后再退出。");e.Cancel=true;return;}if(!ConfirmUnsavedProject()){e.Cancel=true;return;}if(settingsDirty&&!ConfirmDiscardSettings()){e.Cancel=true;return;}
   if(running.Count>0)Tick();
   if(running.Count>0){
    if(MessageBox.Show("退出助手将停止计时，游戏继续运行。仍要退出吗？","VNTranslate",MessageBoxButton.YesNo)!=MessageBoxResult.Yes){e.Cancel=true;return;}
    Tick();
   }
   if(!Save())e.Cancel=MessageBox.Show("保存失败，仍要退出吗？","VNTranslate",MessageBoxButton.YesNo)!=MessageBoxResult.Yes;};
  w.SourceInitialized+=delegate{RegisterGlobalHotkeys();};
  w.PreviewKeyDown+=(s,e)=>{
   if(e.Key==System.Windows.Input.Key.F8&&!registeredHotkeys.Contains(HK_DUAL)){ToggleDual();e.Handled=true;}
   if(e.Key==System.Windows.Input.Key.F9&&!registeredHotkeys.Contains(HK_PAUSE)){Page(5);Box("LiveTarget").Focus();e.Handled=true;}
   if(e.Key==System.Windows.Input.Key.F10&&!registeredHotkeys.Contains(HK_OVERLAY)){Floating();e.Handled=true;}
  };
  w.Closed+=delegate{UnregisterGlobalHotkeys();StopLive();HookEngine.Stop();FlushSession();if(fastOverlay!=null){SaveOverlayBounds();fastOverlay.Close();}if(overlay!=null){SaveOverlayBounds();overlay.Close();}Japanese.Close();RapidOcr.Close();};ListGames();Page(0);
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
   var app=new Application();
   SplashWindow splash=null;
   DateTime splashStart=DateTime.UtcNow;
   if(!test){
    splash=new SplashWindow();
    splash.Show();
    splash.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.Render,new Action(delegate{}));
    splash.SetStatus("正在读取本机配置…");
   }
   try{
    Load();
    if(splash!=null)splash.SetStatus("正在加载工作台界面…");
    Init();
    if(splash!=null)splash.WaitMinimumAndFadeOut(splashStart,w,1150);
   }finally{
    if(splash!=null){try{splash.Close();}catch{}}
   }
   if(!test&&IsLowIntegrity()){
    string warn="检测到当前程序正以低完整性级别运行（常见于从受沙盒保护的仓库 dist\\ 目录直接启动），无法写入 %LOCALAPPDATA%\\VNTranslate 下的配置与 SQLite 缓存。\n请使用安装版（%LOCALAPPDATA%\\Programs\\VNTranslate）或将便携包解压至普通目录后再启动。";
    Say(warn.Replace("\n"," "));
    MessageBox.Show(warn,"VNTranslate 权限提示",MessageBoxButton.OK,MessageBoxImage.Warning);
   }
   if(test){
    w.Show();p.Games.Add("sample.exe");ListGames();
    Page(6);Box("Model").Text="local";
    Btn("Save").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    Page(2);Box("Input").Text="it's 雨。";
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
    return p.Games.Count==1&&p.Model=="local"?0:2;
   }
   app.MainWindow=w;
   return app.Run();
  }catch(Exception ex){if(test){try{File.WriteAllText(Path.Combine(Path.GetTempPath(),"VNTranslate-test-"+Guid.NewGuid().ToString("N")+".log"),ex.GetType().Name+"\n"+ex.StackTrace);}catch{}}else MessageBox.Show(ex.Message+"\n配置路径："+file);return 1;}
 }
}
