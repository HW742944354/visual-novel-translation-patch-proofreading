using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

public class ResourceRule {
 public string Name {get;set;}
 public string Marker {get;set;}
 public string[] Files {get;set;}
}
public static class AdapterCatalog {
 public static string Folder {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VNTranslate","adapters");}}
 static string Resolve(string root,string name){
  if(String.IsNullOrWhiteSpace(name)||Path.IsPathRooted(name))throw new IOException("请使用相对路径");
  foreach(string piece in name.Split('/','\\')){
   if(piece.TrimEnd('.',' ')!=piece||piece.Length==0||piece.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
    throw new IOException("无效路径");
   root=Path.Combine(root,piece);
   if((Directory.Exists(root)||File.Exists(root))&&(File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)
    throw new IOException("规则禁止链接目录");
  }
  return root;
 }
 public static Extraction Scan(string root,string catalog){
  if(!Directory.Exists(catalog))return null;
  var result=new Extraction{Engine="未识别"};
  foreach(var file in Directory.GetFiles(catalog,"*.json").OrderBy(x=>x)){
   try{
    if(new FileInfo(file).Length>65536)throw new IOException("规则文件过大");
    var rule=new JavaScriptSerializer().Deserialize<ResourceRule>(File.ReadAllText(file));
    if(!File.Exists(Resolve(root,rule.Marker)))continue;
    if(rule.Files==null||rule.Files.Length==0||rule.Files.Length>200)throw new IOException("规则必须列出 1 至 200 个文件");
    foreach(var item in rule.Files.Distinct(StringComparer.OrdinalIgnoreCase)){
     if(!Regex.IsMatch(item,@"\.(txt|csv|json|ks|rpy)$",RegexOptions.IgnoreCase))throw new IOException("仅支持明文资源");
     result.Read(Resolve(root,item),item,false);
    }
    if(result.Rows.Count>0){result.Engine="扩展 · "+rule.Name;return result;}
   }catch(Exception e){result.Errors.Add(Path.GetFileName(file)+" · "+e.Message);}
  }
  return result.Errors.Count==0?null:result;
 }
}
