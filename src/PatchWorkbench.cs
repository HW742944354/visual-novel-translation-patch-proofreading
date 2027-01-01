using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

public class WorkbenchMeta {
 public int Version {get;set;}
 public string ProjectId {get;set;}
 public string XpFolder {get;set;}
 public string[] SourceArchives {get;set;}
 public string BasePatch {get;set;}
 public string LegacyEncoding {get;set;}
 public string CreatedUtc {get;set;}
 public WorkbenchMeta(){Version=1;ProjectId="";XpFolder="";SourceArchives=new string[0];BasePatch="";LegacyEncoding="auto";CreatedUtc="";}
}

public class BackfillStats {
 public int Matched,HashMismatch,MissingLocation,SourceMismatch,Ambiguous,FilesChecked;
}

public class RebuildResult {
 public string OutputDir,PatchPath,Xp3Path,ReportPath,PatchSha256,Xp3Sha256;
 public int Files,Lines,VerifiedFiles,SkippedEmpty;
 public bool Flat;
}

public class BatchScope {
 public string Label {get;set;}
 public string Prefix {get;set;}
 public int Total {get;set;}
 public int Empty {get;set;}
 public override string ToString(){return Label??"";}
}

public class DraftSummary {
 public int Total,Filled,Empty,Locked,Failed,EstChars;
}

public static class PatchWorkbench {
 public const string MetaSuffix=".workbench.json";
 // 249 verified common Simplified-Chinese-only characters absent from JIS X 0208 (avoids false positives on JP kanji/names like 芷/縐).
 public static readonly string ScOnlyChars=
  "这们为说时过还进东车风马鱼鸟书长门间开关问电认记让请读谁调谢试该错钱钟银铁锅镜页顶颗飞饮饭馆"+
  "红经级线组练细终给绝统继维绿罗胶脸脑脏蓝药虽补衬观觉览订训议许设访证评识词译诗诚诞误诺课谅谈谋谓谨"+
  "你吗呢吧啊嗯啦哪别刚总张懂样桥欢毕汉测热爱现离种笔签糕紧纸织纯纳纷纽约纪纬纲纹么边达迁选远邻邮郑乡买"+
  "亏亲亿仅仓仪众优伙伟伤伦伪侧侦侨俩值倾债偷兰兴养兽冈冻净减凑凯击刘则创删剂剑剧劝办务动劲劳势勋华协单"+
  "卖卡卢卧卫厅历压厌厕厢发变叠叹吓吕吞启吵呃员鸣咖咕咱哆哎响哑哟哼唉啃啥啪啮啰啸喷喻嗓嗡呕嘀嘻嘿噩囊团园围图圆";
 static readonly HashSet<char> ScOnlySet=new HashSet<char>(ScOnlyChars);
 static readonly Regex KanaRx=new Regex(@"[\u3040-\u30ff]");
 static readonly Regex HanRx=new Regex(@"[\u4e00-\u9fff]");
 static readonly Regex LatinRx=new Regex(@"[A-Za-z]");

