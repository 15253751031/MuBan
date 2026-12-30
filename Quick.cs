using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.InteropServices;

// The small card, caption and mouse surface never take focus away from MPC.
class PassiveWindow : Form {
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int cx,int cy,uint flags);
 public void RaiseTop(){
  if(IsHandleCreated&&Visible)SetWindowPos(Handle,(IntPtr)(-1),0,0,0,0,0x0001|0x0002|0x0010|0x0200);
 }
 public PassiveWindow(){
  StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
  FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
 }
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x80;return p;}}
 protected override void WndProc(ref Message m){
  if(m.Msg==0x21){m.Result=(IntPtr)3;return;} // MA_NOACTIVATE
  base.WndProc(ref m);
 }
}

sealed class ClickStrip : PassiveWindow {
 public Action<Point> Press,Release;
 public Action Lost;
 bool down;
 public ClickStrip(){
  Text=Ui.T("字幕点词","Click to look up");BackColor=Color.Black;Opacity=2.0/255;Cursor=Cursors.Hand;
 }
 public void Present(Rectangle r){
  if(Bounds!=r)Bounds=r;
  if(!Visible)Show();
  RaiseTop();
 }
 public void Reset(){
  down=false;if(Capture)Capture=false;if(Visible)Hide();
 }
 protected override void OnMouseDown(MouseEventArgs e){
  if(e.Button!=MouseButtons.Left)return;
  down=true;Capture=true;Press(PointToScreen(e.Location));
 }
 protected override void OnMouseUp(MouseEventArgs e){
  if(e.Button!=MouseButtons.Left||!down)return;
  var p=PointToScreen(e.Location);down=false;Capture=false;Release(p);
 }
 protected override void OnMouseCaptureChanged(EventArgs e){
  base.OnMouseCaptureChanged(e);
  if(down&&!Capture){down=false;Lost();}
 }
}

sealed class QuickChoice {
 public Caption Text;
 public int Start,Count;
 public string Selected;
 public bool Joined;
 public double At;
 public bool Resume;
 public string Phrase {get{return Selected??Text.English.Substring(Start,Count);}}
 public static Rectangle Zone(Rectangle area,int season){
  if(area.Width<300||area.Height<220)return Rectangle.Empty;
  double width=season>=6?1920:season==2||season==3?1424:season==1?1438:1440;
  var pic=View.Picture(area,width/1080.0);
  bool upper=season>=6&&season<=8;
  int top=upper?856:season==5?995:season==9?1015:974;
  int bottom=upper?995:season==5?1058:season==9?1073:1043;
  return Rectangle.FromLTRB(pic.Left+pic.Width/40,pic.Top+pic.Height*top/1080,
   pic.Right-pic.Width/40,pic.Top+pic.Height*bottom/1080);
 }
 // Unknown videos can use different hard/soft subtitle styles. Arm a wider
 // bottom band and OCR the actual visible frame only after the click.
 public static Rectangle GenericZone(Rectangle area){
  if(area.Width<300||area.Height<220)return Rectangle.Empty;
  return Rectangle.FromLTRB(area.Left,area.Top+area.Height*75/100,
   area.Right,area.Top+area.Height*97/100);
 }
 public static int[] Pick(WordMap map,Point start,Point end){
  var a=new Point(start.X-map.Area.X,start.Y-map.Area.Y);
  var b=new Point(end.X-map.Area.X,end.Y-map.Area.Y);
  int index=map.Hit(a,false);
  if(index<0)return null;
  bool drag=Math.Abs(a.X-b.X)>6||Math.Abs(a.Y-b.Y)>6;
  int last=drag?map.Hit(b,true):index;
  return last<0?null:map.Range(index,last);
 }
}

