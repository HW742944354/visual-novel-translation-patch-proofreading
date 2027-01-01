using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public class ArchiveSegment {
 public bool IsCompressed;
 public ulong Offset;
 public ulong UncompressedSize;
 public ulong CompressedSize;
}

public class ArchiveEntryItem {
 public int Index {get;set;}
 public int ZipIndex {get;set;}
 public string Path {get;set;}
 public string DisplayName {get;set;}
 public string Extension {get;set;}
 public long UncompressedSize {get;set;}
 public long CompressedSize {get;set;}
 public bool IsEncrypted {get;set;}
 public long TimestampMs {get;set;}
 public uint Adler32 {get;set;}
 public List<ArchiveSegment> Segments=new List<ArchiveSegment>();
 public string FormatKind="XP3";
 public string SizeText {get{return ArchiveWorkshopCore.HumanSize(UncompressedSize);}}
 public string PackedText {get{return ArchiveWorkshopCore.HumanSize(CompressedSize);}}
 public string FlagText {get{return IsEncrypted?("加密 · "+(FormatKind=="GARBRO"?"GARbro":"XP3")):FormatKind=="ZIP"?"未标加密":FormatKind=="GARBRO"?"—":"明文";}}
 public string TimeText {get{return ArchiveWorkshopCore.FormatTimestamp(TimestampMs);}}
}

public class ArchiveExtractOutcome {
 public List<string> Written=new List<string>();
 public List<string> SkippedEncrypted=new List<string>();
 public List<string> Errors=new List<string>();
}

public class Xp3RepackOptions {
 public bool Flatten;
 public bool SaveTimestamps;
 public bool OmitPathTerminators=true;
 public string Encryption="none";
 public bool CompressIndex=true;
 public bool CompressContents=false;
}

public static class ArchiveWorkshopCore {
 public static readonly byte[] Xp3Signature={0x58,0x50,0x33,0x0D,0x0A,0x20,0x0A,0x1A,0x8B,0x67,0x01};
 const byte IndexContinue=0x80;
 const byte IndexCompressed=0x01;
 const byte IndexUncompressed=0x00;
 const uint FileIsEncrypted=1u<<31;
 const long MaxIndexBytes=128L*1024*1024;
 const long MaxEntryBytes=128L*1024*1024;
 const int MaxComponentBytes=240;
 const int MaxArchivePathChars=1024;

 static readonly string[] ProtectedMarkers={
  "This is a protected archive",
  "Warning! Extracting this archive",
  "著作者はこのアーカイブ",
  "正規の利用方法以外",
  "著作者の権利を侵害"
 };

