using System;

static class Lang {
 // SourceLang: 0=auto, 1=ja, 2=en, 3=zh, 4=zt
 // TargetLang: 0=zh, 1=en, 2=ja, 3=zt
 public static readonly string[] SrcNames={"自动检测","日语","英语","简体中文","繁体中文"};
 public static readonly string[] DstNames={"简体中文","英语","日语","繁体中文"};
 public static readonly string[] SrcCodes={"auto","ja","en","zh","zt"};
 public static readonly string[] DstCodes={"zh","en","ja","zt"};

 public static int ClampSrc(int v){return v>=0&&v<SrcCodes.Length?v:0;}
 public static int ClampDst(int v){return v>=0&&v<DstCodes.Length?v:0;}
 public static string SrcCode(int src){return SrcCodes[ClampSrc(src)];}
 public static string DstCode(int dst){return DstCodes[ClampDst(dst)];}
 public static string SrcName(int src){return SrcNames[ClampSrc(src)];}
 public static string DstName(int dst){return DstNames[ClampDst(dst)];}

 public static bool IsDefaultToZh(int src,int dst){
  src=ClampSrc(src);dst=ClampDst(dst);
  return dst==0&&src<=2;
 }
 public static string PairKey(int src,int dst){
  return SrcCode(src)+"-"+DstCode(dst);
 }
 public static string PairLabel(int src,int dst){
  return SrcName(src)+" → "+DstName(dst);
 }
 public static string DetectScript(string text){
  if(String.IsNullOrEmpty(text))return "en";
  bool hasKana=false,hasHan=false,hasLatin=false;
  foreach(char c in text){
   if((c>=0x3040&&c<=0x30FF)||(c>=0x31F0&&c<=0x31FF)||(c>=0xFF66&&c<=0xFF9F)){hasKana=true;break;}
   if(c>=0x4E00&&c<=0x9FFF)hasHan=true;
   else if((c>='A'&&c<='Z')||(c>='a'&&c<='z'))hasLatin=true;
  }
  if(hasKana)return "ja";
  if(hasHan)return "zh";
  if(hasLatin)return "en";
  return "en";
 }
 public static string ResolveSrcCode(int src,string text){
  string code=SrcCode(src);
  return code=="auto"?DetectScript(text):code;
 }
 public static string ArgosRoute(int src,int dst,string text){
  string sc=ResolveSrcCode(src,text);
  string dc=DstCode(dst);
  if(sc==dc)return sc+"-"+dc;
  return sc+"-"+dc;
 }
 public static string[] RequiredArgosFolders(string route){
  switch(route){
   case "en-zh": return new[]{"translate-en_zh-1_9"};
   case "ja-en": return new[]{"ja_en"};
   case "ja-zh": return new[]{"ja_en","translate-en_zh-1_9"};
   case "zh-en": return new[]{"translate-zh_en-1_9"};
   case "en-ja": return new[]{"en_ja"};
   case "zh-ja": return new[]{"translate-zh_en-1_9","en_ja"};
   case "auto-zh": return new[]{"translate-en_zh-1_9"};
   default: return new string[0];
  }
 }
 public static bool IsSupportedArgosRoute(int src,int dst){
  string sc=SrcCode(src),dc=DstCode(dst);
  if(sc=="auto")return dc=="zh"||dc=="en"||dc=="ja";
  if(sc==dc)return false;
  string r=sc+"-"+dc;
  return r=="en-zh"||r=="ja-zh"||r=="zh-en"||r=="zh-ja"||r=="ja-en"||r=="en-ja";
 }
 public static string GoogleCode(string code){
  if(code=="zt")return "zh-TW";
  if(code=="zh")return "zh-CN";
  return code;
 }
 public static string MyMemoryCode(string code){
  if(code=="zt")return "zh-TW";
  if(code=="zh")return "zh-CN";
  return code;
 }
 public static string DeepLCode(string code,bool isSrc){
  if(code=="auto")return "";
  if(code=="en")return isSrc?"EN":"EN-US";
  if(code=="ja")return "JA";
  if(code=="zh")return isSrc?"ZH":"ZH-HANS";
  if(code=="zt")return isSrc?"ZH":"ZH-HANT";
  return code.ToUpperInvariant();
 }
 public static string LibreCode(string code){
  if(code=="zt")return "zh-Hant";
  if(code=="zh")return "zh";
  return code;
 }
 public static string DeepTranslatorCode(string code){
  if(code=="zt")return "zh-TW";
  if(code=="zh")return "zh-CN";
  return code;
 }
 public static string PromptInstruction(int src,int dst){
  src=ClampSrc(src);dst=ClampDst(dst);
  if(dst==0&&src==0)return "";
  string srcDesc=src==0?"自动识别":SrcName(src);
  string dstDesc=DstName(dst);
  return "Source language: "+srcDesc+". Target language: "+dstDesc+". Return only the translation in "+dstDesc+".";
 }
 public static void Swap(int src,int dst,out int newSrc,out int newDst){
  src=ClampSrc(src);dst=ClampDst(dst);
  if(src==0){
   // Auto -> X swaps to X -> 简体中文 (or X -> 英语 if X is already 简体中文)
   if(dst==0){newSrc=3;newDst=1;}
   else if(dst==1){newSrc=2;newDst=0;}
   else if(dst==2){newSrc=1;newDst=0;}
   else{newSrc=4;newDst=0;}
   return;
  }
  // Map between SrcCodes {auto=0, ja=1, en=2, zh=3, zt=4} and DstCodes {zh=0, en=1, ja=2, zt=3}
  int mappedSrc=dst==0?3:dst==1?2:dst==2?1:4;
  int mappedDst=src==1?2:src==2?1:src==3?0:3;
  newSrc=mappedSrc;newDst=mappedDst;
 }
}
