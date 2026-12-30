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
  var c=new HttpClient{Timeout=TimeSpan.FromSeconds(5)};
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
  var rd=root["responseData"] as Dictionary<string,object>;
  if(rd==null||!rd.ContainsKey("translatedText")||rd["translatedText"]==null)return "";
  return System.Net.WebUtility.HtmlDecode(rd["translatedText"].ToString()).Trim();
 }
 public static Task<string> Translate(string text,int engine,CancellationToken ct){
  return Translate(text,engine,0,0,ct);
 }
 public static async Task<string> Translate(string text,int engine,int srcLang,int dstLang,CancellationToken ct){
  if(String.IsNullOrWhiteSpace(text))return "";
  // engine: 0 = Google gtx (auto-fallback MyMemory), 1 = MyMemory, 2 = Local Argos offline
  if(engine==2){
   string route=Lang.ArgosRoute(srcLang,dstLang,text);
   return await Offline.RunRoute(route,text,ct);
  }
  App.EnsureTls();
  string resolved=Lang.ResolveSrcCode(srcLang,text);
  string dstCode=Lang.DstCode(dstLang);
  if(resolved==dstCode)return text;
  string q=Uri.EscapeDataString(text);
  if(App.IsOfflineMode)throw new OperationCanceledException("离线模式已禁用在线快译。");
  if(engine==0){
   try{
    string sl=srcLang==0?"auto":Lang.GoogleCode(resolved);
    string tl=Lang.GoogleCode(dstCode);
    string url="https://translate.googleapis.com/translate_a/single?client=gtx&sl="+Uri.EscapeDataString(sl)+"&tl="+Uri.EscapeDataString(tl)+"&dt=t&q="+q;
    using(var resp=await http.GetAsync(url,ct)){
     resp.EnsureSuccessStatusCode();
     string body=await resp.Content.ReadAsStringAsync();
     string outText=ParseGoogle(body);
     if(!String.IsNullOrWhiteSpace(outText))return outText;
    }
   }catch(OperationCanceledException){throw;}
   catch{}
  }
  if(App.IsOfflineMode)throw new OperationCanceledException("离线模式已禁用在线快译。");
  string mSl=Lang.MyMemoryCode(resolved);
  string mTl=Lang.MyMemoryCode(dstCode);
  string mmUrl="https://api.mymemory.translated.net/get?q="+q+"&langpair="+Uri.EscapeDataString(mSl+"|"+mTl);
  using(var resp=await http.GetAsync(mmUrl,ct)){
   resp.EnsureSuccessStatusCode();
   string body=await resp.Content.ReadAsStringAsync();
   return ParseMyMemory(body);
  }
 }
}
