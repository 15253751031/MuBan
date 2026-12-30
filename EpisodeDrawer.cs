using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class EpisodeDrawer:PassiveWindow {
 public Action<Episode,int> Chosen;
 public Action Dismiss;
 public readonly EpisodeHistory History;
 public bool ResumeEnabled=true;
 List<Episode> entries=new List<Episode>();
 int first,current,hover=-1,pressed=-1,capacity;
 float scale;
 string folder="",message="";
 const int CloseId=-2,Prev=-3,Next=-4,ResumeId=-5,Locate=-6;
 int X(int x){return (int)Math.Round(x*scale);}
 Rectangle R(int x,int y,int w,int h){return Rectangle.FromLTRB(X(x),X(y),X(x+w),X(y+h));}
 int BottomRow{get{return 100+capacity/5*48;}}
 const int W=374;
 Rectangle Tile(int i){return R(19+(i%5)*69,94+(i/5)*48,60,39);}
 Rectangle Button(int id){
  if(id==CloseId)return R(315,12,42,36);
  if(id==Prev)return R(19,BottomRow,50,31);
  if(id==Next)return R(76,BottomRow,50,31);
  if(id==Locate)return R(258,BottomRow,97,31);
  if(id==ResumeId)return R(219,BottomRow+111,136,32);
  return Rectangle.Empty;
 }
 public EpisodeDrawer(EpisodeHistory history){
  History=history;DoubleBuffered=true;BackColor=Theme.BG;Text=Ui.T("幕伴 · 选集","MuBan · Episodes");
  SetStyle(ControlStyles.ResizeRedraw,true);
 }
 public void Populate(Rectangle area,string file,List<Episode> files,string info){
  entries=files??new List<Episode>();current=entries.FindIndex(e=>VideoLinks.Same(e.PathName,file));
  folder=string.IsNullOrEmpty(file)?Ui.T("本地视频","Local videos"):Path.GetFileName(Path.GetDirectoryName(file));
  message=info;hover=pressed=-1;
  scale=(float)Math.Min(1.45,Math.Min((area.Width-18)/374d,(area.Height-22)/380d));
  scale=Math.Max(.65f,Math.Min(scale,Math.Max(1.0f,Screen.FromRectangle(area).Bounds.Height/1000f)));
  int rows=Math.Max(1,Math.Min(7,Math.Min((entries.Count+4)/5,(int)((area.Height/scale-270)/48))));
  if(entries.Count==0)rows=2;
  capacity=rows*5;first=Math.Max(0,current)/capacity*capacity;
  int height=X(BottomRow+160);
  Bounds=new Rectangle(area.Right-X(W)-X(9),area.Top+(area.Height-height)/2,X(W),height);
  using(var path=new GraphicsPath()){
   int a=X(26);path.AddArc(0,0,a,a,180,90);path.AddArc(Width-a,0,a,a,270,90);
   path.AddArc(Width-a,Height-a,a,a,0,90);path.AddArc(0,Height-a,a,a,90,90);path.CloseFigure();
   var prior=Region;Region=new Region(path);if(prior!=null)prior.Dispose();
  }
  Invalidate();
 }
 int Hit(Point p){
  if(Button(CloseId).Contains(p))return CloseId;
  if(entries.Count==0)return -1;
  if(Button(Prev).Contains(p)&&first>0)return Prev;
  if(Button(Next).Contains(p)&&first+capacity<entries.Count)return Next;
  if(Button(Locate).Contains(p)&&current>=0)return Locate;
  if(Button(ResumeId).Contains(p))return ResumeId;
  for(int i=0;i<capacity&&first+i<entries.Count;i++)if(Tile(i).Contains(p))return first+i;
  return -1;
 }
 protected override void OnMouseMove(MouseEventArgs e){
  int hit=Hit(e.Location);if(hover==hit)return;hover=hit;
  Cursor=hit==-1?Cursors.Default:Cursors.Hand;Invalidate();
 }
 protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();base.OnMouseLeave(e);}
 protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left)pressed=Hit(e.Location);}
 protected override void OnMouseUp(MouseEventArgs e){
  int hit=Hit(e.Location);if(e.Button!=MouseButtons.Left||hit!=pressed)return;
  pressed=-1;
  if(hit==CloseId||hit==current&&current>=0){Dismiss();return;}
  if(hit==ResumeId)ResumeEnabled=!ResumeEnabled;
  else if(hit==Locate)first=current/capacity*capacity;
  else if(hit==Next||hit==Prev){first+=hit==Next?capacity:-capacity;hover=-1;}
  else if(hit>=0){
   var target=entries[hit];
   Chosen(target,ResumeEnabled?EpisodeHistory.Resume(History.Get(target.PathName)):0);
   return;
  }
  Invalidate();
 }
 void Fill(Graphics g,Rectangle r,Color bg,int rad){
  using(var brush=new SolidBrush(bg))Theme.PaintRound(g,brush,r,X(rad));
 }
 void LabelAt(Graphics g,string value,Rectangle r,Color c,int size,bool bold=false,bool middle=false,bool wrap=false){
  var flags=TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis;
  flags|=wrap?TextFormatFlags.WordBreak:TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter;
  if(middle)flags|=TextFormatFlags.HorizontalCenter;
  using(var f=Theme.F(X(size),bold))TextRenderer.DrawText(g,value??"",f,r,c,flags);
 }
 void Cmd(Graphics g,int id,string caption,bool enabled=true,bool on=false){
  var r=Button(id);
  Fill(g,r,enabled&&hover==id?Color.FromArgb(52,74,94):Theme.Paper,8);
  LabelAt(g,caption,r,!enabled?Color.FromArgb(90,110,131):on?Theme.Mint:Theme.Main,id==CloseId?21:13,true,true);
 }
 static string Time(int seconds){
  return (seconds/60).ToString("00")+":"+(seconds%60).ToString("00");
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Theme.BG);
  LabelAt(g,Ui.T("选集","Episodes"),R(19,11,125,37),Theme.Main,22,true);
  LabelAt(g,entries.Count==0?"":entries.Count+Ui.T(" 个视频"," videos"),R(149,14,145,34),Theme.Sub,13);
  Cmd(g,CloseId,"×");
  LabelAt(g,folder,R(20,50,335,27),Theme.Sub,14);
  if(entries.Count==0){LabelAt(g,message,R(20,105,335,140),Theme.Main,15,false,false,true);return;}
  for(int i=0;i<capacity&&first+i<entries.Count;i++){
   int n=first+i;var item=entries[n];var r=Tile(i);
   bool active=n==current;
   Fill(g,r,active?Theme.Mint:n==hover?Color.FromArgb(56,82,102):Theme.Paper,8);
   LabelAt(g,item.Number,r,active?Theme.BG:Theme.Main,item.Number.Length>4?12:15,true,true);
   var mark=History.Get(item.PathName);
   if(mark!=null){
    var line=new Rectangle(r.X+X(8),r.Bottom-X(5),r.Width-X(16),X(2));
    Fill(g,line,active?Color.FromArgb(67,186,159):Color.FromArgb(60,81,101),1);
    line.Width=EpisodeHistory.Finished(mark)?line.Width:Math.Max(1,(int)(line.Width*(double)mark.second/mark.length));
    Fill(g,line,active?Theme.BG:Theme.Mint,1);
   }
  }
  int y=BottomRow;
  Cmd(g,Prev,"‹",first>0);Cmd(g,Next,"›",first+capacity<entries.Count);
  LabelAt(g,(first/capacity+1)+" / "+((entries.Count+capacity-1)/capacity),R(127,y,129,31),Theme.Sub,13,false,true);
  Cmd(g,Locate,Ui.T("定位当前集","Find current"),current>=0);
  int focus=hover>=0?hover:current;
  string note=Ui.T("选择视频","Pick video");
  if(focus>=0){
   var item=entries[focus];var mark=History.Get(item.PathName);
   LabelAt(g,item.Name,R(20,y+45,334,57),Theme.Main,14,true,false,true);
   note=focus==current?Ui.T("正在播放","Now playing"):EpisodeHistory.Finished(mark)?Ui.T("已看完 · 从头播放","Finished · Replay"):
    ResumeEnabled&&EpisodeHistory.Resume(mark)>0?Ui.T("从 ","Resume at ")+Time(mark.second)+Ui.T(" 继续",""):Ui.T("从头播放","Play from start");
   if(focus==current&&mark!=null)note+="  "+Time(mark.second);
  }
  LabelAt(g,History.Writable?note:Ui.T("进度无法保存","Progress not saved"),R(20,y+111,194,32),Theme.Mint,13,true);
  Cmd(g,ResumeId,ResumeEnabled?Ui.T("自动续播  开","Resume on"):Ui.T("自动续播  关","Resume off"),true,ResumeEnabled);
 }
}

