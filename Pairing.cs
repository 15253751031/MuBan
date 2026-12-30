using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Web.Script.Serialization;

// Only explicit choices go into this file. Automatic matches are rediscovered
// from the video's own directory. Equal basenames do not share a link.
sealed class VideoLinks {
 readonly string file;
 Dictionary<string,string> paths=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 bool unreadable;
 public VideoLinks():this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MPCBE-Danmaku","video-links.json")){}
 public VideoLinks(string filename){
  file=Path.GetFullPath(filename);
  if(!File.Exists(file))return;
  try{
   var entries=new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(File.ReadAllText(file));
   paths=new Dictionary<string,string>(entries,StringComparer.OrdinalIgnoreCase);
  }catch{unreadable=true;}
 }
 public static bool Same(string a,string b){
  return !string.IsNullOrEmpty(a)&&!string.IsNullOrEmpty(b)&&string.Equals(Path.GetFullPath(a),Path.GetFullPath(b),StringComparison.OrdinalIgnoreCase);
 }
 public static bool IsComment(string path){
  var ext=Path.GetExtension(path);
  return new[]{".ass",".ssa",".xml"}.Contains(ext,StringComparer.OrdinalIgnoreCase);
 }
 public string Find(string video){
  string value;return !string.IsNullOrEmpty(video)&&paths.TryGetValue(Path.GetFullPath(video),out value)?value:null;
 }
 void Change(string video,string path){
  if(unreadable)throw new IOException(Ui.T("无法读取已有配对，已保留原文件。请检查 ","Cannot read saved pairs. Original file kept. Check ")+file);
  var copy=new Dictionary<string,string>(paths,StringComparer.OrdinalIgnoreCase);
  video=Path.GetFullPath(video);
  if(path==null){if(!copy.Remove(video))return;}
  else copy[video]=Path.GetFullPath(path);
  Directory.CreateDirectory(Path.GetDirectoryName(file));
  string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(copy),System.Text.Encoding.UTF8);
   if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
   paths=copy;
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 public void Forget(string video){if(!string.IsNullOrEmpty(video))Change(video,null);}
 public static DanmakuFile Read(string file){
  if(!IsComment(file)||!File.Exists(file))throw new IOException(Ui.T("请选择可读取的 ASS、SSA 或 XML 弹幕。","Choose a readable ASS, SSA or XML comment file."));
  return new DanmakuFile{Path=Path.GetFullPath(file),Items=Sources.Import(file)};
 }
 public DanmakuFile Save(string video,string comments){
  if(!File.Exists(video)||!VideoPath.IsVideo(video))throw new IOException(Ui.T("请选择可读取的本地视频。","Choose a readable local video."));
  var source=Read(comments);
  Change(video,source.Path);
  return source;
 }
}

sealed class CommentTrack {
 public readonly VideoLinks Links;
 public List<Item> Items{get;private set;}
 UiText label;
 public string Label{get{return label.ToString();}}
 public string FilePath{get;private set;}
 public bool Missing{get;private set;}
 public bool Temporary{get;private set;}
 string lastKey;
 double retry;
 public CommentTrack(VideoLinks links){Links=links;Reset();}
 public void Reset(){
  lastKey=null;Items=null;label=new UiText("无弹幕","No file");FilePath=null;Missing=Temporary=false;retry=0;
 }
 void Use(DanmakuFile file,UiText label){FilePath=file.Path;Items=file.Items;this.label=label;}
 public void Choose(Sample media,string comments){
  var source=string.IsNullOrEmpty(media.path)?VideoLinks.Read(comments):Links.Save(media.path,comments);
  Reset();lastKey=media.Key;Temporary=string.IsNullOrEmpty(media.path);
  Use(source,Temporary?new UiText("临时弹幕","Temporary"):new UiText("已配对","Paired"));
 }
 public void Automatic(Sample media){
  if(media!=null)Links.Forget(media.path);Reset();
 }
 public bool Update(Sample media,double now){
  if(media==null)return false;
  bool same=lastKey==media.Key;
  if(same&&(Temporary||now<retry||(!Missing&&Items!=null)))return false;
  var previous=Items;
  Reset();lastKey=media.Key;retry=now+4;
  var saved=Links.Find(media.path);
  if(!string.IsNullOrEmpty(saved)){
   try{Use(VideoLinks.Read(saved),new UiText("已配对","Paired"));}
   catch{Missing=true;}
  }
  if(Items==null){
   var source=Sources.AutoFind(media.path);
   if(source!=null)Use(source,new UiText("同名弹幕","Matched"));
  }
  return !same||previous!=Items;
 }
}

