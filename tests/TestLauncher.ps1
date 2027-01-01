$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
$dir=Join-Path ([IO.Path]::GetTempPath()) ("VN test "+[Guid]::NewGuid())
New-Item -ItemType Directory -Path $dir | Out-Null
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
@"
class Fixture {
 static void Main(){
  if(System.Environment.CurrentDirectory==System.AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'))
   System.IO.File.WriteAllText("started.txt","ok");
  if(System.IO.File.Exists("game/story.rpy")&&System.IO.File.ReadAllText("game/story.rpy").Contains("再见"))System.IO.File.WriteAllText("patched.txt","ok");
  System.Threading.Thread.Sleep(1250);
 }
}
"@ | Set-Content "$dir\Fixture.cs"
@"
using System;
using System.IO;
using System.Windows;
partial class App {
 public static int TestMain(){
  file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"profile.xml");
  var app=new Application();Init();w.Show();
  var path=Path.Combine(Path.GetDirectoryName(file),"测试 game.exe");
  AddGame(path);AddGame(path);
  if(p.Games.Count!=1)return 1;
  Box("SearchGames").Text="absent";if(Selected!=null)return 22;
  Box("SearchGames").Clear();Btn("Favorite").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  Btn("ViewMode").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(!Stats(path).Favorite||Selected!=path)return 23;
  Btn("ViewMode").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(Environment.GetEnvironmentVariable("VN_PREVIEW")=="yes"){Stats(path).Title="雨后的车站";ListGames();

   ((System.Windows.Controls.DockPanel)w.Content).Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(17,27,41));
   Get<System.Windows.Controls.TextBlock>("GameName").Text="雨后的车站";
   Get<System.Windows.Controls.TextBlock>("GamePath").Text=@"D:\Games\雨后的车站\station.exe";
   Get<System.Windows.Controls.TextBlock>("Engine").Text="Ren’Py   /   示例游戏";
   Get<System.Windows.Controls.TextBlock>("ModelLabel").Text="deepseek-flash";

   w.UpdateLayout();
   var visual=(System.Windows.Media.Visual)w.Content;
   var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(1190,790,96,96,System.Windows.Media.PixelFormats.Pbgra32);
   bmp.Render(visual);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
   using(var output=File.Create(Path.Combine(Path.GetTempPath(),"vnt-sample-preview.png")))png.Save(output);
  }
  for(int i=1;i<=2;i++){
   Launch();Launch();
   if(running.Count!=1||Stats(path).Starts!=i||Btn("Remove").IsEnabled)return 2;
   if(!running[path].Game.WaitForExit(6000))return 3;
   Tick();
   if(running.Count!=0||Stats(path).Milliseconds<1200*i)return 4;
  }
  if(!File.Exists(Path.Combine(Path.GetDirectoryName(file),"started.txt")))return 5;
  p=new Profile();Load();ListGames();
  if(Stats(path).Starts!=2||Stats(path).Milliseconds<2400)return 6;
  System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(w.Dispatcher));
  var gameDir=Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(file),"game"));
  File.WriteAllText(Path.Combine(gameDir.FullName,"story.rpy"),"e \"明天见\"");
  Btn("Scan").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  var until=DateTime.UtcNow.AddSeconds(5);
  while(!Btn("Scan").IsEnabled && DateTime.UtcNow<until){
   w.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.Background,new Action(delegate{}));
   System.Threading.Thread.Sleep(10);
  }
  if(grid.Items.Count!=1)return 8;
  grid.SelectedIndex=0;
  Btn("Use").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(Box("Input").Text!="明天见")return 9;
  int result=FeatureTests();if(result!=0)return result;File.Delete(path);Launch();
  if(Stats(path).Starts!=2)return 7;
  w.Close();return 0;
 }
}
class Verify {
 [STAThread] static int Main(){return App.TestMain();}
}
"@ | Set-Content "$dir\Verify.cs" -Encoding UTF8
& "$fx\csc.exe" /nologo /target:winexe "/out:$dir\测试 game.exe" "$dir\Fixture.cs"
if($LASTEXITCODE){throw 'Fixture build failed'}
& "$fx\csc.exe" /nologo /codepage:65001 /win32icon:src\app.ico /main:Verify "/out:$dir\Verify.exe" /resource:src\app-icon.png,app-icon.png /resource:scripts\xp3.py,xp3.py /resource:src\mt_worker.py,mt_worker.py /resource:scripts\install-mt.ps1,install-mt.ps1 /resource:src\online_mt_worker.py,online_mt_worker.py /resource:scripts\install-online-mt.ps1,install-online-mt.ps1 /resource:src\vntranslate_bridge.rpy,bridge.rpy /resource:src\ocr_worker.py,ocr_worker.py /resource:src\Shell.xaml,Shell.xaml "/lib:$fx\WPF,$env:windir\System32\WinMetadata" "/r:${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata\Facade\Windows.winmd" /r:System.Xml.Linq.dll,System.IO.Compression.dll,System.Drawing.dll,System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Runtime.InteropServices.WindowsRuntime.dll,System.Windows.Forms.dll,Windows.Foundation.winmd,Windows.Media.winmd,Windows.Graphics.winmd,Windows.Storage.winmd,Windows.Globalization.winmd /r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.Net.Http.dll,System.Security.dll,System.Web.Extensions.dll,Microsoft.VisualBasic.dll src\*.cs tests\Features.cs "$dir\Verify.cs"
if($LASTEXITCODE){throw 'Test build failed'}
Copy-Item -LiteralPath (Join-Path (Get-Location) 'dist\runtime') -Destination (Join-Path $dir 'runtime') -Recurse
$check=Start-Process "$dir\Verify.exe" -WindowStyle Hidden -PassThru -Wait
if(Test-Path "$dir\latency.txt"){Write-Output ("Warm cache ms: "+(Get-Content "$dir\latency.txt"))}
if(Test-Path "$dir\ocr.txt"){Write-Output ("OCR: "+(Get-Content "$dir\ocr.txt" -Encoding UTF8))}
if($check.ExitCode){throw "Launcher test failed $($check.ExitCode)"}
'PASS: add, duplicate prevention, launch, working directory, timing, persistence, scan and send, missing file'
