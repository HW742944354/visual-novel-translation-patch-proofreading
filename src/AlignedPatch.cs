using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

public class AlignedEntry {
 public int Order {get;set;}
 public string Location {get;set;}
 public string Text {get;set;}
 public string Role {get;set;}
 public string ExistingTarget {get;set;}
 public bool ExistingLocked {get;set;}
 public string OfflineCandidate {get;set;}
 public string OnlineCandidate {get;set;}
 public string OfflineError {get;set;}
 public string OnlineError {get;set;}
 public AlignedEntry(){
  Location="";Text="";Role="";ExistingTarget="";
  OfflineCandidate="";OnlineCandidate="";
  OfflineError="";OnlineError="";
 }
}

public class AlignedReview {
 public int Version {get;set;}
 public string ProjectName {get;set;}
 public string GameExe {get;set;}
 public List<AlignedEntry> Rows {get;set;}
 public AlignedReview(){
  Version=1;ProjectName="";GameExe="";
  Rows=new List<AlignedEntry>();
 }
}

// Reusable 1.9.1/1.8 subtitle helpers: alignment is keyed by capture order,
// original text and role. Candidate generation never edits project rows or
// marks a row as human-reviewed. Export delegates to existing SubtitleMap.
public static class AlignedPatch {
 public const int DefaultLimit=3;
 public const string ReviewSuffix=".candidates.json";

 static string FullPath(string path){
  if(String.IsNullOrWhiteSpace(path))throw new ArgumentException("必须提供工程路径。","path");
  return Path.GetFullPath(path);
 }

 static string ErrorText(Exception error){
  var inner=error.GetBaseException();
  string message=inner!=null?inner.Message:"";
  if(String.IsNullOrWhiteSpace(message))return error.GetType().Name;
  return message;
 }

 static AlignedReview SelectRows(Extraction project,int limit){
  if(project==null)throw new ArgumentNullException("project");
  if(limit<=0)throw new ArgumentOutOfRangeException("limit","最多条数必须大于 0。");
  var all=Align(project);
  var review=new AlignedReview();
  foreach(var entry in all){
   if(review.Rows.Count>=limit)break;
   // Locked rows are already human-reviewed; never retranslate or overwrite them.
   if(entry.ExistingLocked||String.IsNullOrWhiteSpace(entry.Text))continue;
   review.Rows.Add(entry);
  }
  return review;
 }

 public static List<AlignedEntry> Align(Extraction project){
  if(project==null)throw new ArgumentNullException("project");
  if(project.Rows==null)throw new IOException("记录格式无效。");
  var rows=new List<AlignedEntry>();
  for(int i=0;i<project.Rows.Count;i++){
   var row=project.Rows[i];
   if(row==null)throw new IOException("记录行无效："+(i+1));
   rows.Add(new AlignedEntry{
    Order=i+1,
    Location=row.Location??"",
    Text=row.Text??"",
    Role=row.Role??"",
    ExistingTarget=row.Target??"",
    ExistingLocked=row.Locked
   });
  }
  return rows;
 }

 public static string AlignmentKey(int order,string text,string role){
  return order.ToString(CultureInfo.InvariantCulture)+"\u001f"+(text??"")+"\u001f"+(role??"");
 }

 public static void VerifyAlignment(Extraction project,AlignedReview review){
  if(project==null)throw new ArgumentNullException("project");
  if(review==null)throw new ArgumentNullException("review");
  if(project.Rows==null)throw new IOException("记录格式无效。");
  if(review.Rows==null)throw new IOException("候选记录无效。");
  int last=0;
  var seen=new HashSet<string>(StringComparer.Ordinal);
  foreach(var entry in review.Rows){
   if(entry==null)throw new IOException("候选行无效。");
   if(entry.Order<=0||entry.Order>project.Rows.Count)throw new IOException("候选采集顺序越界："+entry.Order);
   if(entry.Order<=last)throw new IOException("候选采集顺序无效："+entry.Order);
   var row=project.Rows[entry.Order-1];
   if(row==null)throw new IOException("工程记录行无效："+entry.Order);
   if(!String.Equals(row.Location??"",entry.Location??"",StringComparison.Ordinal)||!String.Equals(row.Text??"",entry.Text??"",StringComparison.Ordinal)||
      !String.Equals(row.Role??"",entry.Role??"",StringComparison.Ordinal))
    throw new IOException("候选与工程原文或角色不一致："+entry.Order);
   if(!seen.Add(AlignmentKey(entry.Order,entry.Text,entry.Role)))
    throw new IOException("候选键重复："+entry.Order);
   last=entry.Order;
  }
 }

