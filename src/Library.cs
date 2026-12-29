using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;

partial class App {
 static string GameTitle(PlayRecord r){return String.IsNullOrWhiteSpace(r.Title)?Path.GetFileNameWithoutExtension(r.Path):r.Title;}
 static ImageSource CoverImage(PlayRecord r,bool large){
  try{
   if(File.Exists(r.Cover)){
    var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;
    image.DecodePixelWidth=large?1300:320;image.UriSource=new Uri(r.Cover);image.EndInit();image.Freeze();return image;
   }
   if(!large&&File.Exists(r.Path)){
    using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(r.Path))
     return Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
   }
  }catch(Exception){}
  return null;
 }
 static string Detect(string path){
  if(!File.Exists(path))return "游戏文件已移动";
  string dir=Path.GetDirectoryName(path);
  if(Extraction.IsXp3(dir))return "吉里吉里 / KAG · XP3  |  推荐窗口 OCR";
  if(File.Exists(Path.Combine(dir,"UnityPlayer.dll")))return "Unity";
  if(Directory.Exists(Path.Combine(dir,"renpy")))return "Ren’Py";
  if(File.Exists(Path.Combine(dir,"js","rmmz_core.js")))return "RPG Maker MZ";
  if(File.Exists(Path.Combine(dir,"www","js","rpg_core.js")))return "RPG Maker MV";
  return "本地游戏";
 }
 static ListBoxItem GameCard(PlayRecord r){
  bool list=p.LibraryList;
  var panel=new DockPanel{Width=list?Double.NaN:157,ToolTip=r.Path};
  var img=CoverImage(r,false);
  var art=new Grid{Height=list?52:99,Width=list?64:157,Background=new LinearGradientBrush(Color.FromRgb(46,83,123),Color.FromRgb(29,48,77),32),ClipToBounds=true};
  if(img!=null)art.Children.Add(new Image{Source=img,Stretch=File.Exists(r.Cover)?Stretch.UniformToFill:Stretch.None});
  else art.Children.Add(new TextBlock{Text="VN",Foreground=Brushes.LightBlue,FontSize=26,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
  if(r.Favorite)art.Children.Add(new TextBlock{Text="★",Foreground=Brushes.Gold,Margin=new Thickness(5)});
  DockPanel.SetDock(art,list?Dock.Left:Dock.Top);panel.Children.Add(art);
  var labels=new StackPanel{Margin=new Thickness(9,6,9,7)};
  labels.Children.Add(new TextBlock{Text=GameTitle(r),Foreground=Brushes.White,TextTrimming=TextTrimming.CharacterEllipsis});
  labels.Children.Add(new TextBlock{Text=r.Starts==0?"尚未启动":Duration(r.Milliseconds)+" · "+r.Starts+" 次",Foreground=Brushes.LightSteelBlue,FontSize=12});
  panel.Children.Add(labels);
  return new ListBoxItem{Tag=r.Path,Content=panel};
 }
 static void LibraryList(string prefer=null){
  string old=prefer??Selected;if(p.Order<0||p.Order>2)p.Order=0;
  string q=Box("SearchGames").Text.Trim();
  Get<TextBlock>("SearchHint").Visibility=q==""?Visibility.Visible:Visibility.Collapsed;
  var matches=p.Games.Select(Stats).Where(r=>(r.Favorite||Get<CheckBox>("FavOnly").IsChecked!=true)&&
    (GameTitle(r)+" "+r.Path).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0);
  var ordered=p.Order==1?matches.OrderBy(GameTitle):p.Order==2?matches.OrderByDescending(r=>r.Milliseconds):matches.OrderByDescending(r=>r.LastUtc);
  titles.Items.Clear();int index=0;
  titles.ItemsPanel=(ItemsPanelTemplate)w.FindResource(p.LibraryList?"Rows":"Tiles");
  foreach(var r in ordered){if(r.Path==old)index=titles.Items.Count;titles.Items.Add(GameCard(r));}
  Get<TextBlock>("GameCount").Text="游戏  "+titles.Items.Count+" / "+p.Games.Count;
  Get<StackPanel>("Empty").Visibility=titles.Items.Count==0?Visibility.Visible:Visibility.Collapsed;
  Get<TextBlock>("EmptyTitle").Text=p.Games.Count==0?"从第一款视觉小说开始":"没有符合条件的游戏";
  Btn("ViewMode").Content=p.LibraryList?"网格":"列表";Btn("Sort").Content="排序 · "+new[]{"最近","名称","时长"}[p.Order];
  if(titles.Items.Count>0)titles.SelectedIndex=index;Details();RenderGame();
 }
 static void Details(){
  string path=Selected;
  foreach(string n in new[]{"Scan","Launch","LiveGo"})Btn(n).Visibility=path==null?Visibility.Collapsed:Visibility.Visible;
  Get<StackPanel>("Manage").Visibility=path==null?Visibility.Collapsed:Visibility.Visible;
  Get<TextBlock>("Engine").Text=path==null?"VNTranslate    /    游戏与汉化":Detect(path);
  Get<TextBlock>("GamePath").Text=path??"支持 Ren’Py、RPG Maker 等游戏";
  Get<Image>("Banner").Source=path==null?null:CoverImage(Stats(path),true);
  Btn("Favorite").Content=path!=null&&Stats(path).Favorite?"★ 已收藏":"☆ 收藏";
 }
 static void SetupLibrary(){
  Box("SearchGames").TextChanged+=delegate{LibraryList();};
  Get<CheckBox>("FavOnly").Click+=delegate{LibraryList();};
  Btn("ViewMode").Click+=delegate{p.LibraryList=!p.LibraryList;Save();LibraryList();};
  Btn("Sort").Click+=delegate{p.Order=(p.Order+1)%3;Save();LibraryList();};
  Btn("Favorite").Click+=delegate{var r=Stats(Selected);r.Favorite=!r.Favorite;Save();LibraryList();};
  Btn("RenameGame").Click+=delegate{var r=Stats(Selected);string t=EditText("游戏名称 · 留空恢复文件名",GameTitle(r));if(t!=null){r.Title=t.Trim();Save();LibraryList();}};
  Btn("Cover").Click+=delegate{
   var d=new Microsoft.Win32.OpenFileDialog{Filter="封面|*.png;*.jpg;*.jpeg;*.bmp"};
   if(d.ShowDialog(w)==true){Stats(Selected).Cover=d.FileName;Save();LibraryList();}
  };
  Btn("LiveGo").Click+=delegate{if(!watcher.IsEnabled&&Japanese.HasEnglish&&String.Equals(Path.GetFileName(Selected),"sakusaku.exe",StringComparison.OrdinalIgnoreCase))Get<ComboBox>("Languages").SelectedItem=Japanese.English;Page(5);};
  Get<DockPanel>("Games").Drop+=(s,e)=>{var paths=e.Data.GetData(DataFormats.FileDrop) as string[];if(paths!=null)foreach(string path in paths)AddGame(path);};
 }
}