sealed class PairDialog:StudyBase {
 public static string VideoFilter{get{return Ui.T("视频文件|*.mp4;*.mkv;*.m4v;*.avi;*.mov;*.wmv;*.flv;*.ts;*.m2ts;*.webm;*.mpg;*.mpeg;*.rmvb","Videos|*.mp4;*.mkv;*.m4v;*.avi;*.mov;*.wmv;*.flv;*.ts;*.m2ts;*.webm;*.mpg;*.mpeg;*.rmvb");}}
 public static string CommentFilter{get{return Ui.T("弹幕文件|*.ass;*.ssa;*.xml|ASS/SSA 弹幕|*.ass;*.ssa|B站 XML 弹幕|*.xml","Danmaku|*.ass;*.ssa;*.xml|ASS/SSA comments|*.ass;*.ssa|Bilibili XML|*.xml");}}
 readonly VideoLinks links;
 readonly Label hint,videoLabel,commentLabel,videoDir,commentDir;
 readonly Chip save,forget;
 string video,comments;
 bool explicitComment;
 public string Video{get{return video;}}
 public bool Removed{get;private set;}
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
  if(key==Keys.Escape){Close();return true;}
  return base.ProcessCmdKey(ref msg,key);
 }
 public PairDialog(Rectangle owner,VideoLinks db,string initial):base(Ui.T("幕伴 MuBan · 视频与弹幕配对","MuBan · Pair video and danmaku"),owner,576,383){
  links=db;
  L(22,12,535,36,Ui.T("视频与弹幕配对","Pair video and danmaku"),21,true);
  L(22,50,535,28,Ui.T("可分别选择，或一起拖入两个文件。保存后再次播放会自动加载。","Choose or drop both files. Saved pairs load automatically."),13);
  var a=L(22,93,110,25,Ui.T("本地视频","Local video"),13,true);a.ForeColor=Theme.Mint;
  videoLabel=L(22,119,411,26,"",14,true);videoDir=L(22,145,531,24,"",12);
  B(439,107,115,36,Ui.T("选择视频","Browse"),()=>Choose(true));
  var b=L(22,183,180,25,Ui.T("弹幕文件","Danmaku file"),13,true);b.ForeColor=Theme.Mint;
  commentLabel=L(22,209,411,26,"",14,true);commentDir=L(22,235,531,24,"",12);
  B(439,197,115,36,Ui.T("选择弹幕","Browse"),()=>Choose(false));
  hint=L(22,265,532,52,"",13);
  forget=B(22,323,128,38,Ui.T("解除配对","Unpair"),Remove);
  B(321,323,98,38,Ui.T("取消","Cancel"),Close);
  save=B(432,323,122,38,Ui.T("保存配对","Save pair"),SaveLink,true);
  AcceptButton=save;
  AllowDrop=true;
  DragEnter+=(sender,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
  DragDrop+=(sender,e)=>{var files=e.Data.GetData(DataFormats.FileDrop) as string[];if(files!=null)SelectFiles(files);};
  if(!string.IsNullOrEmpty(initial))video=initial;
  Suggest();RefreshInfo();
 }
 void Suggest(){
  if(explicitComment)return;
  comments=links.Find(video);
  if(!File.Exists(comments)&&video!=null){
   var source=Sources.AutoFind(video);
   if(source!=null)comments=source.Path;
  }
 }
 void Choose(bool isVideo){
  using(var d=new OpenFileDialog{RestoreDirectory=true,CheckFileExists=true,Title=isVideo?Ui.T("选择要配对的视频","Choose the video to pair"):Ui.T("选择下载好的弹幕文件","Choose a danmaku file"),Filter=isVideo?VideoFilter:CommentFilter}){
   if(d.ShowDialog(this)==DialogResult.OK)SelectFiles(new[]{d.FileName});
  }
 }
 internal void SelectFiles(string[] files){
  var videos=files.Where(VideoPath.IsVideo).ToArray();
  var danmaku=files.Where(VideoLinks.IsComment).ToArray();
  if(videos.Length>1||danmaku.Length>1||videos.Length+danmaku.Length!=files.Length){
   save.Enabled=false;hint.ForeColor=Theme.Sub;hint.Text=Ui.T("一次请选一个视频和一份 XML、ASS 或 SSA 弹幕。","Select one video and one XML, ASS or SSA file.");return;
  }
  if(videos.Length==1){
   if(video!=null&&!VideoLinks.Same(video,videos[0])&&danmaku.Length==0)explicitComment=false;
   video=videos[0];
  }
  if(danmaku.Length==1){comments=danmaku[0];explicitComment=true;}
  Suggest();RefreshInfo();
 }
 void RefreshInfo(){
  videoLabel.Text=video==null?Ui.T("请选择视频","Choose video"):Path.GetFileName(video);
  videoDir.Text=video==null?Ui.T("可以先配对，稍后再打开播放器","You can save a pair before opening the player"):Path.GetDirectoryName(video);
  commentLabel.Text=comments==null?Ui.T("请选择弹幕","Choose file"):Path.GetFileName(comments);
  commentDir.Text=comments==null?Ui.T("支持 B 站 XML 和带滚动或定位指令的 ASS、SSA","Bilibili XML or moving or positioned ASS/SSA comments"):Path.GetDirectoryName(comments);
  var existing=links.Find(video);
  forget.Enabled=existing!=null;save.Enabled=false;
  hint.ForeColor=Theme.Sub;
  if(video==null||comments==null){hint.Text=Ui.T("同名弹幕会自动查找。两个文件可放在不同文件夹，无需改名。","Files can have different names and locations. Matching names work automatically.");return;}
  if(!File.Exists(video)){hint.Text=Ui.T("视频不存在，请重新选择。","Video missing. Choose it again.");return;}
  try{
   int count=VideoLinks.Read(comments).Items.Count;
   hint.ForeColor=Theme.Mint;
   string state=VideoLinks.Same(existing,comments)?Ui.T("已配对","Paired"):existing!=null?Ui.T("保存后替换原配对","Replaces previous pair"):explicitComment?Ui.T("可配对","Ready"):Ui.T("已找到同名弹幕","Match found");
   hint.Text=state+"  ·  "+count+Ui.T(" 条弹幕。只在本机记录路径，原文件保持不变。"," comments. Only paths are saved locally. Files stay unchanged.");
   save.Enabled=true;
  }catch(Exception ex){hint.Text=ex.Message;}
 }
 internal void SaveLink(){
  try{links.Save(video,comments);DialogResult=DialogResult.OK;Close();}
  catch(Exception ex){hint.Text=Ui.T("未保存。","Not saved. ")+ex.Message;}
 }
 void Remove(){
  try{links.Forget(video);Removed=true;DialogResult=DialogResult.OK;Close();}
  catch(Exception ex){hint.Text=ex.Message;}
 }
}
