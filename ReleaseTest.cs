using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Reflection;
class ReleaseTest {
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
 static void Render(Control parent,Bitmap img,int x,int y){foreach(Control c in parent.Controls){var r=c.Bounds;r.Offset(x,y);c.DrawToBitmap(img,r);Render(c,img,r.X,r.Y);}}
 static void Layout(Control parent){
  foreach(Control c in parent.Controls){
   if(!parent.ClientRectangle.Contains(c.Bounds))throw new Exception("Clipped: "+c.Text);
   foreach(Control other in parent.Controls)
    if(other!=c&&other.Bounds.IntersectsWith(c.Bounds))throw new Exception("Overlap: "+c.Text+" / "+other.Text);
   Layout(c);
  }
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,uint relation);
 static bool Above(IntPtr a,IntPtr b){
  for(int i=0;i<1024&&b!=IntPtr.Zero;i++){b=GetWindow(b,3);if(b==a)return true;}
  return false;
 }
 sealed class Dummy:Form{
  public Dummy(){ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;FormBorderStyle=FormBorderStyle.None;Bounds=new Rectangle(-28000,-28000,620,360);}
  protected override bool ShowWithoutActivation{get{return true;}}
 }
 static void Background(){
  using(var video=new Dummy())using(var other=new Dummy())using(var overlay=new LayerWindow()){
   var fg=View.GetForegroundWindow();
   video.Show();other.Show();
   var media=new Sample{hwnd=video.Handle,pid=System.Diagnostics.Process.GetCurrentProcess().Id};
   IntPtr player;bool full;
   Check(View.Active(media,out player,out full).IsEmpty,"no background word capture");
   var area=View.VisibleVideo(media,IntPtr.Zero,out player,out full);
   Check(!area.IsEmpty&&player==video.Handle,"background video visible");
   overlay.Place(area,player);
   Check(overlay.AbovePlayer&&Above(other.Handle,overlay.Handle),"other window covers overlay and video");
   video.TopMost=true;overlay.Place(area,player);
   Check(overlay.AbovePlayer,"follow topmost video");
   video.TopMost=false;other.TopMost=true;overlay.Place(area,player);
   Check(overlay.AbovePlayer&&Above(other.Handle,overlay.Handle),"return to normal z-order");
   Check(fg==View.GetForegroundWindow(),"no focus theft");
   video.Hide();
   Check(View.VisibleVideo(media,video.Handle,out player,out full).IsEmpty,"hidden video has no overlay");
  }
 }
 [STAThread] static int Main(string[] args){
  try{
   View.SetProcessDpiAwarenessContext((IntPtr)(-4));Application.EnableVisualStyles();
   Check(Assembly.GetExecutingAssembly().GetManifestResourceNames().OrderBy(n=>n).SequenceEqual(new[]{"lex","license"}),"only dictionary and license embedded");
   Check(Lexicon.Explain("apple").Contains("苹果"),"offline lookup");
   string xml=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".xml");
   try{
    File.WriteAllText(xml,"<i><d p=\"-1,1,25,0\">a</d><d p=\"NaN,1,25,0\">b</d><d p=\"2,9,25,0\">bad</d><d p=\"2,1,25,0\">c</d><d p=\"1,5,25,0\">d</d></i>");
    var rows=Sources.Import(xml);
    Check(rows.Count==2&&rows[0].pin&&rows[1].text=="c","valid XML rows sorted, invalid skipped");
    File.WriteAllText(xml,"<!DOCTYPE i><i/>");
    bool rejected=false;try{Sources.Import(xml);}catch{rejected=true;}Check(rejected,"reject DTD");
   }finally{File.Delete(xml);}
   using(var layer=new LayerWindow())using(var ribbon=new Ribbon(layer.Handle)){
    ribbon.Layout(new System.Collections.Generic.List<Item>{new Item(1,0xffffff,"sample",false)},new Options{density=100},1280,720);
    ribbon.Sync(2,1);Check(ribbon.Visible==1,"render overlay");
    ribbon.Sync(2,0);ribbon.Sync(3,2);ribbon.Sync(60,1);
    Check(ribbon.Visible==0,"pause, double speed and seek");
   }
   Background();
   foreach(float scale in new[]{.85f,1f,1.25f,1.35f}){
    using(var panel=new Settings(scale)){
     Layout(panel);
     if(scale==1f&&args.Length==1){
      using(var img=new Bitmap(panel.ClientSize.Width,panel.ClientSize.Height)){
       using(var g=Graphics.FromImage(img))g.Clear(panel.BackColor);
       Render(panel,img,0,0);
       img.Save(args[0],System.Drawing.Imaging.ImageFormat.Png);
      }
     }
     Check(panel.FormBorderStyle==FormBorderStyle.Sizable&&panel.MaximizeBox,"resizable panel");
     var original=panel.ClientSize;
     foreach(var size in new[]{new Size(660,490),new Size(960,720),new Size(1500,840),new Size(720,980),new Size(2560,1380),original}){
      panel.ClientSize=size;Layout(panel);
     }
    }
   }
   Check(true,"main panel bounds at four scales and repeated resizes");return 0;
  }catch(Exception ex){Console.WriteLine(ex);return 1;}
 }
}


