using System;
using System.Windows;
using System.Windows.Controls;

partial class App {
 static bool syncingSettings;
 static int SelectedProtocolId(){
  var cb=Get<ComboBox>("Protocol");
  if(cb==null)return 0;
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
  if(proto==0)return "OpenAI 兼容根地址示例：https://api.deepseek.com / https://api.openai.com/v1 / http://127.0.0.1:11434/v1";
  if(proto==1)return "Claude 根地址示例：https://api.anthropic.com/v1";
  if(proto==2)return "Gemini 根地址示例：https://generativelanguage.googleapis.com/v1beta";
  if(proto==3)return "离线模式（Argos 本地模型）· 无需网络与密钥，自动忽略云端配置";
  if(proto==5)return "Google 翻译（gtx）· 免密钥直连，无需填写服务地址";
  if(proto==6)return "MyMemory 翻译 · 免密钥直连，无需填写服务地址";
  if(proto==7)return "DeepL API 端点（留空自动按密钥识别 api-free / api.deepl.com），请在下方填写 Auth Key";
  if(proto==8)return "LibreTranslate 根地址示例：http://127.0.0.1:5000 或自建 HTTPS 地址（密钥可选）";
  if(proto==9)return "Python 翻译扩展（需安装 deep-translator），子引擎在上方选择；仅 LibreTranslate 可填自定义地址/密钥";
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
    rs.Text="当前方向："+pair+" · "+(OnlineMt.PyInstalled?"✅ Python 扩展已就绪":"⬜ 需先点击下方「安装在线翻译扩展」");
   }else{
    rs.Text="当前方向："+pair+" · ✅ 当前引擎直接支持";
   }
  }
 }
 static void ApplyApiPreset(int idx){
  if(idx<=0)return;
  // 1=DeepSeek 2=OpenAI 3=Claude 4=Gemini 5=Ollama 6=llama.cpp 7=SiliconFlow 8=DeepL Free 9=DeepL Pro 10=LibreTranslate
  int proto=0;string url="",model="";
  if(idx==1){proto=0;url="https://api.deepseek.com";model="deepseek-flash";}
  else if(idx==2){proto=0;url="https://api.openai.com/v1";model="gpt-4o-mini";}
  else if(idx==3){proto=1;url="https://api.anthropic.com/v1";model="claude-3-5-sonnet-latest";}
  else if(idx==4){proto=2;url="https://generativelanguage.googleapis.com/v1beta";model="gemini-2.5-flash";}
  else if(idx==5){proto=0;url="http://127.0.0.1:11434/v1";model="sakura-14b-qwen2.5-v1.0";}
  else if(idx==6){proto=0;url="http://127.0.0.1:8080/v1";model="local-model";}
  else if(idx==7){proto=0;url="https://api.siliconflow.cn/v1";model="Qwen/Qwen2.5-7B-Instruct";}
  else if(idx==8){proto=7;url="https://api-free.deepl.com";model="";}
  else if(idx==9){proto=7;url="https://api.deepl.com";model="";}
  else if(idx==10){proto=8;url="http://127.0.0.1:5000";model="";}
  syncingSettings=true;
  SelectProtocolId(proto);
  Box("Url").Text=url;
  if(model!="")Box("Model").Text=model;
  syncingSettings=false;
  UpdateSettingsVisibility();
  Say("已填入预设："+((ComboBoxItem)Get<ComboBox>("ApiPreset").SelectedItem).Content+"（请补充密钥或点击保存）");
 }
 static void UpdateSettingsVisibility(){
  int mode=SelectedProtocolId();
  bool needCloud=IsLlmProtocol(mode)||mode==7||mode==8;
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
  if(streamChk!=null)streamChk.IsEnabled=(mode==0);
  RefreshEngineStatus();
 }
 static void SyncQuickSelectors(){
  if(w==null)return;
  var eng=Get<ComboBox>("LiveEngineQuick");
  var dir=Get<ComboBox>("LiveDirQuick");
  if(eng==null||dir==null)return;
  bool prev=syncingSettings;
  syncingSettings=true;
  try{
   int pid=p.Protocol==4?3:p.Protocol;
   for(int i=0;i<eng.Items.Count;i++){
    var item=eng.Items[i] as ComboBoxItem;int t;
    if(item!=null&&item.Tag!=null&&int.TryParse(item.Tag.ToString(),out t)&&t==pid){eng.SelectedIndex=i;break;}
   }
   string key=Lang.PairKey(p.SourceLang,p.TargetLang);
   int dirIdx=-1;
   for(int i=0;i<dir.Items.Count;i++){
    var item=dir.Items[i] as ComboBoxItem;
    if(item!=null&&String.Equals(Convert.ToString(item.Tag),key,StringComparison.OrdinalIgnoreCase)){dirIdx=i;break;}
   }
   dir.SelectedIndex=dirIdx;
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
  Get<ComboBox>("SrcLang").SelectedIndex=p.SourceLang;
  Get<ComboBox>("DstLang").SelectedIndex=p.TargetLang;
  syncingSettings=false;
  UpdateSettingsVisibility();
  if(IsListening||liveProfile!=null)HotSwitchLiveProfile();
  else{
   if(!IsOfflineProtocol(p.Protocol)&&IsOfflineProtocol(oldProto))Offline.ReleaseIdle();
   if(p.Protocol!=9&&oldProto==9)OnlineMt.ReleaseIdle();
  }
  UpdateModelBadge();
  Say("已快速切换："+ProtocolShortLabel(p.Protocol));
 }
 static void SetupSettingsUi(){
  Btn("MtEn").Click+=delegate{try{Offline.Install("");}catch(Exception e){Say(e.Message);}};
  Btn("MtJa").Click+=delegate{try{Offline.Install("-Japanese");}catch(Exception e){Say(e.Message);}};
  Btn("MtRev").Click+=delegate{try{Offline.Install("-Reverse");}catch(Exception e){Say(e.Message);}};
  Btn("InstallOnlineMt").Click+=delegate{try{OnlineMt.Install();}catch(Exception e){Say(e.Message);}};
  Get<ComboBox>("Protocol").SelectionChanged+=delegate{if(!syncingSettings)UpdateSettingsVisibility();};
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
  syncingSettings=true;
  SelectProtocolId(p.Protocol);
  Get<ComboBox>("SrcLang").SelectedIndex=Lang.ClampSrc(p.SourceLang);
  Get<ComboBox>("DstLang").SelectedIndex=Lang.ClampDst(p.TargetLang);
  Get<ComboBox>("OnlineMtSub").SelectedIndex=Math.Max(0,Math.Min(OnlineMt.SubEngines.Length-1,p.OnlineMtSub));
  Get<CheckBox>("UseStream").IsChecked=p.UseStream;
  Box("Temperature").Text=p.Temperature.ToString("0.0#",System.Globalization.CultureInfo.InvariantCulture);
  Box("TimeoutSec").Text=p.RequestTimeoutSec.ToString();
  Box("Backup").Text=p.BackupModel;
  Box("Limit").Text=p.RequestLimit.ToString();
  Box("Url").Text=p.Url;
  Box("Model").Text=p.Model;
  Box("Prompt").Text=p.Prompt;
  syncingSettings=false;
  UpdateSettingsVisibility();
  SyncQuickSelectors();
  Get<ComboBox>("LiveEngineQuick").SelectionChanged+=delegate{
   if(syncingSettings)return;
   var item=Get<ComboBox>("LiveEngineQuick").SelectedItem as ComboBoxItem;int id;
   if(item!=null&&item.Tag!=null&&int.TryParse(item.Tag.ToString(),out id))ApplyQuickChange(id,p.SourceLang,p.TargetLang);
  };
  Get<ComboBox>("LiveDirQuick").SelectionChanged+=delegate{
   if(syncingSettings)return;
   var item=Get<ComboBox>("LiveDirQuick").SelectedItem as ComboBoxItem;
   if(item==null||item.Tag==null)return;
   string[] parts=item.Tag.ToString().Split('-');
   if(parts.Length!=2)return;
   int s=Array.IndexOf(Lang.SrcCodes,parts[0]),d=Array.IndexOf(Lang.DstCodes,parts[1]);
   if(s>=0&&d>=0)ApplyQuickChange(p.Protocol,s,d);
  };
 }
}
