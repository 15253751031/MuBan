using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

class PairTest{
 static void Check(bool condition,string s){
  if(!condition)throw new Exception(s);Console.WriteLine("PASS "+s);
 }
 static Sample Video(string file,int window){
  return new Sample{title=Path.GetFileName(file),path=file,hwnd=(IntPtr)window,pid=window,kind=PlayerKind.Pot};
 }
 static void Files(string dir){
  var db=Path.Combine(dir,"pairs.json");
  var a=Path.Combine(dir,"电影 1.mp4");
  var b=Path.Combine(Directory.CreateDirectory(Path.Combine(dir,"other")).FullName,Path.GetFileName(a));
  File.WriteAllText(a,"");File.WriteAllText(b,"");
  var xml=Path.Combine(dir,"来自网站的原名.xml");
  var ass=Path.Combine(dir,"电影 1.danmaku.ass");
  var bad=Path.Combine(dir,"empty.ssa");
  File.WriteAllText(xml,"<i><d p=\"30.32,1,25,16777215\">paired</d></i>");
  File.WriteAllText(ass,@"Dialogue: 0,0:00:01.00,0:00:04.00,Default,,0,0,0,,{\move(1280,10,0,10)}auto");
  File.WriteAllText(bad,"not a comment track");
  var store=new VideoLinks(db);var track=new CommentTrack(store);var m=Video(a,1);
  Check(track.Update(m,0)&&track.Label=="同名弹幕"&&track.Items[0].text=="auto","automatic without pairing");
  using(var dlg=new PairDialog(new Rectangle(0,0,1000,900),store,null)){
   dlg.SelectFiles(new[]{xml});dlg.SelectFiles(new[]{a});dlg.SaveLink();
   Check(dlg.DialogResult==DialogResult.OK,"comments first, then video with no player");
  }
  track=new CommentTrack(new VideoLinks(db));
  Check(track.Update(m,1)&&track.Label=="已配对"&&track.Items[0].text=="paired","persisted pairing overrides same name");
  Check(track.Update(Video(b,1),2)&&track.Items==null,"same basename in another directory never collides");
  var win=Video(a,2);win.kind=PlayerKind.Windows;
  Check(track.Update(win,3)&&track.Items[0].text=="paired","change window and player");
  bool rejected=false;
  try{track.Choose(win,bad);}catch{rejected=true;}
  Check(rejected&&track.Items[0].text=="paired"&&new VideoLinks(db).Find(a)==xml,"invalid import keeps previous link");
  File.Move(xml,xml+".moved");
  track.Reset();
  Check(track.Update(win,4)&&track.Missing&&track.Items[0].text=="auto","missing link falls back to same name");
  File.Move(xml+".moved",xml);
  Check(track.Update(win,9)&&track.Items[0].text=="paired","reconnect after file returns");
  track.Automatic(win);track.Update(win,10);
  Check(track.Label=="同名弹幕"&&new VideoLinks(db).Find(a)==null,"return to automatic, original files untouched");
  var other=Video(b,3);track.Update(other,11);
  File.Copy(xml,Path.ChangeExtension(b,"xml"));
  Check(track.Update(other,16)&&track.Label=="同名弹幕","detect a new download while watching");
  other.path=null;track.Choose(other,xml);track.Update(other,17);
  Check(track.Temporary&&track.Items[0].text=="paired","session only when video path unknown");
  track.Update(m,18);Check(!track.Temporary&&track.Items[0].text=="auto","no stale comments after switching");
  using(var dlg=new PairDialog(new Rectangle(0,0,1000,900),store,null)){
   dlg.SelectFiles(new[]{b,xml});dlg.SaveLink();
   Check(new VideoLinks(db).Find(b)==xml,"drop two files together");
  }
  track=new CommentTrack(new VideoLinks(db));track.Choose(m,xml);
  Check(new VideoLinks(db).Find(a)==xml&&new VideoLinks(db).Find(b)==xml,"choose while watching and remember both paths");
  using(var dlg=new PairDialog(new Rectangle(0,0,1000,900),store,a)){
   dlg.SelectFiles(new[]{ass});dlg.SelectFiles(new[]{b});dlg.SaveLink();
   Check(new VideoLinks(db).Find(b)==xml,"switching video drops the previous manual suggestion");
  }
  foreach(var f in new[]{a,b,xml,ass,bad,db,Path.ChangeExtension(b,"xml")})File.Delete(f);
  Directory.Delete(Path.GetDirectoryName(b));
 }
 [STAThread]static int Main(string[] args){
  try{
   View.SetProcessDpiAwarenessContext((IntPtr)(-4));Application.EnableVisualStyles();
   var temp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"Paired-"+Guid.NewGuid().ToString("N"))).FullName;
   Files(temp);
   try{Directory.Delete(temp);}catch(IOException){System.Threading.Thread.Sleep(150);Directory.Delete(temp);}return 0;
  }catch(Exception ex){Console.WriteLine(ex);return 1;}
 }
}
