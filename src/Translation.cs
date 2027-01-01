using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

static class Memory {
 const string dll="winsqlite3.dll";
 [DllImport(dll,CharSet=CharSet.Unicode)] static extern int sqlite3_open16(string path,out IntPtr db);
 [DllImport(dll)] static extern int sqlite3_close(IntPtr db);
 [DllImport(dll,CharSet=CharSet.Unicode)] static extern int sqlite3_prepare16_v2(IntPtr db,string sql,int n,out IntPtr stmt,IntPtr tail);
 [DllImport(dll,CharSet=CharSet.Unicode)] static extern int sqlite3_bind_text16(IntPtr stmt,int i,string value,int n,IntPtr destructor);
 [DllImport(dll)] static extern int sqlite3_step(IntPtr stmt);
 [DllImport(dll,CharSet=CharSet.Unicode)] static extern IntPtr sqlite3_column_text16(IntPtr stmt,int index);
 [DllImport(dll)] static extern int sqlite3_finalize(IntPtr stmt);
 static void Check(int code){if(code!=0)throw new IOException("SQLite 操作失败，错误码 "+code);}
 static string Run(IntPtr db,string sql,params string[] values){
  IntPtr stmt;
  Check(sqlite3_prepare16_v2(db,sql,-1,out stmt,IntPtr.Zero));
  try{
   for(int i=0;i<values.Length;i++)Check(sqlite3_bind_text16(stmt,i+1,values[i],-1,new IntPtr(-1)));
   int code=sqlite3_step(stmt);
   if(code==100)return Marshal.PtrToStringUni(sqlite3_column_text16(stmt,0));
   if(code!=101)Check(code);
   return null;
  }finally{sqlite3_finalize(stmt);}
 }
 public static string Access(string path,Profile p,string input,string output){
  IntPtr db;
  Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
  int result=sqlite3_open16(path,out db);
  try{
   Check(result);
   Run(db,"PRAGMA busy_timeout=5000");
   Run(db,"CREATE TABLE IF NOT EXISTS translations(endpoint TEXT,model TEXT,prompt TEXT,source TEXT,target TEXT,PRIMARY KEY(endpoint,model,prompt,source))");
   if(output==null)return Run(db,"SELECT target FROM translations WHERE endpoint=? AND model=? AND prompt=? AND source=?",p.Url,p.MemoryScope+(p.CacheKeyPrefix??"")+(p.Protocol==0||p.Protocol==10?"":p.Protocol+"|")+p.Model,p.Prompt,input);
   return Run(db,"INSERT OR REPLACE INTO translations VALUES(?,?,?,?,?)",p.Url,p.MemoryScope+(p.CacheKeyPrefix??"")+(p.Protocol==0||p.Protocol==10?"":p.Protocol+"|")+p.Model,p.Prompt,input,output);
  }finally{if(db!=IntPtr.Zero)sqlite3_close(db);}
 }
 public static string AccessRaw(string path,string endpoint,string model,string prompt,string input,string output){
  IntPtr db;
  Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
  int result=sqlite3_open16(path,out db);
  try{
   Check(result);
   Run(db,"PRAGMA busy_timeout=5000");
   Run(db,"CREATE TABLE IF NOT EXISTS translations(endpoint TEXT,model TEXT,prompt TEXT,source TEXT,target TEXT,PRIMARY KEY(endpoint,model,prompt,source))");
   if(output==null)return Run(db,"SELECT target FROM translations WHERE endpoint=? AND model=? AND prompt=? AND source=?",endpoint,model,prompt,input);
   return Run(db,"INSERT OR REPLACE INTO translations VALUES(?,?,?,?,?)",endpoint,model,prompt,input,output);
  }finally{if(db!=IntPtr.Zero)sqlite3_close(db);}
 }
 public static bool IsMtCached(string path,string source,string target){
  if(!File.Exists(path)||String.IsNullOrEmpty(source)||String.IsNullOrEmpty(target))return false;
  IntPtr db;
  if(sqlite3_open16(path,out db)!=0){if(db!=IntPtr.Zero)sqlite3_close(db);return false;}
  try{
   return Run(db,"SELECT 1 FROM translations WHERE (endpoint LIKE 'offline://%' OR endpoint LIKE 'mt://%') AND source=? AND target=? LIMIT 1",source,target)!=null;
  }catch{return false;}finally{if(db!=IntPtr.Zero)sqlite3_close(db);}
 }
}