sealed class WordCard : PassiveWindow {
 public Action More,CloseCard,Play;
 string word="",sound="",gloss="";
 Rectangle close,more,play;
 float zoom;bool pending;
 int X(int v){return (int)Math.Round(zoom*v);}
 int hover;
 public string Gloss{get{return gloss;}}
 public WordCard(){
  Text=Ui.T("英语取词 · 单词释义","MuBan · Definition");BackColor=Theme.Paper;DoubleBuffered=true;
  SetStyle(ControlStyles.ResizeRedraw,true);
 }
 public void Present(Rectangle area,Point anchor,string token){
  pending=string.IsNullOrEmpty(token);
  var screen=Screen.FromRectangle(area).Bounds;
  var visible=Rectangle.Intersect(screen,area);if(visible.Width<260||visible.Height<180)visible=area;
  zoom=(float)Math.Min(Math.Min(1.35,Math.Max(1.0,screen.Height/1080.0)),(visible.Width-12)/358d);
  word=token??"";sound="";gloss="";
  int w=X(pending?186:358),h=X(44);
  if(!pending){
   string s=Lexicon.Explain(token);
   var match=System.Text.RegularExpressions.Regex.Match(s,@"^((?:原形|Base form)\s+)?([a-zA-Z'-]+)\s+(?:/([^/\r\n]+)/\s+)?");
   if(match.Success&&(match.Groups[1].Success||string.Equals(match.Groups[2].Value,Lexicon.Normalize(token),StringComparison.OrdinalIgnoreCase))){
    if(match.Groups[1].Success)sound=Ui.T("原形 ","Base form ")+match.Groups[2].Value+"   ";
    if(match.Groups[3].Success)sound+="/"+match.Groups[3].Value+"/";
    s=s.Substring(match.Length);
   }
   int split=s.IndexOf("\r\n\r\n");
   if(split>0)s=s.Substring(0,split);
   gloss=s.Replace("   ","  ").Trim();
   using(var f=Theme.F(X(15),false)){
    int textHeight=TextRenderer.MeasureText(gloss,f,new Size(w-X(32),1000),TextFormatFlags.WordBreak|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix).Height;
    h=X(103)+Math.Min(X(78),Math.Max(X(26),textHeight+X(2)));
   }
  }
  int left=Math.Max(visible.Left+4,Math.Min(visible.Right-w-4,anchor.X-w/2));
  int y=Math.Max(visible.Top+4,Math.Min(visible.Bottom-h-4,anchor.Y-h-X(12)));
  Bounds=new Rectangle(left,y,w,h);
  close=new Rectangle(w-X(41),X(4),X(37),X(34));
  more=new Rectangle(w-X(137),h-X(44),X(121),X(32));
  play=new Rectangle(X(12),h-X(44),X(118),X(32));
  using(var path=new GraphicsPath()){
   int d=X(21);path.AddArc(0,0,d,d,180,90);path.AddArc(w-d,0,d,d,270,90);
   path.AddArc(w-d,h-d,d,d,0,90);path.AddArc(0,h-d,d,d,90,90);path.CloseFigure();
   var old=Region;Region=new Region(path);if(old!=null)old.Dispose();
  }
  hover=0;Cursor=Cursors.Default;Invalidate();if(!Visible)Show();RaiseTop();
 }
 void Draw(Graphics g,string value,Rectangle r,int size,Color color,bool bold,bool center,bool wrap){
  using(var f=Theme.F(X(size),bold)){
   var flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis;
   flags|=wrap?TextFormatFlags.WordBreak:(TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter);
   if(center)flags|=TextFormatFlags.HorizontalCenter;
   TextRenderer.DrawText(g,value,f,r,color,flags);
  }
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Theme.Paper);
  if(pending){
   Draw(g,Ui.T("正在识别英文…","Reading subtitles…"),new Rectangle(X(16),0,Width-X(52),Height),14,Theme.Mint,true,false,false);
  }else{
   int tw;
   using(var f=Theme.F(X(21),true))tw=Math.Min(Width-X(62),TextRenderer.MeasureText(word,f,Size.Empty,TextFormatFlags.NoPadding).Width+X(3));
   Draw(g,word,new Rectangle(X(16),X(7),tw,X(34)),21,Theme.Mint,true,false,false);
   if(sound.Length>0&&tw<Width-X(125))Draw(g,sound,new Rectangle(tw+X(24),X(10),Width-tw-X(68),X(31)),14,Theme.Sub,false,false,false);
   Draw(g,gloss,new Rectangle(X(16),X(45),Width-X(32),Height-X(100)),15,Theme.Main,false,false,true);
   using(var p=new Pen(Color.FromArgb(55,70,88)))g.DrawLine(p,X(16),Height-X(52),Width-X(16),Height-X(52));
   using(var b=new SolidBrush(hover==2?Color.FromArgb(151,245,218):Theme.Mint))Theme.PaintRound(g,b,more,X(7));
   Draw(g,Ui.T("短语与详解  ›","Explain more  ›"),more,13,Color.FromArgb(13,42,42),true,true,false);
   Draw(g,Ui.T("继续看   空格","Play   Space"),play,13,hover==3?Theme.Mint:Theme.Main,false,true,false);
  }
  Draw(g,"×",close,21,hover==1?Theme.Mint:Theme.Sub,false,true,false);
 }
 int Part(Point p){return close.Contains(p)?1:pending?0:more.Contains(p)?2:play.Contains(p)?3:0;}
 protected override void OnMouseMove(MouseEventArgs e){
  int h=Part(e.Location);if(h==hover)return;
  hover=h;Cursor=h==0?Cursors.Default:Cursors.Hand;Invalidate();
 }
 protected override void OnMouseLeave(EventArgs e){hover=0;Cursor=Cursors.Default;Invalidate();}
 protected override void OnMouseUp(MouseEventArgs e){
  if(e.Button!=MouseButtons.Left)return;
  switch(Part(e.Location)){case 1:CloseCard();break;case 2:More();break;case 3:Play();break;}
 }
}


