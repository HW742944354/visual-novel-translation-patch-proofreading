using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Windows.Forms;
using System.Security.Cryptography;

class Setup {
 const string RuntimeResource="VNTranslate-Runtime.zip";
 static string AppDir {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","VNTranslate");}}
 static string Target {get{return Path.Combine(AppDir,"VNTranslate.exe");}}
 static string Shortcut {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"VNTranslate.lnk");}}
 static byte[] ReadResource(string name){
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(name)){
   if(s==null)throw new IOException("缺少内嵌资源："+name);
   using(var m=new MemoryStream()){s.CopyTo(m);return m.ToArray();}
  }
 }
 static byte[] Payload(){return ReadResource("VNTranslate.exe");}
 static string Digest(byte[] bytes){using(var h=SHA256.Create())return Convert.ToBase64String(h.ComputeHash(bytes));}
 static void InstallRuntime(string runtimeDir){
  string root=Path.GetFullPath(runtimeDir);
  if(!root.EndsWith(Path.DirectorySeparatorChar.ToString(),StringComparison.Ordinal))root+=Path.DirectorySeparatorChar;
  Directory.CreateDirectory(root);
  using(var ms=Assembly.GetExecutingAssembly().GetManifestResourceStream(RuntimeResource))
  using(var zip=new ZipArchive(ms,ZipArchiveMode.Read)){
   if(zip.Entries.Count>50000)throw new IOException("运行时文件过多");
   long left=2048L*1024*1024;
   byte[] buffer=new byte[65536];
   foreach(var e in zip.Entries){
    string rel=(e.FullName??"").Replace('\\','/').TrimStart('/');
    if(rel.Length==0)continue;
    string dest=Path.GetFullPath(Path.Combine(root,rel.Replace('/','\\')));
    if(!dest.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new IOException("非法的运行时条目："+e.FullName);
    if(rel.EndsWith("/",StringComparison.Ordinal)){Directory.CreateDirectory(dest);continue;}
    Directory.CreateDirectory(Path.GetDirectoryName(dest));
    if(e.Length>left)throw new IOException("运行时过大");
    using(var es=e.Open())using(var fs=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     long remaining=e.Length;int n;
     while((n=es.Read(buffer,0,buffer.Length))>0){
      if(n>remaining)throw new IOException("解压长度错误");
      fs.Write(buffer,0,n);remaining-=n;left-=n;
     }
     if(remaining!=0)throw new IOException("运行时不完整");
    }
   }
  }
 }
 static void Check(string path){
  for(string p=Path.GetFullPath(path);p!=null;p=Path.GetDirectoryName(p)){
   try{if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("安装路径包含链接："+p);}
   catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
  }
 }
 static void CheckTree(string dir){
  Check(dir);
  if(!Directory.Exists(dir))return;
  foreach(string path in Directory.EnumerateFileSystemEntries(dir)){
   Check(path);if(Directory.Exists(path))CheckTree(path);
  }
 }
 static void Install(string path,string link){
  Check(path);Check(link);
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  var bytes=Payload();
  string tmp=path+"."+Guid.NewGuid().ToString("N");
  string runtimeDir=Path.Combine(Path.GetDirectoryName(path),"runtime");
  CheckTree(runtimeDir);
  string stage=tmp+".runtime",old=tmp+".old",bak=tmp+".bak";
  bool moved=false,active=false,switched=false;
  try{
   File.WriteAllBytes(tmp,bytes);
   InstallRuntime(stage);
   foreach(string name in new[]{@"GARbro\GameRes.dll",@"GARbro\GameData\Formats.dat",@"garbro-bridge\garbro_bridge.exe",@"garbro-bridge\garbro_cx_repack.exe",@"krkrxp3\krkrxp3.exe"})
    if(!File.Exists(Path.Combine(stage,name)))throw new IOException("缺少运行时文件："+name);
   if(Directory.Exists(runtimeDir)){Directory.Move(runtimeDir,old);moved=true;}
   Directory.Move(stage,runtimeDir);active=true;
   if(File.Exists(path))File.Replace(tmp,path,bak);else File.Move(tmp,path);
   switched=true;
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  dynamic shortcut=shell.CreateShortcut(link);shortcut.TargetPath=path;shortcut.WorkingDirectory=Path.GetDirectoryName(path);shortcut.IconLocation=path+",0";shortcut.Save();
  }catch{
   try{
    if(switched){if(File.Exists(bak))File.Replace(bak,path,null);else File.Delete(path);}
   }finally{
    if(active)Directory.Move(runtimeDir,stage);
    if(moved)Directory.Move(old,runtimeDir);
   }
   throw;
  }finally{
   if(File.Exists(tmp))File.Delete(tmp);
   if(Directory.Exists(stage)){CheckTree(stage);Directory.Delete(stage,true);}
  }
  if(moved){CheckTree(old);Directory.Delete(old,true);}
  if(File.Exists(bak))File.Delete(bak);
 }
 static void Uninstall(string path,string link){
  Check(path);Check(link);CheckTree(Path.Combine(Path.GetDirectoryName(path),"runtime"));
  if(File.Exists(path)&&Digest(File.ReadAllBytes(path))!=Digest(Payload()))throw new IOException("已安装文件与当前版本不同，请使用对应的安装包。");
  if(File.Exists(link)){
   dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   if(String.Equals((string)shell.CreateShortcut(link).TargetPath,path,StringComparison.OrdinalIgnoreCase))File.Delete(link);
  }
  if(File.Exists(path))File.Delete(path);
  string runtimeDir=Path.Combine(Path.GetDirectoryName(path),"runtime");
  if(Directory.Exists(runtimeDir))Directory.Delete(runtimeDir,true);
 }
 [STAThread] static int Main(string[] args){
  bool test=args.Length==1&&args[0]=="--test";
  try{
   if(test){
    var root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
    try{
    var path=Path.Combine(root,"VNTranslate.exe");var link=Path.Combine(root,"VNTranslate.lnk");
    Install(path,link);
    bool runtimeOk=File.Exists(Path.Combine(root,"runtime","GARbro","GameRes.dll"))
     &&File.Exists(Path.Combine(root,"runtime","GARbro","GameData","Formats.dat"))
     &&File.Exists(Path.Combine(root,"runtime","garbro-bridge","garbro_bridge.exe"))
     &&File.Exists(Path.Combine(root,"runtime","krkrxp3","krkrxp3.exe"));
    if(!File.Exists(link)||Digest(Payload())!=Digest(File.ReadAllBytes(path))||!runtimeOk)return 2;
    string sentinel=Path.Combine(root,"runtime","previous.txt");
    File.WriteAllText(sentinel,"old");
    bool blocked=false;
    using(var held=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None)){
     try{Install(path,link);}catch(IOException){blocked=true;}
    }
    if(!blocked||!File.Exists(sentinel)||Digest(Payload())!=Digest(File.ReadAllBytes(path)))return 4;
    Install(path,link);
    if(File.Exists(sentinel)||!File.Exists(link)||Digest(Payload())!=Digest(File.ReadAllBytes(path)))return 5;
    Uninstall(path,link);
    return File.Exists(path)||File.Exists(link)||Directory.Exists(Path.Combine(root,"runtime"))?3:0;
    }finally{if(Directory.Exists(root)){CheckTree(root);Directory.Delete(root,true);}}
   }
 var result=MessageBox.Show("是 · 安装或更新当前用户的程序和开始菜单快捷方式（含归档运行时）\n否 · 卸载此版本，保留配置和工程\n取消 · 退出\n\n"+Target,"VNTranslate 2.0.1",MessageBoxButtons.YesNoCancel);
   if(result==DialogResult.Cancel)return 0;
   if(result==DialogResult.Yes)Install(Target,Shortcut);else Uninstall(Target,Shortcut);
   MessageBox.Show(result==DialogResult.Yes?"安装完成（含归档运行时），可从开始菜单启动。":"已卸载。");return 0;
  }catch(Exception e){if(test){try{File.WriteAllText(Path.Combine(Path.GetTempPath(),"VNTranslate-Setup-test-error.log"),e.ToString());}catch{}}else MessageBox.Show(e.Message);return 1;}
 }
}
