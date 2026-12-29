using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Drawing.Drawing2D;

public static class OutlinedText {
 public static string Normalize(string line){
  if(line.StartsWith("[")&&line.EndsWith("|")&&line.Length>3)return "「"+line.Substring(1,line.Length-2).Trim()+"」";
  return line;
 }
 public static Bitmap Prepare(Bitmap input,int threshold=30,int radius=2,int scale=3){
  int w=input.Width,h=input.Height;
  if((long)w*h>1300000)scale=1;
  using(var mask=input.Clone(new Rectangle(0,0,w,h),PixelFormat.Format32bppArgb)){

   var data=mask.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
   try{
    int stride=data.Stride;
    var bytes=new byte[stride*h];
    Marshal.Copy(data.Scan0,bytes,0,bytes.Length);
    var values=new byte[w*h];
    for(int y=0;y<h;y++)for(int x=0;x<w;x++){
     int i=y*stride+x*4;
     values[y*w+x]=Math.Min(bytes[i],Math.Min(bytes[i+1],bytes[i+2]));
    }
    for(int y=0;y<h;y++)for(int x=0;x<w;x++){
     int i=y*stride+x*4;
     int v=values[y*w+x];bool contrast=false;
     if(v>=threshold && Math.Max(bytes[i],Math.Max(bytes[i+1],bytes[i+2]))-v<10){
      for(int d=1;d<=radius&&!contrast;d++){
       contrast=(y+d<h&&values[(y+d)*w+x]<88)||(y>=d&&values[(y-d)*w+x]<88)||
        (x>=d&&values[y*w+x-d]<88)||(x+d<w&&values[y*w+x+d]<88);
      }
     }
     bytes[i]=bytes[i+1]=bytes[i+2]=contrast?(byte)Math.Max(0,255-(v-threshold)*255/(235-threshold)):(byte)255;bytes[i+3]=255;
    }
    Marshal.Copy(bytes,0,data.Scan0,bytes.Length);
   }finally{mask.UnlockBits(data);}
   var result=new Bitmap(w*scale+32,h*scale+32);
   using(var g=Graphics.FromImage(result)){
    g.Clear(Color.White);g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    g.DrawImage(mask,16,16,w*scale,h*scale);
   }
   return result;
  }
 }
}
