using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading;
using System.Linq;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
[assembly: System.Reflection.AssemblyTitle("幕伴 MuBan")]
[assembly: System.Reflection.AssemblyProduct("MuBan")]
[assembly: System.Reflection.AssemblyDescription("本地视频弹幕与英语取词助手 / Danmaku and English subtitle lookup")]
[assembly: System.Reflection.AssemblyVersion("3.6.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("3.6.0.0")]
static class Theme {
 public static Color BG=Color.FromArgb(15,21,32),Paper=Color.FromArgb(26,36,52),Main=Color.FromArgb(237,243,250),Sub=Color.FromArgb(167,186,208),Mint=Color.FromArgb(93,227,194);
 public static Font F(float px,bool bold){return new Font("Microsoft YaHei UI",px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
 public static void PaintRound(Graphics g,Brush brush,RectangleF r,float radius){
  if(r.Width<=0||r.Height<=0)return;float d=Math.Min(Math.Min(r.Width,r.Height),radius*2);
  using(var path=new GraphicsPath()){path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);path.CloseFigure();g.FillPath(brush,path);}
 }
}
class Slider:Control{
 public int low,high,step,number;public string title,unit;public Action<int> changed;public int idx;
 public Slider(int i,string s,string u,int st){
  idx=i;low=Options.Min[i];high=Options.Max[i];step=st;title=s;unit=u;
  SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.ResizeRedraw|ControlStyles.UserPaint|ControlStyles.Selectable,true);TabStop=true;
  BackColor=Theme.Paper;ForeColor=Theme.Main;Cursor=Cursors.Hand;AccessibleName=title;AccessibleRole=AccessibleRole.Slider;
 }
 public void Set(int v,bool send){
  number=Math.Max(low,Math.Min(high,v));Invalidate();if(send&&changed!=null)changed(number);
 }
 protected override bool IsInputKey(Keys key){return key==Keys.Home||key==Keys.End||key==Keys.Left||key==Keys.Right||base.IsInputKey(key);}
 protected override void OnKeyDown(KeyEventArgs e){
  if(e.KeyCode==Keys.Home||e.KeyCode==Keys.End){Set(e.KeyCode==Keys.Home?low:high,true);e.Handled=true;}
  if(e.KeyCode==Keys.Right||e.KeyCode==Keys.Left){Set(number+step*(e.KeyCode==Keys.Right?1:-1),true);e.Handled=true;}base.OnKeyDown(e);
 }
 protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){Focus();Capture=true;Adjust(e.X);}base.OnMouseDown(e);}
 protected override void OnMouseMove(MouseEventArgs e){if(Capture&&e.Button==MouseButtons.Left)Adjust(e.X);base.OnMouseMove(e);}
 protected override void OnMouseUp(MouseEventArgs e){Capture=false;base.OnMouseUp(e);}
 protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
 protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
 void Adjust(int x){float off=Height*.16f;Set(low+step*(int)Math.Round((x-off)/(Width-2*off)*(high-low)/step),true);}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  string val=(idx==2?(number/10d).ToString("0.0"):number.ToString())+unit;
  var area=new Rectangle(0,0,Width,Height/2);
  var f=TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine;
  TextRenderer.DrawText(g,title,Font,area,ForeColor,f);TextRenderer.DrawText(g,val,Font,area,Theme.Mint,f|TextFormatFlags.Right);
  float l=Height*.16f,y=Height*.751f,end=l+(Width-2*l)*(number-low)/(high-low);
  using(var dark=new SolidBrush(Color.FromArgb(64,82,99)))using(var on=new SolidBrush(Theme.Mint)){
   Theme.PaintRound(g,dark,new RectangleF(l,y-2,Width-2*l,4),2);Theme.PaintRound(g,on,new RectangleF(l,y-2,end-l,4),2);
   float d=Height*.24f;g.FillEllipse(on,end-d/2,y-d/2,d,d);
   if(Focused)g.DrawEllipse(Pens.White,end-d/2-2,y-d/2-2,d+4,d+4);
  }
 }
}
class Chip:Button {
 public bool on=false;
 public Chip(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;TabStop=true;Cursor=Cursors.Hand;SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint,true);}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent.BackColor);
  bool hover=Enabled&&ClientRectangle.Contains(PointToClient(Cursor.Position));
  var bg=!Enabled?Color.FromArgb(32,43,59):on?(hover?Color.FromArgb(149,245,217):Theme.Mint):(hover?Color.FromArgb(53,74,93):Color.FromArgb(40,54,71));
  using(var b=new SolidBrush(bg))Theme.PaintRound(g,b,new RectangleF(0,0,Width-1,Height-1),Height*.24f);
  TextRenderer.DrawText(g,Text,Font,ClientRectangle,!Enabled?Color.FromArgb(126,143,161):on?Color.FromArgb(13,42,42):Theme.Main,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
  if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(4,4,Width-8,Height-8));
 }
 protected override void OnTextChanged(EventArgs e){base.OnTextChanged(e);AccessibleName=Text;}
 protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
 public void Mark(bool value){on=value;Invalidate();}
}
partial class Settings:Form {
 [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
 const int StudyKey=19712,CloseStudyKey=19713,EpisodeKey=19714;
 bool episodeBound;
 EpisodePicker episodes;
 Chip episodeButton;
 bool Choosing{get{return episodes!=null&&episodes.Visible;}}
 bool closeBound,closeWanted;
 bool registered,activeAttempt;
 Chip studyButton,quickButton,arrowSpeedButton,autoButton,bindButton,pickButton;
 readonly ToolTip tips=new ToolTip{AutoPopDelay=9000};
 bool quickFailed;
 void Hint(Control c,string text){tips.SetToolTip(c,text);c.AccessibleDescription=text;}
 void ResetAppearance(){
  opt.Apply(new Options().Values());
  Changed();
 }
 void Availability(Sample media){
  pickButton.Enabled=bindButton.Enabled=media!=null&&!failed;
  autoButton.Enabled=media!=null&&!failed&&(track.Temporary||track.Links.Find(media.path)!=null);
 }
 QuickLookup quick;
 StudyWindow study;
 readonly StudySession session=new StudySession();
 Options opt=new Options(); Label status,details,hz,offset;Chip power,colour;
 Slider[] sliders=new Slider[5];Panel preview;
 System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
 Playback clock;ArrowHold arrows;LayerWindow overlay;Ribbon layer,sample;
 List<Item> demo=new List<Item>();readonly CommentTrack track=new CommentTrack(new VideoLinks());
 Label linked;string notice;double noticeUntil;
 Sample current; Rectangle placement; IntPtr videoWindow,mainVideo;bool enabled{get{return opt.show;}set{opt.show=value;}}
 bool rebuild=true,dirty=false,failed=false;
 double mark=0,lastLabel=-1,demoTime=0;
 float unit;int X(int n){return (int)Math.Round(unit*n);}
 Rectangle R(int x,int y,int w,int h){return new Rectangle(X(x),X(y),X(w),X(h));}
 Label L(Control box,int x,int y,int width,int height,UiText text,int px,Color color,bool big=false){
  var l=new Label{TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,UseMnemonic=false,Font=Theme.F(X(px),big),ForeColor=color,Bounds=R(x,y,width,height)};
  Bind(l,text);box.Controls.Add(l);return l;
 }
 Chip B(Control box,int x,int y,int width,int height,UiText name,Action fn){
  var b=new Chip{Bounds=R(x,y,width,height),Font=Theme.F(X(13),true)};Bind(b,name);
  b.Click+=(s,e)=>fn();box.Controls.Add(b);return b;
 }
 Panel Card(int x,int y,int width,int height,Color bg){
  var p=new Panel{BackColor=bg,Bounds=R(x,y,width,height)};Controls.Add(p);return p;
 }
 void Changed(){
  dirty=true;mark=Ribbon.Now;RefreshValues();
 }
 void RefreshValues(){
  var vals=opt.Values();for(int i=0;i<5;i++)sliders[i].Set(vals[i],false);
  power.Mark(enabled);power.Text=enabled?Ui.T("弹幕已开启","Danmaku on"):Ui.T("弹幕已关闭","Danmaku off");
  colour.Mark(opt.colors);colour.Text=opt.colors?Ui.T("彩色弹幕","Color"):Ui.T("白色弹幕","White");
  quickButton.Mark(opt.quick&&!quickFailed);quickButton.Text=quickFailed?Ui.T("点词不可用","Unavailable"):opt.quick?Ui.T("点词已开启","Click mode on"):Ui.T("点词已关闭","Click mode off");
  offset.Text=(opt.delay/10.0).ToString("+0.0;-0.0;0.0")+Ui.T(" 秒"," s");
  arrowSpeedButton.Text=Ui.T("长按快进  ","Hold →  ")+(opt.speed/100.0).ToString("0.##",CultureInfo.InvariantCulture)+"×";
 }
 public Settings(float testScale=0){
  Bind(this,new UiText("幕伴 MuBan 3.6","MuBan 3.6"));Name="MuBan";BackColor=Theme.BG;ForeColor=Theme.Main;AutoScaleMode=AutoScaleMode.None;
  var work=Screen.FromPoint(Cursor.Position).WorkingArea;
  unit=(float)Math.Min(1.35,Math.Min((work.Height-62)/562.0,(work.Width-28)/760.0));
  if(testScale>0)unit=testScale;
  FormBorderStyle=FormBorderStyle.Sizable;MaximizeBox=true;StartPosition=FormStartPosition.Manual;
  ClientSize=new Size(X(760),X(562));
  Location=new Point(work.Left+(work.Width-Width)/2,work.Top+(work.Height-Height)/2);
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);if(testScale<=0)opt.Load();
  var logo=new PictureBox{Bounds=R(18,13,34,34),SizeMode=PictureBoxSizeMode.Zoom,Image=Icon.ToBitmap()};Controls.Add(logo);
  L(this,61,8,148,42,new UiText("幕伴 MuBan","MuBan"),21,Theme.Main,true);
  L(this,211,12,42,37,"v3.6",12,Theme.Sub,true);
  B(this,260,13,117,33,new UiText("English","简体中文"),()=>SwitchLanguage(Ui.Preference)).Name="language";
  hz=L(this,384,11,124,38,new UiText("桌面合成","Display"),12,Theme.Mint,true);hz.TextAlign=ContentAlignment.MiddleRight;
  episodeButton=B(this,522,13,126,33,new UiText("选集  Alt + E","Episodes  Alt+E"),()=>ToggleEpisodes(true));
  BindHint(episodeButton,new UiText("全屏时将鼠标停在屏幕右侧边缘，或在播放窗口按 Alt + E。","Hover at the right edge in fullscreen or press Alt + E in the player."));
  B(this,658,13,84,33,new UiText("使用帮助","Help"),ShowHelpPanel);
  var card=Card(18,60,724,70,Theme.Paper);
  status=L(card,17,6,284,29,new UiText("打开本地视频","Open a local video"),15,Theme.Main,true);
  if(testScale>0){
   var test=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
   resumeHistory=new EpisodeHistory(test);recent=new RecentVideos(null,test);
  }else{resumeHistory=new EpisodeHistory();recent=new RecentVideos(resumeHistory);}
  details=L(card,17,35,284,25,new UiText("点击打开视频或按 Ctrl + O","Click Open video or press Ctrl + O"),13,Theme.Sub);
  BuildFileActions(card);
  power=B(card,599,16,108,38,new UiText("弹幕已开启","Danmaku on"),()=>{enabled=!enabled;preview.Invalidate();Changed();rebuild=true;});
  BindHint(power,new UiText("仅控制视频弹幕，不影响字幕点词。","Show or hide danmaku. Subtitle lookup stays available."));
  var left=Card(18,144,388,400,Theme.Paper);
  L(left,17,9,185,34,new UiText("弹幕外观","Danmaku style"),16,Theme.Main,true);
  BindHint(B(left,279,10,92,30,new UiText("恢复默认","Reset"),ResetAppearance),new UiText("恢复外观、颜色和偏移，保留点词开关、快进倍率与视频配对。","Reset appearance, color and timing. Keep lookup, speed and file pairs."));
  preview=new Panel{Bounds=R(17,51,354,55),BackColor=Color.FromArgb(16,28,43)};left.Controls.Add(preview);
  preview.Paint+=(o,e)=>{
   if(sample!=null&&enabled)return;
   using(var f=Theme.F(X(13),true)){
    var flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine;
    TextRenderer.DrawText(e.Graphics,enabled?Ui.T("滚动效果预览","Scrolling preview"):failed?Ui.T("预览不可用","Preview unavailable"):Ui.T("已关闭弹幕预览","Danmaku off"),f,preview.ClientRectangle,Theme.Sub,flags);
   }
  };
  BindHint(preview,new UiText("滚动效果预览。实际密度和显示范围请在视频中查看。","Check density and screen coverage in the video."));
  Action labelSliders=()=>{
   string[] names={Ui.T("不透明度","Opacity"),Ui.T("顶部显示范围","Screen coverage from top"),Ui.T("滚动一屏用时","Time to cross screen"),Ui.T("文字大小","Text size"),Ui.T("弹幕密度","Density")};
  string[] units={"%","%",Ui.T(" 秒"," s"),"%","%"};
   for(int k=0;k<sliders.Length;k++){
    sliders[k].AccessibleName=sliders[k].title=names[k];sliders[k].unit=units[k];
   }
  };
  for(int i=0;i<5;i++){
   int k=i;var slider=new Slider(k,"","",5){Bounds=R(18,115+46*k,352,42),Font=Theme.F(X(13),false)};
   slider.changed=v=>{var a=opt.Values();a[k]=v;opt.Apply(a);Changed();};sliders[k]=slider;left.Controls.Add(slider);
  }
  labelSliders();LanguageChanged+=labelSliders;
  BindHint(sliders[2],new UiText("用时越长，弹幕滚动越慢。","Increase the time for slower scrolling."));
  L(left,17,349,80,35,new UiText("时间偏移","Offset"),13,Theme.Main);
  BindHint(B(left,97,350,35,32,"−",()=>{opt.delay=Math.Max(-300,opt.delay-5);Changed();}),new UiText("让弹幕提前 0.5 秒","Show comments 0.5 seconds earlier"));
  offset=L(left,135,349,80,34,new UiText("0 秒","0 s"),13,Theme.Mint,true);offset.TextAlign=ContentAlignment.MiddleCenter;
  BindHint(B(left,218,350,35,32,"＋",()=>{opt.delay=Math.Min(300,opt.delay+5);Changed();}),new UiText("让弹幕延后 0.5 秒","Show comments 0.5 seconds later"));
  colour=B(left,271,350,100,32,new UiText("彩色弹幕","Color"),()=>{opt.colors=!opt.colors;Changed();});
  var links=Card(420,144,322,207,Theme.Paper);
  L(links,17,9,205,34,new UiText("弹幕来源","Danmaku files"),16,Theme.Main,true);
  linked=L(links,17,43,288,25,new UiText("同名弹幕自动加载，也可拖入两个文件。","Match by name or drop both files here."),12,Theme.Sub);
  B(links,17,78,288,38,new UiText("视频与弹幕配对","Pair video and danmaku"),()=>PairFiles(null)).Mark(true);
  pickButton=B(links,17,126,138,34,new UiText("选用弹幕","Load file"),PickFile);
  autoButton=B(links,167,126,138,34,new UiText("恢复自动匹配","Auto-match"),RestoreAutomatic);
  bindButton=B(links,17,168,138,29,new UiText("关联本地视频","Link video"),BindVideo);
  arrowSpeedButton=B(links,167,168,138,29,new UiText("长按快进  2×","Hold →  2×"),EditArrowSpeed);
  BindHint(pickButton,new UiText("给当前播放的视频选择一份 XML、ASS 或 SSA 弹幕。","Load an XML, ASS or SSA file for this video."));
  BindHint(autoButton,new UiText("解除当前视频的手动配对，重新查找同名弹幕。","Remove the manual pair and match by filename again."));
  BindHint(bindButton,new UiText("未获取到当前视频路径时，手动指定正在播放的文件。","If the path is missing, select the file currently playing."));
  BindHint(arrowSpeedButton,new UiText("设置长按右方向键的播放倍率。","Set the playback speed for holding the right arrow."));
  var studyCard=Card(420,365,322,179,Theme.Paper);
  L(studyCard,17,9,152,34,new UiText("英语取词","Word lookup"),16,Theme.Main,true);
  quickButton=B(studyCard,192,11,113,31,new UiText("字幕点词","Click to look up"),()=>{opt.quick=!opt.quick;Changed();});
  L(studyCard,17,51,291,24,new UiText("点击英文字幕查词，拖选可查看短语。","Click a subtitle word or drag over a phrase."),13,Theme.Sub);
  L(studyCard,17,76,291,24,new UiText("空格继续播放，Esc 关闭取词窗口。","Space resumes playback. Esc closes lookup."),13,Theme.Sub);
  studyButton=B(studyCard,17,121,138,38,new UiText("取词  Alt + Q","Lookup  Alt+Q"),()=>StartStudy(false));
  B(studyCard,167,121,138,38,new UiText("DeepSeek 设置","DeepSeek setup"),()=>{using(var dlg=new ApiSettings(Bounds))dlg.ShowDialog(this);});
  Availability(null);
  AllowDrop=true;
  DragEnter+=(sender,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
  DragDrop+=(sender,e)=>{var files=e.Data.GetData(DataFormats.FileDrop) as string[];if(files!=null){if(files.Length==1&&VideoPath.IsVideo(files[0]))PlayFile(files[0]);else PairFiles(files);}};
  BuildDemo();LanguageChanged+=BuildDemo;
  EnableSizing(work,testScale<=0);
  RefreshValues();timer.Interval=38;timer.Tick+=(s,e)=>Tick();
 }
 // Fit from the original coordinates, never from the previous resize,
 // so repeated drags and maximize/restore cannot accumulate rounding error.
 sealed class Slot {
  public Control control;public Rectangle bounds;public float font;public bool bold;
 }
 readonly List<Slot> slots=new List<Slot>();
 readonly string windowFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MPCBE-Danmaku","window-size.txt");
 Size initial,normal;
 bool sizing,rememberWindow,layoutPreview;
 double previewDue;
 void Collect(Control parent){
  foreach(Control c in parent.Controls){
   slots.Add(new Slot{control=c,bounds=c.Bounds,font=c is Panel||c is PictureBox?0:c.Font.Size,bold=c.Font.Bold});
   Collect(c);
  }
 }
 void EnableSizing(Rectangle work,bool remember){
  rememberWindow=remember;
  initial=normal=ClientSize;Collect(this);
  MinimumSize=SizeFromClientSize(new Size(Math.Min(660,initial.Width),Math.Min(490,initial.Height)));
  ClientSizeChanged+=(sender,args)=>FitPanel();
  if(!remember)return;
  try{
   if(File.Exists(windowFile)){
    var values=File.ReadAllText(windowFile).Split(',');
    int w,h;
    if(values.Length==2&&int.TryParse(values[0],out w)&&int.TryParse(values[1],out h)&&w>=500&&h>=360)
     ClientSize=new Size(Math.Min(w,work.Width-24),Math.Min(h,work.Height-64));
   }
  }catch(IOException){}catch(UnauthorizedAccessException){}
  Location=new Point(work.Left+(work.Width-Width)/2,work.Top+(work.Height-Height)/2);
  ResizeEnd+=(sender,args)=>SaveWindow();
 }
 void SaveWindow(){
  if(!rememberWindow||normal.IsEmpty)return;
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(windowFile));
   File.WriteAllText(windowFile,normal.Width+","+normal.Height);
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 void FitPanel(){
  if(sizing||IsDisposed||Disposing||WindowState==FormWindowState.Minimized||ClientSize.Width<300||ClientSize.Height<260)return;
  sizing=true;SuspendLayout();
  try{
   if(WindowState==FormWindowState.Normal)normal=ClientSize;
   double sx=(double)ClientSize.Width/initial.Width,sy=(double)ClientSize.Height/initial.Height;
   double zoom=Math.Min(2.0/unit,Math.Min(sx,sy));
   foreach(var slot in slots){
    var r=slot.bounds;var c=slot.control;
    c.Bounds=Rectangle.FromLTRB((int)Math.Round(r.Left*sx),(int)Math.Round(r.Top*sy),
      (int)Math.Round(r.Right*sx),(int)Math.Round(r.Bottom*sy));
    if(slot.font==0)continue;
    int px=Math.Max(10,(int)Math.Round(slot.font*zoom));
    if(Math.Abs(px-c.Font.Size)>.1){
     var old=c.Font;c.Font=Theme.F(px,slot.bold);old.Dispose();
    }
   }
   layoutPreview=true;previewDue=Ribbon.Now+.09;
  }finally{ResumeLayout(false);sizing=false;}
 }
 void ShowHelpPanel(){
  using(var help=new HelpPanel(Bounds))help.ShowDialog(this);
 }
 void ToggleEpisodes(bool main){
  if(episodes==null||failed)return;
  if(Choosing){episodes.Close();return;}
  var media=LatestMedia();
  if(media==null){NotifyLink(Ui.T("请先打开本地视频，再使用选集。","Open a local video first."));return;}
  if(study!=null&&study.Visible||quick!=null&&quick.Active){NotifyLink(Ui.T("请先关闭取词面板，再打开选集。","Close lookup before opening Episodes."));return;}
  IntPtr w;bool full;
  var bounds=View.Active(media,out w,out full);
  if(!main&&bounds.IsEmpty)return;
  if(main)bounds=Screen.FromRectangle(Bounds).WorkingArea;
  else if(full)bounds=Screen.FromHandle(w).Bounds;
  episodes.Open(media,bounds,main,false);
 }
 void Hotkey(bool active){
  // When Space returns focus to the player, Esc still dismisses the open panel.
  // Release Esc whenever another application, menu or dialog takes over.
  bool want=(active&&((quick!=null&&quick.Active)||(study!=null&&study.Visible&&study.Enabled)))||
    (Choosing&&(active||ContainsFocus));
  if(closeWanted!=want){
   closeWanted=want;
   if(closeBound){UnregisterHotKey(Handle,CloseStudyKey);closeBound=false;}
   if(want)closeBound=RegisterHotKey(Handle,CloseStudyKey,0x4000,(uint)Keys.Escape);
  }
  if(!active&&episodeBound){UnregisterHotKey(Handle,EpisodeKey);episodeBound=false;}
  if(active==activeAttempt)return;
  activeAttempt=active;
  if(registered){UnregisterHotKey(Handle,StudyKey);registered=false;}
  if(active){
   episodeBound=RegisterHotKey(Handle,EpisodeKey,0x4001,(uint)Keys.E);
   registered=RegisterHotKey(Handle,StudyKey,0x4001,(uint)Keys.Q);
  }
  RefreshHotkeyLabels();
 }
 void RefreshHotkeyLabels(){
  episodeButton.Text=!activeAttempt||episodeBound?Ui.T("选集  Alt + E","Episodes  Alt+E"):Ui.T("选集 · 热键占用","Alt+E in use");
  studyButton.Text=!activeAttempt||registered?Ui.T("取词  Alt + Q","Lookup  Alt+Q"):Ui.T("取词 · 热键占用","Alt+Q in use");
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x0312&&m.WParam.ToInt32()==EpisodeKey){ToggleEpisodes(false);return;}
  if(m.Msg==0x0312&&m.WParam.ToInt32()==StudyKey){if(Choosing)episodes.Close();StartStudy(true);return;}
  if(m.Msg==0x0312&&m.WParam.ToInt32()==CloseStudyKey){
   if(Choosing){episodes.Close();return;}
   IntPtr owner;bool fs;
   if(quick!=null&&quick.Active){quick.Dismiss();return;}
   if(study!=null&&study.Enabled&&(study.ContainsFocus||!View.Active(current,out owner,out fs).IsEmpty))study.Close();
   return;
  }
  base.WndProc(ref m);
 }
 static bool PlayerExists(Sample media){
  int pid;if(media==null)return false;
  View.GetWindowThreadProcessId(media.hwnd,out pid);return pid==media.pid;
 }
 Sample LatestMedia(){
  Sample media=clock==null?null:clock.latest;
  return PlayerExists(media)&&Ribbon.Now-media.when<=1.2?media:null;
 }
 void ContinueWatching(){
  var media=LatestMedia();
  if(study==null)return;
  if(media==null||!session.Matches(media)){study.Report(Ui.T("请先回到播放窗口，再按 Alt + Q 刷新。","Return to the player and press Alt + Q to refresh."));return;}
  if(!PlayerControl.SetPlaying(media,true)){study.Report(Ui.T("无法继续播放，请回到播放器按空格。","Press Space in the player to resume."));return;}
  session.Release();study.Watching();
  SetForegroundWindow(media.hwnd);
 }
 void StudyClosed(object sender,FormClosedEventArgs e){
  if(study!=sender)return;
  study=null;
  if(closeBound){UnregisterHotKey(Handle,CloseStudyKey);closeBound=false;}
  closeWanted=false;
  var latest=LatestMedia();
  if(session.Matches(latest)){
   if(!IsDisposed&&!Disposing)SetForegroundWindow(latest.hwnd);
   if(session.Resume&&session.AtCapture(latest))PlayerControl.SetPlaying(latest,true);
  }
  session.Reset();
 }
 void StartStudy(bool shortcut){
  if(study!=null&&!study.Enabled)return;
  var media=LatestMedia();
  bool fromPanel=study!=null&&View.GetForegroundWindow()==study.Handle;
  IntPtr player;bool full;
  var area=View.Active(media,out player,out full);
  if(shortcut&&area.IsEmpty&&!fromPanel)return;
  if(study!=null&&media==null){
   study.Report(Ui.T("未读到播放进度，原结果已保留。请稍后再试。","Position unavailable. Previous result kept. Try again."));
   study.Activate();return;
  }
  if(area.IsEmpty&&media!=null)area=View.ForWindow(media,media.hwnd,out player,out full);
  bool direct=(shortcut||study!=null)&&!area.IsEmpty;
  if(area.IsEmpty&&media!=null)area=View.Bounds(media.hwnd);
  if(area.IsEmpty)area=Bounds;
  var choice=quick==null?null:quick.Take(media);
  var at=choice!=null?choice.At:media==null?0:media.Position;
  bool paused=choice!=null?choice.Resume:media!=null&&media.playing&&PlayerControl.SetPlaying(media,false);
  session.Capture(media,at,paused);
  try{
   if(study==null){
    study=new StudyWindow(area,media==null?"":media.title,at,session.Resume,direct,media==null?null:media.path);
    study.RefreshRequested=()=>StartStudy(false);
    study.PlayRequested=ContinueWatching;
    study.FormClosed+=StudyClosed;
    if(choice!=null&&choice.Text!=null)study.Prepare(choice);
    if(shortcut)study.CaptureBeforeShow();
    study.Show();study.Activate();
   }else{
    if(choice!=null&&choice.Text!=null)study.Prepare(choice);
    study.Activate();
    study.Reload(area,media.title,at,session.Resume,direct,media.path);
   }
  }catch{
   if(paused&&PlayerExists(media)){PlayerControl.SetPlaying(media,true);session.Release();}
   if(study!=null&&!study.IsDisposed&&study.Visible)study.Report(Ui.T("取词刷新失败，请再按 Alt + Q。","Refresh failed. Press Alt + Q again."));
   else{study=null;session.Reset();MessageBox.Show(Ui.T("暂时无法打开取词窗口，请重新打开助手。","Cannot open lookup. Restart MuBan."),Ui.T("英语取词","Word lookup"));}
  }
 }
 void EditArrowSpeed(){
  using(var d=new ArrowSpeedDialog(opt.speed)){
   if(d.ShowDialog(this)==DialogResult.OK){opt.speed=Math.Max(100,Math.Min(400,d.SpeedPercent));Changed();}
  }
 }
 void BindVideo(){
  var target=LatestMedia();
  if(target==null){MessageBox.Show(this,Ui.T("请先在播放器打开视频。","Open a video in your player first."),Text);return;}
  using(var dlg=new OpenFileDialog{Title=Ui.T("选择播放器当前视频，自动查找同名字幕和弹幕","Select the current video to find matching subtitles and danmaku"),RestoreDirectory=true,Filter=PairDialog.VideoFilter}){
   if(dlg.ShowDialog(this)!=DialogResult.OK)return;
   var latest=LatestMedia();
   if(latest==null||latest.Key!=target.Key){MessageBox.Show(this,Ui.T("播放内容已切换，请为当前视频重新选择。","Video changed. Select the current file."),Text);return;}
   if(track.Temporary&&track.FilePath!=null){
    try{track.Links.Save(dlg.FileName,track.FilePath);}
    catch(Exception ex){MessageBox.Show(this,ex.Message,Text);return;}
   }
   clock.Bind(target,dlg.FileName);
   track.Reset();rebuild=true;NotifyLink(Ui.T("已关联视频  ·  ","Linked  ·  ")+Path.GetFileName(dlg.FileName));
  }
 }
 void NotifyLink(string message){notice=message;noticeUntil=Ribbon.Now+5;linked.Text=notice;}
 void PairFiles(string[] files){
  var target=LatestMedia();
  using(var dlg=new PairDialog(Bounds,track.Links,target==null?null:target.path)){
   if(files!=null)dlg.SelectFiles(files);
   if(dlg.ShowDialog(this)!=DialogResult.OK)return;
   var latest=LatestMedia();
   bool active=latest!=null&&VideoLinks.Same(latest.path,dlg.Video);
   if(!dlg.Removed&&!active&&target!=null&&latest!=null&&target.Key==latest.Key&&string.IsNullOrEmpty(latest.path)){
    var title=latest.kind==PlayerKind.Mpc?latest.title.Split(new[]{" - MPC-BE"},StringSplitOptions.None)[0]:latest.title;
    if(string.Equals(Path.GetFileName(dlg.Video),title,StringComparison.OrdinalIgnoreCase)||
       string.Equals(Path.GetFileNameWithoutExtension(dlg.Video),title,StringComparison.OrdinalIgnoreCase)){
     clock.Bind(latest,dlg.Video);active=true;
    }
   }
   if(active){track.Reset();rebuild=true;}
   NotifyLink(dlg.Removed?Ui.T("已解除配对，将自动匹配。","Pair removed. Auto-match enabled."):active?Ui.T("已配对，回到播放器即可观看。","Paired. Return to your player."):Ui.T("配对已保存，播放该视频时自动加载。","Saved. Comments load on playback."));
  }
 }
 void RestoreAutomatic(){
  var target=LatestMedia();
  if(target==null){NotifyLink(Ui.T("请先打开正在播放的视频。","Open a video first."));return;}
  try{track.Automatic(target);rebuild=true;NotifyLink(Ui.T("已恢复自动匹配，优先查找当前视频的同名弹幕。","Auto-match enabled."));}
  catch(Exception ex){MessageBox.Show(this,ex.Message,Text);}
 }
 void PickFile(){
  var target=LatestMedia();
  if(target==null){PairFiles(null);return;}
  using(var dlg=new OpenFileDialog{Filter=PairDialog.CommentFilter,Title=Ui.T("为当前视频选择弹幕，有视频路径时自动保存配对","Choose danmaku for this video. Pairs are saved when the video path is known."),RestoreDirectory=true}){
   if(dlg.ShowDialog(this)!=DialogResult.OK)return;
   var latest=LatestMedia();
   if(latest==null||latest.Key!=target.Key){MessageBox.Show(this,Ui.T("正在播放的内容已切换，请重新选择。","Video changed. Choose again."),Text);return;}
   try{
    track.Choose(latest,dlg.FileName);rebuild=true;
    NotifyLink(track.Temporary?Ui.T("已临时加载。点“关联本地视频”可保存配对。","Temporary. Use Link video to save."):Ui.T("配对已保存  ·  ","Paired  ·  ")+track.Items.Count+Ui.T(" 条弹幕"," comments"));
   }catch(Exception ex){MessageBox.Show(this,ex.Message,Text);}
  }
 }
 protected override void OnShown(EventArgs e){
  base.OnShown(e);
  try{
   sample=new Ribbon(preview.Handle);preview.Invalidate();overlay=new LayerWindow();layer=new Ribbon(overlay.Handle);
   clock=new Playback();episodes=new EpisodePicker(clock,LatestMedia,NotifyLink,resumeHistory);episodes.FileOpened=recent.Add;arrows=new ArrowHold(clock,()=>opt.speed/100.0);
   quick=new QuickLookup(LatestMedia,s=>{IntPtr owner;bool full;return View.Active(s,out owner,out full);},
    PlayerControl.SetPlaying,()=>StartStudy(true));
   try{
    if(!Windows.Media.Ocr.OcrEngine.IsLanguageSupported(new Windows.Globalization.Language("en-US"))){
     quickFailed=true;quickButton.Enabled=false;quickButton.Text=Ui.T("缺少英语 OCR","No OCR");quickButton.Mark(false);
     NotifyLink(Ui.T("请安装 Windows 英语 OCR 后重启助手。","Install English OCR and restart MuBan."));
    }
   }catch{}
   demoTime=Ribbon.Now;DemoLayout();timer.Start();
  }catch(Exception err){Problem(err);}
 }
 void BuildDemo(){
  demo.Clear();
  string[] msgs={Ui.T("滚动效果预览","Scrolling preview"),Ui.T("同步播放进度","In sync"),Ui.T("调整文字大小","Adjust text size"),Ui.T("试试彩色弹幕","Try color"),Ui.T("支持快捷取词","Click a word"),Ui.T("随播放倍速变化","Follows playback"),Ui.T("拖动滑块试试","Try a slider"),Ui.T("透明度可调","Adjust opacity")};
  for(int i=0;i<240;i++)demo.Add(new Item(i*1.13,i%3==0?0xffdf80:(i%3==1?0x8ef4de:0xffffff),msgs[i%msgs.Length],false));
 }
 void DemoLayout(){
  layoutPreview=false;
  var option=new Options();option.Apply(opt.Values());option.area=28;option.delay=0;
  option.density=Math.Max(45,opt.density);
  int height=Math.Max(320,preview.ClientSize.Width*3/4);
  option.area=Math.Max(10,(preview.ClientSize.Height*100)/height);
  sample.Layout(demo,option,preview.ClientSize.Width,height);
 }
 void Problem(Exception err){
  failed=true;if(episodes!=null)episodes.Close();Availability(null);timer.Stop();Hotkey(false);if(overlay!=null)overlay.Hide();if(clock!=null)clock.Stop();
  status.Text=Ui.T("暂时无法启动弹幕合成","Cannot start danmaku");details.Text=err.Message;hz.Text=Ui.T("请重新打开助手","Restart MuBan");power.Enabled=false;
 }
 void Off(){if(overlay!=null&&overlay.Visible){overlay.Hide();layer.Clear();rebuild=true;}}
 void Tick(){
  if(failed)return;
  try{
   var now=Ribbon.Now;current=clock.latest;
   if(arrows!=null)arrows.Tick();
   if(current!=null&&now-current.when>1.2)current=null;
   if(dirty&&now-mark>.105){dirty=false;rebuild=true;DemoLayout();if(!opt.Save())NotifyLink(Ui.T("设置未能保存，请检查本地目录权限。","Cannot save. Check folder permissions."));}
   if(layoutPreview&&now>=previewDue)DemoLayout();
   if(WindowState!=FormWindowState.Minimized){
    if(enabled)sample.Sync(12+(now-demoTime)%225.0,1);
    else if(sample.Visible!=0){sample.Clear();DemoLayout();}
   }
   if(track.Update(current,now))rebuild=true;
   var list=current==null?null:track.Items;
   bool fullscreen;IntPtr player;
   var rect=View.Active(current,out player,out fullscreen);
   try{
    episodes.Tick(current,rect,fullscreen,ContainsFocus,Enabled&&(study==null||!study.Visible)&&(quick==null||!quick.Active),Cursor.Position);
   }catch{episodes.Close();NotifyLink(Ui.T("选集不可用，请检查视频文件。","Cannot list episodes. Check video."));}
   if(quick!=null){
    try{quick.Tick(current,rect,!Choosing&&!quickFailed&&opt.quick&&(study==null||study.IsWatching&&study.Enabled),Cursor.Position);}
    catch{quick.Dispose();quick=null;quickFailed=true;quickButton.Enabled=false;quickButton.Mark(false);quickButton.Text=Ui.T("点词不可用","Unavailable");}
   }
   Hotkey(!rect.IsEmpty&&(study==null||study.Enabled));
   if(study!=null&&current!=null&&!study.IsWatching&&
      (session.Media==null||!session.Matches(current)||Math.Abs(current.time-session.At)>(current.kind==PlayerKind.Mpc?.45:.85))){
    session.Release();study.Watching();
   }
   // Only comments follow an unfocused window. The OCR mouse surface,
   // shortcuts and right-arrow handling stay scoped to the active player.
   var main=current==null?IntPtr.Zero:current.hwnd;
   if(main!=mainVideo){videoWindow=IntPtr.Zero;mainVideo=main;}
   if(!rect.IsEmpty)videoWindow=player;
   else if(enabled&&list!=null)rect=View.VisibleVideo(current,videoWindow,out player,out fullscreen);
   if(rect.IsEmpty||!enabled||list==null)Off();
   else{
    var zone=new Rectangle(rect.X,rect.Y,rect.Width,Math.Min(rect.Height,(int)Math.Ceiling(rect.Height*opt.area/100.0)));
    if(rebuild||rect.Size!=placement.Size){layer.Layout(list,opt,rect.Width,rect.Height);rebuild=false;}
    layer.Sync(current.Position,current.playing?current.rate:0);
    overlay.Place(zone,player);placement=rect;
   }
   if(now-lastLabel>.37){
    lastLabel=now;Availability(current);
    RefreshFiles(current);
    if(current!=null){
     var source=track.Label;
     status.Text=current.Label+"  ·  "+source+"  ·  "+(current.playing?Ui.T("播放中","Playing"):Ui.T("已暂停","Paused"));
     string state=enabled?Ui.T("进度已同步","Synced"):Ui.T("弹幕已隐藏","Hidden");
     if(overlay.Visible)state=(fullscreen?Ui.T("全屏","Fullscreen"):Ui.T("窗口","Window"))+(overlay.AbovePlayer?" · "+layer.Visible+Ui.T(" 条"," visible"):Ui.T(" · 调整层级"," · Aligning"));
     if(enabled&&list==null)state=current.path==null?Ui.T("可选弹幕或关联视频","Link video or load file"):Ui.T("可手动选用弹幕","Load a file");
     var t=TimeSpan.FromSeconds(Math.Max(0,current.Position));details.Text=string.Format("{0:00}:{1:00}   ·   {2:0.##}×   ·   {3}",(int)t.TotalMinutes,t.Seconds,current.rate,state);
    }
    linked.Text=now<noticeUntil?notice:
     current!=null&&track.Missing?Ui.T("原配对失效，已尝试查找同名弹幕。","Pair missing. Tried matching by name."):
     current!=null&&track.Temporary?Ui.T("临时弹幕  ·  关联本地视频后可记住配对。","Temporary. Use Link video to save."):
     current!=null&&track.FilePath!=null?track.Items.Count+Ui.T(" 条  ·  "," comments  ·  ")+Path.GetFileName(track.FilePath):
     Ui.T("同名弹幕自动加载，也可拖入两个文件。","Match by name or drop both files here.");
    var stat=sample.gpu.Stats();if(stat.den>0)hz.Text=Ui.T("桌面合成  ","Display  ")+Math.Round((double)stat.num/stat.den)+" Hz";
   }
  }catch(Exception ex){Problem(ex);}
 }
 protected override void OnFormClosed(FormClosedEventArgs e){
  if(recentMenu!=null)recentMenu.Dispose();if(episodes!=null)episodes.Dispose();SaveWindow();tips.Dispose();timer.Stop();timer.Dispose();Hotkey(false);if(arrows!=null)arrows.Dispose();if(quick!=null)quick.Dispose();if(study!=null)study.Close();if(clock!=null)clock.Stop();
  if(dirty)opt.Save();if(layer!=null)layer.Dispose();if(overlay!=null)overlay.Dispose();if(sample!=null)sample.Dispose();
  base.OnFormClosed(e);
 }
}
sealed class HelpPanel:StudyBase {
 public HelpPanel(Rectangle parent):base(Ui.T("幕伴 MuBan · 使用帮助","MuBan · Help"),parent,540,515){
  L(22,14,495,36,Ui.T("开始使用","Getting started"),21,true);
  L(22,59,495,26,Ui.T("01   打开本地视频","01   Open a video"),15,true);
  L(22,88,495,46,Ui.T("点「打开视频」或按 Ctrl + O，默认定位到上次的文件夹。「继续观看」可一键续播，「最近」可找回之前打开的视频。","Click Open video or press Ctrl + O to return to your last folder. Resume reopens the last video. Recent lists up to ten files."),13);
  L(22,144,495,26,Ui.T("02   添加弹幕","02   Add danmaku"),15,true);
  L(22,173,495,65,Ui.T("例如把 电影.mp4 和 电影.danmaku.xml 放在同一目录。也可将视频和 XML、ASS 或 SSA 弹幕一起拖到主界面，确认配对。未识别视频路径时，先点「关联本地视频」。","Put Film.mp4 next to Film.danmaku.xml, or drop a video and an XML, ASS or SSA file onto MuBan and save the pair. If the player hides the file path, use Link video."),13);
  L(22,249,495,26,Ui.T("03   查询英文字幕","03   Look up English subtitles"),15,true);
  L(22,278,495,66,Ui.T("点词使用 Windows 英语 OCR 和离线词典。按 Alt + Q 查看当前台词，再按一次刷新。仅主动请求 DeepSeek 时发送所选文字及勾选的上下文，可能产生费用。","Click words with Windows English OCR. Alt + Q opens or refreshes lookup. Definitions are in Chinese. Explain sends your selection and optional context to DeepSeek. API charges may apply."),13);
  L(22,351,495,26,Ui.T("04   选集与续播","04   Switch episodes"),15,true);
  L(22,378,495,60,Ui.T("按 Alt + E 或将鼠标停在全屏右边缘，选择同目录视频。进度保存在本机。关闭「自动续播」可从头开始。Esc 收起面板。","Press Alt + E or hover at the right edge in fullscreen. Progress stays on this PC. Turn Resume off to start over. Press Esc to close."),13);
  L(22,448,355,42,Ui.T("本地设置保存在 %LOCALAPPDATA%\\MPCBE-Danmaku","Settings in %LOCALAPPDATA%\\MPCBE-Danmaku"),12);
  var done=B(394,451,122,39,Ui.T("知道了","Got it"),Close,true);CancelButton=AcceptButton=done;
 }
}
class Program {
 [STAThread] static void Main(string[] args){
  if(args.Length==1&&args[0]=="--mpc-clock"){
   try{MpcBridge.Serve();}catch{}return;
  }
  View.SetProcessDpiAwarenessContext((IntPtr)(-4));
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  Ui.Load(Ui.Preference);
  bool created;
  using(var mutex=new Mutex(true,@"Local\MPCBE.Danmaku.Overlay.v1",out created)){
   if(!created){MessageBox.Show(Ui.T("幕伴或兼容旧版已在运行，请从任务栏打开它。","MuBan or a compatible version is running. Open it from the taskbar."),Ui.T("幕伴 MuBan","MuBan"));return;}
   var app=new Settings();
   if(args.Length==1&&args[0]=="--minimized")app.WindowState=FormWindowState.Minimized;
   Application.Run(app);
  }
 }
}
