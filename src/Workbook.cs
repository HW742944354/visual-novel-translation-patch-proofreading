using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
using System.Xml;
using System.Collections.Generic;

partial class App {
 static XNamespace sheetNs="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
 static XNamespace relNs="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
 static void Part(ZipArchive z,string name,string xml){
  using(var writer=new StreamWriter(z.CreateEntry(name).Open()))writer.Write(xml);
 }
 static void Book(string fileName){
  using(var z=new ZipArchive(new FileStream(fileName,FileMode.CreateNew),ZipArchiveMode.Create)){
   Part(z,"[Content_Types].xml","<Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'><Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/><Default Extension='xml' ContentType='application/xml'/><Override PartName='/xl/workbook.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml'/><Override PartName='/xl/worksheets/sheet1.xml' ContentType='application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml'/></Types>");
   string rel="<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'><Relationship Id='rId1' Type='"+relNs+"/";
   Part(z,"_rels/.rels",rel+"officeDocument' Target='xl/workbook.xml'/></Relationships>");
   Part(z,"xl/_rels/workbook.xml.rels",rel+"worksheet' Target='worksheets/sheet1.xml'/></Relationships>");
   Part(z,"xl/workbook.xml","<workbook xmlns='"+sheetNs+"' xmlns:r='"+relNs+"'><sheets><sheet name='校对' sheetId='1' r:id='rId1'/></sheets></workbook>");
   var rows=new XElement(sheetNs+"sheetData");
   int n=0;
   var columns=new[]{"Location","Role","Text","Target","Locked"};
   foreach(var fields in new[]{columns}.Concat(current.Rows.Select(r=>new[]{r.Location,r.Role,r.Text,r.Target,r.Locked.ToString()}))){
    n++;
    var row=new XElement(sheetNs+"row",new XAttribute("r",n));
    for(int i=0;i<5;i++)row.Add(new XElement(sheetNs+"c",new XAttribute("r","ABCDE"[i].ToString()+n),new XAttribute("t","inlineStr"),
     new XElement(sheetNs+"is",new XElement(sheetNs+"t",new XAttribute(XNamespace.Xml+"space","preserve"),fields[i]??""))));
    rows.Add(row);
   }
   var sheet=new XElement(sheetNs+"worksheet",new XElement(sheetNs+"cols",new[]{36,15,48,48,10}.Select((x,i)=>new XElement(sheetNs+"col",new XAttribute("min",i+1),new XAttribute("max",i+1),new XAttribute("width",x),new XAttribute("customWidth",1)))),rows);
   Part(z,"xl/worksheets/sheet1.xml",sheet.ToString(SaveOptions.DisableFormatting));
  }
 }
 static XElement XmlPart(ZipArchiveEntry entry){
  if(entry==null)throw new IOException("工作表缺少必要的 XML 文件。");
  using(var s=entry.Open())
  using(var xml=XmlReader.Create(s,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=64000000}))
   return XElement.Load(xml,LoadOptions.PreserveWhitespace);
 }
 static int MergeBook(string fileName){
  PatchWorkbench.RejectReparseChain(fileName);
  var seen=new HashSet<string>();
  var index=new Dictionary<string,Segment>();
  foreach(var row in current.Rows){
   if(row==null||String.IsNullOrEmpty(row.Location)||index.ContainsKey(row.Location))throw new IOException("工程位置缺失或重复。");
   index.Add(row.Location,row);
  }
  var updates=new Dictionary<Segment,string>();
  using(var z=new ZipArchive(File.OpenRead(fileName),ZipArchiveMode.Read)){
   var strings=z.GetEntry("xl/sharedStrings.xml");
   var pool=strings==null?new string[0]:XmlPart(strings).Elements(sheetNs+"si").Select(x=>x.Value).ToArray();
   var sheet=XmlPart(z.GetEntry("xl/worksheets/sheet1.xml"));
   int n=0;
   foreach(var row in sheet.Descendants(sheetNs+"row")){
    var a=new string[5];
    foreach(var cell in row.Elements(sheetNs+"c")){
     string addr=(string)cell.Attribute("r");
    if(String.IsNullOrEmpty(addr)||addr.Length<2)throw new IOException("单元格地址无效。");
     int i=addr[0]-'A';
     if(i<0||i>4||!Char.IsDigit(addr[1]))continue;
     if(cell.Element(sheetNs+"f")!=null)throw new IOException("不接受公式单元格。");
     var type=(string)cell.Attribute("t");
     string v=(string)cell.Element(sheetNs+"v");
    int pos;
    if(type=="s"){
     if(!Int32.TryParse(v,out pos)||pos<0||pos>=pool.Length)throw new IOException("共享字符串索引无效："+addr);
     a[i]=pool[pos];
    }else if(type=="inlineStr"){
     var inline=cell.Element(sheetNs+"is");if(inline==null)throw new IOException("缺少文本："+addr);
     a[i]=inline.Value;
    }else a[i]=v;
    }
    if(n++==0){if(a[0]!="Location"||a[2]!="Text"||a[3]!="Target")throw new IOException("校对表头不匹配。");continue;}
    if(String.IsNullOrEmpty(a[0]))continue;
   if(!seen.Add(a[0]))throw new IOException("表格位置重复："+a[0]);
    Segment r;
    if(!index.TryGetValue(a[0],out r)||a[2]!=r.Text)throw new IOException("原文或位置不符。");
    if(!r.Locked&&!String.IsNullOrEmpty(a[3])&&r.Target!=a[3])updates.Add(r,a[3]);
   }
  }
  foreach(var item in updates)Change(item.Key,item.Value);
  return updates.Count;
 }
}
