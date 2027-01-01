using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

public class SplashWindow : Window {
 readonly Border card;
 readonly TranslateTransform cardShift=new TranslateTransform(0,14);
 readonly ScaleTransform cardScale=new ScaleTransform(1,1);
 readonly ScaleTransform iconScale=new ScaleTransform(0.72,0.72);
 readonly ScaleTransform haloScale=new ScaleTransform(0.65,0.65);
 readonly Ellipse halo;
 readonly StackPanel textBlock;
 readonly TranslateTransform textShift=new TranslateTransform(0,10);
 readonly FrameworkElement progressFill;
 readonly ScaleTransform diamondScale=new ScaleTransform(0.6,0.6);
 readonly Polygon diamond;
 readonly TextBlock statusLabel;
 public bool Skipped;
 public const string DisplayVersion="v2.0.3";

 public SplashWindow(){
  Width=468;Height=316;
  WindowStyle=WindowStyle.None;
  AllowsTransparency=true;
  Background=Brushes.Transparent;
  WindowStartupLocation=WindowStartupLocation.CenterScreen;
  ResizeMode=ResizeMode.NoResize;
  Topmost=true;
  ShowInTaskbar=false;
  Opacity=1;
  FontFamily=new FontFamily("Microsoft YaHei UI");
  App.ApplyAppIcon(this);

  MouseLeftButtonDown+=delegate{Skipped=true;};
  KeyDown+=(s,e)=>{if(e.Key==Key.Escape||e.Key==Key.Space||e.Key==Key.Enter)Skipped=true;};

  var outer=new Grid{Margin=new Thickness(24)};
  var cardBg=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,1)};
  cardBg.GradientStops.Add(new GradientStop(Color.FromRgb(12,21,34),0.0));
  cardBg.GradientStops.Add(new GradientStop(Color.FromRgb(18,34,56),0.58));
  cardBg.GradientStops.Add(new GradientStop(Color.FromRgb(13,26,43),1.0));

  var borderBrush=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,1)};
  borderBrush.GradientStops.Add(new GradientStop(Color.FromArgb(170,92,214,243),0.0));
  borderBrush.GradientStops.Add(new GradientStop(Color.FromArgb(95,31,209,181),0.5));
  borderBrush.GradientStops.Add(new GradientStop(Color.FromArgb(120,255,213,154),1.0));

  var cardTransforms=new TransformGroup();
  cardTransforms.Children.Add(cardScale);
  cardTransforms.Children.Add(cardShift);

  card=new Border{
   CornerRadius=new CornerRadius(18),
   Background=cardBg,
   BorderBrush=borderBrush,
   BorderThickness=new Thickness(1.2),
   Opacity=0,
   RenderTransformOrigin=new Point(0.5,0.5),
   RenderTransform=cardTransforms,
   Effect=new DropShadowEffect{Color=Color.FromRgb(4,10,18),BlurRadius=26,ShadowDepth=8,Opacity=0.68}
  };

  var inner=new Grid{ClipToBounds=true};
  inner.RowDefinitions.Add(new RowDefinition{Height=new GridLength(4)});
  inner.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});

  // Top luminous accent bar matching Concept C-v2 gradient
  var topBarBrush=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
  topBarBrush.GradientStops.Add(new GradientStop(Color.FromRgb(92,214,243),0.0));
  topBarBrush.GradientStops.Add(new GradientStop(Color.FromRgb(31,209,181),0.52));
  topBarBrush.GradientStops.Add(new GradientStop(Color.FromRgb(255,213,154),1.0));
  var topBar=new Rectangle{Fill=topBarBrush,Height=4,RadiusX=2,RadiusY=2,Margin=new Thickness(28,0,28,0)};
  Grid.SetRow(topBar,0);
  inner.Children.Add(topBar);

  var body=new StackPanel{
   VerticalAlignment=VerticalAlignment.Center,
   HorizontalAlignment=HorizontalAlignment.Center,
   Margin=new Thickness(28,16,28,20)
  };

  // Icon centerpiece with ambient cyan-teal glow halo
  var iconHost=new Grid{Width=112,Height=112,HorizontalAlignment=HorizontalAlignment.Center};
  var haloBrush=new RadialGradientBrush();
  haloBrush.GradientStops.Add(new GradientStop(Color.FromArgb(110,92,214,243),0.0));
  haloBrush.GradientStops.Add(new GradientStop(Color.FromArgb(46,31,209,181),0.55));
  haloBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0,12,21,34),1.0));
  halo=new Ellipse{
   Width=112,Height=112,Fill=haloBrush,Opacity=0,
   RenderTransformOrigin=new Point(0.5,0.5),RenderTransform=haloScale
  };
  iconHost.Children.Add(halo);

  var img=new Image{
   Width=84,Height=84,Source=App.AppIconImage,
   HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
   RenderTransformOrigin=new Point(0.5,0.5),RenderTransform=iconScale
  };
  RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.HighQuality);
  iconHost.Children.Add(img);
  body.Children.Add(iconHost);

  // Wordmark + version pill + pulsing amber diamond accent
  textBlock=new StackPanel{
   HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,8,0,0),
   Opacity=0,RenderTransform=textShift
  };
  var titleRow=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
  var brand=new TextBlock{FontSize=25,FontWeight=FontWeights.Bold,VerticalAlignment=VerticalAlignment.Center};
  brand.Inlines.Add(new System.Windows.Documents.Run("VN"){Foreground=new SolidColorBrush(Color.FromRgb(92,214,243))});
  brand.Inlines.Add(new System.Windows.Documents.Run("Translate"){Foreground=new SolidColorBrush(Color.FromRgb(234,244,255))});
  titleRow.Children.Add(brand);

  diamond=new Polygon{
   Points=new PointCollection{new Point(5,0),new Point(10,5),new Point(5,10),new Point(0,5)},
   Fill=new SolidColorBrush(Color.FromRgb(255,213,154)),
   Margin=new Thickness(9,2,7,0),VerticalAlignment=VerticalAlignment.Center,
   RenderTransformOrigin=new Point(0.5,0.5),RenderTransform=diamondScale
  };
  titleRow.Children.Add(diamond);

  var verBadge=new Border{
   CornerRadius=new CornerRadius(6),
   Background=new SolidColorBrush(Color.FromArgb(46,92,214,243)),
   BorderBrush=new SolidColorBrush(Color.FromArgb(120,92,214,243)),
   BorderThickness=new Thickness(1),
   Padding=new Thickness(7,1,7,1),
   VerticalAlignment=VerticalAlignment.Center,
   Child=new TextBlock{Text=DisplayVersion,FontSize=11,FontWeight=FontWeights.SemiBold,Foreground=new SolidColorBrush(Color.FromRgb(158,219,255))}
  };
  titleRow.Children.Add(verBadge);
  textBlock.Children.Add(titleRow);

  textBlock.Children.Add(new TextBlock{
   Text="视觉小说翻译、补丁与校对工作台",
   FontSize=12.5,Foreground=new SolidColorBrush(Color.FromRgb(154,182,210)),
   HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,6,0,0)
  });
  body.Children.Add(textBlock);

  // Luminous sweeping progress track
  var track=new Border{
   Width=290,Height=4,CornerRadius=new CornerRadius(2),
   Background=new SolidColorBrush(Color.FromRgb(26,46,71)),
   Margin=new Thickness(0,22,0,0),HorizontalAlignment=HorizontalAlignment.Center,
   ClipToBounds=true
  };
  var fillBrush=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
  fillBrush.GradientStops.Add(new GradientStop(Color.FromRgb(92,214,243),0.0));
  fillBrush.GradientStops.Add(new GradientStop(Color.FromRgb(31,209,181),0.65));
  fillBrush.GradientStops.Add(new GradientStop(Color.FromRgb(255,213,154),1.0));
  var fill=new Border{
   Width=0,Height=4,CornerRadius=new CornerRadius(2),
   Background=fillBrush,HorizontalAlignment=HorizontalAlignment.Left
  };
  progressFill=fill;
  track.Child=fill;
  body.Children.Add(track);

  statusLabel=new TextBlock{
   Text="正在初始化工作台…",
   FontSize=11.5,Foreground=new SolidColorBrush(Color.FromRgb(123,155,188)),
   HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,9,0,0)
  };
  body.Children.Add(statusLabel);

  Grid.SetRow(body,1);
  inner.Children.Add(body);
  card.Child=inner;
  outer.Children.Add(card);
  Content=outer;

  Loaded+=delegate{StartIntroAnimation();};
 }

 public void SetStatus(string msg){
  if(!String.IsNullOrEmpty(msg))statusLabel.Text=msg;
 }

 public void StartIntroAnimation(){
  var easeOut=new CubicEase{EasingMode=EasingMode.EaseOut};
  var backOut=new BackEase{EasingMode=EasingMode.EaseOut,Amplitude=0.32};

  card.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(320)){EasingFunction=easeOut});
  cardShift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(14,0,TimeSpan.FromMilliseconds(380)){EasingFunction=easeOut});

  iconScale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(0.72,1.0,TimeSpan.FromMilliseconds(460)){EasingFunction=backOut});
  iconScale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(0.72,1.0,TimeSpan.FromMilliseconds(460)){EasingFunction=backOut});

  halo.BeginAnimation(OpacityProperty,new DoubleAnimation(0,0.92,TimeSpan.FromMilliseconds(520)){BeginTime=TimeSpan.FromMilliseconds(100),EasingFunction=easeOut});
  haloScale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(0.65,1.12,TimeSpan.FromMilliseconds(950)){BeginTime=TimeSpan.FromMilliseconds(100),EasingFunction=easeOut});
  haloScale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(0.65,1.12,TimeSpan.FromMilliseconds(950)){BeginTime=TimeSpan.FromMilliseconds(100),EasingFunction=easeOut});

  textBlock.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(360)){BeginTime=TimeSpan.FromMilliseconds(160),EasingFunction=easeOut});
  textShift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(10,0,TimeSpan.FromMilliseconds(420)){BeginTime=TimeSpan.FromMilliseconds(160),EasingFunction=easeOut});

  var pulse=new DoubleAnimation(0.75,1.18,TimeSpan.FromMilliseconds(500)){BeginTime=TimeSpan.FromMilliseconds(280),AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}};
  diamondScale.BeginAnimation(ScaleTransform.ScaleXProperty,pulse);
  diamondScale.BeginAnimation(ScaleTransform.ScaleYProperty,pulse);

  progressFill.BeginAnimation(WidthProperty,new DoubleAnimation(0,290,TimeSpan.FromMilliseconds(980)){BeginTime=TimeSpan.FromMilliseconds(160),EasingFunction=new CubicEase{EasingMode=EasingMode.EaseInOut}});
 }

 public void SettleForPreview(){
  card.BeginAnimation(OpacityProperty,null);card.Opacity=1;
  cardShift.BeginAnimation(TranslateTransform.YProperty,null);cardShift.Y=0;
  cardScale.BeginAnimation(ScaleTransform.ScaleXProperty,null);cardScale.ScaleX=1;
  cardScale.BeginAnimation(ScaleTransform.ScaleYProperty,null);cardScale.ScaleY=1;
  iconScale.BeginAnimation(ScaleTransform.ScaleXProperty,null);iconScale.ScaleX=1;
  iconScale.BeginAnimation(ScaleTransform.ScaleYProperty,null);iconScale.ScaleY=1;
  halo.BeginAnimation(OpacityProperty,null);halo.Opacity=0.88;
  haloScale.BeginAnimation(ScaleTransform.ScaleXProperty,null);haloScale.ScaleX=1.08;
  haloScale.BeginAnimation(ScaleTransform.ScaleYProperty,null);haloScale.ScaleY=1.08;
  textBlock.BeginAnimation(OpacityProperty,null);textBlock.Opacity=1;
  textShift.BeginAnimation(TranslateTransform.YProperty,null);textShift.Y=0;
  diamondScale.BeginAnimation(ScaleTransform.ScaleXProperty,null);diamondScale.ScaleX=1;
  diamondScale.BeginAnimation(ScaleTransform.ScaleYProperty,null);diamondScale.ScaleY=1;
  progressFill.BeginAnimation(WidthProperty,null);progressFill.Width=228;
  statusLabel.Text="已就绪 · 正在进入工作台";
 }

 public void WaitMinimumAndFadeOut(DateTime startUtc,Window mainWindow,int minMs){
  var remain=TimeSpan.FromMilliseconds(minMs)-(DateTime.UtcNow-startUtc);
  if(remain.TotalMilliseconds>0&&!Skipped){
   PumpUntil(DateTime.UtcNow.Add(remain),()=>Skipped);
  }
  SetStatus("已就绪 · 正在进入工作台");
  if(mainWindow!=null){
   mainWindow.Opacity=0;
   mainWindow.Show();
  }
  var ease=new CubicEase{EasingMode=EasingMode.EaseInOut};
  var outDur=TimeSpan.FromMilliseconds(220);
  BeginAnimation(OpacityProperty,new DoubleAnimation(1,0,outDur){EasingFunction=ease});
  cardScale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(1.0,1.03,outDur){EasingFunction=ease});
  cardScale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(1.0,1.03,outDur){EasingFunction=ease});
  if(mainWindow!=null){
   mainWindow.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(240)){EasingFunction=ease});
  }
  PumpUntil(DateTime.UtcNow.AddMilliseconds(250),()=>false);
  if(mainWindow!=null){
   mainWindow.BeginAnimation(OpacityProperty,null);
   mainWindow.Opacity=1;
   mainWindow.Activate();
  }
 }

 void PumpUntil(DateTime deadlineUtc,Func<bool> stopEarly){
  while(DateTime.UtcNow<deadlineUtc&&!stopEarly()){
   Dispatcher.Invoke(DispatcherPriority.Background,new Action(delegate{}));
   System.Threading.Thread.Sleep(15);
  }
 }
}
