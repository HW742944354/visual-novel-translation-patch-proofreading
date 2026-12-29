using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Security.Cryptography;

static class Japanese {
 const string Lib="tesseract50.dll";
 public const string Label="日本語 · 本地";
 static string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VNTranslate","ocr-jpn");
 static string model=Path.Combine(root,"tessdata","jpn.traineddata");
 public static bool Installed {get{return File.Exists(model);}}
  public const string English="English · 本地";
 static string english=Path.Combine(root,"tessdata","eng.traineddata");
 public static bool HasEnglish {get{return File.Exists(english);}}
 static string active;
 static IntPtr api;public static int Confidence{get;private set;}
 public static void SetConfidence(int value){Confidence=value;}
 [DllImport(Lib)] static extern int TessBaseAPIMeanTextConf(IntPtr h);
 [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr LoadLibraryEx(string file,IntPtr zero,uint flags);
 [DllImport(Lib)] static extern IntPtr TessBaseAPICreate();
 [DllImport(Lib)] static extern int TessBaseAPIInit3(IntPtr h,string data,string language);
 [DllImport(Lib)] static extern void TessBaseAPIDelete(IntPtr h);
 [DllImport(Lib)] static extern void TessBaseAPISetPageSegMode(IntPtr h,int mode);
 [DllImport(Lib)] static extern void TessBaseAPISetImage(IntPtr h,IntPtr data,int width,int height,int bpp,int stride);
 [DllImport(Lib)] static extern IntPtr TessBaseAPIGetUTF8Text(IntPtr h);
 [DllImport(Lib)] static extern void TessDeleteText(IntPtr data);
 static void Verify(string name,string expected){
  using(var sha=SHA256.Create())using(var input=File.OpenRead(Path.Combine(root,name)))
   if(BitConverter.ToString(sha.ComputeHash(input)).Replace("-","")!=expected)throw new IOException("OCR 组件校验失败，请重新安装。");
 }
 static void Init(string lang){if(active!=lang)Close();
  if(api!=IntPtr.Zero)return;
  Verify("leptonica-1.82.0.dll","DFCB3E6ED0B16BC55BFDBCF53543CFE42A354B87C3E35BD3A95EEBF005D73E76");
  Verify(Lib,"DE4D04EC75095374D98F5DD7A60D14D7E2E0F76589DB693ECCF7AE658BE8CB2B");
  if(lang=="eng")Verify(english,"7D4322BD2A7749724879683FC3912CB542F19906C83BCC1A52132556427170B2");else Verify(model,"1F5DE9236D2E85F5FDF4B3C500F2D4926F8D9449F28F5394472D9E8D83B91B4D");
  if(LoadLibraryEx(Path.Combine(root,Lib),IntPtr.Zero,0x900)==IntPtr.Zero)throw new IOException("无法加载本地 OCR，请检查 VC++ x64 运行库。");
  var h=TessBaseAPICreate();
  if(TessBaseAPIInit3(h,Path.GetDirectoryName(model),lang)!=0){TessBaseAPIDelete(h);throw new IOException("未能打开识别语言包。");}
  TessBaseAPISetPageSegMode(h,6);api=h;active=lang;
 }
 static readonly object gate=new object();
 public static void Close(){lock(gate){if(api!=IntPtr.Zero)TessBaseAPIDelete(api);api=IntPtr.Zero;}}
 public static string Read(Bitmap image){lock(gate)return Recognize(image,"jpn");}
 public static string ReadEnglish(Bitmap image){lock(gate)return Recognize(image,"eng");}
 static string Recognize(Bitmap image,string lang){
  Init(lang);
  var data=image.LockBits(new Rectangle(0,0,image.Width,image.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
  try{
   TessBaseAPISetImage(api,data.Scan0,image.Width,image.Height,4,data.Stride);
   IntPtr value=TessBaseAPIGetUTF8Text(api);Confidence=TessBaseAPIMeanTextConf(api);if(value==IntPtr.Zero)return "";
   try{
    int len=0;while(Marshal.ReadByte(value,len)!=0)len++;
    var bytes=new byte[len];Marshal.Copy(value,bytes,0,len);return Encoding.UTF8.GetString(bytes).Trim();
   }finally{TessDeleteText(value);}
  }finally{image.UnlockBits(data);}
 }
}
