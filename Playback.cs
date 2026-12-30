using System;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Management;
using System.IO;
using System.Text.RegularExpressions;

sealed class Sample {
 public PlayerKind kind;
 public Windows.Media.Control.GlobalSystemMediaTransportControlsSession remote;
 public int contentPid;public double aspect;
 public bool canSpeed;
 public string Label{get{return kind==PlayerKind.Pot?"PotPlayer":kind==PlayerKind.Windows?Ui.T("媒体播放器","Media Player"):"MPC-BE";}}
 public string Key{get{return kind+"|"+hwnd+"|"+title+"|"+(path??"");}}
 public Sample WithFile(string file){
  var copy=(Sample)MemberwiseClone();copy.path=file;
  return copy;
 }
 public double time,duration,rate,when;
 public bool playing;
 public string title,path; public int pid; public IntPtr hwnd;
 public double Position{get{return time+(playing?(Ribbon.Now-when)*rate:0);}}
}
sealed class Playback {
 volatile Sample mpc;
 volatile Sample[] others=new Sample[0];
 IntPtr lastWindow;
 string binding,boundPath;
 public void Bind(Sample current,string file){
  binding=current.kind+"|"+current.hwnd+"|"+current.title+"|"+current.duration.ToString("0.0");boundPath=file;
 }
 public static Sample Select(Sample mpc,Sample[] others,IntPtr foreground,IntPtr last,double now){
  Sample preferred=null;
  for(int i=-1;i<others.Length;i++){
   Sample item=i<0?mpc:others[i];
   if(item==null||now-item.when>1.2)continue;
   if(item.hwnd==foreground)return item;
   if(item.hwnd==last||preferred==null||(preferred.hwnd!=last&&!preferred.playing&&item.playing))preferred=item;
  }
  return preferred;
 }
 public Sample latest{get{
  var selected=Select(mpc,others,View.GetForegroundWindow(),lastWindow,Ribbon.Now);
  if(selected!=null){
   lastWindow=selected.hwnd;
   if(binding!=null){
    if(binding==selected.kind+"|"+selected.hwnd+"|"+selected.title+"|"+selected.duration.ToString("0.0"))return selected.WithFile(boundPath);
    binding=boundPath=null;
   }
  }
  return selected;
 }}
 volatile bool running=true;
 readonly Thread thread;
 public Playback(){
  thread=new Thread(Follow);thread.SetApartmentState(ApartmentState.MTA);thread.IsBackground=true;thread.Start();
  var extra=new Thread(FollowOthers);extra.SetApartmentState(ApartmentState.MTA);extra.IsBackground=true;extra.Start();
 }
 void FollowOthers(){
  var win=new WindowsPort();var films=new WindowsPort();
  var pots=new System.Collections.Generic.Dictionary<int,PotPort>();
  var processes=new System.Collections.Generic.List<Process>();double rescan=0;
  try{
   while(running){
    var readings=new System.Collections.Generic.List<Sample>();
    try{
     if(Ribbon.Now>=rescan){
      foreach(var old in processes)old.Dispose();processes.Clear();
      foreach(var p in Process.GetProcesses()){
       try{
        switch(p.ProcessName.ToLowerInvariant()){
         case "potplayermini64":case "potplayermini":case "potplayer":case "potplayer64":
         case "microsoft.media.player":case "video.ui":case "music.ui":processes.Add(p);continue;
        }
       }catch{}
       p.Dispose();
      }
      foreach(int id in pots.Keys.Where(id=>!processes.Any(pr=>pr.Id==id)).ToArray()){
       pots[id].Dispose();pots.Remove(id);
      }
      rescan=Ribbon.Now+.8;
     }
     foreach(var p in processes)try{
      if(p.HasExited)continue;
      string name=p.ProcessName.ToLowerInvariant();
      Sample item;
      if(name.StartsWith("potplayer")){
       PotPort pot;if(!pots.TryGetValue(p.Id,out pot))pots[p.Id]=pot=new PotPort();
       item=pot.Read(p);
      }else item=name=="video.ui"?films.Read(p,true):win.Read(p,false);
      if(item!=null)readings.Add(item);
     }catch{}
    }catch{}
    others=readings.ToArray();
    Thread.Sleep(processes.Count==0?340:readings.Count==0?215:80);
   }
  }finally{foreach(var p in processes)p.Dispose();foreach(var pot in pots.Values)pot.Dispose();}
 }
 // Only the playback thread communicates with the worker. Key-up replaces
 // a queued acceleration, even when the player is busy seeking.
 sealed class RateChange {
  public Sample media;public double rate,until;public int attempts;
 }
 readonly AutoResetEvent wake=new AutoResetEvent(false);
 RateChange pending;
 public bool SetPlayerRate(Sample s,double rate){
  if(!running||!PlayerControl.Owns(s)||!(rate>0&&rate<=32))return false;
  Interlocked.Exchange(ref pending,new RateChange{media=s,rate=rate,until=Ribbon.Now+1.2});
  wake.Set();return true;
 }
 public void Stop(){
  running=false;wake.Set();
  if(thread.IsAlive)thread.Join(650);
 }
 void SendPending(MpcBridge bridge){
  var change=Interlocked.CompareExchange(ref pending,null,null);
  if(change==null)return;
  Sample state;bool applied;
  var media=change.media;
  // Drop stale requests when the same window moves to a different title.
  // Do not keep writing to an unresponsive or closing player.
  if(Ribbon.Now>=change.until||!PlayerControl.Owns(media)||!View.Usable(media.hwnd)||
     (mpc!=null&&mpc.pid==media.pid&&mpc.title!=media.title)||
     (bridge.Exchange(media.pid,change.rate,out state,out applied)&&applied)||++change.attempts>=2)
   Interlocked.CompareExchange(ref pending,null,change);
 }
 void Follow(){
  int pathPid=0;string pathTitle=null,pathFile=null;
  using(var bridge=new MpcBridge()){
   double lastPlayer=0;
   while(running||pending!=null){
    SendPending(bridge);
    if(!running){if(pending!=null)wake.WaitOne(50);continue;}
    try{
     bool ok=false;
     var front=View.GetForegroundWindow();int frontPid;
     View.GetWindowThreadProcessId(front,out frontPid);
     var previous=mpc;
     int previousPid=previous==null?0:previous.pid;
     IntPtr previousHwnd=previous==null?IntPtr.Zero:previous.hwnd;
     var processes=Process.GetProcessesByName("mpc-be64").Concat(Process.GetProcessesByName("mpc-be")).ToArray();
     try{
      // Prefer the player the user just activated. A hidden or minimized old
      // process must never shadow the next visible MPC window.
      var candidates=processes
       .OrderByDescending(p=>p.Id==frontPid)
       .ThenByDescending(p=>p.Id==previousPid&&View.Usable(previousHwnd))
       .ThenByDescending(p=>{try{return p.StartTime;}catch{return DateTime.MinValue;}});
      foreach(var p in candidates){
       var w=p.MainWindowHandle;
       if(!View.Usable(w))continue;
       var title=p.MainWindowTitle;
       if(string.IsNullOrWhiteSpace(title)||title.StartsWith("MPC-BE x64 ",StringComparison.OrdinalIgnoreCase))continue;
       Sample state;bool applied;
       lastPlayer=Ribbon.Now;
       if(!bridge.Exchange(p.Id,0,out state,out applied))continue;
       if(p.Id!=pathPid||title!=pathTitle){pathPid=p.Id;pathTitle=title;pathFile=VideoPath.Find(p.Id,title);}
       state.hwnd=w;state.title=title;state.path=pathFile;
       mpc=state;
       ok=true;break;
      }
     }finally{foreach(var p in processes)p.Dispose();}
     if(!ok&&mpc!=null&&Ribbon.Now-mpc.when>.45)mpc=null;
    }catch{mpc=null;}
    if(Ribbon.Now-lastPlayer>5)bridge.Dispose();
    // The overlay extrapolates positions. Limit cross-process graph traffic.
    var recent=mpc;
    wake.WaitOne(pending!=null?160:recent==null?380:recent.playing?155:240);
   }
  }
 }
}
static class View {
 [DllImport("user32.dll")]public static extern bool SetProcessDpiAwarenessContext(IntPtr awareness);
 [DllImport("user32.dll",EntryPoint="GetForegroundWindow")]static extern IntPtr Foreground();
 [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,uint flag);
 public static IntPtr GetForegroundWindow(){
  var w=Foreground();var root=GetAncestor(w,2);
  return root==IntPtr.Zero?w:root;
 }
 [DllImport("user32.dll")]public static extern uint GetWindowThreadProcessId(IntPtr w,out int pid);
 [DllImport("user32.dll")]static extern IntPtr GetDlgItem(IntPtr w,int id);
 delegate bool ChildProc(IntPtr child,IntPtr state);
 [DllImport("user32.dll")]static extern bool EnumChildWindows(IntPtr parent,ChildProc find,IntPtr state);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr w,System.Text.StringBuilder name,int size);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr h,out RectangleStruct rect);
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out RectangleStruct rect);
 [DllImport("user32.dll")]static extern bool ClientToScreen(IntPtr h,ref Point pt);
 [StructLayout(LayoutKind.Sequential)]struct RectangleStruct{public int x1,y1,x2,y2;}
 public static IntPtr Client(IntPtr w){IntPtr p=GetDlgItem(w,0xe900);return p==IntPtr.Zero||!IsWindowVisible(p)?w:p;}
 public static bool Usable(IntPtr w){return w!=IntPtr.Zero&&IsWindowVisible(w);}
 public static Rectangle Bounds(IntPtr w){
  if(w==IntPtr.Zero||IsIconic(w)||!IsWindowVisible(w))return Rectangle.Empty;
  var pane=Client(w);
  RectangleStruct r;var pt=Point.Empty;
  if(!GetClientRect(pane,out r)||!ClientToScreen(pane,ref pt)||r.x2<160||r.y2<120)return Rectangle.Empty;
  return new Rectangle(pt.X,pt.Y,r.x2,r.y2);
 }
 public static Rectangle Picture(Rectangle rect,double aspect){
  if(rect.IsEmpty||aspect<=0)return rect;
  int w=Math.Min(rect.Width,(int)Math.Round(rect.Height*aspect)),h=Math.Min(rect.Height,(int)Math.Round(rect.Width/aspect));
  return new Rectangle(rect.Left+(rect.Width-w)/2,rect.Top+(rect.Height-h)/2,w,h);
 }
 static Rectangle PotBounds(IntPtr parent,Rectangle outer){
  var best=Rectangle.Empty;
  EnumChildWindows(parent,delegate(IntPtr child,IntPtr state){
   if(!Usable(child))return true;
   var name=new System.Text.StringBuilder(96);GetClassName(child,name,name.Capacity);
   if(!name.ToString().StartsWith("Afx",StringComparison.Ordinal))return true;
   var r=Rectangle.Intersect(Bounds(child),outer);
   if(r.Width>outer.Width*.48&&r.Height>outer.Height*.42&&r.Width*r.Height>best.Width*best.Height)best=r;
   return true;
  },IntPtr.Zero);
  return best.Width>0?best:outer;
 }
 static bool IsFullScreen(IntPtr w, Rectangle screen){
  RectangleStruct r;
  return GetWindowRect(w,out r)
   && Math.Abs(r.x1-screen.Left)<=2 && Math.Abs(r.y1-screen.Top)<=2
   && Math.Abs(r.x2-screen.Right)<=2 && Math.Abs(r.y2-screen.Bottom)<=2;
 }
 [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr hwnd,int attribute,out int value,int size);
 // Losing focus is independent of minimization or switching virtual desktops.
 public static Rectangle VisibleVideo(Sample s,IntPtr previous,out IntPtr player,out bool fullscreen){
  player=IntPtr.Zero;fullscreen=false;
  if(s==null)return Rectangle.Empty;
  Rectangle rect=Rectangle.Empty;
  if(previous!=IntPtr.Zero&&previous!=s.hwnd)
   rect=ForWindow(s,previous,out player,out fullscreen);
  if(rect.IsEmpty)rect=ForWindow(s,s.hwnd,out player,out fullscreen);
  int cloaked;
  if(rect.IsEmpty||(DwmGetWindowAttribute(player,14,out cloaked,4)==0&&cloaked!=0)){
   player=IntPtr.Zero;fullscreen=false;return Rectangle.Empty;
  }
  return rect;
 }
 public static Rectangle Active(Sample s,out IntPtr player,out bool fullscreen){
  return ForWindow(s,GetForegroundWindow(),out player,out fullscreen);
 }
 public static Rectangle ForWindow(Sample s,IntPtr front,out IntPtr player,out bool fullscreen){
  player=IntPtr.Zero;fullscreen=false;
  if(s==null)return Rectangle.Empty;
  int pid;
  GetWindowThreadProcessId(front,out pid);
  if(pid!=s.pid||IsIconic(front)||!IsWindowVisible(front))return Rectangle.Empty;
  var screen=Screen.FromHandle(front).Bounds;
  // The playback pane can shrink temporarily while fullscreen controls appear.
  // Compare the outer window to its monitor, not the pane to the primary display.
  fullscreen=IsFullScreen(front,screen);
  if(front!=s.hwnd&&(!fullscreen||s.kind==PlayerKind.Windows))return Rectangle.Empty;
  player=front;
  var area=fullscreen?screen:Bounds(front);
  if(s.kind==PlayerKind.Pot){
   if(!fullscreen)area=PotBounds(front,area);
   if(s.aspect>.1&&s.aspect<8)return Picture(area,s.aspect);
  }
  if(s.kind==PlayerKind.Windows)return Picture(area,s.aspect>0?s.aspect:16/9.0);
  return Picture(area,0);
 }
}

