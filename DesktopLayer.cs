using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Diagnostics;

// Win32 DirectComposition. A visual is created only once for each moving comment.
// Windows animates its position without any callbacks from the video renderer.
[StructLayout(LayoutKind.Sequential)]
struct FrameStats { public long last; public uint num,den; public long now,freq,next; }
[ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("c37ea93a-e7aa-450d-b16f-9746cb0407f3")]
interface IDcDevice {
 void Commit();void WaitForCommitCompletion();void GetFrameStatistics(out FrameStats stats);
 void CreateTargetForHwnd(IntPtr hwnd,int top,out IDcTarget target);
 void CreateVisual(out IDcVisual visual);
 void CreateSurface(uint w,uint h,int format,int alpha,out IDcSurface surface);
 void VirtualSurface();void SurfaceHandle();void SurfaceWindow();void Translate();void Scale();void Rotate();void Skew();void Matrix();void TransformGroup();
 void Translate3();void Scale3();void Rotate3();void Matrix3();void TransformGroup3();void EffectGroup();void RectangleClip();
 void CreateAnimation(out IDcAnimation anim);
}
[ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("eacdd04c-117e-4e17-88f4-d1b12b0e3d89")]
interface IDcTarget {void SetRoot(IDcVisual v);}
[ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("4d93059d-097b-4651-9a60-f0f25116e2f3")]
interface IDcVisual {
 void AnimateX(IDcAnimation a);void X(float x);void AnimateY(IDcAnimation a);void Y(float y);
 void Transform();void Matrix();void TransformParent();void Effect();void Interpolation(int mode);void Border(int mode);
 void Clip();void ClipRect();void Content([MarshalAs(UnmanagedType.IUnknown)]object content);
 void Add(IDcVisual v,int above,IDcVisual relative);void Remove(IDcVisual v);void RemoveAll();
}
[ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("bb8a4953-2c99-4f5a-96f5-4819027fa3ac")]
interface IDcSurface {
 void BeginDraw(IntPtr r,ref Guid iid,out IntPtr item,out Point offset);void EndDraw();
}
[ComImport,InterfaceType(ComInterfaceType.InterfaceIsIUnknown),Guid("cbfd91d9-51b2-45e4-b3de-d19ccfb863c5")]
interface IDcAnimation {
 void Reset();void Absolute(long ticks);void AddCubic(double t,float c0,float c1,float c2,float c3);
 void Sine();void Repeat();void End(double t,float value);
}
sealed class DesktopLayer:IDisposable {
 [DllImport("d3d11.dll")]static extern int D3D11CreateDevice(IntPtr adapter,uint driver,IntPtr module,uint flags,IntPtr levels,uint count,uint sdk,out IntPtr device,out uint feature,out IntPtr context);
 [DllImport("dcomp.dll")]static extern int DCompositionCreateDevice(IntPtr dxgi,ref Guid iid,out IDcDevice d);
 [StructLayout(LayoutKind.Sequential)]struct Box{public int left,top,front,right,bottom,back;}
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]delegate void UpdateSubresource(IntPtr ctx,IntPtr target,uint sub,ref Box b,IntPtr data,uint stride,uint depth);
 IDcDevice dev; IDcTarget target; IDcVisual root; IntPtr d3d,ctx;UpdateSubresource update;
 public static void Free(object o){if(o!=null&&Marshal.IsComObject(o))Marshal.ReleaseComObject(o);}
 static IntPtr Query(IntPtr obj,string iid){IntPtr p;Guid i=new Guid(iid);Marshal.ThrowExceptionForHR(Marshal.QueryInterface(obj,ref i,out p));return p;}
 public DesktopLayer(IntPtr window){
  uint feature;
  int hr=D3D11CreateDevice(IntPtr.Zero,1,IntPtr.Zero,0x20,IntPtr.Zero,0,7,out d3d,out feature,out ctx);
  Marshal.ThrowExceptionForHR(hr);
  // ID3D11DeviceContext::UpdateSubresource (D3D11.h).
  IntPtr fn=Marshal.ReadIntPtr(Marshal.ReadIntPtr(ctx),48*IntPtr.Size);
  update=(UpdateSubresource)Marshal.GetDelegateForFunctionPointer(fn,typeof(UpdateSubresource));
  IntPtr dxgi=Query(d3d,"54ec77fa-1377-44e6-8c32-88fd5f44c84c");
  try{var id=typeof(IDcDevice).GUID;Marshal.ThrowExceptionForHR(DCompositionCreateDevice(dxgi,ref id,out dev));}
  finally{Marshal.Release(dxgi);}
  dev.CreateTargetForHwnd(window,1,out target);dev.CreateVisual(out root);target.SetRoot(root);dev.Commit();
 }
 public FrameStats Stats(){FrameStats fs;dev.GetFrameStatistics(out fs);return fs;}
 public void Commit(){dev.Commit();}
 public void Wait(){dev.WaitForCommitCompletion();}
 public IDcVisual Sprite(Bitmap bitmap,float y){
  IDcSurface surf;dev.CreateSurface((uint)bitmap.Width,(uint)bitmap.Height,87,1,out surf);
  try{
   IntPtr surface;Point ofs;
   Guid iid=new Guid("cafcb56c-6ac3-4889-bf47-9e23bbd260ec");
   surf.BeginDraw(IntPtr.Zero,ref iid,out surface,out ofs);
   try{
    var box=new Box{left=ofs.X,top=ofs.Y,right=ofs.X+bitmap.Width,bottom=ofs.Y+bitmap.Height,back=1};
    IntPtr texture=Query(surface,"dc8e63f3-d12b-4952-b47b-5e45026a862d");
    try{
     var bits=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
     try{update(ctx,texture,0,ref box,bits.Scan0,(uint)bits.Stride,0);}
     finally{bitmap.UnlockBits(bits);}
    }finally{Marshal.Release(texture);}
   }finally{Marshal.Release(surface);surf.EndDraw();}
   IDcVisual v;dev.CreateVisual(out v);v.Content(surf);v.Interpolation(1);v.Y(y);root.Add(v,1,null);return v;
  }finally{Free(surf);}
 }
 public void Travel(IDcVisual v,float x,float speed,double duration){
  if(speed==0||duration<.002){v.X(x);return;}
  IDcAnimation a;dev.CreateAnimation(out a);
  try{a.AddCubic(0,x,-speed,0,0);a.End(duration,x-speed*(float)duration);v.AnimateX(a);}
  finally{Free(a);}
 }
 public void Remove(IDcVisual v){root.Remove(v);Free(v);}
 public void Dispose(){
  if(dev==null)return;
  try{root.RemoveAll();target.SetRoot(null);dev.Commit();}catch{}
  Free(root);Free(target);Free(dev);dev=null;
  if(ctx!=IntPtr.Zero)Marshal.Release(ctx);if(d3d!=IntPtr.Zero)Marshal.Release(d3d);
 }
}
sealed class LayerWindow:Form{
 [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr w,uint key,byte a,int flags);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int cx,int cy,uint flags);
 const int WS_EX_NOACTIVATE=0x08000000, WS_EX_NOREDIRECTIONBITMAP=0x00200000, WS_EX_LAYERED=0x80000,WS_EX_TRANSPARENT=32;
 public LayerWindow(){FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;SetStyle(ControlStyles.Opaque,true);}
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=WS_EX_NOACTIVATE|WS_EX_TRANSPARENT|WS_EX_NOREDIRECTIONBITMAP|WS_EX_LAYERED|0x80;return cp;}}
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);SetLayeredWindowAttributes(Handle,0,255,2);}
 protected override void OnPaint(PaintEventArgs e){}
 protected override void OnPaintBackground(PaintEventArgs e){}
 protected override void WndProc(ref Message m){if(m.Msg==0x84){m.Result=(IntPtr)(-1);return;}if(m.Msg==0x21){m.Result=(IntPtr)3;return;}base.WndProc(ref m);}
 [DllImport("user32.dll")]static extern IntPtr GetTopWindow(IntPtr parent);
 [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr window,uint relation);
 const uint GW_HWNDNEXT=2, SWP_NOSIZE=1, SWP_NOMOVE=2, SWP_NOACTIVATE=16, SWP_NOOWNERZORDER=512;
 IntPtr lastPlayer;
 double nextCheck;
 public bool AbovePlayer {get;private set;}
 // Entering fullscreen promotes MPC-BE into the same topmost band as this form.
 // Check the order of these two windows only. Never activate or move the player.
 bool InFrontOf(IntPtr player){
  var overlay=Handle;
  var w=GetTopWindow(IntPtr.Zero);
  for(int i=0;i<512&&w!=IntPtr.Zero;i++,w=GetWindow(w,GW_HWNDNEXT)){
   if(w==overlay)return true;
   if(w==player)return false;
  }
  return false;
 }
 public void Place(Rectangle rc,IntPtr player){
  bool moving=Bounds!=rc, opening=!Visible;
  if(moving)Bounds=rc;
  if(opening)Show();
  var now=Ribbon.Now;
  if(!opening&&!moving&&player==lastPlayer&&now<nextCheck)return;
  lastPlayer=player;
  nextCheck=now+.20;
  AbovePlayer=InFrontOf(player);
  if(opening||!AbovePlayer){
   SetWindowPos(Handle,(IntPtr)(-1),0,0,0,0,SWP_NOACTIVATE|SWP_NOOWNERZORDER|SWP_NOMOVE|SWP_NOSIZE);
   AbovePlayer=InFrontOf(player);
  }
 }
}

