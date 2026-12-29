using System;
using System.Linq;
using System.Reflection;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
class EpisodeTest {
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
 static readonly BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
 static void Click(EpisodeDrawer panel,int hit){
  var r=(Rectangle)typeof(EpisodeDrawer).GetMethod(hit<0?"Button":"Tile",Hidden).Invoke(panel,new object[]{hit});
  var args=new MouseEventArgs(MouseButtons.Left,1,r.Left+r.Width/2,r.Top+r.Height/2,0);
  foreach(string method in new[]{"OnMouseDown","OnMouseUp"})typeof(EpisodeDrawer).GetMethod(method,Hidden).Invoke(panel,new object[]{args});
 }
 static string Add(string dir,string file){var path=Path.Combine(dir,file);File.WriteAllText(path,"");return path;}
 [STAThread] static int Main(string[] args){
  if(args.Length==1&&args[0]=="--mpc-clock"){MpcBridge.Serve();return 0;}
  string dir=Path.Combine(Path.GetTempPath(),"MuBan-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(dir);
  try{
   View.SetProcessDpiAwarenessContext((IntPtr)(-4));Application.EnableVisualStyles();
   string file=Add(dir,"S02E03.测试视频.mp4"),db=Path.Combine(dir,"progress.json");
   Add(dir,"S02E10.mkv");Add(dir,"S02E2.mkv");Add(dir,"S02E2版二.mp4");Add(dir,"S02E05.srt");Add(dir,"S02E04.mp4.downloading");
   var files=Episode.Scan(file);
   Check(string.Join(",",files.Select(f=>f.Number))=="02A,02B,03,10","natural order, editions and video filter");
   var history=new EpisodeHistory(db);
   var media=new Sample{path=file,time=154,duration=900};
   history.Observe(media,10);history.Save();
   history=new EpisodeHistory(db);
   Check(EpisodeHistory.Resume(history.Get(file))==154&&!File.ReadAllText(db).Contains(file),"resume after restart, no plaintext path");
   media.time=897;history.Observe(media,11);
   Check(EpisodeHistory.Resume(history.Get(file))==0,"completed episodes restart");
   for(int i=11;i<52;i++)Add(dir,"S02E"+i+".mp4");
   files=Episode.Scan(file);
   using(var panel=new EpisodeDrawer(history)){
    var area=new Rectangle(0,0,1280,720);
    panel.Populate(area,file,files,"");
    Check(area.Contains(panel.Bounds),"panel fits 720p with pagination");
    if(args.Length==1)using(var bmp=new Bitmap(panel.Width,panel.Height)){
     panel.DrawToBitmap(bmp,panel.ClientRectangle);bmp.Save(args[0],System.Drawing.Imaging.ImageFormat.Png);
    }
    int selected=-1;bool dismissed=false;
    panel.Chosen=(e,t)=>selected=e.Index;panel.Dismiss=()=>dismissed=true;
    Click(panel,-4);Click(panel,0);Check(selected>=5,"next page and select");
    Click(panel,-6);Click(panel,0);Check(selected==0,"locate current page");
    Click(panel,-5);Check(!panel.ResumeEnabled,"resume toggle");
    Click(panel,-2);Check(dismissed,"close button");
   }
   return 0;
  }catch(Exception ex){Console.WriteLine(ex);return 1;}
  finally{
   foreach(var f in Directory.EnumerateFiles(dir))File.Delete(f);
   Directory.Delete(dir);
  }
 }
}