 static readonly HashSet<string> TextExts=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
  "txt","ks","tjs","json","csv","xml","ini","cfg","conf","md","log","yaml","yml","html","htm","asd","rpy","tsv"
 };
 static readonly HashSet<string> ImageExts=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
  "png","jpg","jpeg","bmp","gif","ico"
 };

 public static bool IsTextExt(string ext){return TextExts.Contains((ext??"").TrimStart('.'));}
 public static bool IsImageExt(string ext){return ImageExts.Contains((ext??"").TrimStart('.'));}

 public static string HumanSize(long n){
  if(n<0)return "—";
  if(n<1024)return n+" B";
  double v=n/1024.0;
  if(v<1024)return v.ToString("0.0")+" KB";
  v/=1024.0;
  if(v<1024)return v.ToString("0.0")+" MB";
  return (v/1024.0).ToString("0.00")+" GB";
 }

 public static string FormatTimestamp(long ms){
  if(ms<=0)return "";
  try{
   var epoch=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
   return epoch.AddMilliseconds(ms).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
  }catch{return "";}
 }

 public static uint ComputeAdler32(byte[] data,int offset,int length){
  const uint Mod=65521;
  uint a=1,b=0;
  int end=offset+length;
  for(int i=offset;i<end;i++){
   a+=data[i];if(a>=Mod)a-=Mod;
   b+=a;if(b>=Mod)b-=Mod;
  }
  return (b<<16)|a;
 }

 public static uint ComputeAdler32(byte[] data){return ComputeAdler32(data,0,data.Length);}

 public static bool IsProtectedMarker(string name){
  if(String.IsNullOrEmpty(name))return false;
  string norm=name.Replace('\\','/');
  int slash=norm.LastIndexOf('/');
  string baseName=slash>=0?norm.Substring(slash+1):norm;
  foreach(var m in ProtectedMarkers)if(baseName.IndexOf(m,StringComparison.OrdinalIgnoreCase)>=0)return true;
  return false;
 }

 static readonly HashSet<string> ReservedDeviceNames=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
  "CON","PRN","AUX","NUL",
  "COM1","COM2","COM3","COM4","COM5","COM6","COM7","COM8","COM9",
  "LPT1","LPT2","LPT3","LPT4","LPT5","LPT6","LPT7","LPT8","LPT9"
 };
 static bool IsReservedDeviceName(string part){
  int dot=part.IndexOf('.');
  string stem=(dot>=0?part.Substring(0,dot):part).TrimEnd(' ');
  return ReservedDeviceNames.Contains(stem);
 }
 public static string[] SafeMemberParts(string name){
  if(String.IsNullOrEmpty(name))throw new IOException("空路径");
  string raw=name.Replace('\\','/');
  if(raw.StartsWith("/",StringComparison.Ordinal))throw new IOException("危险路径（绝对路径）");
  if(raw.Length>1&&raw[1]==':')throw new IOException("危险路径（包含驱动器）");
  if(raw.IndexOf('\0')>=0)throw new IOException("危险路径（包含 NUL）");
  var parts=new List<string>();
  foreach(string part in raw.Split('/')){
   if(part==""||part==".")continue;
   if(part=="..")throw new IOException("危险路径（包含 ..）");
   if(part.IndexOf(':')>=0||part.IndexOfAny(Path.GetInvalidFileNameChars())>=0)throw new IOException("路径包含非法字符");
   if(part.TrimEnd(' ','.')!=part)throw new IOException("路径包含非法尾部字符");
   if(IsReservedDeviceName(part))throw new IOException("路径包含保留设备名");
   if(Encoding.UTF8.GetByteCount(part)>MaxComponentBytes)throw new IOException("路径组件过长，已跳过");
   parts.Add(part);
  }
  if(parts.Count==0)throw new IOException("空路径");
  string norm=String.Join("/",parts);
  if(norm.Length>MaxArchivePathChars)throw new IOException("归档路径过长，已跳过");
  if(IsProtectedMarker(norm))throw new IOException("版权保护提示条目，拒绝提取");
  return parts.ToArray();
 }

 public static bool IsSafeMemberPath(string name){
  try{SafeMemberParts(name);return true;}catch{return false;}
 }

 public static string SafeBatchSubdir(string outRoot,string archivePath){
  string stem=Path.GetFileNameWithoutExtension(archivePath??"");
  if(String.IsNullOrWhiteSpace(stem)||stem=="."||stem==".."||stem.IndexOfAny(Path.GetInvalidFileNameChars())>=0||stem.TrimEnd(' ','.')!=stem)
   throw new IOException("归档文件名无法安全映射为子目录："+stem);
  string[] parts=SafeMemberParts(stem);
  if(parts.Length!=1)throw new IOException("归档子目录名非法："+stem);
  string rootFull=Path.GetFullPath(outRoot);
  string sub=Path.GetFullPath(Path.Combine(rootFull,parts[0]));
  if(!PatchWorkbench.IsUnderDirectory(sub,rootFull))throw new IOException("批量解包目标子目录越界："+sub);
  PatchWorkbench.RejectReparseChain(sub);
  return sub;
 }

 public static byte[] ZlibDecompress(byte[] input,int expectedSize){
  if(input==null||input.Length<6)throw new IOException("zlib 数据过短");
  byte cmf=input[0],flg=input[1];
  int cm=cmf&0x0F,cinfo=(cmf>>4)&0x0F;
  if(cm!=8||cinfo>7||((cmf*256+flg)%31)!=0||(flg&0x20)!=0)throw new IOException("无效 zlib 头部");
  using(var ms=new MemoryStream(input,2,input.Length-6))
  using(var ds=new DeflateStream(ms,CompressionMode.Decompress))
  using(var outMs=new MemoryStream()){
   byte[] buf=new byte[65536];
   int n;long total=0;
   while((n=ds.Read(buf,0,buf.Length))>0){
    total+=n;
    if(total>MaxEntryBytes||(expectedSize>=0&&total>expectedSize))throw new IOException("解压结果超过预期大小");
    outMs.Write(buf,0,n);
   }
   byte[] result=outMs.ToArray();
   if(expectedSize>=0&&result.Length!=expectedSize)throw new IOException("解压大小不匹配");
   uint expectedAdler=((uint)input[input.Length-4]<<24)|((uint)input[input.Length-3]<<16)|((uint)input[input.Length-2]<<8)|(uint)input[input.Length-1];
   if(ComputeAdler32(result)!=expectedAdler)throw new IOException("zlib Adler-32 校验失败");
   return result;
  }
 }

 public static byte[] ZlibCompress(byte[] input){
  using(var outMs=new MemoryStream()){
   outMs.WriteByte(0x78);
   outMs.WriteByte(0x9C);
   using(var ds=new DeflateStream(outMs,CompressionLevel.Optimal,true)){
    ds.Write(input,0,input.Length);
   }
   uint adler=ComputeAdler32(input);
   outMs.WriteByte((byte)((adler>>24)&0xFF));
   outMs.WriteByte((byte)((adler>>16)&0xFF));
   outMs.WriteByte((byte)((adler>>8)&0xFF));
   outMs.WriteByte((byte)(adler&0xFF));
   return outMs.ToArray();
  }
 }

 // KiriKiri2 built-in text obfuscation/compression (FE FE 00/01/02 FF FE, zero game key).
 public static byte[] DescrambleKirikiriText(byte[] data){
  if(data==null||data.Length<5||data[0]!=0xFE||data[1]!=0xFE||data[3]!=0xFF||data[4]!=0xFE)return null;
  byte mode=data[2];
  byte[] utf16;
  int bodyLen=data.Length-5;
  if(mode==0){
   if((bodyLen%2)!=0)throw new IOException("scrambled UTF-16 长度异常");
   utf16=new byte[bodyLen];
   Buffer.BlockCopy(data,5,utf16,0,bodyLen);
   for(int i=0;i<utf16.Length;i+=2){
    if(utf16[i+1]==0&&utf16[i]<0x20)continue;
    utf16[i+1]^=(byte)(utf16[i]&0xFE);
    utf16[i]^=1;
   }
  }else if(mode==1){
   if((bodyLen%2)!=0)throw new IOException("scrambled UTF-16 长度异常");
   utf16=new byte[bodyLen];
   Buffer.BlockCopy(data,5,utf16,0,bodyLen);
   for(int i=0;i<utf16.Length;i+=2){
    ushort c=(ushort)(utf16[i]|(utf16[i+1]<<8));
    c=(ushort)(((c&0xAAAA)>>1)|((c&0x5555)<<1));
    utf16[i]=(byte)(c&0xFF);
    utf16[i+1]=(byte)((c>>8)&0xFF);
   }
  }else if(mode==2){
   if(bodyLen<16)throw new IOException("压缩文本头不完整");
   ulong compLen=BitConverter.ToUInt64(data,5);
   ulong rawLen=BitConverter.ToUInt64(data,13);
   if(compLen>(ulong)(bodyLen-16)||rawLen>(ulong)MaxEntryBytes)throw new IOException("压缩文本长度越界");
   byte[] zbuf=new byte[(int)compLen];
   Buffer.BlockCopy(data,21,zbuf,0,(int)compLen);
   utf16=ZlibDecompress(zbuf,(int)rawLen);
  }else{
   throw new IOException("不支持的 KiriKiri 文本编码模式："+mode);
  }
  string s=Encoding.Unicode.GetString(utf16);
  return new UTF8Encoding(false).GetBytes(s);
 }

 static byte[] ReadExact(Stream s,int count){
  if(count<0||count>MaxIndexBytes)throw new IOException("块大小无效或过大");
  byte[] buf=new byte[count];
  int got=0;
  while(got<count){
   int n=s.Read(buf,got,count-got);
   if(n<=0)throw new IOException("归档数据意外截断");
   got+=n;
  }
  return buf;
 }

 static ushort ReadU16(byte[] b,int limit,ref int pos){
  if(limit-pos<2)throw new IOException("索引数据截断");
  ushort v=BitConverter.ToUInt16(b,pos);pos+=2;return v;
 }
 static uint ReadU32(byte[] b,int limit,ref int pos){
  if(limit-pos<4)throw new IOException("索引数据截断");
  uint v=BitConverter.ToUInt32(b,pos);pos+=4;return v;
 }
 static ulong ReadU64(byte[] b,int limit,ref int pos){
  if(limit-pos<8)throw new IOException("索引数据截断");
  ulong v=BitConverter.ToUInt64(b,pos);pos+=8;return v;
 }
 static string ReadTag(byte[] b,int limit,ref int pos){
  if(limit-pos<4)throw new IOException("索引数据截断");
  string t=Encoding.ASCII.GetString(b,pos,4);pos+=4;return t;
 }

 static string ReadSizedUtf16Path(byte[] b,int limit,ref int pos,ulong chunkSize,ulong fixedSize,ushort charLen){
  ulong expected=(ulong)charLen*2;
  bool terminated;
  if(chunkSize==fixedSize+expected)terminated=false;
  else if(chunkSize==fixedSize+expected+2)terminated=true;
  else throw new IOException("路径块长度不合法");
  if(expected>(ulong)(limit-pos))throw new IOException("路径块越界");
  string name=Encoding.Unicode.GetString(b,pos,(int)expected).TrimEnd('\0');
  pos+=(int)expected;
  if(terminated){if(limit-pos<2)throw new IOException("终止符越界");pos+=2;}
  return name;
 }

 public static byte[] ReadRawXp3Index(string archivePath){
  PatchWorkbench.RejectReparseChain(archivePath);
  using(var fs=File.OpenRead(archivePath)){
   long fileLen=fs.Length;
   byte[] sig=ReadExact(fs,Xp3Signature.Length);
   for(int i=0;i<Xp3Signature.Length;i++)if(sig[i]!=Xp3Signature[i])throw new IOException("不是标准 XP3 归档（文件头不匹配）");
   ulong offset=BitConverter.ToUInt64(ReadExact(fs,8),0);
   if(offset==0||offset>=(ulong)fileLen)throw new IOException("XP3 索引偏移无效");
   int hops=0;
   while(true){
    if(++hops>16)throw new IOException("续索引链过深");
    fs.Seek((long)offset,SeekOrigin.Begin);
    int flag=fs.ReadByte();
    if(flag<0)throw new IOException("无法读取索引标志");
    if(flag==IndexContinue){
     ulong stubSize=BitConverter.ToUInt64(ReadExact(fs,8),0);
     if(stubSize!=0)throw new IOException("不支持非空续索引块");
     offset=BitConverter.ToUInt64(ReadExact(fs,8),0);
     if(offset==0||offset>=(ulong)fileLen)throw new IOException("续索引偏移越界");
     continue;
    }
    if(flag==IndexCompressed){
     byte[] sz=ReadExact(fs,16);
     ulong comp=BitConverter.ToUInt64(sz,0);
     ulong uncomp=BitConverter.ToUInt64(sz,8);
     if(comp>(ulong)MaxIndexBytes||uncomp>(ulong)MaxIndexBytes)throw new IOException("索引过大，拒绝加载");
     byte[] cdata=ReadExact(fs,(int)comp);
     return ZlibDecompress(cdata,(int)uncomp);
    }
    if(flag==IndexUncompressed){
     ulong sz=BitConverter.ToUInt64(ReadExact(fs,8),0);
     if(sz>(ulong)MaxIndexBytes)throw new IOException("索引过大，拒绝加载");
     return ReadExact(fs,(int)sz);
    }
    throw new IOException("未知的 XP3 索引标志：0x"+flag.ToString("X2"));
   }
  }
 }

 public static List<ArchiveEntryItem> ParseXp3Index(string archivePath){
  byte[] index=ReadRawXp3Index(archivePath);
  var entries=new List<ArchiveEntryItem>();
  int pos=0;
  while(pos<index.Length){
   if(index.Length-pos<12)throw new IOException("索引项头部截断");
   string firstTag=ReadTag(index,index.Length,ref pos);
   bool encChunk=false;string encPath=null;
   if(firstTag!="File"){
    ulong esz=ReadU64(index,index.Length,ref pos);
    if(esz<6||esz>(ulong)(index.Length-pos))throw new IOException("加密块越界");
    int eend=pos+(int)esz;
    encChunk=true;
    ReadU32(index,eend,ref pos);
    ushort elen=ReadU16(index,eend,ref pos);
    encPath=ReadSizedUtf16Path(index,eend,ref pos,esz,6,elen);
    pos=eend;
    if(index.Length-pos<12)throw new IOException("缺少 File 块");
    string fileTag=ReadTag(index,index.Length,ref pos);
    if(fileTag!="File")throw new IOException("缺少 File 块");
   }
   ulong fsz=ReadU64(index,index.Length,ref pos);
   if(fsz>(ulong)(index.Length-pos))throw new IOException("File 块越界");
   int fend=pos+(int)fsz;
   long ts=0;uint adler=0;bool infoEnc=false,seenInfo=false,seenSegm=false,seenAdlr=false;
   ulong infoUncomp=0,infoComp=0;
   string infoPath=null;
   var segs=new List<ArchiveSegment>();
   while(pos<fend){
    if(fend-pos<12)throw new IOException("File 子块头部截断");
    string tag=ReadTag(index,fend,ref pos);
    ulong csz=ReadU64(index,fend,ref pos);
    if(csz>(ulong)(fend-pos))throw new IOException("File 子块越界");
    int cend=pos+(int)csz;
    if(tag=="time"){
     if(csz!=8)throw new IOException("time 块长度不合法");
     ts=(long)ReadU64(index,cend,ref pos);
    }else if(tag=="adlr"){
     if(seenAdlr)throw new IOException("重复的 adlr 块");
     if(csz!=4)throw new IOException("adlr 块长度不合法");
     seenAdlr=true;adler=ReadU32(index,cend,ref pos);
    }else if(tag=="segm"){
     if(seenSegm)throw new IOException("重复的 segm 块");
     if((csz%28)!=0)throw new IOException("segm 块长度不合法");
     seenSegm=true;
     int cnt=(int)(csz/28);
     for(int i=0;i<cnt;i++){
      uint method=ReadU32(index,cend,ref pos);
      if(method!=0&&method!=1)throw new IOException("不支持的 segm 压缩方式："+method);
      ulong off=ReadU64(index,cend,ref pos);
      ulong ulen=ReadU64(index,cend,ref pos);
      ulong clen=ReadU64(index,cend,ref pos);
      segs.Add(new ArchiveSegment{IsCompressed=method==1,Offset=off,UncompressedSize=ulen,CompressedSize=clen});
     }
    }else if(tag=="info"){
     if(seenInfo)throw new IOException("重复的 info 块（拒绝歧义元数据）");
     if(csz<22)throw new IOException("info 块长度不合法");
     seenInfo=true;
     uint flags=ReadU32(index,cend,ref pos);
     if(flags!=0){
      if((flags&FileIsEncrypted)!=0)infoEnc=true;
      else throw new IOException("不支持的 info 标志位：0x"+flags.ToString("X8"));
     }
     infoUncomp=ReadU64(index,cend,ref pos);
     infoComp=ReadU64(index,cend,ref pos);
     ushort plen=ReadU16(index,cend,ref pos);
     infoPath=ReadSizedUtf16Path(index,cend,ref pos,csz,22,plen);
    }
    pos=cend;
   }
   if(!seenInfo||!seenSegm||infoPath==null||segs.Count==0)throw new IOException("File 块缺少 info 或 segm");
   ulong totU=0,totC=0;
   checked{
    foreach(var s in segs){totU+=s.UncompressedSize;totC+=s.CompressedSize;}
   }
   if(totU>long.MaxValue||totC>long.MaxValue)throw new IOException("条目大小溢出");
   if(!encChunk&&!infoEnc&&(totU!=infoUncomp||totC!=infoComp))throw new IOException("info 大小与 segm 汇总不一致："+infoPath);
   string path=((!String.IsNullOrEmpty(encPath)?encPath:infoPath)??"").Replace('\\','/');
   string ext=System.IO.Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
   if(entries.Count>=200000)throw new IOException("XP3 条目过多");
   entries.Add(new ArchiveEntryItem{
    Index=entries.Count,Path=path,DisplayName=path,Extension=ext,
    UncompressedSize=(long)totU,CompressedSize=(long)totC,IsEncrypted=encChunk||infoEnc,
    TimestampMs=ts,Adler32=adler,Segments=segs,FormatKind="XP3"
   });
  }
  return entries;
 }

 public static byte[] ReadXp3EntryData(string archivePath,ArchiveEntryItem entry,bool descramble){
  return ReadXp3EntryData(archivePath,entry,descramble,"none");
 }

 public static byte[] ReadXp3EntryData(string archivePath,ArchiveEntryItem entry,bool descramble,string encryption){
  if(entry==null)throw new ArgumentNullException("entry");
  string enc=ArchiveExternal.NormalizeEncryption(encryption);
  if(entry.IsEncrypted&&enc=="none")
   throw new IOException("检测到加密条目，请先在「XP3 加密方式」中选择对应方案（neko_vol0 / neko_vol0_steam / neko_vol1 / neko_vol1_steam），或使用 GARbro 方案库。");
  PatchWorkbench.RejectReparseChain(archivePath);
  using(var fs=File.OpenRead(archivePath))
  using(var ms=new MemoryStream()){
   long fileLen=fs.Length;
   long total=0;
   foreach(var seg in entry.Segments){
    if(seg.CompressedSize>(ulong)MaxEntryBytes||seg.UncompressedSize>(ulong)MaxEntryBytes)throw new IOException("条目超过大小限制");
    if(seg.Offset>(ulong)fileLen||seg.CompressedSize>(ulong)(fileLen-(long)seg.Offset))throw new IOException("分段偏移越界");
    fs.Seek((long)seg.Offset,SeekOrigin.Begin);
    byte[] raw=ReadExact(fs,(int)seg.CompressedSize);
    if(seg.IsCompressed)raw=ZlibDecompress(raw,(int)seg.UncompressedSize);
    else if(raw.Length!=(int)seg.UncompressedSize)throw new IOException("分段大小不一致");
    if(entry.IsEncrypted)DecryptXp3Segment(raw,entry.Adler32,enc);
    total+=raw.Length;
    if(total>MaxEntryBytes)throw new IOException("条目解压后过大");
    ms.Write(raw,0,raw.Length);
   }
   byte[] data=ms.ToArray();
   if(ComputeAdler32(data)!=entry.Adler32)throw new IOException("Adler-32 校验失败："+entry.Path);
   if(descramble){
    byte[] descrambled=DescrambleKirikiriText(data);
    if(descrambled!=null)data=descrambled;
   }
   return data;
  }
 }

 // Port of krkrxp3/pkg/xp3_encryption.go / KiriKiri 工坊 xp3_format.py::_xor_segment.
 // XP3 stores the plaintext Adler-32 in the index; the XOR key is derived from it.
 static void DecryptXp3Segment(byte[] data,uint adler,string encryption){
  uint master=0;byte secondary=0;bool xorFirst=false;
  switch(encryption){
   case "neko_vol1":master=0x1548E29C;secondary=0xD7;xorFirst=false;break;
   case "neko_vol1_steam":master=0x44528B87;secondary=0x23;xorFirst=false;break;
   case "neko_vol0":master=0x1548E29C;secondary=0xD7;xorFirst=true;break;
   case "neko_vol0_steam":master=0x44528B87;secondary=0x23;xorFirst=true;break;
   default:throw new IOException("不支持的 XP3 加密方式："+encryption);
  }
  if(data.Length==0)return;
  uint adlerKey=adler^master;
  byte xorKey=(byte)(((adlerKey>>24)^(adlerKey>>16)^(adlerKey>>8)^adlerKey)&0xFF);
  if(xorKey==0)xorKey=secondary;
  if(xorFirst){
   byte firstKey=(byte)(adlerKey&0xFF);
   if(firstKey==0)firstKey=(byte)(master&0xFF);
   data[0]^=firstKey;
  }
  for(int i=0;i<data.Length;i++)data[i]^=xorKey;
 }

 public static List<ArchiveEntryItem> ParseZipIndex(string archivePath){
  PatchWorkbench.RejectReparseChain(archivePath);
  var list=new List<ArchiveEntryItem>();
  using(var fs=File.OpenRead(archivePath))
  using(var zip=new ZipArchive(fs,ZipArchiveMode.Read)){
   for(int i=0;i<zip.Entries.Count;i++){
    var ze=zip.Entries[i];
    string norm=(ze.FullName??"").Replace('\\','/');
    if(norm.EndsWith("/",StringComparison.Ordinal))continue;
    string ext=System.IO.Path.GetExtension(norm).TrimStart('.').ToLowerInvariant();
    long ms=0;
    try{ms=(long)(ze.LastWriteTime.UtcDateTime-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalMilliseconds;}catch{}
    if(list.Count>=200000)throw new IOException("ZIP 条目过多");
    list.Add(new ArchiveEntryItem{
     Index=list.Count,ZipIndex=i,Path=norm,DisplayName=norm,Extension=ext,
     UncompressedSize=ze.Length,CompressedSize=ze.CompressedLength,IsEncrypted=false,
     TimestampMs=ms,Adler32=0,FormatKind="ZIP"
    });
   }
  }
  return list;
 }

 public static byte[] ReadZipEntryData(string archivePath,ArchiveEntryItem entry){
  PatchWorkbench.RejectReparseChain(archivePath);
  using(var fs=File.OpenRead(archivePath))
  using(var zip=new ZipArchive(fs,ZipArchiveMode.Read)){
   if(entry.ZipIndex<0||entry.ZipIndex>=zip.Entries.Count)throw new IOException("ZIP 条目索引无效："+entry.Path);
   var ze=zip.Entries[entry.ZipIndex];
   if(!String.Equals((ze.FullName??"").Replace('\\','/'),entry.Path,StringComparison.Ordinal))
    throw new IOException("ZIP 条目已变化，请重新打开归档："+entry.Path);
   if(ze.Length>MaxEntryBytes)throw new IOException("条目过大，拒绝读取");
   try{
    using(var s=ze.Open())
    using(var ms=new MemoryStream()){
     byte[] buf=new byte[65536];int n;long total=0;
     while((n=s.Read(buf,0,buf.Length))>0){
      total+=n;if(total>MaxEntryBytes)throw new IOException("解压结果超过大小限制");
      ms.Write(buf,0,n);
     }
      if(total!=ze.Length)throw new IOException("ZIP 长度不符");
     return ms.ToArray();
    }
   }catch(InvalidDataException ex){
    throw new IOException("无法读取该 ZIP 条目（可能已加密或使用不支持的压缩方式）："+ex.Message);
   }
  }
 }

 public static List<ArchiveEntryItem> LoadArchiveIndex(string archivePath,out string formatLabel){
  string ext=System.IO.Path.GetExtension(archivePath).ToLowerInvariant();
  if(ext==".xp3"){formatLabel="XP3 归档（只读）";return ParseXp3Index(archivePath);}
  if(ext==".zip"){formatLabel="ZIP 归档（只读）";return ParseZipIndex(archivePath);}
  throw new IOException("仅内置支持 .xp3 与 .zip；其他格式需 GARbro 运行时或方案库。");
 }

 public static byte[] ReadEntryData(string archivePath,ArchiveEntryItem entry,bool descramble){
  return ReadEntryData(archivePath,entry,descramble,"none");
 }

 public static byte[] ReadEntryData(string archivePath,ArchiveEntryItem entry,bool descramble,string encryption){
  if(entry.FormatKind=="ZIP")return ReadZipEntryData(archivePath,entry);
  if(entry.FormatKind=="GARBRO")return ArchiveExternal.ReadGarbroEntryData(archivePath,entry.Path,"");
  return ReadXp3EntryData(archivePath,entry,descramble,encryption);
 }

 public static ArchiveExtractOutcome ExtractEntries(string archivePath,IList<ArchiveEntryItem> entries,string outDir,bool descramble,Action<int,int,string> onProgress,CancellationToken ct){
  return ExtractEntries(archivePath,entries,outDir,descramble,false,"none",onProgress,ct);
 }
 public static ArchiveExtractOutcome ExtractEntries(string archivePath,IList<ArchiveEntryItem> entries,string outDir,bool descramble,bool allowOverwrite,Action<int,int,string> onProgress,CancellationToken ct){
  return ExtractEntries(archivePath,entries,outDir,descramble,allowOverwrite,"none",onProgress,ct);
 }
 public static ArchiveExtractOutcome ExtractEntries(string archivePath,IList<ArchiveEntryItem> entries,string outDir,bool descramble,bool allowOverwrite,string encryption,Action<int,int,string> onProgress,CancellationToken ct){
  ValidateBudget(entries);
  long remainingBytes=16L*1024*1024*1024;
  string enc=ArchiveExternal.NormalizeEncryption(encryption);
  var outcome=new ArchiveExtractOutcome();
  PatchWorkbench.RejectReparseChain(outDir);
  Directory.CreateDirectory(outDir);
  string outRoot=System.IO.Path.GetFullPath(outDir);
  string arcFull=System.IO.Path.GetFullPath(archivePath);
  for(int i=0;i<entries.Count;i++){
   if(ct.IsCancellationRequested){outcome.Errors.Add("已取消剩余条目");break;}
   var e=entries[i];
   if(onProgress!=null)onProgress(i+1,entries.Count,e.Path);
   if(e.IsEncrypted&&enc=="none"){outcome.SkippedEncrypted.Add(e.Path);continue;}
   try{
    string[] parts=SafeMemberParts(e.Path);
    string dest=System.IO.Path.GetFullPath(System.IO.Path.Combine(new[]{outRoot}.Concat(parts).ToArray()));
    if(!PatchWorkbench.IsUnderDirectory(dest,outRoot))throw new IOException("目标路径越界");
    if(String.Equals(dest,arcFull,StringComparison.OrdinalIgnoreCase))throw new IOException("拒绝覆盖源归档自身");
    // Validate every path segment beneath outRoot BEFORE creating directories or writing bytes.
    string probe=outRoot;
    for(int pi=0;pi<parts.Length;pi++){
     probe=System.IO.Path.Combine(probe,parts[pi]);
     if((Directory.Exists(probe)||File.Exists(probe))&&(File.GetAttributes(probe)&FileAttributes.ReparsePoint)!=0)
      throw new IOException("拒绝穿过重解析点/链接路径："+probe);
    }
    if(!allowOverwrite&&File.Exists(dest))throw new IOException("目标文件已存在（未启用覆盖）："+e.Path);
    byte[] data=ReadEntryData(archivePath,e,descramble,enc);
    if(data.LongLength>remainingBytes){outcome.Errors.Add("已达到 16 GB 解包上限");break;}
    remainingBytes-=data.LongLength;
    string parent=System.IO.Path.GetDirectoryName(dest);
    Directory.CreateDirectory(parent);
    PatchWorkbench.RejectReparseChain(dest);
    string tmp=dest+".tmp-"+Guid.NewGuid().ToString("N");
    try{
     using(var fs=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))fs.Write(data,0,data.Length);
     if(allowOverwrite&&File.Exists(dest))File.Replace(tmp,dest,null);else File.Move(tmp,dest);
    }finally{if(File.Exists(tmp))File.Delete(tmp);}
    outcome.Written.Add(e.Path);
   }catch(Exception ex){
    outcome.Errors.Add(e.Path+": "+ex.Message);
   }
  }
  return outcome;
 }

 public static void ExportManifestCsv(string outCsv,IList<ArchiveEntryItem> entries){
  PatchWorkbench.RejectReparseChain(outCsv);
  var sb=new StringBuilder();
  sb.AppendLine("Path,UncompressedSize,CompressedSize,Encrypted,Timestamp");
  foreach(var e in entries){
   string p=CsvSafe(e.Path);
   sb.AppendLine(p+","+e.UncompressedSize+","+e.CompressedSize+","+(e.IsEncrypted?"true":"false")+","+CsvSafe(e.TimeText));
  }
  File.WriteAllText(outCsv,sb.ToString(),new UTF8Encoding(true));
 }

 internal static void ValidateBudget(IList<ArchiveEntryItem> entries){
  if(entries.Count>200000)throw new IOException("归档条目过多");
  long remaining=16L*1024*1024*1024;
  foreach(var e in entries){
   if(e.UncompressedSize<0||e.UncompressedSize>remaining)throw new IOException("解包总量超过 16 GB 或长度无效");
   remaining-=e.UncompressedSize;
  }
 }
 static string CsvSafe(string s){
  s=s??"";
  if(System.Text.RegularExpressions.Regex.IsMatch(s,@"^\s*[=+@\-]|^[\t\r\n]"))s="'"+s;
  return "\""+s.Replace("\"","\"\"")+"\"";
 }

 static List<string> EnumerateFilesNoReparse(string rootDir){
  var files=new List<string>();
  var dirs=new Stack<string>();
  dirs.Push(System.IO.Path.GetFullPath(rootDir));
  while(dirs.Count>0){
   string cur=dirs.Pop();
   if((File.GetAttributes(cur)&FileAttributes.ReparsePoint)!=0)throw new IOException("拒绝遍历链接目录："+cur);
   foreach(string d in Directory.GetDirectories(cur)){
    if((File.GetAttributes(d)&FileAttributes.ReparsePoint)!=0)throw new IOException("拒绝遍历链接目录："+d);
    dirs.Push(d);
   }
   foreach(string f in Directory.GetFiles(cur)){
    if((File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0)throw new IOException("拒绝打包链接文件："+f);
    files.Add(f);
   }
  }
  return files.OrderBy(p=>p,StringComparer.OrdinalIgnoreCase).ToList();
 }

 public static int RepackDirectoryToXp3(string sourceDir,string targetXp3,Xp3RepackOptions opts){
  if(opts==null)opts=new Xp3RepackOptions();
  PatchWorkbench.RejectReparseChain(sourceDir);
  if(!Directory.Exists(sourceDir))throw new IOException("源目录不存在："+sourceDir);
  string targetFull=System.IO.Path.GetFullPath(targetXp3);
  PatchWorkbench.RejectReparseChain(targetFull);
  if(PatchWorkbench.IsUnderDirectory(targetFull,sourceDir))throw new IOException("输出 XP3 文件不能位于源打包目录内。");
  if(Directory.Exists(targetFull))throw new IOException("输出路径是已存在的目录，请指定新文件名："+targetFull);
  if(File.Exists(targetFull))throw new IOException("输出文件已存在，请指定新文件名："+targetFull);
  string targetDir=System.IO.Path.GetDirectoryName(targetFull);
  if(!String.IsNullOrEmpty(targetDir))Directory.CreateDirectory(targetDir);
 string srcRoot=System.IO.Path.GetFullPath(sourceDir);
 var files=EnumerateFilesNoReparse(srcRoot);
 if(files.Count==0)throw new IOException("源目录为空，没有可打包的文件。");
  string requestedEncryption=ArchiveExternal.NormalizeEncryption(opts.Encryption);
  if(requestedEncryption!="none"){
   // Keep the same input validation as the built-in writer before invoking the external encrypted writer.
   var flatSeenEnc=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   long totalEncBytes=0;
   foreach(string fp in files){
    string relEnc=fp.Substring(srcRoot.Length).TrimStart(System.IO.Path.DirectorySeparatorChar,System.IO.Path.AltDirectorySeparatorChar).Replace('\\','/');
    string entryEnc=opts.Flatten?System.IO.Path.GetFileName(relEnc):relEnc;
    SafeMemberParts(entryEnc);
    if(!flatSeenEnc.Add(entryEnc))throw new IOException("存在重名打包条目："+entryEnc);
    long fileLenEnc=new FileInfo(fp).Length;
    if(fileLenEnc>MaxEntryBytes)throw new IOException("单个文件超过 128 MB："+relEnc);
    totalEncBytes+=fileLenEnc;
    if(totalEncBytes>2L*1024*1024*1024)throw new IOException("总打包体积超过 2 GB");
    if(Encoding.Unicode.GetBytes(entryEnc).Length/2>ushort.MaxValue)throw new IOException("路径长度超过 XP3 限制："+entryEnc);
   }
   return ArchiveExternal.RepackXp3WithEncryption(srcRoot,targetFull,opts);
  }
  var flatSeen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var indexMs=new MemoryStream();
  long totalBytes=0;
  var epoch=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
  string tmpPath=targetFull+"."+Guid.NewGuid().ToString("N")+".tmp";
  bool moved=false;
  try{
   using(var outFs=new FileStream(tmpPath,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    outFs.Write(Xp3Signature,0,Xp3Signature.Length);
    outFs.Write(new byte[8],0,8);
    foreach(string fp in files){
     string rel=fp.Substring(srcRoot.Length).TrimStart(System.IO.Path.DirectorySeparatorChar,System.IO.Path.AltDirectorySeparatorChar).Replace('\\','/');
     string entryName=opts.Flatten?System.IO.Path.GetFileName(rel):rel;
     SafeMemberParts(entryName);
     if(!flatSeen.Add(entryName))throw new IOException("存在重名打包条目："+entryName);
     var fi=new FileInfo(fp);
     if(fi.Length>MaxEntryBytes)throw new IOException("单个文件超过 128 MB："+rel);
     totalBytes+=fi.Length;
     if(totalBytes>2L*1024*1024*1024)throw new IOException("总打包体积超过 2 GB");
     byte[] raw=File.ReadAllBytes(fp);
     long offset=outFs.Position;
     outFs.Write(raw,0,raw.Length);
     uint adler=ComputeAdler32(raw);

     byte[] nameBytes=Encoding.Unicode.GetBytes(entryName);
     if(nameBytes.Length/2>ushort.MaxValue)throw new IOException("路径长度超过 XP3 限制："+entryName);
     ushort charCount=(ushort)(nameBytes.Length/2);
     using(var fileChunk=new MemoryStream()){
      if(opts.SaveTimestamps){
       long ms=Math.Max(0,(long)(fi.LastWriteTimeUtc-epoch).TotalMilliseconds);
       WriteChunk(fileChunk,"time",BitConverter.GetBytes((ulong)ms));
      }
      using(var infoMs=new MemoryStream()){
       WriteU32(infoMs,0);
       WriteU64(infoMs,(ulong)raw.Length);
       WriteU64(infoMs,(ulong)raw.Length);
       WriteU16(infoMs,charCount);
       infoMs.Write(nameBytes,0,nameBytes.Length);
       if(!opts.OmitPathTerminators){infoMs.WriteByte(0);infoMs.WriteByte(0);}
       WriteChunk(fileChunk,"info",infoMs.ToArray());
      }
      using(var segMs=new MemoryStream()){
       WriteU32(segMs,0);
       WriteU64(segMs,(ulong)offset);
       WriteU64(segMs,(ulong)raw.Length);
       WriteU64(segMs,(ulong)raw.Length);
       WriteChunk(fileChunk,"segm",segMs.ToArray());
      }
      WriteChunk(fileChunk,"adlr",BitConverter.GetBytes(adler));
      WriteChunk(indexMs,"File",fileChunk.ToArray());
     }
    }
    long indexOffset=outFs.Position;
    byte[] idxRaw=indexMs.ToArray();
    outFs.WriteByte(IndexUncompressed);
    outFs.Write(BitConverter.GetBytes((ulong)idxRaw.Length),0,8);
    outFs.Write(idxRaw,0,idxRaw.Length);
    outFs.Seek(Xp3Signature.Length,SeekOrigin.Begin);
    outFs.Write(BitConverter.GetBytes((ulong)indexOffset),0,8);
   }
   File.Move(tmpPath,targetFull);
   moved=true;
   return files.Count;
  }finally{
   if(!moved){try{if(File.Exists(tmpPath))File.Delete(tmpPath);}catch{}}
  }
 }

 static void WriteU16(Stream s,ushort v){byte[] b=BitConverter.GetBytes(v);s.Write(b,0,2);}
 static void WriteU32(Stream s,uint v){byte[] b=BitConverter.GetBytes(v);s.Write(b,0,4);}
 static void WriteU64(Stream s,ulong v){byte[] b=BitConverter.GetBytes(v);s.Write(b,0,8);}
 static void WriteChunk(Stream s,string tag,byte[] data){
  byte[] t=Encoding.ASCII.GetBytes(tag);
  s.Write(t,0,4);
  WriteU64(s,(ulong)data.Length);
  s.Write(data,0,data.Length);
 }
}

public class LocalFsRow {
 public string FullPath {get;set;}
 public string Name {get;set;}
 public bool IsDir {get;set;}
 public long Size {get;set;}
 public string Kind {get;set;}
 public string SizeText {get{return IsDir?"":ArchiveWorkshopCore.HumanSize(Size);}}
 public string Modified {get;set;}
}

public class ArchiveWorkshopWindow : Window {
 const int MaxTreeNodes=2000;
 string curDir;
 string curArchive;
 string curFormat="";
 List<ArchiveEntryItem> allEntries=new List<ArchiveEntryItem>();
 CancellationTokenSource cts;
 bool busy;
 bool closed;

 bool curGarbroMode;
 string curGarbroScheme="";
 string curGarbroSchemeType="";

 readonly List<string> navBack=new List<string>();
 readonly List<string> navFwd=new List<string>();
 bool navigatingHistory;
 readonly ComboBox driveBox=new ComboBox();
 readonly Button bBack=Btn("←",Color.FromRgb(40,56,76));
 readonly Button bFwd=Btn("→",Color.FromRgb(40,56,76));
 readonly TextBox pathBox=new TextBox();
 readonly ListBox localList=new ListBox();
 readonly TextBox filterBox=new TextBox();
 readonly TreeView archiveTree=new TreeView();
 readonly DataGrid archiveGrid=new DataGrid();
 readonly CheckBox treeModeBox=new CheckBox();
 readonly CheckBox descrambleBox=new CheckBox();
 readonly ComboBox encryptionBox=new ComboBox();
 readonly TextBlock archiveTitle=new TextBlock();
 readonly TextBlock statusText=new TextBlock();
 readonly ProgressBar progressBar=new ProgressBar();
 readonly List<Button> actionButtons=new List<Button>();

 public ArchiveWorkshopWindow(Window owner,string initialDir){
  Title="归档浏览器（XP3 / GARbro 通用归档 · 解包与重打包）";
  App.ApplyAppIcon(this);
  Owner=owner;Width=1240;Height=780;MinWidth=960;MinHeight=620;
  WindowStartupLocation=WindowStartupLocation.CenterOwner;
  Background=new SolidColorBrush(Color.FromRgb(17,27,41));
  Foreground=new SolidColorBrush(Color.FromRgb(232,240,251));
  FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=13;
  Closing+=delegate{closed=true;if(cts!=null)cts.Cancel();};
  PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape&&!busy&&!(System.Windows.Input.Keyboard.FocusedElement is ComboBox)){e.Handled=true;Close();}};
  AllowDrop=true;
  DragOver+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop)){e.Effects=DragDropEffects.Copy;e.Handled=true;}else e.Effects=DragDropEffects.None;};
  Drop+=(s,e)=>{if(busy||closed)return;var paths=e.Data.GetData(DataFormats.FileDrop) as string[];if(paths!=null&&paths.Length>0){e.Handled=true;if(Directory.Exists(paths[0]))LoadLocalDir(paths[0]);else if(File.Exists(paths[0])&&IsSupportedArchive(paths[0]))OpenArchiveExternal(paths[0]);else statusText.Text="不支持的拖入文件类型："+System.IO.Path.GetFileName(paths[0]);}};

  curDir=!String.IsNullOrEmpty(initialDir)&&Directory.Exists(initialDir)
   ?initialDir:Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

  var root=new DockPanel{Margin=new Thickness(14)};
  var topBar=new WrapPanel{Margin=new Thickness(0,0,0,10),VerticalAlignment=VerticalAlignment.Center};
  var bPickFile=Btn("选择归档…",Color.FromRgb(19,127,112));bPickFile.Click+=delegate{PickArchive();};
  var bPickDir=Btn("选择文件夹…",Color.FromRgb(36,108,180));bPickDir.Click+=delegate{PickFolder();};
  var bGar=Btn("GARbro 方案库",Color.FromRgb(50,72,96));bGar.Click+=delegate{OpenGarSchemeDialog();};
  var bBk=Btn("BlueKiri 文本工具",Color.FromRgb(50,72,96));bBk.Click+=delegate{new BlueKiriWindow(this).Show();};
  var bRefresh=Btn("刷新本地目录",Color.FromRgb(50,72,96));bRefresh.Click+=delegate{LoadLocalDir(curDir);};
  var bHelp=Btn("使用说明",Color.FromRgb(40,56,76));bHelp.Click+=delegate{ShowHelp();};
  topBar.Children.Add(bPickFile);topBar.Children.Add(bPickDir);topBar.Children.Add(bGar);topBar.Children.Add(bBk);topBar.Children.Add(bRefresh);topBar.Children.Add(bHelp);
  topBar.Children.Add(new TextBlock{Text="XP3 / ZIP / GARbro 通用归档 · 内置加密方案与方案库自动试探",VerticalAlignment=VerticalAlignment.Center,Foreground=new SolidColorBrush(Color.FromRgb(145,173,204)),FontSize=12,Margin=new Thickness(8,0,0,0)});
  DockPanel.SetDock(topBar,Dock.Top);root.Children.Add(topBar);

  var bot=new DockPanel{Margin=new Thickness(0,8,0,0)};
  progressBar.Width=180;progressBar.Height=14;progressBar.Margin=new Thickness(0,0,10,0);progressBar.Visibility=Visibility.Collapsed;
  DockPanel.SetDock(progressBar,Dock.Left);bot.Children.Add(progressBar);
  statusText.Text="就绪：单击左侧归档即可在右侧读取目录；Ctrl/Shift 多选可批量解包多个 XP3。";
  statusText.Foreground=new SolidColorBrush(Color.FromRgb(135,212,245));statusText.TextTrimming=TextTrimming.CharacterEllipsis;
  bot.Children.Add(statusText);
  DockPanel.SetDock(bot,Dock.Bottom);root.Children.Add(bot);

  var split=new Grid();
  split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star),MinWidth=300});
  split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(8)});
  split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1.6,GridUnitType.Star),MinWidth=420});

  var leftCard=new Border{Background=new SolidColorBrush(Color.FromRgb(20,33,51)),CornerRadius=new CornerRadius(6),Padding=new Thickness(10)};
  var leftDock=new DockPanel();
  var navRow=new DockPanel{Margin=new Thickness(0,0,0,6)};
  bBack.Padding=new Thickness(8,4,8,4);bBack.ToolTip="后退";bBack.IsEnabled=false;bBack.Click+=delegate{GoHistoryBack();};
  bFwd.Padding=new Thickness(8,4,8,4);bFwd.ToolTip="前进";bFwd.IsEnabled=false;bFwd.Click+=delegate{GoHistoryFwd();};
  driveBox.Width=64;driveBox.Margin=new Thickness(2,0,4,0);driveBox.ToolTip="快速切换盘符";
  DevTheme.ApplyDarkCombo(driveBox);
  try{foreach(var di in DriveInfo.GetDrives())if(di.IsReady)driveBox.Items.Add(di.Name);}catch{}
  driveBox.SelectionChanged+=delegate{if(!busy&&!navigatingHistory&&driveBox.SelectedItem is string)LoadLocalDir((string)driveBox.SelectedItem);};
  var bUp=Btn("↑",Color.FromRgb(40,56,76));bUp.Padding=new Thickness(10,4,10,4);bUp.Click+=delegate{if(busy)return;var par=Directory.GetParent(curDir);if(par!=null)LoadLocalDir(par.FullName);};
  var bHome=Btn("主目录",Color.FromRgb(40,56,76));bHome.Padding=new Thickness(8,4,8,4);bHome.Click+=delegate{if(busy)return;LoadLocalDir(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));};
  var bGo=Btn("转到",Color.FromRgb(36,108,180));bGo.Padding=new Thickness(10,4,10,4);bGo.Click+=delegate{if(busy)return;LoadLocalDir(pathBox.Text);};
  actionButtons.Add(bUp);actionButtons.Add(bHome);actionButtons.Add(bGo);
  DockPanel.SetDock(bBack,Dock.Left);DockPanel.SetDock(bFwd,Dock.Left);DockPanel.SetDock(bUp,Dock.Left);DockPanel.SetDock(driveBox,Dock.Left);DockPanel.SetDock(bHome,Dock.Left);DockPanel.SetDock(bGo,Dock.Right);
  pathBox.Background=new SolidColorBrush(Color.FromRgb(25,42,64));pathBox.Foreground=Brushes.White;pathBox.CaretBrush=Brushes.White;
  pathBox.Padding=new Thickness(6,4,6,4);pathBox.Margin=new Thickness(4,0,4,0);pathBox.BorderBrush=new SolidColorBrush(Color.FromRgb(53,75,100));
  pathBox.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter)LoadLocalDir(pathBox.Text);};
  navRow.Children.Add(bBack);navRow.Children.Add(bFwd);navRow.Children.Add(bUp);navRow.Children.Add(driveBox);navRow.Children.Add(bHome);navRow.Children.Add(bGo);navRow.Children.Add(pathBox);
  DockPanel.SetDock(navRow,Dock.Top);leftDock.Children.Add(navRow);

  var leftBottom=new WrapPanel{Margin=new Thickness(0,6,0,0)};
  var bPackDir=Btn("打包当前文件夹…",Color.FromRgb(138,90,25));bPackDir.ToolTip="支持 XP3（内置/krkrxp3/GARbro 方案库）及 18 种 GARbro 可写通用归档格式";bPackDir.Click+=delegate{OpenRepackDialog(curDir);};
  actionButtons.Add(bPackDir);leftBottom.Children.Add(bPackDir);
  DockPanel.SetDock(leftBottom,Dock.Bottom);leftDock.Children.Add(leftBottom);

  localList.SelectionMode=SelectionMode.Extended;
  localList.Background=new SolidColorBrush(Color.FromRgb(14,24,38));localList.Foreground=new SolidColorBrush(Color.FromRgb(232,240,251));
  localList.BorderThickness=new Thickness(0);
  localList.KeyDown+=(s,e)=>{
   if(busy)return;
   if(e.Key==System.Windows.Input.Key.Enter){
    var row=localList.SelectedItem as LocalFsRow;
    if(row==null)return;
    e.Handled=true;
    if(row.IsDir)LoadLocalDir(row.FullPath);
    else if(IsSupportedArchive(row.FullPath))OpenArchive(row.FullPath);
   }
  };
  localList.MouseDoubleClick+=delegate{
   if(busy)return;
   var row=localList.SelectedItem as LocalFsRow;
   if(row==null)return;
   if(row.IsDir)LoadLocalDir(row.FullPath);
   else if(IsSupportedArchive(row.FullPath))OpenArchive(row.FullPath);
   else OpenWithDefault(row.FullPath);
  };
  leftDock.Children.Add(localList);
  leftCard.Child=leftDock;
  Grid.SetColumn(leftCard,0);split.Children.Add(leftCard);

  var splitter=new GridSplitter{Width=8,HorizontalAlignment=HorizontalAlignment.Stretch,Background=Brushes.Transparent};
  Grid.SetColumn(splitter,1);split.Children.Add(splitter);

  var rightCard=new Border{Background=new SolidColorBrush(Color.FromRgb(20,33,51)),CornerRadius=new CornerRadius(6),Padding=new Thickness(10)};
  var rightDock=new DockPanel();

  var rightTop=new StackPanel{Margin=new Thickness(0,0,0,6)};
  archiveTitle.Text="未打开归档";archiveTitle.FontSize=15;archiveTitle.FontWeight=FontWeights.Bold;archiveTitle.Foreground=new SolidColorBrush(Color.FromRgb(158,219,255));
  rightTop.Children.Add(archiveTitle);
  var filterRow=new WrapPanel{Margin=new Thickness(0,6,0,0),VerticalAlignment=VerticalAlignment.Center};
  filterRow.Children.Add(new TextBlock{Text="筛选",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,6,0)});
  filterBox.Width=200;filterBox.Padding=new Thickness(6,4,6,4);filterBox.Background=new SolidColorBrush(Color.FromRgb(25,42,64));
  filterBox.Foreground=Brushes.White;filterBox.CaretBrush=Brushes.White;filterBox.BorderBrush=new SolidColorBrush(Color.FromRgb(53,75,100));
  filterBox.TextChanged+=delegate{RefreshArchiveView();};
  filterRow.Children.Add(filterBox);
  var bClr=Btn("清空",Color.FromRgb(40,56,76));bClr.Padding=new Thickness(8,4,8,4);bClr.Margin=new Thickness(6,0,6,0);bClr.Click+=delegate{filterBox.Clear();};
  var bExp=Btn("展开全部",Color.FromRgb(40,56,76));bExp.Padding=new Thickness(8,4,8,4);bExp.Click+=delegate{SetTreeExpanded(true);};
  var bCol=Btn("折叠全部",Color.FromRgb(40,56,76));bCol.Padding=new Thickness(8,4,8,4);bCol.Click+=delegate{SetTreeExpanded(false);};
  treeModeBox.Content="目录树视图";treeModeBox.IsChecked=true;treeModeBox.Foreground=new SolidColorBrush(Color.FromRgb(220,235,250));treeModeBox.VerticalAlignment=VerticalAlignment.Center;treeModeBox.Margin=new Thickness(6,0,0,0);
  treeModeBox.Checked+=delegate{ToggleViewMode();};treeModeBox.Unchecked+=delegate{ToggleViewMode();};
  filterRow.Children.Add(bClr);filterRow.Children.Add(bExp);filterRow.Children.Add(bCol);filterRow.Children.Add(treeModeBox);
  rightTop.Children.Add(filterRow);
  DockPanel.SetDock(rightTop,Dock.Top);rightDock.Children.Add(rightTop);

  var rightBot=new StackPanel{Margin=new Thickness(0,8,0,0)};
  var encRow=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,0,6)};
  encRow.Children.Add(new TextBlock{Text="XP3 加密方式（预览 / 解包 / 重打包共用）",Foreground=new SolidColorBrush(Color.FromRgb(190,212,235)),FontSize=12,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)});
  foreach(string encName in ArchiveExternal.Xp3Encryptions){
   encryptionBox.Items.Add(new ComboBoxItem{Content=ArchiveExternal.EncryptionLabel(encName),Tag=encName});
  }
  encryptionBox.SelectedIndex=0;encryptionBox.Width=190;DevTheme.ApplyDarkCombo(encryptionBox);
  encryptionBox.SelectionChanged+=delegate{if(encryptionBox.SelectedItem!=null){curGarbroScheme="";curGarbroSchemeType="";}};
  encRow.Children.Add(encryptionBox);
  encRow.Children.Add(new TextBlock{Text="原始明文包选 none；未知方案可用顶栏「GARbro 方案库」",Foreground=new SolidColorBrush(Color.FromRgb(145,173,204)),FontSize=12,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0)});
  rightBot.Children.Add(encRow);
  descrambleBox.Content="尝试还原 KiriKiri 内置文本格式 (FE FE 00/01/02)";
  descrambleBox.Foreground=new SolidColorBrush(Color.FromRgb(190,212,235));descrambleBox.FontSize=12;descrambleBox.Margin=new Thickness(0,0,0,6);
  rightBot.Children.Add(descrambleBox);
  var actRow=new WrapPanel();
  var bPrev=Btn("预览",Color.FromRgb(36,108,180));bPrev.Click+=delegate{PreviewSelected();};
  var bExtSel=Btn("解包选中…",Color.FromRgb(19,127,112));bExtSel.Click+=delegate{ExtractSelected();};
  var bExtAll=Btn("解包全部…",Color.FromRgb(19,127,112));bExtAll.Click+=delegate{ExtractAll();};
  var bBatch=Btn("批量解包 XP3…",Color.FromRgb(138,90,25));bBatch.Click+=delegate{BatchExtractXp3();};
  var bCsv=Btn("导出 CSV 清单…",Color.FromRgb(50,72,96));bCsv.Click+=delegate{ExportCsv();};
  var bDump=Btn("导出原始索引…",Color.FromRgb(50,72,96));bDump.Click+=delegate{DumpIndex();};
  var bCancel=Btn("取消",Color.FromRgb(120,52,52));bCancel.Click+=delegate{if(cts!=null)cts.Cancel();};
  foreach(var b in new[]{bPrev,bExtSel,bExtAll,bBatch,bCsv,bDump}){actionButtons.Add(b);actRow.Children.Add(b);}
  actRow.Children.Add(bCancel);
  rightBot.Children.Add(actRow);
  DockPanel.SetDock(rightBot,Dock.Bottom);rightDock.Children.Add(rightBot);

  var viewHost=new Grid();
  archiveTree.Background=new SolidColorBrush(Color.FromRgb(14,24,38));archiveTree.Foreground=new SolidColorBrush(Color.FromRgb(232,240,251));
  archiveTree.BorderThickness=new Thickness(0);
  archiveTree.MouseDoubleClick+=delegate{if(GetSelectedEntries().Count==1)PreviewSelected();};
  archiveGrid.AutoGenerateColumns=false;archiveGrid.IsReadOnly=true;archiveGrid.SelectionMode=DataGridSelectionMode.Extended;
  archiveGrid.Background=new SolidColorBrush(Color.FromRgb(14,24,38));archiveGrid.Foreground=new SolidColorBrush(Color.FromRgb(232,240,251));
  archiveGrid.RowBackground=new SolidColorBrush(Color.FromRgb(20,33,51));archiveGrid.AlternatingRowBackground=new SolidColorBrush(Color.FromRgb(27,43,64));
  archiveGrid.BorderThickness=new Thickness(0);archiveGrid.HeadersVisibility=DataGridHeadersVisibility.Column;
  archiveGrid.Columns.Add(new DataGridTextColumn{Header="路径",Binding=new System.Windows.Data.Binding("Path"),Width=new DataGridLength(3,DataGridLengthUnitType.Star)});
  archiveGrid.Columns.Add(new DataGridTextColumn{Header="原始大小",Binding=new System.Windows.Data.Binding("SizeText"),Width=new DataGridLength(90)});
  archiveGrid.Columns.Add(new DataGridTextColumn{Header="压缩大小",Binding=new System.Windows.Data.Binding("PackedText"),Width=new DataGridLength(90)});
  archiveGrid.Columns.Add(new DataGridTextColumn{Header="状态",Binding=new System.Windows.Data.Binding("FlagText"),Width=new DataGridLength(110)});
  archiveGrid.Columns.Add(new DataGridTextColumn{Header="时间",Binding=new System.Windows.Data.Binding("TimeText"),Width=new DataGridLength(130)});
  archiveGrid.MouseDoubleClick+=delegate{if(GetSelectedEntries().Count==1)PreviewSelected();};
  archiveGrid.Visibility=Visibility.Collapsed;
  viewHost.Children.Add(archiveTree);viewHost.Children.Add(archiveGrid);
  rightDock.Children.Add(viewHost);
  rightCard.Child=rightDock;
  Grid.SetColumn(rightCard,2);split.Children.Add(rightCard);

  root.Children.Add(split);
  Content=root;
  LoadLocalDir(curDir);
  ToggleViewMode();
 }

 static Button Btn(string text,Color bg){
  return new Button{
   Content=text,Background=new SolidColorBrush(bg),Foreground=Brushes.White,
   Padding=new Thickness(10,5,10,5),Margin=new Thickness(0,2,6,2),BorderThickness=new Thickness(0),Cursor=System.Windows.Input.Cursors.Hand
  };
 }

 static bool IsSupportedArchive(string path){
  return ArchiveExternal.IsArchiveName(path);
 }

 static bool IsQuickArchive(string path){
  return ArchiveExternal.IsQuickArchiveName(path);
 }

 static void OpenWithDefault(string path){
  try{
   if(MessageBox.Show("使用系统默认程序打开以下文件？仅打开可信文件。\n"+path,"打开归档文件",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   Process.Start(new ProcessStartInfo{FileName=path,UseShellExecute=true});
  }catch(Exception ex){
   MessageBox.Show("无法用系统默认程序打开：\n"+path+"\n\n"+ex.Message,"打开文件",MessageBoxButton.OK,MessageBoxImage.Warning);
  }
 }

 static List<ArchiveEntryItem> BuildGarbroEntries(GarListResult gr,out string formatLabel){
  formatLabel="GARbro 通用归档";
  if(!String.IsNullOrEmpty(gr.Scheme)&&gr.Scheme!="auto")formatLabel+=" · 方案 "+gr.Scheme;
  var list=new List<ArchiveEntryItem>();
  foreach(var g in gr.Entries){
   string p=g.Path??"";
   list.Add(new ArchiveEntryItem{
    Index=list.Count,Path=p,DisplayName=p,
    Extension=System.IO.Path.GetExtension(p).TrimStart('.').ToLowerInvariant(),
    UncompressedSize=g.UncompressedSize,CompressedSize=g.CompressedSize,IsEncrypted=g.IsEncrypted,
    TimestampMs=0,Adler32=0,FormatKind="GARBRO"
   });
  }
  return list;
 }

 string CurrentEncryption(){
  var item=encryptionBox.SelectedItem as ComboBoxItem;
  if(item==null)return "none";
  string v=item.Tag as string;
  return String.IsNullOrEmpty(v)?"none":v;
 }

 void SetBusy(bool v,string msg){
  busy=v;
  foreach(var b in actionButtons)b.IsEnabled=!v;
  bBack.IsEnabled=!v&&navBack.Count>0;
  bFwd.IsEnabled=!v&&navFwd.Count>0;
  driveBox.IsEnabled=!v;
  pathBox.IsEnabled=!v;
  progressBar.Visibility=v?Visibility.Visible:Visibility.Collapsed;
  progressBar.IsIndeterminate=v;
  if(msg!=null)statusText.Text=msg;
 }

 void GoHistoryBack(){
  if(busy||closed||navBack.Count==0)return;
  string prev=navBack[navBack.Count-1];
  if(!Directory.Exists(prev)){navBack.RemoveAt(navBack.Count-1);bBack.IsEnabled=navBack.Count>0;statusText.Text="历史目录已不存在："+prev;return;}
  navBack.RemoveAt(navBack.Count-1);
  if(!String.IsNullOrEmpty(curDir))navFwd.Add(curDir);
  navigatingHistory=true;try{LoadLocalDir(prev);}finally{navigatingHistory=false;}
  bBack.IsEnabled=navBack.Count>0;bFwd.IsEnabled=navFwd.Count>0;
 }
 void GoHistoryFwd(){
  if(busy||closed||navFwd.Count==0)return;
  string next=navFwd[navFwd.Count-1];
  if(!Directory.Exists(next)){navFwd.RemoveAt(navFwd.Count-1);bFwd.IsEnabled=navFwd.Count>0;statusText.Text="历史目录已不存在："+next;return;}
  navFwd.RemoveAt(navFwd.Count-1);
  if(!String.IsNullOrEmpty(curDir))navBack.Add(curDir);
  navigatingHistory=true;try{LoadLocalDir(next);}finally{navigatingHistory=false;}
  bBack.IsEnabled=navBack.Count>0;bFwd.IsEnabled=navFwd.Count>0;
 }
 void LoadLocalDir(string dir){
  if(busy||closed)return;
  if(String.IsNullOrWhiteSpace(dir)||!Directory.Exists(dir)){statusText.Text="目录不存在："+dir;return;}
  try{
   PatchWorkbench.RejectReparseChain(dir);
   string nextFull=System.IO.Path.GetFullPath(dir);
   if(!navigatingHistory&&!String.IsNullOrEmpty(curDir)&&!String.Equals(curDir,nextFull,StringComparison.OrdinalIgnoreCase)){
    navBack.Add(curDir);if(navBack.Count>40)navBack.RemoveAt(0);
    navFwd.Clear();
   }
   curDir=nextFull;
   bBack.IsEnabled=navBack.Count>0;bFwd.IsEnabled=navFwd.Count>0;
   pathBox.Text=curDir;
   string drv=System.IO.Path.GetPathRoot(curDir);
   if(!String.IsNullOrEmpty(drv)){bool oldNav=navigatingHistory;navigatingHistory=true;try{driveBox.SelectedItem=drv;}finally{navigatingHistory=oldNav;}}
   var rows=new List<LocalFsRow>();
   foreach(string d in Directory.GetDirectories(curDir).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)){
    var di=new DirectoryInfo(d);
    rows.Add(new LocalFsRow{FullPath=d,Name="[目录] "+di.Name,IsDir=true,Kind="目录",Modified=di.LastWriteTime.ToString("yyyy-MM-dd HH:mm")});
   }
   foreach(string f in Directory.GetFiles(curDir).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)){
    var fi=new FileInfo(f);
    string tag=IsSupportedArchive(f)?"★ ":"";
    rows.Add(new LocalFsRow{FullPath=f,Name=tag+fi.Name+"  ("+ArchiveWorkshopCore.HumanSize(fi.Length)+")",IsDir=false,Size=fi.Length,Kind=fi.Extension,Modified=fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm")});
   }
   localList.DisplayMemberPath="Name";
   localList.ItemsSource=rows;
   statusText.Text="目录："+curDir+"（共 "+rows.Count+" 项）";
  }catch(Exception ex){statusText.Text="读取目录失败："+ex.Message;}
 }

 void PickArchive(){
  if(busy||closed)return;
  var d=new Microsoft.Win32.OpenFileDialog{Title="选择归档文件",Filter=ArchiveExternal.ArchiveDialogFilter(),InitialDirectory=curDir,CheckFileExists=true};
  if(d.ShowDialog(this)!=true)return;
  string dir=System.IO.Path.GetDirectoryName(d.FileName);
  if(Directory.Exists(dir))LoadLocalDir(dir);
  OpenArchive(d.FileName);
 }

 void PickFolder(){
  if(busy||closed)return;
  var d=new System.Windows.Forms.FolderBrowserDialog{Description="选择文件夹",SelectedPath=curDir};
  if(d.ShowDialog()==System.Windows.Forms.DialogResult.OK)LoadLocalDir(d.SelectedPath);
 }

 internal void OpenArchiveExternal(string path){if(busy||closed)return;if(!String.IsNullOrEmpty(path)&&File.Exists(path)){string dir=System.IO.Path.GetDirectoryName(path);if(Directory.Exists(dir))LoadLocalDir(dir);OpenArchive(path);}}
 async void OpenArchive(string path){
  if(busy||closed)return;
  if(String.IsNullOrEmpty(path)||!File.Exists(path)){statusText.Text="文件不存在："+path;return;}
  SetBusy(true,"正在读取归档索引："+System.IO.Path.GetFileName(path)+"…");
  try{
   string fmt="";
   List<ArchiveEntryItem> items=null;
   bool viaGarbro=false;
   string ext=System.IO.Path.GetExtension(path).ToLowerInvariant();
   if(ext==".xp3"||ext==".zip"){
    Exception builtInError=null;
    try{
     items=await Task.Run(()=>ArchiveWorkshopCore.LoadArchiveIndex(path,out fmt));
    }catch(Exception ex){builtInError=ex;}
    if(items==null||(ext==".zip"&&items.Count==0)){
     if(!ArchiveExternal.GarbroAvailable){if(items==null)throw builtInError;}
     else{
      try{
       var gr=await Task.Run(()=>ArchiveExternal.ListGarbro(path,""));
       if(gr.Entries.Count>0||items==null){items=BuildGarbroEntries(gr,out fmt);viaGarbro=true;}
      }catch(Exception garErr){if(items==null)throw builtInError??garErr;}
     }
    }
   }else{
    if(!ArchiveExternal.GarbroAvailable)throw new IOException("找不到内置 GARbro 运行时，无法打开此归档格式。");
    var gr=await Task.Run(()=>ArchiveExternal.ListGarbro(path,""));
    items=BuildGarbroEntries(gr,out fmt);viaGarbro=true;
   }
   if(closed)return;
   curArchive=path;curFormat=fmt;allEntries=items;curGarbroMode=viaGarbro;curGarbroScheme="";curGarbroSchemeType="";
   int encCnt=items.Count(x=>x.IsEncrypted);
   long totalU=items.Sum(x=>x.UncompressedSize);
   archiveTitle.Text=System.IO.Path.GetFileName(path)+" — "+fmt+" · "+items.Count+" 项 · "+ArchiveWorkshopCore.HumanSize(totalU)+(encCnt>0?" · ⚠ 含 "+encCnt+" 项加密":"");
   if(items.Count>MaxTreeNodes)treeModeBox.IsChecked=false;
   RefreshArchiveView();
   if(viaGarbro)statusText.Text="已通过 GARbro 通用模式打开 "+System.IO.Path.GetFileName(path)+"："+items.Count+" 个条目。";
   else statusText.Text="已加载 "+items.Count+" 个条目"+(encCnt>0?"（检测到加密条目：请选择 XP3 加密方式预览/解包，或使用 GARbro 方案库）":items.Count>MaxTreeNodes?"（条目较多，已切换列表视图）":"。");
  }catch(Exception ex){
   if(!closed){
    statusText.Text="无法打开归档："+ex.Message;
    MessageBox.Show(this,ex.Message,"打开归档失败",MessageBoxButton.OK,MessageBoxImage.Warning);
   }
  }finally{if(!closed)SetBusy(false,null);}
 }

 void ToggleViewMode(){
  bool tree=treeModeBox.IsChecked==true;
  archiveTree.Visibility=tree?Visibility.Visible:Visibility.Collapsed;
  archiveGrid.Visibility=tree?Visibility.Collapsed:Visibility.Visible;
 }

 void RefreshArchiveView(){
  string kw=(filterBox.Text??"").Trim();
  var filtered=String.IsNullOrEmpty(kw)?allEntries:allEntries.Where(e=>e.Path.IndexOf(kw,StringComparison.OrdinalIgnoreCase)>=0).ToList();
  archiveGrid.ItemsSource=filtered;
  archiveTree.Items.Clear();
  if(filtered.Count>MaxTreeNodes){
   archiveTree.Items.Add(new TreeViewItem{Header="条目超过 "+MaxTreeNodes+"，请使用列表视图或先筛选。"});
   return;
  }
  var dirNodes=new Dictionary<string,TreeViewItem>(StringComparer.OrdinalIgnoreCase);
  foreach(var e in filtered.OrderBy(x=>x.Path,StringComparer.OrdinalIgnoreCase)){
   string[] parts=e.Path.Split('/');
   ItemCollection parent=archiveTree.Items;
   string acc="";
   int maxDepth=Math.Min(parts.Length-1,12);
   for(int i=0;i<maxDepth;i++){
    acc=acc.Length==0?parts[i]:(acc+"/"+parts[i]);
    TreeViewItem node;
    if(!dirNodes.TryGetValue(acc,out node)){
     node=new TreeViewItem{Header=parts[i]+"/",Foreground=new SolidColorBrush(Color.FromRgb(158,219,255)),IsExpanded=filtered.Count<=200};
     dirNodes[acc]=node;parent.Add(node);
    }
    parent=node.Items;
   }
   string tail=parts.Length-1>maxDepth?String.Join("/",parts.Skip(maxDepth)):parts[parts.Length-1];
   string label=tail+"   ["+e.SizeText+(e.IsEncrypted?" · 加密":"")+"]";
   var leaf=new TreeViewItem{
    Header=label,Tag=e,
    Foreground=e.IsEncrypted?new SolidColorBrush(Color.FromRgb(255,190,120)):new SolidColorBrush(Color.FromRgb(232,240,251))
   };
   parent.Add(leaf);
  }
 }

 void SetTreeExpanded(bool expanded){
  Action<ItemCollection> walk=null;
  walk=items=>{
   foreach(var obj in items){
    var tvi=obj as TreeViewItem;
    if(tvi!=null&&tvi.Items.Count>0){tvi.IsExpanded=expanded;walk(tvi.Items);}
   }
  };
  walk(archiveTree.Items);
 }

 List<ArchiveEntryItem> GetSelectedEntries(){
  var list=new List<ArchiveEntryItem>();
  if(treeModeBox.IsChecked==true){
   var tvi=archiveTree.SelectedItem as TreeViewItem;
   if(tvi!=null)CollectTreeEntries(tvi,list);
  }else{
   foreach(var item in archiveGrid.SelectedItems){
    var e=item as ArchiveEntryItem;if(e!=null)list.Add(e);
   }
  }
  return list;
 }

 static void CollectTreeEntries(TreeViewItem node,List<ArchiveEntryItem> acc){
  var e=node.Tag as ArchiveEntryItem;
  if(e!=null){acc.Add(e);return;}
  foreach(var child in node.Items){
   var c=child as TreeViewItem;if(c!=null)CollectTreeEntries(c,acc);
  }
 }

 async void PreviewSelected(){
  if(busy||closed||String.IsNullOrEmpty(curArchive))return;
  var sel=GetSelectedEntries();
  if(sel.Count!=1){statusText.Text="请选中单个文件后预览。";return;}
  var e=sel[0];
  bool desc=descrambleBox.IsChecked==true;
  string readEnc=curGarbroMode?"none":CurrentEncryption();
  SetBusy(true,"正在读取预览："+e.Path);
  try{
   byte[] data=await Task.Run(()=>(curGarbroMode||!String.IsNullOrEmpty(curGarbroScheme))
    ?ArchiveExternal.ReadGarbroEntryData(curArchive,e.Path,curGarbroScheme??"")
    :ArchiveWorkshopCore.ReadEntryData(curArchive,e,desc,readEnc));
   if(closed)return;
   ShowPreviewDialog(e,data);
   statusText.Text="已预览："+e.Path;
  }catch(Exception ex){if(!closed){MessageBox.Show(this,"预览失败："+ex.Message,"预览");statusText.Text="预览失败："+ex.Message;}}
  finally{if(!closed)SetBusy(false,null);}
 }

 void ShowPreviewDialog(ArchiveEntryItem e,byte[] data){
  var win=new Window{
   Title="预览 — "+e.Path+" ("+ArchiveWorkshopCore.HumanSize(data.Length)+")",
   Owner=this,Width=800,Height=560,WindowStartupLocation=WindowStartupLocation.CenterOwner,
   Background=new SolidColorBrush(Color.FromRgb(17,27,41)),Foreground=Brushes.White
  };
  App.ApplyAppIcon(win);DevTheme.AttachEscClose(win);
  if(ArchiveWorkshopCore.IsImageExt(e.Extension)){
   try{
    var bmp=new BitmapImage();
    using(var ms=new MemoryStream(data)){
     bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.StreamSource=ms;bmp.EndInit();bmp.Freeze();
    }
    var dock=new DockPanel{Margin=new Thickness(12)};
    var info=new TextBlock{Text=String.Format("{0} · {1} × {2} px · {3}",e.Path,bmp.PixelWidth,bmp.PixelHeight,ArchiveWorkshopCore.HumanSize(data.Length)),Foreground=new SolidColorBrush(Color.FromRgb(158,219,255)),Margin=new Thickness(0,0,0,8)};
    DockPanel.SetDock(info,Dock.Top);dock.Children.Add(info);
    dock.Children.Add(new ScrollViewer{Content=new Image{Source=bmp,Stretch=Stretch.None},HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
    win.Content=dock;win.Show();return;
   }catch{}
  }
  string text;string enc="二进制十六进制预览";
  try{
   if(ArchiveWorkshopCore.IsTextExt(e.Extension)||data.Length<200000){
    string detected;
    text=Extraction.DecodeText(data,"cp932",out detected);
    enc="编码："+detected;
    if(text.Length>150000)text=text.Substring(0,150000)+"\n…（已截断）";
   }else throw new Exception("bin");
  }catch{
   int show=Math.Min(data.Length,2048);
   text=BitConverter.ToString(data,0,show).Replace("-"," ");
  }
  var td=new DockPanel{Margin=new Thickness(12)};
  var ti=new TextBlock{Text=e.Path+"  ·  "+enc+"  ·  "+ArchiveWorkshopCore.HumanSize(data.Length),Foreground=new SolidColorBrush(Color.FromRgb(158,219,255)),Margin=new Thickness(0,0,0,8)};
  DockPanel.SetDock(ti,Dock.Top);td.Children.Add(ti);
  td.Children.Add(new TextBox{Text=text,IsReadOnly=true,TextWrapping=TextWrapping.NoWrap,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=new SolidColorBrush(Color.FromRgb(12,21,34)),Foreground=new SolidColorBrush(Color.FromRgb(232,240,251)),FontFamily=new FontFamily("Consolas, Microsoft YaHei UI"),FontSize=12});
  win.Content=td;win.Show();
 }

 async void RunExtract(IList<ArchiveEntryItem> targets){
  if(busy||closed||String.IsNullOrEmpty(curArchive)||targets.Count==0)return;
  var fbd=new System.Windows.Forms.FolderBrowserDialog{Description="选择解包输出目录",SelectedPath=curDir};
  if(fbd.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
  string outDir=fbd.SelectedPath;
  bool allowOverwrite=false;
  try{
   PatchWorkbench.RejectReparseChain(outDir);
   if(Directory.Exists(outDir)&&Directory.EnumerateFileSystemEntries(outDir).Any()){
    var ans=MessageBox.Show(this,"输出目录非空：\n"+outDir+"\n\n点击「是」仅写入新文件（跳过已存在同名文件），\n点击「否」允许覆盖同名文件，\n点击「取消」中止解包。","确认输出目录",MessageBoxButton.YesNoCancel);
    if(ans==MessageBoxResult.Cancel)return;
    allowOverwrite=ans==MessageBoxResult.No;
   }
  }catch(Exception ex){MessageBox.Show(this,"无法使用输出目录："+ex.Message,"解包");return;}
  if(curGarbroMode||!String.IsNullOrEmpty(curGarbroScheme)){await DoGarbroExtract(curGarbroScheme??"",targets,outDir,allowOverwrite);return;}
  bool desc=descrambleBox.IsChecked==true;
  string enc=CurrentEncryption();
  cts=new CancellationTokenSource();
  SetBusy(true,"正在解包 0 / "+targets.Count+"…");
  progressBar.IsIndeterminate=false;progressBar.Maximum=targets.Count;progressBar.Value=0;
  try{
   var res=await Task.Run(()=>ArchiveWorkshopCore.ExtractEntries(curArchive,targets,outDir,desc,allowOverwrite,enc,(i,t,n)=>{
    if(!closed)Dispatcher.BeginInvoke(new Action(()=>{if(!closed){progressBar.Value=i;statusText.Text="解包 "+i+" / "+t+"："+n;}}));
   },cts.Token));
   if(closed)return;
   string msg=String.Format("解包完成：成功 {0} · 跳过加密 {1} · 失败/跳过不安全或已存在 {2}",res.Written.Count,res.SkippedEncrypted.Count,res.Errors.Count);
   statusText.Text=msg;
   if(res.Written.Count>0){
    var next=MessageBox.Show(this,msg+(res.Errors.Count>0?"\n示例：\n"+String.Join("\n",res.Errors.Take(6)):"")+"\n\n「是」在主窗「智能发现文本」中分析此目录\n「否」打开输出文件夹\n「取消」留在当前窗口","解包结果",MessageBoxButton.YesNoCancel);
    if(next==MessageBoxResult.Yes)App.OpenSmartExtractFromWorkshop(outDir);
    else if(next==MessageBoxResult.No){try{Process.Start("explorer.exe","\""+outDir+"\"");}catch{}}
   }else MessageBox.Show(this,msg+(res.Errors.Count>0?"\n示例：\n"+String.Join("\n",res.Errors.Take(6)):""),"解包结果");
  }catch(Exception ex){if(!closed)MessageBox.Show(this,"解包失败："+ex.Message,"解包");}
  finally{if(cts!=null)cts.Dispose();cts=null;if(!closed)SetBusy(false,null);}
 }

 async Task DoGarbroExtract(string scheme,IList<ArchiveEntryItem> targets,string outDir,bool allowOverwrite){
  if(busy||closed||String.IsNullOrEmpty(curArchive))return;
  var wanted=targets!=null?targets.ToList():allEntries.ToList();
  if(wanted.Count==0){statusText.Text="没有可解包的条目。";return;}
  int preSkipped=0;
  {
   var fresh=new List<ArchiveEntryItem>();
   foreach(var e in wanted){
    bool skip=false;
    try{
     var parts=ArchiveWorkshopCore.SafeMemberParts(e.Path);
     string dest=System.IO.Path.Combine(new[]{outDir}.Concat(parts).ToArray());
     PatchWorkbench.RejectReparseChain(dest);skip=!allowOverwrite&&File.Exists(dest);
    }catch{skip=true;}
    if(skip)preSkipped++;else fresh.Add(e);
   }
   if(fresh.Count==0){
    MessageBox.Show(this,"所有选中的目标文件均已存在或不安全，未写入任何文件。\n\n如需覆盖，请重新操作并在确认时点击「否」。","GARbro 解包结果");
    statusText.Text="GARbro 解包：目标文件均已存在或不安全，已跳过 "+preSkipped+" 项。";
    return;
   }
   wanted=fresh;
  }
  var paths=wanted.Select(e=>e.Path).ToList();
  string archivePath=curArchive;
  progressBar.IsIndeterminate=true;
  SetBusy(true,"正在通过 GARbro 解包 "+paths.Count+" 项…");
  try{
   ArchiveWorkshopCore.ValidateBudget(wanted);
   var res=await Task.Run(()=>ArchiveExternal.ExtractGarbro(archivePath,outDir,scheme??"",paths,1800000));
   if(closed)return;
   string msg=String.Format("GARbro 解包完成：成功 {0} · 失败 {1} · 跳过 {2}",res.OkCount,res.FailedCount,res.SkippedCount);
   if(preSkipped>0)msg+=" · 已存在跳过 "+preSkipped;
   statusText.Text=msg;
   string detail="";
   if(res.Errors.Count>0)detail="\n错误示例：\n"+String.Join("\n",res.Errors.Take(6));
   else if(!String.IsNullOrEmpty(res.StandardError))detail="\n"+res.StandardError.Trim();
   if(res.OkCount>0){
    var nextG=MessageBox.Show(this,msg+detail+"\n\n「是」在主窗「智能发现文本」中分析此目录\n「否」打开输出文件夹\n「取消」留在当前窗口","GARbro 解包结果",MessageBoxButton.YesNoCancel);
    if(nextG==MessageBoxResult.Yes)App.OpenSmartExtractFromWorkshop(outDir);
    else if(nextG==MessageBoxResult.No){try{Process.Start("explorer.exe","\""+outDir+"\"");}catch{}}
   }else MessageBox.Show(this,msg+detail,"GARbro 解包结果");
  }catch(Exception ex){if(!closed){MessageBox.Show(this,"GARbro 解包失败："+ex.Message,"GARbro 解包");statusText.Text="GARbro 解包失败："+ex.Message;}}
  finally{progressBar.IsIndeterminate=false;if(!closed)SetBusy(false,null);}
 }

 void ExtractSelected(){
  var sel=GetSelectedEntries();
  if(sel.Count==0){statusText.Text="请先在右侧选中要解包的文件或文件夹。";return;}
  RunExtract(sel);
 }
 void ExtractAll(){RunExtract(allEntries);}

 async void BatchExtractXp3(){
  if(busy||closed)return;
  var picks=localList.SelectedItems.Cast<LocalFsRow>().Where(r=>!r.IsDir&&r.FullPath.EndsWith(".xp3",StringComparison.OrdinalIgnoreCase)).Select(r=>r.FullPath).ToList();
  if(picks.Count<2){
   var d=new Microsoft.Win32.OpenFileDialog{Title="多选要批量解包的 XP3（按当前加密方式解密）",Filter="XP3 归档|*.xp3",Multiselect=true,InitialDirectory=curDir};
   if(d.ShowDialog(this)!=true||d.FileNames.Length==0)return;
   picks=d.FileNames.ToList();
  }
  var fbd=new System.Windows.Forms.FolderBrowserDialog{Description="选择批量解包输出根目录（每个包写入同名子文件夹）",SelectedPath=curDir};
  if(fbd.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
  string outRoot=fbd.SelectedPath;
  try{PatchWorkbench.RejectReparseChain(outRoot);}catch(Exception ex){MessageBox.Show(this,"输出目录无效："+ex.Message,"批量解包");return;}
  int nonEmptyDirs=0;
  foreach(string arc in picks){
   try{
    string sub=ArchiveWorkshopCore.SafeBatchSubdir(outRoot,arc);
    if(Directory.Exists(sub)&&Directory.EnumerateFileSystemEntries(sub).Any())nonEmptyDirs++;
   }catch{}
  }
  bool allowOverwrite=false;
  if(nonEmptyDirs>0){
   var ans=MessageBox.Show(this,"发现 "+nonEmptyDirs+" 个同名目标子目录已存在且非空。\n点击「是」跳过已存在同名文件（推荐），\n点击「否」允许覆盖，\n点击「取消」中止批量解包。","批量解包确认",MessageBoxButton.YesNoCancel);
   if(ans==MessageBoxResult.Cancel)return;
   allowOverwrite=ans==MessageBoxResult.No;
  }
  bool desc=descrambleBox.IsChecked==true;
  string batchEnc=CurrentEncryption();
  cts=new CancellationTokenSource();
  SetBusy(true,"正在批量解包 "+picks.Count+" 个 XP3…");
  int okArc=0,failArc=0,totFiles=0,skipEnc=0;
  var notes=new List<string>();
  try{
   await Task.Run(()=>{
    foreach(string arc in picks){
     if(cts.IsCancellationRequested)break;
     try{
       string sub=ArchiveWorkshopCore.SafeBatchSubdir(outRoot,arc);
       var items=ArchiveWorkshopCore.ParseXp3Index(arc);
       if(batchEnc=="none"&&items.Any(x=>x.IsEncrypted)){
        failArc++;notes.Add(System.IO.Path.GetFileName(arc)+": 含加密条目，已跳过（请选择 XP3 加密方式）");continue;
       }
       var r=ArchiveWorkshopCore.ExtractEntries(arc,items,sub,desc,allowOverwrite,batchEnc,null,cts.Token);
      okArc++;totFiles+=r.Written.Count;skipEnc+=r.SkippedEncrypted.Count;
      if(r.Errors.Count>0)notes.Add(System.IO.Path.GetFileName(arc)+": "+r.Errors.Count+" 项失败/跳过");
     }catch(Exception ex){failArc++;notes.Add(System.IO.Path.GetFileName(arc)+": "+ex.Message);}
    }
   });
   if(closed)return;
   string msg=String.Format("批量解包完成：成功包 {0} / 失败包 {1} · 写出文件 {2} · 跳过加密条目 {3}",okArc,failArc,totFiles,skipEnc);
   statusText.Text=msg;
   if(MessageBox.Show(this,msg+(notes.Count>0?"\n"+String.Join("\n",notes.Take(8)):"")+"\n\n是否打开输出根目录？","批量解包完成",MessageBoxButton.YesNo)==MessageBoxResult.Yes){
    try{Process.Start("explorer.exe","\""+outRoot+"\"");}catch{}
   }
  }finally{if(cts!=null)cts.Dispose();cts=null;if(!closed)SetBusy(false,null);}
 }

 void ExportCsv(){
  if(allEntries.Count==0){statusText.Text="当前没有可导出的归档条目。";return;}
  var d=new Microsoft.Win32.SaveFileDialog{Title="导出 CSV 清单",Filter="CSV 清单|*.csv",FileName=System.IO.Path.GetFileNameWithoutExtension(curArchive??"archive")+"_manifest.csv"};
  if(d.ShowDialog(this)!=true)return;
  try{ArchiveWorkshopCore.ExportManifestCsv(d.FileName,allEntries);statusText.Text="已导出 CSV 清单："+d.FileName;}
  catch(Exception ex){MessageBox.Show(this,"导出失败："+ex.Message,"导出 CSV");}
 }

 async void DumpIndex(){
  if(busy||closed)return;
  if(String.IsNullOrEmpty(curArchive)||!curArchive.EndsWith(".xp3",StringComparison.OrdinalIgnoreCase)){statusText.Text="仅 XP3 支持导出原始索引。";return;}
  var d=new Microsoft.Win32.SaveFileDialog{Title="导出 XP3 原始索引",Filter="索引文件|*.index",FileName=System.IO.Path.GetFileNameWithoutExtension(curArchive)+".index"};
  if(d.ShowDialog(this)!=true)return;
  try{
   PatchWorkbench.RejectReparseChain(d.FileName);
   string source=curArchive,target=d.FileName;
   SetBusy(true,"正在导出原始索引…");
   try{await Task.Run(()=>File.WriteAllBytes(target,ArchiveWorkshopCore.ReadRawXp3Index(source)));}
   finally{if(!closed)SetBusy(false,null);}
   statusText.Text="已导出原始索引："+d.FileName;
  }catch(Exception ex){MessageBox.Show(this,"导出失败："+ex.Message,"导出索引");}
 }

 void OpenRepackDialog(string defaultDir){
  var dlg=new Window{Title="重打包文件夹（XP3 / GARbro 可写归档）",Owner=this,Width=650,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=new SolidColorBrush(Color.FromRgb(17,27,41)),Foreground=Brushes.White};
  App.ApplyAppIcon(dlg);
  bool dlgClosed=false,dlgBusy=false;
  dlg.Closing+=(s,ev)=>{
   if(dlgBusy){ev.Cancel=true;MessageBox.Show(dlg,"正在加载/校验方案或执行打包，请等待当前任务完成后再关闭窗口。","重打包");return;}
   dlgClosed=true;
  };

  var sp=new StackPanel{Margin=new Thickness(16)};
  sp.Children.Add(new TextBlock{Text="目标格式 / 打包引擎",Foreground=new SolidColorBrush(Color.FromRgb(158,219,255))});
  var fmtSel=new ComboBox{Margin=new Thickness(0,4,0,8),Height=30};DevTheme.ApplyDarkCombo(fmtSel);
  fmtSel.Items.Add(new ComboBoxItem{Content="XP3 — 内置无加密 / krkrxp3 4 方案",Tag="xp3:builtin"});
  bool garOk=ArchiveExternal.GarbroAvailable;
  if(garOk)fmtSel.Items.Add(new ComboBoxItem{Content="XP3 — GARbro 方案库（按方案支持状态）",Tag="xp3:garbro"});
  var writableList=new List<GarWritableFormat>();
  fmtSel.SelectedIndex=(garOk&&!String.IsNullOrEmpty(curGarbroScheme))?1:0;
  sp.Children.Add(fmtSel);

  sp.Children.Add(new TextBlock{Text="源文件夹",Foreground=new SolidColorBrush(Color.FromRgb(158,219,255))});
  var srcBox=new TextBox{Text=defaultDir,Padding=new Thickness(6),Background=new SolidColorBrush(Color.FromRgb(25,42,64)),Foreground=Brushes.White,CaretBrush=Brushes.White};
  var srcRow=new DockPanel{Margin=new Thickness(0,4,0,8)};
  var srcBrowse=Btn("浏览…",Color.FromRgb(50,72,96));srcBrowse.Margin=new Thickness(6,0,0,0);DockPanel.SetDock(srcBrowse,Dock.Right);
  srcRow.Children.Add(srcBrowse);srcRow.Children.Add(srcBox);sp.Children.Add(srcRow);

  sp.Children.Add(new TextBlock{Text="输出新归档文件（绝不覆盖已有文件）",Foreground=new SolidColorBrush(Color.FromRgb(158,219,255))});
  string baseStem=System.IO.Path.GetFileName(defaultDir.TrimEnd('\\','/'));
  if(String.IsNullOrWhiteSpace(baseStem))baseStem="archive";
  var outBox=new TextBox{Text=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(defaultDir.TrimEnd('\\','/'))??defaultDir,baseStem+"_repack.xp3"),Padding=new Thickness(6),Background=new SolidColorBrush(Color.FromRgb(25,42,64)),Foreground=Brushes.White,CaretBrush=Brushes.White};
  var outRow=new DockPanel{Margin=new Thickness(0,4,0,10)};
  var outBrowse=Btn("浏览…",Color.FromRgb(50,72,96));outBrowse.Margin=new Thickness(6,0,0,0);DockPanel.SetDock(outBrowse,Dock.Right);
  outRow.Children.Add(outBrowse);outRow.Children.Add(outBox);sp.Children.Add(outRow);

  var encPanel=new StackPanel{Margin=new Thickness(0,0,0,6)};
  encPanel.Children.Add(new TextBlock{Text="XP3 加密方式（none = 标准明文，其余调用 krkrxp3）",Foreground=new SolidColorBrush(Color.FromRgb(158,219,255))});
  var encSel=new ComboBox{Margin=new Thickness(0,4,0,4),Height=30};DevTheme.ApplyDarkCombo(encSel);
  string mainEnc=CurrentEncryption();
  for(int i=0;i<ArchiveExternal.Xp3Encryptions.Length;i++){
   string encName=ArchiveExternal.Xp3Encryptions[i];
   encSel.Items.Add(new ComboBoxItem{Content=ArchiveExternal.EncryptionLabel(encName),Tag=encName});
   if(encName==mainEnc)encSel.SelectedIndex=i;
  }
  if(encSel.SelectedIndex<0)encSel.SelectedIndex=0;
  encPanel.Children.Add(encSel);
  sp.Children.Add(encPanel);

  var garPanel=new StackPanel{Margin=new Thickness(0,0,0,6),Visibility=Visibility.Collapsed};
  garPanel.Children.Add(new TextBlock{Text="GARbro XP3 加密方案（留空或 none = 标准无加密）",Foreground=new SolidColorBrush(Color.FromRgb(158,219,255))});
  var garPickRow=new DockPanel{Margin=new Thickness(0,4,0,4)};
  var garPickBtn=Btn("选择方案…",Color.FromRgb(36,108,180));garPickBtn.Margin=new Thickness(6,0,0,0);DockPanel.SetDock(garPickBtn,Dock.Right);
  var garSchemeBox=new TextBox{Text=curGarbroScheme??"",Padding=new Thickness(6),Background=new SolidColorBrush(Color.FromRgb(25,42,64)),Foreground=Brushes.White,CaretBrush=Brushes.White};
  garPickRow.Children.Add(garPickBtn);garPickRow.Children.Add(garSchemeBox);garPanel.Children.Add(garPickRow);
  var garSupportLbl=new TextBlock{Text="",FontSize=12,Foreground=new SolidColorBrush(Color.FromRgb(135,212,245)),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,4)};
  garPanel.Children.Add(garSupportLbl);
  var chkCompIdx=new CheckBox{Content="压缩 XP3 索引（compressIndex，推荐）",IsChecked=true,Foreground=Brushes.White,Margin=new Thickness(0,2,0,2)};
  var chkCompCont=new CheckBox{Content="压缩 XP3 条目内容（compressContents，可能降低兼容性）",IsChecked=false,Foreground=Brushes.White,Margin=new Thickness(0,2,0,2)};
  garPanel.Children.Add(chkCompIdx);garPanel.Children.Add(chkCompCont);
  sp.Children.Add(garPanel);

  var chkFlat=new CheckBox{Content="扁平化路径（flatten，兼容 Kirikiri patchN.xp3）",IsChecked=false,Foreground=Brushes.White,Margin=new Thickness(0,2,0,4)};
  var chkTs=new CheckBox{Content="保留文件时间戳（save-timestamps）",IsChecked=false,Foreground=Brushes.White,Margin=new Thickness(0,2,0,4)};
  var chkOmit=new CheckBox{Content="省略 UTF-16 路径终止符（omit-path-terminators）",IsChecked=true,Foreground=Brushes.White,Margin=new Thickness(0,2,0,8)};
  sp.Children.Add(chkFlat);sp.Children.Add(chkTs);sp.Children.Add(chkOmit);

  var capText=new TextBlock{
   Text=garOk?"正在异步加载 GARbro 可写格式清单…":"提示：未检测到 GARbro 运行时，当前仅可使用内置 / krkrxp3 XP3 打包。",
   FontSize=11.5,Foreground=new SolidColorBrush(Color.FromRgb(145,173,204)),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)
  };
  sp.Children.Add(capText);

  var go=Btn("开始打包",Color.FromRgb(19,127,112));
  Action<bool> setDlgBusy=b=>{
   dlgBusy=b;
   fmtSel.IsEnabled=!b;encSel.IsEnabled=!b;garPickBtn.IsEnabled=!b;
   srcBrowse.IsEnabled=!b;outBrowse.IsEnabled=!b;
   srcBox.IsEnabled=!b;outBox.IsEnabled=!b;garSchemeBox.IsEnabled=!b;
   chkFlat.IsEnabled=!b;chkCompIdx.IsEnabled=!b;chkCompCont.IsEnabled=!b;
   chkTs.IsEnabled=!b;chkOmit.IsEnabled=!b;go.IsEnabled=!b;
  };

  string selectedSchemeType=curGarbroSchemeType??"";
  List<GarSchemeEntry> cachedGarList=null;
  bool garLoadFailed=false;
  Action refreshGarStatus=()=>{
   string nm=(garSchemeBox.Text??"").Trim();
   if(nm.Length==0||String.Equals(nm,"none",StringComparison.OrdinalIgnoreCase)){
    garSupportLbl.Text="当前：标准无加密 XP3（✓ 支持）";
    garSupportLbl.Foreground=new SolidColorBrush(Color.FromRgb(118,232,190));
    return;
   }
   string tp=selectedSchemeType;
   if(cachedGarList!=null){
    var hit=cachedGarList.FirstOrDefault(x=>String.Equals(x.Title,nm,StringComparison.Ordinal));
    if(hit!=null)tp=hit.Type;
   }
   if(String.IsNullOrEmpty(tp)&&cachedGarList==null&&garOk){
    if(garLoadFailed){
     garSupportLbl.Text="方案库加载失败，点击「开始打包」时将重试校验。";
     garSupportLbl.Foreground=new SolidColorBrush(Color.FromRgb(255,208,102));
    }else{
     garSupportLbl.Text="正在校验方案支持状态…";
     garSupportLbl.Foreground=new SolidColorBrush(Color.FromRgb(135,212,245));
    }
    return;
   }
   string lbl;
   bool ok=ArchiveExternal.GetXp3RepackSupport(tp,out lbl);
   garSupportLbl.Text=(String.IsNullOrEmpty(tp)?"":("["+tp+"] "))+lbl;
   garSupportLbl.Foreground=!ok?new SolidColorBrush(Color.FromRgb(255,130,130)):(lbl.Contains("⚠")||lbl.Contains("？"))?new SolidColorBrush(Color.FromRgb(255,208,102)):new SolidColorBrush(Color.FromRgb(118,232,190));
  };
  garSchemeBox.TextChanged+=delegate{selectedSchemeType="";refreshGarStatus();};
  garPickBtn.Click+=async delegate{
   if(dlgBusy||dlgClosed)return;
   setDlgBusy(true);
   try{
    if(cachedGarList==null)cachedGarList=await Task.Run(()=>ArchiveExternal.LoadGarbroSchemes(false));
    if(dlgClosed)return;
    var picker=new GarSchemeDialog(dlg,"",cachedGarList,true);
    if(picker.ShowDialog()==true&&!String.IsNullOrEmpty(picker.SelectedScheme)){
     garSchemeBox.Text=picker.SelectedScheme;
     selectedSchemeType=picker.SelectedSchemeType??"";
     refreshGarStatus();
    }
   }catch(Exception ex){if(!dlgClosed)MessageBox.Show(dlg,"读取方案库失败："+ex.Message,"GARbro 方案库");}
   finally{if(!dlgClosed)setDlgBusy(false);}
  };

  Func<string> getSelectedMode=()=>{
   var it=fmtSel.SelectedItem as ComboBoxItem;
   return it!=null&&it.Tag is string?(string)it.Tag:"xp3:builtin";
  };
  Func<string> getTargetExt=()=>{
   string m=getSelectedMode();
   if(m.StartsWith("arc:",StringComparison.Ordinal)){
    string tag=m.Substring(4);
    var wf=writableList.FirstOrDefault(x=>String.Equals(x.Tag,tag,StringComparison.OrdinalIgnoreCase));
    if(wf!=null)return wf.PrimaryExt;
   }
   return "xp3";
  };
  string lastAutoExt="xp3";
  bool syncingOut=false,outCustomExt=false;
  outBox.TextChanged+=delegate{
   if(syncingOut)return;
   string cur=(outBox.Text??"").Trim();
   if(cur.Length>0){
    try{
     string ext=System.IO.Path.GetExtension(cur).TrimStart('.');
     outCustomExt=ext.Length>0&&!String.Equals(ext,lastAutoExt,StringComparison.OrdinalIgnoreCase);
    }catch{outCustomExt=true;}
   }
  };
  Action syncFormatUi=()=>{
   string m=getSelectedMode();
   bool isBuiltin=(m=="xp3:builtin");
   bool isGarXp3=(m=="xp3:garbro");
   encPanel.Visibility=isBuiltin?Visibility.Visible:Visibility.Collapsed;
   garPanel.Visibility=isGarXp3?Visibility.Visible:Visibility.Collapsed;
   chkTs.Visibility=isBuiltin?Visibility.Visible:Visibility.Collapsed;
   chkOmit.Visibility=isBuiltin?Visibility.Visible:Visibility.Collapsed;
   string curOut=(outBox.Text??"").Trim();
   string ext=getTargetExt();
   if(curOut.Length>0&&!curOut.EndsWith("\\")&&!curOut.EndsWith("/")&&!outCustomExt){
    try{
     syncingOut=true;
     outBox.Text=System.IO.Path.ChangeExtension(curOut,"."+ext);
     lastAutoExt=ext;
    }catch{}finally{syncingOut=false;}
   }
   if(isGarXp3)refreshGarStatus();
  };
  fmtSel.SelectionChanged+=delegate{syncFormatUi();};
  srcBrowse.Click+=delegate{try{var fbd=new System.Windows.Forms.FolderBrowserDialog{Description="选择待打包源文件夹",SelectedPath=Directory.Exists(srcBox.Text)?srcBox.Text:defaultDir};if(fbd.ShowDialog()==System.Windows.Forms.DialogResult.OK)srcBox.Text=fbd.SelectedPath;}catch(Exception ex){MessageBox.Show(dlg,ex.Message,"浏览目录");}};
  outBrowse.Click+=delegate{try{string ext=getTargetExt();string cur=outBox.Text??"";string initDir=defaultDir;string initName="archive_repack."+ext;try{string d=System.IO.Path.GetDirectoryName(cur);if(!String.IsNullOrEmpty(d)&&Directory.Exists(d))initDir=d;string fn=System.IO.Path.GetFileName(cur);if(!String.IsNullOrEmpty(fn))initName=fn;}catch{}var sfd=new Microsoft.Win32.SaveFileDialog{Title="选择输出新归档文件",Filter="目标归档 (*."+ext+")|*."+ext+"|所有文件|*.*",FileName=initName,InitialDirectory=initDir,OverwritePrompt=false};if(sfd.ShowDialog(dlg)==true){syncingOut=true;try{outBox.Text=sfd.FileName;string chosenExt="";try{chosenExt=System.IO.Path.GetExtension(sfd.FileName).TrimStart('.');}catch{}if(String.Equals(chosenExt,ext,StringComparison.OrdinalIgnoreCase)){lastAutoExt=ext;outCustomExt=false;}else outCustomExt=chosenExt.Length>0;}finally{syncingOut=false;}}}catch(Exception ex){MessageBox.Show(dlg,ex.Message,"选择输出文件");}};

  dlg.Loaded+=async delegate{
   if(!garOk||dlgClosed)return;
   try{
    var loaded=await Task.Run(()=>ArchiveExternal.LoadGarbroWritableFormats(false));
    if(dlgClosed)return;
    var gatedNotes=new List<string>();
    int directCount=0;
    foreach(var wf in loaded){
     if(wf.RequiresParams){gatedNotes.Add(wf.Tag+"（"+wf.Note+"）");continue;}
     directCount++;
     if(String.Equals(wf.Tag,"XP3",StringComparison.OrdinalIgnoreCase))continue;
     writableList.Add(wf);
     fmtSel.Items.Add(new ComboBoxItem{Content=wf.DisplayLabel,Tag="arc:"+wf.Tag});
    }
    string note="能力边界：当前运行时检测到 "+directCount+" 种可直接尝试创建的归档格式（"+writableList.Count+" 种通用 + XP3），另有 "+gatedNotes.Count+" 种受限格式。XP3 方案支持状态及已知风险请以方案列表与回读校验为准。";
    if(gatedNotes.Count>0)note+="\n暂不提供一键打包："+String.Join("；",gatedNotes);
    capText.Text=note;
   }catch(Exception wfEx){
    if(!dlgClosed)capText.Text="GARbro 格式列表加载失败（内置 / krkrxp3 XP3 仍可用）："+wfEx.Message;
   }
   if(!dlgClosed&&!String.IsNullOrWhiteSpace(garSchemeBox.Text)&&!String.Equals(garSchemeBox.Text.Trim(),"none",StringComparison.OrdinalIgnoreCase)&&String.IsNullOrEmpty(selectedSchemeType)){
    try{
     var preSchemes=await Task.Run(()=>ArchiveExternal.LoadGarbroSchemes(false));
     if(dlgClosed)return;
     cachedGarList=preSchemes;
     garLoadFailed=false;
     refreshGarStatus();
    }catch{
     if(!dlgClosed){
      garLoadFailed=true;
      refreshGarStatus();
     }
    }
   }
  };

  dlg.PreviewKeyDown+=(s,ev)=>{if(ev.Key==System.Windows.Input.Key.Escape&&!dlgBusy&&!(System.Windows.Input.Keyboard.FocusedElement is ComboBox)&&!(System.Windows.Input.Keyboard.FocusedElement is ComboBoxItem)){ev.Handled=true;dlg.Close();}};
  go.Click+=async delegate{
   if(dlgBusy||dlgClosed)return;
   string src=(srcBox.Text??"").Trim(),dst=(outBox.Text??"").Trim(),mode=getSelectedMode();
   bool flatten=chkFlat.IsChecked==true;
   string chosenEnc="none";
   var encItem=encSel.SelectedItem as ComboBoxItem;
   if(encItem!=null&&encItem.Tag is string)chosenEnc=(string)encItem.Tag;
   string garScheme=(garSchemeBox.Text??"").Trim();
   bool compIdx=chkCompIdx.IsChecked==true,compCont=chkCompCont.IsChecked==true;
   var opts=new Xp3RepackOptions{Flatten=flatten,SaveTimestamps=chkTs.IsChecked==true,OmitPathTerminators=chkOmit.IsChecked==true,Encryption=chosenEnc,CompressIndex=compIdx,CompressContents=compCont};

   setDlgBusy(true);
   try{
    if(mode=="xp3:garbro"&&garScheme.Length>0&&!String.Equals(garScheme,"none",StringComparison.OrdinalIgnoreCase)){
     if(cachedGarList==null)cachedGarList=await Task.Run(()=>ArchiveExternal.LoadGarbroSchemes(false));
     if(dlgClosed)return;
     var hit=cachedGarList.FirstOrDefault(x=>String.Equals(x.Title,garScheme,StringComparison.Ordinal));
     if(hit!=null){
      string supLbl;
      if(!ArchiveExternal.GetXp3RepackSupport(hit.Type,out supLbl)){MessageBox.Show(dlg,"该方案（"+hit.Type+"）"+supLbl+"，无法用于重打包。","重打包");return;}
      if((supLbl.Contains("⚠")||supLbl.Contains("？"))&&MessageBox.Show(dlg,"方案「"+garScheme+"」（"+hit.Type+"）状态："+supLbl+"\n\n建议打包后务必执行回读校验。仍要继续吗？","重打包风险提示",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
     }else{
      MessageBox.Show(dlg,"未在方案库中找到方案「"+garScheme+"」，请点击「选择方案…」选取有效标题。","重打包");return;
     }
    }
    var repackWarns=new List<string>();
    int cnt=await Task.Run(()=>{
     if(mode=="xp3:builtin")return ArchiveWorkshopCore.RepackDirectoryToXp3(src,dst,opts);
     if(mode=="xp3:garbro")return ArchiveExternal.RepackXp3WithGarbroScheme(src,dst,garScheme,opts,out repackWarns);
     return ArchiveExternal.RepackGenericArchive(mode.Substring(4),src,dst,flatten,out repackWarns);
    });
    if(dlgClosed)return;
    string doneMsg=mode=="xp3:builtin"
     ?"打包完成（内置 / krkrxp3 输出，建议回读验证）："
     :"打包完成（已校验桥接完成协议与文件大小，建议回读验证）：";
    doneMsg+=cnt+" 个文件\n"+dst;
    if(repackWarns.Count>0){
     doneMsg+="\n\n⚠ 清理警告（请检查临时文件或目录）：\n"+String.Join("\n",repackWarns.ToArray());
     MessageBox.Show(dlg,doneMsg,"重打包完成（含警告）",MessageBoxButton.OK,MessageBoxImage.Warning);
    }else{
     MessageBox.Show(dlg,doneMsg,"重打包完成");
    }
    dlgBusy=false;dlgClosed=true;dlg.Close();LoadLocalDir(System.IO.Path.GetDirectoryName(dst));
   }catch(Exception ex){if(!dlgClosed)MessageBox.Show(dlg,"打包失败："+ex.Message,"重打包");}
   finally{if(!dlgClosed)setDlgBusy(false);}
  };
  sp.Children.Add(go);dlg.Content=sp;syncFormatUi();dlg.ShowDialog();
 }

 async void OpenGarSchemeDialog(){
  if(busy||closed)return;
  if(!ArchiveExternal.GarbroAvailable){
   MessageBox.Show(this,"未找到内置 GARbro 运行时。\n\n请确认运行时目录下存在 runtime\\GARbro（含 GameRes.dll 与 GameData\\Formats.dat）及 runtime\\garbro-bridge\\garbro_bridge.exe。","GARbro 方案库");
   return;
  }
  if(String.IsNullOrEmpty(curArchive)){MessageBox.Show(this,"请先在左侧打开一个归档，再选择 GARbro 方案。","GARbro 方案库");statusText.Text="请先在左侧打开一个归档。";return;}
  SetBusy(true,"正在加载 GARbro 方案库…");
  List<GarSchemeEntry> schemes=null;
  try{schemes=await Task.Run(()=>ArchiveExternal.LoadGarbroSchemes(false));}
  catch(Exception ex){if(!closed)MessageBox.Show(this,"无法读取 GARbro 方案库："+ex.Message,"GARbro 方案库");return;}
  finally{if(!closed)SetBusy(false,null);}
  if(closed)return;
  if(schemes==null||schemes.Count==0){MessageBox.Show(this,"GARbro 方案库为空。","GARbro 方案库");return;}
  var dlg=new GarSchemeDialog(this,curArchive,schemes);
  if(dlg.ShowDialog()!=true||String.IsNullOrEmpty(dlg.SelectedScheme))return;
  string scheme=dlg.SelectedScheme;
  curGarbroScheme=scheme;
  curGarbroSchemeType=dlg.SelectedSchemeType??"";
  statusText.Text="已选择 GARbro 方案："+scheme+(dlg.UsedAuto?"（自动试探）":"");
  IList<ArchiveEntryItem> targets=null;
  var sel=GetSelectedEntries();
  if(sel.Count>0){
   var ans=MessageBox.Show(this,"要用方案「"+scheme+"」解包哪些内容？\n\n是：仅解包右侧选中的 "+sel.Count+" 项\n否：解包整个归档（"+allEntries.Count+" 项）\n取消：先只选定方案，不解包","GARbro 方案库",MessageBoxButton.YesNoCancel);
   if(ans==MessageBoxResult.Cancel)return;
   if(ans==MessageBoxResult.Yes)targets=sel;
  }else{
   var ans=MessageBox.Show(this,"已选择方案「"+scheme+"」。\n\n现在解包整个归档（"+allEntries.Count+" 项）吗？\n点击「否」可先只选定方案，不解包。","GARbro 方案库",MessageBoxButton.YesNo);
   if(ans!=MessageBoxResult.Yes)return;
  }
  await RunGarbroSchemeExtract(scheme,targets);
 }

 async Task RunGarbroSchemeExtract(string scheme,IList<ArchiveEntryItem> targets){
  if(busy||closed||String.IsNullOrEmpty(curArchive))return;
  var fbd=new System.Windows.Forms.FolderBrowserDialog{Description="选择 GARbro 解包输出目录",SelectedPath=curDir};
  if(fbd.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
  string outDir=fbd.SelectedPath;
  bool allowOverwrite=false;
  try{
   PatchWorkbench.RejectReparseChain(outDir);
   if(Directory.Exists(outDir)&&Directory.EnumerateFileSystemEntries(outDir).Any()){
    var ans=MessageBox.Show(this,"输出目录非空：\n"+outDir+"\n\n点击「是」仅写入新文件（跳过已存在同名文件），\n点击「否」允许覆盖同名文件，\n点击「取消」中止解包。","确认输出目录",MessageBoxButton.YesNoCancel);
    if(ans==MessageBoxResult.Cancel)return;
    allowOverwrite=ans==MessageBoxResult.No;
   }
  }catch(Exception ex){MessageBox.Show(this,"无法使用输出目录："+ex.Message,"GARbro 解包");return;}
  await DoGarbroExtract(scheme,targets,outDir,allowOverwrite);
 }

 void ShowHelp(){
  MessageBox.Show(this,
   "归档浏览器使用说明：\n\n"+
   "1. 左侧浏览本地目录：单击可快速识别的归档（.xp3 / .zip 等）即自动在右侧读取目录；按住 Ctrl / Shift 多选多个 .xp3 后点「批量解包 XP3…」可按当前加密方式分别解包到同名子文件夹。双击目录进入；双击其他文件用系统默认程序打开。\n"+
   "2. 右侧支持目录树 / 列表视图切换（条目 >2000 自动切列表）、文件名筛选、展开/折叠全部、文本与图片预览、导出 CSV 清单与导出 XP3 原始索引。\n"+
   "3. XP3 加密：先在右侧「XP3 加密方式」选择 neko_vol0 / neko_vol0_steam / neko_vol1 / neko_vol1_steam，再预览或解包；未知方案可使用顶栏「GARbro 方案库」，支持搜索、按类型筛选与自动试探当前列表前 240 个方案。方案确认后可选择解包全部或仅解包选中项。\n"+
   "4. GARbro 通用归档：XP3 / ZIP 可直接读取与解包；其他受 GARbro 支持的归档（如 7z / rar 等）在 GARbro 运行时可用时，可直接浏览目录并解包，也可选择方案库中的方案。\n"+
   "5. 左下角「打包当前文件夹为 XP3…」支持 none 及四种内置加密方式，以及 flatten / save-timestamps / omit-path-terminators；先写临时文件再发布，不覆盖原包。\n"+
   "6. 顶栏「BlueKiri 文本工具」提供 拆分 .ks / 回填 .ks / TL 读取 / TL 回填。",
   "归档浏览器说明");
 }
}