static class VideoPath {
 public static readonly string[] extensions={".mp4",".mkv",".m4v",".avi",".mov",".wmv",".flv",".ts",".m2ts",".webm",".mpg",".mpeg",".rmvb"};
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr CommandLineToArgvW(string commandLine,out int count);
 [DllImport("kernel32.dll")]static extern IntPtr LocalFree(IntPtr memory);
 public static string Find(int pid,string title){
  string wanted=FromTitle(title);
  string fromArgs=FromCommandLine(CommandLine(pid));
  if(fromArgs!=null){
   if(wanted==null||string.Equals(Path.GetFileName(fromArgs),wanted,StringComparison.OrdinalIgnoreCase))return fromArgs;
   string dir=Path.GetDirectoryName(fromArgs);
   if(!string.IsNullOrEmpty(dir)){
    string next=Path.Combine(dir,wanted);
    if(File.Exists(next))return next;
   }
  }
  if(wanted!=null){
   string history=FromHistory(wanted);if(history!=null)return history;
  }
  
  return null;
 }
 static string FromTitle(string title){
  string name=(title??"").Trim();
  int cut=name.LastIndexOf(" - MPC-BE",StringComparison.OrdinalIgnoreCase);
  if(cut>0)name=name.Substring(0,cut).Trim();
  return IsVideo(name)?Path.GetFileName(name):null;
 }
 public static bool IsVideo(string path){
  if(string.IsNullOrEmpty(path))return false;
  string ext=Path.GetExtension(path);foreach(var value in extensions)if(ext.Equals(value,StringComparison.OrdinalIgnoreCase))return true;return false;
 }
 public static string FromCommandLine(string commandLine){
  if(string.IsNullOrEmpty(commandLine))return null;
  int count;IntPtr argv=CommandLineToArgvW(commandLine,out count);
  if(argv==IntPtr.Zero)return null;
  try{
   for(int i=1;i<count;i++){
    string value=Marshal.PtrToStringUni(Marshal.ReadIntPtr(argv,i*IntPtr.Size));
    if(IsVideo(value)&&File.Exists(value))return value;
   }
  }finally{LocalFree(argv);}
  return null;
 }
 public static string CommandLine(int pid){
  try{
   using(var searcher=new ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE ProcessId="+pid))
   using(var result=searcher.Get()){
    foreach(ManagementObject item in result){
     try{var value=item["CommandLine"];if(value!=null)return value.ToString();}finally{item.Dispose();}
    }
   }
  }catch{}
  return null;
 }
 static string FromHistory(string name){
  try{
   string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"MPC-BE\history.mpc_lst");
   if(!File.Exists(file))return null;
   foreach(var line in File.ReadLines(file)){
    if(!line.StartsWith("Path=",StringComparison.OrdinalIgnoreCase))continue;
    string value=line.Substring(5).Trim();
    if(File.Exists(value)&&string.Equals(Path.GetFileName(value),name,StringComparison.OrdinalIgnoreCase))return value;
   }
  }catch{}
  return null;
 }
}

// Closing the panel can only undo a pause this session requested on this video.
sealed class StudySession {
 public Sample Media {get;private set;}
 public double At {get;private set;}
 public bool Resume {get;private set;}
 public bool Matches(Sample s){
  return Media!=null && s!=null && s.pid==Media.pid && s.hwnd==Media.hwnd && s.Key==Media.Key;
 }
 public bool AtCapture(Sample s){return Matches(s)&&Math.Abs(s.time-At)<1.5;}
 public void Capture(Sample s,double at,bool askedToPause){
  bool retain=Resume&&AtCapture(s)&&!s.playing;
  Media=s;At=at;Resume=askedToPause||retain;
 }
 public void Release(){Resume=false;}
 public void Reset(){Media=null;Resume=false;At=0;}
}
