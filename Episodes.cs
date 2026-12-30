using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// The library is scoped to the directory of the identified video. Never
// interpret a title from a remote media session as a directory to scan.
sealed class Episode {
 public string PathName,Number,Name;
 public int Index;
 [DllImport("shlwapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int StrCmpLogicalW(string a,string b);
 static readonly Regex number=new Regex(@"(?i)(?:^|[\s._\-\[])(?:S[0-9]{1,3}[ ._-]*)?(?:E(?:P)?[ ._-]*|第\s*)([0-9]{1,4})(?![0-9])|^([0-9]{1,4})(?![0-9])");
 public static List<Episode> Scan(string path){
  var folder=Path.GetDirectoryName(path);
  var list=Directory.EnumerateFiles(folder).Where(VideoPath.IsVideo)
   .Where(f=>(File.GetAttributes(f)&(FileAttributes.Hidden|FileAttributes.System))==0||VideoLinks.Same(path,f))
   .Select(f=>new Episode{PathName=f,Name=Path.GetFileNameWithoutExtension(f)}).ToList();
  list.Sort((a,b)=>StrCmpLogicalW(a.Name,b.Name));
  var bases=new List<string>();
  var seasons=new HashSet<string>();
  for(int i=0;i<list.Count;i++){
   var e=list[i];e.Index=i;
   var hit=number.Match(e.Name);
   var season=Regex.Match(e.Name,@"(?i)\bS(\d{1,3})[ ._-]*E\d");
   if(season.Success)seasons.Add(season.Groups[1].Value);
   e.Number=hit.Success?int.Parse(hit.Groups[1].Success?hit.Groups[1].Value:hit.Groups[2].Value).ToString("00"):(i+1).ToString("00");
   bases.Add(season.Success?int.Parse(season.Groups[1].Value).ToString()+"·":"");
  }
  if(seasons.Count>1)foreach(var e in list)e.Number=bases[e.Index]+e.Number;
  foreach(var group in list.GroupBy(e=>e.Number).Where(g=>g.Count()>1).ToList()){
   int j=0;
   foreach(var e in group)e.Number+=j<26?((char)('A'+j++)).ToString():"-"+(++j);
  }
  return list;
 }
}

sealed class EpisodeHistory {
 public sealed class Mark {public int second{get;set;}public int length{get;set;}public long updated{get;set;}}
 readonly string file;
 Dictionary<string,Mark> marks=new Dictionary<string,Mark>();
 string last,pathKey;
 double nextSave;
 bool dirty,unreadable;
 public bool Writable{get{return !unreadable;}}
 public EpisodeHistory(string custom=null){
  file=custom??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MPCBE-Danmaku","progress.json");
  if(!File.Exists(file))return;
  try{
   var data=new JavaScriptSerializer().Deserialize<Dictionary<string,Mark>>(File.ReadAllText(file));
   if(data==null)throw new InvalidDataException();
   marks=data.Where(t=>t.Value!=null&&t.Value.length>0&&t.Value.second>=0&&t.Value.second<=t.Value.length).ToDictionary(t=>t.Key,t=>t.Value);
  }catch{unreadable=true;}
 }
 static string Key(string path){
  using(var sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToUpperInvariant())));
 }
 public Mark Get(string path){
  Mark m;return marks.TryGetValue(Key(path),out m)?m:null;
 }
 public static bool Finished(Mark m){return m!=null&&m.length-m.second<=Math.Min(18,m.length*.04);}
 public static int Resume(Mark m){return m==null||Finished(m)||m.second<5?0:m.second;}
 public void Observe(Sample s,double now){
  if(s!=null&&!string.IsNullOrWhiteSpace(s.path)&&s.duration>1&&s.duration<1e8&&s.time>=0&&s.time<=s.duration+1){
   if(last!=s.path){last=s.path;pathKey=Key(last);}
   int sec=(int)s.time,len=(int)s.duration;
   Mark existing;
   if(sec>=5&&(!marks.TryGetValue(pathKey,out existing)||existing.second!=sec||existing.length!=len)){
    marks[pathKey]=new Mark{second=sec,length=len,updated=DateTime.UtcNow.Ticks};dirty=true;
   }
  }
  if(dirty&&now>=nextSave){nextSave=now+12;Save();}
 }
 public void Save(){
  if(unreadable||!dirty)return;
  string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   if(marks.Count>2500)marks=marks.OrderByDescending(e=>e.Value.updated).Take(2400).ToDictionary(e=>e.Key,e=>e.Value);
   Directory.CreateDirectory(Path.GetDirectoryName(file));
   File.WriteAllText(temp,new JavaScriptSerializer().Serialize(marks),Encoding.UTF8);
   if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
   dirty=false;
  }catch{unreadable=true;}finally{try{if(File.Exists(temp))File.Delete(temp);}catch{}}
 }
}

