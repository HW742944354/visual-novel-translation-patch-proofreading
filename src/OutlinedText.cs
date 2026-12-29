using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

public static class OutlinedText {
 public static int EditDistance(string a,string b){
  if(String.IsNullOrEmpty(a))return b==null?0:b.Length;
  if(String.IsNullOrEmpty(b))return a.Length;
  int m=a.Length,n=b.Length;
  if(Math.Abs(m-n)>8)return Math.Abs(m-n);
  var prev=new int[n+1];var curr=new int[n+1];
  for(int j=0;j<=n;j++)prev[j]=j;
  for(int i=1;i<=m;i++){
   curr[0]=i;
   for(int j=1;j<=n;j++){
    int cost=a[i-1]==b[j-1]?0:1;
    curr[j]=Math.Min(Math.Min(curr[j-1]+1,prev[j]+1),prev[j-1]+cost);
   }
   var tmp=prev;prev=curr;curr=tmp;
  }
  return prev[n];
 }
 public static double Similarity(string a,string b){
  if(String.IsNullOrEmpty(a)&&String.IsNullOrEmpty(b))return 1.0;
  int max=Math.Max(a==null?0:a.Length,b==null?0:b.Length);
  if(max==0)return 1.0;
  return 1.0-(double)EditDistance(a,b)/max;
 }
 public static int OddPenalty(string s){
  if(String.IsNullOrEmpty(s))return 100;
  return Regex.Matches(s,@"[^A-Za-z0-9\s.,'""!?:;\-()\[\]{}|「」…~—éÉ]").Count*8;
 }
 public static string Normalize(string line){
  if(String.IsNullOrEmpty(line))return "";
  string s=line.Trim();
  // Strip clear background-artifact currency/symbol specks inside English OCR (never touch accented letters like é)
  s=Regex.Replace(s,@"[€£¥¢®©™§°¤]","");
  s=Regex.Replace(s,@"\s{2,}"," ").Trim();
  // Repair box-drawing corner ┌ (U+250C) misread for 「
  if(s.StartsWith("┌"))s="「"+s.Substring(1).TrimStart();
  // Repair trailing 」 misread as uppercase J right after sentence punctuation (e.g. ".J", "!J", "?J")
  s=Regex.Replace(s,@"([.!?…])J$","$1」");
  // Repair common English Tesseract/RapidOCR misreads of Japanese corner brackets 「...」 without breaking [tag] or normal (...)
  if(s.Length>3){
   bool isVarTag=s.StartsWith("[")&&s.EndsWith("]")&&!s.Contains(" ");
   bool isRealParen=s.StartsWith("(")&&s.EndsWith(")");
   if(!isVarTag&&!isRealParen){
    var m=Regex.Match(s,@"^[~\[「'‘´/\(]\s*(.+?)\s*[|_\]」]$");
    if(m.Success){
     bool realSingleQuote=s.StartsWith("'")&&s.EndsWith("'");
     bool openHint=s[0]=='['||s[0]=='~'||s[0]=='「'||s[0]=='/'||s[0]=='(';
     bool closeHint=s.EndsWith("|")||s.EndsWith("_")||s.EndsWith("」");
     if(!realSingleQuote&&(closeHint||(openHint&&s.EndsWith("]"))))s="「"+m.Groups[1].Value.Trim()+"」";
    }
   }
  }
  // Repair unpaired opening [ or closing ] left when RapidOCR misses one half of 「...」 (never touch [tag] or paired brackets)
  if(s.Length>3&&s.Contains(" ")){
   if(s.StartsWith("[")&&!s.Contains("]")&&Regex.IsMatch(s,@"[.?!…""']$")){
    s="「"+s.Substring(1).TrimStart();
   }else if(s.EndsWith("]")&&!s.Contains("[")&&(s.StartsWith("...")||s.StartsWith("…")||Regex.IsMatch(s,@"[.?!…""']\]$"))){
    s=s.Substring(0,s.Length-1).TrimEnd()+"」";
   }
  }
  // Repair closing 」 misread as ! after a period on an opened 「 quote (e.g. 「Wait.! -> 「Wait.」)
  if(s.StartsWith("「")&&!s.Contains("」")&&s.EndsWith(".!"))s=s.Substring(0,s.Length-1)+"」";
  // Repair opening 「 glued onto a capitalized word as leading I (e.g. IWait...」 / II'm...」)
  if(s.EndsWith("」")&&!s.Contains("「")&&Regex.IsMatch(s,@"^I([A-Z][a-z]|I['\s])"))s="「"+s.Substring(1);
  // Repair leading or standalone pronoun I misread as vertical bar |
  s=Regex.Replace(s,@"^([「『]?)\s*\|(\s+[A-Za-z])","$1I$2");
  s=Regex.Replace(s,@"(\s)\|(\s+[a-z])","$1I$2");
  return s.Trim();
 }
 public static Bitmap Prepare(Bitmap input,int neutralCutoff=30,int radius=2,int scale=3,int darkCutoff=88,int bgDist=60){
  int w=input.Width,h=input.Height;
  if((long)w*h>1300000)scale=1;
  using(var src=input.Clone(new Rectangle(0,0,w,h),PixelFormat.Format32bppArgb)){
   var data=src.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
   try{
    int stride=data.Stride;
    var bytes=new byte[stride*h];
    Marshal.Copy(data.Scan0,bytes,0,bytes.Length);
    int n=w*h;
    var luma=new int[n];
    var rArr=new int[n];
    var gArr=new int[n];
    var bArr=new int[n];
    var minArr=new int[n];
    var maxArr=new int[n];
    var chroma=new int[n];
    var isDark=new bool[n];
    int darkCount=0;
    for(int y=0;y<h;y++){
     int rowOff=y*stride,idxOff=y*w;
     for(int x=0;x<w;x++){
      int i=rowOff+x*4,p=idxOff+x;
      int b=bytes[i],g=bytes[i+1],r=bytes[i+2];
      bArr[p]=b;gArr[p]=g;rArr[p]=r;
      int mn=Math.Min(r,Math.Min(g,b));
      int mx=Math.Max(r,Math.Max(g,b));
      minArr[p]=mn;maxArr[p]=mx;chroma[p]=mx-mn;
      int lv=(299*r+587*g+114*b)/1000;
      luma[p]=lv;
      if(mn<=darkCutoff||lv<=darkCutoff){isDark[p]=true;darkCount++;}
     }
    }
    // Require >72% dark before switching to light-on-dark mode so shadowed CG patches do not flip mode unpredictably
    bool darkBg=darkCount>(n*72)/100;
    var nearDark=new bool[n];
    var dirty=new bool[n];
    int dr=radius+2;
    if(!darkBg){
     for(int y=0;y<h;y++){
      for(int x=0;x<w;x++){
       if(!isDark[y*w+x])continue;
       int y0=Math.Max(0,y-radius),y1=Math.Min(h-1,y+radius);
       int x0=Math.Max(0,x-radius),x1=Math.Min(w-1,x+radius);
       for(int ny=y0;ny<=y1;ny++){int noff=ny*w;for(int nx=x0;nx<=x1;nx++)nearDark[noff+nx]=true;}
       int dy0=Math.Max(0,y-dr),dy1=Math.Min(h-1,y+dr);
       int dx0=Math.Max(0,x-dr),dx1=Math.Min(w-1,x+dr);
       for(int ny=dy0;ny<=dy1;ny++){int noff=ny*w;for(int nx=dx0;nx<=dx1;nx++)dirty[noff+nx]=true;}
      }
     }
    }
    var outBytes=new byte[stride*h];
    for(int y=0;y<h;y++){
     int rowOff=y*stride,idxOff=y*w;
     for(int x=0;x<w;x++){
      int p=idxOff+x,i=rowOff+x*4;
      byte gray=255;
      if(darkBg){
       // Light text on dark/heavily shadowed background (keep pastel/bright text, reject deep shadow CG midtones)
       int lv=luma[p],ch=chroma[p];
       if(lv>=150&&(ch<=135||minArr[p]>=140)){
        int ink=Math.Min(255,Math.Max(0,(lv-140)*255/100));
        gray=(byte)(255-ink);
       }
      }else if(nearDark[p]&&!isDark[p]){
       int mn=minArr[p],mx=maxArr[p],ch=chroma[p],lv=luma[p];
       if(ch<12&&mn>=neutralCutoff){
        // Crisp neutral white/grey anti-aliased stroke without colored-bg halo bleed
        gray=(byte)Math.Max(0,Math.Min(255,255-(mn-neutralCutoff)*255/Math.Max(1,235-neutralCutoff)));
       }else if(lv>=155&&mx>=200&&ch>=10&&ch<=135){
        // Pastel/bright colored outlined text (pink, blue, gold) separated from local clean bg; rejects neon/high-sat CG blobs
        int sumR=0,sumG=0,sumB=0,cnt=0;
        for(int d=4;d<=26&&cnt<4;d+=2){
         if(y-d>=0&&!dirty[(y-d)*w+x]){int q=(y-d)*w+x;sumR+=rArr[q];sumG+=gArr[q];sumB+=bArr[q];cnt++;}
         if(y+d<h&&!dirty[(y+d)*w+x]){int q=(y+d)*w+x;sumR+=rArr[q];sumG+=gArr[q];sumB+=bArr[q];cnt++;}
        }
        if(cnt<2){
         for(int d=6;d<=30&&cnt<4;d+=3){
          if(x-d>=0&&!dirty[y*w+x-d]){int q=y*w+x-d;sumR+=rArr[q];sumG+=gArr[q];sumB+=bArr[q];cnt++;}
          if(x+d<w&&!dirty[y*w+x+d]){int q=y*w+x+d;sumR+=rArr[q];sumG+=gArr[q];sumB+=bArr[q];cnt++;}
         }
        }
        if(cnt>0){
         int br=sumR/cnt,bg=sumG/cnt,bb=sumB/cnt;
         int bl=(299*br+587*bg+114*bb)/1000;
         int dist=Math.Abs(rArr[p]-br)+Math.Abs(gArr[p]-bg)+Math.Abs(bArr[p]-bb);
         if(dist>=bgDist&&lv>=bl-5){
          int ink=Math.Min(255,Math.Max(0,(dist-bgDist)*255/90+100));
          if(lv>=210&&dist>=bgDist+30)ink=255;
          gray=(byte)(255-ink);
         }
        }
       }
      }
      outBytes[i]=gray;outBytes[i+1]=gray;outBytes[i+2]=gray;outBytes[i+3]=255;
     }
    }
    Marshal.Copy(outBytes,0,data.Scan0,outBytes.Length);
   }finally{src.UnlockBits(data);}
   var result=new Bitmap(w*scale+32,h*scale+32);
   using(var g=Graphics.FromImage(result)){
    g.Clear(Color.White);
    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    g.DrawImage(src,16,16,w*scale,h*scale);
   }
   return result;
  }
 }
}
