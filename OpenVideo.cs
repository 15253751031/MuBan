using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Windows.Forms;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Globalization;

// Store only paths, protected for this Windows user. Progress stays in
// EpisodeHistory so the drawer and the main window always share one clock.
sealed class RecentVideos {
 const int Capacity=10;
 readonly string file;
 readonly List<string> paths=new List<string>();
 public IEnumerable<string> Items{get{return paths.ToArray();}}
 public string Last{get{return paths.FirstOrDefault();}}
 public bool CanSave{get;private set;}
 public RecentVideos(EpisodeHistory history,string store=null,string legacy=null){
  file=store??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MPCBE-Danmaku","recent.dat");
  CanSave=true;
  if(File.Exists(file)){
   try{
    var bytes=ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser);
    paths.AddRange(Encoding.UTF8.GetString(bytes).Split('\n').Where(Valid).Distinct(StringComparer.OrdinalIgnoreCase).Take(Capacity));
   }catch{CanSave=false;}
   return;
  }
  // On first upgrade only, recover files already tracked by MuBan 3.4.
  // Do not import the player's entire history or repopulate a cleared list.
  try{
   var old=legacy??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"MPC-BE\history.mpc_lst");
   if(history==null||!File.Exists(old))return;
   paths.AddRange(File.ReadLines(old).Take(4000)
    .Where(l=>l.StartsWith("Path=",StringComparison.OrdinalIgnoreCase)).Select(l=>l.Substring(5).Trim())
    .Where(Valid).Distinct(StringComparer.OrdinalIgnoreCase)
    .Select(f=>new{Path=f,Mark=history.Get(f)}).Where(r=>r.Mark!=null)
    .OrderByDescending(r=>r.Mark.updated).Select(r=>r.Path).Where(File.Exists).Take(Capacity));
   if(paths.Count>0)Write();
  }catch{}
 }
 static bool Valid(string path){
  try{return !string.IsNullOrWhiteSpace(path)&&path.Length>3&&char.IsLetter(path[0])&&path[1]==':'&&path[2]=='\\'
   &&path.IndexOfAny(Path.GetInvalidPathChars())<0&&path.IndexOf(':',2)<0&&VideoPath.IsVideo(path);}
  catch{return false;}
 }
 public void Add(string path){
  if(!Valid(path)||string.Equals(path,Last,StringComparison.OrdinalIgnoreCase))return;
  paths.RemoveAll(s=>s.Equals(path,StringComparison.OrdinalIgnoreCase));
  paths.Insert(0,path);if(paths.Count>Capacity)paths.RemoveAt(Capacity);Write();
 }
 public void Clear(){paths.Clear();CanSave=true;Write();}
 void Write(){
  if(!CanSave)return;
  string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(file));
   byte[] raw=Encoding.UTF8.GetBytes(string.Join("\n",paths));
   File.WriteAllBytes(tmp,ProtectedData.Protect(raw,null,DataProtectionScope.CurrentUser));
   if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
  }catch{CanSave=false;}finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch{}}
 }
 public void Prepare(OpenFileDialog dialog,string preferred){
  foreach(var path in new[]{preferred}.Concat(paths)){
   if(!Valid(path))continue;
   var dir=Path.GetDirectoryName(path);
   if(!Directory.Exists(dir))continue;
   dialog.InitialDirectory=dir;
   if(File.Exists(path))dialog.FileName=Path.GetFileName(path);
   return;
  }
 }
}

