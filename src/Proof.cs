using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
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
  MarkProjectDirty();
 }
 static void Flush(){
  if(focus!=null&&!changing&&Box("ProofText").Text!=(focus.Target??""))Change(focus,Box("ProofText").Text);
 }
 class BatchReplaceEdit {public Segment Row;public string OldTarget;public string NewTarget;}
 static readonly Stack<List<BatchReplaceEdit>> batchReplaceUndo=new Stack<List<BatchReplaceEdit>>();
 static void UpdateUndoReplaceButton(){
  var b=w!=null?w.FindName("UndoReplaceBatch") as Button:null;
  if(b!=null){
   b.IsEnabled=!busy&&batchReplaceUndo.Count>0;
   b.Content=batchReplaceUndo.Count>0?("撤销替换 ("+batchReplaceUndo.Count+")"):"撤销替换";
  }
 }
 static int ApplyBatchReplace(IEnumerable<Segment> scopeRows,string find,string replace,bool caseSensitive){
  if(scopeRows==null||String.IsNullOrEmpty(find))return 0;
  var cmp=caseSensitive?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase;
  var edits=new List<BatchReplaceEdit>();
  foreach(var r in scopeRows){
   if(r==null||r.Locked||String.IsNullOrEmpty(r.Target))continue;
   if(r.Target.IndexOf(find,cmp)<0)continue;
   string updated=ReplaceString(r.Target,find,replace??"",cmp);
   if(updated==r.Target)continue;
   edits.Add(new BatchReplaceEdit{Row=r,OldTarget=r.Target,NewTarget=updated});
   Change(r,updated);
  }
  if(edits.Count>0)batchReplaceUndo.Push(edits);
  UpdateUndoReplaceButton();
  return edits.Count;
 }
 static string ReplaceString(string input,string find,string replace,StringComparison cmp){
  if(cmp==StringComparison.Ordinal)return input.Replace(find,replace);
  var sb=new StringBuilder();int pos=0;
  while(true){
   int idx=input.IndexOf(find,pos,cmp);
   if(idx<0){sb.Append(input,pos,input.Length-pos);break;}
   sb.Append(input,pos,idx-pos).Append(replace);
   pos=idx+find.Length;
  }
  return sb.ToString();
 }
 static void UndoLastBatchReplace(){
  if(busy||batchReplaceUndo.Count==0){Say("没有可撤销的批量替换记录。");return;}
  Flush();
  var edits=batchReplaceUndo.Pop();
  int restored=0,skipped=0;
  foreach(var e in edits){
   if(e.Row==null||e.Row.Locked||e.Row.Target!=e.NewTarget){skipped++;continue;}
   e.Row.Target=e.OldTarget;restored++;
  }
  MarkProjectDirty();Checkpoint();RefreshProofViewAfterMutation();UpdateUndoReplaceButton();
  Say("已撤销上一轮批量替换：恢复 "+restored+" 条"+(skipped>0?"（跳过已改或已锁定 "+skipped+" 条）":"")+"。");
 }
 static void RefreshProofViewAfterMutation(){
  if(proof==null||current==null)return;
  var cb=Get<ComboBox>("ProofFilter");
  bool filtered=(Get<CheckBox>("OnlyOpen").IsChecked==true)||(cb!=null&&cb.SelectedIndex!=0)||!String.IsNullOrEmpty(Box("Query").Text);
  if(filtered)FilterProof(false);else{proof.Items.Refresh();ShowProof();}
  UpdateContextBar();
 }
 static void OpenFindReplaceDialog(){
  if(current==null||current.Rows==null||current.Rows.Count==0){Say("请先打开工程。");return;}
  Flush();
  var dlg=new Window{
   Title="查找与替换（支持范围选择与一键撤销）",Owner=w,Width=560,SizeToContent=SizeToContent.Height,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,
   Background=DevTheme.BgWindow,Foreground=DevTheme.TextPrimary,
   FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=13
  };
  ApplyAppIcon(dlg);DevTheme.AttachEscClose(dlg);
  var sp=new StackPanel{Margin=new Thickness(18)};
  sp.Children.Add(new TextBlock{Text="查找内容（译文）",Foreground=DevTheme.TextAccent,FontSize=12});
  var findBox=new TextBox{Text=Box("Query").Text??"",Padding=new Thickness(8,6,8,6),Margin=new Thickness(0,4,0,10),Background=DevTheme.BgInput,Foreground=DevTheme.TextPrimary,CaretBrush=Brushes.White,BorderBrush=DevTheme.BorderSubtle};
  sp.Children.Add(findBox);
  sp.Children.Add(new TextBlock{Text="替换为",Foreground=DevTheme.TextAccent,FontSize=12});
  var repBox=new TextBox{Text="",Padding=new Thickness(8,6,8,6),Margin=new Thickness(0,4,0,10),Background=DevTheme.BgInput,Foreground=DevTheme.TextPrimary,CaretBrush=Brushes.White,BorderBrush=DevTheme.BorderSubtle};
  sp.Children.Add(repBox);
  var scopePanel=new WrapPanel{Margin=new Thickness(0,0,0,8)};
  var rbView=new RadioButton{Content="仅当前筛选结果",IsChecked=true,Foreground=DevTheme.TextPrimary,Margin=new Thickness(0,0,16,0)};
  var rbAll=new RadioButton{Content="全工程未锁定行",Foreground=DevTheme.TextPrimary,Margin=new Thickness(0,0,16,0)};
  var chkCase=new CheckBox{Content="区分大小写",IsChecked=true,Foreground=DevTheme.TextPrimary};
  scopePanel.Children.Add(rbView);scopePanel.Children.Add(rbAll);scopePanel.Children.Add(chkCase);
  sp.Children.Add(scopePanel);
  var previewInfo=new TextBlock{Text="输入查找内容以预览命中条数…",Foreground=DevTheme.TextAccent,FontSize=12,Margin=new Thickness(0,0,0,4)};
  sp.Children.Add(previewInfo);
  var previewBox=new TextBox{IsReadOnly=true,Height=110,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=DevTheme.BgSurface,Foreground=DevTheme.TextPrimary,BorderBrush=DevTheme.BorderSubtle,FontSize=12,Padding=new Thickness(8),Margin=new Thickness(0,0,0,12)};
  sp.Children.Add(previewBox);
  var bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
  var goBtn=new Button{Content="执行替换",Padding=new Thickness(16,7,16,7),Margin=new Thickness(0,0,8,0),Background=DevTheme.Rgb(19,127,112),Foreground=Brushes.White,IsEnabled=false};
  var cancelBtn=new Button{Content="取消",Padding=new Thickness(14,7,14,7),Background=DevTheme.Rgb(64,78,96),Foreground=Brushes.White};
  bar.Children.Add(goBtn);bar.Children.Add(cancelBtn);sp.Children.Add(bar);
  dlg.Content=sp;

  Func<List<Segment>> getScope=()=>{
   if(rbAll.IsChecked==true)return current.Rows.Where(r=>r!=null&&!r.Locked&&!String.IsNullOrEmpty(r.Target)).ToList();
   return proof!=null?proof.Items.OfType<Segment>().Where(r=>!r.Locked&&!String.IsNullOrEmpty(r.Target)).ToList():new List<Segment>();
  };
  Action refreshPreview=()=>{
   string kw=findBox.Text??"";
   if(kw.Length==0){previewInfo.Text="请输入查找内容。";previewBox.Text="";goBtn.IsEnabled=false;return;}
   var cmp=chkCase.IsChecked==true?StringComparison.Ordinal:StringComparison.OrdinalIgnoreCase;
   var hits=getScope().Where(r=>r.Target.IndexOf(kw,cmp)>=0).ToList();
   previewInfo.Text="将替换 "+hits.Count+" 条未锁定译文（前 5 条预览）：";
   previewBox.Text=String.Join("\n",hits.Take(5).Select(r=>r.Location+"："+r.Target+"  →  "+ReplaceString(r.Target,kw,repBox.Text??"",cmp)));
   goBtn.IsEnabled=hits.Count>0;
  };
  findBox.TextChanged+=delegate{refreshPreview();};
  repBox.TextChanged+=delegate{refreshPreview();};
  rbView.Checked+=delegate{refreshPreview();};
  rbAll.Checked+=delegate{refreshPreview();};
  chkCase.Click+=delegate{refreshPreview();};
  goBtn.Click+=delegate{
   int n=ApplyBatchReplace(getScope(),findBox.Text??"",repBox.Text??"",chkCase.IsChecked==true);
   Checkpoint();RefreshProofViewAfterMutation();
   Say("已替换 "+n+" 条译文（可点「撤销替换」或按 Ctrl+Shift+Z 一键回滚）。");
   dlg.DialogResult=true;
  };
  cancelBtn.Click+=delegate{dlg.DialogResult=false;};
  refreshPreview();
  findBox.Focus();findBox.SelectAll();
  dlg.ShowDialog();
 }
 static void MoveProofRow(int delta){
  if(proof==null||proof.Items.Count==0)return;
  Flush();
  if(projectFile!=null&&!Checkpoint())return;
  int next=Math.Max(0,Math.Min(proof.Items.Count-1,proof.SelectedIndex+delta));
  if(next==proof.SelectedIndex)return;
  proof.SelectedIndex=next;
  proof.ScrollIntoView(proof.SelectedItem);
  Box("ProofText").Focus();
 }
 static void JumpProofToSegment(Segment target){
  if(busy||target==null||current==null||current.Rows==null)return;
  Flush();
  if(proof.ItemsSource==null||!proof.Items.OfType<Segment>().Contains(target)){
   Box("Query").Clear();Get<CheckBox>("OnlyOpen").IsChecked=false;
   var cb=Get<ComboBox>("ProofFilter");if(cb!=null)cb.SelectedIndex=0;
   FilterProof();
  }
  proof.SelectedItem=target;
  proof.ScrollIntoView(target);
  ShowProof();
  Box("ProofText").Focus();
 }
 static void UpdateProofContextStrip(){
  var prevBtn=w!=null?w.FindName("ProofPrevLine") as Button:null;
  var nextBtn=w!=null?w.FindName("ProofNextLine") as Button:null;
  if(prevBtn==null||nextBtn==null)return;
  if(focus==null||current==null||current.Rows==null){
   prevBtn.Content="↑ 上一句：—";prevBtn.IsEnabled=false;prevBtn.Tag=null;
   nextBtn.Content="↓ 下一句：—";nextBtn.IsEnabled=false;nextBtn.Tag=null;
   return;
  }
  int idx=current.Rows.IndexOf(focus);
  if(idx>0){
   var pr=current.Rows[idx-1];
   string t=(pr.Text??"").Replace("\r"," ").Replace("\n"," ");
   if(t.Length>42)t=t.Substring(0,42)+"…";
   prevBtn.Content="↑ 上一句"+(String.IsNullOrEmpty(pr.Role)?"":" ["+pr.Role.Trim()+"]")+" "+t;
   prevBtn.Tag=pr;prevBtn.IsEnabled=true;
  }else{prevBtn.Content="↑ 上一句：（已到开头）";prevBtn.Tag=null;prevBtn.IsEnabled=false;}
  if(idx>=0&&idx+1<current.Rows.Count){
   var nx=current.Rows[idx+1];
   string t=(nx.Text??"").Replace("\r"," ").Replace("\n"," ");
   if(t.Length>42)t=t.Substring(0,42)+"…";
   nextBtn.Content="↓ 下一句"+(String.IsNullOrEmpty(nx.Role)?"":" ["+nx.Role.Trim()+"]")+" "+t;
   nextBtn.Tag=nx;nextBtn.IsEnabled=true;
  }else{nextBtn.Content="↓ 下一句：（已到末尾）";nextBtn.Tag=null;nextBtn.IsEnabled=false;}
 }
 static string ComputeRowLint(Segment row,string draftTarget,out string level){
  level="Info";
  if(row==null)return "未选中行";
  string src=row.Text??"",tgt=draftTarget??"";
  int sLen=src.Length,tLen=tgt.Length;
  string lenInfo="原文 "+sLen+" / 译文 "+tLen+" 字"+(sLen>0?" (×"+((double)tLen/sLen).ToString("0.0")+")":"");
  if(String.IsNullOrWhiteSpace(tgt)){level="Warn";return lenInfo+"  ·  待译空行";}
  if(Tokens(src)!=Tokens(tgt)){level="Err";return lenInfo+"  ·  ✕ 控制符/变量不一致";}
  if(row.Location!=null&&row.Location.IndexOf(".ks:",StringComparison.OrdinalIgnoreCase)>=0){
   string tr=tgt.TrimStart();
   if(tgt.IndexOfAny(new[]{'\r','\n','[',']'})>=0||(tr.Length>0&&";*@#".IndexOf(tr[0])>=0)){
    level="Err";return lenInfo+"  ·  ✕ 含 KAG 禁用字符（换行 / [ ] / 行首 ;*@#）";
   }
  }
  if(current!=null&&current.FileEncodings!=null&&row.Location!=null){
   int cut=row.Location.IndexOf("#/",StringComparison.Ordinal);
   if(cut<0)cut=row.Location.LastIndexOf(':');
   string enc=null;
   if(cut>0)current.FileEncodings.TryGetValue(row.Location.Substring(0,cut),out enc);
   if(enc=="cp932"||enc=="gbk"){
    try{Extraction.EncodeText(tgt,enc);}
    catch(EncoderFallbackException){level="Err";return lenInfo+"  ·  ✕ 超出目标编码 "+enc+" 字符集";}
   }
  }
  string iss=Issue(new Segment{Location=row.Location,Role=row.Role,Text=src,Target=tgt});
  if(!String.IsNullOrEmpty(iss)){level="Warn";return lenInfo+"  ·  ⚠ "+iss;}
  level="Ok";return lenInfo+"  ·  ✓ 校验通过";
 }
 static void UpdateProofLint(){
  if(w==null)return;
  var bar=w.FindName("ProofLintBar") as TextBlock;
  var sv=w.FindName("ProofSaveState") as TextBlock;
  if(bar!=null){
   string lv;
   bar.Text=ComputeRowLint(focus,Box("ProofText").Text,out lv);
   bar.Foreground=lv=="Err"?DevTheme.Rgb(255,130,130):lv=="Warn"?DevTheme.Rgb(255,208,102):lv=="Ok"?DevTheme.Rgb(118,232,190):DevTheme.Rgb(140,169,199);
  }
  if(sv!=null){
   if(focus==null)sv.Text="";
   else if(Box("ProofText").Text!=(focus.Target??"")){sv.Text="● 未保存改动";sv.Foreground=DevTheme.Rgb(255,208,102);}
   else if(projectFile==null){sv.Text="仅内存（Ctrl+S 存盘）";sv.Foreground=DevTheme.Rgb(158,219,255);}
   else{sv.Text="✓ 已同步";sv.Foreground=DevTheme.Rgb(118,232,190);}
  }
 }
 static void ShowProof(){
  changing=true;focus=proof.SelectedItem as Segment;
  Box("ProofText").Text=focus==null?"":focus.Target;
  Box("ProofSource").Text=focus==null?"":focus.Text;
  Box("ProofText").IsReadOnly=busy||focus==null||focus.Locked;
  Btn("ProofLock").Content=focus!=null&&focus.Locked?"解锁":"保存并锁定";
  changing=false;
  UpdateProofContextStrip();
  UpdateProofLint();
  RefreshDualCandidatePanel();
 }
 static void FilterProof(bool flushEditor=true){
  if(current==null)return;
  if(flushEditor)Flush();
  focus=null;
  var q=Box("Query").Text;
  var cb=Get<ComboBox>("ProofFilter");
  int mode=cb!=null?cb.SelectedIndex:0;
  bool onlyOpen=Get<CheckBox>("OnlyOpen").IsChecked==true;
  var list=current.Rows.Where(r=>(!onlyOpen||!r.Locked)&&
   PatchWorkbench.FilterMatch(r,mode,Issue)&&
   String.Join(" ",r.Text,r.Role,r.Location,r.Target).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0).ToList();
  proof.ItemsSource=list;
  savedProofSource=list;
  savedProofOwner=current;
  var cnt=Get<TextBlock>("ProofCount");
  if(cnt!=null)cnt.Text="显示 "+list.Count+" / "+current.Rows.Count+(String.IsNullOrEmpty(xpFolder)?"":" · 已绑 XP3 工作副本");
  proof.SelectedIndex=proof.Items.Count>0?0:-1;savedProofIndex=proof.SelectedIndex;ShowProof();UpdateProofBatchSummary();UpdateWorkflowBanner();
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
   if(sc!=null&&sc.Prefix=="__TRUNCATED__"){refreshingScopes=true;ps.SelectedIndex=0;refreshingScopes=false;batchScopePrefix="";Say("该条目仅为截断提示，已切回「全部章节」。");UpdateProofBatchSummary();return;}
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
  var dce=w.FindName("DualCandExpander") as Expander;
  var per=w.FindName("ProofEditorRow") as RowDefinition;
  if(dce!=null){
   dce.Expanded+=delegate{dualCandPrefExpanded=true;if(per!=null&&per.ActualHeight<350)per.Height=new GridLength(360);};
   dce.Collapsed+=delegate{dualCandPrefExpanded=false;if(per!=null&&per.ActualHeight>300)per.Height=new GridLength(250);};
  }
  var prvBtn=w.FindName("ProofPrevLine") as Button;if(prvBtn!=null)prvBtn.Click+=delegate{JumpProofToSegment(prvBtn.Tag as Segment);};
  var nxtBtn=w.FindName("ProofNextLine") as Button;if(nxtBtn!=null)nxtBtn.Click+=delegate{JumpProofToSegment(nxtBtn.Tag as Segment);};
  var urb=w.FindName("UndoReplaceBatch") as Button;if(urb!=null)urb.Click+=delegate{UndoLastBatchReplace();};
  var bls=w.FindName("BatchLockSel") as Button;if(bls!=null)bls.Click+=delegate{
   if(busy||proof==null||proof.SelectedItems.Count==0)return;
   Flush();int ok=0,skip=0;
   foreach(var r in proof.SelectedItems.OfType<Segment>()){
    if(r.Locked)continue;
    if(String.IsNullOrWhiteSpace(r.Target)){skip++;continue;}
    r.Locked=true;ok++;
   }
   if(ok>0){MarkProjectDirty();Checkpoint();RefreshProofViewAfterMutation();}
   Say("批量锁定 "+ok+" 条"+(skip>0?"（跳过空译文 "+skip+" 条）":"")+"。");
  };
  var bus=w.FindName("BatchUnlockSel") as Button;if(bus!=null)bus.Click+=delegate{
   if(busy||proof==null||proof.SelectedItems.Count==0)return;
   int ok=0;
   foreach(var r in proof.SelectedItems.OfType<Segment>()){if(r.Locked){r.Locked=false;ok++;}}
   if(ok>0){MarkProjectDirty();Checkpoint();RefreshProofViewAfterMutation();}
   Say("批量解锁 "+ok+" 条。");
  };
  Btn("ExportLockedMap").Click+=delegate{ExportLockedMap();};
  Btn("LoadAlignedCandidates").Click+=delegate{LoadAlignedCandidates();};
  Btn("CompareLine").Click+=delegate{CompareLine();};
  Btn("SetSub").Click+=delegate{Flush();SubtitleAction(false);};
  Btn("UnsetSub").Click+=delegate{SubtitleAction(true);};
  proof=Get<DataGrid>("ProofGrid");Btn("ResetList").Click+=delegate{Box("Query").Clear();Get<CheckBox>("OnlyOpen").IsChecked=false;var cb=Get<ComboBox>("ProofFilter");if(cb!=null)cb.SelectedIndex=0;FilterProof();};
  proof.SelectionChanged+=delegate{Flush();ShowProof();};
  proof.PreviewMouseLeftButtonDown+=(s,e)=>{
   var dep=e.OriginalSource as DependencyObject;
   while(dep!=null&&!(dep is System.Windows.Controls.Primitives.DataGridColumnHeader)&&!(dep is DataGridCell)){
    dep=(dep is ContentElement)?ContentOperations.GetParent((ContentElement)dep):VisualTreeHelper.GetParent(dep);
   }
   var cell=dep as DataGridCell;
   if(cell!=null&&proof.Columns.Count>0&&Object.ReferenceEquals(cell.Column,proof.Columns[0])&&!busy){
    var seg=cell.DataContext as Segment;
    if(seg!=null){
     e.Handled=true;Flush();
     if(!seg.Locked&&String.IsNullOrWhiteSpace(seg.Target)){Say("空译文不能锁定。");return;}
     seg.Locked=!seg.Locked;MarkProjectDirty();Checkpoint();RefreshProofViewAfterMutation();
    }
   }
  };
  Box("ProofText").TextChanged+=delegate{if(!changing)UpdateProofLint();};
  Box("ProofText").LostFocus+=delegate{Flush();if(focus!=null){Checkpoint();proof.Items.Refresh();UpdateProofLint();}};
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
   focus.Locked=!focus.Locked;MarkProjectDirty();Checkpoint();RefreshProofViewAfterMutation();
  };
  Btn("Undo").Click+=delegate{
   if(focus==null||focus.Locked||focus.History.Count==0)return;
   focus.Target=focus.History.Last();focus.History.RemoveAt(focus.History.Count-1);MarkProjectDirty();Checkpoint();RefreshProofViewAfterMutation();
  };
  Btn("Replace").Click+=delegate{OpenFindReplaceDialog();};
  Btn("Check").Click+=delegate{
   if(current==null||current.Rows==null||current.Rows.Count==0){Say("请先打开工程。");return;}
   var cb=Get<ComboBox>("ProofFilter");
   if(cb!=null){cb.SelectedIndex=8;FilterProof();}
   int n=proof!=null?proof.Items.Count:0;
   Say(n==0?"✓ 未发现控制符或质量异常行。":"已切换至「控制符/质量异常」筛选，共 "+n+" 条待检查。");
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
