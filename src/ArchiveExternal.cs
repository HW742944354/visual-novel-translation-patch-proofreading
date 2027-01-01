using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// Thin, side-effect-free wrappers around the optional external archive backends:
/// GARbro bridge (generic archive reading/extraction and XP3 scheme probing) and
/// krkrxp3 (XP3 encryption-aware repacking).  All arguments are passed through
/// ProcessStartInfo (never through cmd.exe) and all output is parsed from UTF-8.
/// </summary>
public class GarSchemeEntry {
 public string Title {get;set;}
 public string Type {get;set;}
 public bool IsNoCrypt {
  get {
   string t=(Type??"").Trim();
   return String.Equals(t,"NoCrypt",StringComparison.OrdinalIgnoreCase)||String.Equals(t,"NoCryptAlgorithm",StringComparison.OrdinalIgnoreCase)||String.Equals(t,"PureMoreCrypt",StringComparison.OrdinalIgnoreCase);
  }
 }
 public bool SupportsRepack {
  get {string lbl;return ArchiveExternal.GetXp3RepackSupport(Type,out lbl);}
 }
 public string RepackSupport {
  get {string lbl;ArchiveExternal.GetXp3RepackSupport(Type,out lbl);return lbl;}
 }
}

public class GarWritableFormat {
 public string Tag {get;set;}
 public string Extensions {get;set;}
 public bool RequiresParams {get;set;}
 public string Note {get;set;}
 public string PrimaryExt {
  get {
   string[] parts=(Extensions??"").Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);
   return parts.Length>0?parts[0].Trim().ToLowerInvariant():"bin";
  }
 }
 public string DisplayLabel {
  get {
   return String.IsNullOrEmpty(Extensions)?Tag:(Tag+"（."+Extensions.Replace(",", " / .")+"）");
  }
 }
}

public class GarListResult {
 public string Scheme="";
 public int Count;
 public long TotalUncompressedSize;
 public long TotalCompressedSize;
 public int EncryptedCount;
 public List<GarListEntry> Entries=new List<GarListEntry>();
}

public class GarListEntry {
 public int Index;
 public string Path;
 public long UncompressedSize;
 public long CompressedSize;
 public bool IsEncrypted;
}

public class GarExtractResult {
 public int ExitCode;
 public int OkCount;
 public int FailedCount;
 public int SkippedCount;
 public long WrittenBytes;
 public List<string> Errors=new List<string>();
 public List<string> SkippedNames=new List<string>();
 public string StandardError="";
 public bool WasCancelled;
}

public class GarAttemptResult {
 public string Scheme;
 public int Score;
 public bool Cancelled;
 public string Error="";
 public int Probed;
}

