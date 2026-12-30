using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Windows.Media.Control;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

enum PlayerKind { Mpc, Pot, Windows }

static class PlayerControl {
 [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,uint msg,IntPtr wp,IntPtr lp);
 public static bool Owns(Sample media){
  if(media==null||media.hwnd==IntPtr.Zero)return false;
  int pid;View.GetWindowThreadProcessId(media.hwnd,out pid);return pid==media.pid;
 }
 static bool Request(Sample s,Func<Session,Windows.Foundation.IAsyncOperation<bool>> fn){
  try{
   if(s.remote==null||!Owns(s))return false;
   var job=fn(s.remote).AsTask();
   if(job.Wait(500))return job.Result;
  }catch{}
  return false;
 }
 public static bool SetPlaying(Sample s,bool play){
  if(!Owns(s))return false;
  if(s.kind==PlayerKind.Pot)return PotPort.Send(s.hwnd,0x5007,play?2:1);
  if(s.kind==PlayerKind.Windows)return Request(s,x=>play?x.TryPlayAsync():x.TryPauseAsync());
  return PostMessage(s.hwnd,0x111,(IntPtr)(play?887:888),IntPtr.Zero);
 }
 public static bool Rate(Sample s,double rate){
  if(!Owns(s)||rate<=0||rate>32||double.IsNaN(rate))return false;
  if(s.kind==PlayerKind.Pot)return PotPort.Send(s.hwnd,0x5016,(int)Math.Round(rate*1000));
  if(s.kind==PlayerKind.Windows)return Request(s,x=>x.TryChangePlaybackRateAsync(rate));
  return false; // MPC requests are queued on the playback thread.
 }
 public static bool Forward(Sample s){
  if(!Owns(s))return false;
  if(s.kind==PlayerKind.Mpc)return PostMessage(s.hwnd,0x111,(IntPtr)902,IntPtr.Zero);
  return Seek(s,Math.Min(s.duration,s.Position+5));
 }
 public static bool Seek(Sample s,double to){
  if(!Owns(s)||s.kind==PlayerKind.Mpc||!(to>=0&&to<=s.duration))return false;
  if(s.kind==PlayerKind.Pot)return PotPort.Send(s.hwnd,0x5005,(int)(to*1000));
  return Request(s,x=>x.TryChangePlaybackPositionAsync(TimeSpan.FromSeconds(to).Ticks));
 }
}

// Older PotPlayer versions publish the same position for about 500 ms.
// Do not repeatedly send that frozen value back to DirectComposition.
sealed class PotTimeline {
 bool running;
 double raw,readAt,candidate;
 public double Rate=1;
 public double Update(double t,double now,bool playing,double speed){
  if(speed>0)Rate=speed;
  if(!playing||!running||now<readAt||now-readAt>1.5){
   raw=t;readAt=now;running=playing;candidate=0;return raw;
  }
  double dt=now-readAt;
  if(t==raw)return raw+Math.Min(.62,dt)*Rate;
  double step=t-raw;
  if(speed<=0&&dt>.36&&dt<.65&&step>.07&&step<2.5){
   double estimate=Math.Round(step*20)/10;
   if(Math.Abs(estimate-candidate)<.001)Rate=estimate;
   candidate=estimate;
  }else candidate=0;
  readAt=now;raw=t;return raw;
 }
}
sealed class PotPort:NativeWindow,IDisposable {
 [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr wp,IntPtr lp,uint flags,uint timeout,out IntPtr result);
 [StructLayout(LayoutKind.Sequential)]struct CopyInfo{public IntPtr type;public int length;public IntPtr data;}
 const int NameRequest=0x6020;
 IntPtr asked;string answer;
 string lastTitle,path;IntPtr lastWindow;double checkFile,aspect;
 PotTimeline timeline=new PotTimeline();
 public static int Query(IntPtr hwnd,int command){
  IntPtr n;
  if(SendMessageTimeout(hwnd,0x400,(IntPtr)command,IntPtr.Zero,0x22,90,out n)==IntPtr.Zero)return -1;
  return unchecked((int)n.ToInt64());
 }
 public static bool Send(IntPtr hwnd,int command,int value){
  IntPtr n;
  return SendMessageTimeout(hwnd,0x400,(IntPtr)command,(IntPtr)value,0x22,180,out n)!=IntPtr.Zero;
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==0x4a&&asked!=IntPtr.Zero&&m.LParam!=IntPtr.Zero){
   var info=(CopyInfo)Marshal.PtrToStructure(m.LParam,typeof(CopyInfo));
   int pid,src;View.GetWindowThreadProcessId(asked,out pid);View.GetWindowThreadProcessId(m.WParam,out src);
   if(info.type==(IntPtr)NameRequest&&info.data!=IntPtr.Zero&&info.length>=2&&info.length<=65536&&(pid==src||m.WParam==IntPtr.Zero)){
    var b=new byte[info.length];Marshal.Copy(info.data,b,0,b.Length);
    bool wide=b.Length%2==0&&(b[1]==0||b[b.Length-2]==0&&b[b.Length-1]==0);
    string raw=(wide?Encoding.Unicode:Encoding.UTF8).GetString(b).TrimEnd('\0').Trim();
    if(MediaFiles.Local(raw))answer=raw;
    m.Result=(IntPtr)1;return;
   }
  }
  base.WndProc(ref m);
 }
 public string RequestFile(IntPtr w){
  try{
   if(Handle==IntPtr.Zero)CreateHandle(new CreateParams{Parent=(IntPtr)(-3),Caption="Player file response"});
   asked=w;answer=null;IntPtr value;
   SendMessageTimeout(w,0x400,(IntPtr)NameRequest,Handle,0x22,175,out value);
   return answer;
  }catch{return null;}finally{asked=IntPtr.Zero;}
 }
 public void Dispose(){if(Handle!=IntPtr.Zero)DestroyHandle();}
 public Sample Read(Process p){
  p.Refresh();var w=p.MainWindowHandle;if(!View.Usable(w))return null;
  int state=Query(w,0x5006);if(state!=1&&state!=2)return null;
  int total=Query(w,0x5002);if(total<=0)return null;
  int speed=Query(w,0x5015);
  string title=p.MainWindowTitle;
  if(lastWindow!=w||lastTitle!=title||Ribbon.Now>=checkFile){
   bool changed=lastWindow!=w||lastTitle!=title;
   if(changed){
    timeline=new PotTimeline();
    int width=Query(w,0x6030),height=Query(w,0x6031);
    aspect=width>0&&height>0?(double)width/height:0;
   }
   lastWindow=w;lastTitle=title;checkFile=Ribbon.Now+3;
   string x=RequestFile(w);
   if(x!=null||changed)path=x??MediaFiles.Resolve(p.Id,MediaFiles.PotTitle(title),false);
  }
  int time=Query(w,0x5004);if(time<0||time>total+5000)return null;
  string name=path==null?MediaFiles.PotTitle(title):Path.GetFileName(path);
  if(string.IsNullOrWhiteSpace(name))name="PotPlayer";
  double stamp=Ribbon.Now;
  bool hasRate=speed>0&&speed<=32000;
  double pos=timeline.Update(time/1000.0,stamp,state==2,hasRate?speed/1000.0:0);
  return new Sample{kind=PlayerKind.Pot,pid=p.Id,hwnd=w,title=name,path=path,aspect=aspect,
   when=stamp,playing=state==2,duration=total/1000.0,time=Math.Min(pos,total/1000.0),
   rate=timeline.Rate,canSpeed=hasRate};
 }
}

