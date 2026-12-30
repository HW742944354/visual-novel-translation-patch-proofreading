using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.VisualBasic.FileIO;
using Obj=System.Collections.Generic.Dictionary<string,object>;

public class Segment {
 public string Target {get;set;}
 public bool Locked {get;set;}
 public List<string> History=new List<string>();
 public string Location {get;set;}
 public string Role {get;set;}
 public string Text {get;set;}
}

public class Extraction {
 public string Terms="",Id=Guid.NewGuid().ToString("N");
 public string Engine="通用文件";
 public List<Segment> Rows=new List<Segment>();
 public List<string> Errors=new List<string>();
 public Dictionary<string,string> FileEncodings=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 public int FilesScanned,RawCandidates,FilteredCandidates;
 static readonly Encoding Utf=new UTF8Encoding(false,true);
 static Encoding StrictLegacy(string label){
  if(label=="cp932")return Encoding.GetEncoding(932,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback);
  if(label=="gbk")return Encoding.GetEncoding(936,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback);
  throw new IOException("不支持的传统编码："+label);
 }
 public static string DecodeText(byte[] raw,string legacy,out string encodingLabel){
  if(raw.Length>=4&&((raw[0]==0xFF&&raw[1]==0xFE&&raw[2]==0x00&&raw[3]==0x00)||(raw[0]==0x00&&raw[1]==0x00&&raw[2]==0xFE&&raw[3]==0xFF)))
   throw new IOException("不支持 UTF-32 脚本");
  if(raw.Length>=2&&raw[0]==0xFF&&raw[1]==0xFE){
   encodingLabel="utf-16-le-bom";
   return new UnicodeEncoding(false,false,true).GetString(raw,2,raw.Length-2);
  }
  if(raw.Length>=2&&raw[0]==0xFE&&raw[1]==0xFF){
   encodingLabel="utf-16-be-bom";
   return new UnicodeEncoding(true,false,true).GetString(raw,2,raw.Length-2);
  }
  if(raw.Length>=3&&raw[0]==0xEF&&raw[1]==0xBB&&raw[2]==0xBF){
   encodingLabel="utf-8-bom";
   return Utf.GetString(raw,3,raw.Length-3);
  }
  try{
   encodingLabel="utf-8";
   return Utf.GetString(raw);
  }catch(DecoderFallbackException){
   if(legacy!="cp932"&&legacy!="gbk")throw new IOException("编码不明确，请先选择传统编码（cp932 或 gbk）");
   var enc=StrictLegacy(legacy);
   string text=enc.GetString(raw);
   byte[] check=enc.GetBytes(text);
   bool same=check.Length==raw.Length;
   for(int i=0;same&&i<raw.Length;i++)if(check[i]!=raw[i])same=false;
   if(!same)throw new IOException("传统编码 "+legacy+" 无法无损往返");
   encodingLabel=legacy;
   return text;
  }
 }
 public static byte[] EncodeText(string text,string encodingLabel){
  if(String.IsNullOrEmpty(encodingLabel)||encodingLabel=="utf-8")return Utf.GetBytes(text);
  if(encodingLabel=="utf-8-bom"){
   var body=Utf.GetBytes(text);var outBytes=new byte[body.Length+3];
   outBytes[0]=0xEF;outBytes[1]=0xBB;outBytes[2]=0xBF;Buffer.BlockCopy(body,0,outBytes,3,body.Length);return outBytes;
  }
  if(encodingLabel=="utf-16-le-bom"){
   var body=new UnicodeEncoding(false,false,true).GetBytes(text);var outBytes=new byte[body.Length+2];
   outBytes[0]=0xFF;outBytes[1]=0xFE;Buffer.BlockCopy(body,0,outBytes,2,body.Length);return outBytes;
  }
  if(encodingLabel=="utf-16-be-bom"){
   var body=new UnicodeEncoding(true,false,true).GetBytes(text);var outBytes=new byte[body.Length+2];
   outBytes[0]=0xFE;outBytes[1]=0xFF;Buffer.BlockCopy(body,0,outBytes,2,body.Length);return outBytes;
  }
  return StrictLegacy(encodingLabel).GetBytes(text);
 }
 public static string[] SplitKagParts(string raw){return Regex.Split(raw,@"(\[[^\[\]]*\])");}
 public static bool LooksLikeSakuText(string text){
  int marks=0,cmds=0;
  foreach(string raw in SplitLines(text)){
   string s=raw.Trim();
   if(s.Length>=2&&s.StartsWith("【")&&s.EndsWith("】"))marks++;
   else if(s.Length>0&&s[0]=='@')cmds++;
  }
  return marks>=2&&cmds>=2;
 }
  static bool HasSakuLanguage(string text){
   string plain=Regex.Replace(text,@"\[[^\[\]]*\]","");
   if(Regex.IsMatch(plain,@"[\p{L}\u3040-\u30ff\u4e00-\u9fff\uac00-\ud7af]"))return true;
   // 只有标点的短句（「……？」「…………」等）也是真实对白或旁白，不能按“无语言字符”过滤。
   string t=plain.Trim();
   return t.Length>=2&&(t[0]=='「'||t[0]=='『'||t[0]=='…'||t[0]=='‥'||t[0]=='（'||t[0]=='(');
  }
 void ReadSakuText(string name,string text){
  var arr=SplitLines(text);
  string speaker="";
  int i=0;
  while(i<arr.Length){
   string cur=arr[i],s=cur.Trim();
   if(s.Length==0){speaker="";i++;continue;}
   if(s[0]=='@'||s[0]=='*'||s[0]==';'){if(s[0]=='*')speaker="";i++;continue;}
   if(s.Length>=2&&s.StartsWith("【")&&s.EndsWith("】")){speaker=s.Substring(1,s.Length-2).Trim();i++;continue;}
   int start=i,j=i;
   var sb=new StringBuilder();
   for(;j<arr.Length;j++){
    string l=arr[j],t=l.Trim();
    if(t.Length==0||t[0]=='@'||t[0]=='*'||t[0]==';')break;
    if(t.Length>=2&&t.StartsWith("【")&&t.EndsWith("】"))break;
    if(sb.Length>0)sb.Append('\n');
    sb.Append(l);
   }
   string block=sb.ToString();
   int end=j;
   i=j;
   RawCandidates++;
   if(!HasSakuLanguage(block)){FilteredCandidates++;speaker="";continue;}
   string plain=Regex.Replace(block,@"\[[^\[\]]*\]","").Trim();
   string role=ScriptDiscovery.ClassifyKagRole(speaker==""?"旁白":speaker,"",false,plain);
   Add(name+":"+(start+1)+"-"+end,role,block);
   speaker="";
  }
 }
 public static bool IsKagDialogueCandidate(string seg){
  if(String.IsNullOrWhiteSpace(seg))return false;
  string s=seg.Trim();
  if(s.IndexOfAny(new[]{'[',']'})>=0)return false;
  if(s.StartsWith("//"))return false;
  if(Regex.IsMatch(s,@"^https?://\S+$",RegexOptions.IgnoreCase))return false;
  if(Regex.IsMatch(s,@"^(?:\./|\.\./)?[\w/\\-]+\.(?:png|jpg|jpeg|bmp|tlg|ogg|wav|mp3|mpg|wmv|ks|tjs|csv|txt|ttf|otf)$",RegexOptions.IgnoreCase))return false;
  if(Regex.IsMatch(s,@"^[a-zA-Z_][\w.]*\s*=\s*.+"))return false;
  if(Regex.IsMatch(s,@"\b(?:var|function|return|if|else|for|while|tf\.|f\.|sf\.|kag\.|mp\.)")&&Regex.IsMatch(s,@"[{}=;]"))return false;
  // Keep any line containing real linguistic letters/CJK/kana/hangul; drop pure punctuation, quotes, ellipses, and numbers.
  return Regex.IsMatch(s,@"[\p{L}\u3040-\u30ff\u4e00-\u9fff\uac00-\ud7af]");
 }
 public static string[] SplitLines(string text){return Regex.Split(text,@"\r\n|\r|\n");}
 public static readonly Regex Speech=new Regex(@"^\s*(?:(?<who>[a-zA-Z_]\w*(?:\s+[\w.-]+)*|""(?:\\.|[^""\\])*"")\s+)?(?<q>[""'])(?<line>(?:\\.|(?!\k<q>)[^\\])*)\k<q>\s*(?<choice>(?:if\s+[^:]+)?:)?\s*(?:#.*)?$",RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
 static object Field(Obj o,string key){object v;return o!=null&&o.TryGetValue(key,out v)?v:null;}
 void Add(string id,string role,string text){
  if(String.IsNullOrWhiteSpace(text))return;
  Rows.Add(new Segment{Location=id,Role=role,Text=text});
 }
 void Walk(object item,string id,bool rpg){
  var obj=item as Obj;
  if(obj!=null){
   foreach(var pair in obj)Walk(pair.Value,id+"/"+pair.Key.Replace("~","~0").Replace("/","~1"),rpg);
   return;
  }
  var list=item as object[];
  if(list==null){if(!rpg||Regex.IsMatch(id,@"(?:Actors|Classes|Skills|Items|Weapons|Armors|Enemies|States)\.json#/\d+/(name|nickname|description|profile|message[1-4])$",RegexOptions.IgnoreCase))Add(id,"文本",item as string);return;}
  string speaker="对白";
  for(int i=0;i<list.Length;i++){
   string pos=id+"/"+i;
   var cmd=list[i] as Obj;
   var args=Field(cmd,"parameters") as object[];
   if(!rpg||args==null||Field(cmd,"code")==null){Walk(list[i],pos,rpg);continue;}
   string code=Field(cmd,"code").ToString();
   if(code=="101")speaker=args.Length>4&&!String.IsNullOrWhiteSpace(args[4] as string)?(string)args[4]:"对白";
   if(args.Length==0)continue;
   if(code=="401"||code=="405")Add(pos+"/parameters/0",code=="405"?"滚动文本":speaker,args[0] as string);
   if(code=="102"&&args[0] is object[]){
    var choices=(object[])args[0];
    for(int j=0;j<choices.Length;j++)Add(pos+"/parameters/0/"+j,"选项",choices[j] as string);
   }
  }
 }
 public void Read(string path,string name,bool rpg){Read(path,name,rpg,null);}
 public void Read(string path,string name,bool rpg,string legacy){
  int before=Rows.Count;
  FilesScanned++;
  try{
   if(new FileInfo(path).Length>32*1024*1024)throw new IOException("超过单文件 32 MB 限制");
   string ext=Path.GetExtension(path).ToLowerInvariant();
   if(ext==".json"){
    var json=new JavaScriptSerializer{MaxJsonLength=Int32.MaxValue};
    string enc;string text=DecodeText(File.ReadAllBytes(path),legacy,out enc);
    FileEncodings[name]=enc;
    Walk(json.DeserializeObject(text),name+"#",rpg);
   }else if(ext==".csv"){
    string enc;string text=DecodeText(File.ReadAllBytes(path),legacy,out enc);
    FileEncodings[name]=enc;
    using(var sr=new StringReader(text))
    using(var csv=new TextFieldParser(sr)){
     csv.SetDelimiters(",");csv.TrimWhiteSpace=false;
     int row=0;
     while(!csv.EndOfData){
      var cells=csv.ReadFields();row++;
      for(int c=0;c<cells.Length;c++)Add(name+" R"+row+"C"+(c+1),"单元格",cells[c]);
     }
    }
   }else if(ext==".ks"){
    string enc;string text=DecodeText(File.ReadAllBytes(path),legacy,out enc);
    FileEncodings[name]=enc;
    string speaker="旁白";int n=0;int scriptDepth=0;
    foreach(var raw in SplitLines(text)){
     n++;var line=raw.Trim();
     if(line==""||";*".IndexOf(line[0])>=0)continue;
     int openCount=Regex.Matches(line,@"(^@|\[)(iscript|html|macro)\b",RegexOptions.IgnoreCase).Count;
     int closeCount=Regex.Matches(line,@"(^@|\[)(endscript|endhtml|endmacro)\b",RegexOptions.IgnoreCase).Count;
     if(openCount>0||closeCount>0){
      scriptDepth=Math.Max(0,scriptDepth+openCount-closeCount);
      continue;
     }
     if(scriptDepth>0||line[0]=='@')continue;
     if(line.StartsWith("#")){string sp=line.Substring(1).Split(':')[0].Trim();speaker=sp==""?"旁白":sp;continue;}
     var parts=SplitKagParts(raw);
     bool inChoice=false;
     for(int i=0;i<parts.Length;i++){
      if(i%2==1){
       string tag=parts[i].Trim();
       if(Regex.IsMatch(tag,@"^\[(?:link|glink|select)\b",RegexOptions.IgnoreCase))inChoice=true;
       else if(Regex.IsMatch(tag,@"^\[(?:endlink|endselect)\b",RegexOptions.IgnoreCase))inChoice=false;
       continue;
      }
      if(parts[i].IndexOfAny(new[]{'[',']'})>=0)continue;
      string trimmed=parts[i].Trim();
      if(trimmed.Length==0)continue;
      RawCandidates++;
      if(!IsKagDialogueCandidate(trimmed)){FilteredCandidates++;continue;}
      string prevTag=i>0?parts[i-1]:"";
      Add(name+":"+n+"."+i,ScriptDiscovery.ClassifyKagRole(speaker,prevTag,inChoice,trimmed),trimmed);
     }
    }
   }else if(ext==".txt"||ext==".rpy"){
    string enc;string text=DecodeText(File.ReadAllBytes(path),legacy,out enc);
    FileEncodings[name]=enc;
    if(ext==".txt"&&LooksLikeSakuText(text)){ReadSakuText(name,text);return;}
    int n=0;
    foreach(string line in SplitLines(text)){
     string id=name+":"+(++n);
     if(ext==".txt"){Add(id,"文本",line);continue;}
     var m=Speech.Match(line);
     if(!m.Success)continue;
     string who=m.Groups["who"].Value.Trim('"');
     if(Regex.IsMatch(who,@"^(?:image|define|default|play|queue|voice|scene|show|hide|old|new|text|textbutton|add|style|label|jump|call|return|screen|transform|button|window|python|sound|music|if|elif|key)(?:\s|$)"))continue;
     string lineText=m.Groups["line"].Value;
     string role=m.Groups["choice"].Success?"选项":who!=""?who:ScriptDiscovery.IsThoughtWrapped(lineText)?"心声":"旁白";
     Add(id,role,lineText);
    }
   }else throw new IOException("格式不支持");
  }catch(Exception e){Rows.RemoveRange(before,Rows.Count-before);Errors.Add(name+" · "+e.Message);}
 }
 static string PickLegacy(string name,string legacy,Dictionary<string,string> overrides){
  string v;
  if(overrides!=null&&overrides.TryGetValue(name,out v)&&(v=="cp932"||v=="gbk"))return v;
  return legacy=="cp932"||legacy=="gbk"?legacy:null;
 }
 public static bool IsXp3(string root){
  return File.Exists(Path.Combine(root,"data.xp3"))&&(File.Exists(Path.Combine(root,"plugin","KAGParserEx.dll"))||File.Exists(Path.Combine(root,"patch.xp3")));
 }
 public static Extraction Scan(string root){return Scan(root,null,null);}
 public static Extraction Scan(string root,string legacy){return Scan(root,legacy,null);}
 public static Extraction Scan(string root,string legacy,Dictionary<string,string> overrides){
  var result=new Extraction{Engine="未识别"};
  string game=Path.Combine(root,"game");
  string catalog=Path.Combine(game,"vntranslate_lines.vnt");
  if(File.Exists(catalog)&&File.Exists(Path.Combine(game,"vntranslate_bridge.rpy"))){
   if(new FileInfo(catalog).Length>32*1024*1024)throw new IOException("接口对白超过 32 MB。");
   var entries=new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Deserialize<List<Segment>>(File.ReadAllText(catalog,Utf));
   result.Engine="Ren’Py 接口";
   foreach(var r in entries)result.Add(r.Location,r.Role,r.Text);
   return result;
  }
  foreach(string baseDir in new[]{Path.Combine(root,"www"),root}){
   string data=Path.Combine(baseDir,"data");
   bool mz=File.Exists(Path.Combine(baseDir,"js","rmmz_core.js"));
   bool mv=File.Exists(Path.Combine(baseDir,"js","rpg_core.js"));
   if(!mz&&!mv&&!File.Exists(Path.Combine(data,"System.json")))continue;
   result.Engine="RPG Maker "+(mz?"MZ":mv?"MV":"MV / MZ");
   if(!Directory.Exists(data)){result.Errors.Add("缺少 data 目录");return result;}
   foreach(string path in Directory.GetFiles(data,"*.json")){
    string name=Path.GetFileName(path);
    if(Regex.IsMatch(name,@"^(Map\d+|CommonEvents|Troops|Actors|Classes|Skills|Items|Weapons|Armors|Enemies|States)\.json$",RegexOptions.IgnoreCase))
     result.Read(path,path.Substring(root.Length+1),true);
   }
   return result;
  }
  if(File.Exists(Path.Combine(root,"UnityPlayer.dll")))result.Engine="Unity · 请手动导入本地化资源";
  foreach(var candidate in new[]{@"data\scenario",@"data\scn",@"scenario",@"data\script"}){
   string folder=Path.Combine(root,candidate);
   if(!Directory.Exists(folder))continue;
   var dirs=new Stack<string>();dirs.Push(folder);
   while(dirs.Count>0){
    var directory=dirs.Pop();
    if((File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0)continue;
    foreach(var child in Directory.GetDirectories(directory))dirs.Push(child);
    foreach(var ks in Directory.GetFiles(directory,"*.ks")){
     string rel=ks.Substring(root.Length+1);
     result.Engine="TyranoScript / KAG";result.Read(ks,rel,false,PickLegacy(rel,legacy,overrides));
    }
    foreach(var txt in Directory.GetFiles(directory,"*.txt")){
     string rel=txt.Substring(root.Length+1);
     string lx=PickLegacy(rel,legacy,overrides);
     bool looks=false;
     try{string un;string head=DecodeText(File.ReadAllBytes(txt),lx,out un);looks=LooksLikeSakuText(head);}catch{}
     if(!looks)continue;
     result.Engine="TyranoScript / KAG";result.Read(txt,rel,false,lx);
    }
   }
   }
  if(result.Rows.Count>0)return result;
  if(Directory.Exists(game)){
   var pending=new Stack<string>();pending.Push(game);
   while(pending.Count>0){
    string dir=pending.Pop();
    if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;
    foreach(string child in Directory.GetDirectories(dir))
     if(!Regex.IsMatch(Path.GetFileName(child),"^(tl|cache|saves)$",RegexOptions.IgnoreCase))pending.Push(child);
    foreach(string path in Directory.GetFiles(dir)){
     string ext=Path.GetExtension(path).ToLowerInvariant();
     if(ext==".rpy"||ext==".rpyc"||ext==".rpa")result.Engine="Ren'Py";
     if(ext==".rpy"&&Path.GetFileName(path)!="vntranslate_bridge.rpy"){
      string rel=path.Substring(root.Length+1);
      result.Read(path,rel,false,PickLegacy(rel,legacy,overrides));
     }
    }
   }
  }
  if(result.Rows.Count==0&&IsXp3(root))result.Engine="吉里吉里 / KAG · XP3 封包";
  if(result.Rows.Count==0&&(result.Engine=="未识别"||result.Engine.StartsWith("Unity")))return AdapterCatalog.Scan(root,AdapterCatalog.Folder)??result;
  return result;
 }
}