sealed class EpisodePicker:IDisposable {
 readonly EpisodeHistory history;
 public bool Opening{get{return loading||expected!=null;}}
 public Action<string> FileOpened;
 readonly EpisodeDrawer panel;
 readonly Action<string> notify;
 readonly Func<Sample> latest;
 readonly Playback clock;
 public bool Visible{get{return !disposed&&panel.Visible;}}
 public bool FromMain{get;private set;}
 bool disposed,loading,edgeOpen,visited,latched;
 double entered=-1,away=-1,nextRaise,cooldown,deadline;
 int request;
 Sample origin;
 Rectangle area;
 string expected;
 int seek;
 PlayerKind? kind;
 bool direct;
 int targetPid;
 double accepted;
 public EpisodePicker(Playback source,Func<Sample> media,Action<string> status,EpisodeHistory progress=null){
  history=progress??new EpisodeHistory();
  clock=source;latest=media;notify=status;
  panel=new EpisodeDrawer(history);
  panel.Dismiss=Close;panel.Chosen=Choose;
 }
 public void Close(){
  request++;entered=away=-1;cooldown=Ribbon.Now+.65;origin=null;
  if(panel.Visible)panel.Hide();
 }
 public async void Open(Sample s,Rectangle bounds,bool manual,bool edge){
  if(disposed||loading||expected!=null)return;
  if(Visible){Close();return;}
  if(s==null){notify(Ui.T("请先用播放器打开本地视频。","Open a local video in your player first."));return;}
  if(bounds.Height<340||bounds.Width<410)bounds=Screen.FromHandle(s.hwnd).WorkingArea;
  int id=++request;area=bounds;origin=s;FromMain=manual;edgeOpen=edge;visited=false;
  try{
   bool valid=!string.IsNullOrEmpty(s.path)&&VideoPath.IsVideo(s.path);
   panel.Populate(area,valid?s.path:null,null,valid?Ui.T("正在读取同目录视频…","Loading videos in this folder…"):Ui.T("还没识别视频路径。请到幕伴点「关联本地视频」，指定正在看的文件。","Video path unavailable. Use Link video in MuBan to select the current file."));
   panel.Show();panel.RaiseTop();
   if(!valid)return;
   var files=await Task.Run(()=>Episode.Scan(s.path));
   if(disposed||id!=request)return;
   panel.Populate(area,s.path,files,Ui.T("此目录没有可播放的视频。","No playable videos in this folder."));
  }catch{
   if(!disposed&&request==id){Close();notify(Ui.T("目录不可读，请检查文件位置和访问权限。","Cannot read folder. Check the path and access rights."));}
  }
 }
 void Choose(Episode e,int second){
  if(disposed||loading||origin==null)return;
  var s=latest();
  if(s==null||s.Key!=origin.Key||s.pid!=origin.pid){Close();return;}
  Launch(s,e.PathName,second,false);
 }
 public async void Launch(Sample s,string file,int second,bool picked){
  if(disposed||Opening)return;
  Close();loading=true;history.Save();
  try{
   bool ok=await Task.Run(()=>s==null?VideoLaunch.OpenDefault(file,second):EpisodePlayer.Open(s,file,second,picked));
   if(disposed)return;
   if(!ok){notify(Ui.T("未能打开视频，请检查文件和播放器。","Cannot open video. Check file and player."));return;}
   targetPid=s==null?0:s.pid;accepted=Ribbon.Now;
   direct=picked;expected=file;kind=s==null?(PlayerKind?)null:s.kind;deadline=Ribbon.Now+12;seek=second;
   if(picked&&FileOpened!=null)FileOpened(file);
   notify(Ui.T("正在打开  ·  ","Opening  ·  ")+Path.GetFileNameWithoutExtension(file));
  }catch{if(!disposed)notify(Ui.T("打开失败，请检查默认播放器和文件位置。","Check the file and default player."));}
  finally{loading=false;}
 }
 void Confirm(Sample s,double now){
  if(expected==null)return;
  if(now>deadline){expected=null;notify(Ui.T("未确认视频，请检查播放器或关联本地视频。","Video not detected. Try Link video."));return;}
  if(s==null||kind.HasValue&&s.kind!=kind.Value)return;
  string name=s.title??"";
  if(s.kind==PlayerKind.Mpc)name=name.Split(new[]{" - MPC-BE"},StringSplitOptions.None)[0];
  bool same=VideoLinks.Same(expected,s.path);
  bool matchesName=string.Equals(Path.GetFileName(expected),name,StringComparison.OrdinalIgnoreCase)||
    string.Equals(Path.GetFileNameWithoutExtension(expected),name,StringComparison.OrdinalIgnoreCase);
  // MPC may keep the original command-line path after a directory change
  // when both episodes have the same basename. Wait for the new timeline.
  bool staleMpc=direct&&s.kind==PlayerKind.Mpc&&s.pid==targetPid&&s.when>accepted+.7&&
    Math.Abs(s.time-seek)<4&&string.Equals(Path.GetFileName(s.path),Path.GetFileName(expected),StringComparison.OrdinalIgnoreCase);
  if(!same&&matchesName&&(string.IsNullOrEmpty(s.path)||staleMpc)){
   clock.Bind(s,expected);return;
  }
  if(!same)return;
  expected=null;cooldown=now+.75;
  if(s.kind!=PlayerKind.Mpc&&(!direct||seek>0)&&seek<s.duration-2&&Math.Abs(s.Position-seek)>3){
   if(!PlayerControl.Seek(s,seek)){notify(Ui.T("已切集，播放器不支持恢复进度。","Switched. Player cannot resume."));return;}
  }
  notify((direct?Ui.T("已打开  ·  ","Opened  ·  "):Ui.T("已切集  ·  ","Switched  ·  "))+Path.GetFileNameWithoutExtension(s.path));
 }
 public void Tick(Sample s,Rectangle viewport,bool full,bool mainFocus,bool free,Point cursor){
  double now=Ribbon.Now;
  Confirm(s,now);
  if(!loading&&expected==null)history.Observe(s,now);
  if(Visible){
   if(!free||s==null||s.Key!=origin.Key||s.pid!=origin.pid||viewport.IsEmpty&&!(FromMain&&mainFocus)){
    Close();return;
   }
   if(now>=nextRaise){panel.RaiseTop();nextRaise=now+.35;}
   if(panel.Bounds.Contains(cursor)){away=-1;visited=true;}
   else if(!FromMain){
    if(away<0)away=now;
    if((edgeOpen||visited)&&now-away>(visited?.85:2.5)||Control.MouseButtons!=MouseButtons.None)Close();
   }
   return;
  }
  var monitor=full&&s!=null?Screen.FromRectangle(viewport).Bounds:Rectangle.Empty;
  if(!full||cursor.X<monitor.Right-15||cursor.X>=monitor.Right)latched=false;
  if(latched||!free||s==null||!full||viewport.IsEmpty||loading||expected!=null||now<cooldown||
    Control.MouseButtons!=MouseButtons.None||Control.ModifierKeys!=Keys.None||
    cursor.X<monitor.Right-9||cursor.X>=monitor.Right||cursor.Y<monitor.Top+monitor.Height*.20||cursor.Y>monitor.Top+monitor.Height*.72){
   entered=-1;return;
  }
  if(entered<0)entered=now;
  if(now-entered>.32){latched=true;Open(s,monitor,false,true);}
 }
 public void Dispose(){disposed=true;Close();panel.Dispose();history.Save();}
}
