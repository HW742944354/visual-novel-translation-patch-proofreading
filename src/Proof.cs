using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.VisualBasic.FileIO;

partial class App {
 static DataGrid proof;
 static Segment focus;
 static bool changing;
 static void Change(Segment r,string value){
  if(r.Locked||value==r.Target)return;
  r.History.Add(r.Target??"");r.Target=value;
 }
 static void Flush(){
  if(focus!=null&&!changing&&Box("ProofText").Text!=(focus.Target??""))Change(focus,Box("ProofText").Text);
 }
 static void ShowProof(){
  changing=true;focus=proof.SelectedItem as Segment;
  Box("ProofText").Text=focus==null?"":focus.Target;
  Box("ProofSource").Text=focus==null?"":focus.Text;
  Box("ProofText").IsReadOnly=focus==null||focus.Locked;
  Btn("ProofLock").Content=focus!=null&&focus.Locked?"解锁":"保存并锁定";
  changing=false;
  RefreshDualCandidatePanel();
 }
 static void FilterProof(){
  if(current==null)return;
  Flush();focus=null;
  var q=Box("Query").Text;
  var cb=Get<ComboBox>("ProofFilter");
  int mode=cb!=null?cb.SelectedIndex:0;
  bool onlyOpen=Get<CheckBox>("OnlyOpen").IsChecked==true;
  var list=current.Rows.Where(r=>(!onlyOpen||!r.Locked)&&
   PatchWorkbench.FilterMatch(r,mode,Issue)&&
   String.Join(" ",r.Text,r.Role,r.Location,r.Target).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0).ToList();
  proof.ItemsSource=list;
  var cnt=Get<TextBlock>("ProofCount");
  if(cnt!=null)cnt.Text="显示 "+list.Count+" / "+current.Rows.Count+(String.IsNullOrEmpty(xpFolder)?"":" · 已绑 XP3 工作副本");
  proof.SelectedIndex=proof.Items.Count>0?0:-1;ShowProof();UpdateProofBatchSummary();UpdateWorkflowBanner();
 }
 static string Tokens(string s){
  return String.Join("|",Regex.Matches(s,@"\\(?:[A-Za-z]+\[\d+\]|.)|\[[^\]\r\n]+\]|\{[^}\r\n]+\}|%\d*[$]?[sdif]").Cast<Match>().Select(m=>m.Value).OrderBy(x=>x));
 }
 static string Issue(Segment s){
  if(String.IsNullOrWhiteSpace(s.Target))return "空译文";
  if(Tokens(s.Text)!=Tokens(s.Target))return "变量或控制符不一致";
  if(s.Text==s.Target)return "原译相同";
  foreach(var term in ((p.GlobalTerms??"")+"\n"+(current.Terms??"")).Split('\n')){
   int split=term.IndexOf('=');
   if(split>0&&s.Text.Contains(term.Substring(0,split).Trim())&&!s.Target.Contains(term.Substring(split+1).Trim()))return "术语不符";
  }
  if(s.Target.Length<500&&Regex.IsMatch(s.Target,@"(.{5,80})\1\1"))return "疑似重复";
  if(s.Target.Length>Math.Max(80,s.Text.Length*3))return "检查长度";
  if(String.Join(",",Regex.Matches(s.Text,@"\d+").Cast<Match>())!=String.Join(",",Regex.Matches(s.Target,@"\d+").Cast<Match>()))return "数字变化";
  return "";
 }
 static string Csv(string s){
  s=s??"";if(Regex.IsMatch(s,@"^[\s]*[=+@'-]"))s="'"+s;
  return "\""+s.Replace("\"","\"\"")+"\"";
 }
 static void WriteRows(string path){
  using(var writer=new StreamWriter(new FileStream(path,FileMode.CreateNew),new UTF8Encoding(true))){
   writer.WriteLine("Location,Role,Text,Target,Locked");
   foreach(var r in current.Rows)writer.WriteLine(String.Join(",",new[]{r.Location,r.Role,r.Text,r.Target,r.Locked.ToString()}.Select(Csv)));
  }
 }
 static int Merge(string path){
  var index=current.Rows.ToDictionary(r=>r.Location);
  var updates=new Dictionary<Segment,string>();
  using(var csv=new TextFieldParser(path,Encoding.UTF8,true)){
   csv.SetDelimiters(",");csv.TrimWhiteSpace=false;
   if(String.Join(",",csv.ReadFields())!="Location,Role,Text,Target,Locked")throw new Exception("列名与工程不符");
   while(!csv.EndOfData){
    var a=csv.ReadFields().Select(x=>Regex.IsMatch(x,@"^'\s*[=+@'-]")?x.Substring(1):x).ToArray();
    Segment row;
    if(a.Length!=5||!index.TryGetValue(a[0],out row)||row.Text!=a[2])throw new Exception("原文或位置不符，未合并。");
    if(!row.Locked&&a[3]!=""&&a[3]!=row.Target)updates.Add(row,a[3]);
   }
  }
  foreach(var u in updates)Change(u.Key,u.Value);
  return updates.Count;
 }
 static void SetupProof(){
  Btn("AuditSpeakers").Click+=delegate{try{AuditSpeakers();}catch(Exception e){Say(e.Message);}};
  Btn("AuditFonts").Click+=delegate{try{AuditFonts();}catch(Exception e){Say(e.Message);}};
  Btn("ImportPatchWork").Click+=delegate{ImportPatchWorkbench();};
  Btn("RebuildPatch").Click+=delegate{RebuildPatchWorkbench();};
  var pb=w.FindName("ProofBatch") as Button;if(pb!=null)pb.Click+=delegate{StartBatchTranslate();};
  var prf=w.FindName("ProofRetryFailed") as Button;if(prf!=null)prf.Click+=delegate{StartBatchTranslateEx(true);};
  var pfl=w.FindName("ProofFailedList") as Button;if(pfl!=null)pfl.Click+=delegate{
   if(current==null||batchFailed.Count==0){Say("当前没有记录的批量失败行。");return;}
   Page(3);
   Flush();focus=null;
   var list=current.Rows.Where(r=>r.Location!=null&&batchFailed.ContainsKey(r.Location)).ToList();
   proof.ItemsSource=list;
   var cnt=Get<TextBlock>("ProofCount");
   if(cnt!=null)cnt.Text="失败行 "+list.Count+" / "+current.Rows.Count;
   proof.SelectedIndex=list.Count>0?0:-1;ShowProof();
   Say("已筛出 "+list.Count+" 条失败行，可在「工程与翻译」点「重试失败」或逐条人工修正。");
  };
  var ps=w.FindName("ProofScope") as ComboBox;if(ps!=null)ps.SelectionChanged+=delegate{
   if(refreshingScopes)return;
   var sc=ps.SelectedItem as BatchScope;
   batchScopePrefix=sc!=null?(sc.Prefix??""):"";
   UpdateProofBatchSummary();
  };
  var gdc=w.FindName("GenDualCand") as Button;if(gdc!=null)gdc.Click+=delegate{CompareLine();};
  var sfq=w.FindName("SendFocusToQuick") as Button;if(sfq!=null)sfq.Click+=delegate{
   if(focus==null||String.IsNullOrWhiteSpace(focus.Text)){Say("请先在表格中选中一行。");return;}
   if((Box("Input").Text.Length>0&&Box("Input").Text!=focus.Text)||(Box("Output").Text.Length>0&&Box("Output").Text!=(focus.Target??""))){
    if(MessageBox.Show("替换「单句即时翻译」中现有的原文和译文？","VNTranslate",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   }
   Box("Input").Text=focus.Text;
   Box("Output").Text=focus.Target??"";
   Page(2,false);
   var qte=w.FindName("QuickTranslateExpander") as Expander;if(qte!=null)qte.IsExpanded=true;
   Say("已将当前行原文和译文填入「工程与翻译 → 单句即时翻译」。");
  };
  var ao=w.FindName("AdoptOffline") as Button;if(ao!=null)ao.Click+=delegate{AdoptFromPanel(true);};
  var an=w.FindName("AdoptOnline") as Button;if(an!=null)an.Click+=delegate{AdoptFromPanel(false);};
  var pf=Get<ComboBox>("ProofFilter");if(pf!=null)pf.SelectionChanged+=delegate{if(current!=null)FilterProof();};
  Btn("ExportLockedMap").Click+=delegate{ExportLockedMap();};
  Btn("LoadAlignedCandidates").Click+=delegate{LoadAlignedCandidates();};
  Btn("CompareLine").Click+=delegate{CompareLine();};
  Btn("SetSub").Click+=delegate{Flush();SubtitleAction(false);};
  Btn("UnsetSub").Click+=delegate{SubtitleAction(true);};
  proof=Get<DataGrid>("ProofGrid");Btn("ResetList").Click+=delegate{Box("Query").Clear();Get<CheckBox>("OnlyOpen").IsChecked=false;var cb=Get<ComboBox>("ProofFilter");if(cb!=null)cb.SelectedIndex=0;FilterProof();};
  proof.SelectionChanged+=delegate{Flush();ShowProof();};
  Box("ProofText").LostFocus+=delegate{Flush();if(focus!=null){Checkpoint();proof.Items.Refresh();}};
  Box("Query").TextChanged+=delegate{FilterProof();};
  Get<CheckBox>("OnlyOpen").Click+=delegate{FilterProof();};
  Btn("ProofNext").Click+=delegate{
   if(focus==null)return;Flush();if(!Checkpoint())return;
   if(proof.SelectedIndex+1<proof.Items.Count)proof.SelectedIndex++;
   proof.ScrollIntoView(proof.SelectedItem);Box("ProofText").Focus();
  };
  Btn("ProofLock").Click+=delegate{
   if(focus==null)return;Flush();
   if(!focus.Locked&&String.IsNullOrWhiteSpace(focus.Target)){Say("请先填写译文。");return;}
   focus.Locked=!focus.Locked;Checkpoint();proof.Items.Refresh();ShowProof();
   if(Get<CheckBox>("OnlyOpen").IsChecked==true)FilterProof();
  };
  Btn("Undo").Click+=delegate{
   if(focus==null||focus.Locked||focus.History.Count==0)return;
   focus.Target=focus.History.Last();focus.History.RemoveAt(focus.History.Count-1);ShowProof();Checkpoint();proof.Items.Refresh();
  };
  Btn("Replace").Click+=delegate{
   if(current==null||current.Rows==null||current.Rows.Count==0){Say("请先打开工程。");return;}
   string q=Box("Query").Text;if(q==""){Say("请在搜索框输入待替换内容。");return;}
   var value=EditText("替换全部未锁定译文中的「"+q+"」为","");if(value==null)return;
   foreach(var r in current.Rows.Where(x=>!String.IsNullOrEmpty(x.Target)))Change(r,r.Target.Replace(q,value));
   ShowProof();Checkpoint();FilterProof();
  };
  Btn("Check").Click+=delegate{
   if(current==null||current.Rows==null||current.Rows.Count==0){Say("请先打开工程。");return;}
   var issues=current.Rows.Select(x=>new{Row=x,Error=Issue(x)}).Where(x=>x.Error!="").ToList();
   Say(issues.Count+" 条待检查。"+String.Join("  ",issues.Take(3).Select(x=>x.Row.Location+" "+x.Error)));
   if(issues.Count>0){proof.ItemsSource=issues.Select(x=>x.Row).ToList();proof.SelectedIndex=0;}
  };
  Btn("Share").Click+=delegate{
   if(current==null||current.Rows==null||current.Rows.Count==0){Say("请先打开工程。");return;}
   var d=new Microsoft.Win32.SaveFileDialog{Filter="Excel 工作簿|*.xlsx|CSV|*.csv",FileName="proof"};
   try{if(d.ShowDialog(w)==true){if(d.FileName.EndsWith(".xlsx",StringComparison.OrdinalIgnoreCase))Book(d.FileName);else WriteRows(d.FileName);Say("已导出校对表。");}}catch(Exception e){Say(e.Message);}
  };
  Btn("Exchange").Click+=delegate{
   if(current==null||current.Rows==null||current.Rows.Count==0){Say("请先打开工程。");return;}
   var d=new Microsoft.Win32.OpenFileDialog{Filter="校对表|*.csv;*.xlsx"};
   try{if(d.ShowDialog(w)==true){int n=d.FileName.EndsWith(".xlsx",StringComparison.OrdinalIgnoreCase)?MergeBook(d.FileName):Merge(d.FileName);ShowProof();Checkpoint();FilterProof();Say("已更新 "+n+" 条。");}}catch(Exception e){Say(e.Message);}
  };
 }
}
