using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Xml;
class Options {
 public int opacity=75, area=30, duration=90, size=100, density=80, delay=0, speed=200;
 public bool colors=true,quick=true,show=true;
 public int[] Values(){return new[]{opacity,area,duration,size,density,delay,colors?1:0};}
 public static readonly int[] Max={100,75,160,145,100,300,1}, Min={10,10,50,65,10,-300,0};
 public void Apply(int[] a){
  if(a.Length!=7)return;
  for(int k=0;k<7;k++)if(a[k]<Min[k]||a[k]>Max[k])return;
  opacity=a[0];area=a[1];duration=a[2];size=a[3];density=a[4];delay=a[5];colors=a[6]==1;
 }
 static string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MPCBE-Danmaku","settings.ini");
 public void Load(){try{if(File.Exists(path)){
  var a=File.ReadAllText(path).Split(',').Select(Int32.Parse).ToArray();
  if(a.Length>=8){
   quick=a[7]!=0;if(a.Length>=10)show=a[9]!=0;
   if(a.Length>=9)speed=Math.Max(100,Math.Min(400,a[8]));
   a=a.Take(7).ToArray();
  }
  Apply(a);
 }}catch{}}
 public bool Save(){
  string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(path));
   File.WriteAllText(tmp,string.Join(",",Values())+(quick?",1":",0")+","+speed+(show?",1":",0"));
   if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
   return true;
  }catch{return false;}finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch{}}
 }
}
class Item {
 public double t;public int rgb;public string text;public bool pin;
 public Item(double a,int c,string s,bool fix){t=a;rgb=c;text=s;pin=fix;}
}
sealed class DanmakuFile {
 public string Path;
 public List<Item> Items;
}
static class Sources {
 public static DanmakuFile AutoFind(string videoPath){
  if(string.IsNullOrEmpty(videoPath))return null;
  string dir=Path.GetDirectoryName(videoPath);if(string.IsNullOrEmpty(dir)||!Directory.Exists(dir))return null;
  string stem=Path.GetFileNameWithoutExtension(videoPath);if(string.IsNullOrEmpty(stem))return null;
  string[] suffixes={".danmaku",".弹幕",".danmu",""};
  string[] extensions={".ass",".ssa",".xml"};
  string[] folders={dir,Path.Combine(dir,"弹幕"),Path.Combine(dir,"Danmaku"),Path.Combine(dir,"danmaku")};
  foreach(var folder in folders){
   if(!Directory.Exists(folder))continue;
   foreach(var suffix in suffixes){
    foreach(var extension in extensions){
     string candidate=Path.Combine(folder,stem+suffix+extension);
     if(!File.Exists(candidate))continue;
     try{
      var items=Import(candidate);
      if(items.Count>0)return new DanmakuFile{Path=candidate,Items=items};
     }catch{}
    }
   }
  }
  return null;
 }
 public static List<Item> Import(string path){
  string extension=Path.GetExtension(path)??"";
  if(extension.Equals(".xml",StringComparison.OrdinalIgnoreCase))return ImportXml(path);
  return ImportAss(path);
 }
 static List<Item> ImportAss(string path){
  if(new FileInfo(path).Length>24000000)throw new Exception(Ui.T("弹幕文件过大，请按单集导入。","File too large. Import one episode at a time."));
  var result=new List<Item>();
  foreach(var line in File.ReadLines(path,Encoding.UTF8)){
   if(!line.StartsWith("Dialogue:",StringComparison.OrdinalIgnoreCase)||line.Length>1600)continue;
   var a=line.Split(new[]{','},10);TimeSpan time;
   if(a.Length!=10||!TimeSpan.TryParse(a[1],CultureInfo.InvariantCulture,out time))continue;
   string s=a[9];if(!s.Contains(@"\move(")&&!s.Contains(@"\pos("))continue;
   int rgb=0xffffff;var c=Regex.Match(s,@"\\1?c&H([0-9A-Fa-f]{6})&");
   if(c.Success){int bgr=Convert.ToInt32(c.Groups[1].Value,16);rgb=((bgr&255)<<16)|(bgr&0xff00)|(bgr>>16);}
   string txt=Regex.Replace(s,@"\{[^}]*\}","").Replace(@"\N"," ").Replace(@"\n"," ").Trim();
   if(time.TotalSeconds>=0&&txt.Length>0&&txt.Length<=120)result.Add(new Item(time.TotalSeconds,rgb,txt,s.Contains(@"\pos(")));
  }
  if(result.Count==0)throw new Exception(Ui.T("没有识别到移动或定位弹幕。请选择含有弹幕的 ASS/SSA 文件。","No moving or positioned comments found. Choose a danmaku ASS or SSA file."));
  return result.OrderBy(q=>q.t).ToList();
 }
 static List<Item> ImportXml(string path){
  if(new FileInfo(path).Length>80000000)throw new Exception(Ui.T("弹幕文件过大，请按单集导入。","File too large. Import one episode at a time."));
  var result=new List<Item>();
  var settings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,IgnoreComments=true,IgnoreProcessingInstructions=true,IgnoreWhitespace=true};
  try{
   using(var reader=XmlReader.Create(path,settings)){
    while(!reader.EOF){
     if(reader.NodeType==XmlNodeType.Element&&string.Equals(reader.LocalName,"d",StringComparison.OrdinalIgnoreCase)){
      string p=reader.GetAttribute("p");
      string text=reader.ReadElementContentAsString().Trim();
      if(string.IsNullOrEmpty(p)||text.Length==0||text.Length>120)continue;
      var a=p.Split(',');
      if(a.Length<4)continue;
      double time;int mode,color;
      if(!double.TryParse(a[0],NumberStyles.Float,CultureInfo.InvariantCulture,out time)||
         !int.TryParse(a[1],out mode)||!int.TryParse(a[3],out color))continue;
      if(double.IsNaN(time)||double.IsInfinity(time)||time<0||mode<1||mode>6)continue;
      result.Add(new Item(time,color&0xffffff,text.Replace("\r"," ").Replace("\n"," "),mode==4||mode==5));
     }else reader.Read();
    }
   }
  }catch(XmlException){throw new Exception(Ui.T("B 站 XML 弹幕格式有误。","Invalid Bilibili XML format."));}
  if(result.Count==0)throw new Exception(Ui.T("没有识别到 B 站 XML 弹幕。","No Bilibili comments found in the XML file."));
  return result.OrderBy(q=>q.t).ToList();
 }
}
class Scheduled {
 public double start,end;public float width,y;public bool pin;public Item item;
}
class Ribbon:IDisposable {
 public DesktopLayer gpu;
 List<Scheduled> entries=new List<Scheduled>();
 Dictionary<Scheduled,IDcVisual> live=new Dictionary<Scheduled,IDcVisual>();
 int W,H;float lineSize,speed;
 public int Total{get{return entries.Count;}} public int Visible{get{return live.Count;}}
 public Options opt;
 double anchor,realAnchor,playRate=-1;
 bool hasTime;
 public double compositionHz;
 public static double Now{get{return (double)Stopwatch.GetTimestamp()/Stopwatch.Frequency;}}
 public Ribbon(IntPtr hwnd){gpu=new DesktopLayer(hwnd);}
 public void Clear(){
  foreach(var v in live.Values)gpu.Remove(v);
  live.Clear();entries.Clear();hasTime=false;gpu.Commit();
 }
 static int Sample(string s,double t){uint h=(uint)(t*100+37);unchecked{foreach(char c in s)h=(h^c)*16777619;}return (int)(h%100);}
 public void Layout(List<Item> items,Options settings,int w,int h){
  foreach(var v in live.Values)gpu.Remove(v);
  live.Clear();entries.Clear();hasTime=false;opt=settings;W=w;H=h;speed=W*10f/opt.duration;
  lineSize=Math.Max(12f,H*.0325f*opt.size/100f);
  float step=(float)Math.Ceiling(lineSize*1.36f+2);
  int lanes=Math.Max(1,(int)((H*opt.area/100f-4)/step));
  var free=new double[lanes];var seen=new Dictionary<string,double>();
  using(var image=new Bitmap(4,4))using(var g=Graphics.FromImage(image))
  using(var font=new Font("Microsoft YaHei",lineSize,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var fmt=(StringFormat)StringFormat.GenericTypographic.Clone()){
   fmt.FormatFlags|=StringFormatFlags.NoWrap;
   foreach(var obj in items){
    double t=obj.t;
    if(Sample(obj.text,t)>=opt.density||obj.text.Length>120||obj.text.Length==0)continue;
    double last;if(seen.TryGetValue(obj.text,out last)&&t-last<12)continue;
    float span=(float)Math.Ceiling(g.MeasureString(obj.text,font,65535,fmt).Width+lineSize*.45+10);
    if(span>W*1.25f||span>6000)continue;
    int lane=-1;
    bool pin=obj.pin&&span<W*.92f&&free[0]<=t&&lanes>=3;
    if(pin)lane=0;else {
      for(int k=lanes>2?1:0;k<lanes;k++)if(free[k]<=t){lane=k;break;}
      if(lane<0&&lanes>2&&free[0]<=t-4)lane=0;
    }
    if(lane<0)continue;
    double len=pin?3.75:(W+span+6)/speed;
    free[lane]=t+(lane==0&&lanes>2?len+.08:(span+lineSize*.78f)/speed);
    seen[obj.text]=t;
    entries.Add(new Scheduled{item=obj,start=t,end=t+len,pin=pin,width=span,y=4+step*lane});
   }
  }
 }
 Bitmap Draw(Scheduled s) {
  var b=new Bitmap((int)s.width,(int)Math.Ceiling(lineSize*1.36+2),PixelFormat.Format32bppPArgb);
  int color=opt.colors?s.item.rgb:0xffffff;
  if(((color>>16)&255)*.299+((color>>8)&255)*.587+(color&255)*.114<53)color=0xffffff;
  int alpha=Math.Min(255,(int)Math.Round(opt.opacity*2.55));
  using(var g=Graphics.FromImage(b))
  using(var textPath=new GraphicsPath())
  using(var font=new FontFamily("Microsoft YaHei"))
  using(var fmt=(StringFormat)StringFormat.GenericTypographic.Clone())
  using(var border=new Pen(Color.FromArgb(alpha*9/10,4,9,14),Math.Max(1.7f,lineSize*.107f)))
  using(var fill=new SolidBrush(Color.FromArgb(alpha,Color.FromArgb(color)))){
   g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
   border.LineJoin=LineJoin.Round;fmt.FormatFlags|=StringFormatFlags.NoWrap;
   textPath.AddString(s.item.text,font,(int)FontStyle.Bold,lineSize,new PointF(lineSize*.19f+2,0),fmt);
   RectangleF bounds=textPath.GetBounds();
   using(var m=new Matrix()){
    float sc=Math.Min(1,(float)(b.Width-6)/Math.Max(1,bounds.Width));
    m.Translate((b.Width-bounds.Width*sc)/2-bounds.Left*sc,(b.Height-bounds.Height)/2-bounds.Top);m.Scale(sc,1);textPath.Transform(m);
   }
   g.DrawPath(border,textPath);g.FillPath(fill,textPath);
  }return b;
 }
 int LowerBound(double x){int lo=0,hi=entries.Count;while(lo<hi){int mid=(lo+hi)/2;if(entries[mid].start<x)lo=mid+1;else hi=mid;}return lo;}
 public void Sync(double time,double rate){
  time-=opt.delay/10d;
  var now=Now;
  double expected=anchor+(now-realAnchor)*playRate;
  bool reset=!hasTime||Math.Abs(rate-playRate)>.0001||Math.Abs(time-expected)>(rate>0?.16:.014);
  if(reset){anchor=time;realAnchor=now;playRate=rate;hasTime=true;}
  else time=expected;
  bool changed=reset;
  foreach(var k in live.Keys.ToArray()){
   if(k.end<=time||k.start>time){
    gpu.Remove(live[k]);live.Remove(k);changed=true;
   }
  }
  for(int i=LowerBound(time-40);i<entries.Count&&entries[i].start<=time;i++){
   var e=entries[i];if(e.end<=time)continue;
   IDcVisual v;
   if(!live.TryGetValue(e,out v)){
    using(var bitmap=Draw(e))v=gpu.Sprite(bitmap,e.y);
    live.Add(e,v);changed=true;
   }else if(!reset)continue;
   float x=e.pin?(W-e.width)*.5f:W+3-(float)(time-e.start)*speed;
   gpu.Travel(v,x,e.pin?0:(float)(speed*rate),rate>0?(e.end-time)/rate:0);
  }
  if(changed)gpu.Commit();
  if(compositionHz==0){var fs=gpu.Stats();if(fs.den!=0)compositionHz=(double)fs.num/fs.den;}
 }
 public void Dispose(){try{Clear();}catch{}gpu.Dispose();}
}
