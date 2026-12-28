using System;
using System.Diagnostics;
using System.Threading;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
class PortTest {
 static void Assert(bool ok,string message){if(!ok)throw new Exception(message);Console.WriteLine("PASS "+message);}
 static void Unit(){
  var a=new Sample{hwnd=(IntPtr)4,pid=4,time=25,when=100,playing=true,title="movie"};
  var b=new Sample{hwnd=(IntPtr)7,pid=7,time=15,when=100,kind=PlayerKind.Pot,title="movie"};
  var c=new Sample{hwnd=(IntPtr)9,pid=9,time=10,when=100,kind=PlayerKind.Windows,title="movie"};
  var list=new[]{b,c};
  Assert(Playback.Select(a,list,c.hwnd,a.hwnd,100)==c,"foreground Windows video");
  Assert(Playback.Select(a,list,b.hwnd,c.hwnd,100)==b,"foreground Pot");
  Assert(Playback.Select(a,list,a.hwnd,b.hwnd,100)==a,"foreground MPC");
  Assert(Playback.Select(a,list,(IntPtr)1,c.hwnd,100)==c,"hold selection while in panel");
  Assert(Playback.Select(a,list,c.hwnd,c.hwnd,102)==null,"ignore stale clocks");
  Assert(a.Key!=b.Key&&b.Key!=c.Key,"same filename across players kept separate");
  Assert(WindowsPort.Position(55,90,4,1.5,true)==61&&WindowsPort.Position(55,90,4,1.5,false)==55&&WindowsPort.Position(55,56,4,1.5,true)==56,"rate, paused and end boundary");
  Assert(!WindowsPort.Supported("not the media app",false)&&WindowsPort.Supported("Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic",false),"ignore unrelated system media");
  Assert(MediaFiles.PotTitle("abc.mp4 - PotPlayer")=="abc.mp4","PotPlayer display name");
  var clock=new PotTimeline();
  Assert(clock.Update(8,0,true,0)==8&&clock.Update(8,.25,true,0)==8.25,"smooth sparse PotPlayer timestamps");
  clock.Update(8.75,.5,true,0);clock.Update(9.5,1,true,0);
  Assert(clock.Rate==1.5&&clock.Update(9.5,1.25,true,0)==9.875,"estimate speed on old PotPlayer");
  Assert(clock.Update(120,1.5,true,0)==120&&clock.Update(10,2,false,0)==10&&clock.Update(10,2.3,false,0)==10,"seek and pause reset extrapolation");
  Assert(clock.Update(10,3,true,2)==10&&clock.Update(10,3.25,true,2)==10.5,"prefer explicit playback rate");
  var study=new StudySession();study.Capture(a,25,true);
  Assert(study.AtCapture(a)&&!study.Matches(b)&&!study.Matches(c),"never resume a different player");
  Assert(View.Picture(new Rectangle(20,30,1280,800),16/9.0)==new Rectangle(20,70,1280,720),"keep letterbox out of video bounds");
  var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"DanmakuCheck-"+Guid.NewGuid().ToString("N")));
  var xml=Path.Combine(dir.FullName,"影片.danmaku.xml");
  var ass=Path.Combine(dir.FullName,"其他文件.ass");
  var ssa=Path.Combine(dir.FullName,"固定.ssa");
  try{
   File.WriteAllText(xml,"<i><d p=\"5.5,1,25,16777215\">sample</d></i>");
   File.WriteAllText(ass,@"Dialogue: 0,0:00:01.00,0:00:04.00,Default,,0,0,0,,{\move(1280,10,0,10)}scroll");
   File.WriteAllText(ssa,@"Dialogue: 0,0:00:01.00,0:00:04.00,Default,,0,0,0,,{\pos(128,10)}fixed");
   var bound=c.WithFile(Path.Combine(dir.FullName,"影片.mp4"));
   var found=Sources.AutoFind(bound.path);
   Assert(c.path==null&&bound.Key!=c.Key&&found!=null&&found.Items[0].t==5.5,"associate local video and find XML");
   Assert(Sources.Import(ass)[0].text=="scroll"&&Sources.Import(ssa)[0].pin,"manually select ASS and SSA");
   Assert(Sources.AutoFind(Path.Combine(dir.FullName,"别的影片.mp4"))==null,"no previous comments for unrelated video");
  }finally{File.Delete(xml);File.Delete(ass);File.Delete(ssa);dir.Delete();}
 }
 static void Dump(Sample s){
  if(s==null){Console.WriteLine("no sample");return;}
  IntPtr front;bool fs;var view=View.ForWindow(s,s.hwnd,out front,out fs);
  Console.WriteLine(s.kind+" window="+s.hwnd+" pid="+s.pid+" view="+view+" test="+s.title.Contains("PlayerCheck")+" matched="+(s.path!=null&&s.path.EndsWith("PlayerCheck.mp4"))+" sec="+s.Position.ToString("0.00")+" dur="+s.duration+" playing="+s.playing+" rate="+s.rate+" speedControl="+s.canSpeed);
 }
 [STAThread]static int Main(string[] args){
  try{
   View.SetProcessDpiAwarenessContext((IntPtr)(-4));Unit();
   if(args.Length==0)return 0;
   var win=new WindowsPort();using(var pot=new PotPort()){
    foreach(var name in new[]{"Microsoft.Media.Player","PotPlayerMini64","PotPlayerMini"}){
     foreach(var p in Process.GetProcessesByName(name))using(p){
      bool isWin=name.Contains("Microsoft");Func<Sample> read=()=>isWin?win.Read(p,false):pot.Read(p);
      var s=read();Dump(s);
      if(s==null||!s.title.Contains("PlayerCheck"))continue;
      if(!isWin)Console.WriteLine("Pot path via player="+((pot.RequestFile(s.hwnd)??"").EndsWith("PlayerCheck.mp4"))+" speed raw="+PotPort.Query(s.hwnd,0x5015)+" state="+PotPort.Query(s.hwnd,0x5006)+" width="+PotPort.Query(s.hwnd,0x6030)+" height="+PotPort.Query(s.hwnd,0x6031));
      Thread.Sleep(340);var next=read();Dump(next);
      Assert(next!=null&&(!s.playing||next.Position>s.time+.10),"live timestamp");
     }
    }
   }
   return 0;
  }catch(Exception ex){Console.WriteLine(ex);return 1;}
 }
}
