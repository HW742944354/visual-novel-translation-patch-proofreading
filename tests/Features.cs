using System;
using System.IO;
using System.Threading.Tasks;
partial class App {
 static int FeatureTests(){
  projectFile=Path.Combine(Path.GetDirectoryName(file),"sample.vnproj");
  current.Terms="明天=明日";
  current.Rows.Add(new Segment{Text="a",Location="2",Locked=true,Target="A"});
  current.Rows.Add(new Segment{Text="b",Location="3"});
  int calls=0;
  Func<Profile,string,bool,Task<string>> mock=(c,s,t)=>{
   calls++;if(calls==1){if(!c.Prompt.Contains("明日"))throw new Exception();stop=true;}
   if(calls==2&&!c.Prompt.Contains("明天见"))throw new Exception();
   return Task.FromResult("译"+s);
  };
  if(RunBatch(mock).Result!=1||!Checkpoint())return 10;
  stop=false;current=Json().Deserialize<Extraction>(File.ReadAllText(projectFile));
  if(RunBatch(mock).Result!=1||calls!=2||current.Rows[1].Target!="A")return 11;
  current.Rows[0].Target=null;
  if(RunBatch(mock).Result!=1||calls!=2)return 12;
  Page(1);proof.SelectedIndex=0;Box("ProofText").Text="校对，\"好\"";
  Flush();var output=Path.Combine(Path.GetDirectoryName(file),"test.csv");WriteRows(output);
  Change(current.Rows[0],"临时");Change(current.Rows[1],"覆盖");
  if(Merge(output)!=1||current.Rows[1].Target!="A"||Issue(new Segment{Text="[a]",Target="b"})=="")return 13;
  ShowProof();Page(4);return 0;
 }
}
