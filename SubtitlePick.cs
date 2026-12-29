using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed class WordMap {
 public readonly Caption Text;
 public readonly Rectangle Area;
 public readonly List<RectangleF> Boxes=new List<RectangleF>();
 public readonly List<Caption.Glyph> Glyphs=new List<Caption.Glyph>();
 public WordMap(Caption text,Rectangle viewport){
  Text=text;
  var picture=View.Picture(viewport,text.Width/1080d);
  var sx=picture.Width/(float)text.Width;var sy=picture.Height/1080f;
  var union=RectangleF.Empty;
  foreach(var w in text.Words){
   var r=w.Bounds;
   // Screen OCR already returns desktop coordinates in physical pixels.
   var b=text.Screen?r:new RectangleF(picture.X+r.X*sx,picture.Y+r.Y*sy,r.Width*sx,r.Height*sy);
   Boxes.Add(b);union=union.IsEmpty?b:RectangleF.Union(union,b);
  }
  var area=Rectangle.Ceiling(union);area.Inflate(10,10);
  Area=text.Screen?area:Rectangle.Intersect(area,picture);
  for(int i=0;i<Boxes.Count;i++){var b=Boxes[i];b.Offset(-Area.X,-Area.Y);Boxes[i]=b;}
  foreach(var glyph in text.Glyphs){
   var b=text.Screen?glyph.Bounds:new RectangleF(picture.X+glyph.Bounds.X*sx,picture.Y+glyph.Bounds.Y*sy,glyph.Bounds.Width*sx,glyph.Bounds.Height*sy);
   b.Offset(-Area.X,-Area.Y);
   Glyphs.Add(new Caption.Glyph{Index=glyph.Index,Value=glyph.Value,Bounds=b});
  }
 }
 public Caption.Glyph GlyphAt(PointF p,bool dragging){
  Caption.Glyph nearest=null;double best=double.MaxValue;
  foreach(var glyph in Glyphs){
   var r=glyph.Bounds;
   float dx=Math.Max(0,Math.Max(r.Left-p.X,p.X-r.Right));
   float dy=Math.Max(0,Math.Max(r.Top-p.Y,p.Y-r.Bottom));
   if(!dragging&&(dx>7||dy>7))continue;
   double dist=dx*dx+dy*dy*4;
   if(dist<best){best=dist;nearest=glyph;}
  }
  return nearest;
 }
 public int Hit(PointF p,bool dragging){
  int index=-1;double nearest=double.MaxValue;
  for(int i=0;i<Boxes.Count;i++){
   var r=Boxes[i];
   float dx=Math.Max(0,Math.Max(r.Left-p.X,p.X-r.Right));
   float dy=Math.Max(0,Math.Max(r.Top-p.Y,p.Y-r.Bottom));
   // OCR boxes cover ink, not the outline or punctuation at line ends.
   // Expand outward only; a large gap between words must remain unclickable.
   if(!dragging){
    float edge=Math.Min(26,Math.Max(9,r.Height*.48f));
    bool outer=(i==0&&p.X<r.Left)||(i==Boxes.Count-1&&p.X>r.Right);
    if(dx>(outer?edge:9)||dy>Math.Max(9,Math.Min(16,r.Height*.25f)))continue;
   }
   double dist=dx*dx+dy*dy*4;
   if(dist<nearest){nearest=dist;index=i;}
  }
  return index;
 }
 public int[] Range(int a,int b){
  int first=Text.Words[Math.Min(a,b)].Start;
  return new[]{first,Text.Words[Math.Max(a,b)].End-first};
 }
}
sealed class SubtitlePick:Form {
 public readonly WordMap Map;
 readonly Action<int,int> pick;
 int hover=-1,anchor=-1,edge,selStart=-1,selEnd=-1;
 [StructLayout(LayoutKind.Sequential, Pack=1)]struct Blend {public byte op,flags,opacity,mode;}
 [DllImport("user32.dll")]static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dst,ref Point pos,ref Size size,IntPtr src,ref Point origin,int key,ref Blend blend,uint flags);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int cx,int cy,uint flags);
 [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
 [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr item);
 [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr item);
 protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x08000000|0x80000|0x80;return cp;}}
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override void WndProc(ref Message m){
  if(m.Msg==0x21){m.Result=(IntPtr)3;return;}
  base.WndProc(ref m);
 }
 public SubtitlePick(WordMap map,Action<int,int> action){
  Map=map;pick=action;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;
  FormBorderStyle=FormBorderStyle.None;AutoScaleMode=AutoScaleMode.None;Bounds=map.Area;
  Cursor=Cursors.Hand;SetStyle(ControlStyles.Opaque,true);
 }
 public void RaiseTop(){
  if(IsHandleCreated&&Visible)SetWindowPos(Handle,(IntPtr)(-1),0,0,0,0,0x0001|0x0002|0x0010|0x0200);
 }
 protected override void OnPaintBackground(PaintEventArgs e){}
 protected override void OnPaint(PaintEventArgs e){}
 public void Mark(int start,int length){
  int end=start+length;
  if(length>0&&start>=0&&start<Map.Text.English.Length){
   selStart=start;selEnd=Math.Min(Map.Text.English.Length,end);
  }else{selStart=-1;selEnd=-1;}
  edge=0;anchor=-1;Render();
 }
 int FirstSelectedGlyph(){
  foreach(var glyph in Map.Glyphs)if(glyph.Index>=selStart&&glyph.Index<selEnd)return glyph.Index;
  return -1;
 }
 int LastSelectedGlyph(){
  int found=-1;foreach(var glyph in Map.Glyphs)if(glyph.Index>=selStart&&glyph.Index<selEnd)found=glyph.Index;return found;
 }
 RectangleF HandleRect(int which){
  if(selStart<0||selEnd<=selStart||Map.Glyphs.Count==0)return RectangleF.Empty;
  Caption.Glyph glyph=null;
  if(which==1){foreach(var item in Map.Glyphs)if(item.Index>=selStart&&item.Index<selEnd){glyph=item;break;}}
  else{foreach(var item in Map.Glyphs)if(item.Index>=selStart&&item.Index<selEnd)glyph=item;}
  if(glyph==null)return RectangleF.Empty;
  var b=glyph.Bounds;
  float cx=which==1?Math.Max(9,b.Left-3):Math.Min(Map.Area.Width-9,b.Right+3);
  float cy=b.Top+b.Height/2;
  return new RectangleF(cx-9,cy-9,18,18);
 }
 int HandleAt(Point p){
  if(selStart<0||selEnd<=selStart)return 0;
  if(HandleRect(1).Contains(p))return 1;
  if(HandleRect(2).Contains(p))return 2;
  return 0;
 }
 void SetWordRange(int a,int b){
  int lo=Math.Min(a,b),hi=Math.Max(a,b);
  selStart=Map.Text.Words[lo].Start;selEnd=Map.Text.Words[hi].End;
 }
 protected override void OnMouseDown(MouseEventArgs e){
  base.OnMouseDown(e);
  if(e.Button!=MouseButtons.Left)return;
  int handle=HandleAt(e.Location);
  if(handle!=0){edge=handle;anchor=-1;Capture=true;Render();return;}
  edge=0;anchor=Map.Hit(e.Location,false);
  if(anchor<0)return;
  Capture=true;hover=anchor;SetWordRange(anchor,anchor);Render();
 }
 protected override void OnMouseMove(MouseEventArgs e){
  base.OnMouseMove(e);
  if(edge!=0){
   var glyph=Map.GlyphAt(e.Location,true);
   if(glyph!=null){
    if(edge==1){
     int last=LastSelectedGlyph();
     if(last>=0)selStart=Math.Min(glyph.Index,last);
    }else{
     int first=FirstSelectedGlyph();
     if(first>=0)selEnd=Math.Max(glyph.Index+1,first+1);
    }
    Render();
   }
   return;
  }
  int h=Map.Hit(e.Location,anchor>=0);
  int handle=anchor<0?HandleAt(e.Location):0;
  Cursor=handle!=0?Cursors.SizeWE:Cursors.Hand;
  if(hover==h)return;hover=h;
  if(anchor>=0&&hover>=0){SetWordRange(anchor,hover);}
  Render();
 }
 protected override void OnMouseUp(MouseEventArgs e){
  base.OnMouseUp(e);
  if(e.Button!=MouseButtons.Left)return;
  if(edge!=0){
   edge=0;Capture=false;Cursor=Cursors.Hand;
   if(selStart>=0&&selEnd>selStart)pick(selStart,selEnd-selStart);
   return;
  }
  if(anchor<0)return;
  int start=anchor,finish=Map.Hit(e.Location,true);
  anchor=-1;Capture=false;
  if(finish>=0){SetWordRange(start,finish);pick(selStart,selEnd-selStart);}
 }
 protected override void OnMouseCaptureChanged(EventArgs e){
  base.OnMouseCaptureChanged(e);
  if(!Capture){edge=0;anchor=-1;}
 }
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);if(edge==0){hover=-1;Cursor=Cursors.Hand;Render();}}
 public Bitmap DrawBand(){
  var image=new Bitmap(Map.Area.Width,Map.Area.Height,PixelFormat.Format32bppPArgb);
  using(var g=Graphics.FromImage(image)){
   // Only the subtitle band receives mouse hits. Keep the actual picture underneath.
   g.Clear(Color.FromArgb(2,0,0,0));g.SmoothingMode=SmoothingMode.AntiAlias;
   for(int i=0;i<Map.Boxes.Count;i++){
    bool touched=selStart>=0&&selEnd>selStart&&Map.Text.Words[i].End>selStart&&Map.Text.Words[i].Start<selEnd;
    var b=Map.Boxes[i];b.Inflate(3,3);
    if(i==hover)using(var fill=new SolidBrush(Color.FromArgb(59,82,225,212)))Theme.PaintRound(g,fill,b,5);
    using(var outline=new Pen(Color.FromArgb(185,9,25,37),5))
    using(var line=new Pen(touched?Theme.Mint:i==hover?Color.White:Color.FromArgb(164,133,238,205),touched?3:2)){
     g.DrawLine(outline,b.Left,b.Bottom+1,b.Right,b.Bottom+1);
     g.DrawLine(line,b.Left,b.Bottom+1,b.Right,b.Bottom+1);
    }
   }
   if(selStart>=0&&selEnd>selStart){
    foreach(var glyph in Map.Glyphs){
     if(glyph.Index<selStart||glyph.Index>=selEnd)continue;
     var b=glyph.Bounds;b.Inflate(2,2);
     using(var fill=new SolidBrush(Color.FromArgb(92,10,188,149)))Theme.PaintRound(g,fill,b,4);
     using(var line=new Pen(Theme.Mint,2.4f))g.DrawLine(line,b.Left,b.Bottom,b.Right,b.Bottom);
    }
    DrawHandle(g,HandleRect(1));
    DrawHandle(g,HandleRect(2));
   }
  }
  return image;
 }
 void DrawHandle(Graphics g,RectangleF r){
  if(r.IsEmpty)return;
  using(var shadow=new SolidBrush(Color.FromArgb(205,7,22,31)))g.FillEllipse(shadow,r.X-1,r.Y-1,r.Width+2,r.Height+2);
  using(var fill=new SolidBrush(Theme.Mint))g.FillEllipse(fill,r.X,r.Y,r.Width,r.Height);
  using(var pen=new Pen(Color.FromArgb(205,13,42,42),1.6f)){
   g.DrawLine(pen,r.X+r.Width*.34f,r.Y+r.Height*.32f,r.X+r.Width*.34f,r.Y+r.Height*.68f);
   g.DrawLine(pen,r.X+r.Width*.66f,r.Y+r.Height*.32f,r.X+r.Width*.66f,r.Y+r.Height*.68f);
  }
 }
 public bool Render(){
  if(IsDisposed||Disposing||!Visible)return false;
  using(var bitmap=DrawBand()){
   var mem=CreateCompatibleDC(IntPtr.Zero);var hb=bitmap.GetHbitmap(Color.FromArgb(0));var old=SelectObject(mem,hb);
   try{
    var pos=Map.Area.Location;var size=Map.Area.Size;var src=Point.Empty;var blend=new Blend{opacity=255,mode=1};
    return UpdateLayeredWindow(Handle,IntPtr.Zero,ref pos,ref size,mem,ref src,0,ref blend,2);
   }finally{SelectObject(mem,old);DeleteObject(hb);DeleteDC(mem);}
  }
 }
}
