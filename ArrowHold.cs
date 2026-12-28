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
 readonly IntPtr hook;
 bool down,speedOn,speedTried,restore;
 double started;
 Sample owner;
 IntPtr target;
 double oldRate;

 public ArrowHold(Playback source):this(source,()=>2.0){}
 public ArrowHold(Playback source,Func<double> rate){
  playback=source;selectedRate=rate??(()=>2.0);callback=OnKeyboard;hook=SetWindowsHookEx(WH_KEYBOARD_LL,callback,GetModuleHandle(null),0);
 }
 bool Eligible(){
  var media=playback.latest;if(media==null)return false;
  IntPtr front=View.GetForegroundWindow();if(front==IntPtr.Zero)return false;
  int pid;View.GetWindowThreadProcessId(front,out pid);if(pid!=media.pid)return false;
  if(media.kind!=PlayerKind.Mpc)return media.hwnd==front&&media.canSpeed;
  var name=new StringBuilder(64);GetClassName(front,name,name.Capacity);
  return name.ToString().Equals("MPC-BE",StringComparison.OrdinalIgnoreCase);
 }
 static bool ModifierDown(){
  return (GetAsyncKeyState(VK_CONTROL)&0x8000)!=0||(GetAsyncKeyState(VK_SHIFT)&0x8000)!=0||(GetAsyncKeyState(VK_MENU)&0x8000)!=0;
 }
 IntPtr OnKeyboard(int code,IntPtr wParam,IntPtr lParam){
  if(code<0)return CallNextHookEx(hook,code,wParam,lParam);
  int message=wParam.ToInt32();
  if(message!=WM_KEYDOWN&&message!=WM_KEYUP)return CallNextHookEx(hook,code,wParam,lParam);
  int key=Marshal.ReadInt32(lParam);
  if(key!=VK_RIGHT)return CallNextHookEx(hook,code,wParam,lParam);
  if(message==WM_KEYDOWN){
   if(!down){
    if(ModifierDown()||!Eligible())return CallNextHookEx(hook,code,wParam,lParam);
    down=true;started=Ribbon.Now;restore=false;
    if(!speedOn)speedTried=false;
    var media=playback.latest;target=media==null?IntPtr.Zero:media.hwnd;
   }
   return (IntPtr)1;
  }
  if(!down)return CallNextHookEx(hook,code,wParam,lParam);
  down=false;
  if(speedOn)restore=true;
  else if(Eligible()&&target!=IntPtr.Zero&&IsWindow(target)){
   var media=playback.latest;
   if(media!=null&&media.hwnd==target)queuedSeek=media;
  }
  return (IntPtr)1;
 }
 Sample queuedSeek;
 public void Tick(){
  if(queuedSeek!=null){
   var next=queuedSeek;queuedSeek=null;
   if(View.GetForegroundWindow()==next.hwnd)PlayerControl.Forward(next);
  }
  if(!down&&restore){
   restore=false;if(speedOn){PlayerControl.Rate(owner,oldRate);speedOn=false;}
  }
  if(down&&speedOn&&(!Eligible()||View.GetForegroundWindow()!=target)){
   PlayerControl.Rate(owner,oldRate);speedOn=false;down=false;speedTried=true;
  }
  if(down&&!speedOn&&!speedTried&&Ribbon.Now-started>=HoldDelay){
   speedTried=true;var media=playback.latest;
   if(media!=null&&Eligible()&&media.playing&&media.hwnd==target){
    oldRate=media.rate>0?media.rate:1.0;owner=media;
    double targetRate=selectedRate();if(double.IsNaN(targetRate)||targetRate<.125||targetRate>4.0)targetRate=DefaultRate;
    if(PlayerControl.Rate(owner,targetRate))speedOn=true;
   }
  }
 }
 public void Dispose(){
  if(hook!=IntPtr.Zero)UnhookWindowsHookEx(hook);
  if(speedOn)PlayerControl.Rate(owner,oldRate);
  speedOn=false;restore=false;down=false;
 }
}
sealed class ArrowSpeedDialog:StudyBase {
 NumericUpDown value;
 public int SpeedPercent{get{return (int)Math.Round(value.Value*100m);}}
 public ArrowSpeedDialog(int current):base("幕伴 MuBan · 长按倍速",Screen.PrimaryScreen.WorkingArea,420,250){
  L(20,14,380,30,"长按右箭头倍速",19,true);
  L(20,52,380,42,"只影响按住右箭头时的临时播放速度，松开后恢复原速度。",12);
  L(20,104,90,30,"倍速",14,true);
  value=new NumericUpDown{
   Bounds=R(112,104,128,34),Minimum=1.00m,Maximum=4.00m,DecimalPlaces=2,Increment=.05m,
   Value=Math.Max(1.00m,Math.Min(4.00m,current/100m)),Font=Theme.F(16,false),BackColor=Theme.Paper,ForeColor=Theme.Main,
   BorderStyle=BorderStyle.FixedSingle,TextAlign=HorizontalAlignment.Right
  };
  Controls.Add(value);L(248,104,40,30,"×",18,true);
  L(20,146,380,28,"例如 1.25、1.5、2、2.5、3。",12);
  B(210,190,86,36,"取消",Close);
  B(306,190,94,36,"保存",Save,true);
 }
 void Save(){DialogResult=DialogResult.OK;Close();}
}