// Only a click in the English strip starts the local decoder. A second selection
// reuses the word coordinates from the same paused frame.
sealed class QuickLookup : IDisposable {
 readonly Func<Sample> latest;
 readonly Func<Sample,Rectangle> activeArea;
 readonly Func<Sample,bool,bool> playback;
 readonly Action expand;
 readonly ClickStrip strip=new ClickStrip();
 readonly WordCard card=new WordCard();
 readonly StudySession session=new StudySession();
 SubtitlePick band;
 QuickChoice choice;
 Point first,last;
 Rectangle area;
 bool released,read,seenPause,disposed,allowed;
 int generation,season;
 string title,path,videoPath;
 SubtitleText subtitles;
 WordMap map;
 double started,nextTop;
 public bool Active {get{return session.Media!=null;}}
 public QuickLookup(Func<Sample> sample,Func<Sample,Rectangle> visible,Func<Sample,bool,bool> send,Action details){
  latest=sample;activeArea=visible;playback=send;expand=details;
  strip.Press=Begin;strip.Release=End;strip.Lost=Dismiss;
  card.More=Expand;card.CloseCard=Dismiss;card.Play=Continue;
 }
 public void Tick(Sample media,Rectangle viewport,bool enabled,Point cursor){
  if(disposed)return;
  if(Ribbon.Now>=nextTop){
   nextTop=Ribbon.Now+.25;
   if(strip.Visible)strip.RaiseTop();
   if(card.Visible)card.RaiseTop();
   if(band!=null&&band.Visible)band.RaiseTop();
  }
  allowed=enabled;
  if(Active){
   if(media==null||!session.Matches(media)||Math.Abs(media.time-session.At)>(media.kind==PlayerKind.Mpc?.65:.9)){
    Reset();return;
   }
   if(!media.playing&&media.when>=session.Media.when)seenPause=true;
   if(media.playing&&(seenPause||media.when-session.Media.when>(media.kind==PlayerKind.Mpc?.32:.7))){Reset();return;}
   if(!enabled||viewport.IsEmpty||viewport!=area){
    // Do not send a Play command to a background window.
    if(!viewport.IsEmpty&&session.Resume&&session.AtCapture(media))playback(media,true);
    Reset();
    return;
   }
   if(!read&&released&&!card.Visible&&Ribbon.Now-started>.18)
    card.Present(area,Anchor(first.X),null);
   return;
  }
  if(!enabled||media==null||viewport.IsEmpty||Control.ModifierKeys!=Keys.None){
   strip.Reset();return;
  }
  if(title!=media.title||videoPath!=media.path){
   title=media.title;videoPath=media.path;
   path=Frame.Locate(videoPath??title,out season);
   subtitles=SubtitleText.Load(videoPath);
  }
  var rect=path==null?QuickChoice.GenericZone(viewport):QuickChoice.Zone(viewport,season);
  if(rect.IsEmpty||!Rectangle.Inflate(rect,110,Math.Max(100,viewport.Height/6)).Contains(cursor)){
   strip.Reset();return;
  }
  if(!strip.Visible&&Control.MouseButtons!=MouseButtons.None)return;
  area=viewport;
  strip.Present(rect);
 }
 Point Anchor(int x){
  // Keep the card above both the English and Chinese lines.
  if(map!=null&&map.Text.Screen)return new Point(x,map.Area.Top-2);
  var pic=View.Picture(area,map==null?(season>=6?16/9.0:4/3.0):map.Text.Width/1080.0);
  return new Point(x,pic.Top+(int)(pic.Height*.783));
 }
 bool Current(Sample s){
  return session.Matches(s)&&Math.Abs(s.time-session.At)<(s.kind==PlayerKind.Mpc?.65:.9)&&activeArea(s)==area;
 }
 static readonly System.Threading.SemaphoreSlim readGate=new System.Threading.SemaphoreSlim(1,1);
 static bool ContainsWord(Caption c,Rectangle bounds,Point p){
  if(c==null||c.Words.Count==0)return false;
  var map=new WordMap(c,bounds);
  return QuickChoice.Pick(map,p,p)!=null;
 }
 // Use the actual screen coordinates for every pass, including clipped
 // rows at either side of a monitor and letterboxed local video frames.
 internal static async Task<Caption> ReadPoint(Bitmap image,Rectangle region,Rectangle bounds,Point p){
  int radius=Math.Max(32,bounds.Height/21);
  var row=Rectangle.Intersect(region,new Rectangle(region.X,p.Y-radius,region.Width,2*radius));
  if(row.Height>=28){
   var local=row;local.Offset(-region.X,-region.Y);
   using(var slice=image.Clone(local,image.PixelFormat)){
    var hit=await Frame.ReadScreen(slice,row,p);
    if(ContainsWord(hit,bounds,p))return hit;
   }
  }
  return await Frame.ReadScreen(image,region,p);
 }
 internal static async Task<Caption> FileRow(string movie,double at,Rectangle bounds,Point p){
  using(var frame=Frame.FromFile(movie,at)){
   if(frame==null)return null;
   var pic=View.Picture(bounds,frame.Width/1080.0);
   int height=(int)Math.Round(pic.Height*frame.Height/1080.0);
   var row=new Rectangle(pic.Left,pic.Bottom-height,pic.Width,height);
   if(!row.Contains(p))return null;
   return await Frame.ReadScreen(frame,row,p);
  }
 }
 async void Begin(Point p){
  try{await BeginCore(p);}catch{if(!disposed)Dismiss();}
 }
 async Task BeginCore(Point p){
  var s=latest();
  if(disposed||Active||!allowed||s==null||s.title!=title||Control.ModifierKeys!=Keys.None||
     activeArea(s)!=area||!(path==null?QuickChoice.GenericZone(area):QuickChoice.Zone(area,season)).Contains(p)){
   strip.Reset();return;
  }
  double at=s.Position;
  Bitmap screen=null;Rectangle screenArea=Rectangle.Empty;
  if(path==null){screenArea=QuickChoice.GenericZone(area);screen=Frame.Capture(screenArea);}
  bool pausedByUs=s.playing;
  if(pausedByUs&&!playback(s,false)){if(screen!=null)screen.Dispose();strip.Reset();return;}
  session.Capture(s,at,pausedByUs);started=Ribbon.Now;
  first=p;released=read=false;seenPause=!pausedByUs;
  int id=++generation;string file=path;int layout=season;SubtitleText text=subtitles;string movie=videoPath;bool generic=path==null;
  Rectangle bounds=area;
  Caption cap=null;
  try{
   using(screen){
    await readGate.WaitAsync();
    try{
     if(disposed||id!=generation)return;
     cap=await Task.Run(async delegate{
      Caption result=null;
      if(generic){
       if(screen!=null)try{result=await ReadPoint(screen,screenArea,bounds,p);}catch{}
       if(!ContainsWord(result,bounds,p)&&!string.IsNullOrEmpty(movie))
        try{result=await FileRow(movie,at,bounds,p)??result;}catch{}
      }else using(var image=Frame.FromFile(file,at)){
       if(image!=null)result=await Frame.Read(image,layout);
      }
      if(result!=null&&result.Words.Count>0&&text==null&&generic&&!string.IsNullOrEmpty(movie)){
       try{text=SubtitleText.LoadEmbedded(movie,at);}catch{}
      }
      return result;
     });
    }finally{readGate.Release();}
   }
  }catch{}
  if(disposed||id!=generation)return;
  if(!Current(latest())){Reset();return;}
  if(cap!=null&&text!=null){
   try{text.Apply(cap,at);}catch{}
  }
  read=true;
  if(cap!=null&&cap.Words.Count>0)map=new WordMap(cap,area);
  if(released)Finish();
 }
 void End(Point p){
  if(!Active||released)return;
  released=true;last=p;
  if(read)Finish();
 }
 void Finish(){
  try{
   strip.Reset();
   int[] range=map==null?null:QuickChoice.Pick(map,first,last);
   if(range==null){Dismiss();return;}
   Pick(range[0],range[1]);
  }catch{Dismiss();}
 }
 void Pick(int start,int count){
  if(!Active||!Current(latest())){Reset();return;}
  string selected=map.Text.SelectionText(start,count);if(string.IsNullOrEmpty(selected)){Dismiss();return;}
  choice=new QuickChoice{Text=map.Text,Start=start,Count=count,Selected=selected,Joined=map.Text.SelectionJoined(start,count),At=session.At,Resume=session.Resume};
  if(choice.Phrase.IndexOf(' ')>=0){Expand();return;}
  if(band==null){
   band=new SubtitlePick(map,Pick);
   band.Show();
   band.RaiseTop();
   if(!band.Render()){band.Dispose();band=null;}
  }
  if(band!=null)band.Mark(start,count);
  int i=map.Text.Words.FindIndex(w=>w.Start==start);
  int x=i<0?first.X:map.Area.Left+(int)(map.Boxes[i].Left+map.Boxes[i].Width/2);
  card.Present(area,Anchor(x),choice.Phrase);
 }
 void Expand(){
  if(Active&&Current(latest()))expand();else Reset();
 }
 public QuickChoice Take(Sample s){
  if(!Active)return null;
  var result=session.AtCapture(s)?choice??new QuickChoice{At=session.At,Resume=session.Resume}:null;
  Reset();return result;
 }
 public void Dismiss(){FinishSession(false);}
 void Continue(){FinishSession(true);}
 void FinishSession(bool explicitPlay){
  if(!Active)return;
  var s=latest();
  bool play=(session.Resume||explicitPlay)&&Current(s);
  Reset();
  if(play)playback(s,true);
 }
 void Reset(){
  generation++;session.Reset();strip.Reset();card.Hide();map=null;choice=null;
  if(band!=null){var old=band;band=null;old.Dispose();}
 }
 public void Dispose(){
  if(disposed)return;
  disposed=true;Reset();strip.Dispose();card.Dispose();
 }
}
