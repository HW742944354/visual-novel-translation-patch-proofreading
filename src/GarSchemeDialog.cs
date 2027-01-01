using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

/// <summary>
/// GARbro XP3 encryption scheme browser (ported from KiriKiri 工坊 v2.3):
/// searchable/sortable scheme list, type filter, and heuristic auto-probing.
/// </summary>
public class GarSchemeDialog : Window {
 readonly string archivePath;
 readonly List<GarSchemeEntry> allSchemes;
 readonly DataGrid grid=new DataGrid();
 readonly TextBox searchBox=new TextBox();
 readonly ComboBox filterBox=new ComboBox();
 readonly TextBlock countText=new TextBlock();
 readonly TextBlock statusText=new TextBlock();
 readonly Button useButton=new Button();
 readonly Button autoButton=new Button();
 readonly Button cancelButton=new Button();
 bool probing;
 bool closed;
 CancellationTokenSource probeCts;

 readonly bool repackMode;
 public string SelectedScheme;
 public string SelectedSchemeType;
 public bool UsedAuto;
 public int AutoScore;

 public GarSchemeDialog(Window owner,string archivePath,IList<GarSchemeEntry> schemes)
  :this(owner,archivePath,schemes,false){}

 public GarSchemeDialog(Window owner,string archivePath,IList<GarSchemeEntry> schemes,bool repackMode){
  this.archivePath=archivePath;
  this.repackMode=repackMode;
  allSchemes=(schemes??new List<GarSchemeEntry>()).ToList();
  Title=repackMode?"GARbro 加密方案库 — 选择 XP3 重打包方案":"GARbro 加密方案库 — 选择 XP3 专用方案";Owner=owner;
  App.ApplyAppIcon(this);
  Width=980;Height=640;MinWidth=860;MinHeight=480;
  WindowStartupLocation=WindowStartupLocation.CenterOwner;
  Background=new SolidColorBrush(Color.FromRgb(17,27,41));
  Foreground=new SolidColorBrush(Color.FromRgb(232,240,251));
  FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=13;
  Closing+=delegate{closed=true;if(probeCts!=null){try{probeCts.Cancel();}catch{}}};
  DevTheme.AttachEscClose(this);

  var root=new DockPanel{Margin=new Thickness(14)};
  var intro=new TextBlock{
   Text=repackMode
    ?"共 "+allSchemes.Count+" 个 GARbro XP3 方案（具体支持与已知风险见「打包支持」列）。选中支持打包的方案后点击「使用所选方案」。"
    :"共 "+allSchemes.Count+" 个 GARbro XP3 方案（含无加密标题）。可按类型筛选或搜索标题，选中后点击「使用所选方案」；也可对当前可见列表的前 240 条自动试探。",
   TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8),
   Foreground=new SolidColorBrush(Color.FromRgb(145,173,204)),FontSize=12
  };
  DockPanel.SetDock(intro,Dock.Top);root.Children.Add(intro);

