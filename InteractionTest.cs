using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Threading.Tasks;
using System.Windows.Forms;

class InteractionTest {
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
 static async Task Test(Rectangle area){
  Rectangle band=QuickChoice.GenericZone(area);
  using(var bitmap=new Bitmap(band.Width,band.Height,PixelFormat.Format32bppPArgb))
  using(var g=Graphics.FromImage(bitmap))
  using(var f=new Font("Arial",area.Height/27,FontStyle.Bold,GraphicsUnit.Pixel)){
   g.Clear(Color.FromArgb(23,35,50));
   int y=band.Height/2;
   g.DrawString("Hello",f,Brushes.White,6,y-f.Size/2);
   g.DrawString("middle",f,Brushes.White,band.Width/2-65,y-f.Size/2);
   g.DrawString("world",f,Brushes.White,band.Width-g.MeasureString("world",f).Width-6,y-f.Size/2);
   foreach(int x in new[]{band.Left+35,band.Left+band.Width/2,band.Right-38}){
    var p=new Point(x,band.Top+y+4);
    var cap=await QuickLookup.ReadPoint(bitmap,band,area,p);
    var range=QuickChoice.Pick(new WordMap(cap,area),p,p);
    var term=range==null?"":cap.SelectionText(range[0],range[1]).ToLowerInvariant();
    Check(term==(x==band.Left+35?"hello":x==band.Right-38?"world":"middle"),"OCR "+area.Width+" at "+x+" "+term);
   }
  }
 }
 [STAThread] static int Main(string[] args){
  if(args.Length==1&&args[0]=="--mpc-clock"){MpcBridge.Serve();return 0;}
  try{
   View.SetProcessDpiAwarenessContext((IntPtr)(-4));
   Test(new Rectangle(0,0,2560,1440)).GetAwaiter().GetResult();
   Test(new Rectangle(-3840,240,3840,2160)).GetAwaiter().GetResult();
   var cap=new Caption{English="first last",Screen=true,Width=1920};
   cap.Words.Add(new Caption.Word{Start=0,End=5,Bounds=new RectangleF(300,927,112,40)});
   cap.Words.Add(new Caption.Word{Start=6,End=10,Bounds=new RectangleF(740,927,92,40)});
   var map=new WordMap(cap,new Rectangle(0,0,1920,1080));
   var a=new Point(286,950);var b=new Point(848,950);var gap=new Point(620,950);
   Check(QuickChoice.Pick(map,a,a)[0]==0&&QuickChoice.Pick(map,b,b)[0]==6,"outline hit");
   Check(QuickChoice.Pick(map,b,a)[1]==10,"reverse drag");
   Check(QuickChoice.Pick(map,gap,gap)==null,"empty gap");
   return 0;
  }catch(Exception e){Console.WriteLine(e.Message);return 1;}
 }
}
