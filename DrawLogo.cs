using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
class DrawLogo{
 static void Main(){
 using(var f=File.Create("MuBan.ico"))using(var output=new BinaryWriter(f)){
 int[] sizes={16,24,32,48,64,128,256};output.Write((ushort)0);output.Write((ushort)1);output.Write((ushort)sizes.Length);
 int offset=6+sizes.Length*16;var payload=new MemoryStream();
 foreach(var side in sizes)using(var b=new Bitmap(side,side))using(var g=Graphics.FromImage(b)){
 g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(side/64f,side/64f);
 using(var shape=new GraphicsPath()){
 shape.AddArc(2,2,28,28,180,90);shape.AddArc(34,2,28,28,270,90);shape.AddArc(34,34,28,28,0,90);shape.AddArc(2,34,28,28,90,90);shape.CloseFigure();
 using(var bg=new LinearGradientBrush(new PointF(5,3),new PointF(58,64),Color.FromArgb(30,62,80),Color.FromArgb(9,18,30)))g.FillPath(bg,shape);}
 using(var p=new Pen(Color.FromArgb(103,234,197),5.4f)){p.StartCap=p.EndCap=LineCap.Round;g.DrawLine(p,15,20,35,20);g.DrawLine(p,44,20,49,20);g.DrawLine(p,24,32,49,32);g.DrawLine(p,15,44,28,44);p.Color=Color.White;g.DrawLine(p,37,44,44,44);}
 using(var mem=new MemoryStream()){b.Save(mem,System.Drawing.Imaging.ImageFormat.Png);var a=mem.ToArray();
 output.Write((byte)side);output.Write((byte)side);output.Write((short)0);output.Write((ushort)1);output.Write((ushort)32);output.Write(a.Length);output.Write(offset);
 payload.Write(a,0,a.Length);offset+=a.Length;}}
 output.Write(payload.ToArray());}
 }}