static class VideoLaunch {
 [DllImport("shlwapi.dll",CharSet=CharSet.Unicode,EntryPoint="AssocQueryStringW",ExactSpelling=true)]
 static extern int Association(uint flags,uint kind,string ext,string verb,StringBuilder value,ref uint length);
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int cmd);
 public static string DefaultPlayer(string path){
  var text=new StringBuilder(4096);uint size=(uint)text.Capacity;
  if(Association(0,2,Path.GetExtension(path),"open",text,ref size)!=0)return null;
  string exe=text.ToString().Trim().Trim('"');
  return Path.IsPathRooted(exe)&&File.Exists(exe)?exe:null;
 }
 public static void ReturnTo(Sample s){
  if(!PlayerControl.Owns(s))return;
  if(IsIconic(s.hwnd))ShowWindowAsync(s.hwnd,9);
  SetForegroundWindow(s.hwnd);
  if(!s.playing)PlayerControl.SetPlaying(s,true);
 }
 public static bool OpenDefault(string path,int start){
  if(!MediaFiles.Local(path))return false;
  string exe=DefaultPlayer(path);
  string name=exe==null?"":Path.GetFileNameWithoutExtension(exe).ToLowerInvariant();
  if(name=="mpc-be64"||name=="mpc-be"){
   using(var p=Process.Start(new ProcessStartInfo(exe,"/play /start "+((long)start*1000).ToString(CultureInfo.InvariantCulture)+" \""+path+"\""){UseShellExecute=false}))return p!=null;
  }
  // Use the file's registered handler, including packaged Windows apps.
  using(var opened=Process.Start(new ProcessStartInfo(path){UseShellExecute=true,Verb="open"}))return true;
 }
}