 public static AlignedReview Collect(Extraction project,int limit,Func<string,string> offline,Func<string,string> online){
  if(offline==null)throw new ArgumentNullException("offline");
  var review=SelectRows(project,limit);
  foreach(var entry in review.Rows){
   try{
    string value=offline(entry.Text);
    if(String.IsNullOrWhiteSpace(value))entry.OfflineError="离线翻译返回空文本";
    else entry.OfflineCandidate=value;
   }catch(Exception error){
    entry.OfflineError=ErrorText(error);
   }
   if(online!=null){
    try{
     string value=online(entry.Text);
     if(String.IsNullOrWhiteSpace(value))entry.OnlineError="在线翻译返回空文本";
     else entry.OnlineCandidate=value;
    }catch(Exception error){
     entry.OnlineError=ErrorText(error);
    }
   }
  }
  return review;
 }

 public static async Task<AlignedReview> CollectAsync(Extraction project,int limit,Func<string,Task<string>> offline,Func<string,Task<string>> online){
  if(offline==null)throw new ArgumentNullException("offline");
  var review=SelectRows(project,limit);
  foreach(var entry in review.Rows){
   try{
    string value=await offline(entry.Text).ConfigureAwait(false);
    if(String.IsNullOrWhiteSpace(value))entry.OfflineError="离线翻译返回空文本";
    else entry.OfflineCandidate=value;
   }catch(Exception error){
    entry.OfflineError=ErrorText(error);
   }
   if(online!=null){
    try{
     string value=await online(entry.Text).ConfigureAwait(false);
     if(String.IsNullOrWhiteSpace(value))entry.OnlineError="在线翻译返回空文本";
     else entry.OnlineCandidate=value;
    }catch(Exception error){
     entry.OnlineError=ErrorText(error);
    }
   }
  }
  return review;
 }

 public static Extraction LoadProject(string path){
  string full=FullPath(path);
  if(!File.Exists(full))throw new FileNotFoundException("找不到工程文件。",full);
  if(new FileInfo(full).Length>32*1024*1024)throw new IOException("工程文件超过 32 MB 限制。");
  string raw=File.ReadAllText(full,new UTF8Encoding(false,true));
  Extraction model=new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Deserialize<Extraction>(raw);
  if(model==null||model.Rows==null)throw new IOException("记录格式无效。");
  foreach(var row in model.Rows){
   if(row==null||row.History==null||row.Text==null||row.Location==null)
    throw new IOException("记录格式无效。");
  }
  return model;
 }

 public static string ReviewPath(string projectPath){
  return FullPath(projectPath)+ReviewSuffix;
 }

 static string Serialize(object value){
  return new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Serialize(value);
 }

 static void AtomicWrite(string path,string content){
  string dir=Path.GetDirectoryName(path);
  if(!String.IsNullOrEmpty(dir))Directory.CreateDirectory(dir);
  string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllText(tmp,content,new UTF8Encoding(false,true));
   if(File.Exists(path))File.Replace(tmp,path,null);
   else File.Move(tmp,path);
  }finally{
   if(File.Exists(tmp)){try{File.Delete(tmp);}catch{}}
  }
 }

 public static string SaveReview(string projectPath,AlignedReview review){
  if(review==null)throw new ArgumentNullException("review");
  string full=FullPath(projectPath);
  Extraction project=LoadProject(full);
  VerifyAlignment(project,review);
  if(review.Version<=0)review.Version=1;
  review.ProjectName=Path.GetFileName(full);
  string target=full+ReviewSuffix;
  AtomicWrite(target,Serialize(review));
  return target;
 }

 public static AlignedReview LoadReview(string projectPath){
  string full=FullPath(projectPath);
  string path=full+ReviewSuffix;
  if(!File.Exists(path))throw new FileNotFoundException("找不到候选审核文件。",path);
  string raw=File.ReadAllText(path,new UTF8Encoding(false,true));
  AlignedReview review=new JavaScriptSerializer{MaxJsonLength=int.MaxValue}.Deserialize<AlignedReview>(raw);
  if(review==null||review.Rows==null)throw new IOException("候选审核文件格式无效。");
  VerifyAlignment(LoadProject(full),review);
  return review;
 }

 public static Dictionary<string,string> ExportSubtitleMap(Extraction proofreadProject){
  return App.AlignedSubtitleMap(proofreadProject);
 }

 public static string ExportSubtitlePatch(Extraction proofreadProject){
  return Serialize(ExportSubtitleMap(proofreadProject));
 }

 public static int WriteSubtitlePatch(string outputPath,Extraction proofreadProject){
  if(String.IsNullOrWhiteSpace(outputPath))throw new ArgumentException("必须提供导出路径。","outputPath");
  var map=ExportSubtitleMap(proofreadProject);
  AtomicWrite(Path.GetFullPath(outputPath),Serialize(map));
  return map.Count;
 }
}

partial class App {
 internal static Dictionary<string,string> AlignedSubtitleMap(Extraction project){
  return SubtitleMap(project);
 }
}
