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
 public static Bitmap Grab(string path,int[] box){
  IntPtr previous=IntPtr.Zero;
  try{
   try{previous=SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
   return GrabPixels(path,box);
  }finally{if(previous!=IntPtr.Zero)SetThreadDpiAwarenessContext(previous);}
 }
 static Bitmap GrabPixels(string path,int[] box){
  using(var game=Find(path)){
   if(game==null)throw new IOException("等待选定游戏启动。");
   var win=LargestWindow(game.Id);Bounds bounds;uint id;
   if(win==IntPtr.Zero||!IsWindowVisible(win)||IsIconic(win))throw new IOException("游戏窗口未就绪或已最小化，暂停采集。");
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
 static int[] crop;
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
  StopLive();ClearSession();liveProfile=null;Box("LiveSource").Clear();Box("LiveTarget").Clear();HidePreviews();boundGame=Selected;streamPath="WINDOW";
  var record=Stats(boundGame);
  bool isDefaultSaku=IsSaku(boundGame)&&(String.IsNullOrEmpty(record.Region)||record.Region=="20,82,86,98");
  Box("Crop").Text=String.IsNullOrEmpty(record.Region)?(IsSaku(boundGame)?"20,82,86,98":"8,73,92,93"):record.Region;
  Get<CheckBox>("LightText").IsChecked=record.White;
  Get<CheckBox>("Outlined").IsChecked=record.Outlined||isDefaultSaku;
  var langs=Get<ComboBox>("Languages");
  if(record.Ocr!=null&&langs.Items.Contains(record.Ocr))langs.SelectedItem=record.Ocr;
  else if(IsSaku(boundGame)&&RapidOcr.Installed)langs.SelectedItem=RapidOcr.English;
  else if(IsSaku(boundGame)&&Japanese.HasEnglish)langs.SelectedItem=Japanese.English;
  Get<TextBlock>("StreamName").Text="目标窗口 · "+GameTitle(record)+"  /  不截取桌面";
  LiveStatus("先点「本地预览」确认范围"+(IsRapid(langs.SelectedItem as string)?"（RapidOCR 直读彩色原图）":"与黑白识别图")+"，调整后再次预览。");
 }
 static void ApplyCrop(){
  var parts=Box("Crop").Text.Split(',', '，');
  if(parts.Length!=4)throw new IOException("请输入左、上、右、下四个百分比。");
  crop=Array.ConvertAll(parts,int.Parse);GameCapture.Crop(100,100,crop[0],crop[1],crop[2],crop[3]);
  Box("Crop").Text=String.Join(",",crop);
  enhance=Get<CheckBox>("LightText").IsChecked==true;
  useOutlined=Get<CheckBox>("Outlined").IsChecked==true;
  var r=Stats(boundGame);
  r.Region=Box("Crop").Text;r.White=enhance;r.Outlined=useOutlined;r.Ocr=Get<ComboBox>("Languages").SelectedItem as string;
  if(r.Ocr==null)throw new IOException("缺少 OCR 语言。");
  Save();
 }
 static void ShowBitmap(string controlName,Bitmap bmp){
  var img=Get<System.Windows.Controls.Image>(controlName);
  var handle=bmp.GetHbitmap();
  try{img.Source=System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(handle,IntPtr.Zero,System.Windows.Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());}
  finally{DeleteObject(handle);}
  img.Visibility=System.Windows.Visibility.Visible;
 }
 static async Task<string> GameText(bool preview){
  var lang=Stats(boundGame).Ocr;
  string path=boundGame;var box=crop;bool light=enhance,outlined=useOutlined;
  using(var raw=await Task.Run(()=>GameCapture.Grab(path,box))){
   if(preview)ShowBitmap("PreviewImage",raw);
   if(IsRapid(lang)){
    if(preview)Get<System.Windows.Controls.Image>("OcrPreviewImage").Visibility=System.Windows.Visibility.Collapsed;
    string rapidText=GameCapture.Clean(await Recognize(raw,lang));
    if(lang==RapidOcr.English)rapidText=OutlinedText.Normalize(rapidText);
    int rConf=RapidOcr.Confidence;
    if(!preview&&lang==RapidOcr.English&&(rConf<60||!Regex.IsMatch(rapidText,@"[a-zA-Z]{2}")))return "";
    if(!preview&&lang==RapidOcr.Japanese&&(rConf<60||rapidText.Length==0))return "";
    return rapidText;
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
    if(!preview&&lang==Japanese.English&&(bestConf<60||!Regex.IsMatch(value,@"[a-zA-Z]{2}")))return "";
    return value;
   }finally{chosen.Dispose();}
  }
 }
 [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
 static void SetupCapture(){
  Btn("Bind").Click+=delegate{BindGame();};
  Btn("Preview").Click+=async delegate{
   if(fetching)return;
   if(!IsBound)BindGame();
   if(!IsBound)return;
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