partial class Settings {
 readonly RecentVideos recent;
 readonly EpisodeHistory resumeHistory;
 Chip openVideo,resumeVideo,recentButton;
 ContextMenuStrip recentMenu;
 string lastObserved,shownFile;
 static string Stamp(int sec){return (sec/60).ToString("00")+":"+(sec%60).ToString("00");}
 void BuildFileActions(Panel box){
  openVideo=B(box,311,16,96,38,new UiText("打开视频","Open video"),()=>OpenDialog(null));openVideo.Mark(true);
  resumeVideo=B(box,415,16,96,38,new UiText("继续观看","Resume"),()=>PlayFile(recent.Last));
  recentButton=B(box,519,16,72,38,new UiText("最近 ▾","Recent ▾"),ShowRecent);
  BindHint(openVideo,new UiText("Ctrl + O 打开视频，自动定位至上次的文件夹。也可以拖入一个视频。","Press Ctrl + O to open a video in the last folder, or drop one video here."));
  BindHint(recentButton,new UiText("查看最近打开的 10 个本地视频，或清空列表。","View the last 10 videos or clear the list."));
  RefreshFiles(null);
 }
 void RefreshFiles(Sample media){
  string path=media==null?null:media.path;
  if(media==null&&lastObserved!=null&&recent.Last!=null)lastObserved=null;
  if(media!=null&&!string.IsNullOrEmpty(path)&&path!=lastObserved&&episodes!=null&&!episodes.Opening){
   lastObserved=path;
   if(MediaFiles.Local(path))recent.Add(path);
  }
  string last=recent.Last;
  bool busy=episodes!=null&&episodes.Opening;
  bool same=last!=null&&string.Equals(path,last,StringComparison.OrdinalIgnoreCase);
  var mark=last==null||same?null:resumeHistory.Get(last);
  int sec=EpisodeHistory.Resume(mark);
  openVideo.Enabled=!busy;resumeVideo.Enabled=!busy&&last!=null;
  recentButton.Enabled=!busy&&(last!=null||!recent.CanSave);
  resumeVideo.Text=same&&media.playing?Ui.T("回到播放","To player"):EpisodeHistory.Finished(mark)?Ui.T("重新观看","Replay"):Ui.T("继续观看","Resume");
  string tip=last==null?Ui.T("首次打开视频后即可一键继续观看。","Open a video to enable Resume."):last+(sec>0?Ui.T("\n从 ","\nResume at ")+Stamp(sec)+Ui.T(" 继续",""):"");
  if(resumeVideo.AccessibleDescription!=tip)Hint(resumeVideo,tip);
  if(media==null){
   status.Text=last==null?Ui.T("打开本地视频","Open a local video"):sec>0?Ui.T("上次观看  ·  ","Last video  ·  ")+Stamp(sec)+" / "+Stamp(mark.length):Ui.T("上次观看","Last video");
   details.Text=last==null?Ui.T("点击打开视频或按 Ctrl + O","Click Open video or press Ctrl + O"):Path.GetFileName(last);
  }
  string hint=path??last??"";
  if(hint!=shownFile){shownFile=hint;Hint(details,hint);}
 }
 protected override bool ProcessCmdKey(ref Message m,Keys keys){
  if(keys==(Keys.Control|Keys.O)){if(openVideo!=null&&openVideo.Enabled)OpenDialog(null);return true;}
  return base.ProcessCmdKey(ref m,keys);
 }
 void OpenDialog(string preferred){
  if(Choosing)episodes.Close();
  using(var dialog=new OpenFileDialog{Filter=PairDialog.VideoFilter,Title=Ui.T("打开本地视频","Open a local video"),CheckFileExists=true,RestoreDirectory=true,Multiselect=false}){
   recent.Prepare(dialog,preferred??recent.Last);
   if(dialog.ShowDialog(this)==DialogResult.OK)PlayFile(dialog.FileName);
  }
 }
 void PlayFile(string file){
  if(string.IsNullOrEmpty(file))return;
  if(!MediaFiles.Local(file)){
   if(!File.Exists(file)){NotifyLink(Ui.T("未找到原视频，请重新选择。","File missing. Choose it again."));OpenDialog(file);}
   else NotifyLink(Ui.T("请选择本地盘符下的视频文件。","Select a video on a local drive."));
   return;
  }
  if(episodes==null||failed){NotifyLink(Ui.T("助手尚未就绪，请重新打开。","MuBan is not ready. Restart it."));return;}
  var s=LatestMedia();
  if(s!=null&&VideoLinks.Same(s.path,file)){
   recent.Add(file);VideoLaunch.ReturnTo(s);return;
  }
  episodes.Launch(s,file,EpisodeHistory.Resume(resumeHistory.Get(file)),true);
 }
 static string Short(string s,int max){return s.Length>max?s.Substring(0,max-1)+"…":s;}
 void ShowRecent(){
  if(Choosing)episodes.Close();
  if(recentMenu!=null)recentMenu.Dispose();
  var menu=recentMenu=new ContextMenuStrip{ShowImageMargin=false,ShowCheckMargin=false,BackColor=Theme.Paper,ForeColor=Theme.Main,Font=Theme.F(Math.Max(13,X(13)),false)};
  menu.Renderer=new RecentRenderer();
  foreach(string item in recent.Items){
   string p=item;
   var mark=resumeHistory.Get(p);
   int sec=EpisodeHistory.Resume(mark);
   string time=EpisodeHistory.Finished(mark)?Ui.T("已看完","Finished"):sec>0?Stamp(sec):Ui.T("从头播放","Play from start");
   string name=Short(Path.GetFileName(p),42);
   var entry=menu.Items.Add(time+"    "+name.Replace("&","&&"),null,(o,e)=>PlayFile(p));
   entry.ToolTipText=p;entry.Padding=new Padding(9,6,9,6);
  }
  if(menu.Items.Count>0)menu.Items.Add(new ToolStripSeparator());
  var clear=menu.Items.Add(Ui.T("清空最近列表（保留进度）","Clear recent videos (keep progress)"),null,(o,e)=>{
   recent.Clear();RefreshFiles(LatestMedia());NotifyLink(recent.CanSave?Ui.T("已清空最近列表，观看进度仍保留。","List cleared. Progress kept."):Ui.T("无法保存最近列表。","Cannot save the recent list."));
  });
  clear.Padding=new Padding(9,6,9,6);
  menu.Show(recentButton,new Point(0,recentButton.Height+4));
 }
 sealed class RecentRenderer:ToolStripProfessionalRenderer{
  protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
   using(var brush=new SolidBrush(e.Item.Selected?Color.FromArgb(45,67,83):Theme.Paper))
    e.Graphics.FillRectangle(brush,new Rectangle(Point.Empty,e.Item.Size));
  }
  protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){e.TextColor=e.Item.Selected?Theme.Mint:Theme.Main;base.OnRenderItemText(e);}
 }
}
