using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;

partial class App {
 static string SpeakerName(string line){
  if(String.IsNullOrEmpty(line)||line[0]!='【')return null;
  int end=line.IndexOf('】');
  return end>1?line.Substring(1,end-1):null;
 }
 static Dictionary<string,string> SpeakerTerms(string global,string local){
  var result=new Dictionary<string,string>(StringComparer.Ordinal);
  foreach(string pair in ((global??"")+"\n"+(local??"")).Split('\n')){
   int sep=pair.IndexOf('=');
   if(sep<=0)continue;
   string key=pair.Substring(0,sep).Trim(),value=pair.Substring(sep+1).Trim();
   if(key.Length>0&&value.Length>0&&value.IndexOfAny("【】[]\r\n\0".ToCharArray())<0)
    result[key]=value;
  }
  return result;
 }
 static string SpeakerTarget(Segment row,string value,Dictionary<string,string> terms){
  string key=SpeakerName(row.Text),old=SpeakerName(value),name;
  if(row.Locked||key==null||old==null||!terms.TryGetValue(key,out name))return value;
  string updated="【"+name+"】"+value.Substring(old.Length+2);
  return Tokens(updated)==Tokens(value)?updated:value;
 }
 static void AuditSpeakers(){
  if(current==null||busy||IsListening)return;
  Flush();
  var terms=SpeakerTerms(p.GlobalTerms,current.Terms);
  var named=current.Rows.Where(r=>SpeakerName(r.Text)!=null&&!String.IsNullOrEmpty(r.Target)).ToList();
  var groups=named.GroupBy(r=>SpeakerName(r.Text)).ToList();
  int variants=groups.Count(g=>g.Select(r=>SpeakerName(r.Target)).Distinct().Count()>1);
  var changes=named.Where(r=>SpeakerTarget(r,r.Target,terms)!=r.Target).ToList();
  string summary=String.Format("{0} 个姓名标签，{1} 个译名不一致，{2} 行缺少译名标签。",groups.Count,variants,named.Count(r=>SpeakerName(r.Target)==null));
  if(changes.Count==0){Say(summary+" 请在工程术语中填写 原名=译名。");return;}
  if(MessageBox.Show(summary+"\n按术语统一 "+changes.Count+" 条未锁定的【姓名】？正文保持原样，工程术语优先。","姓名核对",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  foreach(var r in changes)Change(r,SpeakerTarget(r,r.Target,terms));
  ShowProof();proof.Items.Refresh();
  if(Checkpoint())Say("已统一 "+changes.Count+" 条姓名标签。");
 }
 static void AuditFonts(){
  if(current==null||busy)return;
  Flush();
  var codes=new HashSet<int>();
  foreach(var row in current.Rows){
   string s=String.IsNullOrEmpty(row.Target)?row.Text:row.Target;
   for(int i=0;i<s.Length;i++){
    int c=Char.ConvertToUtf32(s,i);
    if(c>65535)i++;
    if(c>32)codes.Add(c);
   }
  }
  var report=new StringBuilder("译文和未译原文共 "+codes.Count+" 个字符。下列数字为缺少的字形数。\n");
  foreach(string name in new[]{"Yu Gothic","MS Gothic","Meiryo","Microsoft YaHei","SimSun","Noto Sans SC"}){
   var family=Fonts.SystemFontFamilies.FirstOrDefault(x=>x.FamilyNames.Values.Contains(name));
   GlyphTypeface face;
   if(family==null||!new Typeface(family,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal).TryGetGlyphTypeface(out face))continue;
   var missing=codes.Where(c=>!face.CharacterToGlyphMap.ContainsKey(c)||face.CharacterToGlyphMap[c]==0).OrderBy(c=>c).ToList();
   report.AppendLine(name+"    "+missing.Count+"    "+String.Join(" ",missing.Take(6).Select(c=>"U+"+c.ToString("X4"))));
  }
  MessageBox.Show(w,report+"\n按本机常规字体检查，未修改游戏字体。游戏实际加载和换行仍需实测。","字体预检");
 }
}
