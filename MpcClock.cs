using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Text.RegularExpressions;

[ComImport,Guid("56A868B2-0AD4-11CE-B03A-0020AF0BA770"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
interface IMediaPosition{
 double Duration {get;}
 double CurrentPosition {set;get;}
 double StopTime{get;set;} double PrerollTime{get;set;} double Rate{set;get;}
}
[ComImport, Guid("56A868B1-0AD4-11CE-B03A-0020AF0BA770"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
interface IGraphControl {
 void Run(); void Pause(); void Stop();
 [PreserveSig] int GetState(int timeout, out int state);
}
class MpcClock : IDisposable {
 [DllImport("ole32.dll")]static extern int GetRunningObjectTable(int reserved,out IRunningObjectTable r);
 [DllImport("ole32.dll")]static extern int CreateBindCtx(int reserved,out IBindCtx c);
 public int pid;public IMediaPosition seek;public IGraphControl control;public string graphName;public object graph;
 static void Release(object v){if(v!=null && Marshal.IsComObject(v))Marshal.ReleaseComObject(v);}
 public void Dispose(){
  var g=graph;graph=null;seek=null;control=null;
  if(g!=null&&Marshal.IsComObject(g)){try{Marshal.FinalReleaseComObject(g);}catch{}}
 }
 public static List<MpcClock> Find(int desired=0) {
  IRunningObjectTable r;GetRunningObjectTable(0,out r); IBindCtx c;CreateBindCtx(0,out c);IEnumMoniker e;r.EnumRunning(out e);
  IMoniker[] m=new IMoniker[1];var list=new List<MpcClock>();
  try{while(e.Next(1,m,IntPtr.Zero)==0){object g=null;
   try{string s;m[0].GetDisplayName(c,null,out s);
    var p=Regex.Match(s??"",@"^!FilterGraph [a-fA-F0-9]+ pid ([a-fA-F0-9]+) \(MPC\)$");
    if(!p.Success)continue;
    int id=Convert.ToInt32(p.Groups[1].Value,16);if(desired!=0&&id!=desired)continue;
    using(var proc=Process.GetProcessById(id))if(!proc.ProcessName.Equals("mpc-be64",StringComparison.OrdinalIgnoreCase)&&!proc.ProcessName.Equals("mpc-be",StringComparison.OrdinalIgnoreCase))continue;
    r.GetObject(m[0],out g);
    IMediaPosition seek=(IMediaPosition)g;
    list.Add(new MpcClock{pid=id,graph=g,graphName=s,seek=seek,control=g as IGraphControl});g=null;
   }catch(Exception ex){Debug.WriteLine(ex.Message);}finally{Release(g);Release(m[0]);}
  }}finally{Release(e);Release(c);Release(r);}return list;
 }
 public bool Read(out double t,out double dur,out double rate,out bool running) {
  t=0;dur=0;rate=1;running=false;
  try{int state;
   t=seek.CurrentPosition;dur=seek.Duration;
   try{rate=seek.Rate;}catch{rate=1;}if(rate<=0||rate>32)rate=1;
   running=control!=null&&control.GetState(0,out state)>=0&&state==2;return true;
  }catch{return false;}
 }
}
