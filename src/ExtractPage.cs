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
 static async void Extract(bool scan,string folder=null,bool skipUnsavedConfirm=false){
  string path=Selected;
  string[] files=null;
  if(IsListening||fetching){Say("请先停止实时翻译。");return;}
  if(busy){Say("正在执行其他任务，请稍候。");return;}
  if(scan){
   if(path==null&&folder==null){Say("请先在游戏库选择游戏。");return;}
  }else{
   var dialog=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Filter="文本资源|*.rpy;*.ks;*.json;*.csv;*.txt"};
   if(dialog.ShowDialog(w)!=true)return;
   files=dialog.FileNames;
  }
  if(!skipUnsavedConfirm&&!ConfirmUnsavedProject())return;
  Page(1,false);
  busy=true;
  var summary=Get<TextBlock>("Summary");
  string report=null;
  try{
   SetBatchControlsEnabled(false);
   foreach(var n in new[]{"Scan","Batch","ProofBatch","SaveProject"}){
    var b=w.FindName(n) as Button;if(b!=null)b.IsEnabled=false;
   }
   summary.Text="正在读取本地资源…";summary.ToolTip=null;
   string legacy=SelectedLegacyEncoding();
   var model=await Task.Run(delegate{
    if(scan){
     string root=folder??Path.GetDirectoryName(path);
     var scanned=Extraction.Scan(root,legacy);
     if(folder==null&&scanned.Engine.Contains("XP3"))report=InspectArchives(root);
     return scanned;
    }
    var result=new Extraction();
    foreach(string f in files)result.Read(f,f,false,legacy);
    return result;
   });
   bool hasOld=current!=null&&current.Rows!=null&&current.Rows.Count>0;
   if(model==null||(model.Rows.Count==0&&model.Errors.Count>0)){
    string errHead=model!=null&&model.Errors.Count>0?model.Errors[0]:"无读取结果";
    summary.Text="读取失败"+(hasOld?"（已保留原工程）":"")+"："+errHead;
    if(model!=null&&model.Errors.Count>0)summary.ToolTip=String.Join("\n",model.Errors);
    return;
   }
   if(model.Rows.Count==0&&hasOld){
    summary.Text=(folder!=null?folder+" / ":scan?Path.GetFileName(path)+"   /   ":"")+model.Engine+"    ·    未发现可读对白，已保留原工程"+(report!=null?"\n"+report:"");
    return;
   }
   if(sessionFile!=null)ClearSession();
   focus=null;proof.ItemsSource=null;xpFolder=folder;projectFile=null;
   ResetBatchState();ClearLoadedCandidates();
   current=model;grid.ItemsSource=current.Rows;
   string encDist=current.FileEncodings.Count==0?"":String.Join(", ",current.FileEncodings.Values.GroupBy(x=>x).OrderByDescending(g=>g.Count()).Select(g=>g.Key+":"+g.Count()));
   string stats=current.FilesScanned>0?"    ·    文件 "+current.FilesScanned+(encDist.Length>0?"（"+encDist+"）":""):"";
   string noise=current.RawCandidates>0?"    ·    候选 "+current.RawCandidates+"（过滤 "+current.FilteredCandidates+"，保留 "+current.Rows.Count+"）":"";
   summary.Text=(folder!=null?folder+" / ":scan?Path.GetFileName(path)+"   /   ":"")+current.Engine+"    ·    "+current.Rows.Count+" 条"+stats+noise+
    (current.Errors.Count>0?"    ·    "+current.Errors.Count+" 项异常，悬停查看":report!=null?"\n"+report:current.Rows.Count==0?"    ·    未发现可读对白，可手动导入源码":"");
   if(current.Errors.Count>0)summary.ToolTip=String.Join("\n",current.Errors);
   if(current.Rows.Count>0)MarkProjectDirty();else ClearProjectDirty();
   RefreshStagePanels();UpdateWorkflowBanner();UpdateContextBar();
  }catch(Exception e){summary.Text="读取失败："+e.Message;}
  finally{
   busy=false;
   SetBatchControlsEnabled(true);
   foreach(var n in new[]{"Scan","Batch","ProofBatch","SaveProject"}){
    var b=w.FindName(n) as Button;if(b!=null)b.IsEnabled=true;
   }
   Btn("Export").IsEnabled=current!=null&&current.Rows!=null&&current.Rows.Count>0;
   try{ShowProof();}catch{}
  }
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
