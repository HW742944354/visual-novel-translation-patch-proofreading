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
 const int HK_DUAL=9001,HK_PAUSE=9002,HK_OVERLAY=9003,HK_THROUGH=9004;
 [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd,int nIndex);
 [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hWnd,int nIndex,int dwNewLong);
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd,int id,uint fsModifiers,uint vk);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd,int id);
 static Border overlayCard;
 static TextBlock speakerLabel,dragHint,resizeGlyph;
 static List<Thumb> resizeThumbs=new List<Thumb>();
 static HwndSource mainHook;
 static HashSet<int> registeredHotkeys=new HashSet<int>();
 static bool ClampOverlaySettings(){
  bool changed=false;
  if(p.OverlayFontSize<14||p.OverlayFontSize>42||Double.IsNaN(p.OverlayFontSize)){p.OverlayFontSize=21;changed=true;}
  if(p.OverlayOpacity<0.20||p.OverlayOpacity>0.98||Double.IsNaN(p.OverlayOpacity)){p.OverlayOpacity=0.80;changed=true;}
  if(p.OverlayWidth<260||p.OverlayWidth>2400||Double.IsNaN(p.OverlayWidth)){p.OverlayWidth=760;changed=true;}
  if(p.OverlayHeight<80||p.OverlayHeight>800||Double.IsNaN(p.OverlayHeight)){p.OverlayHeight=155;changed=true;}
  return changed;
 }
 static void ApplyOverlayStyle(){
  ClampOverlaySettings();
  if(Get<TextBlock>("FontValue")!=null)Get<TextBlock>("FontValue").Text=((int)Math.Round(p.OverlayFontSize)).ToString();
  if(Get<Slider>("OverlayAlpha")!=null&&Math.Abs(Get<Slider>("OverlayAlpha").Value-p.OverlayOpacity)>0.005)Get<Slider>("OverlayAlpha").Value=p.OverlayOpacity;
  if(Get<CheckBox>("ClickThrough")!=null)Get<CheckBox>("ClickThrough").IsChecked=p.OverlayClickThrough;
  if(overlay==null)return;
  byte alpha=(byte)Math.Max(0,Math.Min(255,(int)Math.Round(p.OverlayOpacity*255)));
  if(overlayCard!=null){
   overlayCard.Background=new SolidColorBrush(Color.FromArgb(alpha,12,21,34));
   overlayCard.BorderBrush=p.OverlayClickThrough?Brushes.Transparent:new SolidColorBrush(Color.FromArgb(145,92,190,235));
   overlayCard.BorderThickness=new Thickness(p.OverlayClickThrough?0:1.4);
  }
  if(dragHint!=null)dragHint.Visibility=p.OverlayClickThrough?Visibility.Collapsed:Visibility.Visible;
  if(resizeGlyph!=null)resizeGlyph.Visibility=p.OverlayClickThrough?Visibility.Collapsed:Visibility.Visible;
  var tv=p.OverlayClickThrough?Visibility.Collapsed:Visibility.Visible;
  foreach(var th in resizeThumbs)th.Visibility=tv;
  if(speakerLabel!=null)speakerLabel.FontSize=Math.Max(13,p.OverlayFontSize-3);
  if(caption!=null){caption.FontSize=p.OverlayFontSize;caption.LineHeight=p.OverlayFontSize*1.36;}
  var hwnd=new WindowInteropHelper(overlay).Handle;
  if(hwnd!=IntPtr.Zero){
   int ex=GetWindowLong(hwnd,GWL_EXSTYLE);
   ex|=WS_EX_LAYERED|WS_EX_TOOLWINDOW;
   if(p.OverlayClickThrough)ex|=WS_EX_TRANSPARENT;else ex&=~WS_EX_TRANSPARENT;
   SetWindowLong(hwnd,GWL_EXSTYLE,ex);
  }
 }
 static void SaveOverlayBounds(){
  if(overlay==null)return;
  p.OverlayLeft=overlay.Left;p.OverlayTop=overlay.Top;
  p.OverlayWidth=overlay.Width;p.OverlayHeight=overlay.Height;
  Save();
 }
 static void ToggleClickThrough(){
  p.OverlayClickThrough=!p.OverlayClickThrough;
  ApplyOverlayStyle();Save();
  LiveStatus(p.OverlayClickThrough?"字幕已开启鼠标穿透（Alt+L 恢复拖动与缩放）":"字幕已关闭鼠标穿透（可拖动、边缘缩放或双击切双语）");
 }
 static void ToggleDual(){
  var dual=Get<CheckBox>("Dual");
  dual.IsChecked=dual.IsChecked!=true;
  Display();
 }
 static void Display(){
  string spk=CurrentSpeakerDisplay();
  if(Get<TextBlock>("LiveSpeaker")!=null)Get<TextBlock>("LiveSpeaker").Text=String.IsNullOrEmpty(spk)?"说话人：—":"说话人："+spk;
  if(speakerLabel!=null){
   if(String.IsNullOrEmpty(spk)){speakerLabel.Text="";speakerLabel.Visibility=Visibility.Collapsed;}
   else{speakerLabel.Text="【"+spk+"】";speakerLabel.Visibility=Visibility.Visible;}
  }
  if(caption!=null)caption.Text=(Get<CheckBox>("Dual").IsChecked==true?Box("LiveSource").Text+"\n":"")+Box("LiveTarget").Text;
 }
 static Thumb MakeGrip(Cursor cursor,HorizontalAlignment ha,VerticalAlignment va,double w,double h,bool left,bool right,bool top,bool bottom){
  var t=new Thumb{Cursor=cursor,HorizontalAlignment=ha,VerticalAlignment=va,Background=Brushes.Transparent,Opacity=0.01};
  if(!Double.IsNaN(w))t.Width=w;
  if(!Double.IsNaN(h))t.Height=h;
  t.DragDelta+=(s,e)=>{
   if(overlay==null||p.OverlayClickThrough)return;
   const double minW=260,minH=80;
   if(right){overlay.Width=Math.Max(minW,overlay.Width+e.HorizontalChange);}
   if(left){
    double nw=Math.Max(minW,overlay.Width-e.HorizontalChange);
    double dx=overlay.Width-nw;
    overlay.Left+=dx;overlay.Width=nw;
   }
   if(bottom){overlay.Height=Math.Max(minH,overlay.Height+e.VerticalChange);}
   if(top){
    double nh=Math.Max(minH,overlay.Height-e.VerticalChange);
    double dy=overlay.Height-nh;
    overlay.Top+=dy;overlay.Height=nh;
   }
  };
  t.DragCompleted+=delegate{SaveOverlayBounds();};
  resizeThumbs.Add(t);
  return t;
 }
 static void Floating(){
  if(overlay!=null){SaveOverlayBounds();overlay.Close();return;}
  ClampOverlaySettings();
  resizeThumbs.Clear();
  speakerLabel=new TextBlock{
   Foreground=new SolidColorBrush(Color.FromRgb(124,218,245)),
   FontSize=Math.Max(13,p.OverlayFontSize-3),FontWeight=FontWeights.Bold,
   IsHitTestVisible=false,Margin=new Thickness(0,0,8,3),Visibility=Visibility.Collapsed,
   Effect=new DropShadowEffect{Color=Colors.Black,BlurRadius=4,ShadowDepth=1,Opacity=0.95}
  };
  dragHint=new TextBlock{
   Text="⋮⋮ 拖动 / 拖拽边缘缩放",Foreground=new SolidColorBrush(Color.FromArgb(150,180,210,235)),
   FontSize=11,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,
   IsHitTestVisible=false,Margin=new Thickness(0,1,4,0)
  };
  caption=new TextBlock{
   Foreground=Brushes.White,FontSize=p.OverlayFontSize,FontWeight=FontWeights.Medium,
   TextWrapping=TextWrapping.Wrap,LineHeight=p.OverlayFontSize*1.36,IsHitTestVisible=false,
   Effect=new DropShadowEffect{Color=Colors.Black,BlurRadius=5,ShadowDepth=1.2,Opacity=0.95}
  };
  var header=new DockPanel{IsHitTestVisible=false,LastChildFill=true};
  DockPanel.SetDock(dragHint,Dock.Right);
  header.Children.Add(dragHint);
  header.Children.Add(speakerLabel);
  var body=new Grid{IsHitTestVisible=false};
  body.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  body.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
  Grid.SetRow(header,0);Grid.SetRow(caption,1);
  body.Children.Add(header);body.Children.Add(caption);
  overlayCard=new Border{
   CornerRadius=new CornerRadius(10),Padding=new Thickness(16,10,16,10),
   Cursor=Cursors.SizeAll,Child=body
  };
  resizeGlyph=new TextBlock{
   Text="◢",Foreground=new SolidColorBrush(Color.FromArgb(180,124,218,245)),
   FontSize=12,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,
   Margin=new Thickness(0,0,5,3),IsHitTestVisible=false
  };
  var root=new Grid();
  root.Children.Add(overlayCard);
  root.Children.Add(resizeGlyph);
  // 8-way resize thumbs (WPF native drag deltas work cleanly with AllowsTransparency=True)
  root.Children.Add(MakeGrip(Cursors.SizeWE,HorizontalAlignment.Left,VerticalAlignment.Stretch,7,Double.NaN,true,false,false,false));
  root.Children.Add(MakeGrip(Cursors.SizeWE,HorizontalAlignment.Right,VerticalAlignment.Stretch,7,Double.NaN,false,true,false,false));
  root.Children.Add(MakeGrip(Cursors.SizeNS,HorizontalAlignment.Stretch,VerticalAlignment.Top,Double.NaN,7,false,false,true,false));
  root.Children.Add(MakeGrip(Cursors.SizeNS,HorizontalAlignment.Stretch,VerticalAlignment.Bottom,Double.NaN,7,false,false,false,true));
  root.Children.Add(MakeGrip(Cursors.SizeNWSE,HorizontalAlignment.Left,VerticalAlignment.Top,14,14,true,false,true,false));
  root.Children.Add(MakeGrip(Cursors.SizeNESW,HorizontalAlignment.Right,VerticalAlignment.Top,14,14,false,true,true,false));
  root.Children.Add(MakeGrip(Cursors.SizeNESW,HorizontalAlignment.Left,VerticalAlignment.Bottom,14,14,true,false,false,true));
  root.Children.Add(MakeGrip(Cursors.SizeNWSE,HorizontalAlignment.Right,VerticalAlignment.Bottom,18,18,false,true,false,true));

  double left=p.OverlayLeft,top=p.OverlayTop;
  double vLeft=SystemParameters.VirtualScreenLeft,vTop=SystemParameters.VirtualScreenTop;
  double vW=SystemParameters.VirtualScreenWidth,vH=SystemParameters.VirtualScreenHeight;
  if(Double.IsNaN(left)||left<vLeft-50||left>vLeft+vW-120)left=vLeft+Math.Max(20,(vW-p.OverlayWidth)/2);
  if(Double.IsNaN(top)||top<vTop-20||top>vTop+vH-80)top=vTop+Math.Max(20,vH-p.OverlayHeight-90);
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
  var menu=new ContextMenu();
  var miDual=new MenuItem{Header="切换双语（F8）"};miDual.Click+=delegate{ToggleDual();};
  var miThrough=new MenuItem{Header="开启鼠标穿透（Alt+L）"};miThrough.Click+=delegate{ToggleClickThrough();};
  var miHide=new MenuItem{Header="隐藏字幕窗（F10）"};miHide.Click+=delegate{SaveOverlayBounds();overlay.Close();};
  menu.Items.Add(miDual);menu.Items.Add(miThrough);menu.Items.Add(miHide);
  overlayCard.ContextMenu=menu;
  overlay.SourceInitialized+=delegate{ApplyOverlayStyle();};
  overlay.Closed+=delegate{overlay=null;overlayCard=null;caption=null;speakerLabel=null;dragHint=null;resizeGlyph=null;resizeThumbs.Clear();};
  Display();ApplyOverlayStyle();overlay.Show();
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
  var hint=Get<TextBlock>("HotkeyHint");
  if(hint!=null){
   hint.Text=registeredHotkeys.Count==4?
    "全局热键已就绪：F8 双语 · F9 暂停/继续 · F10 显隐字幕 · Alt+L 穿透":
    "部分全局热键被其他软件占用（已启用 "+registeredHotkeys.Count+"/4）";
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
   else if(id==HK_PAUSE){if(watcher.IsEnabled)TogglePause();else{Page(5);Box("LiveTarget").Focus();}handled=true;}
   else if(id==HK_OVERLAY){Floating();handled=true;}
   else if(id==HK_THROUGH){ToggleClickThrough();handled=true;}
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
  Btn("FontDown").Click+=delegate{p.OverlayFontSize=Math.Max(14,p.OverlayFontSize-2);ApplyOverlayStyle();Save();};
  Btn("FontUp").Click+=delegate{p.OverlayFontSize=Math.Min(42,p.OverlayFontSize+2);ApplyOverlayStyle();Save();};
  Get<Slider>("OverlayAlpha").ValueChanged+=(s,e)=>{
   if(!w.IsLoaded)return;
   p.OverlayOpacity=e.NewValue;ApplyOverlayStyle();
  };
  Get<Slider>("OverlayAlpha").LostMouseCapture+=delegate{Save();};
 }
}
