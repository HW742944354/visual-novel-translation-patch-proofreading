using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Drawing=System.Drawing;

partial class App {
 static Drawing.Rectangle region;
 static async Task<T> WaitWin<T>(Windows.Foundation.IAsyncOperation<T> operation){
  while(operation.Status==Windows.Foundation.AsyncStatus.Started)await Task.Delay(10);
  return operation.GetResults();
 }
 static async Task<string> Recognize(Drawing.Bitmap image,string tag){
  if(tag==RapidOcr.English)return await Task.Run(()=>RapidOcr.Read(image,"en"));
  if(tag==RapidOcr.Japanese)return await Task.Run(()=>RapidOcr.Read(image,"ja"));
  if(tag==Japanese.English)return await Task.Run(()=>Japanese.ReadEnglish(image));
  if(tag==Japanese.Label)return await Task.Run(()=>Japanese.Read(image));
  var engine=OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language(tag));
  if(engine==null)throw new IOException("请安装所需 OCR 语言包");
  using(var memory=new MemoryStream()){
   image.Save(memory,Drawing.Imaging.ImageFormat.Png);
   memory.Position=0;
   using(var stream=new InMemoryRandomAccessStream()){
    using(var writer=new DataWriter(stream)){writer.WriteBytes(memory.ToArray());await WaitWin<uint>(writer.StoreAsync());writer.DetachStream();}
    stream.Seek(0);
    var decoder=await WaitWin(BitmapDecoder.CreateAsync(stream));
    using(var pixels=await WaitWin(decoder.GetSoftwareBitmapAsync())){
     var result=await WaitWin(engine.RecognizeAsync(pixels));
     return result.Text.Trim();
    }
   }
  }
 }
 static async Task<string> ReadScreen(){
  using(var image=new Drawing.Bitmap(region.Width,region.Height)){
   using(var g=Drawing.Graphics.FromImage(image))g.CopyFromScreen(region.Location,Drawing.Point.Empty,region.Size);
   return await Recognize(image,(string)Get<ComboBox>("Languages").SelectedItem);
  }
 }
 static void SetupOcr(){
  var langs=Get<ComboBox>("Languages");
  try{
   if(RapidOcr.Installed)langs.Items.Add(RapidOcr.English);
   if(RapidOcr.HasJapanese)langs.Items.Add(RapidOcr.Japanese);
   if(Japanese.HasEnglish)langs.Items.Add(Japanese.English);
   if(Japanese.Installed)langs.Items.Add(Japanese.Label);
   foreach(var lang in OcrEngine.AvailableRecognizerLanguages)langs.Items.Add(lang.LanguageTag);
   langs.SelectedIndex=RapidOcr.HasJapanese?langs.Items.IndexOf(RapidOcr.Japanese):Japanese.Installed?langs.Items.IndexOf(Japanese.Label):RapidOcr.Installed?langs.Items.IndexOf(RapidOcr.English):0;
  }catch{Btn("Region").IsEnabled=false;}
  Btn("Region").Click+=delegate{
   if(langs.SelectedItem==null){LiveStatus("请安装 Windows OCR 语言包。");return;}
   if(fetching){LiveStatus("请等待当前请求结束后再切换来源。");return;}
   StopLive();
   var canvas=new Canvas{Background=System.Windows.Media.Brushes.Black};
   var selector=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Opacity=.38,Topmost=true,ShowInTaskbar=false,
    Left=SystemParameters.VirtualScreenLeft,Top=SystemParameters.VirtualScreenTop,Width=SystemParameters.VirtualScreenWidth,Height=SystemParameters.VirtualScreenHeight,Content=canvas,Cursor=Cursors.Cross};
   var frame=new Border{BorderBrush=System.Windows.Media.Brushes.White,BorderThickness=new Thickness(3),Background=System.Windows.Media.Brushes.SkyBlue};
   canvas.Children.Add(frame);Point start=new Point();
   selector.KeyDown+=(s,e)=>{if(e.Key==Key.Escape)selector.Close();};
   canvas.MouseLeftButtonDown+=(s,e)=>{start=e.GetPosition(canvas);canvas.CaptureMouse();};
   canvas.MouseMove+=(s,e)=>{
    if(!canvas.IsMouseCaptured)return;
    var rect=new Rect(start,e.GetPosition(canvas));
    Canvas.SetLeft(frame,rect.Left);Canvas.SetTop(frame,rect.Top);frame.Width=rect.Width;frame.Height=rect.Height;
   };
   canvas.MouseLeftButtonUp+=(s,e)=>{
    if(!canvas.IsMouseCaptured)return;
    var area=new Rect(canvas.PointToScreen(start),canvas.PointToScreen(e.GetPosition(canvas)));
    selector.Close();
    if(area.Width<10||area.Height<10||area.Width>OcrEngine.MaxImageDimension||area.Height>OcrEngine.MaxImageDimension){LiveStatus("区域大小无效。");return;}
    region=new Drawing.Rectangle((int)area.X,(int)area.Y,(int)area.Width,(int)area.Height);
    ClearSession();liveProfile=null;candidate=null;Box("LiveSource").Clear();Box("LiveTarget").Clear();
    HidePreviews();
    streamPath="OCR";RefreshSourceOptions();Get<TextBlock>("StreamName").Text="OCR "+region+"  ·  避免遮挡，按需打开悬浮窗。";
   };
   selector.ShowDialog();
  };
 }
}
