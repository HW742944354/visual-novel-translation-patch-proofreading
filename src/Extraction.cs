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
 static readonly Encoding Utf=new UTF8Encoding(false,true);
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
 public void Read(string path,string name,bool rpg){
  int before=Rows.Count;
  try{
   if(new FileInfo(path).Length>32*1024*1024)throw new IOException("超过单文件 32 MB 限制");
   string ext=Path.GetExtension(path).ToLowerInvariant();
   if(ext==".json"){
    var json=new JavaScriptSerializer{MaxJsonLength=Int32.MaxValue};
    Walk(json.DeserializeObject(File.ReadAllText(path,Utf)),name+"#",rpg);
   }else if(ext==".csv"){
    using(var csv=new TextFieldParser(path,Utf,true)){
     csv.SetDelimiters(",");csv.TrimWhiteSpace=false;
     int row=0;
     while(!csv.EndOfData){
      var cells=csv.ReadFields();row++;
      for(int c=0;c<cells.Length;c++)Add(name+" R"+row+"C"+(c+1),"单元格",cells[c]);
     }
    }
   }else if(ext==".ks"){
    string speaker="旁白";int n=0;bool script=false;
    foreach(var raw in File.ReadLines(path,Utf)){
     n++;var line=raw.Trim();
     if(Regex.IsMatch(line,@"^(\[|@)(iscript|html|macro)\b"))script=true;
     if(Regex.IsMatch(line,@"^(\[|@)(endscript|endhtml|endmacro)\b")){script=false;continue;}
     if(script||line==""||";*@".IndexOf(line[0])>=0)continue;
     if(line.StartsWith("#")){speaker=line.Substring(1).Split(':')[0];continue;}
     if(Regex.IsMatch(raw,@"\[(?:iscript|macro|html)\b",RegexOptions.IgnoreCase))continue;
     var parts=Regex.Split(raw,@"(\[[^\[\]]*\])");
     for(int i=0;i<parts.Length;i+=2){
      if(parts[i].IndexOfAny(new[]{'[',']'})>=0)continue;
      Add(name+":"+n+"."+i,speaker,parts[i].Trim());
     }
    }
   }else if(ext==".txt"||ext==".rpy"){
    int n=0;
    foreach(string line in File.ReadLines(path,Utf)){
     string id=name+":"+(++n);
     if(ext==".txt"){Add(id,"文本",line);continue;}
     var m=Speech.Match(line);
     if(!m.Success)continue;
     string who=m.Groups["who"].Value.Trim('"');
     if(Regex.IsMatch(who,@"^(?:image|define|default|play|queue|voice|scene|show|hide|old|new|text|textbutton|add|style|label|jump|call|return|screen|transform|button|window|python|sound|music|if|elif|key)(?:\s|$)"))continue;
     Add(id,m.Groups["choice"].Success?"选项":who==""?"旁白":who,m.Groups["line"].Value);
    }
   }else throw new IOException("格式不支持");
  }catch(Exception e){Rows.RemoveRange(before,Rows.Count-before);Errors.Add(name+" · "+e.Message);}
 }
 public static bool IsXp3(string root){
  return File.Exists(Path.Combine(root,"data.xp3"))&&(File.Exists(Path.Combine(root,"plugin","KAGParserEx.dll"))||File.Exists(Path.Combine(root,"patch.xp3")));
 }
 public static Extraction Scan(string root){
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
     result.Engine="TyranoScript / KAG";result.Read(ks,ks.Substring(root.Length+1),false);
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
     if(ext==".rpy"&&Path.GetFileName(path)!="vntranslate_bridge.rpy")result.Read(path,path.Substring(root.Length+1),false);
    }
   }
  }
  if(result.Rows.Count==0&&IsXp3(root))result.Engine="吉里吉里 / KAG · XP3 封包";
  if(result.Rows.Count==0&&(result.Engine=="未识别"||result.Engine.StartsWith("Unity")))return AdapterCatalog.Scan(root,AdapterCatalog.Folder)??result;
  return result;
 }
}
