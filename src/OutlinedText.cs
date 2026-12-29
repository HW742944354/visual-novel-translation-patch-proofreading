using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

public static class OutlinedText {
 public static string Normalize(string line){
  if(String.IsNullOrEmpty(line))return "";
  string s=line.Trim();
  // Repair common English Tesseract misreads of Japanese corner brackets 「...」 without breaking [tag] variables
  if(s.Length>3){
   bool isVarTag=s.StartsWith("[")&&s.EndsWith("]")&&!s.Contains(" ");
   if(!isVarTag){
    var m=Regex.Match(s,@"^[~\[「'‘´]\s*(.+?)\s*[|_\]」]$");
    if(m.Success){
     bool realSingleQuote=s.StartsWith("'")&&s.EndsWith("'")&&!s.EndsWith("」");
     bool openBracket=(s[0]=='['||s[0]=='~'||s[0]=='「')||(s.EndsWith("|")||s.EndsWith("_")||s.EndsWith("」"));
     if(!realSingleQuote&&openBracket)s="「"+m.Groups[1].Value.Trim()+"」";
    }
   }
  }
  // Repair common leading or standalone pronoun I misread as vertical bar |
  s=Regex.Replace(s,@"^([「『]?)\s*\|(\s+[A-Za-z])","$1I$2");
  s=Regex.Replace(s,@"(\s)\|(\s+[a-z])","$1I$2");
  return s;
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
      minArr[p]=mn;chroma[p]=mx-mn;
      int lv=(299*r+587*g+114*b)/1000;
      luma[p]=lv;
      if(mn<=darkCutoff||lv<=darkCutoff){isDark[p]=true;darkCount++;}
     }
    }
    bool darkBg=darkCount>n/2;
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
       // Light text on dark background without requiring an outline
       if(luma[p]>=120){
        int ink=Math.Min(255,Math.Max(0,(luma[p]-110)*255/120));
        gray=(byte)(255-ink);
       }
      }else if(nearDark[p]&&!isDark[p]){
       int mn=minArr[p],ch=chroma[p],lv=luma[p];
       if(ch<12&&mn>=neutralCutoff){
        // Crisp neutral white/grey anti-aliased stroke without colored-bg halo bleed
        gray=(byte)Math.Max(0,Math.Min(255,255-(mn-neutralCutoff)*255/Math.Max(1,235-neutralCutoff)));
       }else if(lv>=120&&ch>=10){
        // Tinted/colored outlined text (pink, blue, gold, etc.) separated from local clean background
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
