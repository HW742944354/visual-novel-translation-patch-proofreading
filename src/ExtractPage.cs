using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Web.Script.Serialization;

partial class App {
 static Extraction current;
 static DataGrid grid;
 static async void Extract(bool scan,string folder=null){
  string path=Selected;
  string[] files=null;
  if(scan){
   if(path==null&&folder==null){Say("请先在游戏库选择游戏。");return;}
  }else{
   var dialog=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Filter="文本资源|*.rpy;*.ks;*.json;*.csv;*.txt"};
   if(dialog.ShowDialog(w)!=true)return;
   files=dialog.FileNames;
  }
  if(IsListening||fetching){Say("请先停止实时翻译。");return;}
  Flush();
  if(busy||!Checkpoint())return;Page(1);focus=null;proof.ItemsSource=null;projectFile=null;
  ResetBatchState();ClearLoadedCandidates();
  Btn("OpenProject").IsEnabled=Btn("Scan").IsEnabled=Btn("Import").IsEnabled=Btn("Export").IsEnabled=false;
  var ssBtn=w.FindName("SmartScan") as Button;if(ssBtn!=null)ssBtn.IsEnabled=false;
  xpFolder=folder;
  grid.ItemsSource=null;current=null;
  var summary=Get<TextBlock>("Summary");
  summary.Text="正在读取本地资源…";summary.ToolTip=null;
  string report=null;
  string legacy=SelectedLegacyEncoding();
  try{
   current=await Task.Run(delegate{
    if(scan){
     string root=folder??Path.GetDirectoryName(path);
     var model=Extraction.Scan(root,legacy);
     if(folder==null&&model.Engine.Contains("XP3"))report=InspectArchives(root);
     return model;
    }
    var result=new Extraction();
    foreach(string f in files)result.Read(f,f,false,legacy);
    return result;
   });
   grid.ItemsSource=current.Rows;
   string encDist=current.FileEncodings.Count==0?"":String.Join(", ",current.FileEncodings.Values.GroupBy(x=>x).OrderByDescending(g=>g.Count()).Select(g=>g.Key+":"+g.Count()));
   string stats=current.FilesScanned>0?"    ·    文件 "+current.FilesScanned+(encDist.Length>0?"（"+encDist+"）":""):"";
   string noise=current.RawCandidates>0?"    ·    候选 "+current.RawCandidates+"（过滤 "+current.FilteredCandidates+"，保留 "+current.Rows.Count+"）":"";
   summary.Text=(folder!=null?folder+" / ":scan?Path.GetFileName(path)+"   /   ":"")+current.Engine+"    ·    "+current.Rows.Count+" 条"+stats+noise+
    (current.Errors.Count>0?"    ·    "+current.Errors.Count+" 项异常，悬停查看":report!=null?"\n"+report:current.Rows.Count==0?"    ·    未发现可读对白，可手动导入源码":"");
   if(current.Errors.Count>0)summary.ToolTip=String.Join("\n",current.Errors);
   Btn("Export").IsEnabled=current.Rows.Count>0;
   if(current.Rows.Count>0)MarkProjectDirty();
   RefreshStagePanels();UpdateWorkflowBanner();UpdateContextBar();
  }catch(Exception e){summary.Text="读取失败："+e.Message;}
  finally{Btn("OpenProject").IsEnabled=Btn("Scan").IsEnabled=Btn("Import").IsEnabled=true;var ssBtn2=w.FindName("SmartScan") as Button;if(ssBtn2!=null)ssBtn2.IsEnabled=true;}
 }
 static void SetupExtraction(){
  grid=Get<DataGrid>("Segments");
  Btn("Adapters").Click+=delegate{try{Directory.CreateDirectory(AdapterCatalog.Folder);System.Diagnostics.Process.Start("explorer.exe","\""+AdapterCatalog.Folder+"\"");}catch(Exception e){Say(e.Message);}};
  Btn("RecordedLines").Click+=delegate{
   if(Selected==null||busy||fetching||IsListening||!Btn("Scan").IsEnabled){Say("请选择游戏并停止监听，等待扫描完成。");return;}
   OpenRecordedLines(Selected);
  };
  SetupBatch();Btn("ExtractPage").Click+=delegate{Page(1);};
  var ss=w.FindName("SmartScan") as Button;if(ss!=null)ss.Click+=delegate{OpenSmartExtractDialog();};
  Btn("Scan").Click+=delegate{Extract(true);};
  Btn("Import").Click+=delegate{Extract(false);};
  Btn("Use").Click+=delegate{
   var seg=grid.SelectedItem as Segment;
   if(seg==null){Say("请先选择一条文本。");return;}
   if(Box("Input").Text.Length>0&&Box("Input").Text!=seg.Text&&MessageBox.Show("替换「单句即时翻译」中的原文及当前译文？","VNTranslate",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   Box("Input").Text=seg.Text;Page(2,false);
   var qte=w.FindName("QuickTranslateExpander") as Expander;if(qte!=null)qte.IsExpanded=true;
  };
  Btn("Export").Click+=delegate{
   if(current==null)return;
   var d=new Microsoft.Win32.SaveFileDialog{Filter="提取结果|*.json",FileName="segments.json"};
   if(d.ShowDialog(w)!=true)return;
   try{
    string data=new JavaScriptSerializer{MaxJsonLength=Int32.MaxValue}.Serialize(current);
    using(var output=new StreamWriter(new FileStream(d.FileName,FileMode.CreateNew,FileAccess.Write)))output.Write(data);
    Say("已导出 "+current.Rows.Count+" 条。");
   }catch(IOException e){Say("请使用未占用的新文件名。"+e.Message);}
    catch(Exception e){Say(e.Message);}
  };
 }
}
