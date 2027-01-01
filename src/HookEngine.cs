using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

public class HookThread {
 public string Key {get;set;}
 public string Handle {get;set;}
 public string Name {get;set;}
 public string HookCode {get;set;}
 public string Context {get;set;}
 public string LastText {get;set;}
 public int Count {get;set;}
 public DateTime UpdatedUtc {get;set;}
 internal HookThread Copy(){return (HookThread)MemberwiseClone();}
}

static class HookEngine {
 static readonly string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VNTranslate","hook","textractor","Textractor");
 static readonly Regex lineRx=new Regex(@"^\[([^:\]]+):([^:\]]+):([^:\]]+):([^:\]]+):([^:\]]+):([^:\]]+):([^\]]+)\]\s?(.*)$");
 static readonly object gate=new object();
 static Process proc;
 static StreamWriter input;
 static int attachedPid;
 static string attachedExe;
 public static readonly Dictionary<string,HookThread> Threads=new Dictionary<string,HookThread>();
 public static bool Installed {get{return File.Exists(Path.Combine(root,"x86","TextractorCLI.exe"));}}
 public static bool Running {get{lock(gate)return proc!=null&&!proc.HasExited;}}
 public static DateTime AttachedUtc {get;private set;}
 public static string Status {get;private set;}
 public static event Action<HookThread,string> TextReceived;
 public static bool Is64BitExe(string exePath){
  using(var fs=File.OpenRead(exePath))
  using(var br=new BinaryReader(fs)){
   if(fs.Length<64||br.ReadUInt16()!=0x5A4D)throw new IOException("无效的 DOS 文件头");
   fs.Seek(0x3C,SeekOrigin.Begin);
   int peOff=br.ReadInt32();
   if(peOff<64||peOff>fs.Length-6)throw new IOException("PE 偏移越界");
   fs.Position=peOff;
   if(br.ReadUInt32()!=0x4550)throw new IOException("无效 PE 签名");
   ushort mach=br.ReadUInt16();
   return mach==0x8664;
  }
 }
 public static string CliPathFor(string exePath){
  string arch=Is64BitExe(exePath)?"x64":"x86";
  return Path.Combine(root,arch,"TextractorCLI.exe");
 }
 public static bool SplitInlineSpeaker(string raw,out string speaker,out string dialogue){
  speaker="";dialogue=(raw??"").Trim();
  if(dialogue.Length<3)return false;
  // Pattern 1: Name「...」 or Name『...』 (e.g. Kirikiri/KAG GetTextExtentPoint32W: Yuma「Hello!」)
  var m=Regex.Match(dialogue,@"^([A-Za-z\u3040-\u9fff][\w\u3040-\u9fff \t\-·]{0,20}?)\s*([「『].+)$");
  if(m.Success){
   string pre=m.Groups[1].Value.Trim();
   if(pre.Length>=1&&pre.Length<=20&&!Regex.IsMatch(pre,@"[.!?。！？,，;；]")){
    speaker=pre;dialogue=m.Groups[2].Value.Trim();return true;
   }
  }
  // Pattern 2: [Name]「...」 or 【Name】...
  m=Regex.Match(dialogue,@"^(?:\[([^\[\]]{1,20})\]\s*([「『].+)|【([^【】]{1,20})】\s*(.+))$");
  if(m.Success){
   speaker=String.IsNullOrEmpty(m.Groups[1].Value)?m.Groups[3].Value.Trim():m.Groups[1].Value.Trim();
   dialogue=String.IsNullOrEmpty(m.Groups[2].Value)?m.Groups[4].Value.Trim():m.Groups[2].Value.Trim();
   return true;
  }
  return false;
 }
 public static int ScoreThread(HookThread t){
  if(t==null||String.IsNullOrWhiteSpace(t.LastText))return -100;
  string s=t.LastText.Trim();
  int score=0;
  if(Regex.IsMatch(t.Name,@"^KiriKiri1$",RegexOptions.IgnoreCase))score+=50;
  else if(Regex.IsMatch(t.Name,@"TextOut|ExtTextOut|DrawText|KAG|KiriKiriZ",RegexOptions.IgnoreCase))score+=35;
  else if(Regex.IsMatch(t.Name,@"^KiriKiri2$",RegexOptions.IgnoreCase))score+=15;
  else if(Regex.IsMatch(t.Name,@"GetTextExtentPoint",RegexOptions.IgnoreCase))score+=10;
  if(s.Contains("「")||s.Contains("」")||s.Contains("『")||s.Contains("』"))score+=40;
  if(s.Contains(" ")&&s.Length>=10&&s.Length<=280)score+=15;
  if(Regex.IsMatch(s,@"[.!?。！？…]$"))score+=10;
  if(Regex.IsMatch(s,@"\\|/|\.xp3|\.ks|\.tjs|\.png|^[0-9A-Fa-f]{6,}$|="))score-=60;
  if(s.Length<6||s.Length>400)score-=25;
  return score;
 }
 static string TryCollapseCharEchoK(string s,int k){
  if(s.Length<k*3)return null;
  var sb=new StringBuilder(s.Length/k+2);
  var uniq=new HashSet<char>();
  int i=0,groups=0;
  while(i<s.Length){
   char c=s[i];
   if(c==' '||c=='\t'){
    int n=0;while(i<s.Length&&s[i]==c&&n<k){i++;n++;}
    sb.Append(c);continue;
   }
   if(i+k>s.Length)return null;
   for(int j=1;j<k;j++)if(s[i+j]!=c)return null;
   sb.Append(c);uniq.Add(c);groups++;i+=k;
  }
  bool bracketed=(s[0]=='「'||s[0]=='『')&&(s[s.Length-1]=='」'||s[s.Length-1]=='』');
  if((groups>=4&&uniq.Count>=3)||(groups>=3&&uniq.Count>=3&&bracketed))return sb.ToString();
  return null;
 }
 public static string CollapseWholeEcho(string raw){
  if(String.IsNullOrEmpty(raw))return raw;
  string s=raw.Trim();
  foreach(int k in new[]{4,3,2}){
   if(s.Length<k*2||s.Length%k!=0)continue;
   int unit=s.Length/k;
   string first=s.Substring(0,unit);
   bool ok=true;
   for(int i=1;i<k;i++){
    if(String.CompareOrdinal(s,i*unit,first,0,unit)!=0){ok=false;break;}
   }
   if(!ok)continue;
   if(first.Distinct().Count()<2)continue;
   if(k>=3||unit>=3||first.StartsWith("「")||first.StartsWith("『")||Regex.IsMatch(first,@"[\u3040-\u9fff]"))return first;
  }
  return s;
 }
 public static string CollapseCharEcho(string raw){
  if(String.IsNullOrEmpty(raw))return raw;
  string s=raw.Trim();
  foreach(int k in new[]{4,3,2}){
   string res=TryCollapseCharEchoK(s,k);
   if(res!=null)return res;
  }
  return CollapseWholeEcho(s);
 }
 public static HookThread ParseLine(string raw){
  if(String.IsNullOrEmpty(raw))return null;
  var m=lineRx.Match(raw);
  if(!m.Success)return null;
  string handle=m.Groups[1].Value;
  string pid=m.Groups[2].Value;
  string ctx=m.Groups[4].Value;
  string name=m.Groups[6].Value;
  string code=m.Groups[7].Value;
  string text=CollapseCharEcho(m.Groups[8].Value);
  // Filter internal Textractor Console and Clipboard noise threads
  if(pid=="0"||name=="Console"||name=="Clipboard")return null;
  if(String.IsNullOrWhiteSpace(text))return null;
  return new HookThread{
   Handle=handle,Name=name,HookCode=code,Context=ctx,
   Key=name+"|"+code+"|"+ctx,LastText=text.Trim(),Count=1,UpdatedUtc=DateTime.UtcNow
  };
 }
 public static void Attach(string gameExe){
  if(!Installed)throw new IOException("未安装 HOOK 组件，请运行 scripts/install-hook.ps1。");
  using(var game=GameCapture.FindCached(gameExe)){
   if(game==null)throw new IOException("请先启动目标游戏，再启动 HOOK 监听。");
   int pid=game.Id;
   lock(gate){
    if(proc!=null&&!proc.HasExited&&attachedPid==pid)return;
    StopLocked();
    string cli=CliPathFor(gameExe);
    if(!File.Exists(cli))throw new IOException("缺少对应位宽的 TextractorCLI.exe："+cli);
    Threads.Clear();
    var psi=new ProcessStartInfo{
     FileName=cli,
     WorkingDirectory=Path.GetDirectoryName(cli),
     UseShellExecute=false,
     CreateNoWindow=true,
     RedirectStandardInput=true,
     RedirectStandardOutput=true,
     RedirectStandardError=true,
     StandardOutputEncoding=new UnicodeEncoding(false,false)
    };
    var p=new Process{StartInfo=psi};
    p.OutputDataReceived+=(s,e)=>{
     if(String.IsNullOrEmpty(e.Data))return;
     var parsed=ParseLine(e.Data);
     if(parsed==null)return;
     HookThread stored;
     lock(gate){
      if(!Threads.TryGetValue(parsed.Key,out stored)){
       Threads[parsed.Key]=parsed;stored=parsed;
      }else{
       stored.Handle=parsed.Handle;stored.LastText=parsed.LastText;
       stored.Count++;stored.UpdatedUtc=parsed.UpdatedUtc;
      }
      stored=stored.Copy();
     }
     var handler=TextReceived;
     if(handler!=null)handler(stored,parsed.LastText);
    };
    p.ErrorDataReceived+=delegate{};
    if(!p.Start())throw new IOException("无法启动 TextractorCLI.exe。");
    p.BeginOutputReadLine();
    p.BeginErrorReadLine();
    proc=p;attachedPid=pid;attachedExe=gameExe;AttachedUtc=DateTime.UtcNow;
    input=new StreamWriter(p.StandardInput.BaseStream,new UnicodeEncoding(false,false)){AutoFlush=true};
    input.WriteLine("attach -P"+pid);
    Status="已附加 PID "+pid+"（"+(Is64BitExe(gameExe)?"x64":"x86")+"）";
   }
  }
 }
 public static void AddHookCode(string hookCode){
  if(String.IsNullOrWhiteSpace(hookCode))return;
  if(hookCode.IndexOfAny(new[]{'\r','\n','\0'})>=0)throw new ArgumentException("Hook 代码必须是单行");
  lock(gate){
   if(proc!=null&&!proc.HasExited&&input!=null&&attachedPid>0){
    input.WriteLine(hookCode.Trim()+" -P"+attachedPid);
   }
  }
 }
 static void StopLocked(){
  try{
   if(proc!=null&&!proc.HasExited&&input!=null&&attachedPid>0){
    input.WriteLine("detach -P"+attachedPid);
    proc.WaitForExit(400);
   }
  }catch{}
  try{if(input!=null)input.Dispose();}catch{}
  try{if(proc!=null&&!proc.HasExited){proc.Kill();proc.WaitForExit(1000);}}catch{}
  try{if(proc!=null)proc.Dispose();}catch{}
  input=null;proc=null;attachedPid=0;attachedExe=null;
  Status="未连接";
 }
 public static void Stop(){lock(gate){StopLocked();}}
 public static List<HookThread> Snapshot(){
  lock(gate){
   return Threads.Values.Select(x=>x.Copy()).OrderByDescending(x=>x.UpdatedUtc).ToList();
  }
 }
}

