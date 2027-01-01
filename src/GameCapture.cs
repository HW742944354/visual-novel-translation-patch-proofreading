using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Controls;

public static class GameCapture {
 [StructLayout(LayoutKind.Sequential)] struct Bounds{public int X,Y,Right,Bottom;}
 [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window,out Bounds rect);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
 [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window,IntPtr dc,uint flags);
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
 public static Process Find(string exe){
  if(String.IsNullOrEmpty(exe))return null;
  foreach(var proc in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe))){
   try{if(String.Equals(proc.MainModule.FileName,exe,StringComparison.OrdinalIgnoreCase))return proc;}catch(Exception){}
   proc.Dispose();
  }
  return null;
 }
 public static int[] RectToCrop(double x,double y,double w,double h,double viewW,double viewH){
  if(viewW<=1||viewH<=1||w<4||h<4)return null;
  int l=Math.Max(0,Math.Min(99,(int)Math.Round(x*100.0/viewW)));
  int t=Math.Max(0,Math.Min(99,(int)Math.Round(y*100.0/viewH)));
  int r=Math.Max(l+1,Math.Min(100,(int)Math.Round((x+w)*100.0/viewW)));
  int b=Math.Max(t+1,Math.Min(100,(int)Math.Round((y+h)*100.0/viewH)));
  return new int[]{l,t,r,b};
 }
 public static Rectangle Crop(int width,int height,int left,int top,int right,int bottom){
  if(left<0||top<0||right>100||bottom>100||left>=right||top>=bottom)throw new IOException("请按左、上、右、下填写 0 至 100 的百分比。");
  return Rectangle.FromLTRB(width*left/100,height*top/100,width*right/100,height*bottom/100);
 }
 delegate bool Visit(IntPtr handle,IntPtr param);
 [DllImport("user32.dll")] static extern bool EnumWindows(Visit callback,IntPtr param);
 static IntPtr LargestWindow(int pid){
  long max=0;IntPtr best=IntPtr.Zero;
  EnumWindows(delegate(IntPtr h,IntPtr unused){
   uint owner;Bounds b;GetWindowThreadProcessId(h,out owner);
   if(owner==pid&&IsWindowVisible(h)&&!IsIconic(h)&&GetClientRect(h,out b)&&b.Bottom>0&&b.Right>0){
    long area=(long)b.Right*b.Bottom;
    if(area>max){best=h;max=area;}
   }
   return true;
  },IntPtr.Zero);
  return best;
 }
 [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
 static int cachedPid;
 static string cachedExe;
 static IntPtr cachedWin;
 public static Process FindCached(string exe){
  if(String.IsNullOrEmpty(exe))return null;
  if(cachedPid>0&&String.Equals(cachedExe,exe,StringComparison.OrdinalIgnoreCase)){
   try{
    var p=Process.GetProcessById(cachedPid);
    if(!p.HasExited)return p;
    p.Dispose();
   }catch(Exception){}
   cachedPid=0;cachedExe=null;cachedWin=IntPtr.Zero;
  }
  var found=Find(exe);
  if(found!=null){cachedPid=found.Id;cachedExe=exe;cachedWin=IntPtr.Zero;}
  return found;
 }
 public static byte[] FrameSignature(Bitmap bmp){
  const int gw=64,gh=16;
  var sig=new byte[gw*gh];
  int w=bmp.Width,h=bmp.Height;
  if(w<=0||h<=0)return sig;
  using(var small=new Bitmap(gw,gh,PixelFormat.Format32bppArgb)){
   using(var g=Graphics.FromImage(small)){
    g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.Bilinear;
    g.DrawImage(bmp,0,0,gw,gh);
   }
   var data=small.LockBits(new Rectangle(0,0,gw,gh),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
   try{
    var bytes=new byte[data.Stride*gh];
    Marshal.Copy(data.Scan0,bytes,0,bytes.Length);
    for(int y=0;y<gh;y++){
     int row=y*data.Stride,off=y*gw;
     for(int x=0;x<gw;x++){
      int i=row+x*4;
      sig[off+x]=(byte)((299*bytes[i+2]+587*bytes[i+1]+114*bytes[i])/1000);
     }
    }
   }finally{small.UnlockBits(data);}
  }
  return sig;
 }
 public static double SignatureDiff(byte[] a,byte[] b){
  if(a==null||b==null||a.Length!=b.Length||a.Length==0)return 255.0;
  long sum=0;
  for(int i=0;i<a.Length;i++)sum+=Math.Abs(a[i]-b[i]);
  return (double)sum/a.Length;
 }
 public static Bitmap Grab(string path,int[] box){
  IntPtr previous=IntPtr.Zero;
  try{
   try{previous=SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
   return GrabPixels(path,box);
  }finally{if(previous!=IntPtr.Zero)SetThreadDpiAwarenessContext(previous);}
 }
 static Bitmap GrabPixels(string path,int[] box){
  using(var game=FindCached(path)){
   if(game==null)throw new IOException("等待选定游戏启动。");
   IntPtr win=IntPtr.Zero;Bounds bounds;uint id;
   if(cachedWin!=IntPtr.Zero){
    GetWindowThreadProcessId(cachedWin,out id);
    if(id==game.Id&&IsWindowVisible(cachedWin)&&!IsIconic(cachedWin))win=cachedWin;
   }
   if(win==IntPtr.Zero){win=LargestWindow(game.Id);cachedWin=win;}
   if(win==IntPtr.Zero||!IsWindowVisible(win)||IsIconic(win)){cachedWin=IntPtr.Zero;throw new IOException("游戏窗口未就绪或已最小化，暂停采集。");}
   if(!GetClientRect(win,out bounds)||bounds.Right<200||bounds.Bottom<100||bounds.Right>8192||bounds.Bottom>4320)throw new IOException("无法获取游戏客户区。");
   var crop=Crop(bounds.Right,bounds.Bottom,box[0],box[1],box[2],box[3]);
   using(var full=new Bitmap(bounds.Right,bounds.Bottom,PixelFormat.Format32bppRgb)){
    using(var graphics=Graphics.FromImage(full)){
     IntPtr dc=graphics.GetHdc();
     try{
      GetWindowThreadProcessId(win,out id);
      if(id!=game.Id||!PrintWindow(win,dc,3))throw new IOException("无法获取游戏画面。请切换为窗口模式。");
      GetWindowThreadProcessId(win,out id);
      if(id!=game.Id||game.HasExited)throw new IOException("游戏已退出。");
     }finally{graphics.ReleaseHdc(dc);}
    }
    return full.Clone(crop,PixelFormat.Format32bppArgb);
   }
  }
 }
 public static Bitmap LightText(Bitmap input){
  int scale=input.Width<950?3:input.Width<1700?2:1;
  if((long)input.Width*input.Height*scale*scale>12000000)scale=1;
  var output=new Bitmap(input.Width*scale+32,input.Height*scale+32);
  using(var g=Graphics.FromImage(output)){
   g.Clear(Color.Black);g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;g.DrawImage(input,16,16,input.Width*scale,input.Height*scale);
  }
  var data=output.LockBits(new Rectangle(0,0,output.Width,output.Height),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
  try{
   var bytes=new byte[data.Stride*data.Height];Marshal.Copy(data.Scan0,bytes,0,bytes.Length);
   for(int i=0;i<bytes.Length;i+=4){
    int min=Math.Min(bytes[i],Math.Min(bytes[i+1],bytes[i+2]));
    bytes[i]=bytes[i+1]=bytes[i+2]=(byte)Math.Max(0,Math.Min(255,(220-min)*4));bytes[i+3]=255;
   }
   Marshal.Copy(bytes,0,data.Scan0,bytes.Length);
  }finally{output.UnlockBits(data);}
  return output;
 }
 public static string Clean(string text){
  return Regex.Replace(text??"",@"\s+"," ").Trim();
 }
}

partial class App {
 static string boundGame,candidate;
 static int[] crop,speakerCrop;
 static bool enhance,useOutlined;
 static bool IsBound {get{return streamPath=="WINDOW";}}
 static bool IsSaku(string path){return String.Equals(Path.GetFileName(path),"sakusaku.exe",StringComparison.OrdinalIgnoreCase);}
 static void HidePreviews(){
  Get<System.Windows.Controls.Image>("PreviewImage").Visibility=System.Windows.Visibility.Collapsed;
  Get<System.Windows.Controls.Image>("OcrPreviewImage").Visibility=System.Windows.Visibility.Collapsed;
 }
 static bool IsRapid(string lang){return lang==RapidOcr.English||lang==RapidOcr.Japanese;}
 static int CurrentOcrConfidence(string lang){
  if(IsRapid(lang))return RapidOcr.Confidence;
  if(lang==Japanese.English)return Japanese.Confidence;
  return 80;
 }
 static void BindGame(){
  if(fetching)return;
  if(Selected==null){LiveStatus("请先在游戏库选择游戏。");return;}
  StopLive();ClearSession();liveProfile=null;Box("LiveSource").Clear();Box("LiveTarget").Clear();HidePreviews();boundGame=Selected;streamPath="WINDOW";RefreshSourceOptions();
  var record=Stats(boundGame);
  bool isDefaultSaku=IsSaku(boundGame)&&(String.IsNullOrEmpty(record.Region)||record.Region=="20,82,86,98"||record.Region=="16,80,92,99");
  Box("Crop").Text=String.IsNullOrEmpty(record.Region)?(IsSaku(boundGame)?"16,80,92,99":"8,73,92,93"):record.Region;
  Box("SpeakerCrop").Text=record.SpeakerRegion!=null?record.SpeakerRegion:(IsSaku(boundGame)?"4,71,42,82":"");
  speakerCrop=ParseOptionalCrop(Box("SpeakerCrop").Text);
  ResetSpeaker();
  Get<CheckBox>("LightText").IsChecked=record.White;
  Get<CheckBox>("Outlined").IsChecked=record.Outlined||isDefaultSaku;
  var langs=Get<ComboBox>("Languages");
  if(record.Ocr!=null&&langs.Items.Contains(record.Ocr))langs.SelectedItem=record.Ocr;
  else if(IsSaku(boundGame)&&RapidOcr.Installed)langs.SelectedItem=RapidOcr.English;
  else if(IsSaku(boundGame)&&Japanese.HasEnglish)langs.SelectedItem=Japanese.English;
  Get<TextBlock>("StreamName").Text="OCR · 目标窗口 · "+GameTitle(record)+"  /  不截取桌面";
  LiveStatus("先点「本地预览」确认范围"+(IsRapid(langs.SelectedItem as string)?"（RapidOCR 直读彩色原图）":"与黑白识别图")+"，调整后再次预览。");
 }
 static int[] ParseOptionalCrop(string text){
  if(String.IsNullOrWhiteSpace(text))return null;
  var parts=text.Trim().Split(',', '，');
  if(parts.Length!=4)throw new IOException("姓名框请输入左、上、右、下四个百分比，或留空关闭。");
  var box=Array.ConvertAll(parts,int.Parse);
  GameCapture.Crop(100,100,box[0],box[1],box[2],box[3]);
  return box;
 }
 static void ApplyCrop(){
  var parts=Box("Crop").Text.Split(',', '，');
  if(parts.Length!=4)throw new IOException("请输入左、上、右、下四个百分比。");
  crop=Array.ConvertAll(parts,int.Parse);GameCapture.Crop(100,100,crop[0],crop[1],crop[2],crop[3]);
  Box("Crop").Text=String.Join(",",crop);
  speakerCrop=ParseOptionalCrop(Box("SpeakerCrop").Text);
  Box("SpeakerCrop").Text=speakerCrop==null?"":String.Join(",",speakerCrop);
  enhance=Get<CheckBox>("LightText").IsChecked==true;
  useOutlined=Get<CheckBox>("Outlined").IsChecked==true;
  var r=Stats(boundGame);
  r.Region=Box("Crop").Text;r.SpeakerRegion=Box("SpeakerCrop").Text;r.White=enhance;r.Outlined=useOutlined;r.Ocr=Get<ComboBox>("Languages").SelectedItem as string;
  if(r.Ocr==null)throw new IOException("缺少 OCR 语言。");
  Save();
 }
 static async Task<string> CaptureSpeakerName(bool force){
  if(!IsBound||speakerCrop==null)return "";
  string path=boundGame;var box=speakerCrop;var lang=Stats(boundGame).Ocr;
  using(var raw=await Task.Run(()=>GameCapture.Grab(path,box))){
   var sig=GameCapture.FrameSignature(raw);
   if(!force&&lastSpeakerSig!=null&&GameCapture.SignatureDiff(lastSpeakerSig,sig)<1.2)return null;
   lastSpeakerSig=sig;
   string value=IsRapid(lang)?await Task.Run(()=>RapidOcr.Read(raw,lang==RapidOcr.Japanese?"ja":"en",true)):
    GameCapture.Clean(await Recognize(useOutlined?OutlinedText.Prepare(raw):raw,lang));
   int conf=CurrentOcrConfidence(lang);
   value=Regex.Replace(value??"",@"[「」『』\[\]\|•●◦○·€£¥¢®©™§°¤:：+*~^!?—–-]+","").Trim();
   if(conf<55||value.Length<2||value.Length>28)return "";
   if(lang==RapidOcr.English||lang==Japanese.English){
    if(Regex.Matches(value,@"[A-Za-z]").Count<2)return "";
   }
   return value;
  }
 }
 static Task<string> CaptureSpeakerName(){return CaptureSpeakerName(true);}
 static void ShowBitmap(string controlName,Bitmap bmp){
  var img=Get<System.Windows.Controls.Image>(controlName);
  var handle=bmp.GetHbitmap();
  try{img.Source=System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(handle,IntPtr.Zero,System.Windows.Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());}
  finally{DeleteObject(handle);}
  img.Visibility=System.Windows.Visibility.Visible;
 }
 class CaptureResult{public string Text;public byte[] Sig;public bool Skipped,Changed;}
 static async Task<string> GameText(bool preview){
  var r=await GameTextResult(preview,null,null,true);
  return r.Text;
 }
 static bool IsExpressiveLine(string text){
  if(String.IsNullOrWhiteSpace(text))return false;
  return Regex.IsMatch(text.Trim(),@"^[「『（(“""\s]*([!?！？…—~]+|\.{2,})[」』）)”""\s]*$");
 }
 static async Task<CaptureResult> GameTextResult(bool preview,byte[] prevTick,byte[] lastOcr,bool forceOcr){
  var lang=Stats(boundGame).Ocr;
  string path=boundGame;var box=crop;bool light=enhance,outlined=useOutlined;
  using(var raw=await Task.Run(()=>GameCapture.Grab(path,box))){
   byte[] sig=preview?null:GameCapture.FrameSignature(raw);
   if(!preview&&prevTick!=null&&GameCapture.SignatureDiff(prevTick,sig)>=0.8&&!forceOcr){
    return new CaptureResult{Skipped=true,Changed=true,Sig=sig};
   }
   if(!preview&&!forceOcr&&lastOcr!=null&&GameCapture.SignatureDiff(lastOcr,sig)<0.8){
    return new CaptureResult{Skipped=true,Changed=false,Sig=sig};
   }
   if(preview)ShowBitmap("PreviewImage",raw);
   if(IsRapid(lang)){
    if(preview)Get<System.Windows.Controls.Image>("OcrPreviewImage").Visibility=System.Windows.Visibility.Collapsed;
    string rapidText=GameCapture.Clean(await Recognize(raw,lang));
    if(lang==RapidOcr.English)rapidText=OutlinedText.Normalize(rapidText);
    int rConf=RapidOcr.Confidence;
    bool expr=IsExpressiveLine(rapidText);
    if(!preview&&lang==RapidOcr.English&&((rConf<(expr?50:60))||(!expr&&!Regex.IsMatch(rapidText,@"[a-zA-Z]{2}"))))return new CaptureResult{Text="",Sig=sig};
    if(!preview&&lang==RapidOcr.Japanese&&(rConf<(expr?50:60)||rapidText.Length==0))return new CaptureResult{Text="",Sig=sig};
    return new CaptureResult{Text=rapidText,Sig=sig};
   }
   Bitmap chosen=outlined?OutlinedText.Prepare(raw):light?GameCapture.LightText(raw):new Bitmap(raw);
   try{
    string value=GameCapture.Clean(await Recognize(chosen,lang));
    int bestConf=lang==Japanese.English?Japanese.Confidence:0;
    if(outlined||lang==Japanese.English)value=OutlinedText.Normalize(value);
    // Adaptive fallback for heavily shadowed / saturated frames when primary OCR confidence is low
    if(outlined&&lang==Japanese.English&&(bestConf<78||Regex.Matches(value,@"[A-Za-z]").Count<3)){
     int bestScore=bestConf-OutlinedText.OddPenalty(value);
     using(var alt=OutlinedText.Prepare(raw,55,2,3,58,70)){
      string altVal=OutlinedText.Normalize(GameCapture.Clean(await Recognize(alt,lang)));
      int altConf=Japanese.Confidence;
      int altScore=altConf-OutlinedText.OddPenalty(altVal);
      if(Regex.Matches(altVal,@"[A-Za-z]").Count>=2&&altScore>bestScore){
       chosen.Dispose();chosen=new Bitmap(alt);value=altVal;bestConf=altConf;
       Japanese.SetConfidence(altConf);
      }
     }
    }
    if(preview)ShowBitmap("OcrPreviewImage",chosen);
    if(!preview&&lang==Japanese.English&&(bestConf<60||!Regex.IsMatch(value,@"[a-zA-Z]{2}")))return new CaptureResult{Text="",Sig=sig};
    return new CaptureResult{Text=value,Sig=sig};
   }finally{chosen.Dispose();}
  }
 }
 [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
 static int[] DragSelectCrop(Bitmap full){
  var handle=full.GetHbitmap();
  System.Windows.Media.Imaging.BitmapSource src;
  try{src=System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(handle,IntPtr.Zero,System.Windows.Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());}
  finally{DeleteObject(handle);}
  double maxW=Math.Max(480,System.Windows.SystemParameters.WorkArea.Width*0.86);
  double maxH=Math.Max(300,System.Windows.SystemParameters.WorkArea.Height*0.82);
  double scale=Math.Min(1.0,Math.Min(maxW/full.Width,maxH/full.Height));
  double dispW=Math.Round(full.Width*scale),dispH=Math.Round(full.Height*scale);
  var img=new System.Windows.Controls.Image{Source=src,Width=dispW,Height=dispH,Stretch=System.Windows.Media.Stretch.Fill};
  var canvas=new Canvas{Width=dispW,Height=dispH,Cursor=System.Windows.Input.Cursors.Cross};
  canvas.Children.Add(img);
  var sel=new Border{BorderBrush=System.Windows.Media.Brushes.Cyan,BorderThickness=new System.Windows.Thickness(2.5),Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(64,64,200,255)),Visibility=System.Windows.Visibility.Collapsed};
  canvas.Children.Add(sel);
  var tip=new TextBlock{Text="在游戏画面上拖动框选对白区域，松开保存，Esc 取消",Foreground=System.Windows.Media.Brushes.White,Margin=new System.Windows.Thickness(0,0,0,8),HorizontalAlignment=System.Windows.HorizontalAlignment.Center};
  var panel=new StackPanel{Margin=new System.Windows.Thickness(12)};panel.Children.Add(tip);panel.Children.Add(canvas);
  var dlg=new System.Windows.Window{Title="框选对白区",SizeToContent=System.Windows.SizeToContent.WidthAndHeight,WindowStartupLocation=System.Windows.WindowStartupLocation.CenterOwner,Owner=w,ResizeMode=System.Windows.ResizeMode.NoResize,Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(12,21,34)),Content=panel};
  ApplyAppIcon(dlg);
  System.Windows.Point start=new System.Windows.Point();
  int[] chosen=null;
  dlg.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape)dlg.Close();};
  canvas.MouseLeftButtonDown+=(s,e)=>{start=e.GetPosition(canvas);sel.Visibility=System.Windows.Visibility.Visible;canvas.CaptureMouse();};
  canvas.MouseMove+=(s,e)=>{
   if(!canvas.IsMouseCaptured)return;
   var cur=e.GetPosition(canvas);
   double x=Math.Max(0,Math.Min(start.X,cur.X)),y=Math.Max(0,Math.Min(start.Y,cur.Y));
   double x2=Math.Min(dispW,Math.Max(start.X,cur.X)),y2=Math.Min(dispH,Math.Max(start.Y,cur.Y));
   Canvas.SetLeft(sel,x);Canvas.SetTop(sel,y);sel.Width=x2-x;sel.Height=y2-y;
  };
  canvas.MouseLeftButtonUp+=(s,e)=>{
   if(!canvas.IsMouseCaptured)return;
   canvas.ReleaseMouseCapture();
   var cur=e.GetPosition(canvas);
   double x=Math.Max(0,Math.Min(start.X,cur.X)),y=Math.Max(0,Math.Min(start.Y,cur.Y));
   double x2=Math.Min(dispW,Math.Max(start.X,cur.X)),y2=Math.Min(dispH,Math.Max(start.Y,cur.Y));
   chosen=GameCapture.RectToCrop(x,y,x2-x,y2-y,dispW,dispH);
   dlg.Close();
  };
  dlg.ShowDialog();
  return chosen;
 }
 static void SetupCapture(){
  Btn("Bind").Click+=delegate{BindGame();};
  Btn("DragSpeaker").Click+=async delegate{
   if(fetching)return;
   if(!IsBound||Selected!=boundGame){LiveStatus("请先为当前游戏选择 OCR。");return;}
   StopLive();
   try{
    int[] picked;
    using(var full=await Task.Run(()=>GameCapture.Grab(boundGame,new int[]{0,0,100,100}))){picked=DragSelectCrop(full);}
    if(picked==null){LiveStatus("已取消姓名框选。");return;}
    Box("SpeakerCrop").Text=String.Join(",",picked);
    ApplyCrop();
    var spk=await CaptureSpeakerName();
    if(!String.IsNullOrEmpty(spk))UpdateSpeaker(spk);
    LiveStatus(String.IsNullOrEmpty(spk)?"已保存姓名框（当前截图无说话人）":"已保存姓名框 · 识别到："+spk);
   }catch(Exception e){LiveStatus(e.Message);}
  };
  Btn("ClearSpeaker").Click+=delegate{
   if(!IsBound)return;
   Box("SpeakerCrop").Clear();speakerCrop=null;
   var r=Stats(boundGame);r.SpeakerRegion="";Save();ResetSpeaker();
   LiveStatus("已清除姓名框设置。");
  };
  Btn("ClearSpeakerName").Click+=delegate{ResetSpeaker();LiveStatus("已清空当前延续的说话人姓名。");};
  Btn("EditSpeakerName").Click+=delegate{EditCurrentSpeaker();};
  Btn("DragCrop").Click+=async delegate{
   if(fetching)return;
   if(!IsBound||Selected!=boundGame){LiveStatus("请先为当前游戏选择 OCR。");return;}
   StopLive();liveProfile=null;
   try{
    int[] picked;
    using(var full=await Task.Run(()=>GameCapture.Grab(boundGame,new int[]{0,0,100,100}))){picked=DragSelectCrop(full);}
    if(picked==null){LiveStatus("已取消框选。");return;}
    Box("Crop").Text=String.Join(",",picked);
    ApplyCrop();
    Btn("Preview").RaiseEvent(new System.Windows.RoutedEventArgs(Button.ClickEvent));
   }catch(Exception e){LiveStatus(e.Message);}
  };
  Btn("Preview").Click+=async delegate{
   if(fetching)return;
   if(!IsBound||Selected!=boundGame){LiveStatus("请先为当前游戏选择 OCR。");return;}
   StopLive();liveProfile=null;fetching=true;
   try{
    ApplyCrop();Box("LiveTarget").Clear();Box("LiveSource").Clear();
    var value=await GameText(true);Box("LiveSource").Text=value;
    string ocrLang=Stats(boundGame).Ocr;
    string modeNote=IsRapid(ocrLang)?"本地预览（RapidOCR 直读彩色原图）":"本地预览（左原图 · 右识别图）";
    string confNote=IsRapid(ocrLang)?(" · OCR 置信度 "+RapidOcr.Confidence+" · "+RapidOcr.LastMs+" ms"):(ocrLang==Japanese.English?(" · OCR 置信度 "+Japanese.Confidence):"");
    LiveStatus(value==""?"没有识别到文字，请调整范围或切换识别语言。":modeNote+" · 未发送网络请求"+confNote+" · "+value.Length+" 字");
   }catch(Exception e){LiveStatus(e.Message);}
   finally{fetching=false;}
  };
 }
}