static class MediaFiles {
 public static bool Local(string path){
  try{return !string.IsNullOrWhiteSpace(path)&&path.Length>3&&char.IsLetter(path[0])&&path[1]==':'&&path[2]=='\\'&&VideoPath.IsVideo(path)&&File.Exists(path);}
  catch{return false;}
 }
 public static string PotTitle(string text){
  var name=(text??"").Trim();
  int k=name.LastIndexOf(" - PotPlayer",StringComparison.OrdinalIgnoreCase);
  if(k>0)name=name.Substring(0,k).Trim();
  return name;
 }
 public static string Resolve(int pid,string name,bool windows){
  try{
   if(string.IsNullOrWhiteSpace(name))return null;
   if(Local(name))return name;
   if(name.IndexOfAny(Path.GetInvalidFileNameChars())!=-1)return null;
   if(!windows){
    string value=VideoPath.FromCommandLine(VideoPath.CommandLine(pid));
    if(Local(value)){
     if(Matches(value,name))return value;
     string next=Path.Combine(Path.GetDirectoryName(value),name);
     if(Local(next))return next;
    }
   }
   return RecentFile(name);
  }catch{return null;}
 }
 static bool Matches(string path,string name){
  return string.Equals(Path.GetFileName(path),name,StringComparison.OrdinalIgnoreCase)||
   string.Equals(Path.GetFileNameWithoutExtension(path),name,StringComparison.OrdinalIgnoreCase);
 }
 // Only examine a local shortcut with the exact media file name. Never execute it.
 static string RecentFile(string name){
  if(name.Length>240||name=="."||name=="..")return null;
  string dir=Environment.GetFolderPath(Environment.SpecialFolder.Recent);
  if(string.IsNullOrEmpty(dir))return null;
  string result=null;
  foreach(string suffix in VideoPath.IsVideo(name)?new[]{""}:VideoPath.extensions){
   string file=Path.Combine(dir,name+suffix+".lnk");if(!File.Exists(file))continue;
   object link=new ShellLink();try{
    ((System.Runtime.InteropServices.ComTypes.IPersistFile)link).Load(file,0);
    var sb=new StringBuilder(4096);((IPathOnly)link).GetPath(sb,sb.Capacity,IntPtr.Zero,4);
    string target=sb.ToString();
    if(!Matches(target,name)||!Local(target))continue;
    if(result!=null&&!result.Equals(target,StringComparison.OrdinalIgnoreCase))return null;
    result=target;
   }finally{Marshal.ReleaseComObject(link);}
  }
  return result;
 }
 [ComImport,Guid("00021401-0000-0000-C000-000000000046")]class ShellLink{}
 [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IPathOnly{void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder path,int size,IntPtr info,uint flags);}
}

