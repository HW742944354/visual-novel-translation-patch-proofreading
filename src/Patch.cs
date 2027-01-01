using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Collections.Generic;
using System.Security.Cryptography;

public class PatchFile {
 public string Name,Hash,Encoding;
 public Dictionary<string,string> Lines=new Dictionary<string,string>();
}
partial class App {
 static string Hash(byte[] bytes){using(var h=SHA256.Create())return Convert.ToBase64String(h.ComputeHash(bytes));}
 static string SafePath(string root,string name){
  if(!Regex.IsMatch(name,@"\A(?:(?:www\\)?data\\(?:Map\d+|CommonEvents|Troops|Actors|Classes|Skills|Items|Weapons|Armors|Enemies|States)\.json|(?:data\\(?:scenario|scn|script)|scenario)\\(?:[^<>:|?*""/\\]+\\)*[^<>:|?*""/\\]+\.(?:ks|txt)|game\\(?:[^<>:|?*""/\\]+\\)*[^<>:|?*""/\\]+\.rpy)\z",RegexOptions.IgnoreCase))throw new IOException("不支持的资源位置："+name);
  foreach(var part in name.Split('\\')){
   if(part.TrimEnd(' ','.')!=part||part=="")throw new IOException("路径无效");
   root=Path.Combine(root,part);
   if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)throw new IOException("跳过链接目录");
  }
  return root;
 }
 static List<PatchFile> Build(string root,Extraction project){return BuildEx(root,project,false);}
 static List<PatchFile> BuildEx(string root,Extraction project,bool skipEmpty){
  var fresh=Extraction.Scan(root,null,project.FileEncodings);
  var index=fresh.Rows.ToDictionary(r=>r.Location);
  var result=new Dictionary<string,PatchFile>();
  foreach(var row in project.Rows){
   Segment original;
   if(!index.TryGetValue(row.Location,out original)||original.Text!=row.Text)throw new Exception("版本或位置不符："+row.Location);
   if(String.IsNullOrWhiteSpace(row.Target)){
    if(skipEmpty)continue;
    throw new Exception("空译文或控制符不符："+row.Location);
   }
   if(Tokens(row.Target)!=Tokens(row.Text))throw new Exception("空译文或控制符不符："+row.Location);
   if(row.Text==row.Target)continue;
   string name=row.Location.Substring(0,row.Location.LastIndexOf(!fresh.Engine.StartsWith("RPG Maker")?':':'#'));
   string enc;fresh.FileEncodings.TryGetValue(name,out enc);
   if(!result.ContainsKey(name))result[name]=new PatchFile{Name=name,Hash=Hash(File.ReadAllBytes(SafePath(root,name))),Encoding=enc};
   result[name].Lines.Add(row.Location,row.Target);
  }
  if(result.Count==0)throw new Exception("没有可应用的改动。");
  foreach(var item in result.Values)Render(root,item);
  return result.Values.ToList();
 }
 static byte[] Render(string root,PatchFile item){
  var path=SafePath(root,item.Name);
  var bytes=File.ReadAllBytes(path);
  if(Hash(bytes)!=item.Hash)throw new IOException("文件版本不符："+item.Name);
  var json=Json();
  bool ks=path.EndsWith(".ks",StringComparison.OrdinalIgnoreCase);
  bool script=ks||path.EndsWith(".rpy",StringComparison.OrdinalIgnoreCase);
  string encHint=item.Encoding=="cp932"||item.Encoding=="gbk"?item.Encoding:null;
  string actualEnc;
  var text=Extraction.DecodeText(bytes,encHint,out actualEnc);
  if(!String.IsNullOrEmpty(item.Encoding)&&actualEnc!=item.Encoding)throw new IOException("文件编码不符："+item.Name+"（实际 "+actualEnc+"，预期 "+item.Encoding+"）");
  var valid=new Extraction();valid.Read(path,item.Name,!script,encHint);
  if(valid.Errors.Count>0)throw new IOException("无法读取源文件："+String.Join("; ",valid.Errors));
  var map=valid.Rows.ToDictionary(x=>x.Location);
  bool sakuText=!script&&path.EndsWith(".txt",StringComparison.OrdinalIgnoreCase)&&valid.Rows.Count>0&&valid.Rows[0].Location.LastIndexOf(':')>=0&&valid.Rows[0].Location.IndexOf('-',valid.Rows[0].Location.LastIndexOf(':'))>=0;
  // 桐生式/KAG 文本脚本按 CP932 读取，但 CP932 无法表示简体中文；
  // 按 KiriKiri2 原生支持的 UTF-16 LE BOM 写回（读取时由 DecodeText 自动识别）。
  string writeEnc=sakuText?"utf-16-le-bom":actualEnc;
  var lines=script?Regex.Split(text,@"(\r\n|\r|\n)"):null;
  var data=(script||sakuText)?null:json.DeserializeObject(text);
  var sakuEdits=new List<KeyValuePair<string,string>>();
  foreach(var pair in item.Lines){
   Segment row;
   if(!map.TryGetValue(pair.Key,out row))throw new IOException("位置不存在或已被过滤："+pair.Key);
   var value=pair.Value;
   if(String.IsNullOrWhiteSpace(value)||Tokens(row.Text)!=Tokens(value)||value.Contains("\0"))throw new IOException("格式不匹配："+pair.Key);
   if(writeEnc=="cp932"||writeEnc=="gbk"){
    try{Extraction.EncodeText(value,writeEnc);}
    catch(EncoderFallbackException){throw new IOException("编码 "+actualEnc+" 无法表示译文字符，已中止以防变成问号："+pair.Key);}
   }
   var pos=pair.Key.Substring(item.Name.Length+1);
   if(ks){
    var coords=pos.Split('.');
    int index=(int.Parse(coords[0])-1)*2, part=int.Parse(coords[1]);
    var parts=Extraction.SplitKagParts(lines[index]);
    if(value.IndexOfAny(new[]{'\n','\r','[',']'})>=0||";*@#".Contains(value.TrimStart()[0]))throw new IOException("KAG 特殊字符："+pair.Key);
    string original=parts[part];
    if(original.Trim()!=row.Text)throw new IOException("KAG 定位失败");
    parts[part]=original.Replace(row.Text,value);
    lines[index]=String.Concat(parts);
   }else if(script){
    int i=(Int32.Parse(pos)-1)*2;
    var m=Extraction.Speech.Match(lines[i]);var group=m.Groups["line"];
   if(!m.Success||value.IndexOfAny(new[]{'\n','\r'})>=0||value.Contains(m.Groups["q"].Value)||value.EndsWith("\\")||
       Regex.Replace(value,@"\[[^\]]+\]|\{[^}]+\}","").IndexOfAny(new[]{'[','{','}',']'})>=0)throw new Exception("脚本特殊字符需手动校对："+pair.Key);
   lines[i]=lines[i].Remove(group.Index,group.Length).Insert(group.Index,value);
   if(!Extraction.Speech.IsMatch(lines[i]))throw new IOException("无效脚本行");
   }else if(sakuText){
    sakuEdits.Add(pair);
   }else{
    var keys=pos.TrimStart('/').Split('/');
    object node=data;
    foreach(var key in keys.Take(keys.Length-1))node=node is object[]?((object[])node)[int.Parse(key)]:((Dictionary<string,object>)node)[key.Replace("~1","/").Replace("~0","~")];
    if(node is object[])((object[])node)[int.Parse(keys.Last())]=value;
    else ((Dictionary<string,object>)node)[keys.Last()]=value;
   }
  }
  sakuEdits.Sort(delegate(KeyValuePair<string,string> a,KeyValuePair<string,string> b){
   int ai=Int32.Parse(a.Key.Substring(item.Name.Length+1).Split('-')[0]),bi=Int32.Parse(b.Key.Substring(item.Name.Length+1).Split('-')[0]);
   return bi.CompareTo(ai);
  });
  var segs=sakuEdits.Count==0?null:Regex.Split(text,@"(\r\n|\r|\n)");
  foreach(var ed in sakuEdits){
   var rng=ed.Key.Substring(item.Name.Length+1).Split('-');
   int first=Int32.Parse(rng[0]),last=Int32.Parse(rng[1]);
   var orig=new StringBuilder();
   for(int q=first;q<=last;q++){if(q>first)orig.Append('\n');orig.Append(segs[(q-1)*2]);}
   Segment check;if(!map.TryGetValue(ed.Key,out check)||orig.ToString()!=check.Text)throw new IOException("Saku 文本定位失败："+ed.Key);
   string sep="\r\n";
   if(segs.Length>1&&(segs[1]=="\n"||segs[1]=="\r"||segs[1]=="\r\n"))sep=segs[1];
   int startAt=(first-1)*2,endAt=last*2-1;
   segs[startAt]=ed.Value.Replace("\r\n","\n").Replace('\r','\n').Replace("\n",sep);
   for(int q=startAt+1;q<endAt;q++)segs[q]="";
  }
  if(segs!=null)text=String.Concat(segs);
  string rendered=script?String.Concat(lines):sakuText?text:json.Serialize(data);
  try{return Extraction.EncodeText(rendered,writeEnc);}
  catch(EncoderFallbackException){throw new IOException("编码 "+actualEnc+" 无法无损写回："+item.Name);}
 }
 static void Install(string root,List<PatchFile> items,bool restore){
  var changes=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
  foreach(var item in items){
   string path=SafePath(root,item.Name),backup=path+".vn-original";
   if(!restore&&File.Exists(backup))throw new IOException("已有备份，请先恢复原版。");
   if(restore){
    if((File.GetAttributes(backup)&FileAttributes.ReparsePoint)!=0||Hash(File.ReadAllBytes(backup))!=item.Hash)throw new IOException("备份校验失败。");
    var copy=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
    var original=Path.Combine(copy,item.Name);
    try{
    Directory.CreateDirectory(Path.GetDirectoryName(original));
    File.Copy(backup,original);
    if(Hash(Render(copy,item))!=Hash(File.ReadAllBytes(path)))throw new IOException("已安装文件再次发生变化，停止恢复。");}
    finally{if(Directory.Exists(copy))Directory.Delete(copy,true);}
    changes.Add(path,File.ReadAllBytes(backup));
   }else changes.Add(path,Render(root,item));
  }
  var completed=new List<string>();
  string suffix=restore?".vn-undo":".vn-original";
  try{
   foreach(var pair in changes){
    string tmp=pair.Key+"."+Guid.NewGuid().ToString("N");
    if(File.Exists(pair.Key+suffix))throw new IOException("备份冲突");
    try{File.WriteAllBytes(tmp,pair.Value);
    File.Replace(tmp,pair.Key,pair.Key+suffix);completed.Add(pair.Key);}finally{if(File.Exists(tmp))File.Delete(tmp);}
   }
  }catch(Exception cause){
   var errors=new List<Exception>{cause};
   completed.Reverse();
   foreach(var path in completed)try{File.Replace(path+suffix,path,null);}
    catch(Exception ex){errors.Add(new IOException("回滚失败："+path,ex));}
   if(errors.Count>1)throw new AggregateException("补丁回滚不完整："+String.Join("；",errors.Select(x=>x.Message)),errors);
   throw;
  }
  if(restore)foreach(var path in completed){File.Delete(path+".vn-undo");File.Delete(path+".vn-original");}
 }
 static bool IsSakuCxPatch(List<PatchFile> items){
  if(items==null||items.Count==0)return false;
  foreach(var item in items){
   string name=item==null||item.Name==null?"":item.Name.Replace('/','\\');
   if(!name.StartsWith("data\\scenario\\",StringComparison.OrdinalIgnoreCase)||!name.EndsWith(".txt",StringComparison.OrdinalIgnoreCase))return false;
  }
  return true;
 }
 static string SakuCxTarget(string root){return Path.Combine(root,"patch2.xp3");}
 static string SakuCxBackup(string root){return SakuCxTarget(root)+".vn-original";}
 static string SakuCxMarker(string root){return SakuCxTarget(root)+".vn-created";}
 static void WriteSakuCxDialogCompat(string root,string stage){
  // Saku 的 patch.xp3 把 MyYesNoDialog.getMessageMap 换成了只做全匹配的版本，
  // 丢掉了原本的 yesnoMatch 部分匹配；读档触发“ラベル位置変更”确认时
  // 会把整段提示当 part 名，UILoader 找不到 part 后把全部 dialog 图层叠成乱码。
  // 在 patch2 的 Cx 覆盖包里同步覆盖 custom.tjs 与 main/dialog.func，
  // 恢复部分匹配并补上 AskLabelChanged / AskStartFail 的 UI part 定义。
  string patchXp3=Path.Combine(root,"patch.xp3"),dataXp3=Path.Combine(root,"data.xp3");
  // 小型 fixture（只含 data\scenario 的合成测试目录）没有原版 patch.xp3 / data.xp3；
  // 此时只需生成 Cx 覆盖包，跳过“二次确认框兼容”的可选附加层。
  if(!File.Exists(patchXp3)||!File.Exists(dataXp3))return;
  byte[] cb=ArchiveExternal.ReadGarbroEntryData(patchXp3,"custom.tjs",ArchiveExternal.SakuCxScheme);
  string ctext=cb.Length>=2&&cb[0]==0xFF&&cb[1]==0xFE?Encoding.Unicode.GetString(cb,2,cb.Length-2):Encoding.Unicode.GetString(cb);
  string nl=ctext.Contains("\r\n")?"\r\n":"\n";
  var cl=ctext.Replace("\r\n","\n").Split('\n').ToList();
  int gi=-1;
  for(int i=0;i<cl.Count;i++)if(cl[i].Contains("var r = (yesnoMap[m] != \"\") ? yesnoMap[m] : m;")){gi=i;break;}
  if(gi<0)throw new IOException("Saku 确认框兼容修复：custom.tjs 中未找到预期的 getMessageMap 实现。");
  cl.RemoveAt(gi);
  cl.InsertRange(gi,new[]{
   "\t\t\tvar r = yesnoMap[m];",
   "\t\t\tif (r === void || r === \"\") {",
   "\t\t\t\tif (m.indexOf(\"そのまま再開しますか？\") >= 0) r = \"AskLabelChanged\";",
   "\t\t\t\telse if (m.indexOf(\"冒頭から再開しますか？\") >= 0) r = \"AskStartFail\";",
   "\t\t\t\telse if (m.indexOf(\"まで戻りますか?\") >= 0) r = \"AskBackTo\";",
   "\t\t\t\telse if (m.indexOf(\"をはさみますか?\") >= 0) r = \"AskSave\";",
   "\t\t\t\telse if (m.indexOf(\"をたどりますか?\") >= 0) r = \"AskLoad\";",
   "\t\t\t}",
   "\t\t\tif (r === void || r === \"\") r = m;"
  });
  int ri=-1;
  for(int i=0;i<cl.Count;i++)if(cl[i].Contains("AskNext:")&&cl[i].Contains("次の選択肢に進みますか")){ri=i;break;}
  if(ri<0)throw new IOException("Saku 确认框兼容修复：custom.tjs 中未找到 replace 表。");
  cl.Insert(ri+1,"\tAskLabelChanged: \"剧本标签位置发生变化。是否仍要继续读取？\",");
  cl.Insert(ri+2,"\tAskStartFail:    \"剧本标签不匹配。是否从该场景开头重新开始？\",");
  File.WriteAllText(Path.Combine(stage,"custom.tjs"),String.Join(nl,cl.ToArray()),new UnicodeEncoding(false,true));
  byte[] db=ArchiveExternal.ReadGarbroEntryData(dataXp3,"main/dialog.func",ArchiveExternal.SakuCxScheme);
  var code=Encoding.GetEncoding(932);
  var dl=code.GetString(db).Replace("\r\n","\n").Split('\n').ToList();
  if(dl.Any(x=>x.StartsWith("part,AskLabelChanged,")))return;
  int di=-1;
  for(int i=0;i<dl.Count;i++)if(dl[i].StartsWith("part,AskNext,")){di=i;break;}
  if(di<0)throw new IOException("Saku 确认框兼容修复：main/dialog.func 中未找到 AskNext part。");
  dl.Insert(di+1,"part,AskLabelChanged,\task,");
  dl.Insert(di+2,"part,AskStartFail,\t\task,");
  // UILoader 用 Storages.chopStorageExt("dialog.csv")+".func" 查找，实际找的是归档根的 dialog.func。
  string dpath=Path.Combine(stage,"dialog.func");
  File.WriteAllBytes(dpath,code.GetBytes(String.Join("\r\n",dl.ToArray())));
 }
 static int BuildSakuCxPatch(string root,List<PatchFile> items,string target){
  // KiriKiri 的 patch2.xp3 是平铺读取：原版 Saku 的 172 个场景脚本都必须
  // 以文件名放在归档根目录，并沿用原 patch.xp3 的 Cx scheme 加密。
  string stage=Path.Combine(Path.GetTempPath(),"vn-saku-"+Guid.NewGuid().ToString("N"));
  try{
   Directory.CreateDirectory(stage);
   var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var item in items){
    string name=Path.GetFileName(item.Name);
    if(!name.EndsWith(".txt",StringComparison.OrdinalIgnoreCase))throw new IOException("Saku 加密覆盖包只接受 .txt 场景脚本："+item.Name);
    if(!names.Add(name))throw new IOException("Saku 加密覆盖包内存在同名脚本："+name);
    File.WriteAllBytes(Path.Combine(stage,name),Render(root,item));
   }
   WriteSakuCxDialogCompat(root,stage);
   return ArchiveExternal.RepackXp3Cx(stage,target,ArchiveExternal.SakuCxScheme);
  }finally{try{Directory.Delete(stage,true);}catch{}}
 }
 static string InstallSakuCxPatch(string root,List<PatchFile> items){
  if(!File.Exists(Path.Combine(root,"sakusaku.exe")))throw new IOException("Saku 加密覆盖包只适用于目录内有 sakusaku.exe 的 Saku Saku 游戏目录。");
  string target=SakuCxTarget(root),backup=SakuCxBackup(root),marker=SakuCxMarker(root);
  string state=target+".vn-state";
  foreach(var path in new[]{target,backup,marker,state})PatchWorkbench.RejectReparseChain(path);
  if(File.Exists(state))throw new IOException("已有安装记录，请先恢复原版。");
  if(File.Exists(backup))throw new IOException("已有 patch2.xp3.vn-original 备份，请先执行「校验并恢复原版」。");
  if(File.Exists(marker))throw new IOException("已安装过 Saku 加密覆盖包（patch2.xp3.vn-created），请先执行「校验并恢复原版」。");
  string tmp=target+".new-"+Guid.NewGuid().ToString("N");
  try{
   int count=BuildSakuCxPatch(root,items,tmp);
   bool existed=File.Exists(target);
   string record=existed?state:marker;
   string metadata=AutoVerifyFileSha256(tmp)+"|"+(existed?AutoVerifyFileSha256(target):"new");
   string pending=record+"."+Guid.NewGuid().ToString("N");
   try{File.WriteAllText(pending,metadata);File.Move(pending,record);}
   finally{if(File.Exists(pending))File.Delete(pending);}
   try{
    if(existed)File.Replace(tmp,target,backup);
    else File.Move(tmp,target);
   }catch{if(File.Exists(tmp)&&!File.Exists(backup))File.Delete(record);throw;}
   return "Saku Cx 加密覆盖包已安装（patch2.xp3 / "+count+" 个脚本）。"+(existed?"原包已备份为 patch2.xp3.vn-original。":"原本无覆盖包，已记录新建状态。");
  }finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch{}}
 }
 static string RestoreSakuCxPatch(string root){
  string target=SakuCxTarget(root),backup=SakuCxBackup(root),marker=SakuCxMarker(root);
  string state=target+".vn-state";
  foreach(var path in new[]{target,backup,marker,state})PatchWorkbench.RejectReparseChain(path);
  bool existed=File.Exists(backup);
  string record=existed?state:marker;
  if(!File.Exists(record)||File.Exists(existed?marker:state)||new FileInfo(record).Length>256)
   throw new IOException("安装记录缺失或冲突。旧版无校验记录，请保留现有文件并手动核对备份。");
  string[] parts=File.ReadAllText(record).Split('|');
  if(parts.Length!=2||!File.Exists(target)||parts[0]!=AutoVerifyFileSha256(target))
   throw new IOException("当前覆盖包已变化或缺少有效校验记录，已停止恢复。");
  if(parts[1]!=(existed?AutoVerifyFileSha256(backup):"new"))throw new IOException("备份校验失败。");
  string undo=target+".undo-"+Guid.NewGuid().ToString("N");
  if(existed)File.Replace(backup,target,undo);else File.Move(target,undo);
  File.Delete(record);
  File.Delete(undo);
  return existed?"已校验并恢复原版 patch2.xp3。":"已校验并移除新建的 patch2.xp3。";
 }
 static List<PatchFile> ReadPatch(string path){
  PatchWorkbench.RejectReparseChain(path);
  if(new FileInfo(path).Length>64L*1024*1024)throw new IOException("补丁超过 64 MB");
  var items=Json().Deserialize<List<PatchFile>>(File.ReadAllText(path));
  if(items==null||items.Count==0||items.Any(x=>x==null||String.IsNullOrWhiteSpace(x.Name)||x.Lines==null||String.IsNullOrEmpty(x.Hash)))throw new IOException("补丁结构无效");
  return items;
 }
 static async void PatchAction(int action){
  try{
   if(busy||!Btn("Scan").IsEnabled||(xpFolder==null&&(Selected==null||running.ContainsKey(Selected)))){Say("请先在游戏库选择已关闭的游戏。");return;}
   string root=xpFolder??Path.GetDirectoryName(Selected);
   if(action==0){
    if(!Ready())return;
    var snapshot=new Extraction{
     FileEncodings=new Dictionary<string,string>(current.FileEncodings,StringComparer.OrdinalIgnoreCase),
     Rows=current.Rows.Select(r=>new Segment{Location=r.Location,Text=r.Text,Target=r.Target}).ToList()
    };
    List<PatchFile> items;
    busy=true;
    try{items=await System.Threading.Tasks.Task.Run(()=>Build(root,snapshot));}finally{busy=false;}
    var save=new Microsoft.Win32.SaveFileDialog{Filter="差异补丁|*.vnpatch",FileName="translation.vnpatch"};
    if(save.ShowDialog(w)!=true)return;
    using(var output=new StreamWriter(new FileStream(save.FileName,FileMode.CreateNew)))output.Write(Json().Serialize(items));
    string msg="已生成 "+items.Count+" 个资源的差异补丁："+Path.GetFileName(save.FileName);
    SetLastPackOutDir(Path.GetDirectoryName(Path.GetFullPath(save.FileName)));
    AppendPackLog(msg);Say(msg);return;
   }
   var d=new Microsoft.Win32.OpenFileDialog{Filter="差异补丁|*.vnpatch"};
   if(d.ShowDialog(w)!=true)return;
   string inputPath=d.FileName;
   List<PatchFile> patch;
   busy=true;
   try{patch=await System.Threading.Tasks.Task.Run(()=>ReadPatch(inputPath));}finally{busy=false;}
   bool sakuCx=IsSakuCxPatch(patch);
   string hint=sakuCx?"\nSaku 文本工程：自动生成 Cx 加密 patch2.xp3 覆盖包（不改 patch.xp3）。":"";
   if(MessageBox.Show((action==1?"安装并备份":"恢复原版")+" · "+patch.Count+" 个文件\n"+root+hint+"\n请关闭游戏，仅使用可信补丁。","确认目标",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   string doneMsg;
   busy=true;
   try{doneMsg=await System.Threading.Tasks.Task.Run(delegate{
   if(sakuCx){
    return action==1?InstallSakuCxPatch(root,patch):RestoreSakuCxPatch(root);
   }else{
    Install(root,patch,action==2);
    return action==1?"补丁已安装（"+patch.Count+" 个文件，已保留 .vn-original 备份）。":"已校验并恢复原版（"+patch.Count+" 个文件）。";
   }
   });}finally{busy=false;}
   AppendPackLog(doneMsg);Say(doneMsg);
  }catch(Exception e){AppendPackLog("操作失败："+e.Message);Say(e.Message);}
 }
 static string xpFolder;
 static string InspectArchives(string root){
  string script=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".py");
  try{
   using(var s=typeof(App).Assembly.GetManifestResourceStream("xp3.py"))
   using(var f=new FileStream(script,FileMode.CreateNew))s.CopyTo(f);
   var info=new System.Diagnostics.ProcessStartInfo("py.exe","-3.12 -I \""+script+"\" inspect \""+Path.Combine(root,".")+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
   using(var proc=System.Diagnostics.Process.Start(info)){
    var output=ArchiveExternal.Drain(proc.StandardOutput);
    if(!proc.WaitForExit(30000)){proc.Kill();return "XP3 目录检查超时";}
    if(proc.ExitCode!=0)return "目录检查失败，请检查 Python 3.12";
    var stats=Json().Deserialize<Dictionary<string,int>>(output.GetAwaiter().GetResult());
    return String.Format("XP3 共 {0} 包，未解析 {1} 包。候选文本条目中，保护标记 {2}，无标记 {3}，可进一步验证的 KS {4}。已排除 {5} 条保护声明。",stats["archives"],stats["failed"],stats["protected"],stats["plain"],stats["ks"],stats["markers"])+
     (stats["ks"]>0?" 可尝试「提取 XP3」验证脚本。":" 可用 OCR 或 HOOK 记录游戏实际显示的对白。");
   }
  }catch(Exception){return "无法检查 XP3 目录，请确认 Python 3.12 和 py 已安装。";}
  finally{if(File.Exists(script))File.Delete(script);}
 }
 static string SelectedLegacyEncoding(){
  var cb=Get<System.Windows.Controls.ComboBox>("XpLegacy");
  var item=cb!=null?cb.SelectedItem as System.Windows.Controls.ComboBoxItem:null;
  string tag=item!=null?item.Tag as string:null;
  return tag=="cp932"||tag=="gbk"?tag:null;
 }
 static async void Archive(bool pack){
  try{
   if(busy||IsListening||fetching||!Btn("Scan").IsEnabled)return;
   string source,target;
   string legacy=pack?null:SelectedLegacyEncoding();
   if(pack){
    if(xpFolder==null)throw new IOException("请先提取 XP3 并在工作副本安装差异补丁。");
    var save=new Microsoft.Win32.SaveFileDialog{Filter="XP3|*.xp3",FileName="patch.xp3"};
    if(save.ShowDialog(w)!=true)return;
    target=save.FileName;source=xpFolder;
   }else{
    var open=new Microsoft.Win32.OpenFileDialog{Filter="XP3|*.xp3"};
    if(open.ShowDialog(w)!=true)return;
    source=open.FileName;target=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"VNTranslate","xp-"+Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(Path.GetDirectoryName(target));
   }
   string script=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".py");
   try{
    using(var s=typeof(App).Assembly.GetManifestResourceStream("xp3.py"))
    using(var f=new FileStream(script,FileMode.CreateNew))s.CopyTo(f);
    var flatCb=Get<System.Windows.Controls.CheckBox>("XpFlat");
    bool flat=pack&&flatCb!=null&&flatCb.IsChecked==true;
    var tsCb=Get<System.Windows.Controls.CheckBox>("XpSaveTime");
    bool saveTs=pack&&tsCb!=null&&tsCb.IsChecked==true;
    var termCb=Get<System.Windows.Controls.CheckBox>("XpIncludeTerm");
    bool incTerm=pack&&termCb!=null&&termCb.IsChecked==true;
    string args="-3.12 -I "+ArchiveExternal.Quote(script)+" "+(pack?"pack":"extract")+" "+ArchiveExternal.Quote(source)+" "+ArchiveExternal.Quote(target)+""+(flat?" --flat":"")+(saveTs?" --save-timestamps":"")+(incTerm?" --include-path-terminators":"")+(!pack&&legacy!=null?" --legacy "+legacy:"");
    var info=new System.Diagnostics.ProcessStartInfo("py.exe",args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true};
    busy=true;
    try{await System.Threading.Tasks.Task.Run(delegate{
    using(var proc=System.Diagnostics.Process.Start(info)){
     var errors=ArchiveExternal.Drain(proc.StandardError);
     if(!proc.WaitForExit(1800000)){proc.Kill();throw new TimeoutException("XP3 处理超时");}
     string err=errors.GetAwaiter().GetResult();
     if(proc.ExitCode!=0)throw new IOException((pack?"导出 XP3 失败（若启用扁平覆盖包，请确认无同名脚本）。":"支持标准未保护 UTF-8、带 BOM 的 UTF-16 或所选旧编码（cp932 / gbk）KS。请核对「旧编码回退」下拉选项。输出须为新文件。")+err.Trim().Split('\n').Last());
     }
    });}finally{busy=false;}
   }finally{File.Delete(script);}
   if(pack)Say("已导出覆盖包，请在测试副本验证加载顺序。");
   else Extract(true,target);
  }catch(Exception e){Say(e.Message);}
 }
 static void SetupPatch(){
  Btn("XpRead").Click+=delegate{Archive(false);};
  Btn("XpWrite").Click+=delegate{Archive(true);};
  Btn("XpLeave").Click+=delegate{if(!busy&&Btn("Scan").IsEnabled){xpFolder=null;RefreshStagePanels();Say("已退出工作副本，补丁目标恢复为游戏库所选游戏。");}};
  Btn("BuildPatch").Click+=delegate{PatchAction(0);};
  Btn("ApplyPatch").Click+=delegate{PatchAction(1);};
  Btn("Restore").Click+=delegate{PatchAction(2);};
  SetupAutoVerify();
 }
}
