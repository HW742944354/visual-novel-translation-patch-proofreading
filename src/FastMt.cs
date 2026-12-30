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
  return rd["translatedText"].ToString().Trim();
 }
 static bool LooksJapanese(string s){
  foreach(char c in s){
   if((c>=0x3040&&c<=0x30FF)||(c>=0x4E00&&c<=0x9FFF))return true;
  }
  return false;
 }
 public static async Task<string> Translate(string text,int engine,CancellationToken ct){
  if(String.IsNullOrWhiteSpace(text))return "";
  App.EnsureTls();
  string sl=LooksJapanese(text)?"ja":"en";
  string q=Uri.EscapeDataString(text);
  // engine: 0 = Google gtx (preferred, auto-fallback to MyMemory), 1 = MyMemory
  if(App.IsOfflineMode)throw new OperationCanceledException("离线模式已禁用在线快译。");
  if(engine==0){
   try{
    string url="https://translate.googleapis.com/translate_a/single?client=gtx&sl="+sl+"&tl=zh-CN&dt=t&q="+q;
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
  string mmUrl="https://api.mymemory.translated.net/get?q="+q+"&langpair="+sl+"|zh-CN";
  using(var resp=await http.GetAsync(mmUrl,ct)){
   resp.EnsureSuccessStatusCode();
   string body=await resp.Content.ReadAsStringAsync();
   return ParseMyMemory(body);
  }
 }
}
