using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Collections.Generic;

partial class App {
 static string projectFile;
 static bool busy,stop;
 static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=int.MaxValue};}
 static void Atomic(string path,string content){
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  File.WriteAllText(tmp,content);
  if(File.Exists(path))File.Replace(tmp,path,path+".bak");else File.Move(tmp,path);
 }
 static bool Checkpoint(){
  if(current==null||projectFile==null)return true;
  try{Atomic(projectFile,Json().Serialize(current));ClearProjectDirty();return true;}
  catch(Exception e){MessageBox.Show("工程保存失败："+e.Message);return false;}
 }
 static bool Ready(){
  if(current==null||current.Rows.Count==0){Say("请先提取文本或打开工程。");return false;}
  Flush();
  string prevFile=projectFile;
  if(projectFile==null){
   var d=new Microsoft.Win32.SaveFileDialog{FileName="翻译工程.vnproj",Filter="翻译工程|*.vnproj"};
   if(d.ShowDialog(w)!=true)return false;
   projectFile=d.FileName;
  }
  if(!Checkpoint()){projectFile=prevFile;return false;}
  return true;
 }
 static Dictionary<string,string> batchFailed=new Dictionary<string,string>(StringComparer.Ordinal);
 static string batchScopePrefix="";
 static bool refreshingScopes;
 static void ResetBatchState(){
  batchFailed.Clear();batchScopePrefix="";batchSkipped=0;batchReplaceUndo.Clear();savedProofSource=null;savedProofIndex=-1;savedProofOwner=null;UpdateUndoReplaceButton();
  RefreshBatchScopes();
 }
 static void RefreshBatchScopes(){
  var cb=w!=null?w.FindName("ProofScope") as ComboBox:null;
  if(cb==null)return;
  bool prev=refreshingScopes;
  refreshingScopes=true;
  try{
   var scopes=PatchWorkbench.CollectScopes(current,batchFailed);
   cb.ItemsSource=scopes;
   int sel=0;
   if(!String.IsNullOrEmpty(batchScopePrefix)){
    for(int i=0;i<scopes.Count;i++){
     if(String.Equals(scopes[i].Prefix,batchScopePrefix,StringComparison.OrdinalIgnoreCase)){sel=i;break;}
    }
    if(sel==0)batchScopePrefix="";
   }
   cb.SelectedIndex=scopes.Count>0?sel:-1;
  }finally{refreshingScopes=prev;}
 }
 static string ShortBatchError(Exception ex){
  string msg=(ex!=null&&ex.GetBaseException()!=null?ex.GetBaseException().Message:"未知错误")??"未知错误";
  msg=msg.Replace("\r"," ").Replace("\n"," ").Trim();
  return msg.Length>72?msg.Substring(0,72)+"…":msg;
 }
 static bool IsFatalBatchError(string msg){
  if(String.IsNullOrEmpty(msg))return false;
  return msg.Contains("HTTP 401")||msg.Contains("HTTP 402")||msg.Contains("HTTP 403")||
   msg.Contains("请求上限")||msg.Contains("密钥")||msg.Contains("服务根地址")||
   msg.Contains("模型名称")||msg.Contains("离线运行环境未安装")||msg.Contains("缺少离线模型包");
 }
 static void UpdateProofBatchSummary(){
  var lbl=Get<TextBlock>("ProofBatchStatus");
  var retryBtn=w!=null?w.FindName("ProofRetryFailed") as Button:null;
  var failBtn=w!=null?w.FindName("ProofFailedList") as Button:null;
  if(lbl==null)return;
  if(current==null||current.Rows==null||current.Rows.Count==0){
   lbl.Text="待译空行：—";lbl.ToolTip=null;
   if(retryBtn!=null){retryBtn.Content="重试失败";retryBtn.IsEnabled=false;}
   if(failBtn!=null){failBtn.Content="查看失败";failBtn.IsEnabled=false;}
   return;
  }
  var ds=PatchWorkbench.CountDraftSummary(current,batchScopePrefix,batchFailed);
  string scopeTag=String.IsNullOrEmpty(batchScopePrefix)?"":"[范围] ";
  string failTag=ds.Failed>0?(" · 失败 "+ds.Failed+" 条"):(batchFailed.Count>0?(" · 其他范围失败 "+batchFailed.Count+" 条"):"");
  lbl.Text=ds.Empty==0
   ?(scopeTag+"全部已译（"+ds.Total+" 条）"+failTag)
   :(scopeTag+"待译空行："+ds.Empty+" / "+ds.Total+"（已填 "+ds.Filled+" · 约 "+ds.EstChars+" 字）"+failTag);
  if(batchFailed.Count>0){
   lbl.ToolTip=String.Join("\n",batchFailed.Take(6).Select(kv=>kv.Key+"："+kv.Value))+(batchFailed.Count>6?"\n…共 "+batchFailed.Count+" 条":"");
  }else lbl.ToolTip=null;
  if(retryBtn!=null){
   retryBtn.Content=ds.Failed>0?("重试失败 ("+ds.Failed+")"):"补译空行";
   retryBtn.IsEnabled=!busy&&(ds.Failed>0||ds.Empty>0);
  }
  if(failBtn!=null){
   failBtn.Content=batchFailed.Count>0?("查看失败 ("+batchFailed.Count+")"):"查看失败";
   failBtn.IsEnabled=!busy&&batchFailed.Count>0;
  }
 }
 static void SetBatchControlsEnabled(bool enabled){
  foreach(var n in nav)Btn(n).IsEnabled=enabled;
  foreach(var n in new[]{"Use","SmartScan","Import","XpRead","XpWrite","BuildPatch","ApplyPatch","Restore","ApplyRP","PackPrecheck","PackVerifyBackup","ImportPatchWork","OpenProject","RecordedLines","SaveProject","Terms","Export","RebuildPatch","ProofNext","ProofLock","Undo","Replace","UndoReplaceBatch","BatchLockSel","BatchUnlockSel","ProofSample5","ProofPrevLine","ProofNextLine","UnpackPickDirBtn","Exchange","CompareLine","LoadAlignedCandidates","GenDualCand","AdoptOffline","AdoptOnline","ProofRetryFailed","ProofFailedList","WizDraftBtn","Go","Manual","SendFocusToQuick","SetSub","UnsetSub","ResetList","GoUnpackFromProj","WizS2Pj","GoProofFromProj","GoPackFromProj","GoProjectBtn","GoPackBtn","UnpackSearchBtn","UnpackSearchClear","OpenArchiveWorkshop","OpenBlueKiri","OpenBlueKiriProj","WizS1Ex","WizS2Ex","WizS3Ex","WizS4Ex","WizS1Pr","WizS2Pr","WizS3Pr","WizS4Pr","WizS1Pk","WizS2Pk","WizS3Pk","WizS4Pk"}){
   var b=w.FindName(n) as Button;if(b!=null)b.IsEnabled=enabled;
  }
  if(enabled)UpdateUndoReplaceButton();
  foreach(var n in new[]{"ProofEngineQuick","ProofDirQuick","ProofScope","ProofFilter"}){
   var cb=w.FindName(n) as ComboBox;if(cb!=null)cb.IsEnabled=enabled;
  }
  foreach(var n in new[]{"OnlyOpen","XpFlat","XpSaveTime","XpIncludeTerm"}){var ck=w.FindName(n) as CheckBox;if(ck!=null)ck.IsEnabled=enabled;}
  var qr=w.FindName("Query") as TextBox;if(qr!=null)qr.IsEnabled=enabled;
  var qi=w.FindName("Input") as TextBox;if(qi!=null)qi.IsReadOnly=!enabled;
  var qo=w.FindName("Output") as TextBox;if(qo!=null)qo.IsReadOnly=!enabled;
  var pt=w.FindName("ProofText") as TextBox;if(pt!=null)pt.IsReadOnly=!enabled||(focus!=null&&focus.Locked);
  if(proof!=null)proof.IsEnabled=enabled;
 }
 static void SetBatchButtonText(string exText,string prText){
  var b1=w.FindName("Batch") as Button;if(b1!=null)b1.Content=exText;
  var b2=w.FindName("ProofBatch") as Button;if(b2!=null)b2.Content=prText;
 }
 static void ProgressInfo(string prefix){
  var label=Get<TextBlock>("Summary");
  int filled=current.Rows.Count(s=>!String.IsNullOrWhiteSpace(s.Target));
  label.Text=prefix+"  ·  "+current.Engine+"  ·  "+filled+" / "+current.Rows.Count+(projectFile!=null?"  ·  "+Path.GetFileName(projectFile):"");
  label.ToolTip=projectFile;grid.Items.Refresh();
  if(projectRowsGrid!=null)projectRowsGrid.Items.Refresh();
  if(proof!=null)proof.Items.Refresh();
  var pl=Get<TextBlock>("ProofBatchStatus");
  if(pl!=null)pl.Text=prefix+" · "+filled+" / "+current.Rows.Count;
 }
 static string EditText(string title,string text){
  var dialog=new Window{Owner=w,Width=540,Height=380,Title=title,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=DevTheme.BgWindow,Foreground=DevTheme.TextPrimary,FontFamily=new System.Windows.Media.FontFamily("Microsoft YaHei UI")};
  ApplyAppIcon(dialog);DevTheme.AttachEscClose(dialog);
  var layout=new DockPanel{Margin=new Thickness(16)};
  var box=new TextBox{Text=text,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=DevTheme.BgSurface,Foreground=DevTheme.TextPrimary,CaretBrush=System.Windows.Media.Brushes.White,BorderBrush=DevTheme.BorderSubtle,Padding=new Thickness(8)};
  var save=new Button{Content="确定",Height=36,Margin=new Thickness(0,8,0,0),Background=DevTheme.Rgb(19,127,112),Foreground=System.Windows.Media.Brushes.White};save.Click+=delegate{dialog.DialogResult=true;};
  DockPanel.SetDock(save,Dock.Bottom);layout.Children.Add(save);layout.Children.Add(box);
  dialog.Content=layout;return dialog.ShowDialog()==true?box.Text:null;
 }
 static Profile Context(int i){
  var row=current.Rows[i];
  string terms=String.Join("\n",((p.GlobalTerms??"")+"\n"+(current.Terms??"")).Split('\n').Where(x=>x.Contains("=")&&row.Text.Contains(x.Split('=')[0].Trim())));
  var prev=current.Rows.Skip(Math.Max(0,i-2)).Take(Math.Min(2,i)).Select(x=>x.Role+" "+x.Text);
  return p.TranslationProfile(p.Prompt+"\n只翻译用户当前句，保留控制符。术语：\n"+terms+"\n前文：\n"+String.Join("\n",prev)+"\n当前角色："+row.Role);
 }
 static int batchSkipped;
 static string BatchStatus(string label){
  return batchSkipped==0?label:label+"（跳过/失败 "+batchSkipped+" 条）";
 }
 static System.Threading.CancellationTokenSource batchCancel;
 static DateTime batchRunStartUtc;
 static int batchRunTargetCount;
 static void UpdateBatchProgressUi(bool visible,int completed,int failed,string currentLoc){
  if(w==null)return;
  var panel=w.FindName("BatchProgressPanel") as FrameworkElement;
  var bar=w.FindName("BatchProgressBar") as ProgressBar;
  var met=w.FindName("BatchMetricsText") as TextBlock;
  if(panel!=null)panel.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
  if(!visible)return;
  int donePlusFail=completed+failed;
  int total=Math.Max(1,batchRunTargetCount);
  if(bar!=null){bar.Maximum=total;bar.Value=Math.Min(total,donePlusFail);}
  double mins=Math.Max(0.01,(DateTime.UtcNow-batchRunStartUtc).TotalMinutes);
  double rate=donePlusFail/mins;
  int remain=Math.Max(0,total-donePlusFail);
  string eta="—";
  if(rate>=0.5){var ts=TimeSpan.FromMinutes(remain/rate);eta=ts.TotalHours>=1?ts.ToString(@"hh\:mm\:ss"):ts.ToString(@"mm\:ss");}
  if(met!=null)met.Text=String.Format("已处理 {0}/{1}（成功 {2} · 失败 {3}） · 速率 {4:0.0} 条/分 · 预计剩余 {5}{6}",donePlusFail,batchRunTargetCount,completed,failed,rate,eta,String.IsNullOrEmpty(currentLoc)?"":(" · 当前 "+currentLoc));
 }
 static Task<int> RunOfflineBatch(string scopePrefix,HashSet<string> retryKeys){
  return RunOfflineBatch(scopePrefix,retryKeys,0);
 }
 static async Task<int> RunOfflineBatch(string scopePrefix,HashSet<string> retryKeys,int maxCount){
  var terms=SpeakerTerms(p.GlobalTerms,current.Terms);
  int done=0,i=0;
  while(i<current.Rows.Count&&!stop){
   if(maxCount>0&&done+batchSkipped>=maxCount)break;
   var pending=new List<Segment>();
   var configs=new List<Profile>();
   string route=null;
   int examined=0;
   int chunkCap=maxCount>0?Math.Min(64,Math.Max(1,maxCount-(done+batchSkipped))):64;
   while(i<current.Rows.Count&&examined<chunkCap){
    var row=current.Rows[i];
    if(row.Locked||!String.IsNullOrWhiteSpace(row.Target)||!PatchWorkbench.InScope(row,scopePrefix)||(retryKeys!=null&&!retryKeys.Contains(row.Location))){i++;continue;}
    var config=Context(i);
    string next=Lang.ArgosRoute(config.SourceLang,config.TargetLang,row.Text);
    if(route!=null&&route!=next)break;
    i++;examined++;
    config.Prompt+="\n"+current.Id+" "+row.Location;
    var cached=retryKeys!=null?null:Memory.Access(Database,config,row.Text,null);
    if(!String.IsNullOrWhiteSpace(cached)){
     string cand=SpeakerTarget(row,cached,terms);
     if(Tokens(row.Text)!=Tokens(cand)){batchFailed[row.Location]="缓存控制符不一致";batchSkipped++;continue;}
     row.Target=cand;batchFailed.Remove(row.Location);done++;continue;
    }
    route=next;pending.Add(row);configs.Add(config);
   }
   if(pending.Count>0){
    var items=await Offline.RunBatchRoute(route,pending.Select(x=>x.Text).ToArray(),batchCancel==null?System.Threading.CancellationToken.None:batchCancel.Token);
    if(stop)break;
    for(int j=0;j<items.Length;j++){
     if(items[j].Error!=null||String.IsNullOrWhiteSpace(items[j].Text)){
      batchFailed[pending[j].Location]=items[j].Error??"离线返回空译文";batchSkipped++;continue;
     }
     string cand=SpeakerTarget(pending[j],items[j].Text,terms);
     if(Tokens(pending[j].Text)!=Tokens(cand)){
      batchFailed[pending[j].Location]="控制符不一致";batchSkipped++;continue;
     }
     Memory.Access(Database,configs[j],pending[j].Text,items[j].Text);
     pending[j].Target=cand;batchFailed.Remove(pending[j].Location);done++;
    }
   }
   if(!Checkpoint()){stop=true;break;}
   ProgressInfo(BatchStatus("翻译中"));
   UpdateBatchProgressUi(true,done,batchSkipped,pending.Count>0?pending[pending.Count-1].Location:"");
   await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
  }
  return done;
 }
 static Task<int> RunBatch(Func<Profile,string,bool,Task<string>> request){
  return RunBatchEx(request,"",false,0);
 }
 static Task<int> RunBatchEx(Func<Profile,string,bool,Task<string>> request,string scopePrefix,bool onlyFailed){
  return RunBatchEx(request,scopePrefix,onlyFailed,0);
 }
 static async Task<int> RunBatchEx(Func<Profile,string,bool,Task<string>> request,string scopePrefix,bool onlyFailed,int maxCount){
  batchSkipped=0;
  HashSet<string> retryKeys=null;
  if(onlyFailed){
   retryKeys=new HashSet<string>(StringComparer.Ordinal);
   foreach(var r in current.Rows){
    if(r!=null&&r.Location!=null&&batchFailed.ContainsKey(r.Location)&&PatchWorkbench.InScope(r,scopePrefix)&&!r.Locked&&String.IsNullOrWhiteSpace(r.Target))
     retryKeys.Add(r.Location);
   }
   if(retryKeys.Count==0)return 0;
  }
  if(IsOfflineProtocol(p.Protocol))return await RunOfflineBatch(scopePrefix,retryKeys,maxCount);
  int done=0,consecutiveFail=0;
  for(int i=0;i<current.Rows.Count&&!stop;i++){
   if(maxCount>0&&done+batchSkipped>=maxCount)break;
   var row=current.Rows[i];
   if(row.Locked||!String.IsNullOrWhiteSpace(row.Target))continue;
   if(!PatchWorkbench.InScope(row,scopePrefix))continue;
   if(retryKeys!=null&&!retryKeys.Contains(row.Location))continue;
   var config=Context(i);
   string prompt=config.Prompt;
   config.Prompt+="\n"+current.Id+" "+row.Location;
   var data=retryKeys!=null?null:Memory.Access(Database,config,row.Text,null);
   if(data==null){
    var cacheKey=config.Prompt;config.Prompt=prompt;
    try{
     data=await request(config,row.Text,false);
    }catch(OperationCanceledException){if(stop)break;throw;}
    catch(Exception ex){
     string reason=ShortBatchError(ex);
     batchFailed[row.Location]=reason;batchSkipped++;consecutiveFail++;
     if(IsFatalBatchError(reason))throw;
     if(consecutiveFail>=5)throw new IOException("连续失败 5 条，已自动暂停；最新原因："+reason);
     ProgressInfo(BatchStatus("翻译中（跳过异常）"));
     UpdateBatchProgressUi(true,done,batchSkipped,row.Location);
     continue;
    }
    config.Prompt=cacheKey;
    if(String.IsNullOrWhiteSpace(data)){
     batchFailed[row.Location]="返回空译文";batchSkipped++;consecutiveFail++;
     UpdateBatchProgressUi(true,done,batchSkipped,row.Location);
     if(consecutiveFail>=5)throw new IOException("连续 5 条返回空译文，已自动暂停。");
     continue;
    }
    if(Tokens(row.Text)!=Tokens(data)){
     batchFailed[row.Location]="控制符不一致";batchSkipped++;consecutiveFail=0;
     UpdateBatchProgressUi(true,done,batchSkipped,row.Location);continue;
    }
    Memory.Access(Database,config,row.Text,data);
   }else if(Tokens(row.Text)!=Tokens(data)){
    batchFailed[row.Location]="缓存控制符不一致";batchSkipped++;
    UpdateBatchProgressUi(true,done,batchSkipped,row.Location);continue;
   }
   row.Target=data;batchFailed.Remove(row.Location);done++;consecutiveFail=0;
   UpdateBatchProgressUi(true,done,batchSkipped,row.Location);
   if(done%10==0){if(!Checkpoint()){stop=true;break;}ProgressInfo(BatchStatus("翻译中"));await Task.Yield();}
   else{
    string msg="正在翻译  "+(i+1)+" / "+current.Rows.Count+(batchSkipped>0?"（跳过/失败 "+batchSkipped+"）":"");
    Get<TextBlock>("Summary").Text=msg;
    var pl=Get<TextBlock>("ProofBatchStatus");if(pl!=null)pl.Text=msg;
   }
  }
  return done;
 }
 static void StartBatchTranslate(){StartBatchTranslateEx(false,0);}
 static void StartBatchTranslateEx(bool retryFailedOnly){StartBatchTranslateEx(retryFailedOnly,0);}
 static async void StartBatchTranslateEx(bool retryFailedOnly,int maxCount){
  if(IsListening||fetching){Say("请先停止实时监听，再启动批量翻译。");return;}
  if(busy){stop=true;if(batchCancel!=null)batchCancel.Cancel();SetBatchButtonText("正在暂停","正在暂停");return;}
  Flush();
  if(!Ready())return;
  var ds=PatchWorkbench.CountDraftSummary(current,batchScopePrefix,batchFailed);
  if(retryFailedOnly&&ds.Failed==0&&batchFailed.Count>0){
   ProgressInfo("当前范围无待重试的未锁定空失败行");UpdateProofBatchSummary();UpdateWorkflowBanner();return;
  }
  bool useRetry=retryFailedOnly&&ds.Failed>0;
  int rawCount=useRetry?ds.Failed:ds.Empty;
  int count=maxCount>0?Math.Min(rawCount,maxCount):rawCount;
  if(count==0){ProgressInfo("当前范围无待译行");UpdateProofBatchSummary();UpdateWorkflowBanner();return;}
  string scopeName=String.IsNullOrEmpty(batchScopePrefix)?"全部章节":batchScopePrefix;
  string modeDesc=maxCount>0?("试翻前 "+count+" 条"):useRetry?"仅重试失败行":"待译空行";
  string estDesc=useRetry?(count+" 条"):(maxCount>0?(count+" 条"):(count+" 条（约 "+ds.EstChars+" 字符）"));
  if(!IsOfflineProtocol(p.Protocol)){
   string promptMsg=IsOnlineMtProtocol(p.Protocol)
    ?"使用 "+ProtocolShortLabel(p.Protocol)+" 批量翻译 ["+scopeName+"] "+modeDesc+" "+estDesc+"。继续？"
    :"["+scopeName+"] "+modeDesc+" "+estDesc+"，最多 "+(count*(String.IsNullOrEmpty(p.Protocol==10?p.DsBackupModel:p.BackupModel)?1:2))+" 次请求，发送原文、角色、前两句和匹配术语到 "+(p.Protocol==10?(p.DsUrl+"（"+p.DsModel):(p.Url+"（"+p.Model))+" · "+Lang.PairLabel(p.SourceLang,p.TargetLang)+"），可能计费。继续？";
   if(MessageBox.Show(promptMsg,"批量生成初稿",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  }else if(maxCount<=0){
   string promptMsg="本机离线翻译 ["+scopeName+"] "+modeDesc+" "+estDesc+"（"+Lang.PairLabel(p.SourceLang,p.TargetLang)+"），不发送至云端。继续？";
   if(MessageBox.Show(promptMsg,"批量生成初稿",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  }
  busy=true;stop=false;batchRunStartUtc=DateTime.UtcNow;batchRunTargetCount=count;
  SetBatchButtonText("暂停翻译","暂停初稿");SetBatchControlsEnabled(false);
  UpdateBatchProgressUi(true,0,0,"准备中…");
  batchCancel=new System.Threading.CancellationTokenSource();
  try{
   int done=await RunBatchEx(Request,batchScopePrefix,useRetry,maxCount);
   ProgressInfo(BatchStatus(stop?"已暂停":(maxCount>0?"试翻完成 (+"+done+")":"完成")));
   if(!stop)ShowToast((maxCount>0?"试翻完成":"批量完成")+" · 新译 "+done+" 条"+(batchSkipped>0?" · 跳过/失败 "+batchSkipped:""),batchSkipped>0?"Warn":"Ok");
  }
  catch(OperationCanceledException){ProgressInfo(BatchStatus(stop?"已暂停":"已取消"));}
  catch(Exception e){ProgressInfo(BatchStatus("中断："+e.Message));Say("批量中断："+e.Message);}
  finally{
   batchCancel.Dispose();batchCancel=null;
   try{if(!Checkpoint())Say("警告：批翻收尾保存失败，请立即手动 Ctrl+S。");}catch(Exception ex){Say("批翻收尾保存异常："+ex.Message);}
   busy=false;SetBatchButtonText("批量续翻","批量翻译初稿");SetBatchControlsEnabled(true);
   UpdateBatchProgressUi(false,0,0,"");
   RefreshBatchScopes();RefreshStagePanels();UpdateContextBar();
   try{RefreshProofViewAfterMutation();}catch(Exception ex){PushLog("刷新校对视图失败："+ex.Message,"Warn");}
   UpdateProofBatchSummary();UpdateWorkflowBanner();
  }
 }
 static void OpenProjectInteractive(bool skipUnsavedConfirm=false){
  if(IsListening||fetching){Say("请先停止实时翻译。");return;}
  if(busy||(!skipUnsavedConfirm&&!ConfirmUnsavedProject()))return;
  var d=new Microsoft.Win32.OpenFileDialog{Filter="翻译工程|*.vnproj"};
  if(d.ShowDialog(w)!=true)return;
  try{
   var model=Json().Deserialize<Extraction>(File.ReadAllText(d.FileName));
   if(model==null||model.Rows==null||model.Rows.Any(x=>x==null||x.Text==null||x.Location==null||x.History==null))throw new Exception("工程格式无效");
   if(sessionFile!=null&&String.Equals(d.FileName,sessionFile,StringComparison.OrdinalIgnoreCase))ClearSession();
   focus=null;proof.ItemsSource=null;
   ResetBatchState();ClearLoadedCandidates();
   current=model;projectFile=d.FileName;grid.ItemsSource=current.Rows;Btn("Export").IsEnabled=true;
   TryRestoreWorkbench(d.FileName);
   ClearProjectDirty();UpdateContextBar();
   ProgressInfo(String.IsNullOrEmpty(xpFolder)?"已打开":"已打开（补丁工作台）");
   RefreshStagePanels();UpdateProofBatchSummary();UpdateWorkflowBanner();
  }catch(Exception e){Say(e.Message);}
 }
 static void SetupBatch(){
  UpdateUsage();
  var ps5=w.FindName("ProofSample5") as Button;if(ps5!=null)ps5.Click+=delegate{StartBatchTranslateEx(false,5);};
  Btn("Glossary").Click+=delegate{
   var t=EditTermsDialog("全局批量翻译术语 · 每行 原文=译名",p.GlobalTerms);
   if(t!=null){p.GlobalTerms=t;if(Save())ShowToast("已保存全局术语","Ok");}
  };
  Btn("SaveProject").Click+=delegate{if(!busy&&Ready()){ProgressInfo("已保存");UpdateContextBar();RefreshStagePanels();ShowToast("工程已保存","Ok");}};
  Btn("OpenProject").Click+=delegate{OpenProjectInteractive(false);};
  Btn("Terms").Click+=delegate{
   if(busy||!Ready())return;
   var terms=EditTermsDialog("工程术语 · 每行填写 原文=译名",current.Terms);
   if(terms!=null){current.Terms=terms;if(Checkpoint())ShowToast("已保存工程术语","Ok");}
  };
  var oldBatch=w.FindName("Batch") as Button;if(oldBatch!=null)oldBatch.Click+=delegate{StartBatchTranslate();};
 }
}