// Send the same open request as a second MPC-BE launch, but to the
// selected HWND. No global file associations or player settings change.
static class EpisodePlayer {
 [StructLayout(LayoutKind.Sequential)]struct CopyData{public IntPtr id;public int size;public IntPtr bytes;}
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessageTimeout(IntPtr w,uint msg,IntPtr from,ref CopyData data,uint flags,uint timeout,out IntPtr reply);
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool AllowSetForegroundWindow(int pid);
 public static bool Open(Sample media,string target,int second,bool filePicked=false){
  if(!PlayerControl.Owns(media)||!MediaFiles.Local(target)||!VideoPath.IsVideo(target))return false;
  if(!filePicked&&!string.Equals(Path.GetDirectoryName(media.path),Path.GetDirectoryName(target),StringComparison.OrdinalIgnoreCase))return false;
  if(media.kind==PlayerKind.Mpc){
   var args=new[]{"/play","/start",((long)second*1000).ToString(CultureInfo.InvariantCulture),target};
   var bytes=Encoding.Unicode.GetBytes(string.Join("\0",args)+"\0");
   var data=new CopyData{id=(IntPtr)0x6ABE51,size=4+bytes.Length,bytes=Marshal.AllocHGlobal(4+bytes.Length)};
   try{
    Marshal.WriteInt32(data.bytes,args.Length);
    Marshal.Copy(bytes,0,IntPtr.Add(data.bytes,4),bytes.Length);
    IntPtr result;
    AllowSetForegroundWindow(media.pid);
    bool ok=SendMessageTimeout(media.hwnd,0x4a,IntPtr.Zero,ref data,0x23,1400,out result)!=IntPtr.Zero&&result!=IntPtr.Zero;
    if(ok)SetForegroundWindow(media.hwnd);
    return ok;
   }finally{Marshal.FreeHGlobal(data.bytes);}
  }
  if(media.kind==PlayerKind.Pot){
   using(var player=Process.GetProcessById(media.pid)){
    if(!player.ProcessName.StartsWith("PotPlayer",StringComparison.OrdinalIgnoreCase))return false;
    using(var opened=Process.Start(new ProcessStartInfo(player.MainModule.FileName,"\""+target+"\" /current"){UseShellExecute=false}))return opened!=null;
   }
  }
  return WindowsOpen(media,target);
 }
 [ComImport,Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]class ActivationManager{}
 [ComImport,Guid("2e941141-7f97-4756-ba1d-9decde894a3d"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IActivate{
  [PreserveSig]int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)]string id,[MarshalAs(UnmanagedType.LPWStr)]string args,int options,out uint pid);
  [PreserveSig]int ActivateForFile([MarshalAs(UnmanagedType.LPWStr)]string id,IntPtr items,[MarshalAs(UnmanagedType.LPWStr)]string verb,out uint pid);
 }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]static extern int SHCreateItemFromParsingName(string path,IntPtr ctx,ref Guid iid,out IntPtr item);
 [DllImport("shell32.dll")]static extern int SHCreateShellItemArrayFromShellItem(IntPtr item,ref Guid iid,out IntPtr items);
 static bool WindowsOpen(Sample s,string file){
  if(s.remote==null)return false;
  string app=s.remote.SourceAppUserModelId;
  if(!WindowsPort.Supported(app,true)&&!WindowsPort.Supported(app,false))return false;
  var itemId=new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
  var arrayId=new Guid("b63ea76d-1f85-456f-a19c-48159efa858b");
  IntPtr item=IntPtr.Zero,array=IntPtr.Zero;
  try{
   if(SHCreateItemFromParsingName(file,IntPtr.Zero,ref itemId,out item)<0||
      SHCreateShellItemArrayFromShellItem(item,ref arrayId,out array)<0)return false;
   var manager=(IActivate)new ActivationManager();uint pid;
   try{return manager.ActivateForFile(app,array,"open",out pid)>=0;}
   finally{Marshal.ReleaseComObject(manager);}
  }finally{if(array!=IntPtr.Zero)Marshal.Release(array);if(item!=IntPtr.Zero)Marshal.Release(item);}
 }
}
