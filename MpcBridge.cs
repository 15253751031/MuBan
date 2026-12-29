using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// A player may disconnect mid-call. Keep the DirectShow proxy, reads and
// rate changes on one thread in a short-lived, private pipe worker.
sealed class MpcBridge : IDisposable {
 static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
 Process child;
 double retry;
 [DllImport("kernel32.dll")]static extern uint SetErrorMode(uint mode);
 public static void Serve(){
  SetErrorMode(0x0001|0x0002|0x8000);
  using(var input=new StreamReader(Console.OpenStandardInput()))
  using(var output=new StreamWriter(Console.OpenStandardOutput())){
   output.AutoFlush=true;
   string line;
   while((line=input.ReadLine())!=null){
    string answer="-";
    try{
     var fields=line.Split(' ');
     int pid=int.Parse(fields[0],Inv);
     double rate=double.Parse(fields[1],Inv);
     if(pid>0&&rate>=0&&rate<=32){
      var clocks=MpcClock.Find(pid);
      try{
       foreach(var clock in clocks){
        double t,d,r;bool on;
        if(!clock.Read(out t,out d,out r,out on)||!(d>0))continue;
        bool applied=rate==0;
        if(rate>0&&Math.Abs(r-rate)<.03)applied=true;
        else if(rate>0)try{clock.seek.Rate=rate;r=clock.seek.Rate;applied=Math.Abs(r-rate)<.03;}catch{}
        answer=string.Format(Inv,"{0:R} {1:R} {2:R} {3} {4}",t,d,r,on?1:0,applied?1:0);
        break;
       }
      }finally{foreach(var clock in clocks)clock.Dispose();}
     }
    }catch{}
    output.WriteLine(answer);
   }
  }
 }
 public bool Exchange(int pid,double requested,out Sample state,out bool applied){
  state=null;applied=false;
  if(Ribbon.Now<retry)return false;
  try{
   if(child==null||child.HasExited){
    Dispose();
    child=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--mpc-clock"){
     UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true});
   }
   child.StandardInput.WriteLine(pid.ToString(Inv)+" "+requested.ToString("R",Inv));
   child.StandardInput.Flush();
   var read=child.StandardOutput.ReadLineAsync();
   if(!read.Wait(1800)||read.Result==null)throw new IOException();
   if(read.Result=="-")return false;
   var a=read.Result.Split(' ');
   var s=new Sample{pid=pid,time=double.Parse(a[0],Inv),duration=double.Parse(a[1],Inv),
    rate=double.Parse(a[2],Inv),playing=a[3]=="1",when=Ribbon.Now};
   if(!(s.time>=0&&s.time<1e9&&s.duration>0&&s.duration<1e9&&s.rate>0&&s.rate<=32))return false;
   applied=a[4]=="1";state=s;return true;
  }catch{Dispose();retry=Ribbon.Now+.4;return false;}
 }
 public void Dispose(){
  var p=child;child=null;
  if(p==null)return;
  try{p.StandardInput.Close();if(!p.WaitForExit(250))p.Kill();}catch{}
  p.Dispose();
 }
}