partial class App {
 static string hookTextKey,hookSpeakerKey,pendingHookText="",pendingHookSpeaker="";
 static bool hookAutoBound;
 static DispatcherTimer hookDebounce=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)};
 static bool hookWired;
 static bool IsHookMode {get{return streamPath=="HOOK";}}
 static void SetupHook(){
  if(hookWired)return;
  hookWired=true;
  HookEngine.TextReceived+=OnHookText;
  hookDebounce.Tick+=delegate{
   hookDebounce.Stop();
   if(!IsHookMode||paused||!hookListening)return;
   string rawTxt=GameCapture.Clean(pendingHookText);
   string spk=String.IsNullOrWhiteSpace(pendingHookSpeaker)?"":pendingHookSpeaker;
   pendingHookSpeaker="";
   // Inline speaker inside HOOK dialogue (e.g. Yuma「Hello!」) takes priority and avoids separate speaker thread doubling/noise
   string inlineSpk,dialogue;
   if(HookEngine.SplitInlineSpeaker(rawTxt,out inlineSpk,out dialogue)){
    spk=inlineSpk;rawTxt=dialogue;
   }
   string txt=OutlinedText.Normalize(rawTxt);
   if(String.IsNullOrWhiteSpace(txt))return;
   ClassifyAndApplySpeaker(txt,spk);
   DispatchLiveTranslate(txt,epoch);
  };
  Btn("HookMode").Click+=delegate{BindHookGame();};
  Btn("HookThreads").Click+=delegate{ShowHookThreads();};
 }
 static void BindHookGame(){
  if(fetching){LiveStatus("请等待当前请求结束。");return;}
  if(Selected==null){LiveStatus("请先在游戏库选择游戏。");return;}
  if(!HookEngine.Installed){ResetSourceView(null,"HOOK 未安装 · 未绑定来源");LiveStatus("未安装 HOOK 组件，请运行 scripts/install-hook.ps1。");return;}
  StopLive();ClearSession();ResetSpeaker();liveProfile=null;Box("LiveSource").Clear();Box("LiveTarget").Clear();HidePreviews();
  boundGame=Selected;streamPath="HOOK";RefreshSourceOptions();
  var rec=Stats(boundGame);
  hookTextKey=rec.HookTextKey;hookSpeakerKey=rec.HookSpeakerKey;hookAutoBound=false;
  Get<TextBlock>("StreamName").Text="HOOK 文本钩子 · "+GameTitle(rec)+(String.IsNullOrEmpty(hookTextKey)?"（自动探测正文线程中）":"（已记忆线程）");
  try{
   HookEngine.Attach(boundGame);
   bool lossy=(hookTextKey!=null&&(hookTextKey.IndexOf("GetTextExtentPoint",StringComparison.OrdinalIgnoreCase)>=0||hookTextKey.StartsWith("KiriKiri2|",StringComparison.OrdinalIgnoreCase)));
   string warn=lossy?" · 注意：当前线程在部分 KiriKiri2 游戏中会丢失双写字母和省略号（如 really→realy），建议在「选择 HOOK 线程」改用 KiriKiri1 线程":"";
   LiveStatus(HookEngine.Status+" · "+(String.IsNullOrEmpty(hookTextKey)?"推进一句对白将优先自动绑定无损线程，或点「选择 HOOK 线程」手选。":"已就绪，点「开始监听」即可。")+warn);
  }catch(Exception e){LiveStatus(e.Message);}
 }
 static void OnHookText(HookThread thread,string text){
  if(!IsHookMode||paused)return;
  int score=HookEngine.ScoreThread(thread);
  bool preferNow=score>=90;
  bool fallbackOk=String.IsNullOrEmpty(hookTextKey)&&score>=55&&(DateTime.UtcNow-HookEngine.AttachedUtc).TotalMilliseconds>=1500;
  bool upgradeLossy=hookAutoBound&&!String.IsNullOrEmpty(hookTextKey)&&(hookTextKey.IndexOf("GetTextExtentPoint",StringComparison.OrdinalIgnoreCase)>=0||hookTextKey.StartsWith("KiriKiri2|",StringComparison.OrdinalIgnoreCase))&&score>=100&&thread.Name.Equals("KiriKiri1",StringComparison.OrdinalIgnoreCase);
  // Prefer KiriKiri1/TextOut/ExtTextOut over early-firing lossy GetTextExtentPoint32W or KiriKiri2
  if((String.IsNullOrEmpty(hookTextKey)&&(preferNow||fallbackOk))||upgradeLossy){
   w.Dispatcher.BeginInvoke(new Action(delegate{
    if(boundGame==null)return;
    bool stillEmpty=String.IsNullOrEmpty(hookTextKey);
    bool stillUpgrade=hookAutoBound&&(hookTextKey.IndexOf("GetTextExtentPoint",StringComparison.OrdinalIgnoreCase)>=0||hookTextKey.StartsWith("KiriKiri2|",StringComparison.OrdinalIgnoreCase))&&score>=100&&thread.Name.Equals("KiriKiri1",StringComparison.OrdinalIgnoreCase);
    if(!stillEmpty&&!stillUpgrade)return;
    hookTextKey=thread.Key;hookAutoBound=true;Stats(boundGame).HookTextKey=thread.Key;Save();
    Get<TextBlock>("StreamName").Text="HOOK 文本钩子 · "+GameTitle(Stats(boundGame))+"（已自动绑定 "+thread.Name+"）";
    LiveStatus("已自动匹配无损正文线程："+thread.Name+"（如需更改请点「选择 HOOK 线程」）");
   }));
  }
  if(!hookListening)return;
  if(!String.IsNullOrEmpty(hookSpeakerKey)&&thread.Key==hookSpeakerKey){
   string spkVal=text;
   w.Dispatcher.BeginInvoke(new Action(delegate{pendingHookSpeaker=spkVal;}));
   return;
  }
  if(!String.IsNullOrEmpty(hookTextKey)&&thread.Key==hookTextKey){
   string dlgVal=text;
   w.Dispatcher.BeginInvoke(new Action(delegate{
    pendingHookText=dlgVal;
    hookDebounce.Stop();hookDebounce.Start();
   }));
  }
 }
 static void ShowHookThreads(){
  if(boundGame==null&&Selected!=null)boundGame=Selected;
  if(boundGame==null){LiveStatus("请先在游戏库选择游戏。");return;}
  if(!HookEngine.Running){
   try{HookEngine.Attach(boundGame);}catch(Exception e){LiveStatus(e.Message);return;}
  }
  var gridView=new DataGrid{AutoGenerateColumns=false,IsReadOnly=true,SelectionMode=DataGridSelectionMode.Single,Height=340};DevTheme.ApplyDarkDataGrid(gridView);
  gridView.Columns.Add(new DataGridTextColumn{Header="线程名",Binding=new System.Windows.Data.Binding("Name"),Width=130});
  gridView.Columns.Add(new DataGridTextColumn{Header="HookCode",Binding=new System.Windows.Data.Binding("HookCode"),Width=140});
  gridView.Columns.Add(new DataGridTextColumn{Header="次数",Binding=new System.Windows.Data.Binding("Count"),Width=55});
  gridView.Columns.Add(new DataGridTextColumn{Header="最新文本（先在游戏中点一句）",Binding=new System.Windows.Data.Binding("LastText"),Width=new DataGridLength(1,DataGridLengthUnitType.Star)});
  var info=new TextBlock{Margin=new Thickness(0,0,0,8),Foreground=System.Windows.Media.Brushes.White,Text="已记忆 正文："+(String.IsNullOrEmpty(hookTextKey)?"未绑定":hookTextKey)+"  |  姓名："+(String.IsNullOrEmpty(hookSpeakerKey)?"未绑定":hookSpeakerKey)};
  var codeBox=new TextBox{Width=210,Margin=new Thickness(0,0,8,0),ToolTip="可选：手动注入特殊 HookCode"};
  var btnInject=new Button{Content="注入 HookCode"};
  var btnRefresh=new Button{Content="刷新线程"};
  var btnText=new Button{Content="设为正文线程"};
  var btnSpk=new Button{Content="设为姓名线程"};
  var btnClearSpk=new Button{Content="清除姓名线程"};
  Action reload=()=>{
   gridView.ItemsSource=HookEngine.Snapshot().OrderByDescending(x=>HookEngine.ScoreThread(x)).ThenByDescending(x=>x.UpdatedUtc).ToList();
   info.Text="已记忆 正文："+(String.IsNullOrEmpty(hookTextKey)?"未绑定":hookTextKey)+"  |  姓名："+(String.IsNullOrEmpty(hookSpeakerKey)?"未绑定":hookSpeakerKey);
  };
  btnRefresh.Click+=delegate{reload();};
  btnInject.Click+=delegate{try{HookEngine.AddHookCode(codeBox.Text);}catch(Exception ex){MessageBox.Show(ex.Message);return;}codeBox.Clear();reload();};
  btnText.Click+=delegate{
   var sel=gridView.SelectedItem as HookThread;if(sel==null)return;
   hookTextKey=sel.Key;hookAutoBound=false;Stats(boundGame).HookTextKey=sel.Key;Save();reload();
   Get<TextBlock>("StreamName").Text="HOOK 文本钩子 · "+GameTitle(Stats(boundGame))+"（已绑定 "+sel.Name+"）";
  };
  btnSpk.Click+=delegate{
   var sel=gridView.SelectedItem as HookThread;if(sel==null)return;
   hookSpeakerKey=sel.Key;Stats(boundGame).HookSpeakerKey=sel.Key;Save();reload();
  };
  btnClearSpk.Click+=delegate{
   hookSpeakerKey="";Stats(boundGame).HookSpeakerKey="";Save();reload();
  };
  var bar1=new WrapPanel{Margin=new Thickness(0,8,0,0)};bar1.Children.Add(btnRefresh);bar1.Children.Add(btnText);bar1.Children.Add(btnSpk);bar1.Children.Add(btnClearSpk);
  var bar2=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,8,0,0)};bar2.Children.Add(codeBox);bar2.Children.Add(btnInject);
  var panel=new StackPanel{Margin=new Thickness(14)};panel.Children.Add(info);panel.Children.Add(gridView);panel.Children.Add(bar1);panel.Children.Add(bar2);
  var dlg=new Window{Title="HOOK 线程选择器（Textractor）",Width=820,SizeToContent=SizeToContent.Height,Owner=w,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(17,27,41)),Content=panel};
  ApplyAppIcon(dlg);DevTheme.AttachEscClose(dlg);
  reload();
  dlg.ShowDialog();
 }
}
