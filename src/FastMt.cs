using System;
using System.Collections;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

static class FastMt {
 static readonly HttpClient http=CreateClient();
 static HttpClient CreateClient(){
  var c=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(5)};
  c.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");
  return c;
 }
 public static string ParseGoogle(string jsonText){
  var json=new JavaScriptSerializer();
  var root=json.Deserialize<ArrayList>(jsonText);
  if(root==null||root.Count==0)return "";
  var segs=root[0] as ArrayList;
  if(segs==null)return "";
  var sb=new StringBuilder();
  foreach(var item in segs){
   var pair=item as ArrayList;
   if(pair!=null&&pair.Count>0&&pair[0]!=null)sb.Append(pair[0].ToString());
  }
  return sb.ToString().Trim();
 }
 public static string ParseMyMemory(string jsonText){
  var json=new JavaScriptSerializer();
  var root=json.Deserialize<Dictionary<string,object>>(jsonText);
  if(root==null||!root.ContainsKey("responseData"))return "";
  if(root.ContainsKey("responseStatus")&&root["responseStatus"]!=null){
   string st=root["responseStatus"].ToString().Trim();
   if(st!="200"&&st!="200.0")return "";
  }
  var rd=root["responseData"] as Dictionary<string,object>;
  if(rd==null||!rd.ContainsKey("translatedText")||rd["translatedText"]==null)return "";
  string decoded=System.Net.WebUtility.HtmlDecode(rd["translatedText"].ToString()).Trim();
  if(decoded.StartsWith("MYMEMORY WARNING",StringComparison.OrdinalIgnoreCase)||decoded.StartsWith("PLEASE SELECT TWO DISTINCT LANGUAGES",StringComparison.OrdinalIgnoreCase))return "";
  return decoded;
 }
 static async Task<string> FetchString(string url,CancellationToken ct){
  using(var resp=await http.GetAsync(url,ct)){
   resp.EnsureSuccessStatusCode();
   return await resp.Content.ReadAsStringAsync();
  }
 }
 static string ReadCache(string cachePath,string endpoint,string model,string text){
  if(String.IsNullOrEmpty(cachePath)||String.IsNullOrEmpty(text))return null;
  try{
   string val=Memory.AccessRaw(cachePath,endpoint,model,"fastmt",text,null);
   return String.IsNullOrWhiteSpace(val)?null:val;
  }catch{return null;}
 }
 static void WriteCache(string cachePath,string endpoint,string model,string text,string output){
  if(String.IsNullOrEmpty(cachePath)||String.IsNullOrEmpty(text)||String.IsNullOrWhiteSpace(output))return;
  try{Memory.AccessRaw(cachePath,endpoint,model,"fastmt",text,output);}catch{}
 }
 public static Task<string> Translate(string text,int engine,CancellationToken ct){
  return Translate(text,engine,0,0,ct);
 }
 public static Task<string> Translate(string text,int engine,int srcLang,int dstLang,CancellationToken ct){
  return TranslateWithCache(text,engine,srcLang,dstLang,App.FastMtCacheDb,FetchString,ct);
 }
 public static async Task<string> TranslateWithCache(string text,int engine,int srcLang,int dstLang,string cachePath,Func<string,CancellationToken,Task<string>> fetch,CancellationToken ct){
  if(String.IsNullOrWhiteSpace(text))return "";
  // engine: 0 = Google gtx (auto-fallback MyMemory), 1 = MyMemory, 2 = Local Argos offline
  if(engine==2){
   string route=Lang.ArgosRoute(srcLang,dstLang,text);
   return await Offline.RunRoute(route,text,ct);
  }
  if(fetch==null)fetch=FetchString;
  App.EnsureTls();
  string resolved=Lang.ResolveSrcCode(srcLang,text);
  string dstCode=Lang.DstCode(dstLang);
  if(resolved==dstCode)return text;
  if(App.IsOfflineMode)throw new OperationCanceledException("离线模式已禁用在线快译。");
  ct.ThrowIfCancellationRequested();
  string modelKey=(srcLang==0?"auto:":"")+resolved+"-"+dstCode;
  string primaryEp=engine==0?"mt://fast-google":"mt://fast-mymemory";
  string cached=ReadCache(cachePath,primaryEp,modelKey,text);
  if(cached!=null)return cached;
  string q=Uri.EscapeDataString(text);
  if(engine==0){
   try{
    string sl=srcLang==0?"auto":Lang.GoogleCode(resolved);
    string tl=Lang.GoogleCode(dstCode);
    string url="https://translate.googleapis.com/translate_a/single?client=gtx&sl="+Uri.EscapeDataString(sl)+"&tl="+Uri.EscapeDataString(tl)+"&dt=t&q="+q;
    string body=await fetch(url,ct);
    ct.ThrowIfCancellationRequested();
    string outText=ParseGoogle(body);
    if(!String.IsNullOrWhiteSpace(outText)){
     WriteCache(cachePath,"mt://fast-google",modelKey,text,outText);
     return outText;
    }
   }catch(OperationCanceledException){throw;}
   catch{}
  }
  if(App.IsOfflineMode)throw new OperationCanceledException("离线模式已禁用在线快译。");
  ct.ThrowIfCancellationRequested();
  string mmModelKey=resolved+"-"+dstCode;
  string mmCached=ReadCache(cachePath,"mt://fast-mymemory",mmModelKey,text);
  if(mmCached!=null)return mmCached;
  string mSl=Lang.MyMemoryCode(resolved);
  string mTl=Lang.MyMemoryCode(dstCode);
  string mmUrl="https://api.mymemory.translated.net/get?q="+q+"&langpair="+Uri.EscapeDataString(mSl+"|"+mTl);
  string mmBody=await fetch(mmUrl,ct);
  ct.ThrowIfCancellationRequested();
  string mmOut=ParseMyMemory(mmBody);
  if(!String.IsNullOrWhiteSpace(mmOut))WriteCache(cachePath,"mt://fast-mymemory",mmModelKey,text,mmOut);
  return mmOut;
 }
}