sealed class WindowsPort {
 delegate bool Enumerate(IntPtr h,IntPtr state);
 [DllImport("user32.dll")]static extern bool EnumWindows(Enumerate proc,IntPtr state);
 [DllImport("user32.dll")]static extern bool EnumChildWindows(IntPtr parent,Enumerate proc,IntPtr state);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr hwnd,StringBuilder name,int cap);
 static string Class(IntPtr w){var sb=new StringBuilder(160);GetClassName(w,sb,sb.Capacity);return sb.ToString();}
 // The Win11 media app may render in a top-level ApplicationFrameHost window.
 // Tie it to the specific package's child, not just to any UWP host PID.
 public static IntPtr WindowFor(int contentPid){
  IntPtr selected=IntPtr.Zero,front=View.GetForegroundWindow();
  EnumWindows(delegate(IntPtr h,IntPtr arg){
   if(!View.Usable(h))return true;
   int pid;View.GetWindowThreadProcessId(h,out pid);
   bool found=pid==contentPid;
   if(!found&&Class(h)=="ApplicationFrameWindow"){
    EnumChildWindows(h,delegate(IntPtr c,IntPtr a){
     int child;View.GetWindowThreadProcessId(c,out child);
     if(child==contentPid){found=true;return false;}return true;
    },IntPtr.Zero);
   }
   if(found&&Class(h)!="#32770"){
    if(h==front){selected=h;return false;}
    if(selected==IntPtr.Zero)selected=h;
   }
   return true;
  },IntPtr.Zero);
  return selected;
 }
 GlobalSystemMediaTransportControlsSessionManager manager;
 Session remote;
 int processId;IntPtr window;
 double refresh,meta;
 string title,file;
 double length=-1;
 public static bool Supported(string id,bool movie){
  if(string.IsNullOrEmpty(id))return false;
  return string.Equals(id,movie?"Microsoft.ZuneVideo_8wekyb3d8bbwe!Microsoft.ZuneVideo":"Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic",StringComparison.OrdinalIgnoreCase);
 }
 public static double Position(double pos,double seconds,double age,double speed,bool playing){
  if(double.IsNaN(age)||double.IsInfinity(age)||age<0||age>86400)age=0;
  return Math.Max(0,Math.Min(seconds,pos+(playing?age*speed:0)));
 }
 public Sample Read(Process process,bool movie){
  try{
   if(manager==null){
    var job=GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask();
    if(!job.Wait(800))return null;manager=job.Result;
   }
   double now=Ribbon.Now;
   if(processId!=process.Id||now>=refresh||!View.Usable(window)){
    refresh=now+.85;var prev=window;
    window=WindowFor(process.Id);
    if(processId!=process.Id||prev!=window){processId=process.Id;title=file=null;meta=0;}
    remote=manager.GetSessions().FirstOrDefault(s=>Supported(s.SourceAppUserModelId,movie));
   }
   if(remote==null||window==IntPtr.Zero)return null;
   var info=remote.GetPlaybackInfo();if(info==null)return null;
   if(info.PlaybackType==Windows.Media.MediaPlaybackType.Music)return null;
   bool running=info.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
   if(!running&&info.PlaybackStatus!=GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused)return null;
   var line=remote.GetTimelineProperties();if(line==null)return null;
   double seconds=line.EndTime.TotalSeconds;if(seconds<=0)seconds=line.MaxSeekTime.TotalSeconds;
   if(seconds<=0)return null;
   var age=(DateTimeOffset.UtcNow-line.LastUpdatedTime).TotalSeconds;
   var stamp=Ribbon.Now;
   double rate=info.PlaybackRate??1;if(!(rate>0&&rate<=32))rate=1;
   if(now>=meta||Math.Abs(length-seconds)>.05){
    meta=now+1.25;
    var task=remote.TryGetMediaPropertiesAsync().AsTask();
    if(!task.Wait(450))return null;
    var data=task.Result;
    if(data==null||data.PlaybackType==Windows.Media.MediaPlaybackType.Music){title=null;return null;}
    var name=(data.Title??"").Trim();
    if(name.Length==0)name=Ui.T("Windows 视频","Windows video");
    if(name!=title||Math.Abs(length-seconds)>.05){
     title=name;length=seconds;file=MediaFiles.Resolve(process.Id,title,true);
    }
   }
   if(title==null)return null;
   int pid;View.GetWindowThreadProcessId(window,out pid);
   if(pid==0)return null;
   return new Sample{kind=PlayerKind.Windows,hwnd=window,pid=pid,contentPid=process.Id,
    title=title,path=file,remote=remote,rate=rate,playing=running,duration=seconds,when=stamp,
    canSpeed=info.Controls!=null&&info.Controls.IsPlaybackRateEnabled&&info.Controls.IsPlaybackPositionEnabled&&info.PlaybackRate.HasValue,
    time=Position(line.Position.TotalSeconds,seconds,age,rate,running)};
  }catch{remote=null;manager=null;refresh=0;return null;}
 }
}

