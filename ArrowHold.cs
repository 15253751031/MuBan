using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

// Makes Right Arrow in MPC-BE behave like a media remote:
// a tap seeks forward, while holding it temporarily plays at 2x.
sealed class ArrowHold : IDisposable {
 const int WH_KEYBOARD_LL=13,WM_KEYDOWN=0x100,WM_KEYUP=0x101,VK_RIGHT=0x27;
 const int VK_SHIFT=0x10,VK_CONTROL=0x11,VK_MENU=0x12;
 const double HoldDelay=.32, DefaultRate=2.0;
 delegate IntPtr HookProc(int code,IntPtr wParam,IntPtr lParam);
 [DllImport("user32.dll")]static extern IntPtr SetWindowsHookEx(int hook,HookProc callback,IntPtr module,uint thread);
 [DllImport("user32.dll")]static extern bool UnhookWindowsHookEx(IntPtr hook);
 [DllImport("user32.dll")]static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr wParam,IntPtr lParam);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr hwnd,StringBuilder name,int count);
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 [DllImport("user32.dll")]static extern bool IsWindow(IntPtr hwnd);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern IntPtr GetModuleHandle(string name);
 readonly Playback playback;
 readonly Func<double> selectedRate;
 readonly HookProc callback;
 [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
 [DllImport("user32.dll")] static extern bool PostThreadMessage(uint id,uint msg,IntPtr w,IntPtr l);
 readonly System.Threading.Thread thread;
 volatile uint threadId;
 volatile bool closed;
 volatile Sample snapshot;
 readonly object gate=new object();
 IntPtr hook;
 bool down,held;
 Sample target,queuedSeek,owner;
 double started,oldRate,nextTry,lastEligible,lastRelease;
 Sample previous;
 public ArrowHold(Playback source):this(source,()=>2.0){}
 public ArrowHold(Playback source,Func<double> rate){
  playback=source;selectedRate=rate??(()=>2.0);callback=OnKeyboard;
  // Low-level hooks are silently removed if their message pump blocks on
  // UI work such as parsing a large XML or drawing the first frame.
  thread=new System.Threading.Thread(Pump){IsBackground=true,Name="MuBan right arrow"};
  thread.SetApartmentState(System.Threading.ApartmentState.STA);thread.Start();
 }
 void Pump(){
  try{
   using(var window=new Control()){
    var handle=window.Handle;
    threadId=GetCurrentThreadId();
    hook=SetWindowsHookEx(WH_KEYBOARD_LL,callback,GetModuleHandle(null),0);
    if(!closed&&hook!=IntPtr.Zero)Application.Run();
   }
  }finally{if(hook!=IntPtr.Zero)UnhookWindowsHookEx(hook);threadId=0;}
 }
 static bool Same(Sample a,Sample b){
  return a!=null&&b!=null&&a.pid==b.pid&&a.hwnd==b.hwnd&&a.kind==b.kind&&a.title==b.title;
 }
 static bool Eligible(Sample media){
  if(media==null||Ribbon.Now-media.when>1.2)return false;
  IntPtr front=View.GetForegroundWindow();
  if(front==IntPtr.Zero)return false;
  int pid;View.GetWindowThreadProcessId(front,out pid);if(pid!=media.pid)return false;
  if(media.kind!=PlayerKind.Mpc)return media.hwnd==front&&media.canSpeed;
  if(front==media.hwnd)return true;
  IntPtr player;bool full;
  return !View.ForWindow(media,front,out player,out full).IsEmpty&&full;
 }
 static bool ModifierDown(){
  return (GetAsyncKeyState(VK_CONTROL)&0x8000)!=0||(GetAsyncKeyState(VK_SHIFT)&0x8000)!=0||(GetAsyncKeyState(VK_MENU)&0x8000)!=0;
 }
 IntPtr OnKeyboard(int code,IntPtr wParam,IntPtr lParam){
  if(code==0&&!closed&&lParam!=IntPtr.Zero&&Marshal.ReadInt32(lParam)==VK_RIGHT){
   try{
    int message=wParam.ToInt32();
    lock(gate){
     if(message==WM_KEYDOWN){
      if(down)return (IntPtr)1;
      var media=snapshot;
      if(!ModifierDown()&&Eligible(media)){
       down=true;held=false;started=lastEligible=Ribbon.Now;nextTry=0;target=media;
       return (IntPtr)1;
      }
     }else if((message==WM_KEYUP||message==0x105)&&down){
      down=false;
      if(!held&&Ribbon.Now-started<HoldDelay&&Same(target,snapshot)&&Eligible(snapshot))queuedSeek=target;
      return (IntPtr)1;
     }
    }
   }catch{}
  }
  return CallNextHookEx(hook,code,wParam,lParam);
 }
 bool Change(Sample s,double rate){
  try{return s.kind==PlayerKind.Mpc?playback.SetPlayerRate(s,rate):PlayerControl.Rate(s,rate);}
  catch{return false;}
 }
 void Restore(){
  if(owner==null)return;
  previous=owner;lastRelease=Ribbon.Now;
  Change(owner,oldRate);owner=null;
 }
 public void Tick(){
  if(closed)return;
  var media=playback.latest;snapshot=media;double now=Ribbon.Now;
  Sample seek,press;bool accelerate;
  lock(gate){
   seek=queuedSeek;queuedSeek=null;
   // This hook consumes Right. Windows may never set its async state.
   // Only a real key-up, modifier or focus/session change ends a press.
   if(down&&ModifierDown())down=false;
   if(down){
    if(Same(media,target)&&Eligible(media))lastEligible=now;
    else if(media!=null||now-lastEligible>.5)down=false;
   }
   press=down?target:null;
   accelerate=down&&now-started>=HoldDelay;
   if(accelerate)held=true;
  }
  if(owner!=null&&(!accelerate||!Same(owner,press)))Restore();
  if(seek!=null&&Same(seek,media)&&Eligible(media))PlayerControl.Forward(media);
  if(!accelerate||!Same(press,media)||!media.playing||now<nextTry)return;
  double rate=selectedRate();if(!(rate>=.125&&rate<=4))rate=DefaultRate;
  if(owner!=null&&(media.kind==PlayerKind.Mpc||Math.Abs(media.rate-rate)<.03))return;
  if(owner==null&&!(Same(previous,media)&&now-lastRelease<.45))
   oldRate=media.rate>0?media.rate:1;
  nextTry=now+.4;
  if(Math.Abs(media.rate-rate)<.03&&owner==null)return;
  if(Change(media,rate))owner=media;
 }
 public void Dispose(){
  if(closed)return;closed=true;
  if(threadId!=0)PostThreadMessage(threadId,0x12,IntPtr.Zero,IntPtr.Zero);
  Restore();thread.Join(350);
 }
}
sealed class ArrowSpeedDialog:StudyBase {
 NumericUpDown value;
 public int SpeedPercent{get{return (int)Math.Round(value.Value*100m);}}
 public ArrowSpeedDialog(int current):base(Ui.T("幕伴 MuBan · 长按倍速","MuBan · Hold speed"),Screen.PrimaryScreen.WorkingArea,420,250){
  L(20,14,380,30,Ui.T("长按右箭头倍速","Hold the right arrow"),19,true);
  L(20,52,380,42,Ui.T("只影响按住右箭头时的临时播放速度，松开后恢复原速度。","Hold → to use this speed. Release to return to your previous speed."),12);
  L(20,104,90,30,Ui.T("倍速","Speed"),14,true);
  value=new NumericUpDown{
   Bounds=R(112,104,128,34),Minimum=1.00m,Maximum=4.00m,DecimalPlaces=2,Increment=.05m,
   Value=Math.Max(1.00m,Math.Min(4.00m,current/100m)),Font=Theme.F(16,false),BackColor=Theme.Paper,ForeColor=Theme.Main,
   BorderStyle=BorderStyle.FixedSingle,TextAlign=HorizontalAlignment.Right
  };
  Controls.Add(value);L(248,104,40,30,"×",18,true);
  L(20,146,380,28,Ui.T("例如 1.25、1.5、2、2.5、3。","Examples include 1.25, 1.5, 2, 2.5 and 3."),12);
  B(210,190,86,36,Ui.T("取消","Cancel"),Close);
  B(306,190,94,36,Ui.T("保存","Save"),Save,true);
 }
 void Save(){DialogResult=DialogResult.OK;Close();}
}
