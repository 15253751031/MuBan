using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
class OpenVideoTest{
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
 [STAThread] static int Main(){
  var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"MuBan-open-"+Guid.NewGuid().ToString("N"))).FullName;
  try{
   var a=Path.Combine(dir,"第01集 旅行.mp4");var b=Path.Combine(dir,"第02集 & test.mkv");var c=Path.Combine(dir,"第03集.mkv");
   foreach(var f in new[]{a,b,c})File.WriteAllText(f,"");
   var store=Path.Combine(dir,"recent.dat");var old=Path.Combine(dir,"legacy.txt");
   var history=new EpisodeHistory(Path.Combine(dir,"progress.json"));
   history.Observe(new Sample{path=b,time=128,duration=900},50);history.Save();
   File.WriteAllLines(old,new[]{"Path="+a,"Path="+b,"Path="+c});
   var recent=new RecentVideos(history,store,old);
   Check(recent.Last==b&&recent.Items.Count()==1,"only recover matching progress");
   Check(EpisodeHistory.Resume(history.Get(recent.Last))==128,"resume from history");
   recent.Add(a);recent.Add(b);recent.Add(a);recent.Add("not-a-video.txt");
   var saved=new RecentVideos(history,store,old);
   Check(saved.Items.Count()==2&&saved.Last==a,"persist and deduplicate");
   Check(!File.ReadAllText(store).Contains(a),"no plaintext history");
   using(var dlg=new OpenFileDialog()){
    saved.Prepare(dlg,saved.Last);
    Check(dlg.InitialDirectory==dir&&dlg.FileName==Path.GetFileName(a),"last folder and selected file");
   }
   File.Delete(a);
   using(var dlg=new OpenFileDialog()){
    saved.Prepare(dlg,saved.Last);
    Check(dlg.InitialDirectory==dir&&string.IsNullOrEmpty(dlg.FileName),"missing file keeps directory");
   }
   for(int i=0;i<15;i++)saved.Add(Path.Combine(dir,i+".mp4"));
   Check(saved.Items.Count()==10,"cap at ten items");
   saved.Clear();
   Check(!new RecentVideos(history,store,old).Items.Any()&&history.Get(b)!=null,"clear without re-import or losing progress");
   return 0;
  }catch(Exception e){Console.WriteLine(e);return 1;}
  finally{
   foreach(var f in Directory.EnumerateFiles(dir))File.Delete(f);
   Directory.Delete(dir);
  }
 }
}
