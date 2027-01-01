using System;
using System.Windows;
using System.Windows.Controls;

partial class App {
 static bool syncingSettings;
 static int lastSelectedProtoId=10;
 static void ReadActiveSlot(Profile prof,int proto,out string url,out string model,out string backup,out string secret){
  if(proto==10){
   url=String.IsNullOrWhiteSpace(prof.DsUrl)?"https://api.deepseek.com":prof.DsUrl;
   model=String.IsNullOrWhiteSpace(prof.DsModel)?"deepseek-flash":prof.DsModel;
   backup=prof.DsBackupModel??"";
   secret=prof.DsSecret??"";
  }else if(proto==7){
   url=prof.DeepLUrl??"";model="";backup="";secret=prof.DeepLSecret??"";
  }else if(proto==8||proto==9){
   url=prof.LibreUrl??"http://127.0.0.1:5000";model="";backup="";secret=prof.LibreSecret??"";
  }else{
   url=prof.Url??"";model=prof.Model??"";backup=prof.BackupModel??"";secret=prof.Secret??"";
  }
 }
 static void WriteActiveSlot(Profile prof,int proto,string url,string model,string backup,string secret){
  if(proto==10){
   prof.DsUrl=url;prof.DsModel=model;prof.DsBackupModel=backup;prof.DsSecret=secret;
  }else if(proto==7){
   prof.DeepLUrl=url;prof.DeepLSecret=secret;
  }else if(proto==8||proto==9){
   prof.LibreUrl=url;prof.LibreSecret=secret;
  }else{
   prof.Url=url;prof.Model=model;prof.BackupModel=backup;prof.Secret=secret;
  }
 }
 static void LoadActiveSlotToUi(int proto){
  if(w==null)return;
  string url,model,backup,secret;
  ReadActiveSlot(p,proto,out url,out model,out backup,out secret);
  bool showSlot=IsLlmProtocol(proto)||proto==7||proto==8||(proto==9&&OnlineMt.SubEngineId(Get<ComboBox>("OnlineMtSub").SelectedIndex)=="libre");
  if(showSlot){
   Box("Url").Text=url;
   Box("Model").Text=model;
   Box("Backup").Text=backup;
  }
  Get<PasswordBox>("Key").Clear();
  Get<CheckBox>("ClearKey").IsChecked=false;
  var kh=Get<TextBlock>("KeyStatusHint");
  if(kh!=null){
   if(IsOfflineProtocol(proto))kh.Text="离线模式无需密钥";
   else if(proto==5||proto==6)kh.Text="免密钥直连，无需填写 API Key";
   else if(proto==9&&OnlineMt.SubEngineId(Get<ComboBox>("OnlineMtSub").SelectedIndex)!="libre")kh.Text="当前 Python 子引擎免密钥";
   else if(proto==10)kh.Text=String.IsNullOrEmpty(secret)?"DeepSeek 独立槽位：⬜ 尚未保存密钥":"DeepSeek 独立槽位：✅ 已保存密钥（与 OpenAI 互不干扰）";
   else if(proto==7)kh.Text=String.IsNullOrEmpty(secret)?"DeepL 独立槽位：⬜ 尚未保存 Auth Key":"DeepL 独立槽位：✅ 已保存 Auth Key";
   else if(proto==8||proto==9)kh.Text=String.IsNullOrEmpty(secret)?"LibreTranslate 独立槽位：免密钥（本机）或可选填 Key":"LibreTranslate 独立槽位：✅ 已保存密钥";
   else kh.Text=String.IsNullOrEmpty(secret)?"当前通用通道：⬜ 尚未保存密钥":"当前通用通道：✅ 已保存密钥";
  }
 }
 static int SelectedProtocolId(){
  var cb=Get<ComboBox>("Protocol");
  if(cb==null)return 10;
  var item=cb.SelectedItem as ComboBoxItem;
  int id;
  if(item!=null&&item.Tag!=null&&int.TryParse(item.Tag.ToString(),out id))return id;
  return 0;
 }
 static void SelectProtocolId(int id){
  var cb=Get<ComboBox>("Protocol");
  if(cb==null)return;
  if(id==4)id=3;
  for(int i=0;i<cb.Items.Count;i++){
   var item=cb.Items[i] as ComboBoxItem;
   int tag;
   if(item!=null&&item.Tag!=null&&int.TryParse(item.Tag.ToString(),out tag)&&tag==id){cb.SelectedIndex=i;return;}
  }
  cb.SelectedIndex=0;
 }
 static string EndpointHintFor(int proto){
  if(proto==10)return "DeepSeek 官方独立通道（默认 https://api.deepseek.com，可选模型 deepseek-flash / deepseek-v4-pro，与 OpenAI 配置完全分离）";
  if(proto==0)return "OpenAI 兼容根地址示例：https://api.openai.com/v1 / http://127.0.0.1:11434/v1 / https://api.siliconflow.cn/v1";
  if(proto==1)return "Claude 根地址示例：https://api.anthropic.com/v1";
  if(proto==2)return "Gemini 根地址示例：https://generativelanguage.googleapis.com/v1beta";
  if(proto==3)return "离线模式（Argos 本地模型）· 无需网络与密钥，自动忽略云端配置";
  if(proto==5)return "Google 翻译（gtx）· 免密钥直连，无需填写服务地址（偶发 429 可切 MyMemory 或 DeepSeek）";
  if(proto==6)return "MyMemory 翻译 · 免密钥直连，无需填写服务地址";
  if(proto==7)return "DeepL API 独立端点（留空自动按密钥识别 api-free / api.deepl.com），绝不会混用 DeepSeek 密钥";
  if(proto==8)return "LibreTranslate 独立端点（默认 http://127.0.0.1:5000，公共站需自备 API Key）";
  if(proto==9)return "Python 翻译扩展（推荐子引擎：MyMemory）；PONS 网页已改版不可用，LibreTranslate 需自建地址或 Key";
  return "";
 }
 static void RefreshEngineStatus(){
  if(w==null)return;
  var argos=Get<TextBlock>("ArgosStatus");
  if(argos!=null){
   string rt=Offline.RuntimeInstalled?"✅ 运行环境":"⬜ 运行环境未装";
   string ez=Offline.ModelInstalled("translate-en_zh-1_9")?"✅ 英→中":"⬜ 英→中";
   string je=Offline.ModelInstalled("ja_en")?"✅ 日→英":"⬜ 日→英";
   string ze=Offline.ModelInstalled("translate-zh_en-1_9")?"✅ 中→英":"⬜ 中→英";
   string ej=Offline.ModelInstalled("en_ja")?"✅ 英→日":"⬜ 英→日";
   argos.Text="Argos 状态："+rt+"  |  "+ez+"  ·  "+je+"  ·  "+ze+"  ·  "+ej;
  }
  var pyMt=Get<TextBlock>("OnlineMtStatus");
  if(pyMt!=null){
   pyMt.Text=OnlineMt.PyInstalled?"Python 在线扩展（deep-translator）：✅ 已安装":"Python 在线扩展（deep-translator）：⬜ 未安装（点击右侧按钮一键安装）";
  }
  var rs=Get<TextBlock>("RouteStatus");
  if(rs!=null){
   int mode=SelectedProtocolId();
   int sl=Lang.ClampSrc(Get<ComboBox>("SrcLang").SelectedIndex);
   int dl=Lang.ClampDst(Get<ComboBox>("DstLang").SelectedIndex);
   string pair=Lang.PairLabel(sl,dl);
   if(IsOfflineProtocol(mode)){
    if(sl==0){
     bool okEn=Offline.RouteInstalled("en-"+Lang.DstCode(dl));
     bool okJa=Offline.RouteInstalled("ja-"+Lang.DstCode(dl));
     if(dl==0)rs.Text="当前方向："+pair+" · "+(okEn&&okJa?"✅ 英/日均已就绪（自动检测）":okEn?"⚠ 仅英→中就绪，日语需装日中包":"⬜ 需安装对应离线语言包");
     else rs.Text="当前方向："+pair+" · 建议显式选择源语言（英语/日语/简体中文）";
    }else{
     string r=Lang.PairKey(sl,dl);
     if(Lang.SrcCode(sl)==Lang.DstCode(dl))rs.Text="当前方向："+pair+" · 源与目标相同，将直接返回原文";
     else if(!Lang.IsSupportedArgosRoute(sl,dl))rs.Text="当前方向："+pair+" · ⚠ 离线 Argos 暂不支持此方向，建议切为在线 API 或 Google/MyMemory";
     else rs.Text="当前方向："+pair+" · "+(Offline.RouteInstalled(r)?"✅ 本地模型已就绪（"+String.Join(" → ",Lang.RequiredArgosFolders(r))+"）":"⬜ 缺少模型包（"+String.Join(" + ",Lang.RequiredArgosFolders(r))+"），请在下方安装");
    }
   }else if(mode==9){
    int sub=Get<ComboBox>("OnlineMtSub").SelectedIndex;
    if(!OnlineMt.PyInstalled)rs.Text="当前方向："+pair+" · ⬜ 需先点击下方「安装在线翻译扩展」";
    else if(sub==2)rs.Text="当前方向："+pair+" · ⚠ PONS 第三方网页改版暂不可用，请切换 MyMemory";
    else if(sub==0)rs.Text="当前方向："+pair+" · ⚠ Google 网页版偶发 429 限流，建议选 MyMemory 或内置 Google gtx";
    else rs.Text="当前方向："+pair+" · ✅ Python 扩展已就绪";
   }else{
    rs.Text="当前方向："+pair+" · ✅ 当前引擎直接支持";
   }
  }
 }
 static void ApplyApiPreset(int idx){
  if(idx<=0)return;
  // 1=OpenAI 2=Claude 3=Gemini 4=Ollama 5=llama.cpp 6=SiliconFlow 7=DeepL Free 8=DeepL Pro 9=LibreTranslate
  int proto=0;string url="",model="";
  if(idx==1){proto=0;url="https://api.openai.com/v1";model="gpt-4o-mini";}
  else if(idx==2){proto=1;url="https://api.anthropic.com/v1";model="claude-3-5-sonnet-latest";}
  else if(idx==3){proto=2;url="https://generativelanguage.googleapis.com/v1beta";model="gemini-2.5-flash";}
  else if(idx==4){proto=0;url="http://127.0.0.1:11434/v1";model="sakura-14b-qwen2.5-v1.0";}
  else if(idx==5){proto=0;url="http://127.0.0.1:8080/v1";model="local-model";}
  else if(idx==6){proto=0;url="https://api.siliconflow.cn/v1";model="Qwen/Qwen2.5-7B-Instruct";}
  else if(idx==7){proto=7;url="https://api-free.deepl.com";model="";}
  else if(idx==8){proto=7;url="https://api.deepl.com";model="";}
  else if(idx==9){proto=8;url="http://127.0.0.1:5000";model="";}
  syncingSettings=true;
  SelectProtocolId(proto);
  Box("Url").Text=url;
  if(model!="")Box("Model").Text=model;
  syncingSettings=false;
  UpdateSettingsVisibility(false);
  Say("已填入预设："+((ComboBoxItem)Get<ComboBox>("ApiPreset").SelectedItem).Content+"（DeepSeek 独立配置不受影响，请补充密钥后保存）");
 }
 static void UpdateSettingsVisibility(bool loadSlot){
  int mode=SelectedProtocolId();
  int sub=Get<ComboBox>("OnlineMtSub").SelectedIndex;
  bool needCloud=IsLlmProtocol(mode)||mode==7||mode==8||(mode==9&&OnlineMt.SubEngineId(sub)=="libre");
  bool needPkg=IsOfflineProtocol(mode)||mode==9;
  var cloud=Get<Expander>("CloudSettings");
  if(cloud!=null)cloud.IsExpanded=needCloud;
  var pkg=Get<Expander>("EnginePkgExpander");
  if(pkg!=null)pkg.IsExpanded=needPkg;
  var hint=Get<TextBlock>("AddressHint");
  if(hint!=null)hint.Text=EndpointHintFor(mode);
  var subPanel=Get<FrameworkElement>("OnlineMtSubPanel");
  if(subPanel!=null)subPanel.Visibility=mode==9?Visibility.Visible:Visibility.Collapsed;
  var streamChk=Get<CheckBox>("UseStream");
  if(streamChk!=null)streamChk.IsEnabled=(mode==0||mode==10);
  if(loadSlot){bool prevSup=suppressDirtyEvents;suppressDirtyEvents=true;try{LoadActiveSlotToUi(mode);}finally{suppressDirtyEvents=prevSup;}}
  RefreshEngineStatus();
 }
 static void SyncQuickSelectors(){
  if(w==null)return;
  bool prev=syncingSettings;
  syncingSettings=true;
  try{
   int pid=p.Protocol==4?3:p.Protocol;
   string key=Lang.PairKey(p.SourceLang,p.TargetLang);
   foreach(string engName in new[]{"LiveEngineQuick","ProofEngineQuick"}){
    var eng=Get<ComboBox>(engName);
    if(eng==null)continue;
    for(int i=0;i<eng.Items.Count;i++){
     var item=eng.Items[i] as ComboBoxItem;int t;
     if(item!=null&&item.Tag!=null&&int.TryParse(item.Tag.ToString(),out t)&&t==pid){eng.SelectedIndex=i;break;}
    }
   }
   foreach(string dirName in new[]{"LiveDirQuick","ProofDirQuick"}){
    var dir=Get<ComboBox>(dirName);
    if(dir==null)continue;
    int dirIdx=-1;
    for(int i=0;i<dir.Items.Count;i++){
     var item=dir.Items[i] as ComboBoxItem;
     if(item!=null&&String.Equals(Convert.ToString(item.Tag),key,StringComparison.OrdinalIgnoreCase)){dirIdx=i;break;}
    }
    dir.SelectedIndex=dirIdx;
   }
  }finally{syncingSettings=prev;}
 }
 static void SetDirection(int src,int dst){
  syncingSettings=true;
  Get<ComboBox>("SrcLang").SelectedIndex=Lang.ClampSrc(src);
  Get<ComboBox>("DstLang").SelectedIndex=Lang.ClampDst(dst);
  syncingSettings=false;
  RefreshEngineStatus();
 }
 static void ApplyQuickChange(int nextProto,int nextSrc,int nextDst){
  int oldProto=p.Protocol,oldSrc=p.SourceLang,oldDst=p.TargetLang,oldCfg=p.LangConfigured;
  if(oldProto==nextProto&&oldSrc==nextSrc&&oldDst==nextDst)return;
  p.Protocol=nextProto;p.SourceLang=Lang.ClampSrc(nextSrc);p.TargetLang=Lang.ClampDst(nextDst);p.LangConfigured=1;
  if(!Save()){
   p.Protocol=oldProto;p.SourceLang=oldSrc;p.TargetLang=oldDst;p.LangConfigured=oldCfg;
   SyncQuickSelectors();return;
  }
  syncingSettings=true;
  SelectProtocolId(p.Protocol);
  lastSelectedProtoId=SelectedProtocolId();
  Get<ComboBox>("SrcLang").SelectedIndex=p.SourceLang;
  Get<ComboBox>("DstLang").SelectedIndex=p.TargetLang;
  syncingSettings=false;
  UpdateSettingsVisibility(true);
  if(IsListening||liveProfile!=null)HotSwitchLiveProfile();
  else{
   if(!IsOfflineProtocol(p.Protocol)&&IsOfflineProtocol(oldProto))Offline.ReleaseIdle();
   if(p.Protocol!=9&&oldProto==9)OnlineMt.ReleaseIdle();
   UpdateLiveQuickWarn();
  }
  UpdateModelBadge();
  Say("已快速切换："+ProtocolShortLabel(p.Protocol));
 }
 static void SetupSettingsUi(){
  Btn("MtEn").Click+=delegate{try{Offline.Install("");}catch(Exception e){Say(e.Message);}};
  Btn("MtJa").Click+=delegate{try{Offline.Install("-Japanese");}catch(Exception e){Say(e.Message);}};
  Btn("MtRev").Click+=delegate{try{Offline.Install("-Reverse");}catch(Exception e){Say(e.Message);}};
  Btn("InstallOnlineMt").Click+=delegate{try{OnlineMt.Install();}catch(Exception e){Say(e.Message);}};
  Get<ComboBox>("Protocol").SelectionChanged+=delegate{
   if(syncingSettings)return;
   if(Get<PasswordBox>("Key").Password.Length>0){
    var ans=MessageBox.Show(w,"当前通道有尚未保存的新输入密钥，切换协议将清空输入框。\n\n仍要切换吗？","未保存密钥提示",MessageBoxButton.YesNo,MessageBoxImage.Warning);
    if(ans!=MessageBoxResult.Yes){syncingSettings=true;SelectProtocolId(lastSelectedProtoId);syncingSettings=false;return;}
   }
   lastSelectedProtoId=SelectedProtocolId();
   UpdateSettingsVisibility(true);
  };
  Get<ComboBox>("OnlineMtSub").SelectionChanged+=delegate{if(!syncingSettings)UpdateSettingsVisibility(true);};
  Get<ComboBox>("SrcLang").SelectionChanged+=delegate{if(!syncingSettings)RefreshEngineStatus();};
  Get<ComboBox>("DstLang").SelectionChanged+=delegate{if(!syncingSettings)RefreshEngineStatus();};
  Btn("SwapLang").Click+=delegate{
   int ns,nd;Lang.Swap(Get<ComboBox>("SrcLang").SelectedIndex,Get<ComboBox>("DstLang").SelectedIndex,out ns,out nd);
   SetDirection(ns,nd);
  };
  Btn("DirJaZh").Click+=delegate{SetDirection(1,0);};
  Btn("DirEnZh").Click+=delegate{SetDirection(2,0);};
  Btn("DirZhJa").Click+=delegate{SetDirection(3,2);};
  Btn("DirZhEn").Click+=delegate{SetDirection(3,1);};
  Btn("DirAutoZh").Click+=delegate{SetDirection(0,0);};
  Get<ComboBox>("ApiPreset").SelectionChanged+=delegate{
   if(syncingSettings)return;
   var idx=Get<ComboBox>("ApiPreset").SelectedIndex;
   if(idx>0){ApplyApiPreset(idx);syncingSettings=true;Get<ComboBox>("ApiPreset").SelectedIndex=0;syncingSettings=false;}
  };
  Btn("PromptNatural").Click+=delegate{Box("Prompt").Text="译为自然流畅的目标语言，保留变量、控制符与角色语气。";};
  Btn("PromptLiterary").Click+=delegate{Box("Prompt").Text="译文雅致流畅、富有文学感染力，兼顾角色口吻与情绪，保留变量和控制符。";};
  Btn("PromptHonorific").Click+=delegate{Box("Prompt").Text="译为自然目标语言并适度保留日语敬语称谓（如前辈、小姐、桑），保留变量和控制符。";};
  Btn("PromptLiteral").Click+=delegate{Box("Prompt").Text="忠实直译，贴近原文语义与句式，便于校对对照，完整保留变量、标点与控制符。";};
  syncingSettings=true;suppressDirtyEvents=true;
  SelectProtocolId(p.Protocol);
  lastSelectedProtoId=SelectedProtocolId();
  Get<ComboBox>("SrcLang").SelectedIndex=Lang.ClampSrc(p.SourceLang);
  Get<ComboBox>("DstLang").SelectedIndex=Lang.ClampDst(p.TargetLang);
  Get<ComboBox>("OnlineMtSub").SelectedIndex=Math.Max(0,Math.Min(OnlineMt.SubEngines.Length-1,p.OnlineMtSub));
  Get<CheckBox>("UseStream").IsChecked=p.UseStream;
  Box("Temperature").Text=p.Temperature.ToString("0.0#",System.Globalization.CultureInfo.InvariantCulture);
  Box("TimeoutSec").Text=p.RequestTimeoutSec.ToString();
  Box("Limit").Text=p.RequestLimit.ToString();
  Box("Prompt").Text=p.Prompt;
  syncingSettings=false;
  UpdateSettingsVisibility(true);
  suppressDirtyEvents=false;ClearSettingsDirty();
  SyncQuickSelectors();
  foreach(string engName in new[]{"LiveEngineQuick","ProofEngineQuick"}){
   var engCb=Get<ComboBox>(engName);
   if(engCb==null)continue;
   engCb.SelectionChanged+=delegate{
    if(syncingSettings)return;
    if(busy){SyncQuickSelectors();Say("批量翻译进行中，请先暂停再切换引擎。");return;}
    var item=engCb.SelectedItem as ComboBoxItem;int id;
    if(item!=null&&item.Tag!=null&&int.TryParse(item.Tag.ToString(),out id))ApplyQuickChange(id,p.SourceLang,p.TargetLang);
   };
  }
  foreach(string dirName in new[]{"LiveDirQuick","ProofDirQuick"}){
   var dirCb=Get<ComboBox>(dirName);
   if(dirCb==null)continue;
   dirCb.SelectionChanged+=delegate{
    if(syncingSettings)return;
    if(busy){SyncQuickSelectors();Say("批量翻译进行中，请先暂停再切换方向。");return;}
    var item=dirCb.SelectedItem as ComboBoxItem;
    if(item==null||item.Tag==null)return;
    string[] parts=item.Tag.ToString().Split('-');
    if(parts.Length!=2)return;
    int s=Array.IndexOf(Lang.SrcCodes,parts[0]),d=Array.IndexOf(Lang.DstCodes,parts[1]);
    if(s>=0&&d>=0)ApplyQuickChange(p.Protocol,s,d);
   };
  }
  var expCfg=w.FindName("ExportConfigBtn") as Button;
  if(expCfg!=null)expCfg.Click+=delegate{ExportSanitizedConfig();};
  var impCfg=w.FindName("ImportConfigBtn") as Button;
  if(impCfg!=null)impCfg.Click+=delegate{ImportSanitizedConfig();};
  var rstCfg=w.FindName("ResetDefaultsBtn") as Button;
  if(rstCfg!=null)rstCfg.Click+=delegate{
   if(MessageBox.Show(w,"将采样温度、超时秒数、请求上限、流式开关和翻译提示词恢复为默认值？（不影响已保存密钥与游戏库）","恢复默认参数",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
   Box("Temperature").Text="0.2";Box("TimeoutSec").Text="60";Box("Limit").Text="0";
   Get<CheckBox>("UseStream").IsChecked=true;
   Box("Prompt").Text="译为自然的简体中文，保留变量和控制符。";
   MarkSettingsDirty();ShowToast("已填入默认参数，按 Ctrl+S 保存","Info");
  };
 }
 static string SanitizeConfigUrl(string u){
  if(String.IsNullOrWhiteSpace(u))return "";
  Uri uri;
  if(!Uri.TryCreate(u.Trim(),UriKind.Absolute,out uri))return "";
  if(uri.Scheme!="https"&&!(uri.Scheme=="http"&&uri.IsLoopback))return "";
  var ub=new UriBuilder(uri){UserName="",Password="",Query="",Fragment=""};
  string clean=ub.Uri.AbsoluteUri.TrimEnd('/');
  if(System.Text.RegularExpressions.Regex.IsMatch(clean,@"\bsk-[A-Za-z0-9_\-+/=]{8,}|\bBearer(?:\s+|%20)|/(?:api[_-]?key|access[_-]?token|token|secret|key)/[^/]+",System.Text.RegularExpressions.RegexOptions.IgnoreCase))return "";
  return clean;
 }
 internal static System.Collections.Generic.List<string> FindUrlChangedSecretSlots(Profile oldP,Profile newP){
  var slots=new System.Collections.Generic.List<string>();
  if(oldP==null||newP==null)return slots;
  if(newP.Url!=oldP.Url&&!String.IsNullOrEmpty(oldP.Secret))slots.Add("通用 API");
  if(newP.DsUrl!=oldP.DsUrl&&!String.IsNullOrEmpty(oldP.DsSecret))slots.Add("DeepSeek");
  if(newP.DeepLUrl!=oldP.DeepLUrl&&!String.IsNullOrEmpty(oldP.DeepLSecret))slots.Add("DeepL");
  if(newP.LibreUrl!=oldP.LibreUrl&&!String.IsNullOrEmpty(oldP.LibreSecret))slots.Add("LibreTranslate");
  return slots;
 }
 internal static System.Collections.Generic.Dictionary<string,object> BuildSanitizedConfigDict(Profile prof){
  return new System.Collections.Generic.Dictionary<string,object>{
   {"version",1},
   {"protocol",prof.Protocol},
   {"sourceLang",prof.SourceLang},
   {"targetLang",prof.TargetLang},
   {"onlineMtSub",prof.OnlineMtSub},
   {"temperature",prof.Temperature},
   {"requestTimeoutSec",prof.RequestTimeoutSec},
   {"requestLimit",prof.RequestLimit},
   {"useStream",prof.UseStream},
   {"prompt",RedactForLog(prof.Prompt??"")},
   {"url",SanitizeConfigUrl(prof.Url)},
   {"model",prof.Model??""},
   {"backupModel",prof.BackupModel??""},
   {"dsUrl",SanitizeConfigUrl(prof.DsUrl)},
   {"dsModel",prof.DsModel??""},
   {"dsBackupModel",prof.DsBackupModel??""},
   {"deepLUrl",SanitizeConfigUrl(prof.DeepLUrl)},
   {"libreUrl",SanitizeConfigUrl(prof.LibreUrl)},
   {"globalTerms",RedactForLog(prof.GlobalTerms??"")}
  };
 }
 static void ValidateImportUrl(string val,string label){
  if(String.IsNullOrEmpty(val))return;
  Uri u;
  if(!Uri.TryCreate(val,UriKind.Absolute,out u)||u.UserInfo!=""||u.Query!=""||u.Fragment!=""||(u.Scheme!="https"&&!(u.Scheme=="http"&&u.IsLoopback)))
   throw new System.IO.IOException(label+" 格式无效（仅允许无参数 HTTPS 或本机 HTTP 地址）。");
 }
 internal static void ApplySanitizedConfigDict(Profile prof,System.Collections.Generic.Dictionary<string,object> d){
  if(prof==null||d==null)throw new System.IO.IOException("配置格式无效。");
  object verObj;
  if(!d.TryGetValue("version",out verObj)||verObj==null||Convert.ToInt32(verObj)!=1)
   throw new System.IO.IOException("不支持的配置版本（需 version=1）。");
  object v;
  if(d.TryGetValue("protocol",out v)&&v!=null){int pv=Convert.ToInt32(v);if(pv<0||pv>10||pv==4)throw new System.IO.IOException("无效协议编号："+pv);prof.Protocol=pv;}
  if(d.TryGetValue("sourceLang",out v)&&v!=null){int sv=Convert.ToInt32(v);if(sv<0||sv>=Lang.SrcCodes.Length)throw new System.IO.IOException("无效源语言编号："+sv);prof.SourceLang=sv;}
  if(d.TryGetValue("targetLang",out v)&&v!=null){int dv=Convert.ToInt32(v);if(dv<0||dv>=Lang.DstCodes.Length)throw new System.IO.IOException("无效目标语言编号："+dv);prof.TargetLang=dv;}
  prof.LangConfigured=1;
  if(d.TryGetValue("onlineMtSub",out v)&&v!=null){int sub=Convert.ToInt32(v);if(sub<0||sub>=OnlineMt.SubEngines.Length)throw new System.IO.IOException("无效子引擎编号："+sub);prof.OnlineMtSub=sub;}
  if(d.TryGetValue("temperature",out v)&&v!=null){double t=Convert.ToDouble(v,System.Globalization.CultureInfo.InvariantCulture);if(Double.IsNaN(t)||t<0||t>1.5)throw new System.IO.IOException("采样温度超出范围 (0–1.5)。");prof.Temperature=t;}
  if(d.TryGetValue("requestTimeoutSec",out v)&&v!=null){int to=Convert.ToInt32(v);if(to<5||to>180)throw new System.IO.IOException("超时秒数超出范围 (5–180)。");prof.RequestTimeoutSec=to;}
  if(d.TryGetValue("requestLimit",out v)&&v!=null){int lm=Convert.ToInt32(v);if(lm<0)throw new System.IO.IOException("请求上限须为非负整数。");prof.RequestLimit=lm;}
  if(d.TryGetValue("useStream",out v)&&v!=null)prof.UseStream=Convert.ToBoolean(v);
  if(d.TryGetValue("prompt",out v)&&v is string)prof.Prompt=(string)v;
  if(d.TryGetValue("url",out v)&&v is string){string u=((string)v).Trim().TrimEnd('/');ValidateImportUrl(u,"url");prof.Url=u;}
  if(d.TryGetValue("model",out v)&&v is string)prof.Model=(string)v;
  if(d.TryGetValue("backupModel",out v)&&v is string)prof.BackupModel=(string)v;
  if(d.TryGetValue("dsUrl",out v)&&v is string&&!String.IsNullOrWhiteSpace((string)v)){string u=((string)v).Trim().TrimEnd('/');ValidateImportUrl(u,"dsUrl");prof.DsUrl=u;}
  if(d.TryGetValue("dsModel",out v)&&v is string&&!String.IsNullOrWhiteSpace((string)v))prof.DsModel=(string)v;
  if(d.TryGetValue("dsBackupModel",out v)&&v is string)prof.DsBackupModel=(string)v;
  if(d.TryGetValue("deepLUrl",out v)&&v is string){string u=((string)v).Trim().TrimEnd('/');ValidateImportUrl(u,"deepLUrl");prof.DeepLUrl=u;}
  if(d.TryGetValue("libreUrl",out v)&&v is string){string u=((string)v).Trim().TrimEnd('/');ValidateImportUrl(u,"libreUrl");prof.LibreUrl=u;}
  if(d.TryGetValue("globalTerms",out v)&&v is string)prof.GlobalTerms=(string)v;
 }
 static void ExportSanitizedConfig(){
  var dlg=new Microsoft.Win32.SaveFileDialog{Title="导出无密钥配置 JSON（已剔除密钥、URL 凭据与查询参数）",Filter="配置文件|*.json",FileName="vntranslate-config.json"};
  if(dlg.ShowDialog(w)!=true)return;
  try{
   PatchWorkbench.RejectReparseChain(dlg.FileName);
   string json=Json().Serialize(BuildSanitizedConfigDict(p));
   System.IO.File.WriteAllText(dlg.FileName,json,new System.Text.UTF8Encoding(false));
   ShowToast("已导出配置（不含密钥与游戏库；URL 路径、提示词与术语以明文保存）","Ok");
  }catch(Exception ex){Say("导出配置失败："+ex.Message);}
 }
 static void ImportSanitizedConfig(){
  if(busy||IsListening||fetching){Say("请先停止监听或等待批量任务结束再导入配置。");return;}
  if(settingsDirty&&!ConfirmDiscardSettings())return;
  var dlg=new Microsoft.Win32.OpenFileDialog{Title="导入无密钥配置 JSON",Filter="配置文件|*.json"};
  if(dlg.ShowDialog(w)!=true)return;
  Profile oldP=p;
  bool committed=false;
  try{
   PatchWorkbench.RejectReparseChain(dlg.FileName);
   if(new System.IO.FileInfo(dlg.FileName).Length>1024*1024)throw new System.IO.IOException("配置文件过大。");
   var d=Json().Deserialize<System.Collections.Generic.Dictionary<string,object>>(System.IO.File.ReadAllText(dlg.FileName,new System.Text.UTF8Encoding(false,true)));
   if(d==null)throw new System.IO.IOException("配置格式无效。");
   // Validate & save on an isolated clone; commit to global p only if Save() succeeds
   var clone=Json().Deserialize<Profile>(Json().Serialize(p));
   ApplySanitizedConfigDict(clone,d);
   var droppedSlots=FindUrlChangedSecretSlots(oldP,clone);
   if(droppedSlots.Count>0){
    if(MessageBox.Show(w,"导入配置改变了以下通道的服务地址：\n"+String.Join("、",droppedSlots)+"\n\n为防止旧密钥发送到新地址，导入将清除这些通道已保存的密钥（需重填）。\n\n是否继续导入？","服务地址变更确认",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
    if(clone.Url!=oldP.Url&&!String.IsNullOrEmpty(oldP.Secret))clone.Secret="";
    if(clone.DsUrl!=oldP.DsUrl&&!String.IsNullOrEmpty(oldP.DsSecret))clone.DsSecret="";
    if(clone.DeepLUrl!=oldP.DeepLUrl&&!String.IsNullOrEmpty(oldP.DeepLSecret))clone.DeepLSecret="";
    if(clone.LibreUrl!=oldP.LibreUrl&&!String.IsNullOrEmpty(oldP.LibreSecret))clone.LibreSecret="";
   }
   p=clone;
   bool saved=false;
   try{saved=Save();}catch(Exception saveEx){p=oldP;Say("保存导入配置失败（已保留原配置）："+saveEx.Message);return;}
   if(!saved){p=oldP;return;}
   committed=true;
   // Disk commit succeeded: keep p=clone even if UI refresh or logging throws so memory matches disk.
   try{
    suppressDirtyEvents=true;syncingSettings=true;
    try{
     SelectProtocolId(p.Protocol);lastSelectedProtoId=SelectedProtocolId();
     Get<ComboBox>("SrcLang").SelectedIndex=p.SourceLang;
     Get<ComboBox>("DstLang").SelectedIndex=p.TargetLang;
     Get<ComboBox>("OnlineMtSub").SelectedIndex=p.OnlineMtSub;
     Get<CheckBox>("UseStream").IsChecked=p.UseStream;
     Box("Temperature").Text=p.Temperature.ToString("0.0#",System.Globalization.CultureInfo.InvariantCulture);
     Box("TimeoutSec").Text=p.RequestTimeoutSec.ToString();
     Box("Limit").Text=p.RequestLimit.ToString();
     Box("Prompt").Text=p.Prompt;
     UpdateSettingsVisibility(true);
    }finally{syncingSettings=false;suppressDirtyEvents=false;}
    ClearSettingsDirty();SyncQuickSelectors();UpdateModelBadge();UpdateContextBar();
    ShowToast(droppedSlots.Count>0?"已导入配置（因服务地址变更已清除对应旧密钥，请重填）":"已导入配置（保留本机原有密钥）",droppedSlots.Count>0?"Warn":"Ok");
   }catch(Exception uiEx){
    try{PushLog("配置已保存到磁盘，但刷新设置界面异常（建议重开设置页）："+uiEx.Message,"Warn");}catch{}
   }
  }catch(Exception ex){if(!committed){p=oldP;Say("导入配置失败（已保留原配置）："+ex.Message);}}
 }
}