  var filterRow=new WrapPanel{Margin=new Thickness(0,0,0,6),VerticalAlignment=VerticalAlignment.Center};
  filterRow.Children.Add(new TextBlock{Text="搜索",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,6,0)});
  searchBox.Width=300;searchBox.Padding=new Thickness(6,4,6,4);searchBox.Background=new SolidColorBrush(Color.FromRgb(25,42,64));
  searchBox.Foreground=Brushes.White;searchBox.CaretBrush=Brushes.White;searchBox.BorderBrush=new SolidColorBrush(Color.FromRgb(53,75,100));
  filterRow.Children.Add(searchBox);
  filterRow.Children.Add(new TextBlock{Text="类型",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,6,0)});
  filterBox.Width=240;DevTheme.ApplyDarkCombo(filterBox);
  filterRow.Children.Add(filterBox);
  countText.VerticalAlignment=VerticalAlignment.Center;countText.Margin=new Thickness(12,0,0,0);
  countText.Foreground=new SolidColorBrush(Color.FromRgb(135,212,245));countText.FontSize=12;
  filterRow.Children.Add(countText);
  DockPanel.SetDock(filterRow,Dock.Top);root.Children.Add(filterRow);

  var bottom=new StackPanel{Margin=new Thickness(0,8,0,0)};
  statusText.Text=repackMode?"请选择一个支持打包的 XP3 加密方案。":"选择一个方案，或运行自动试探。";statusText.TextWrapping=TextWrapping.Wrap;
  statusText.Foreground=new SolidColorBrush(Color.FromRgb(135,212,245));statusText.Margin=new Thickness(0,0,0,6);
  bottom.Children.Add(statusText);
  var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
  useButton.Content="使用所选方案";useButton.IsEnabled=false;StyleButton(useButton,Color.FromRgb(19,127,112));
  autoButton.Content="自动试探当前列表";StyleButton(autoButton,Color.FromRgb(138,90,25));
  if(repackMode)autoButton.Visibility=Visibility.Collapsed;
  cancelButton.Content="取消";StyleButton(cancelButton,Color.FromRgb(50,72,96));
  row.Children.Add(useButton);row.Children.Add(autoButton);row.Children.Add(cancelButton);
  bottom.Children.Add(row);
  DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);

  grid.AutoGenerateColumns=false;grid.IsReadOnly=true;grid.SelectionMode=DataGridSelectionMode.Single;
  grid.SelectionUnit=DataGridSelectionUnit.FullRow;grid.CanUserAddRows=false;grid.CanUserSortColumns=true;
  grid.Background=new SolidColorBrush(Color.FromRgb(14,24,38));grid.Foreground=new SolidColorBrush(Color.FromRgb(232,240,251));
  grid.RowBackground=new SolidColorBrush(Color.FromRgb(20,33,51));grid.AlternatingRowBackground=new SolidColorBrush(Color.FromRgb(27,43,64));
  grid.BorderThickness=new Thickness(0);grid.HeadersVisibility=DataGridHeadersVisibility.Column;
  grid.Columns.Add(new DataGridTextColumn{Header="加密类型",Binding=new System.Windows.Data.Binding("Type"),Width=new DataGridLength(220)});
  if(repackMode)grid.Columns.Add(new DataGridTextColumn{Header="打包支持",Binding=new System.Windows.Data.Binding("RepackSupport"),Width=new DataGridLength(240)});
  grid.Columns.Add(new DataGridTextColumn{Header="游戏 / 方案标题",Binding=new System.Windows.Data.Binding("Title"),Width=new DataGridLength(1,DataGridLengthUnitType.Star)});
  grid.SelectionChanged+=delegate{var sel=grid.SelectedItem as GarSchemeEntry;useButton.IsEnabled=!probing&&sel!=null&&(!repackMode||sel.SupportsRepack);};
  grid.MouseDoubleClick+=delegate(object s,System.Windows.Input.MouseButtonEventArgs e){
   var src=e.OriginalSource as DependencyObject;
   System.Windows.Controls.DataGridRow drow=null;
   while(src!=null){drow=src as System.Windows.Controls.DataGridRow;if(drow!=null)break;src=System.Windows.Media.VisualTreeHelper.GetParent(src);}
   if(drow!=null)AcceptSelection();
  };
  root.Children.Add(grid);
  Content=root;

  filterBox.Items.Add(new ComboBoxItem{Content="全部类型",Tag="__all__"});
  if(repackMode){
   filterBox.Items.Add(new ComboBoxItem{Content="可尝试重打包（含风险/未验证）",Tag="__repack_ok__"});
   filterBox.Items.Add(new ComboBoxItem{Content="仅已验证无风险方案",Tag="__repack_verified__"});
  }
  filterBox.Items.Add(new ComboBoxItem{Content="全部加密方案",Tag="__enc__"});
  filterBox.Items.Add(new ComboBoxItem{Content="仅无加密方案",Tag="__nocrypt__"});
  foreach(string t in allSchemes.Select(x=>x.Type??"").Distinct().OrderBy(x=>x,StringComparer.OrdinalIgnoreCase))
   filterBox.Items.Add(new ComboBoxItem{Content=t,Tag="type:"+t});
  filterBox.SelectedIndex=repackMode?1:0;
  searchBox.TextChanged+=delegate{ApplyFilter();};
  filterBox.SelectionChanged+=delegate{ApplyFilter();};
  searchBox.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter)AcceptSelection();};
  useButton.Click+=delegate{AcceptSelection();};
  autoButton.Click+=async delegate{await OnAutoClick();};
  cancelButton.Click+=delegate{Close();};
  ApplyFilter();
  Loaded+=(s,e)=>searchBox.Focus();
 }

 static void StyleButton(Button b,Color bg){
  b.Background=new SolidColorBrush(bg);b.Foreground=Brushes.White;
  b.Padding=new Thickness(12,6,12,6);b.Margin=new Thickness(0,0,8,0);b.BorderThickness=new Thickness(0);
  b.Cursor=System.Windows.Input.Cursors.Hand;
 }

 void ApplyFilter(){
  if(closed)return;
  string kw=(searchBox.Text??"").Trim();
  string sel="__all__";
  var item=filterBox.SelectedItem as ComboBoxItem;if(item!=null)sel=item.Tag as string??"__all__";
  var view=allSchemes.Where(delegate(GarSchemeEntry s){
   if(kw.Length>0&&(s.Title??"").IndexOf(kw,StringComparison.OrdinalIgnoreCase)<0&&(s.Type??"").IndexOf(kw,StringComparison.OrdinalIgnoreCase)<0)return false;
   if(sel=="__repack_ok__")return s.SupportsRepack;
   if(sel=="__repack_verified__"){string lbl=s.RepackSupport??"";return s.SupportsRepack&&lbl.IndexOf('⚠')<0&&lbl.IndexOf('？')<0;}
   if(sel=="__enc__")return !s.IsNoCrypt;
   if(sel=="__nocrypt__")return s.IsNoCrypt;
   if(sel.StartsWith("type:",StringComparison.Ordinal))return String.Equals(s.Type??"",sel.Substring(5),StringComparison.OrdinalIgnoreCase);
   return true;
  }).OrderBy(x=>x.Type??"",StringComparer.OrdinalIgnoreCase).ThenBy(x=>x.Title??"",StringComparer.OrdinalIgnoreCase).ToList();
  grid.ItemsSource=view;
  int enc=view.Count(x=>!x.IsNoCrypt);
  countText.Text="显示 "+view.Count+" / "+allSchemes.Count+" · 加密 "+enc;
  useButton.IsEnabled=false;
 }

 List<GarSchemeEntry> GetVisibleSchemes(){
  var list=new List<GarSchemeEntry>();
  foreach(object it in grid.Items){var s=it as GarSchemeEntry;if(s!=null)list.Add(s);}
  return list;
 }

 void AcceptSelection(){
  if(probing||closed)return;
  var s=grid.SelectedItem as GarSchemeEntry;
  if(s==null){statusText.Text="请先在列表中选择一个方案。";return;}
  if(repackMode&&!s.SupportsRepack){statusText.Text="该方案无法用于重打包："+s.RepackSupport;return;}
  SelectedScheme=s.Title;SelectedSchemeType=s.Type;UsedAuto=false;AutoScore=0;DialogResult=true;Close();
 }

 async Task OnAutoClick(){
  if(closed)return;
  if(probing){
   if(probeCts!=null){try{probeCts.Cancel();}catch{}}
   statusText.Text="正在取消自动试探…";
   return;
  }
  var visible=GetVisibleSchemes();
  if(visible.Count==0){statusText.Text="当前筛选列表为空，无法自动试探。";return;}
  int take=Math.Min(visible.Count,240);
  var candidates=visible.Take(take).Select(x=>x.Title).ToList();
  if(take>1){
   var ans=MessageBox.Show(this,"将自动试探当前列表的前 "+take+" 个方案，可能需要一些时间。\n\n继续吗？","自动试探",MessageBoxButton.YesNo,MessageBoxImage.Question);
   if(ans!=MessageBoxResult.Yes)return;
  }
  probing=true;useButton.IsEnabled=false;autoButton.Content="取消试探";searchBox.IsEnabled=false;filterBox.IsEnabled=false;
  probeCts=new CancellationTokenSource();
  var cts=probeCts;
  statusText.Text="正在自动试探 0 / "+take+"…";
  try{
   var res=await Task.Run(()=>ArchiveExternal.AttemptGarbro(archivePath,candidates,(i,t,nm,score)=>{
    if(closed||cts.IsCancellationRequested)return;
    Dispatcher.BeginInvoke(new Action(()=>{if(!closed)statusText.Text=String.Format("自动试探 {0} / {1} · {2} · 评分 {3}",i,t,nm,score);}));
   },cts.Token));
   if(closed)return;
   if(res.Cancelled){statusText.Text="已取消自动试探。";return;}
   if(!String.IsNullOrEmpty(res.Scheme)&&res.Score>0){
    var match=allSchemes.FirstOrDefault(x=>String.Equals(x.Title,res.Scheme,StringComparison.Ordinal));
    SelectedScheme=res.Scheme;SelectedSchemeType=match!=null?(match.Type??""):"";UsedAuto=true;AutoScore=res.Score;DialogResult=true;Close();
   }else{
    statusText.Text="自动试探未找到可用方案。"+(String.IsNullOrEmpty(res.Error)?"":(" "+res.Error));
    MessageBox.Show(this,statusText.Text,"自动试探",MessageBoxButton.OK,MessageBoxImage.Warning);
   }
  }catch(Exception ex){
   if(!closed){statusText.Text="自动试探失败："+ex.Message;MessageBox.Show(this,statusText.Text,"自动试探",MessageBoxButton.OK,MessageBoxImage.Warning);}
  }finally{
   if(probeCts!=null)try{probeCts.Dispose();}catch{}
   probing=false;probeCts=null;
   if(!closed){autoButton.Content="自动试探当前列表";searchBox.IsEnabled=true;filterBox.IsEnabled=true;useButton.IsEnabled=grid.SelectedItem is GarSchemeEntry;}
  }
 }
}