partial class App {
 static readonly HttpClient client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromMinutes(3)};
 internal static void EnsureTls(){
  System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
  try{System.Net.ServicePointManager.SecurityProtocol|=(System.Net.SecurityProtocolType)12288;}catch{}
  System.Net.ServicePointManager.DefaultConnectionLimit=8;
  System.Net.ServicePointManager.UseNagleAlgorithm=false;
  System.Net.ServicePointManager.Expect100Continue=false;
 }
 static string Database {get{return Path.Combine(Path.GetDirectoryName(file),"translations.db");}}
 internal static string FastMtCacheDb {get{return String.IsNullOrEmpty(file)?null:Database;}}
 static string Protect(string key,string url){
  if(key=="")return "";
  return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(key),Encoding.UTF8.GetBytes(url),DataProtectionScope.CurrentUser));
 }
 static int requests;
 static long tokens;
 static void UpdateUsage(){
  if(w!=null&&w.Dispatcher.CheckAccess())Get<TextBlock>("Usage").Text="本次运行 · "+requests+" 次请求 · 服务返回 "+tokens+" tokens";
 }
 static Task<string> Request(Profile config,string input,bool test){
  return Request(config,input,test,CancellationToken.None);
 }
 static string ParseJsonReply(JavaScriptSerializer json,string data,int protocol){
  var reply=json.Deserialize<Reply>(data);
  if(reply.usage!=null){int used=reply.usage.total_tokens>0?reply.usage.total_tokens:reply.usage.input_tokens+reply.usage.output_tokens;tokens+=used;UpdateUsage();}
  if(reply.usageMetadata!=null){tokens+=reply.usageMetadata.totalTokenCount;UpdateUsage();}
  var value=protocol==1?String.Concat(reply.content.Where(x=>x.type=="text").Select(x=>x.text)):
   protocol==2?String.Concat(reply.candidates[0].content.parts.Where(x=>!x.thought).Select(x=>x.text)):reply.choices[0].message.content;
  return value==null?"":value.Trim();
 }
 static string SampleForLang(int srcLang,int dstLang){
  string sc=Lang.SrcCode(srcLang);
  if(sc=="ja")return "今日はいい天気ですね。";
  if(sc=="zh")return "今天天气真不错。";
  if(sc=="zt")return "今天天氣真不錯。";
  if(sc=="en")return "Good morning.";
  return dstLang==0?"Good morning.":"今天天气真不错。";
 }
 static string BuildSystemPrompt(Profile config,bool test){
  if(test)return "Reply OK.";
  string dir=Lang.PromptInstruction(config.SourceLang,config.TargetLang);
  string pr=config.Prompt??"";
  bool hasRoleTag=pr.Contains("[旁白]")||pr.Contains("[心声]")||pr.Contains("[对白]");
  string head=hasRoleTag
   ?"Translate the user text naturally for a visual novel, preserving tone, emotional punctuation, and outer brackets like 「」/『』 when present. Follow the requested role-tag prefix format. "
   :"Translate the user text naturally and faithfully for a visual novel. Return only the translation. Preserve outer brackets like 「」/『』 when present. ";
  return head+(dir.Length>0?dir+" ":"")+pr;
 }
 internal static bool IsOfflineMode {get{return p!=null&&IsOfflineProtocol(p.Protocol);}}
 static async Task<string> RequestStream(Profile config,string input,Action<string> onDelta,CancellationToken ct){
  if((config.Protocol!=0&&config.Protocol!=10)||!config.UseStream)return await Request(config,input,false,ct);
  if(IsOfflineMode)throw new OperationCanceledException("已切换至离线模式，已拦截旧在线请求。");
  EnsureTls();
  Uri address;
  if(!Uri.TryCreate(config.Url,UriKind.Absolute,out address)||address.UserInfo!=""||address.Query!=""||address.Fragment!=""||
    (address.Scheme!="https"&&!(address.Scheme=="http"&&address.IsLoopback)))
    throw new Exception("请填写 HTTPS 服务根地址，HTTP 仅限本机。");
  if(config.Model=="")throw new Exception("请填写模型名称。");
  var json=new JavaScriptSerializer();
  string system=BuildSystemPrompt(config,false);
  double temp=Math.Max(0.0,Math.Min(1.5,Double.IsNaN(config.Temperature)?0.2:config.Temperature));
  string body=json.Serialize(new {
   model=config.Model,stream=true,temperature=temp,
   stream_options=new {include_usage=true},
   messages=new[]{new {role="system",content=system},new {role="user",content=input}}
  });
  int timeoutMs=Math.Max(5,Math.Min(180,config.RequestTimeoutSec<=0?60:config.RequestTimeoutSec))*1000;
  using(var linked=CancellationTokenSource.CreateLinkedTokenSource(ct)){
   linked.CancelAfter(timeoutMs);
   using(var req=new HttpRequestMessage(HttpMethod.Post,config.Url.TrimEnd('/')+"/chat/completions")){
    if(config.Secret!=""){
     var key=Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(config.Secret),Encoding.UTF8.GetBytes(config.Url),DataProtectionScope.CurrentUser));
     req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
    }
    req.Content=new StringContent(body,Encoding.UTF8,"application/json");
    if(p.RequestLimit>0&&requests>=p.RequestLimit)throw new IOException("已达到本次运行请求上限，可在翻译设置中调整。");
    if(IsOfflineMode)throw new OperationCanceledException("已切换至离线模式，已拦截旧在线请求。");
    linked.Token.ThrowIfCancellationRequested();
    Interlocked.Increment(ref requests);UpdateUsage();
    using(var response=await client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,linked.Token)){
     int code=(int)response.StatusCode;
     if((code==429||code>=500)&&!String.IsNullOrEmpty(config.BackupModel)&&config.BackupModel!=config.Model){
      var backup=new Profile{Secret=config.Secret,Model=config.BackupModel,Protocol=config.Protocol,Prompt=config.Prompt,Url=config.Url,SourceLang=config.SourceLang,TargetLang=config.TargetLang,Temperature=config.Temperature,RequestTimeoutSec=config.RequestTimeoutSec,UseStream=config.UseStream};
      return await RequestStream(backup,input,onDelta,ct);
     }
     if(!response.IsSuccessStatusCode)throw new Exception("HTTP "+code+" · "+(code==401||code==403?"请检查密钥与权限":code==402?"账户余额不足":code==429?"请求过多或额度不足":"请检查地址、模型和服务状态"));
     string media=response.Content.Headers.ContentType!=null?response.Content.Headers.ContentType.MediaType:"";
     if(!String.Equals(media,"text/event-stream",StringComparison.OrdinalIgnoreCase)){
      string raw=await response.Content.ReadAsStringAsync();
      string val=ParseJsonReply(json,raw,0);
      if(!String.IsNullOrWhiteSpace(val)){if(onDelta!=null)onDelta(val);return val;}
      throw new Exception("没有收到有效文本，请检查所选协议及模型响应。");
     }
     var sb=new StringBuilder();
     using(var stream=await response.Content.ReadAsStreamAsync())
     using(var reader=new StreamReader(stream,Encoding.UTF8)){
      string line;
      while((line=await reader.ReadLineAsync())!=null){
       linked.Token.ThrowIfCancellationRequested();
       if(!line.StartsWith("data:"))continue;
       string payload=line.Substring(5).Trim();
       if(payload=="[DONE]")break;
       if(payload.Length==0)continue;
        var d=json.Deserialize<System.Collections.Generic.Dictionary<string,object>>(payload);
        if(d==null)continue;
        if(d.ContainsKey("error")&&d["error"]!=null)throw new IOException("服务返回流式错误，已停止接收。");
        object uObj;
        if(d.TryGetValue("usage",out uObj)&&uObj is System.Collections.Generic.Dictionary<string,object>){
         var ud=(System.Collections.Generic.Dictionary<string,object>)uObj;
         int tt=0,it=0,ot=0;object v;
         if(ud.TryGetValue("total_tokens",out v)&&v!=null)tt=Convert.ToInt32(v);
         if(ud.TryGetValue("input_tokens",out v)&&v!=null)it=Convert.ToInt32(v);
         if(ud.TryGetValue("output_tokens",out v)&&v!=null)ot=Convert.ToInt32(v);
         int used=tt>0?tt:it+ot;
         if(used>0){tokens+=used;UpdateUsage();}
        }
        object chObj;
        if(!d.TryGetValue("choices",out chObj))continue;
        var ch=chObj as System.Collections.ArrayList;
        if(ch==null||ch.Count==0)continue;
        var c0=ch[0] as System.Collections.Generic.Dictionary<string,object>;
        if(c0==null)continue;
        object dlObj;
        if(!c0.TryGetValue("delta",out dlObj))continue;
        var dl=dlObj as System.Collections.Generic.Dictionary<string,object>;
        if(dl==null)continue;
        object txtObj;
        if(dl.TryGetValue("content",out txtObj)&&txtObj!=null){
         string piece=txtObj.ToString();
         if(piece.Length>1048576-sb.Length)throw new IOException("流式响应过长");
         if(piece.Length>0){sb.Append(piece);if(onDelta!=null)onDelta(sb.ToString());}
        }
      }
     }
     string result=sb.ToString().Trim();
     if(!String.IsNullOrWhiteSpace(result))return result;
     throw new Exception("没有收到有效流式文本，请检查模型响应。");
    }
   }
  }
 }
 static async Task<string> Request(Profile config,string input,bool test,CancellationToken ct){
  if(IsOfflineProtocol(config.Protocol)){
   int sl=config.SourceLang,dl=config.TargetLang;
   if(config.Protocol==4&&config.LangConfigured==0){sl=1;dl=0;}
   string sample=test?SampleForLang(sl,dl):input;
   string mtRoute=Lang.ArgosRoute(sl,dl,sample);
   return await Offline.RunRoute(mtRoute,sample,ct);
  }
  if(IsOfflineMode)throw new OperationCanceledException("已切换至离线模式，已拦截旧在线请求。");
  if(IsOnlineMtProtocol(config.Protocol)){
   string sample=test?SampleForLang(config.SourceLang,config.TargetLang):input;
   if(p.RequestLimit>0&&requests>=p.RequestLimit)throw new IOException("已达到本次运行请求上限，可在翻译设置中调整。");
   Interlocked.Increment(ref requests);UpdateUsage();
   return await OnlineMt.Translate(config,sample,config.SourceLang,config.TargetLang,config.OnlineMtSub,config.RequestTimeoutSec<=0?60:config.RequestTimeoutSec,ct);
  }
  EnsureTls();
  Uri address;
  if(!Uri.TryCreate(config.Url,UriKind.Absolute,out address)||address.UserInfo!=""||address.Query!=""||address.Fragment!=""||
    (address.Scheme!="https"&&!(address.Scheme=="http"&&address.IsLoopback)))
    throw new Exception("请填写 HTTPS 服务根地址，HTTP 仅限本机。");
  if(config.Model=="")throw new Exception("请填写模型名称。");
  var json=new JavaScriptSerializer();
  string system=BuildSystemPrompt(config,test);
  string user=test?"ping":input;
  double temp=Math.Max(0.0,Math.Min(1.5,Double.IsNaN(config.Temperature)?0.2:config.Temperature));
  string route="/chat/completions";
  string body=json.Serialize(new {model=config.Model,stream=false,temperature=temp,messages=new[]{
   new {role="system",content=system},
   new {role="user",content=user}
  }});
  if(config.Protocol==1){
   route="/messages";body=json.Serialize(new {model=config.Model,max_tokens=4096,system=system,messages=new[]{new {role="user",content=user}}});
  }else if(config.Protocol==2){
   route="/models/"+Uri.EscapeDataString(config.Model)+":generateContent";
   body=json.Serialize(new {system_instruction=new {parts=new[]{new {text=system}}},contents=new[]{new {parts=new[]{new {text=user}}}}});
  }
  int timeoutMs=Math.Max(5,Math.Min(180,config.RequestTimeoutSec<=0?60:config.RequestTimeoutSec))*1000;
  using(var linked=CancellationTokenSource.CreateLinkedTokenSource(ct)){
   linked.CancelAfter(timeoutMs);
   using(var req=new HttpRequestMessage(HttpMethod.Post,config.Url.TrimEnd('/')+route)){
    if(config.Secret!=""){
     var key=Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(config.Secret),Encoding.UTF8.GetBytes(config.Url),DataProtectionScope.CurrentUser));
     if(config.Protocol==1){req.Headers.Add("x-api-key",key);req.Headers.Add("anthropic-version","2023-06-01");}
     else if(config.Protocol==2)req.Headers.Add("x-goog-api-key",key);
     else req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
    }
    req.Content=new StringContent(body,Encoding.UTF8,"application/json");
    if(p.RequestLimit>0&&requests>=p.RequestLimit)throw new IOException("已达到本次运行请求上限，可在翻译设置中调整。");
    if(IsOfflineMode)throw new OperationCanceledException("已切换至离线模式，已拦截旧在线请求。");
    linked.Token.ThrowIfCancellationRequested();
    Interlocked.Increment(ref requests);UpdateUsage();
    using(var response=await client.SendAsync(req,linked.Token)){
     int code=(int)response.StatusCode;
     if(!test&&(code==429||code>=500)&&!String.IsNullOrEmpty(config.BackupModel)&&config.BackupModel!=config.Model){
      var backup=new Profile{Secret=config.Secret,Model=config.BackupModel,Protocol=config.Protocol,Prompt=config.Prompt,Url=config.Url,SourceLang=config.SourceLang,TargetLang=config.TargetLang,Temperature=config.Temperature,RequestTimeoutSec=config.RequestTimeoutSec,UseStream=config.UseStream};
      return await Request(backup,input,false,ct);
     }
     if(!response.IsSuccessStatusCode)throw new Exception("HTTP "+code+" · "+(code==401||code==403?"请检查密钥与权限":code==402?"账户余额不足":code==429?"请求过多或额度不足":"请检查地址、模型和服务状态"));
     string data=await response.Content.ReadAsStringAsync();
     try{
      string value=ParseJsonReply(json,data,config.Protocol);
      if(!String.IsNullOrWhiteSpace(value))return value;
     }catch(Exception){}
     throw new Exception("没有收到有效文本，请检查所选协议及模型响应。");
    }
   }
  }
 }
 public class ResponsePart {public string text{get;set;}public string type{get;set;}public bool thought{get;set;}}
 public class Payload {public ResponsePart[] parts{get;set;}}
 public class Candidate {public Payload content{get;set;}}
 public class Usage {public int input_tokens{get;set;}public int output_tokens{get;set;}public int totalTokenCount{get;set;}public int total_tokens{get;set;}}
 public class Reply {public ResponsePart[] content{get;set;}public Candidate[] candidates{get;set;}public Usage usageMetadata{get;set;}public Usage usage{get;set;}public Choice[] choices{get;set;}}
 public class Choice {public Message message{get;set;}}
 public class Message {public string content{get;set;}}
 static bool Configure(){
  int limit,timeoutSec;double temp;
  if(!int.TryParse(Box("Limit").Text,out limit)||limit<0){Say("请求上限必须为非负整数。");return false;}
  if(!double.TryParse(Box("Temperature").Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out temp)||temp<0||temp>1.5){Say("采样温度须在 0.0 到 1.5 之间。");return false;}
  if(!int.TryParse(Box("TimeoutSec").Text,out timeoutSec)||timeoutSec<5||timeoutSec>180){Say("超时秒数须在 5 到 180 之间。");return false;}
  int oldLimit=p.RequestLimit,oldProto=p.Protocol,oldSrc=p.SourceLang,oldDst=p.TargetLang,oldCfg=p.LangConfigured,oldSub=p.OnlineMtSub,oldTo=p.RequestTimeoutSec,oldSep=p.DsSeparated;
  double oldTemp=p.Temperature;bool oldStream=p.UseStream;
  string oldUrl=p.Url,oldSecret=p.Secret,oldModel=p.Model,oldBackup=p.BackupModel,oldPrompt=p.Prompt;
  string oldDsUrl=p.DsUrl,oldDsModel=p.DsModel,oldDsBackup=p.DsBackupModel,oldDsSecret=p.DsSecret;
  string oldDlUrl=p.DeepLUrl,oldDlSecret=p.DeepLSecret,oldLbUrl=p.LibreUrl,oldLbSecret=p.LibreSecret;
  string url=Box("Url").Text.Trim().TrimEnd('/');
  var key=Get<PasswordBox>("Key");
  bool profileChanged=false,savedOk=false;
  string savedSecret="";
  int nextProto=SelectedProtocolId();
  int nextSrc=Lang.ClampSrc(Get<ComboBox>("SrcLang").SelectedIndex);
  int nextDst=Lang.ClampDst(Get<ComboBox>("DstLang").SelectedIndex);
  int nextSub=Math.Max(0,Math.Min(OnlineMt.SubEngines.Length-1,Get<ComboBox>("OnlineMtSub").SelectedIndex));
  bool nextStream=Get<CheckBox>("UseStream").IsChecked==true;
  string nextModel=Box("Model").Text.Trim(),nextBackup=Box("Backup").Text.Trim(),nextPrompt=Box("Prompt").Text;
  string slotUrl,slotModel,slotBackup,slotSecret;
  ReadActiveSlot(p,nextProto,out slotUrl,out slotModel,out slotBackup,out slotSecret);
  bool writesSlot=IsLlmProtocol(nextProto)||nextProto==7||nextProto==8||(nextProto==9&&OnlineMt.SubEngineId(nextSub)=="libre");
  try{
   string secret=slotSecret;
   if(writesSlot){
    if(nextProto==10&&url=="")url="https://api.deepseek.com";
    if(nextProto==10&&nextModel=="")nextModel="deepseek-flash";
    if(nextProto==8&&url=="")url="http://127.0.0.1:5000";
    string entered=key.Password.Trim();
    bool clearChecked=Get<CheckBox>("ClearKey").IsChecked==true;
    if(entered.Length>0)secret=Protect(entered,url);
    else if(clearChecked)secret="";
    else if(url==slotUrl)secret=slotSecret;
    else if(!String.IsNullOrEmpty(slotSecret)){
     var ka=MessageBox.Show(w,"服务地址已从：\n"+RedactForLog(slotUrl)+"\n变更为：\n"+RedactForLog(url)+"\n\n为防密钥发往错误主机，请选择如何处理当前通道已保存的密钥：\n- 点击「是」：将旧密钥迁移加密至新地址\n- 点击「否」：清除旧密钥\n- 点击「取消」：中止保存","服务地址变更 · 密钥确认",MessageBoxButton.YesNoCancel,MessageBoxImage.Warning);
     if(ka==MessageBoxResult.Cancel)return false;
     if(ka==MessageBoxResult.Yes){
      string rawOld=Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(slotSecret),Encoding.UTF8.GetBytes(slotUrl??""),DataProtectionScope.CurrentUser));
      secret=Protect(rawOld,url);
     }else secret="";
    }else secret="";
    WriteActiveSlot(p,nextProto,url,nextModel,nextBackup,secret);
   }
   bool slotChanged=writesSlot&&(url!=slotUrl||nextModel!=slotModel||nextBackup!=slotBackup||secret!=slotSecret);
   profileChanged=oldProto!=nextProto||slotChanged||oldPrompt!=nextPrompt||
    oldSrc!=nextSrc||oldDst!=nextDst||oldSub!=nextSub||Math.Abs(oldTemp-temp)>0.001||oldTo!=timeoutSec||oldStream!=nextStream;
   p.RequestLimit=limit;p.Protocol=nextProto;p.Prompt=nextPrompt;p.DsSeparated=1;
   p.SourceLang=nextSrc;p.TargetLang=nextDst;p.LangConfigured=1;p.OnlineMtSub=nextSub;
   p.Temperature=temp;p.RequestTimeoutSec=timeoutSec;p.UseStream=nextStream;
   if(!Save()){
    p.RequestLimit=oldLimit;p.Protocol=oldProto;p.Url=oldUrl;p.Secret=oldSecret;p.Model=oldModel;p.BackupModel=oldBackup;p.Prompt=oldPrompt;
    p.DsUrl=oldDsUrl;p.DsModel=oldDsModel;p.DsBackupModel=oldDsBackup;p.DsSecret=oldDsSecret;
    p.DeepLUrl=oldDlUrl;p.DeepLSecret=oldDlSecret;p.LibreUrl=oldLbUrl;p.LibreSecret=oldLbSecret;p.DsSeparated=oldSep;
    p.SourceLang=oldSrc;p.TargetLang=oldDst;p.LangConfigured=oldCfg;p.OnlineMtSub=oldSub;p.Temperature=oldTemp;p.RequestTimeoutSec=oldTo;p.UseStream=oldStream;
    UpdateModelBadge();return false;
   }
   savedOk=true;savedSecret=secret;
  }catch(Exception){
   p.RequestLimit=oldLimit;p.Protocol=oldProto;p.Url=oldUrl;p.Secret=oldSecret;p.Model=oldModel;p.BackupModel=oldBackup;p.Prompt=oldPrompt;
   p.DsUrl=oldDsUrl;p.DsModel=oldDsModel;p.DsBackupModel=oldDsBackup;p.DsSecret=oldDsSecret;
   p.DeepLUrl=oldDlUrl;p.DeepLSecret=oldDlSecret;p.LibreUrl=oldLbUrl;p.LibreSecret=oldLbSecret;p.DsSeparated=oldSep;
   p.SourceLang=oldSrc;p.TargetLang=oldDst;p.LangConfigured=oldCfg;p.OnlineMtSub=oldSub;p.Temperature=oldTemp;p.RequestTimeoutSec=oldTo;p.UseStream=oldStream;
   UpdateModelBadge();Say("密钥保存失败，请检查 Windows 用户环境。");return false;
  }
  if(savedOk){
   if(profileChanged)Box("Output").Clear();
   bool hotSwitched=false;
   if(profileChanged&&(IsListening||liveProfile!=null)){
    hotSwitched=IsListening;
    HotSwitchLiveProfile();
   }else{
    if(!IsOfflineProtocol(p.Protocol)&&IsOfflineProtocol(oldProto))Offline.ReleaseIdle();
    if(p.Protocol!=9&&oldProto==9)OnlineMt.ReleaseIdle();
   }
   RefreshEngineStatus();
   suppressDirtyEvents=true;
   try{LoadActiveSlotToUi(p.Protocol);}finally{suppressDirtyEvents=false;}
   ClearSettingsDirty();
   SyncQuickSelectors();
   UpdateModelBadge();UpdateContextBar();
   key.Clear();Get<CheckBox>("ClearKey").IsChecked=false;
   string keyHint=IsOfflineProtocol(p.Protocol)?"离线模式无需密钥":
    (p.Protocol==5||p.Protocol==6||(p.Protocol==9&&OnlineMt.SubEngineId(p.OnlineMtSub)!="libre"))?"免密钥直连引擎":
    (savedSecret==""?"未配置密钥":"密钥由 Windows 当前用户保护（独立槽位）");
   Say((hotSwitched?"已热切监听配置（未断开 HOOK）· ":"")+"已保存 · "+ProtocolShortLabel(p.Protocol)+" · "+keyHint);
   return true;
  }
  return false;
 }
 static async Task Translate(bool test,bool manual){
  if(busy){Say("批量翻译进行中，请先暂停再进行单句翻译或测试。");return;}
  var input=Box("Input");var output=Box("Output");
  var panel=Get<Panel>(test?"Config":"Translator");
  var pb=w.FindName("ProofBatch") as Button;
  var prf=w.FindName("ProofRetryFailed") as Button;
  bool prevPrfEnabled=prf!=null&&prf.IsEnabled;
  try{
   if(test&&!Configure())return;
   if(!test&&String.IsNullOrWhiteSpace(input.Text))throw new Exception("请输入原文。");
   var config=p.TranslationProfile(p.Prompt);
   if(manual){
    if(String.IsNullOrWhiteSpace(output.Text))throw new Exception("译文不能为空。");
    if(lastTranslatedInput!=null&&input.Text!=lastTranslatedInput&&MessageBox.Show(w,"原文自上次翻译后已变动，仍将右侧译文写入当前原文对应的本地缓存吗？","确认缓存原文",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
    Memory.Access(Database,config,input.Text,output.Text);lastTranslatedInput=input.Text;var qdh=w.FindName("QuickDirtyHint") as TextBlock;if(qdh!=null)qdh.Visibility=Visibility.Collapsed;Say("已保存校对结果，下次优先使用。");return;
   }
   if(!test){
    string cached=Memory.Access(Database,config,input.Text,null);
    if(cached!=null){output.Text=cached;lastTranslatedInput=input.Text;var qdh=w.FindName("QuickDirtyHint") as TextBlock;if(qdh!=null)qdh.Visibility=Visibility.Collapsed;Say("已读取本地译文，未发送请求。");return;}
   }
   panel.IsEnabled=false;
   if(pb!=null)pb.IsEnabled=false;
   if(prf!=null)prf.IsEnabled=false;
   foreach(string item in nav)Btn(item).IsEnabled=false;
   Say(test?"正在测试连接…":"正在翻译…");
   var sw=System.Diagnostics.Stopwatch.StartNew();
   string value=await Request(config,input.Text,test);
   sw.Stop();
   if(test){Say("连接成功（"+sw.ElapsedMilliseconds+" ms）· "+value);return;}
   output.Text=value;lastTranslatedInput=input.Text;var qdh2=w.FindName("QuickDirtyHint") as TextBlock;if(qdh2!=null)qdh2.Visibility=Visibility.Collapsed;Memory.Access(Database,config,input.Text,value);Say("翻译完成（"+sw.ElapsedMilliseconds+" ms），已存入 SQLite。");
  }catch(TaskCanceledException){Say("请求超时，请检查网络或调大超时秒数。");}
  catch(HttpRequestException e){Say("无法连接服务："+(e.InnerException!=null?e.InnerException.Message:e.Message));}
  catch(FormatException){Say("请求格式错误，请检查 API 密钥。");}
  catch(Exception e){Say(e.Message);}
  finally{
   panel.IsEnabled=true;
   if(!busy){
    if(pb!=null)pb.IsEnabled=true;
    if(prf!=null)prf.IsEnabled=prevPrfEnabled;
    foreach(string item in nav)Btn(item).IsEnabled=true;
   }
  }
 }
}
