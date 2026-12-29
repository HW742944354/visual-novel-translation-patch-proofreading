using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Security.Cryptography;

class Setup {
 static string Target {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","VNTranslate","VNTranslate.exe");}}
 static string Shortcut {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"VNTranslate.lnk");}}
 static byte[] Payload(){
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("VNTranslate.exe"))
  using(var m=new MemoryStream()){s.CopyTo(m);return m.ToArray();}
 }
 static string Digest(byte[] bytes){using(var h=SHA256.Create())return Convert.ToBase64String(h.ComputeHash(bytes));}
 static void Install(string path,string link){
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  var bytes=Payload();
  string tmp=path+"."+Guid.NewGuid().ToString("N");
  File.WriteAllBytes(tmp,bytes);
  if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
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
 }
 [STAThread] static int Main(string[] args){
  bool test=args.Length==1&&args[0]=="--test";
  try{
   if(test){
    var root=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
    var path=Path.Combine(root,"VNTranslate.exe");var link=Path.Combine(root,"VNTranslate.lnk");
    Install(path,link);if(!File.Exists(link)||Digest(Payload())!=Digest(File.ReadAllBytes(path)))return 2;
    Uninstall(path,link);return File.Exists(path)||File.Exists(link)?3:0;
   }
   var result=MessageBox.Show("是 · 安装或更新当前用户的程序和开始菜单快捷方式\n否 · 卸载此版本，保留配置和工程\n取消 · 退出\n\n"+Target,"VNTranslate 2.0.0-preview.3",MessageBoxButtons.YesNoCancel);
   if(result==DialogResult.Cancel)return 0;
   if(result==DialogResult.Yes)Install(Target,Shortcut);else Uninstall(Target,Shortcut);
   MessageBox.Show(result==DialogResult.Yes?"安装完成，可从开始菜单启动。":"已卸载。");return 0;
  }catch(Exception e){if(!test)MessageBox.Show(e.Message);return 1;}
 }
}