public static class ArchiveExternal {
 // Same list as KiriKiri 工坊 v2.3 (common archives; "所有文件" is still offered in the dialog).
 public const string ArchivePatterns=
  "*.xp3 *.zip *.7z *.rar *.tar *.gz *.tgz *.bz2 *.xz *.iso *.img "+
  "*.exe *.arc *.pak *.dat *.bin *.ks *.scn *.pfs *.xp *.grp *.vpk "+
  "*.rpa *.nsa *.nsc";
 public static readonly string[] Xp3Encryptions={"none","neko_vol0","neko_vol0_steam","neko_vol1","neko_vol1_steam"};
 static readonly HashSet<string> ArchiveExtSet=BuildExtSet(ArchivePatterns);
 static readonly HashSet<string> QuickExtSet=BuildExtSet(ArchivePatterns);
 static List<GarSchemeEntry> cachedSchemes;
 static List<GarWritableFormat> cachedWritableFormats;
 static readonly HashSet<string> UnsupportedXp3RepackTypes=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
  "ChainReactionCrypt","ChocolatCrypt","HachukanoCrypt","SisMikoCrypt","XanaduCrypt",
  "HxCrypt","HxCryptLite","NinkiSeiyuuCrypt"
 };
 static readonly HashSet<string> VerifiedXp3RepackTypes=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
  "NoCryptAlgorithm","NoCrypt","AkabeiCrypt","AlteredPinkCrypt","AppliqueCrypt",
  "CabbageCxCrypt","CxEncryption","DameganeCrypt","DieselmineCrypt","ExaCrypt","FateCrypt",
  "FestivalCrypt","FlyingShineCrypt","HaikuoCrypt","HashCrypt","HibikiCrypt","HighRunningCrypt",
  "HoneyCombCrypt","HybridCrypt","Kano2Crypt","KissCrypt","MadoCrypt","MiburoCrypt",
  "MizukakeCrypt","NanaCxCrypt","NatsupochiCrypt","NekoWorksCrypt","NephriteCrypt","OkibaCrypt",
  "PinPointCrypt","PoringSoftCrypt","PuCaCrypt","RiddleCxCrypt","SenrenCxCrypt","SmileCrypt",
  "SmxCrypt","SourireCrypt","StripeCrypt","SyangrilaSmartCrypt","TokidokiCrypt","XorCrypt","YuzuCrypt"
 };

 public static bool GetXp3RepackSupport(string schemeType,out string label){
  string t=(schemeType??"").Trim();
  if(t.Length==0||String.Equals(t,"null",StringComparison.OrdinalIgnoreCase)){label="？ 未识别类型（请从方案库选择）";return false;}
  if(UnsupportedXp3RepackTypes.Contains(t)){label="✕ 上游未实现 Encrypt";return false;}
  if(String.Equals(t,"SeitenCrypt",StringComparison.OrdinalIgnoreCase)){label="⚠ 已知加密/解密不对称风险（请回读校验）";return true;}
  if(String.Equals(t,"RhapsodyCrypt",StringComparison.OrdinalIgnoreCase)){label="⚠ 文件名回读可能异常（请回读校验）";return true;}
  if(String.Equals(t,"PureMoreCrypt",StringComparison.OrdinalIgnoreCase)){label="⚠ 文件名混淆风险（PureMoreCrypt 仅还原读取名，请回读校验）";return true;}
  if(String.Equals(t,"NoCrypt",StringComparison.OrdinalIgnoreCase)||String.Equals(t,"NoCryptAlgorithm",StringComparison.OrdinalIgnoreCase)){label="✓ 支持（无加密）";return true;}
  if(VerifiedXp3RepackTypes.Contains(t)){label="✓ 已通过合成往返校验";return true;}
  label="？ 未经验证的类型（请谨慎尝试并回读校验）";
  return true;
 }

 static HashSet<string> BuildExtSet(string patterns){
  var set=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(string p in (patterns??"").Split(new[]{' ','\t','\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
   string s=p.TrimStart('*','.');
   if(s.Length>0)set.Add(s);
  }
  return set;
 }

 static ArchiveExternal(){
  QuickExtSet.Remove("exe");QuickExtSet.Remove("dat");QuickExtSet.Remove("bin");QuickExtSet.Remove("ks");QuickExtSet.Remove("scn");
 }

 public static bool IsArchiveName(string path){
  try{return ArchiveExtSet.Contains((Path.GetExtension(path)??"").TrimStart('.'));}catch{return false;}
 }
 public static bool IsQuickArchiveName(string path){
  try{return QuickExtSet.Contains((Path.GetExtension(path)??"").TrimStart('.'));}catch{return false;}
 }
 public static string ArchiveDialogFilter(){
  string sem=ArchivePatterns.Replace(" ",";");
  return "常见归档（XP3 / ZIP 等，也可选所有文件）|"+sem+"|所有文件（GARbro 自动识别）|*.*|XP3 归档|*.xp3|ZIP 归档|*.zip";
 }

 public static bool IsValidEncryption(string encryption){
  if(String.IsNullOrEmpty(encryption))return false;
  string e=encryption.ToLowerInvariant();
  foreach(string x in Xp3Encryptions)if(String.Equals(x,e,StringComparison.Ordinal))return true;
  return false;
 }
 public static string NormalizeEncryption(string encryption){
  if(String.IsNullOrEmpty(encryption))return "none";
  string e=encryption.Trim().ToLowerInvariant();
  if(!IsValidEncryption(e))throw new ArgumentException("不支持的 XP3 加密方式："+encryption);
  return e;
 }
 public static string EncryptionLabel(string encryption){
  string e=(encryption??"none").ToLowerInvariant();
  if(e=="none")return "无加密（none）";
  return e;
 }

 static string Env(string name){try{return Environment.GetEnvironmentVariable("VNTRANSLATE_ALLOW_EXTERNAL_TOOLS")!="1"?null:Environment.GetEnvironmentVariable(name);}catch{return null;}}
 static string BaseDir{get{return (AppDomain.CurrentDomain.BaseDirectory??"");}}
 static string FirstFile(params string[] candidates){
  foreach(string p in candidates){
   try{if(!String.IsNullOrEmpty(p)&&File.Exists(p))return Path.GetFullPath(p);}catch{}
  }
  return null;
 }
 static string FirstDir(params string[] candidates){
  foreach(string p in candidates){
   try{if(!String.IsNullOrEmpty(p)&&Directory.Exists(p))return Path.GetFullPath(p);}catch{}
  }
  return null;
 }

 public static string KrkrXp3Path{
  get{
   return FirstFile(
    Env("VNTRANSLATE_KRKRXP3"),
    Path.Combine(BaseDir,"runtime","krkrxp3","krkrxp3.exe"),
    Path.Combine(BaseDir,"krkrxp3","krkrxp3.exe"));
  }
 }
 public static bool KrkrXp3Available{get{return KrkrXp3Path!=null;}}

 public static string GarbroBridgePath{
  get{
   return FirstFile(
    Env("VNTRANSLATE_GARBRO_BRIDGE"),
    Path.Combine(BaseDir,"runtime","garbro-bridge","garbro_bridge.exe"),
    Path.Combine(BaseDir,"garbro-bridge","garbro_bridge.exe"));
  }
 }
 public static string GarbroDir{
  get{
   string[] candidates={
    Env("VNTRANSLATE_GARBRO_DIR"),Env("GARBRO_DIR"),
    Path.Combine(BaseDir,"runtime","GARbro"),
    Path.Combine(BaseDir,"GARbro"),
   };
   foreach(string c in candidates){
    try{
     if(!String.IsNullOrEmpty(c)&&Directory.Exists(c)&&File.Exists(Path.Combine(c,"GameRes.dll"))&&File.Exists(Path.Combine(c,"GameData","Formats.dat")))return Path.GetFullPath(c);
    }catch{}
   }
   return null;
  }
 }
 public static bool GarbroAvailable{get{return GarbroBridgePath!=null&&GarbroDir!=null;}}

 internal static string Quote(string s){
  var b=new StringBuilder("\"");int n=0;
  foreach(char c in s??""){
   if(c=='\\'){n++;continue;}
   if(c=='\0')throw new ArgumentException("参数包含 NUL");
   b.Append('\\',c=='"'?2*n+1:n).Append(c);n=0;
  }
  return b.Append('\\',2*n).Append('"').ToString();
 }
 static byte[] ReadPreview(string path){
  PatchWorkbench.RejectReparseChain(path);
  using(var f=File.OpenRead(path)){
   if(f.Length>128L*1024*1024)throw new IOException("预览文件超过 128 MB");
   using(var reader=new BinaryReader(f))return reader.ReadBytes((int)f.Length);
  }
 }
 internal static async Task<string> Drain(StreamReader reader){
  var sb=new StringBuilder();var buf=new char[8192];int n;bool overflow=false;
  while((n=await reader.ReadAsync(buf,0,buf.Length).ConfigureAwait(false))>0){
   if(sb.Length+n>16777216)overflow=true;
   else if(!overflow)sb.Append(buf,0,n);
  }
  if(overflow)throw new IOException("外部工具输出过大");
  return sb.ToString();
 }

 static void TryKillProcessTree(Process p){
  try{
   int pid=p.Id;
   var tk=new ProcessStartInfo{
    FileName=Path.Combine(Environment.SystemDirectory,"taskkill.exe"),
    Arguments="/PID "+pid+" /T /F",
    UseShellExecute=false,CreateNoWindow=true
   };
   using(var kp=Process.Start(tk)){if(kp!=null)kp.WaitForExit(3000);}
  }catch{}
  try{if(!p.HasExited)p.Kill();}catch{}
  try{p.WaitForExit(3000);}catch{}
 }

 static int RunProcess(string exe,string args,string extraEnvName,string extraEnvValue,int timeoutMs,out string stdout,out string stderr){
  stdout="";stderr="";
  if(String.IsNullOrEmpty(exe)||!File.Exists(exe))throw new IOException("找不到外部组件："+(exe??""));
  var psi=new ProcessStartInfo{
   FileName=exe,Arguments=args,UseShellExecute=false,CreateNoWindow=true,
   RedirectStandardOutput=true,RedirectStandardError=true,
   StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,
   WorkingDirectory=Path.GetDirectoryName(exe)
  };
  if(!String.IsNullOrEmpty(extraEnvName))psi.EnvironmentVariables[extraEnvName]=extraEnvValue??"";
  using(var p=new Process{StartInfo=psi}){
   p.Start();
   Task<string> outTask=Drain(p.StandardOutput);
   Task<string> errTask=Drain(p.StandardError);
   if(!p.WaitForExit(timeoutMs)){
    TryKillProcessTree(p);
    string errHint="";
    try{if(errTask.Wait(1500))errHint=FirstNonEmptyLine(errTask.Result,"");}catch{}
    if(errHint.Length>300)errHint=errHint.Substring(0,300)+"…";
    throw new TimeoutException("外部组件运行超时（"+timeoutMs+" ms）："+Path.GetFileName(exe)+(errHint.Length>0?"；stderr："+errHint:""));
   }
   p.WaitForExit();
   stdout=outTask.Result;stderr=errTask.Result;
   return p.ExitCode;
  }
 }

 static int RunBridge(string bridgeArgs,int timeoutMs,out string stdout,out string stderr){
  string bridge=GarbroBridgePath;
  if(bridge==null)throw new IOException("找不到 GARbro 桥接组件 garbro_bridge.exe。");
  string engine=GarbroDir;
  if(engine==null)throw new IOException("找不到 GARbro 运行时（GameRes.dll / GameData\\Formats.dat）。");
   return RunProcess(bridge,"--engine "+Quote(engine)+" "+bridgeArgs,null,null,timeoutMs,out stdout,out stderr);
 }

 static string FirstNonEmptyLine(string text,string fallback){
  if(!String.IsNullOrEmpty(text)){
   foreach(string line in text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
    if(line.Trim().Length>0)return line.Trim();
   }
  }
  return fallback;
 }

 static string DecodeB64(string text){
  return Encoding.UTF8.GetString(Convert.FromBase64String(text??""));
 }

 public static List<GarSchemeEntry> LoadGarbroSchemes(bool refresh){
  if(!refresh&&cachedSchemes!=null)return cachedSchemes;
  if(!GarbroAvailable)throw new IOException("未找到内置 GARbro 运行时。请确认 runtime\\GARbro 与 runtime\\garbro-bridge 存在。");
  string so,se;
  int code=RunBridge("schemes",120000,out so,out se);
  var list=new List<GarSchemeEntry>();
  foreach(string raw in (so??"").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
   string[] p=raw.Split('\t');
   if(p.Length>=3&&p[0]=="SCHEME")list.Add(new GarSchemeEntry{Title=p[1],Type=p[2]});
  }
  if(list.Count==0||code!=0)throw new IOException("无法读取 GARbro 方案库："+FirstNonEmptyLine(se+so,"返回码 "+code));
  cachedSchemes=list;
  return list;
 }

 public static GarListResult ListGarbro(string archivePath,string scheme){
  string so,se;
  int code=RunBridge("list "+Quote(archivePath)+" "+Quote(scheme??""),180000,out so,out se);
  var res=new GarListResult{Scheme=scheme??""};
  string error=null;
  foreach(string raw in (so??"").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
   string[] p=raw.Split('\t');
   try{
    if(p[0]=="INFO"&&p.Length>=6){
     res.Scheme=p[1];res.Count=Int32.Parse(p[2]);res.TotalUncompressedSize=Int64.Parse(p[3]);res.TotalCompressedSize=Int64.Parse(p[4]);res.EncryptedCount=Int32.Parse(p[5]);
    }else if(p[0]=="ENTRY"&&p.Length>=6){
     res.Entries.Add(new GarListEntry{Index=Int32.Parse(p[1]),UncompressedSize=Int64.Parse(p[2]),CompressedSize=Int64.Parse(p[3]),IsEncrypted=p[4]=="1",Path=DecodeB64(p[5])});
    }else if(p[0]=="ERROR"){
     error=String.Join("\t",p.Skip(1).ToArray());
    }
   }catch(Exception ex){throw new IOException("解析 GARbro 列表输出失败："+ex.Message);}
  }
  if(error!=null||code!=0||res.Entries.Count==0&&res.Count==0&&String.IsNullOrEmpty(res.Scheme)&&code==0){
   string detail=error!=null?error:FirstNonEmptyLine(se,"返回码 "+code);
   throw new IOException("GARbro 无法读取该归档："+detail);
  }
  return res;
 }

 public static GarExtractResult ExtractGarbro(string archivePath,string outDir,string scheme,IList<string> entryPaths,int timeoutMs){
  var res=new GarExtractResult();
  if(String.IsNullOrEmpty(archivePath)||!File.Exists(archivePath))throw new IOException("找不到归档："+archivePath);
  if(entryPaths==null||entryPaths.Count==0||entryPaths.Count>200000)throw new IOException("请指定有效的解包条目");
  outDir=Path.GetFullPath(outDir);
  PatchWorkbench.RejectReparseChain(outDir);
  foreach(string entry in entryPaths){
   var parts=ArchiveWorkshopCore.SafeMemberParts(entry);
   PatchWorkbench.RejectReparseChain(Path.Combine(outDir,Path.Combine(parts)));
  }
  if(!Directory.Exists(outDir))Directory.CreateDirectory(outDir);
  string entriesFile=null;
  try{
   string args="extract "+Quote(archivePath)+" "+Quote(outDir)+" "+Quote(scheme??"");
   if(entryPaths!=null&&entryPaths.Count>0){
    entriesFile=Path.Combine(Path.GetTempPath(),"vnt-garbro-"+Guid.NewGuid().ToString("N")+".txt");
    File.WriteAllLines(entriesFile,entryPaths.ToArray(),new UTF8Encoding(false));
    args+=" "+Quote(entriesFile);
   }
   string so,se;
   int code=RunBridge(args,timeoutMs,out so,out se);
   res.ExitCode=code;res.StandardError=se??"";
   foreach(string raw in (so??"").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
    string[] p=raw.Split('\t');
    if(p[0]=="EXTRACT")res.OkCount++;
    else if(p[0]=="SKIP"){res.SkippedCount++;res.SkippedNames.Add(p.Length>2?DecodeB64(p[2]):"?");}
    else if(p[0]=="ERROR"){
     res.FailedCount++;
     string name=p.Length>2?DecodeB64(p[2]):"?";
     res.Errors.Add(name+": "+(p.Length>3?p[3]:""));
    }else if(p[0]=="RESULT"&&p.Length>=5){
     int ok,failed,skipped;long bytes;
     if(!Int32.TryParse(p[1],out ok)||!Int32.TryParse(p[2],out failed)||!Int32.TryParse(p[3],out skipped)||!Int64.TryParse(p[4],out bytes)||ok<0||failed<0||skipped<0||bytes<0)throw new IOException("GARbro 结果格式错误");
     res.OkCount=ok;res.FailedCount=failed;res.SkippedCount=skipped;res.WrittenBytes=bytes;
    }
   }
   if(code!=0&&res.Errors.Count==0)res.Errors.Add(FirstNonEmptyLine(se+so,"GARbro 返回码 "+code));
   return res;
  }finally{
   if(entriesFile!=null)try{File.Delete(entriesFile);}catch{}
  }
 }

 public static byte[] ReadGarbroEntryData(string archivePath,string entryPath,string scheme){
  if(!ArchiveWorkshopCore.IsSafeMemberPath(entryPath))throw new IOException("条目路径不安全，拒绝读取："+entryPath);
  string temp=Path.Combine(Path.GetTempPath(),"vnt-gar-prev-"+Guid.NewGuid().ToString("N"));
  try{
   Directory.CreateDirectory(temp);
   var r=ExtractGarbro(archivePath,temp,scheme??"",new List<string>{entryPath},300000);
   if(r.OkCount<1)throw new IOException("GARbro 读取条目失败："+(r.Errors.Count>0?String.Join("; ",r.Errors.Take(2).ToArray()):FirstNonEmptyLine(r.StandardError,"未产出文件")));
   string target=Path.Combine(temp,entryPath.Replace('/',Path.DirectorySeparatorChar));
   if(File.Exists(target))return ReadPreview(target);
   foreach(string f in Directory.GetFiles(temp,"*",SearchOption.AllDirectories)){
    string rel=f.Substring(temp.Length).TrimStart('\\').Replace('\\','/');
    if(String.Equals(rel,entryPath,StringComparison.OrdinalIgnoreCase))return ReadPreview(f);
   }
   throw new IOException("GARbro 未产出条目："+entryPath);
  }finally{try{Directory.Delete(temp,true);}catch{}}
 }

 /// <summary>Run GARbro's heuristic probe on the first 240 display-order schemes.</summary>
 public static GarAttemptResult AttemptGarbro(string archivePath,IList<string> candidateSchemes,Action<int,int,string,int> onProbe,CancellationToken ct){
  if(String.IsNullOrEmpty(archivePath)||!File.Exists(archivePath))throw new IOException("找不到归档："+archivePath);
  if(candidateSchemes==null||candidateSchemes.Count==0)throw new IOException("候选方案为空。");
  string bridge=GarbroBridgePath;string engine=GarbroDir;
  if(bridge==null||engine==null)throw new IOException("未找到 GARbro 运行时。");
  string candFile=Path.Combine(Path.GetTempPath(),"vnt-gar-cand-"+Guid.NewGuid().ToString("N")+".txt");
  File.WriteAllLines(candFile,candidateSchemes.ToArray(),new UTF8Encoding(false));
  var res=new GarAttemptResult();
  Process p=null;
  try{
   var psi=new ProcessStartInfo{
    FileName=bridge,Arguments="--engine "+Quote(engine)+" attempt "+Quote(archivePath)+" "+Quote(candFile),
    UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
    StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,WorkingDirectory=Path.GetDirectoryName(bridge)
   };
    p=new Process{StartInfo=psi};
   p.Start();
   using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct))
   using(deadline.Token.Register(delegate{try{p.Kill();}catch{}})){
   deadline.CancelAfter(300000);
   Task<string> errTask=Drain(p.StandardError);
   int total=candidateSchemes.Count;
   string line;
   while((line=p.StandardOutput.ReadLine())!=null){
    if(ct.IsCancellationRequested){try{p.Kill();}catch{};res.Cancelled=true;break;}
    string[] parts=line.Split('\t');
    if(parts[0]=="PROBE"&&parts.Length>=5){
     int idx;int score;
     if(Int32.TryParse(parts[1],out idx)&&Int32.TryParse(parts[2],out score)){
      res.Probed=Math.Max(res.Probed,idx+1);
      string nm=parts[4];
      try{nm=DecodeB64(parts[4]);}catch{}
      if(onProbe!=null)onProbe(idx+1,total,nm,score);
     }
    }else if(parts[0]=="BEST"&&parts.Length>=2){
     int sc;if(Int32.TryParse(parts[1],out sc))res.Score=sc;
     if(res.Score>0&&parts.Length>=3&&parts[2].Length>0){try{res.Scheme=DecodeB64(parts[2]);}catch{}}
    }else if(parts[0]=="ERROR"){
     res.Error=String.Join("\t",parts.Skip(1).ToArray());
    }
   }
   p.WaitForExit();
   if(ct.IsCancellationRequested)res.Cancelled=true;
   else if(deadline.IsCancellationRequested)throw new TimeoutException("试探超时");
   if(res.Cancelled)res.Error="已取消自动试探";
   else if(res.Score<=0||String.IsNullOrEmpty(res.Scheme)){
    if(String.IsNullOrEmpty(res.Error))res.Error=FirstNonEmptyLine(errTask.Result,"自动试探未找到可用方案");
   }
   return res;
   }
  }finally{
   if(p!=null){try{if(!p.HasExited)p.Kill();}catch{}p.Dispose();}
   try{File.Delete(candFile);}catch{}
  }
 }

 public static int RepackXp3WithEncryption(string sourceDir,string targetXp3,Xp3RepackOptions opts){
  string exe=KrkrXp3Path;
  if(exe==null)throw new IOException("找不到 XP3 加密重打包组件 krkrxp3.exe。请确认 runtime\\krkrxp3 存在。");
  string enc=NormalizeEncryption(opts==null?null:opts.Encryption);
  if(enc=="none")throw new IOException("无加密 XP3 应使用内置打包器。");
  var sb=new StringBuilder();
  sb.Append("-m repack -e ").Append(Quote(enc));
  if(opts.Flatten)sb.Append(" --flatten");
  if(opts.SaveTimestamps)sb.Append(" --save-timestamps");
  if(opts.OmitPathTerminators)sb.Append(" --omit-path-terminators");
  sb.Append(" ").Append(Quote(sourceDir)).Append(" ").Append(Quote(targetXp3));
  string so,se;
  int code=RunProcess(exe,sb.ToString(),null,null,1800000,out so,out se);
  if(code!=0||!File.Exists(targetXp3)){
   try{if(File.Exists(targetXp3))File.Delete(targetXp3);}catch{}
   string msg=FirstNonEmptyLine(se+so,"krkrxp3 返回码 "+code);
   throw new IOException("XP3 加密重打包失败："+msg);
  }
  return Directory.GetFiles(sourceDir,"*",SearchOption.AllDirectories).Length;
 }

 // Saku Saku 的 patch.xp3 属于 KiriKiri Cx 加密包。把 UTF-16LE BOM 的
 // data\scenario 译文平铺成 patch2.xp3 时，必须沿用原包的 Cx scheme，
 // 否则游戏会跳过 patch2 或在 loadScenario 阶段报 ANSI 转换错误。
 public const string SakuCxScheme="Koi ga Saku Koro Sakura Doki";
 public static string GarbroCxRepackPath{
  get{
   return FirstFile(
    Env("VNTRANSLATE_GARBRO_CX_REPACK"),
    Path.Combine(BaseDir,"runtime","garbro-bridge","garbro_cx_repack.exe"),
    Path.Combine(BaseDir,"garbro-bridge","garbro_cx_repack.exe"));
  }
 }
 public static bool GarbroCxRepackAvailable{get{return GarbroCxRepackPath!=null&&GarbroDir!=null;}}

 public static int RepackXp3Cx(string sourceDir,string targetXp3,string scheme){
  string exe=GarbroCxRepackPath;
  if(exe==null)throw new IOException("找不到 GARbro Cx 加密重打包组件 garbro_cx_repack.exe。请确认 runtime\\garbro-bridge 存在。");
  string engine=GarbroDir;
  if(engine==null)throw new IOException("找不到 GARbro 运行时（GameRes.dll / GameData\\Formats.dat）。");
  if(String.IsNullOrEmpty(scheme))scheme=SakuCxScheme;
  string so,se;
  int code=RunProcess(exe,Quote(engine)+" "+Quote(sourceDir)+" "+Quote(targetXp3)+" "+Quote(scheme),null,null,1800000,out so,out se);
  if(code!=0||!File.Exists(targetXp3)){
   try{if(File.Exists(targetXp3))File.Delete(targetXp3);}catch{}
   string msg=FirstNonEmptyLine(so+se,"garbro_cx_repack 返回码 "+code);
   throw new IOException("XP3 Cx 加密重打包失败："+msg);
  }
  return Directory.GetFiles(sourceDir,"*",SearchOption.AllDirectories).Length;
 }

 public static List<GarWritableFormat> LoadGarbroWritableFormats(bool refresh){
  if(!refresh&&cachedWritableFormats!=null)return cachedWritableFormats;
  if(!GarbroAvailable)throw new IOException("未找到内置 GARbro 运行时。请确认 runtime\\GARbro 与 runtime\\garbro-bridge 存在。");
  string so,se;
  int code=RunBridge("writable-formats",60000,out so,out se);
  var list=new List<GarWritableFormat>();
  foreach(string raw in (so??"").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
   string[] p=raw.Split('\t');
   if(p.Length>=4&&p[0]=="FORMAT"){
    list.Add(new GarWritableFormat{
     Tag=p[1],Extensions=p[2],RequiresParams=p[3]=="1",Note=p.Length>=5?p[4]:""
    });
   }
  }
  if(list.Count==0||code!=0)throw new IOException("无法读取 GARbro 可写归档格式列表："+FirstNonEmptyLine(se+so,"返回码 "+code));
  cachedWritableFormats=list;
  return list;
 }

 static void ValidateRepackPaths(string sourceDir,string targetPath){
  if(String.IsNullOrWhiteSpace(sourceDir))throw new IOException("请指定源打包目录。");
  PatchWorkbench.RejectReparseChain(sourceDir);
  string srcFull=PatchWorkbench.CanonicalizePath(sourceDir);
  if(!Directory.Exists(srcFull))throw new IOException("源打包目录不存在："+srcFull);
  if(String.IsNullOrWhiteSpace(targetPath))throw new IOException("请指定输出归档路径。");
  PatchWorkbench.RejectReparseChain(targetPath);
  string dstFull=PatchWorkbench.CanonicalizePath(targetPath);
  if(PatchWorkbench.IsUnderDirectory(dstFull,srcFull))throw new IOException("输出归档不能位于源打包目录内。");
  if(Directory.Exists(dstFull))throw new IOException("输出路径是已存在的目录，请指定新文件名："+dstFull);
  if(File.Exists(dstFull))throw new IOException("输出文件已存在，请指定新文件名："+dstFull);
 }

 internal static List<string> ExtractBridgeWarnings(string stderr){
  var list=new List<string>();
  foreach(string raw in (stderr??"").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
   if(raw.StartsWith("WARN\t",StringComparison.Ordinal))list.Add(raw.Substring(5).Trim());
  }
  return list;
 }

 internal static int ParseBridgeRepackCount(string stdout,string stderr,int code,string targetPath,string label,out List<string> warnings){
  warnings=ExtractBridgeWarnings(stderr);
  int doneCount=0,count=0;
  long reportedSize=-1;
  string reportedPath=null,err=null;
  foreach(string raw in (stdout??"").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
   string[] p=raw.Split('\t');
   if(p[0]=="DONE"){
    doneCount++;
    if(p.Length<4||!Int64.TryParse(p[1],out reportedSize)||!Int32.TryParse(p[2],out count)||count<=0||reportedSize<=0)
     throw new IOException(label+" 失败：桥接完成协议无效。");
    try{reportedPath=DecodeB64(p[3]);}catch{throw new IOException(label+" 失败：桥接返回路径编码无效。");}
    if(String.IsNullOrWhiteSpace(reportedPath))throw new IOException(label+" 失败：桥接返回输出路径为空。");
   }else if(p[0]=="ERROR")err=String.Join("\t",p.Skip(1).ToArray());
  }
  if(code!=0||err!=null){
   string msg=err!=null?err:FirstNonEmptyLine(stderr+stdout,label+" 返回码 "+code);
   throw new IOException(label+" 失败："+msg);
  }
  if(doneCount!=1||!File.Exists(targetPath))
   throw new IOException(label+" 失败：未收到唯一的完成确认或目标文件缺失。");
  string fullTarget=PatchWorkbench.CanonicalizePath(targetPath);
  if(!String.Equals(PatchWorkbench.CanonicalizePath(reportedPath),fullTarget,StringComparison.OrdinalIgnoreCase))
   throw new IOException(label+" 失败：返回输出路径与目标不一致。");
  long actualSize=new FileInfo(fullTarget).Length;
  if(actualSize!=reportedSize)
   throw new IOException(label+" 失败：输出文件大小校验不一致（"+actualSize+" vs "+reportedSize+"）。");
  return count;
 }

 static string CleanupRepackArtifacts(string dstFull,string tmpOut,string stageDir,bool removeTarget,DateTime startedUtc,bool hadDoneForTarget){
  var leftover=new List<string>();
  if(removeTarget&&!String.IsNullOrEmpty(dstFull)){
   try{
    if(File.Exists(dstFull)&&(File.GetAttributes(dstFull)&FileAttributes.ReparsePoint)==0){
     bool safeOwned=hadDoneForTarget||File.GetCreationTimeUtc(dstFull)>=startedUtc;
     if(safeOwned)File.Delete(dstFull);
     else leftover.Add(dstFull+"（疑似外部并发创建，已保留未删除）");
    }
   }catch{leftover.Add(dstFull);}
  }
  if(!String.IsNullOrEmpty(tmpOut)){
   try{
    if(File.Exists(tmpOut)&&(File.GetAttributes(tmpOut)&FileAttributes.ReparsePoint)==0)File.Delete(tmpOut);
   }catch{leftover.Add(tmpOut);}
  }
  if(!String.IsNullOrEmpty(stageDir)){
   try{
    if(Directory.Exists(stageDir)&&(File.GetAttributes(stageDir)&FileAttributes.ReparsePoint)==0)Directory.Delete(stageDir,true);
   }catch{leftover.Add(stageDir);}
  }
  return leftover.Count==0?"":("（⚠ 残留未清理，请手动检查："+String.Join("；",leftover.ToArray())+"）");
 }

 static bool DoneTargetsPath(string stdout,string dstFull){
  if(String.IsNullOrEmpty(stdout)||String.IsNullOrEmpty(dstFull))return false;
  string fullTarget=PatchWorkbench.CanonicalizePath(dstFull);
  foreach(string raw in stdout.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
   string[] p=raw.Split('\t');
   if(p[0]=="DONE"&&p.Length>=4){
    try{
     string dec=DecodeB64(p[3]);
     if(!String.IsNullOrWhiteSpace(dec)&&String.Equals(PatchWorkbench.CanonicalizePath(dec),fullTarget,StringComparison.OrdinalIgnoreCase))return true;
    }catch{}
   }
  }
  return false;
 }

 static int ExecuteBridgeRepack(string commandArgs,string dstFull,string tmpOut,string stageDir,string label,out List<string> warnings){
  warnings=new List<string>();
  DateTime startedUtc=DateTime.UtcNow.AddSeconds(-2);
  string lastStdout="";
  try{
   string so,se;
   int code=RunBridge(commandArgs,1800000,out so,out se);
   lastStdout=so;
   int count=ParseBridgeRepackCount(so,se,code,dstFull,label,out warnings);
   string cleanErr=CleanupRepackArtifacts(null,tmpOut,stageDir,false,startedUtc,false);
   if(String.IsNullOrEmpty(cleanErr)){
    if(!Directory.Exists(stageDir))warnings.RemoveAll(w=>w.StartsWith("清理暂存目录失败",StringComparison.Ordinal));
    if(!File.Exists(tmpOut))warnings.RemoveAll(w=>w.StartsWith("清理临时文件失败",StringComparison.Ordinal));
   }else{
    warnings.Add(cleanErr.Trim('（','）'));
   }
   return count;
  }catch(Exception ex){
   bool doneForTarget=DoneTargetsPath(lastStdout,dstFull);
   string cleanErr=CleanupRepackArtifacts(dstFull,tmpOut,stageDir,true,startedUtc,doneForTarget);
   if(cleanErr.Length>0)throw new IOException(ex.Message+" "+cleanErr,ex);
   throw;
  }
 }

 public static int RepackXp3WithGarbroScheme(string sourceDir,string targetXp3,string scheme,Xp3RepackOptions opts){
  List<string> ignored;
  return RepackXp3WithGarbroScheme(sourceDir,targetXp3,scheme,opts,out ignored);
 }

 public static int RepackXp3WithGarbroScheme(string sourceDir,string targetXp3,string scheme,Xp3RepackOptions opts,out List<string> warnings){
  warnings=new List<string>();
  ValidateRepackPaths(sourceDir,targetXp3);
  if(!GarbroAvailable)throw new IOException("未找到内置 GARbro 运行时。请确认 runtime\\GARbro 与 runtime\\garbro-bridge 存在。");
  string srcFull=PatchWorkbench.CanonicalizePath(sourceDir);
  string dstFull=PatchWorkbench.CanonicalizePath(targetXp3);
  string reqScheme=(scheme??"").Trim();
  if(reqScheme.Length==0)reqScheme="none";
  bool flatten=opts!=null&&opts.Flatten;
  bool compressIndex=opts==null||opts.CompressIndex;
  bool compressContents=opts!=null&&opts.CompressContents;
  string token=Guid.NewGuid().ToString("N");
  string stageDir=Path.Combine(Path.GetTempPath(),"vnt-stage-"+token);
  string tmpOut=dstFull+".vnt-"+token+".tmp";
  var sb=new StringBuilder();
  sb.Append("repack-xp3 ").Append(Quote(srcFull)).Append(" ").Append(Quote(dstFull)).Append(" ").Append(Quote(reqScheme));
  if(flatten)sb.Append(" --flatten");
  if(!compressIndex)sb.Append(" --no-compress-index");
  if(compressContents)sb.Append(" --compress-contents");
  sb.Append(" --stage-dir ").Append(Quote(stageDir)).Append(" --tmp-out ").Append(Quote(tmpOut));
  return ExecuteBridgeRepack(sb.ToString(),dstFull,tmpOut,stageDir,"GARbro XP3 方案重打包",out warnings);
 }

 public static int RepackGenericArchive(string tag,string sourceDir,string targetArc,bool flatten){
  List<string> ignored;
  return RepackGenericArchive(tag,sourceDir,targetArc,flatten,out ignored);
 }

 public static int RepackGenericArchive(string tag,string sourceDir,string targetArc,bool flatten,out List<string> warnings){
  warnings=new List<string>();
  ValidateRepackPaths(sourceDir,targetArc);
  if(!GarbroAvailable)throw new IOException("未找到内置 GARbro 运行时。请确认 runtime\\GARbro 与 runtime\\garbro-bridge 存在。");
  if(String.IsNullOrWhiteSpace(tag))throw new ArgumentException("归档格式标签不能为空。");
  string srcFull=PatchWorkbench.CanonicalizePath(sourceDir);
  string dstFull=PatchWorkbench.CanonicalizePath(targetArc);
  string token=Guid.NewGuid().ToString("N");
  string stageDir=Path.Combine(Path.GetTempPath(),"vnt-stage-"+token);
  string tmpOut=dstFull+".vnt-"+token+".tmp";
  var sb=new StringBuilder();
  sb.Append("repack-arc ").Append(Quote(tag.Trim())).Append(" ").Append(Quote(srcFull)).Append(" ").Append(Quote(dstFull));
  if(flatten)sb.Append(" --flatten");
  sb.Append(" --stage-dir ").Append(Quote(stageDir)).Append(" --tmp-out ").Append(Quote(tmpOut));
  return ExecuteBridgeRepack(sb.ToString(),dstFull,tmpOut,stageDir,"GARbro 归档重打包（"+tag.Trim()+"）",out warnings);
 }
}
