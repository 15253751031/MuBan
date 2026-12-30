using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.IO;
using System.Diagnostics;
using System.Globalization;
using Windows.Media.Ocr;
using Windows.Globalization;
using Windows.Graphics.Imaging;

internal sealed class Caption {
 public string English="",Chinese="";
 public int Width;
 public bool Screen;
 public List<Word> Words=new List<Word>();
 public List<Glyph> Glyphs=new List<Glyph>();
 public sealed class Word { public int Start,End;public RectangleF Bounds; }
 public sealed class Glyph { public int Index;public char Value;public RectangleF Bounds; }
 // Match the OCR boxes to the normalized English string, including contractions.
 public void Map(string text,IEnumerable<OcrLine> lines,int top){
  Words.Clear();Glyphs.Clear();
  var textBoxes=new List<RectangleF>();
  var letters=new StringBuilder();
  foreach(var word in lines.SelectMany(l=>l.Words)){
   var r=word.BoundingRect;
   string token=Regex.Replace(word.Text,@"[^A-Za-z0-9]","");
   float advance=(float)r.Width/Math.Max(1,token.Length);
   for(int i=0;i<token.Length;i++){
    letters.Append(token[i]);textBoxes.Add(new RectangleF((float)r.X+i*advance,top+(float)r.Y,advance,(float)r.Height));
   }
  }
  if(Regex.Replace(text,@"[^A-Za-z0-9]","")!=letters.ToString())return;
  Glyphs.Clear();int g=0;
  for(int i=0;i<text.Length;i++)if(text[i]<128&&char.IsLetterOrDigit(text[i]))Glyphs.Add(new Glyph{Index=i,Value=text[i],Bounds=textBoxes[g++]});
  int j=0;
  foreach(Match m in Regex.Matches(text,@"[A-Za-z0-9]+(?:['-][A-Za-z0-9]+)*")){
   int n=m.Value.Count(char.IsLetterOrDigit);
   var box=textBoxes[j++];for(int i=1;i<n;i++)box=RectangleF.Union(box,textBoxes[j++]);
   if(m.Index+m.Length<=400)Words.Add(new Word{Start=m.Index,End=m.Index+m.Length,Bounds=box});
  }
 }
  // Use exact subtitle text while keeping the OCR word locations. The
  // alignment also splits an OCR word when tight spacing merged two words.
  public bool Correct(string exact){
   if(string.IsNullOrEmpty(exact)||Words.Count==0)return false;
   var ocrChars=new List<char>();var ocrBoxes=new List<RectangleF>();
   foreach(var word in Words){
    if(word.Start<0||word.End>English.Length||word.End<=word.Start)continue;
    string token=Regex.Replace(English.Substring(word.Start,word.End-word.Start),@"[^A-Za-z0-9]","");
    if(token.Length==0)continue;
    float step=word.Bounds.Width/token.Length;
    for(int i=0;i<token.Length;i++){
     ocrChars.Add(char.ToLowerInvariant(token[i]));
     ocrBoxes.Add(new RectangleF(word.Bounds.Left+step*i,word.Bounds.Top,Math.Max(.5f,step),word.Bounds.Height));
    }
   }
   var exChars=new List<char>();var posMap=new int[exact.Length];for(int i=0;i<posMap.Length;i++)posMap[i]=-1;
   for(int i=0;i<exact.Length;i++)if(char.IsLetterOrDigit(exact[i])){
    posMap[i]=exChars.Count;exChars.Add(char.ToLowerInvariant(exact[i]));
   }
   int n=exChars.Count,m=ocrChars.Count;if(n==0||m==0)return false;
   var dp=new int[n+1,m+1];
   for(int i=0;i<=n;i++)dp[i,0]=i;for(int j=0;j<=m;j++)dp[0,j]=j;
   for(int i=1;i<=n;i++)for(int j=1;j<=m;j++){
    int cost=exChars[i-1]==ocrChars[j-1]?0:1;
    dp[i,j]=Math.Min(Math.Min(dp[i-1,j]+1,dp[i,j-1]+1),dp[i-1,j-1]+cost);
   }
   var mapped=new int[n];for(int i=0;i<n;i++)mapped[i]=-1;
   int x=n,y=m;while(x>0||y>0){
    if(x>0&&y>0){
     int cost=exChars[x-1]==ocrChars[y-1]?0:1;
     if(dp[x,y]==dp[x-1,y-1]+cost){mapped[x-1]=y-1;x--;y--;continue;}
    }
    if(x>0&&dp[x,y]==dp[x-1,y]+1){x--;continue;}
    if(y>0&&dp[x,y]==dp[x,y-1]+1){y--;continue;}
    if(x>0&&y>0){mapped[x-1]=y-1;x--;y--;}else if(x>0)x--;else y--;
   }
   var has=new bool[n];var boxes=new RectangleF[n];bool any=false;
   for(int i=0;i<n;i++)if(mapped[i]>=0){boxes[i]=ocrBoxes[mapped[i]];has[i]=true;any=true;}
   if(!any)return false;
   int cursor=0;
   while(cursor<n){
    if(has[cursor]){cursor++;continue;}
    int a=cursor;while(cursor<n&&!has[cursor])cursor++;int b=cursor-1;
    int before=a-1,after=cursor;
    if(before>=0&&after<n){
     float left=boxes[before].Right,right=boxes[after].Left,step=Math.Max(1f,(right-left)/(b-a+2));
     float top=boxes[before].Top,height=boxes[before].Height;
     for(int k=a;k<=b;k++){boxes[k]=new RectangleF(left+step*(k-a+1),top,step,height);has[k]=true;}
    }else if(before>=0){
     float step=Math.Max(1f,boxes[before].Width),left=boxes[before].Right;
     for(int k=a;k<=b;k++){boxes[k]=new RectangleF(left+step*(k-a),boxes[before].Top,step,boxes[before].Height);has[k]=true;}
    }else{
     float step=Math.Max(1f,boxes[after].Width),right=boxes[after].Left;
     for(int k=a;k<=b;k++){boxes[k]=new RectangleF(right-step*(b-k+1),boxes[after].Top,step,boxes[after].Height);has[k]=true;}
    }
   }
   var replacement=new List<Word>();
   foreach(Match match in Regex.Matches(exact,@"[A-Za-z0-9]+(?:['-][A-Za-z0-9]+)*")){
    if(match.Index+match.Length>400)continue;
    var box=RectangleF.Empty;bool found=false;int end=Math.Min(exact.Length,match.Index+match.Length);
    for(int k=match.Index;k<end;k++){
     int index=posMap[k];if(index<0||!has[index])continue;
     box=found?RectangleF.Union(box,boxes[index]):boxes[index];found=true;
    }
    if(found)replacement.Add(new Word{Start=match.Index,End=match.Index+match.Length,Bounds=box});
   }
   if(replacement.Count==0)return false;
   var glyphs=new List<Glyph>();
   for(int i=0;i<exact.Length;i++){
    int index=posMap[i];if(index<0||!has[index])continue;
    glyphs.Add(new Glyph{Index=i,Value=exact[i],Bounds=boxes[index]});
   }
   English=exact;Words=replacement;Glyphs=glyphs;return true;
  }
  public bool SelectionCutsWord(int start,int length){
   int end=Math.Min(English.Length,start+length);
   foreach(var word in Words)if((start>word.Start&&start<word.End)||(end>word.Start&&end<word.End))return true;
   return false;
  }
  public string SelectionText(int start,int length){
   if(start<0||length<=0||start>=English.Length)return "";
   int end=Math.Min(English.Length,start+length);
   string value=English.Substring(start,end-start).Trim();
   if(SelectionCutsWord(start,length))value=Regex.Replace(value,@"\s+","");
   return value;
  }
  public bool SelectionJoined(int start,int length){
   if(start<0||length<=0||start>=English.Length)return false;
   int end=Math.Min(English.Length,start+length);
   return SelectionCutsWord(start,length)&&SelectionText(start,length)!=English.Substring(start,end-start).Trim();
  }
}
static class Frame {
 public static string Locate(string title,out int season){
  season=1;
  var m=Regex.Match(title??"",@"S0([1-9])E\d+",RegexOptions.IgnoreCase);
  if(!m.Success)return null;
  season=int.Parse(m.Groups[1].Value);
  // Optional legacy subtitle layout, restricted to a folder explicitly set by the user.
  var root=Environment.GetEnvironmentVariable("MPC_DANMAKU_LAYOUT_ROOT");
  if(string.IsNullOrWhiteSpace(root)||!Path.IsPathRooted(title)||!File.Exists(title))return null;
  try{
   var folder=Path.GetFullPath(root).TrimEnd('\\')+"\\";
   if(Path.GetFullPath(title).StartsWith(folder,StringComparison.OrdinalIgnoreCase)&&Ffmpeg()!=null)return title;
  }catch{}
  return null;
 }
 public static string Ffmpeg(){
  var dirs=new List<string>{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Microsoft\WinGet\Links")};
  dirs.AddRange((Environment.GetEnvironmentVariable("PATH")??"").Split(';'));
  foreach(var value in dirs)try{
   var dir=value.Trim().Trim('"');
   if(!Regex.IsMatch(dir,@"^[A-Za-z]:[\\/]"))continue;
   var exe=Path.Combine(dir,"ffmpeg.exe");
   if(File.Exists(exe))return exe;
  }catch{}
  return null;
 }
 // Used only for videos that do not have a known local-file caption layout.
 // The capture is limited to the subtitle band of the player, never the desktop.
 public static Bitmap Capture(Rectangle area){
  if(area.Width<40||area.Height<30)return null;Bitmap image=null;
  try{
   image=new Bitmap(area.Width,area.Height,PixelFormat.Format32bppPArgb);
   using(var g=Graphics.FromImage(image))g.CopyFromScreen(area.Location,Point.Empty,area.Size,CopyPixelOperation.SourceCopy);
   return image;
  }catch{if(image!=null)image.Dispose();return null;}
 }
 public static async Task<Caption> ReadScreen(Bitmap capture,Rectangle region,Point? focus=null){
  var c=new Caption();c.Width=region.Width;c.Screen=true;
  var en=OcrEngine.TryCreateFromLanguage(new Language("en-US"));
  if(en==null)throw new InvalidOperationException(Ui.T("请安装 Windows 英语 OCR 语言包，或直接输入台词。","Install Windows English OCR or type the line below."));
  Bitmap work=capture;bool resized=false;
  try{
   double scale=Math.Min(1.0,2400.0/Math.Max(1,Math.Max(capture.Width,capture.Height)));
   if(scale<0.999){
    int nw=Math.Max(1,(int)Math.Round(capture.Width*scale)),nh=Math.Max(1,(int)Math.Round(capture.Height*scale));
    work=new Bitmap(nw,nh,PixelFormat.Format32bppPArgb);resized=true;
    using(var g=Graphics.FromImage(work)){
     g.InterpolationMode=InterpolationMode.HighQualityBicubic;
     g.DrawImage(capture,new Rectangle(0,0,nw,nh),new Rectangle(0,0,capture.Width,capture.Height),GraphicsUnit.Pixel);
    }
   }
   int w=work.Width,h=work.Height;
   var raw=Pixels(work,new Rectangle(0,0,w,h));
   c.English=await Region(en,raw,w,h,false,c,0);
   // A nonempty result can still be missing the first or last word.
   // Retry on a high-contrast mask only if a word at the click is missing.
   if(c.Words.Count==0||focus.HasValue&&!HasWord(c,region,w,h,focus.Value)){
    var alt=new Caption{Width=region.Width,Screen=true};
    alt.English=await Region(en,WithoutBackdrop(Letters(raw,w,h),w,h),w,h,false,alt,0);
    if(c.Words.Count==0||HasWord(alt,region,w,h,focus.Value))c=alt;
   }
   float sx=(float)region.Width/work.Width,sy=(float)region.Height/work.Height;
   foreach(var word in c.Words){
    var b=word.Bounds;word.Bounds=new RectangleF(region.X+b.X*sx,region.Y+b.Y*sy,b.Width*sx,b.Height*sy);
   }
   foreach(var glyph in c.Glyphs){
    var b=glyph.Bounds;glyph.Bounds=new RectangleF(region.X+b.X*sx,region.Y+b.Y*sy,b.Width*sx,b.Height*sy);
   }
   return c;
  }finally{if(resized)work.Dispose();}
 }
 static bool HasWord(Caption c,Rectangle region,int w,int h,Point point){
  var local=new PointF((point.X-region.X)*w/(float)region.Width,(point.Y-region.Y)*h/(float)region.Height);
  return c.Words.Any(word=>RectangleF.Inflate(word.Bounds,4,6).Contains(local));
 }
 public static Bitmap FromFile(string file,double seconds){
  var exe=Ffmpeg();
  if(exe==null||!File.Exists(file))return null;
  string seek=Math.Max(0,seconds).ToString("0.000",CultureInfo.InvariantCulture);
  string args="-nostdin -loglevel error -ss "+seek+" -i \""+file+"\" -map 0:v:0 -an -sn -vf \"scale=-2:1080,crop=iw:240:0:ih-240\" -frames:v 1 -f image2pipe -vcodec bmp pipe:1";
  var psi=new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
  using(var p=Process.Start(psi))using(var buf=new MemoryStream()){
   p.BeginErrorReadLine();var copy=p.StandardOutput.BaseStream.CopyToAsync(buf);
   if(!p.WaitForExit(4500)){try{p.Kill();}catch{}return null;}
   if(!copy.Wait(1000)||p.ExitCode!=0||buf.Length==0)return null;
   buf.Position=0;using(var frame=new Bitmap(buf))return new Bitmap(frame);
  }
 }
 static byte[] Pixels(Bitmap src,Rectangle rc){
  var d=src.LockBits(rc,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
  try{
   var b=new byte[rc.Width*rc.Height*4];
   for(int y=0;y<rc.Height;y++)Marshal.Copy(IntPtr.Add(d.Scan0,y*d.Stride),b,y*rc.Width*4,rc.Width*4);
   return b;
  }finally{src.UnlockBits(d);}
 }
 static byte[] Letters(byte[] b,int w,int h){
  // Extract the bright, dark-outlined subtitles from the colored background.
  var mask=new byte[b.Length];
  for(int i=0;i<b.Length;i+=4){
   int low=Math.Min(b[i],Math.Min(b[i+1],b[i+2]));
   int high=Math.Max(b[i],Math.Max(b[i+1],b[i+2]));
   byte v=(byte)Math.Min(255,Math.Max(0,(218-low+(high-low)/2)*5));
   mask[i]=mask[i+1]=mask[i+2]=v;mask[i+3]=255;
  }
  return mask;
 }
 static byte[] WithoutBackdrop(byte[] mask,int w,int h){
  // White backgrounds and white letter fills can have the same brightness.
  // A glyph is isolated by its dark outline. Remove large connected bright regions.
  var seen=new bool[w*h];var pixels=new int[w*h];
  for(int seed=0;seed<seen.Length;seed++){
   if(seen[seed]||mask[seed*4]>224)continue;
   int size=1,x0=w,x1=0,y0=h,y1=0;
   pixels[0]=seed;seen[seed]=true;
   for(int j=0;j<size;j++){
    int p=pixels[j],x=p%w,y=p/w;
    x0=Math.Min(x,x0);x1=Math.Max(x,x1);y0=Math.Min(y,y0);y1=Math.Max(y,y1);
    for(int k=0;k<4;k++){
     int q=k==0?p-1:k==1?p+1:k==2?p-w:p+w;
     if(q<0||q>=seen.Length||(k==0&&x==0)||(k==1&&x==w-1)||seen[q]||mask[4*q]>224)continue;
     seen[q]=true;pixels[size++]=q;
    }
   }
   if(size>=4&&size<=2200&&x1-x0<75&&y1-y0<=62)continue;
   for(int j=0;j<size;j++){int i=4*pixels[j];mask[i]=mask[i+1]=mask[i+2]=255;}
  }
  return mask;
 }
 static async Task<string> Region(OcrEngine ocr,byte[] data,int width,int height,bool chinese,Caption cap=null,int top=0){
  using(var bmp=SoftwareBitmap.CreateCopyFromBuffer(data.AsBuffer(),BitmapPixelFormat.Bgra8,width,height,BitmapAlphaMode.Ignore)){
   var result=await ocr.RecognizeAsync(bmp);
   var lines=result.Lines.Where(l=>l.Words.Count>0&&l.Words.Max(x=>x.BoundingRect.Height)>=15).ToList();
   var text=string.Join(" ",lines.Select(l=>l.Text)).Trim();
   if(chinese)return Regex.IsMatch(text,@"[\u4e00-\u9fff]")?text.Replace(" ",""):"";
   text=Regex.Replace(text.Replace('’','\'').Replace('‘','\''),@"[^A-Za-z0-9 .,!?;:'""()\-]+"," ");
   text=Regex.Replace(text,@"\s+"," ").Trim(' ','-','.');
   text=Regex.Replace(text,@"\b([a-zA-Z]+)\s*'\s*(s|ll|ve|d|t|m|re)\b","$1'$2",RegexOptions.IgnoreCase);
   if(!Regex.IsMatch(text,@"[a-zA-Z]{2}|\b[IA]\b"))return "";
   if(cap!=null)cap.Map(text,lines,top);
   return text;
  }
 }
 public static async Task<Caption> Read(Bitmap strip,int season=1){
  var c=new Caption();
  var en=OcrEngine.TryCreateFromLanguage(new Language("en-US"));
  if(en==null)throw new InvalidOperationException(Ui.T("请安装 Windows 英语 OCR 语言包，或直接输入台词。","Install Windows English OCR or type the line below."));
  int w=strip.Width;c.Width=w;
  bool reversed=season>=6&&season<=8;
  int pad=strip.Height-210;
  int enTop=pad+(reversed?-Math.Min(14,pad):season==5?127:season==9?151:106);
  int enHeight=pad+(reversed?125:season==5?187:season==9?210:171)-enTop;
  var raw=Pixels(strip,new Rectangle(0,enTop,w,enHeight));
  int top=1080-strip.Height+enTop;
  c.English=await Region(en,WithoutBackdrop(Letters(raw,w,enHeight),w,enHeight),w,enHeight,false,c,top);
  if(c.English.Length==0)c.English=await Region(en,raw,w,enHeight,false,c,top);
  var zh=OcrEngine.TryCreateFromLanguage(new Language("zh-Hans-CN"));
  if(zh!=null){
   int zhTop=pad+(reversed?125:season==5?64:season==9?84:40);
   var upper=Pixels(strip,new Rectangle(0,zhTop,w,68));
   c.Chinese=await Region(zh,Letters(upper,w,68),w,68,true);
  }
  return c;
 }
}