 static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=int.MaxValue};}
 public static string MetaPath(string projectPath){return Path.GetFullPath(projectPath)+MetaSuffix;}
 public static string DataRoot{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VNTranslate");}}

 static readonly Regex CsvLocRx=new Regex(@"\sR\d+C\d+$",RegexOptions.CultureInvariant);
 static string ExtractLocationFile(string loc){
  if(String.IsNullOrEmpty(loc))return "";
  int hash=loc.IndexOf("#/",StringComparison.Ordinal);
  if(hash>0)return loc.Substring(0,hash);
  var csvMatch=CsvLocRx.Match(loc);
  if(csvMatch.Success&&csvMatch.Index>0)return loc.Substring(0,csvMatch.Index);
  int colon=loc.LastIndexOf(':');
  if(colon>0&&(colon!=1||loc[0]!='\\'))return loc.Substring(0,colon);
  return loc;
 }
 public static bool InScope(Segment r,string prefix){
  if(r==null)return false;
  if(String.IsNullOrEmpty(prefix))return true;
  if(String.IsNullOrEmpty(r.Location))return false;
  if(prefix.EndsWith("\\",StringComparison.Ordinal)||prefix.EndsWith("/",StringComparison.Ordinal))
   return r.Location.StartsWith(prefix,StringComparison.OrdinalIgnoreCase);
  return String.Equals(ExtractLocationFile(r.Location),prefix,StringComparison.OrdinalIgnoreCase);
 }
 public static DraftSummary CountDraftSummary(Extraction project,string scopePrefix,Dictionary<string,string> failed){
  var ds=new DraftSummary();
  if(project==null||project.Rows==null)return ds;
  foreach(var r in project.Rows){
   if(!InScope(r,scopePrefix))continue;
   ds.Total++;
   if(r.Locked)ds.Locked++;
   if(!String.IsNullOrWhiteSpace(r.Target))ds.Filled++;
   else if(!r.Locked){
    ds.Empty++;
    if(r.Text!=null)ds.EstChars+=r.Text.Length;
   }
   if(failed!=null&&!r.Locked&&String.IsNullOrWhiteSpace(r.Target)&&r.Location!=null&&failed.ContainsKey(r.Location))ds.Failed++;
  }
  return ds;
 }
 public static List<BatchScope> CollectScopes(Extraction project,Dictionary<string,string> failed){
  var all=CountDraftSummary(project,"",failed);
  var scopes=new List<BatchScope>{
   new BatchScope{
    Prefix="",Total=all.Total,Empty=all.Empty,
    Label="全部章节 ("+all.Total+" · 待译 "+all.Empty+")"
   }
  };
  if(project==null||project.Rows==null||project.Rows.Count==0)return scopes;
  var files=new SortedDictionary<string,int[]>(StringComparer.OrdinalIgnoreCase);
  var dirs=new SortedDictionary<string,int[]>(StringComparer.OrdinalIgnoreCase);
  foreach(var r in project.Rows){
   if(r==null||String.IsNullOrEmpty(r.Location))continue;
   string f=ExtractLocationFile(r.Location);
   if(String.IsNullOrEmpty(f))continue;
   bool isEmpty=!r.Locked&&String.IsNullOrWhiteSpace(r.Target);
   int[] fc;if(!files.TryGetValue(f,out fc)){fc=new int[2];files[f]=fc;}
   fc[0]++;if(isEmpty)fc[1]++;
   int slash=Math.Max(f.LastIndexOf('\\'),f.LastIndexOf('/'));
   while(slash>0){
    string d=f.Substring(0,slash+1);
    int[] dc;if(!dirs.TryGetValue(d,out dc)){dc=new int[2];dirs[d]=dc;}
    dc[0]++;if(isEmpty)dc[1]++;
    int prevSlash=slash-1;
    slash=Math.Max(f.LastIndexOf('\\',prevSlash),f.LastIndexOf('/',prevSlash));
   }
  }
  if(dirs.Count>1){
   int dn=0;
   foreach(var kv in dirs){
    if(++dn>500)break;
    scopes.Add(new BatchScope{Prefix=kv.Key,Total=kv.Value[0],Empty=kv.Value[1],Label="[目录] "+kv.Key+" ("+kv.Value[0]+" · 待译 "+kv.Value[1]+")"});
   }
   if(dirs.Count>500)scopes.Add(new BatchScope{Prefix="__TRUNCATED__",Total=all.Total,Empty=all.Empty,Label="（目录超过 500，已省略 "+(dirs.Count-500)+" 项）"});
  }
  if(files.Count>1){
   int fn=0;
   foreach(var kv in files){
    if(++fn>2000)break;
    string shortName=kv.Key.Length>28?Path.GetFileName(kv.Key):kv.Key;
    scopes.Add(new BatchScope{Prefix=kv.Key,Total=kv.Value[0],Empty=kv.Value[1],Label=shortName+" ("+kv.Value[0]+" · 待译 "+kv.Value[1]+")"});
   }
   if(files.Count>2000)scopes.Add(new BatchScope{Prefix="__TRUNCATED__",Total=all.Total,Empty=all.Empty,Label="（文件超过 2000，已省略 "+(files.Count-2000)+" 项）"});
  }
  return scopes;
 }

 public static bool ContainsScOnly(string s){
  if(String.IsNullOrEmpty(s))return false;
  foreach(char c in s)if(ScOnlySet.Contains(c))return true;
  return false;
 }
 public static bool IsHanOnly(string s){
  if(String.IsNullOrWhiteSpace(s))return false;
  return HanRx.IsMatch(s)&&!KanaRx.IsMatch(s)&&!LatinRx.IsMatch(s);
 }
 static int CountChar(string s,char ch){
  int n=0;if(s==null)return 0;
  for(int i=0;i<s.Length;i++)if(s[i]==ch)n++;
  return n;
 }
 public static bool HasPunctMismatch(string src,string tgt){
  if(String.IsNullOrWhiteSpace(src)||String.IsNullOrWhiteSpace(tgt))return false;
  bool sq=src.IndexOf('?')>=0||src.IndexOf('？')>=0;
  bool tq=tgt.IndexOf('?')>=0||tgt.IndexOf('？')>=0;
  if(sq!=tq)return true;
  if(CountChar(src,'【')!=CountChar(tgt,'【')||CountChar(src,'】')!=CountChar(tgt,'】'))return true;
  if(CountChar(src,'「')!=CountChar(tgt,'「')||CountChar(src,'」')!=CountChar(tgt,'」'))return true;
  return false;
 }
 public static bool FilterMatch(Segment r,int mode,Func<Segment,string> issueFn){
  if(r==null)return false;
  switch(mode){
   case 0: return true;
   case 1: return !r.Locked;
   case 2: return r.Locked;
   case 3: return String.IsNullOrWhiteSpace(r.Target);
   case 4: return !String.IsNullOrWhiteSpace(r.Target)&&r.Text==r.Target;
   case 5: return ContainsScOnly(r.Target);
   case 6: return IsHanOnly(r.Target);
   case 7: return HasPunctMismatch(r.Text,r.Target);
   case 8: return !String.IsNullOrWhiteSpace(r.Target)&&issueFn!=null&&issueFn(r)!="";
   case 9: return r.History!=null&&r.History.Count>0;
   default: return true;
  }
 }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern uint GetLongPathNameW(string lpszShortPath,StringBuilder lpszLongPath,uint cchBuffer);
 public static string CanonicalizePath(string path){
  string full=Path.GetFullPath(path);
  try{
   var tail=new Stack<string>();
   string cur=full;
   while(!String.IsNullOrEmpty(cur)&&!Directory.Exists(cur)&&!File.Exists(cur)){
    string leaf=Path.GetFileName(cur);
    string parent=Path.GetDirectoryName(cur);
    if(String.IsNullOrEmpty(parent)||String.Equals(parent,cur,StringComparison.OrdinalIgnoreCase))break;
    tail.Push(leaf);
    cur=parent;
   }
   string expanded=cur;
   if(Directory.Exists(cur)||File.Exists(cur)){
    uint need=GetLongPathNameW(cur,null,0);
    if(need>0&&need<32768){
     var sb=new StringBuilder((int)need+2);
     uint got=GetLongPathNameW(cur,sb,(uint)sb.Capacity);
     if(got>0&&got<sb.Capacity)expanded=sb.ToString();
    }
   }
   while(tail.Count>0)expanded=Path.Combine(expanded,tail.Pop());
   return Path.GetFullPath(expanded);
  }catch{return full;}
 }
 public static bool IsUnderDirectory(string path,string root){
  if(String.IsNullOrWhiteSpace(path)||String.IsNullOrWhiteSpace(root))return false;
  string full=CanonicalizePath(path).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;
  string baseDir=CanonicalizePath(root).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;
  return full.StartsWith(baseDir,StringComparison.OrdinalIgnoreCase);
 }
 public static void RejectReparseChain(string path){
  if(String.IsNullOrWhiteSpace(path))throw new IOException("路径不能为空。");
  string[] checks={Path.GetFullPath(path),CanonicalizePath(path)};
  foreach(string full in checks){
   string cur=full;
   string root=Path.GetPathRoot(full);
   while(!String.IsNullOrEmpty(cur)&&!String.Equals(cur,root,StringComparison.OrdinalIgnoreCase)){
    if(Directory.Exists(cur)||File.Exists(cur)){
     if((File.GetAttributes(cur)&FileAttributes.ReparsePoint)!=0)
      throw new IOException("拒绝访问重解析点/链接路径："+cur);
    }
    string parent=Path.GetDirectoryName(cur);
    if(String.IsNullOrEmpty(parent)||parent==cur)break;
    cur=parent;
   }
  }
 }
 public static string EnsureSafeDirectory(string path,string allowedRoot){
  if(String.IsNullOrWhiteSpace(path))throw new IOException("目录路径为空。");
  string full=Path.GetFullPath(path);
  RejectReparseChain(full);
  if(!String.IsNullOrEmpty(allowedRoot)&&!IsUnderDirectory(full,allowedRoot))
   throw new IOException("工作副本目录超出允许范围："+full);
  return full;
 }
 public static void SaveMeta(string projectPath,WorkbenchMeta meta){
  if(meta==null)throw new ArgumentNullException("meta");
  if(meta.Version<=0)meta.Version=1;
  string path=MetaPath(projectPath);
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  File.WriteAllText(tmp,Json().Serialize(meta),new UTF8Encoding(false));
  if(File.Exists(path))File.Replace(tmp,path,null);
  else File.Move(tmp,path);
 }
 public static WorkbenchMeta LoadMeta(string projectPath,out string error){return LoadMeta(projectPath,null,out error);}
 public static WorkbenchMeta LoadMeta(string projectPath,string expectedProjectId,out string error){
  error="";
  string path=MetaPath(projectPath);
  if(!File.Exists(path))return null;
  try{
   RejectReparseChain(path);
   if(new FileInfo(path).Length>1024*1024)throw new IOException("工作台元数据过大。");
   var meta=Json().Deserialize<WorkbenchMeta>(File.ReadAllText(path,new UTF8Encoding(false,true)));
   if(meta==null||meta.Version!=1||String.IsNullOrWhiteSpace(meta.XpFolder))throw new IOException("工作台元数据格式无效。");
   if(!String.IsNullOrEmpty(expectedProjectId)&&!String.IsNullOrEmpty(meta.ProjectId)&&!String.Equals(meta.ProjectId,expectedProjectId,StringComparison.Ordinal))
    throw new IOException("工作台元数据与当前工程 ID 不匹配。");
   string projDir=Path.GetDirectoryName(Path.GetFullPath(projectPath));
   string xp=Path.GetFullPath(meta.XpFolder);
   bool okParent=IsUnderDirectory(xp,projDir)||IsUnderDirectory(xp,DataRoot);
   if(!okParent||String.Equals(xp.TrimEnd('\\'),DataRoot.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))
    throw new IOException("工作副本目录不在允许范围内。");
   RejectReparseChain(xp);
   if(!Directory.Exists(xp))throw new IOException("工作副本目录不存在："+xp);
   if(!File.Exists(Path.Combine(xp,"scenario-encodings.json"))&&!Directory.Exists(Path.Combine(xp,"scenario"))&&!Directory.Exists(Path.Combine(xp,"data")))
    throw new IOException("目标目录缺少有效脚本工作副本标记（scenario / data / scenario-encodings.json）。");
   meta.XpFolder=xp;
   return meta;
  }catch(Exception ex){
   error=ex.Message;
   return null;
  }
 }
 static string Sha256Hex(byte[] bytes){
  using(var h=System.Security.Cryptography.SHA256.Create())
   return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-","");
 }
 static string Sha256File(string path){return Sha256Hex(File.ReadAllBytes(path));}
 static string RunXp3(string args){
  string script=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".py");
  try{
   using(var s=typeof(App).Assembly.GetManifestResourceStream("xp3.py"))
   using(var f=new FileStream(script,FileMode.CreateNew))s.CopyTo(f);
   var psi=new ProcessStartInfo("py.exe","-3.12 -I "+ArchiveExternal.Quote(script)+" "+args){
    UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true
   };
   using(var proc=Process.Start(psi)){
    var output=ArchiveExternal.Drain(proc.StandardOutput);var errors=ArchiveExternal.Drain(proc.StandardError);
    if(!proc.WaitForExit(1800000)){proc.Kill();throw new TimeoutException("XP3 处理超时");}
    string err=errors.GetAwaiter().GetResult();
    if(proc.ExitCode!=0)throw new IOException("XP3 处理失败："+(err.Trim().Split('\n').LastOrDefault()??("exit "+proc.ExitCode)));
    return output.GetAwaiter().GetResult();
   }
  }finally{if(File.Exists(script))File.Delete(script);}
 }
 public static Dictionary<string,string> LoadEncodingMeta(string dir){
  var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  string metaPath=Path.Combine(dir,"scenario-encodings.json");
  if(!File.Exists(metaPath))return result;
  RejectReparseChain(metaPath);
  var raw=Json().Deserialize<Dictionary<string,object>>(File.ReadAllText(metaPath,new UTF8Encoding(false,true)));
  if(raw==null||!raw.ContainsKey("encodings"))return result;
  var encs=raw["encodings"] as Dictionary<string,object>;
  if(encs==null)return result;
  foreach(var kv in encs){
   if(kv.Value is string)result[kv.Key.Replace('/','\\')]=(string)kv.Value;
  }
  return result;
 }
 static void SaveEncodingMeta(string dir,Dictionary<string,string> encs){
  if(encs==null||encs.Count==0)return;
  var sorted=new SortedDictionary<string,string>(StringComparer.Ordinal);
  foreach(var kv in encs)sorted[kv.Key.Replace('\\','/')]=kv.Value;
  var payload=new Dictionary<string,object>{{"version",1},{"encodings",sorted}};
  File.WriteAllText(Path.Combine(dir,"scenario-encodings.json"),Json().Serialize(payload),new UTF8Encoding(false));
 }
 public static void MergeExtractedDir(string srcDir,string dstDir,Dictionary<string,string> mergedEncodings,List<string> collisions){
  RejectReparseChain(srcDir);RejectReparseChain(dstDir);
  string srcFull=Path.GetFullPath(srcDir);
  var encMap=LoadEncodingMeta(srcFull);
  foreach(var kv in encMap){
   string existing;
   if(mergedEncodings.TryGetValue(kv.Key,out existing)&&existing!=kv.Value)
    throw new IOException("编码清单冲突："+kv.Key+"（"+existing+" vs "+kv.Value+"）");
   mergedEncodings[kv.Key]=kv.Value;
  }
  foreach(string file in Directory.EnumerateFiles(srcFull,"*",SearchOption.AllDirectories)){
   RejectReparseChain(file);
   string rel=file.Substring(srcFull.Length).TrimStart(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
   if(String.Equals(rel,"scenario-encodings.json",StringComparison.OrdinalIgnoreCase))continue;
   string dest=Path.Combine(dstDir,rel);
   RejectReparseChain(dest);
   if(File.Exists(dest)){
    if(collisions!=null)collisions.Add(rel);
    throw new IOException("多 XP3 合并发现同名文件冲突："+rel);
   }
   Directory.CreateDirectory(Path.GetDirectoryName(dest));
   File.Copy(file,dest,false);
  }
 }
 public static BackfillStats BackfillFromPatch(string workDir,Extraction project,List<PatchFile> patchItems){
  if(project==null||project.Rows==null)throw new IOException("工程格式无效。");
  var stats=new BackfillStats();
  if(patchItems==null||patchItems.Count==0)return stats;
  var rowMap=new Dictionary<string,Segment>(StringComparer.Ordinal);
  foreach(var r in project.Rows)rowMap[r.Location]=r;
  var seenLocs=new HashSet<string>(StringComparer.Ordinal);
  foreach(var pf in patchItems){
   if(pf==null||String.IsNullOrWhiteSpace(pf.Name)||pf.Lines==null)continue;
   stats.FilesChecked++;
   string filePath;
   try{filePath=App.SafePathForWorkbench(workDir,pf.Name);}catch{stats.HashMismatch+=pf.Lines.Count;continue;}
   if(!File.Exists(filePath)||App.HashBytes(File.ReadAllBytes(filePath))!=pf.Hash){
    stats.HashMismatch+=pf.Lines.Count;continue;
   }
   foreach(var kv in pf.Lines){
    if(!kv.Key.StartsWith(pf.Name+":",StringComparison.OrdinalIgnoreCase)&&!kv.Key.StartsWith(pf.Name+"#",StringComparison.OrdinalIgnoreCase)){
     stats.SourceMismatch++;continue;
    }
    if(!seenLocs.Add(kv.Key)){stats.Ambiguous++;continue;}
    Segment row;
    if(!rowMap.TryGetValue(kv.Key,out row)){stats.MissingLocation++;continue;}
    if(String.IsNullOrEmpty(row.Text)||kv.Value==null){stats.SourceMismatch++;continue;}
    row.Target=kv.Value;
    stats.Matched++;
   }
  }
  return stats;
 }
 public static void CopyDirectoryClean(string srcDir,string dstDir){
  RejectReparseChain(srcDir);
  string srcFull=Path.GetFullPath(srcDir);
  Directory.CreateDirectory(dstDir);
  RejectReparseChain(dstDir);
  foreach(string file in Directory.EnumerateFiles(srcFull,"*",SearchOption.AllDirectories)){
   RejectReparseChain(file);
   string rel=file.Substring(srcFull.Length).TrimStart(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
   string dest=Path.Combine(dstDir,rel);
   Directory.CreateDirectory(Path.GetDirectoryName(dest));
   File.Copy(file,dest,false);
  }
 }
 public static RebuildResult ExportUpdatedPatch(string workDir,Extraction project,string outDir,string xp3FileName,bool flat){
  return ExportUpdatedPatch(workDir,project,outDir,xp3FileName,flat,false,false);
 }
 public static RebuildResult ExportUpdatedPatch(string workDir,Extraction project,string outDir,string xp3FileName,bool flat,bool saveTimestamps,bool includePathTerminators){
  if(project==null||project.Rows==null||project.Rows.Count==0)throw new IOException("当前工程为空。");
  if(String.IsNullOrWhiteSpace(xp3FileName)||xp3FileName.IndexOfAny(Path.GetInvalidFileNameChars())>=0||!xp3FileName.EndsWith(".xp3",StringComparison.OrdinalIgnoreCase))
   throw new IOException("输出 XP3 文件名无效。");
  RejectReparseChain(workDir);
  if(!Directory.Exists(workDir))throw new IOException("工作副本目录不存在："+workDir);
  string fullOut=Path.GetFullPath(outDir);
  RejectReparseChain(fullOut);
  if(IsUnderDirectory(fullOut,workDir)||IsUnderDirectory(workDir,fullOut))
   throw new IOException("输出目录必须与源工作副本隔离。");
  string patchDest=Path.Combine(fullOut,"patch.vnpatch");
  string xp3Dest=Path.Combine(fullOut,xp3FileName);
  string reportDest=Path.Combine(fullOut,"report.json");
  if(File.Exists(patchDest)||File.Exists(xp3Dest)||File.Exists(reportDest))
   throw new IOException("输出目录已存在补丁产物，请选择新目录以免覆盖："+fullOut);

  // Full-project strict validation (never uses filtered ProofGrid subset); allow untouched empty rows when refining a partial patch
  int skippedEmpty=project.Rows.Count(x=>String.IsNullOrWhiteSpace(x.Target));
  var items=App.BuildPatchForWorkbench(workDir,project,true);
  string tempRoot=Path.Combine(Path.GetTempPath(),"vn-wb-"+Guid.NewGuid().ToString("N"));
  string stageDir=Path.Combine(tempRoot,"stage");
  string verifyDir=Path.Combine(tempRoot,"verify");
  string tempXp3=Path.Combine(tempRoot,xp3FileName);
  try{
   CopyDirectoryClean(workDir,stageDir);
   App.InstallPatchForWorkbench(stageDir,items);
   RunXp3("pack "+ArchiveExternal.Quote(stageDir)+" "+ArchiveExternal.Quote(tempXp3)+""+(flat?" --flat":"")+(saveTimestamps?" --save-timestamps":"")+(includePathTerminators?" --include-path-terminators":""));
   string legacyArg=null;
   if(items.Any(x=>x.Encoding=="cp932"))legacyArg="cp932";
   else if(items.Any(x=>x.Encoding=="gbk"))legacyArg="gbk";
   RunXp3("extract "+ArchiveExternal.Quote(tempXp3)+" "+ArchiveExternal.Quote(verifyDir)+""+(legacyArg!=null?" --legacy "+legacyArg:""));
   int verified=0;
   foreach(var pf in items){
    string expectedPath=App.SafePathForWorkbench(stageDir,pf.Name);
    string packedRel=flat?Path.GetFileName(pf.Name):pf.Name;
    string found=flat
     ?Directory.EnumerateFiles(verifyDir,packedRel,SearchOption.AllDirectories).FirstOrDefault()
     :Path.Combine(verifyDir,packedRel);
    if(String.IsNullOrEmpty(found)||!File.Exists(found))
     throw new IOException("回读校验失败，缺少文件："+packedRel);
    if(Sha256File(found)!=Sha256File(expectedPath))
     throw new IOException("回读校验哈希不一致："+packedRel);
    verified++;
   }
   string patchJson=Json().Serialize(items);
   string patchSha=Sha256Hex(new UTF8Encoding(false).GetBytes(patchJson));
   string xp3Sha=Sha256File(tempXp3);
   int lines=items.Sum(x=>x.Lines.Count);
   Directory.CreateDirectory(fullOut);
   var published=new List<string>();
   try{
    using(var fs=new FileStream(patchDest,FileMode.CreateNew,FileAccess.Write))
    using(var sw=new StreamWriter(fs,new UTF8Encoding(false)))sw.Write(patchJson);
    published.Add(patchDest);
    File.Copy(tempXp3,xp3Dest,false);
    published.Add(xp3Dest);
    // Whitelisted aggregate-only report (zero source text, zero target text, zero secrets)
    var report=new Dictionary<string,object>{
     {"version",1},
     {"flatXp3",flat},
     {"files",items.Count},
     {"lines",lines},
     {"skippedEmpty",skippedEmpty},
     {"verifiedFiles",verified},
     {"patchFile","patch.vnpatch"},
     {"patchSha256",patchSha},
     {"xp3File",xp3FileName},
     {"xp3Sha256",xp3Sha},
     {"createdUtc",DateTime.UtcNow.ToString("o")}
    };
    using(var fs=new FileStream(reportDest,FileMode.CreateNew,FileAccess.Write))
    using(var sw=new StreamWriter(fs,new UTF8Encoding(false)))sw.Write(Json().Serialize(report));
    published.Add(reportDest);
   }catch{
    foreach(var f in published){try{if(File.Exists(f))File.Delete(f);}catch{}}
    throw;
   }
   return new RebuildResult{
    OutputDir=fullOut,PatchPath=patchDest,Xp3Path=xp3Dest,ReportPath=reportDest,
    Files=items.Count,Lines=lines,VerifiedFiles=verified,SkippedEmpty=skippedEmpty,Flat=flat,
    PatchSha256=patchSha,Xp3Sha256=xp3Sha
   };
  }finally{
   try{if(Directory.Exists(tempRoot))Directory.Delete(tempRoot,true);}catch{}
  }
 }
 public static Extraction ExtractAndMergeArchives(string[] xp3Paths,string workDir,string legacy,out int archiveCount){
  if(xp3Paths==null||xp3Paths.Length==0)throw new IOException("请至少选择一个源 XP3 文件。");
  RejectReparseChain(workDir);
  if(Directory.Exists(workDir)&&Directory.EnumerateFileSystemEntries(workDir).Any())
   throw new IOException("工作副本目录必须为空或新建。");
  Directory.CreateDirectory(workDir);
  var mergedEnc=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  var collisions=new List<string>();
  string tempRoot=Path.Combine(Path.GetTempPath(),"vn-ext-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(tempRoot);
  archiveCount=0;
  try{
   for(int i=0;i<xp3Paths.Length;i++){
    string sub=Path.Combine(tempRoot,"arc-"+i);
    string args="extract "+ArchiveExternal.Quote(xp3Paths[i])+" "+ArchiveExternal.Quote(sub)+""+(!String.IsNullOrEmpty(legacy)?" --legacy "+legacy:"");
    RunXp3(args);
    MergeExtractedDir(sub,workDir,mergedEnc,collisions);
    archiveCount++;
   }
   SaveEncodingMeta(workDir,mergedEnc);
   var project=Extraction.Scan(workDir,legacy,mergedEnc);
   return project;
  }finally{
   try{if(Directory.Exists(tempRoot))Directory.Delete(tempRoot,true);}catch{}
  }
 }
}

partial class App {
 internal static string SafePathForWorkbench(string root,string name){return SafePath(root,name);}
 internal static string HashBytes(byte[] bytes){return Hash(bytes);}
 internal static List<PatchFile> BuildPatchForWorkbench(string root,Extraction project){return BuildEx(root,project,false);}
 internal static List<PatchFile> BuildPatchForWorkbench(string root,Extraction project,bool skipEmpty){return BuildEx(root,project,skipEmpty);}
 internal static void InstallPatchForWorkbench(string root,List<PatchFile> items){Install(root,items,false);}
 static void TryRestoreWorkbench(string projPath){
  string err;
  string expectId=current!=null?current.Id:null;
  var meta=PatchWorkbench.LoadMeta(projPath,expectId,out err);
  if(meta!=null){xpFolder=meta.XpFolder;return;}
  xpFolder=null;
  if(!String.IsNullOrEmpty(err))Say("工程已打开，但工作副本未恢复："+err);
 }
 static async void ImportPatchWorkbench(bool skipUnsavedConfirm=false){
  if(busy||IsListening||fetching){Say("请先停止监听或等待当前任务结束。");return;}
  if(!skipUnsavedConfirm&&!ConfirmUnsavedProject())return;
  var xpDlg=new Microsoft.Win32.OpenFileDialog{
   Title="选择源 XP3 脚本包（可多选，例如 data.xp3 与 append_animate.xp3）",
   Filter="XP3 包|*.xp3",Multiselect=true
  };
  if(xpDlg.ShowDialog(w)!=true||xpDlg.FileNames.Length==0)return;
  string basePatch=null;
  if(MessageBox.Show("是否同时载入已有 .vnpatch 补丁译文进行人工精修？\n（选「否」则直接从源 XP3 建立空白待译工程）","导入补丁工作台",MessageBoxButton.YesNo)==MessageBoxResult.Yes){
   var pDlg=new Microsoft.Win32.OpenFileDialog{Title="选择已有 .vnpatch 补丁",Filter="差异补丁|*.vnpatch"};
   if(pDlg.ShowDialog(w)!=true)return;
   basePatch=pDlg.FileName;
  }
  string stamp=DateTime.Now.ToString("yyyyMMdd-HHmmss");
  string projRoot=Path.Combine(PatchWorkbench.DataRoot,"patch-work-"+stamp);
  string workDir=Path.Combine(projRoot,"extracted");
  string projPath=Path.Combine(projRoot,"project.vnproj");
  string legacy=SelectedLegacyEncoding();
  busy=true;
  Say("正在提取并合并 XP3 脚本…");
  try{
   int arcCount=0;
   Extraction model=null;
   BackfillStats bf=null;
   await Task.Run(delegate{
    model=PatchWorkbench.ExtractAndMergeArchives(xpDlg.FileNames,workDir,legacy,out arcCount);
    if(!String.IsNullOrEmpty(basePatch)){
     var items=Json().Deserialize<List<PatchFile>>(File.ReadAllText(basePatch,new UTF8Encoding(false,true)));
     bf=PatchWorkbench.BackfillFromPatch(workDir,model,items);
    }
   });
   Atomic(projPath,Json().Serialize(model));
   PatchWorkbench.SaveMeta(projPath,new WorkbenchMeta{
    Version=1,ProjectId=model.Id,XpFolder=workDir,SourceArchives=xpDlg.FileNames,BasePatch=basePatch??"",
    LegacyEncoding=legacy??"auto",CreatedUtc=DateTime.UtcNow.ToString("o")
   });
   focus=null;proof.ItemsSource=null;
   ResetBatchState();ClearLoadedCandidates();
   ClearSession();
   current=model;projectFile=projPath;xpFolder=workDir;
   grid.ItemsSource=current.Rows;Btn("Export").IsEnabled=current.Rows.Count>0;
   ClearProjectDirty();UpdateContextBar();
   var cb=Get<ComboBox>("ProofFilter");if(cb!=null)cb.SelectedIndex=0;
   Box("Query").Clear();Get<CheckBox>("OnlyOpen").IsChecked=false;
   Page(bf!=null?3:2);
   string msg=String.Format("已建立补丁工作台（{0} 个 XP3，{1} 份脚本，{2} 条）。",arcCount,model.FilesScanned,model.Rows.Count);
   if(bf!=null)msg+=String.Format(" 已回填 {0} 条（哈希不符 {1} / 缺位 {2} / 源不符 {3} / 歧义 {4}）。",bf.Matched,bf.HashMismatch,bf.MissingLocation,bf.SourceMismatch,bf.Ambiguous);
   Say(msg);
  }catch(Exception ex){Say("导入补丁工作台失败："+ex.Message);}
  finally{busy=false;}
 }
 static async void RebuildPatchWorkbench(){
  if(busy||IsListening||fetching){Say("请先停止监听或等待当前任务结束。");return;}
  if(current==null||current.Rows==null||current.Rows.Count==0){Say("请先打开补丁工程。");return;}
  Flush();if(!Checkpoint())return;
  if(String.IsNullOrEmpty(xpFolder)&&!String.IsNullOrEmpty(projectFile))TryRestoreWorkbench(projectFile);
  if(String.IsNullOrEmpty(xpFolder)){Say("当前工程没有关联的源 XP3 工作副本，请先用「导入补丁工作台」或「提取 XP3」。");return;}
  string defaultName="patch5.xp3";
  string suggestedDir=Path.Combine(Path.GetDirectoryName(String.IsNullOrEmpty(projectFile)?xpFolder:projectFile),"export-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));
  var dlg=new Microsoft.Win32.SaveFileDialog{
   Title="选择新导出覆盖包位置（将在所选目录新建 patch.vnpatch、XP3 与 report.json，绝不覆盖原版）",
   Filter="XP3 覆盖包|*.xp3",FileName=defaultName,InitialDirectory=Directory.Exists(Path.GetDirectoryName(suggestedDir))?Path.GetDirectoryName(suggestedDir):PatchWorkbench.DataRoot
  };
  if(dlg.ShowDialog(w)!=true)return;
  string outDir=Path.GetDirectoryName(Path.GetFullPath(dlg.FileName));
  string xp3Name=Path.GetFileName(dlg.FileName);
  var flatCb=Get<CheckBox>("XpFlat");
  bool flat=flatCb==null||flatCb.IsChecked==true;
  var tsCb=Get<CheckBox>("XpSaveTime");
  bool saveTs=tsCb!=null&&tsCb.IsChecked==true;
  var termCb=Get<CheckBox>("XpIncludeTerm");
  bool incTerm=termCb!=null&&termCb.IsChecked==true;
  busy=true;
  Say("正在全量校验、隔离安装、打包并回读验证…");
  try{
   var projSnap=Json().Deserialize<Extraction>(Json().Serialize(current));
   string workSnap=xpFolder;
   var res=await Task.Run(()=>PatchWorkbench.ExportUpdatedPatch(workSnap,projSnap,outDir,xp3Name,flat,saveTs,incTerm));
   string okMsg=String.Format("导出并回读验证通过：{0} 个脚本 / {1} 行（扁平={2}）· {3} · SHA256={4}…",res.Files,res.Lines,res.Flat,Path.GetFileName(res.Xp3Path),res.Xp3Sha256.Substring(0,12));
   SetLastPackOutDir(res.OutputDir);
   AppendPackLog(okMsg+"\n输出目录："+res.OutputDir+"\n补丁 SHA256："+res.PatchSha256+"\nXP3 SHA256："+res.Xp3Sha256+"\n回读校验通过文件："+res.VerifiedFiles+" / "+res.Files+"（保留未译空行 "+res.SkippedEmpty+" 条）");
   Say(okMsg);
  }catch(Exception ex){AppendPackLog("导出更新补丁失败："+ex.Message);Say("导出更新补丁失败："+ex.Message);}
  finally{busy=false;}
 }
}
