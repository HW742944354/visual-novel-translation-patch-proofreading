using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;

partial class App {
 const int WM_HOTKEY=0x0312;
 const int GWL_EXSTYLE=-20;
 const int WS_EX_TRANSPARENT=0x20;
 const int WS_EX_LAYERED=0x80000;
 const int WS_EX_TOOLWINDOW=0x80;
 const uint MOD_ALT=0x0001;
 const uint MOD_NOREPEAT=0x4000;
 const int HK_DUAL=9001,HK_PAUSE=9002,HK_OVERLAY=9003,HK_THROUGH=9004,HK_FAST=9005;
 [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd,int nIndex);
 [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hWnd,int nIndex,int dwNewLong);
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd,int id,uint fsModifiers,uint vk);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd,int id);
 static Border overlayCard,fastCard;
 static TextBlock speakerLabel,dragHint,resizeGlyph,sourceCaption;
 static Button overlayCloseBtn,fastCloseBtn;
 static Window fastOverlay;
 static TextBlock fastCaption,fastSpeakerLabel,fastDragHint,fastResizeGlyph;
 static string lastFastText="";
 static List<Thumb> resizeThumbs=new List<Thumb>();
 static List<Thumb> fastThumbs=new List<Thumb>();
 static HwndSource mainHook;
 static HashSet<int> registeredHotkeys=new HashSet<int>();
 static bool ClampOverlaySettings(){
  bool changed=false;
  if(p.OverlayFontSize<10||p.OverlayFontSize>42||Double.IsNaN(p.OverlayFontSize)){p.OverlayFontSize=21;changed=true;}
  if(p.OverlayOpacity<0.20||p.OverlayOpacity>0.98||Double.IsNaN(p.OverlayOpacity)){p.OverlayOpacity=0.80;changed=true;}
  if(p.OverlayWidth<260||p.OverlayWidth>2400||Double.IsNaN(p.OverlayWidth)){p.OverlayWidth=760;changed=true;}
  if(p.OverlayHeight<80||p.OverlayHeight>800||Double.IsNaN(p.OverlayHeight)){p.OverlayHeight=155;changed=true;}
  if(p.FastWidth<240||p.FastWidth>2400||Double.IsNaN(p.FastWidth)){p.FastWidth=660;changed=true;}
  if(p.FastHeight<72||p.FastHeight>600||Double.IsNaN(p.FastHeight)){p.FastHeight=115;changed=true;}
  return changed;
 }
 static double FitFontSize(string text,FontFamily family,FontWeight weight,double availW,double availH,double minFs,double maxFs){
  if(String.IsNullOrEmpty(text)||availW<60||availH<20)return Math.Min(maxFs,21);
  var probe=new TextBlock{
   Text=text,FontFamily=family,FontWeight=weight,TextWrapping=TextWrapping.Wrap
  };
  double lo=minFs,hi=maxFs,best=minFs;
  for(int i=0;i<14;i++){
   double mid=(lo+hi)*0.5;
   probe.FontSize=mid;
   probe.LineHeight=mid*1.25;
   probe.Measure(new Size(availW,Double.PositiveInfinity));
   if(probe.DesiredSize.Height<=availH){best=mid;lo=mid;}else hi=mid;
  }
  double fs=Math.Max(minFs,Math.Floor(best*10.0)/10.0);
  while(fs>minFs){
   probe.FontSize=fs;
   probe.LineHeight=fs*1.25;
   probe.Measure(new Size(availW,Double.PositiveInfinity));
   if(probe.DesiredSize.Height<=availH)break;
   fs=Math.Max(minFs,Math.Round(fs-0.2,1));
  }
  return fs;
 }
 static void ApplyFittedFont(Window win,TextBlock target,TextBlock spk,bool autoFit,double manualFs){
  ApplyFittedFont(win,target,spk,null,autoFit,manualFs);
 }
 static double FitDualFontSize(string srcText,string tgtText,FontFamily family,double availW,double availH,double minFs,double maxFs){
  if(String.IsNullOrEmpty(srcText))return FitFontSize(tgtText,family,FontWeights.Medium,availW,availH,minFs,maxFs);
  if(String.IsNullOrEmpty(tgtText))return FitFontSize(srcText,family,FontWeights.Normal,availW,availH,minFs,maxFs);
  if(availW<60||availH<28)return Math.Min(maxFs,18);
  var pSrc=new TextBlock{Text=srcText,FontFamily=family,FontWeight=FontWeights.Normal,TextWrapping=TextWrapping.Wrap};
  var pTgt=new TextBlock{Text=tgtText,FontFamily=family,FontWeight=FontWeights.Medium,TextWrapping=TextWrapping.Wrap};
  double lo=minFs,hi=maxFs,best=minFs;
  for(int i=0;i<14;i++){
   double mid=(lo+hi)*0.5;
   double sFs=Math.Max(8.5,mid*0.72);
   pSrc.FontSize=sFs;pSrc.LineHeight=sFs*1.20;pSrc.Measure(new Size(availW,Double.PositiveInfinity));
   pTgt.FontSize=mid;pTgt.LineHeight=mid*1.25;pTgt.Measure(new Size(availW,Double.PositiveInfinity));
   if(pSrc.DesiredSize.Height+3.0+pTgt.DesiredSize.Height<=availH){best=mid;lo=mid;}else hi=mid;
  }
  double fs=Math.Max(minFs,Math.Floor(best*10.0)/10.0);
  while(fs>minFs){
   double sFs=Math.Max(8.5,fs*0.72);
   pSrc.FontSize=sFs;pSrc.LineHeight=sFs*1.20;pSrc.Measure(new Size(availW,Double.PositiveInfinity));
   pTgt.FontSize=fs;pTgt.LineHeight=fs*1.25;pTgt.Measure(new Size(availW,Double.PositiveInfinity));
   if(pSrc.DesiredSize.Height+3.0+pTgt.DesiredSize.Height<=availH)break;
   fs=Math.Max(minFs,Math.Round(fs-0.2,1));
  }
  return fs;
 }
 static void ApplyFittedFont(Window win,TextBlock target,TextBlock spk,TextBlock hint,bool autoFit,double manualFs){
  if(win==null||target==null)return;
  TextBlock src=(target==caption)?sourceCaption:null;
  bool hasSrc=src!=null&&src.Visibility==Visibility.Visible&&!String.IsNullOrEmpty(src.Text);
  if(!autoFit){
   target.FontSize=manualFs;target.LineHeight=manualFs*1.32;
   if(hasSrc){double sFs=Math.Max(10,Math.Round(manualFs*0.72,1));src.FontSize=sFs;src.LineHeight=sFs*1.20;}
   if(spk!=null)spk.FontSize=Math.Max(12,Math.Min(22,manualFs-2));
   return;
  }
  double wVal=win.ActualWidth>40?win.ActualWidth:win.Width;
  double hVal=win.ActualHeight>40?win.ActualHeight:win.Height;
  bool hasSpk=spk!=null&&spk.Visibility==Visibility.Visible;
  bool hasHint=hint!=null&&hint.Visibility==Visibility.Visible;
  double padH=p.OverlayClickThrough?32.0:36.0;
  double padV=p.OverlayClickThrough?22.0:26.0;
  double spkMaxFs=Math.Max(12.0,Math.Min(21.0,hVal*0.16));
  double headerH=hasSpk?Math.Max(18.0,spkMaxFs*1.38+4.0):(hasHint?18.0:0.0);
  double availW=Math.Max(80.0,wVal-padH);
  double availH=Math.Max(26.0,hVal-padV-headerH);
  double maxFs=Math.Min(72.0,Math.Max(18.0,availH*0.78));
  double fs=hasSrc?FitDualFontSize(src.Text,target.Text,target.FontFamily,availW,availH,9.0,maxFs):FitFontSize(target.Text,target.FontFamily,target.FontWeight,availW,availH,9.0,maxFs);
  if(hasSrc){
   double sFs=Math.Max(8.5,Math.Floor(fs*0.72*10.0)/10.0);
   src.FontSize=sFs;src.LineHeight=sFs*1.20;
   string st=(src.Text??"").TrimStart(),tt=(target.Text??"").TrimStart();
   bool bothFwQuote=st.Length>0&&tt.Length>0&&"「『（“".IndexOf(st[0])>=0&&"「『（“".IndexOf(tt[0])>=0;
   double leadPad=bothFwQuote?Math.Max(0.0,Math.Round((fs-sFs)*0.45,1)):0.0;
   src.Margin=new Thickness(leadPad,0,0,3);
  }
  target.FontSize=fs;target.LineHeight=fs*1.25;
  target.VerticalAlignment=VerticalAlignment.Top;
  if(spk!=null)spk.FontSize=Math.Max(12.0,Math.Min(spkMaxFs,fs*0.82));
 }
 static void SetWinExClickThrough(Window win,bool through){
  if(win==null)return;
  var hwnd=new WindowInteropHelper(win).Handle;
  if(hwnd==IntPtr.Zero)return;
  int ex=GetWindowLong(hwnd,GWL_EXSTYLE);
  ex|=WS_EX_LAYERED|WS_EX_TOOLWINDOW;
  if(through)ex|=WS_EX_TRANSPARENT;else ex&=~WS_EX_TRANSPARENT;
  SetWindowLong(hwnd,GWL_EXSTYLE,ex);
 }
 static void ApplyOverlayStyle(){
  ClampOverlaySettings();
  if(Get<TextBlock>("FontValue")!=null)Get<TextBlock>("FontValue").Text=((int)Math.Round(p.OverlayFontSize)).ToString();
  if(Get<Slider>("OverlayAlpha")!=null&&Math.Abs(Get<Slider>("OverlayAlpha").Value-p.OverlayOpacity)>0.005)Get<Slider>("OverlayAlpha").Value=p.OverlayOpacity;
  if(Get<CheckBox>("ClickThrough")!=null)Get<CheckBox>("ClickThrough").IsChecked=p.OverlayClickThrough;
  var ctBadge=w!=null?w.FindName("ClickThroughBadge") as FrameworkElement:null;
  if(ctBadge!=null)ctBadge.Visibility=p.OverlayClickThrough?Visibility.Visible:Visibility.Collapsed;
  if(Get<CheckBox>("AutoFont")!=null)Get<CheckBox>("AutoFont").IsChecked=p.OverlayAutoFont;
  byte alpha=(byte)Math.Max(0,Math.Min(255,(int)Math.Round(p.OverlayOpacity*255)));
  var tv=p.OverlayClickThrough?Visibility.Collapsed:Visibility.Visible;
  if(overlay!=null){
   if(overlayCard!=null){
    overlayCard.Background=new SolidColorBrush(Color.FromArgb(alpha,12,21,34));
    overlayCard.BorderBrush=p.OverlayClickThrough?Brushes.Transparent:new SolidColorBrush(Color.FromArgb(145,92,190,235));
    overlayCard.BorderThickness=new Thickness(p.OverlayClickThrough?0:1.4);
   }
   if(dragHint!=null)dragHint.Visibility=(p.OverlayClickThrough?Visibility.Collapsed:Visibility.Visible);
   if(speakerLabel!=null&&String.IsNullOrEmpty(CurrentRoleBadge()))speakerLabel.Visibility=Visibility.Collapsed;
   if(resizeGlyph!=null)resizeGlyph.Visibility=tv;
   if(overlayCloseBtn!=null)overlayCloseBtn.Visibility=tv;
   foreach(var th in resizeThumbs)th.Visibility=tv;
   ApplyFittedFont(overlay,caption,speakerLabel,dragHint,p.OverlayAutoFont,p.OverlayFontSize);
   SetWinExClickThrough(overlay,p.OverlayClickThrough);
  }
  if(fastOverlay!=null){
   if(fastCard!=null){
    fastCard.Background=new SolidColorBrush(Color.FromArgb(alpha,30,24,14));
    fastCard.BorderBrush=p.OverlayClickThrough?Brushes.Transparent:new SolidColorBrush(Color.FromArgb(155,245,180,80));
    fastCard.BorderThickness=new Thickness(p.OverlayClickThrough?0:1.4);
   }
   if(fastDragHint!=null)fastDragHint.Visibility=tv;
   if(fastResizeGlyph!=null)fastResizeGlyph.Visibility=tv;
   if(fastCloseBtn!=null)fastCloseBtn.Visibility=tv;
   foreach(var th in fastThumbs)th.Visibility=tv;
   ApplyFittedFont(fastOverlay,fastCaption,fastSpeakerLabel,fastDragHint,p.OverlayAutoFont,Math.Max(14,p.OverlayFontSize-2));
   SetWinExClickThrough(fastOverlay,p.OverlayClickThrough);
  }
 }
 static void SaveOverlayBounds(){
  bool dirty=false;
  if(overlay!=null){
   p.OverlayLeft=overlay.Left;p.OverlayTop=overlay.Top;
   p.OverlayWidth=overlay.Width;p.OverlayHeight=overlay.Height;
   dirty=true;
  }
  if(fastOverlay!=null){
   p.FastLeft=fastOverlay.Left;p.FastTop=fastOverlay.Top;
   p.FastWidth=fastOverlay.Width;p.FastHeight=fastOverlay.Height;
   dirty=true;
  }
  if(dirty)Save();
 }
 static void ToggleClickThrough(){
  p.OverlayClickThrough=!p.OverlayClickThrough;
  ApplyOverlayStyle();Save();
  LiveStatus(p.OverlayClickThrough?"字幕已开启鼠标穿透（Alt+L 恢复拖动与缩放）":"字幕已关闭鼠标穿透（可拖动、边缘缩放或双击切双语）");
  if(p.OverlayClickThrough)ShowToast("字幕已开启鼠标穿透 · 按 Alt+L 恢复拖动与缩放","Warn");
 }
 static void ToggleDual(){
  var dual=Get<CheckBox>("Dual");
  dual.IsChecked=dual.IsChecked!=true;
  Display();
 }
 static Brush RoleBadgeBrush(){
  if(currentLineKind=="thought")return new SolidColorBrush(Color.FromRgb(210,168,255));
  if(currentLineKind=="narration")return new SolidColorBrush(Color.FromRgb(184,199,217));
  return new SolidColorBrush(Color.FromRgb(124,218,245));
 }
 static void Display(){
  string spk=CurrentRoleBadge();
  var brush=RoleBadgeBrush();
  if(Get<TextBlock>("LiveSpeaker")!=null){
   Get<TextBlock>("LiveSpeaker").Text=String.IsNullOrEmpty(spk)?"说话人：—":spk;
   Get<TextBlock>("LiveSpeaker").Foreground=brush;
  }
  if(speakerLabel!=null){
   if(String.IsNullOrEmpty(spk)){speakerLabel.Text="";speakerLabel.Visibility=Visibility.Collapsed;}
   else{speakerLabel.Text="【"+spk+"】";speakerLabel.Foreground=brush;speakerLabel.Visibility=Visibility.Visible;}
  }
  if(caption!=null){
   bool dual=Get<CheckBox>("Dual").IsChecked==true;
   string srcTxt=Box("LiveSource").Text;
   if(sourceCaption!=null){
    if(dual&&!String.IsNullOrEmpty(srcTxt)){sourceCaption.Text=srcTxt;sourceCaption.Visibility=Visibility.Visible;}
    else{sourceCaption.Text="";sourceCaption.Visibility=Visibility.Collapsed;}
   }
   caption.Text=Box("LiveTarget").Text;
   ApplyFittedFont(overlay,caption,speakerLabel,dragHint,p.OverlayAutoFont,p.OverlayFontSize);
  }
  DisplayFast(lastFastText);
 }
 static void DisplayFast(string fastText){
  lastFastText=fastText??"";
  string spk=CurrentSpeakerDisplay();
  string tag=p.FastMtEngine==0?"Google快译":p.FastMtEngine==1?"MyMemory快译":"Argos离线快译";
  if(fastSpeakerLabel!=null){
   fastSpeakerLabel.Text=String.IsNullOrEmpty(spk)?("["+tag+"]"):("["+tag+"] 【"+spk+"】");
   fastSpeakerLabel.Visibility=Visibility.Visible;
  }
  if(fastCaption!=null){
   fastCaption.Text=lastFastText;
   ApplyFittedFont(fastOverlay,fastCaption,fastSpeakerLabel,fastDragHint,p.OverlayAutoFont,Math.Max(14,p.OverlayFontSize-2));
  }
 }
 static Thumb MakeGripFor(Func<Window> getWin,List<Thumb> list,Cursor cursor,HorizontalAlignment ha,VerticalAlignment va,double w,double h,bool left,bool right,bool top,bool bottom){
  var t=new Thumb{Cursor=cursor,HorizontalAlignment=ha,VerticalAlignment=va,Background=Brushes.Transparent,Opacity=0.01};
  if(!Double.IsNaN(w))t.Width=w;
  if(!Double.IsNaN(h))t.Height=h;
  t.DragDelta+=(s,e)=>{
   var win=getWin();
   if(win==null||p.OverlayClickThrough)return;
   double minW=win.MinWidth,minH=win.MinHeight;
   if(right)win.Width=Math.Max(minW,win.Width+e.HorizontalChange);
   if(left){double nw=Math.Max(minW,win.Width-e.HorizontalChange);win.Left+=win.Width-nw;win.Width=nw;}
   if(bottom)win.Height=Math.Max(minH,win.Height+e.VerticalChange);
   if(top){double nh=Math.Max(minH,win.Height-e.VerticalChange);win.Top+=win.Height-nh;win.Height=nh;}
  };
  t.DragCompleted+=delegate{SaveOverlayBounds();};
  list.Add(t);
  return t;
 }
 static Button MakeCloseBtn(string tip,Action onClose){
  var b=new Button{
   Content="×",Width=22,Height=22,Padding=new Thickness(0,-2,0,0),Margin=new Thickness(0,6,9,0),
   HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,
   Background=new SolidColorBrush(Color.FromArgb(170,180,60,70)),Foreground=Brushes.White,
   FontSize=14,FontWeight=FontWeights.Bold,Cursor=Cursors.Hand,ToolTip=tip
  };
  Panel.SetZIndex(b,10);
  b.Click+=delegate{onClose();};
  return b;
 }
 static Grid BuildOverlayRoot(Func<Window> getWin,Border card,TextBlock glyph,Button closeBtn,List<Thumb> thumbs){
  var root=new Grid();
  root.Children.Add(card);
  root.Children.Add(glyph);
  root.Children.Add(MakeGripFor(getWin,thumbs,Cursors.SizeWE,HorizontalAlignment.Left,VerticalAlignment.Stretch,7,Double.NaN,true,false,false,false));
  root.Children.Add(MakeGripFor(getWin,thumbs,Cursors.SizeWE,HorizontalAlignment.Right,VerticalAlignment.Stretch,7,Double.NaN,false,true,false,false));
  root.Children.Add(MakeGripFor(getWin,thumbs,Cursors.SizeNS,HorizontalAlignment.Stretch,VerticalAlignment.Top,Double.NaN,7,false,false,true,false));
  root.Children.Add(MakeGripFor(getWin,thumbs,Cursors.SizeNS,HorizontalAlignment.Stretch,VerticalAlignment.Bottom,Double.NaN,7,false,false,false,true));
  root.Children.Add(MakeGripFor(getWin,thumbs,Cursors.SizeNWSE,HorizontalAlignment.Left,VerticalAlignment.Top,14,14,true,false,true,false));
  root.Children.Add(MakeGripFor(getWin,thumbs,Cursors.SizeNESW,HorizontalAlignment.Right,VerticalAlignment.Top,14,14,false,true,true,false));
  root.Children.Add(MakeGripFor(getWin,thumbs,Cursors.SizeNESW,HorizontalAlignment.Left,VerticalAlignment.Bottom,14,14,true,false,false,true));
  root.Children.Add(MakeGripFor(getWin,thumbs,Cursors.SizeNWSE,HorizontalAlignment.Right,VerticalAlignment.Bottom,18,18,false,true,false,true));
  root.Children.Add(closeBtn);
  return root;
 }
 static void ClampPos(ref double left,ref double top,double wVal,double hVal,double yOffset){
  double vLeft=SystemParameters.VirtualScreenLeft,vTop=SystemParameters.VirtualScreenTop;
  double vW=SystemParameters.VirtualScreenWidth,vH=SystemParameters.VirtualScreenHeight;
  if(Double.IsNaN(left)||left<vLeft-50||left>vLeft+vW-120)left=vLeft+Math.Max(20,(vW-wVal)/2);
  if(Double.IsNaN(top)||top<vTop-20||top>vTop+vH-80)top=vTop+Math.Max(20,vH-hVal-yOffset);
 }
 static void Floating(){
  if(overlay!=null){SaveOverlayBounds();overlay.Close();return;}
  ClampOverlaySettings();
  resizeThumbs.Clear();
  speakerLabel=new TextBlock{
   Foreground=new SolidColorBrush(Color.FromRgb(124,218,245)),
   FontSize=17,FontWeight=FontWeights.Bold,
   IsHitTestVisible=false,Margin=new Thickness(0,0,8,3),Visibility=Visibility.Collapsed,
   Effect=new DropShadowEffect{Color=Colors.Black,BlurRadius=4,ShadowDepth=1,Opacity=0.95}
  };
  dragHint=new TextBlock{
   Text="⋮⋮ 拖动 / 缩放",Foreground=new SolidColorBrush(Color.FromArgb(150,180,210,235)),
   FontSize=11,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,
   IsHitTestVisible=false,Margin=new Thickness(0,1,28,0)
  };
  sourceCaption=new TextBlock{
   Foreground=new SolidColorBrush(Color.FromRgb(184,212,238)),FontSize=Math.Max(10,p.OverlayFontSize*0.72),FontWeight=FontWeights.Normal,
   TextWrapping=TextWrapping.Wrap,LineHeight=Math.Max(10,p.OverlayFontSize*0.72)*1.20,Margin=new Thickness(0,0,0,3),
   IsHitTestVisible=false,Visibility=Visibility.Collapsed,
   Effect=new DropShadowEffect{Color=Colors.Black,BlurRadius=4,ShadowDepth=1,Opacity=0.90}
  };
  caption=new TextBlock{
   Foreground=Brushes.White,FontSize=p.OverlayFontSize,FontWeight=FontWeights.Medium,
   TextWrapping=TextWrapping.Wrap,LineHeight=p.OverlayFontSize*1.25,IsHitTestVisible=false,
   Effect=new DropShadowEffect{Color=Colors.Black,BlurRadius=5,ShadowDepth=1.2,Opacity=0.95}
  };
  var header=new DockPanel{IsHitTestVisible=false,LastChildFill=true};
  DockPanel.SetDock(dragHint,Dock.Right);
  header.Children.Add(dragHint);
  header.Children.Add(speakerLabel);
  var body=new Grid{IsHitTestVisible=false};
  body.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  body.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  body.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
  Grid.SetRow(header,0);Grid.SetRow(sourceCaption,1);Grid.SetRow(caption,2);
  body.Children.Add(header);body.Children.Add(sourceCaption);body.Children.Add(caption);
  overlayCard=new Border{CornerRadius=new CornerRadius(10),Padding=new Thickness(16,10,16,10),Cursor=Cursors.SizeAll,Child=body};
  resizeGlyph=new TextBlock{Text="◢",Foreground=new SolidColorBrush(Color.FromArgb(180,124,218,245)),FontSize=12,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,5,3),IsHitTestVisible=false};
  overlayCloseBtn=MakeCloseBtn("关闭主字幕窗（F10 重新打开）",()=>{SaveOverlayBounds();if(overlay!=null)overlay.Close();});
  var root=BuildOverlayRoot(()=>overlay,overlayCard,resizeGlyph,overlayCloseBtn,resizeThumbs);
  double left=p.OverlayLeft,top=p.OverlayTop;
  ClampPos(ref left,ref top,p.OverlayWidth,p.OverlayHeight,90);
  overlay=new Window{
   ShowActivated=false,ShowInTaskbar=false,Topmost=true,ResizeMode=ResizeMode.NoResize,
   WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,
   Left=left,Top=top,Width=p.OverlayWidth,Height=p.OverlayHeight,MinWidth=260,MinHeight=80,
   Title="VNTranslate 字幕",Content=root
  };
  overlayCard.PreviewMouseLeftButtonDown+=(s,e)=>{
   if(p.OverlayClickThrough)return;
   if(e.ClickCount==2){ToggleDual();e.Handled=true;return;}
   try{overlay.DragMove();SaveOverlayBounds();}catch{}
  };
  overlay.SizeChanged+=delegate{ApplyFittedFont(overlay,caption,speakerLabel,dragHint,p.OverlayAutoFont,p.OverlayFontSize);};
  var menu=new ContextMenu();
  var miDual=new MenuItem{Header="切换双语（F8）"};miDual.Click+=delegate{ToggleDual();};
  var miSpk=new MenuItem{Header="修改当前说话人译名…"};miSpk.Click+=delegate{EditCurrentSpeaker();};
  var miAuto=new MenuItem{Header="切换自动字号"};miAuto.Click+=delegate{p.OverlayAutoFont=!p.OverlayAutoFont;ApplyOverlayStyle();Save();};
  var miThrough=new MenuItem{Header="开启鼠标穿透（Alt+L）"};miThrough.Click+=delegate{ToggleClickThrough();};
  var miHide=new MenuItem{Header="隐藏字幕窗（F10）"};miHide.Click+=delegate{SaveOverlayBounds();overlay.Close();};
  menu.Items.Add(miDual);menu.Items.Add(miSpk);menu.Items.Add(miAuto);menu.Items.Add(miThrough);menu.Items.Add(miHide);
  overlayCard.ContextMenu=menu;
  overlay.SourceInitialized+=delegate{ApplyOverlayStyle();};
  overlay.Closed+=delegate{overlay=null;overlayCard=null;sourceCaption=null;caption=null;speakerLabel=null;dragHint=null;resizeGlyph=null;overlayCloseBtn=null;resizeThumbs.Clear();};
  Display();ApplyOverlayStyle();overlay.Show();
 }
 static void ToggleFastOverlay(){
  if(fastOverlay!=null){SaveOverlayBounds();fastOverlay.Close();return;}
  ClampOverlaySettings();
  fastThumbs.Clear();
  fastSpeakerLabel=new TextBlock{
   Foreground=new SolidColorBrush(Color.FromRgb(255,204,110)),
   FontSize=14,FontWeight=FontWeights.Bold,
   IsHitTestVisible=false,Margin=new Thickness(0,0,8,3)
  };
  fastDragHint=new TextBlock{
   Text="⋮⋮ 快译窗",Foreground=new SolidColorBrush(Color.FromArgb(165,245,200,130)),
   FontSize=11,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,
   IsHitTestVisible=false,Margin=new Thickness(0,1,28,0)
  };
  fastCaption=new TextBlock{
   Foreground=new SolidColorBrush(Color.FromRgb(255,248,230)),FontSize=Math.Max(14,p.OverlayFontSize-2),FontWeight=FontWeights.Medium,
   TextWrapping=TextWrapping.Wrap,LineHeight=Math.Max(14,p.OverlayFontSize-2)*1.25,IsHitTestVisible=false,
   Effect=new DropShadowEffect{Color=Colors.Black,BlurRadius=5,ShadowDepth=1.2,Opacity=0.95}
  };
  var header=new DockPanel{IsHitTestVisible=false,LastChildFill=true};
  DockPanel.SetDock(fastDragHint,Dock.Right);
  header.Children.Add(fastDragHint);header.Children.Add(fastSpeakerLabel);
  var body=new Grid{IsHitTestVisible=false};
  body.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  body.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
  Grid.SetRow(header,0);Grid.SetRow(fastCaption,1);
  body.Children.Add(header);body.Children.Add(fastCaption);
  fastCard=new Border{CornerRadius=new CornerRadius(10),Padding=new Thickness(15,9,15,9),Cursor=Cursors.SizeAll,Child=body};
  fastResizeGlyph=new TextBlock{Text="◢",Foreground=new SolidColorBrush(Color.FromArgb(180,245,180,80)),FontSize=12,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,5,3),IsHitTestVisible=false};
  fastCloseBtn=MakeCloseBtn("关闭快译窗（Alt+K 重新打开）",()=>{SaveOverlayBounds();if(fastOverlay!=null)fastOverlay.Close();});
  var root=BuildOverlayRoot(()=>fastOverlay,fastCard,fastResizeGlyph,fastCloseBtn,fastThumbs);
  double left=p.FastLeft,top=p.FastTop;
  ClampPos(ref left,ref top,p.FastWidth,p.FastHeight,260);
  fastOverlay=new Window{
   ShowActivated=false,ShowInTaskbar=false,Topmost=true,ResizeMode=ResizeMode.NoResize,
   WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,
   Left=left,Top=top,Width=p.FastWidth,Height=p.FastHeight,MinWidth=240,MinHeight=72,
   Title="VNTranslate 快译窗",Content=root
  };
  fastCard.PreviewMouseLeftButtonDown+=(s,e)=>{
   if(p.OverlayClickThrough)return;
   try{fastOverlay.DragMove();SaveOverlayBounds();}catch{}
  };
  fastOverlay.SizeChanged+=delegate{ApplyFittedFont(fastOverlay,fastCaption,fastSpeakerLabel,fastDragHint,p.OverlayAutoFont,Math.Max(14,p.OverlayFontSize-2));};
  var menu=new ContextMenu();
  var miClose=new MenuItem{Header="隐藏快译窗（Alt+K）"};miClose.Click+=delegate{SaveOverlayBounds();fastOverlay.Close();};
  var miThrough=new MenuItem{Header="切换鼠标穿透（Alt+L）"};miThrough.Click+=delegate{ToggleClickThrough();};
  menu.Items.Add(miThrough);menu.Items.Add(miClose);
  fastCard.ContextMenu=menu;
  fastOverlay.SourceInitialized+=delegate{ApplyOverlayStyle();};
  fastOverlay.Closed+=delegate{fastOverlay=null;fastCard=null;fastCaption=null;fastSpeakerLabel=null;fastDragHint=null;fastResizeGlyph=null;fastCloseBtn=null;fastThumbs.Clear();};
  DisplayFast(lastFastText);ApplyOverlayStyle();fastOverlay.Show();
 }
 static void RegisterGlobalHotkeys(){
  var hwnd=new WindowInteropHelper(w).Handle;
  if(hwnd==IntPtr.Zero)return;
  if(mainHook==null){
   mainHook=HwndSource.FromHwnd(hwnd);
   if(mainHook!=null)mainHook.AddHook(HotkeyWndProc);
  }
  registeredHotkeys.Clear();
  if(RegisterHotKey(hwnd,HK_DUAL,MOD_NOREPEAT,0x77))registeredHotkeys.Add(HK_DUAL);
  if(RegisterHotKey(hwnd,HK_PAUSE,MOD_NOREPEAT,0x78))registeredHotkeys.Add(HK_PAUSE);
  if(RegisterHotKey(hwnd,HK_OVERLAY,MOD_NOREPEAT,0x79))registeredHotkeys.Add(HK_OVERLAY);
  if(RegisterHotKey(hwnd,HK_THROUGH,MOD_ALT|MOD_NOREPEAT,0x4C))registeredHotkeys.Add(HK_THROUGH);
  if(RegisterHotKey(hwnd,HK_FAST,MOD_ALT|MOD_NOREPEAT,0x4B))registeredHotkeys.Add(HK_FAST);
  var hint=Get<TextBlock>("HotkeyHint");
  if(hint!=null){
   hint.Text=registeredHotkeys.Count==5?
    "全局热键已就绪：F8 双语 · F9 暂停/继续 · F10 主字幕 · Alt+K 快译窗 · Alt+L 穿透":
    "部分全局热键被其他软件占用（已启用 "+registeredHotkeys.Count+"/5）";
  }
 }
 static void UnregisterGlobalHotkeys(){
  var hwnd=new WindowInteropHelper(w).Handle;
  if(hwnd!=IntPtr.Zero){
   foreach(int id in registeredHotkeys)UnregisterHotKey(hwnd,id);
  }
  registeredHotkeys.Clear();
  if(mainHook!=null){mainHook.RemoveHook(HotkeyWndProc);mainHook=null;}
 }
 static IntPtr HotkeyWndProc(IntPtr hwnd,int msg,IntPtr wParam,IntPtr lParam,ref bool handled){
  if(msg==WM_HOTKEY){
   int id=wParam.ToInt32();
   if(id==HK_DUAL){ToggleDual();handled=true;}
   else if(id==HK_PAUSE){if(IsListening)TogglePause();else{Page(5);Box("LiveTarget").Focus();}handled=true;}
   else if(id==HK_OVERLAY){Floating();handled=true;}
   else if(id==HK_THROUGH){ToggleClickThrough();handled=true;}
   else if(id==HK_FAST){ToggleFastOverlay();handled=true;}
  }
  return IntPtr.Zero;
 }
 static void SetupOverlay(){
  ClampOverlaySettings();
  ApplyOverlayStyle();
  Get<CheckBox>("ClickThrough").Click+=delegate{
   p.OverlayClickThrough=Get<CheckBox>("ClickThrough").IsChecked==true;
   ApplyOverlayStyle();Save();
  };
  Get<CheckBox>("AutoFont").Click+=delegate{
   p.OverlayAutoFont=Get<CheckBox>("AutoFont").IsChecked==true;
   ApplyOverlayStyle();Save();
  };
  Btn("FontDown").Click+=delegate{p.OverlayAutoFont=false;p.OverlayFontSize=Math.Max(10,p.OverlayFontSize-2);ApplyOverlayStyle();Save();};
  Btn("FontUp").Click+=delegate{p.OverlayAutoFont=false;p.OverlayFontSize=Math.Min(42,p.OverlayFontSize+2);ApplyOverlayStyle();Save();};
  Get<Slider>("OverlayAlpha").ValueChanged+=(s,e)=>{
   if(!w.IsLoaded)return;
   p.OverlayOpacity=e.NewValue;ApplyOverlayStyle();
  };
  Get<Slider>("OverlayAlpha").LostMouseCapture+=delegate{Save();};
  Btn("FastFloat").Click+=delegate{ToggleFastOverlay();};
  Get<CheckBox>("FastEnabled").IsChecked=p.FastMtEnabled;
  Get<CheckBox>("FastEnabled").Click+=delegate{
   p.FastMtEnabled=Get<CheckBox>("FastEnabled").IsChecked==true;Save();
   if(p.FastMtEnabled&&fastOverlay==null)ToggleFastOverlay();
  };
  var fastSel=Get<ComboBox>("FastEngine");
  fastSel.SelectedIndex=(p.FastMtEngine>=0&&p.FastMtEngine<=2)?p.FastMtEngine:0;
  fastSel.SelectionChanged+=delegate{p.FastMtEngine=fastSel.SelectedIndex;Save();DisplayFast(lastFastText);};
  Get<CheckBox>("SmartRole").IsChecked=p.SmartRole;
  Get<CheckBox>("SmartRole").Click+=delegate{p.SmartRole=Get<CheckBox>("SmartRole").IsChecked==true;Save();};
 }
}
