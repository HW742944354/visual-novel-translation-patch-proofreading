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
  var bytes=ReadResource(RuntimeResource);
  string root=Path.GetFullPath(runtimeDir);
  if(!root.EndsWith(Path.DirectorySeparatorChar.ToString(),StringComparison.Ordinal))root+=Path.DirectorySeparatorChar;
  Directory.CreateDirectory(root);
  using(var ms=new MemoryStream(bytes))
  using(var zip=new ZipArchive(ms,ZipArchiveMode.Read)){
   foreach(var e in zip.Entries){
    string rel=(e.FullName??"").Replace('\\','/').TrimStart('/');
    if(rel.Length==0)continue;
    string dest=Path.GetFullPath(Path.Combine(root,rel.Replace('/','\\')));
    if(!dest.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new IOException("非法的运行时条目："+e.FullName);
    if(rel.EndsWith("/",StringComparison.Ordinal)){Directory.CreateDirectory(dest);continue;}
    Directory.CreateDirectory(Path.GetDirectoryName(dest));
    using(var es=e.Open())using(var fs=new FileStream(dest,FileMode.Create,FileAccess.Write,FileShare.None))es.CopyTo(fs);
   }
  }
 }
 static void Install(string path,string link){
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  var bytes=Payload();
  string tmp=path+"."+Guid.NewGuid().ToString("N");
  File.WriteAllBytes(tmp,bytes);
  if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
  string runtimeDir=Path.Combine(Path.GetDirectoryName(path),"runtime");
  if(Directory.Exists(runtimeDir))Directory.Delete(runtimeDir,true);
  InstallRuntime(runtimeDir);
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  dynamic shortcut=shell.CreateShortcut(link);shortcut.TargetPath=path;shortcut.WorkingDirectory=Path.GetDirectoryName(path);shortcut.Save();
 }
 static void Uninstall(string path,string link){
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
    var path=Path.Combine(root,"VNTranslate.exe");var link=Path.Combine(root,"VNTranslate.lnk");
    Install(path,link);
    bool runtimeOk=File.Exists(Path.Combine(root,"runtime","GARbro","GameRes.dll"))
     &&File.Exists(Path.Combine(root,"runtime","GARbro","GameData","Formats.dat"))
     &&File.Exists(Path.Combine(root,"runtime","garbro-bridge","garbro_bridge.exe"))
     &&File.Exists(Path.Combine(root,"runtime","krkrxp3","krkrxp3.exe"));
    if(!File.Exists(link)||Digest(Payload())!=Digest(File.ReadAllBytes(path))||!runtimeOk)return 2;
    Uninstall(path,link);
    return File.Exists(path)||File.Exists(link)||Directory.Exists(Path.Combine(root,"runtime"))?3:0;
   }
    var result=MessageBox.Show("是 · 安装或更新当前用户的程序和开始菜单快捷方式（含归档运行时）\n否 · 卸载此版本，保留配置和工程\n取消 · 退出\n\n"+Target,"VNTranslate 1.9.10",MessageBoxButtons.YesNoCancel);
   if(result==DialogResult.Cancel)return 0;
   if(result==DialogResult.Yes)Install(Target,Shortcut);else Uninstall(Target,Shortcut);
   MessageBox.Show(result==DialogResult.Yes?"安装完成（含归档运行时），可从开始菜单启动。":"已卸载。");return 0;
  }catch(Exception e){if(test){try{File.WriteAllText(Path.Combine(Path.GetTempPath(),"VNTranslate-Setup-test-error.log"),e.ToString());}catch{}}else MessageBox.Show(e.Message);return 1;}
 }
}
