using System;
using System.Drawing;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

class StudyBase:Form {
 protected float u;
 protected int X(int value){return (int)Math.Round(value*u);}
 protected Rectangle R(int x,int y,int w,int h){return new Rectangle(X(x),X(y),X(w),X(h));}
 protected StudyBase(string title,Rectangle area,int w,int h,bool reserveBand=false){
  Text=title;AutoScaleMode=AutoScaleMode.None;BackColor=Theme.BG;ForeColor=Theme.Main;
  TopMost=true;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;MinimizeBox=false;
  StartPosition=FormStartPosition.Manual;Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  var screen=Screen.FromRectangle(area).WorkingArea;
  u=(float)Math.Min(1.35,Math.Min((screen.Height-55.0)/h,(screen.Width-22.0)/w));
  if(reserveBand){
   area.Height=(int)(area.Height*.765);
   u=Math.Min(u,Math.Max(.88f,(area.Height-45f)/h));
  }
  ClientSize=new Size(X(w),X(h));
  Location=new Point(Math.Max(screen.Left,Math.Min(screen.Right-Width,area.Left+(area.Width-Width)/2)),Math.Max(screen.Top,Math.Min(screen.Bottom-Height,area.Top+(area.Height-Height)/2)));
  if(reserveBand&&Bottom>area.Bottom-4){
   if(area.Bottom-Height-6>=screen.Top)Top=area.Bottom-Height-6;
   else if(area.Right+Width+8<=screen.Right)Left=area.Right+8;
   else if(area.Left-Width-8>=screen.Left)Left=area.Left-Width-8;
  }
 }
 protected Label L(int x,int y,int w,int h,string text,int px,bool bold=false){
  var lb=new Label{Bounds=R(x,y,w,h),UseMnemonic=false,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Text=text,Font=Theme.F(X(px),bold),ForeColor=bold?Theme.Main:Theme.Sub};
  Controls.Add(lb);return lb;
 }
 protected Chip B(int x,int y,int w,int h,string text,Action click,bool on=false){
  var b=new Chip{Bounds=R(x,y,w,h),Text=text,Font=Theme.F(X(13),true),AccessibleName=text};b.Mark(on);b.Click+=(s,e)=>click();Controls.Add(b);return b;
 }
 protected TextBox Box(int x,int y,int w,int h,string label,int font=14){
  var t=new TextBox{Multiline=true,AcceptsReturn=false,BorderStyle=BorderStyle.None,BackColor=Theme.Paper,ForeColor=Theme.Main,Bounds=R(x,y,w,h),Font=Theme.F(X(font),false),AccessibleName=label,HideSelection=false,WordWrap=true,ScrollBars=ScrollBars.Vertical,ShortcutsEnabled=true};
  Controls.Add(t);return t;
 }
 protected override bool ProcessCmdKey(ref Message m,Keys key){if(key==Keys.Escape){Close();return true;}return base.ProcessCmdKey(ref m,key);}
}
sealed class ApiSettings:StudyBase {
 TextBox input;Label status;
 public ApiSettings(Rectangle area):base(Ui.T("英语取词 · DeepSeek 设置","MuBan · DeepSeek setup"),area,506,329){
  L(20,12,465,32,Ui.T("DeepSeek 语境解释","DeepSeek explanations"),20,true);
  L(20,50,464,48,Ui.T("点击「语境解释」才联网，默认只发送所选文字。勾选「附带原句」后会同时发送英文原句。按你的 API 账户计费。","Explain sends selected text to DeepSeek. Include line adds the English sentence. API charges may apply."),13);
  L(20,106,464,25,Ui.T("官方接口    api.deepseek.com   ·   ","API    api.deepseek.com   ·   ")+Translator.Model,13,true);
  status=L(20,141,465,24,Secret.Load().Length==0?Ui.T("未配置密钥，离线词典可正常使用。","No key set. Offline lookup is available."):Ui.T("已配置密钥。如需更换，请输入新密钥。","A key is set. Enter a new one to replace it."),13);status.ForeColor=Theme.Mint;
  var pad=new Panel{Bounds=R(20,174,466,40),BackColor=Theme.Paper};Controls.Add(pad);
  input=new TextBox{Bounds=R(10,8,446,25),BorderStyle=BorderStyle.None,Font=Theme.F(X(16),false),UseSystemPasswordChar=true,MaxLength=240,BackColor=Theme.Paper,ForeColor=Theme.Main,AccessibleName="DeepSeek API Key"};
  pad.Controls.Add(input);
  L(20,220,465,27,Ui.T("密钥仅保存在本机，用 Windows 当前用户凭据加密。","Stored locally and encrypted for your Windows account."),12);
  B(20,263,126,40,Ui.T("清除本地密钥","Clear local key"),Forget);
  B(254,263,106,40,Ui.T("取消","Cancel"),Close);B(370,263,116,40,Ui.T("保存密钥","Save key"),Save,true);
 }
 void Save(){
  string value=input.Text.Trim();
  if(!Regex.IsMatch(value,@"^[a-zA-Z0-9._\-]{12,240}$")){status.Text=Ui.T("请核对 API Key，不要加 Bearer 前缀。","Check the API key. Omit the Bearer prefix.");return;}
  try{Secret.Save(value);input.Clear();DialogResult=DialogResult.OK;Close();}catch{status.Text=Ui.T("未能安全保存，请检查用户目录权限。","Cannot save securely. Check folder permissions.");}
 }
 void Forget(){
  try{Secret.Forget();input.Clear();status.Text=Secret.Load().Length>0?Ui.T("已清除本地密钥。仍可使用环境变量中的密钥。","Local key cleared. Environment key still available."):Ui.T("已清除本地密钥。","Local key cleared.");}catch{status.Text=Ui.T("清除失败，请检查目录权限。","Cannot clear key. Check folder permissions.");}
 }
}
sealed class StudyWindow:StudyBase,IMessageFilter {
 [DllImport("user32.dll")]static extern bool IsChild(IntPtr parent,IntPtr child);
 bool filterInstalled;
 TextBox line,answer;Label info,zh,selected,mode;
 Label guide;
 CheckBox context;
 Rectangle viewport;
 double startTime;
 bool direct,watching;
 string mediaTitle;
 Chip back,play;
 public Action RefreshRequested,PlayRequested;
 string chinese="";
 SubtitlePick band;
 Chip left,right,edit,api,all;
 string file,moviePath;
 SubtitleText subtitleText;
 int season,job;
 double time;
 bool writing,editing;
 CancellationTokenSource request;
 public bool Reading{get;private set;}
 public bool IsWatching{get{return watching;}}
 QuickChoice prepared;
 Bitmap beforeShow;
 public void CaptureBeforeShow(){
  if(file!=null||prepared!=null||!direct)return;
  if(beforeShow!=null)beforeShow.Dispose();
  beforeShow=Frame.Capture(QuickChoice.GenericZone(viewport));
 }
 public void Prepare(QuickChoice value){prepared=value;}
 public string LineText{get{return line.Text;}}
 public string ResultText{get{return answer.Text;}}
 public StudyWindow(Rectangle area,string title,double at,bool paused,bool fromVideo=false,string videoPath=null):base(Ui.T("幕伴 MuBan · 英语取词","MuBan · Word lookup"),area,624,600,fromVideo){
  mediaTitle=title;direct=fromVideo;viewport=area;startTime=at;
  moviePath=videoPath;file=Frame.Locate(videoPath??title,out season);time=at;
  subtitleText=SubtitleText.Load(moviePath);
  L(20,12,96,34,Ui.T("英语取词","Lookup"),21,true);
  info=L(122,14,155,30,"",12);info.ForeColor=Theme.Mint;
  B(281,14,110,31,Ui.T("刷新  Alt + Q","Refresh Alt+Q"),RefreshNow);
  left=B(399,14,61,31,Ui.T("− 2 秒","− 2 s"),()=>ReadAt(time-2));
  right=B(466,14,61,31,Ui.T("＋ 2 秒","＋ 2 s"),()=>ReadAt(time+2));
  B(534,14,70,31,Ui.T("选视频","Video"),PickVideo);
  guide=L(20,53,415,26,Ui.T("单击查一个词，拖选查短语。","Click a word or drag across a phrase."),13);
  edit=B(447,51,71,28,Ui.T("编辑","Edit"),ToggleEdit);
  all=B(525,51,79,28,Ui.T("选整句","Full line"),SelectAllText);
  var pad=new Panel{Bounds=R(20,87,584,88),BackColor=Theme.Paper};Controls.Add(pad);
  line=Box(12,9,560,70,Ui.T("可选英文台词","English subtitle text"),20);line.MaxLength=400;line.ReadOnly=true;
  pad.Controls.Add(line);
  line.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Left&&!editing)SelectWord(line.GetCharIndexFromPosition(e.Location));};
  line.KeyUp+=(s,e)=>{if(!editing&&!Reading&&(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right||e.KeyCode==Keys.Up||e.KeyCode==Keys.Down||e.KeyCode==Keys.Home||e.KeyCode==Keys.End||e.KeyCode==Keys.A))Lookup();};
  line.TextChanged+=(s,e)=>{if(!writing){CancelRequest();zh.Text=Ui.T("已手动修改英文","Text edited");}};
  zh=L(20,177,584,41,"",13);
  selected=L(20,222,393,32,Ui.T("离线词典","Offline dictionary"),15,true);selected.ForeColor=Theme.Mint;
  api=B(419,220,185,35,Ui.T("语境解释  ·  DeepSeek","Explain · DeepSeek"),Ask,true);
  api.EnabledChanged+=(s,e)=>api.Mark(api.Enabled);
  var outPad=new Panel{Bounds=R(20,264,584,233),BackColor=Theme.Paper};Controls.Add(outPad);
  answer=Box(12,8,562,217,Ui.T("释义和语境解释","Definitions and explanations"),15);answer.ReadOnly=true;outPad.Controls.Add(answer);
  context=new CheckBox{Text=Ui.T("附带原句","Include line"),Font=Theme.F(X(13),false),ForeColor=Theme.Main,Bounds=R(20,501,108,32),Checked=false};
  Controls.Add(context);
  mode=L(133,502,470,28,Ui.T("点击语境解释只发送选中内容，可能产生 API 费用。","Sends your selection only. API charges may apply."),12);
  context.CheckedChanged+=(s,e)=>{
   mode.Text=context.Checked?Ui.T("原句仅作为语境，DeepSeek 只解释选中内容。可能产生费用。","Adds the full line as context. API charges may apply."):Ui.T("点击语境解释只发送选中内容，可能产生 API 费用。","Sends your selection only. API charges may apply.");
   if(!Reading&&!editing)Lookup();
  };
  B(20,543,91,36,Ui.T("API 设置","API setup"),Configure);
  B(119,543,101,36,Ui.T("词典与许可","License"),()=>MessageBox.Show(this,Lexicon.License(),Ui.T("ECDICT · 离线英汉词典","ECDICT · English–Chinese dictionary")));
  play=B(245,543,165,36,Ui.T("继续看  空格","Play  Space"),PlayNow,true);
  back=B(418,543,186,36,Ui.T("关闭取词  Esc","Close  Esc"),Close);
  UpdateBack(paused);
  Shown+=(s,e)=>{
   if(!filterInstalled){Application.AddMessageFilter(this);filterInstalled=true;}
   ReadAt(time);
  };
 }
 void RefreshNow(){if(RefreshRequested!=null)RefreshRequested();}
 void PlayNow(){if(PlayRequested!=null)PlayRequested();}
 void UpdateBack(bool paused){
  back.Text=paused?Ui.T("关闭并继续播放  Esc","Close and play  Esc"):Ui.T("关闭取词  Esc","Close  Esc");back.AccessibleName=back.Text;
 }
 public void Report(string message){guide.Text=message;}
 public void Watching(){
  if(watching)return;
  watching=true;direct=false;RemoveBand();UpdateBack(false);
  guide.Text=Ui.T("已保留当前取词。看到下一句，按 Alt + Q 刷新。","Result kept. Press Alt + Q on the next line to refresh.");
 }
 public void Reload(Rectangle area,string title,double at,bool paused,bool fromVideo,string videoPath=null){
  if(title!=mediaTitle||moviePath!=videoPath){file=Frame.Locate(videoPath??title,out season);mediaTitle=title;}
  if(videoPath!=moviePath||videoPath!=null){moviePath=videoPath;subtitleText=SubtitleText.Load(moviePath);}
  watching=false;viewport=area;startTime=at;direct=fromVideo;
  UpdateBack(paused);
  ReadAt(at);
 }
 void PickVideo(){
  using(var dlg=new OpenFileDialog{Filter=PairDialog.VideoFilter,Title=Ui.T("选取正在播放的本地文件","Choose the local file currently playing"),RestoreDirectory=true}){
   if(dlg.ShowDialog(this)!=DialogResult.OK)return;
   file=dlg.FileName;moviePath=dlg.FileName;subtitleText=SubtitleText.Load(moviePath);int s;Frame.Locate(Path.GetFileName(file),out s);season=s;ReadAt(time);
  }
 }
 void Configure(){using(var d=new ApiSettings(Bounds))d.ShowDialog(this);}
 void CancelRequest(){
  var previous=request;request=null;
  if(previous!=null)previous.Cancel();
  if(api!=null)api.Enabled=false;
 }
 void ControlsState(){
  left.Enabled=right.Enabled=file!=null&&!Reading;edit.Enabled=!Reading;
  all.Enabled=!Reading&&!editing&&line.Text.Trim().Length>0;
  api.Enabled=all.Enabled&&request==null&&Phrase().Length>0;
  edit.Text=editing?Ui.T("完成","Done"):Ui.T("编辑","Edit");line.ReadOnly=!editing;
  play.Text=editing?Ui.T("继续看","Play"):Ui.T("继续看  空格","Play  Space");play.AccessibleName=play.Text;
  line.ForeColor=editing?Theme.Mint:Theme.Main;
 }
 void ToggleEdit(){
  if(Reading)return;CancelRequest();editing=!editing;ControlsState();
  if(editing){RemoveBand();chinese="";zh.Text="";selected.Text=Ui.T("编辑英文","Edit text");line.Focus();answer.Text=Ui.T("在上方输入或修改英文，按 Enter 完成，然后点击单词或拖选短语。","Edit the line above, press Enter, then click a word or drag across a phrase.");}
  else{line.Focus();line.Select(0,0);Lookup();}
 }
 public void SelectAllText(){
  if(Reading)return;
  line.Focus();line.SelectAll();Lookup();
 }
 static bool Token(char c){return char.IsLetterOrDigit(c)||c=='\''||c=='’'||c=='-';}
 public static int[] Span(string text,int start,int count,int click){
  int l=start,r=start+count;
  if(count==0){
   l=Math.Max(0,Math.Min(text.Length-1,click));if(text.Length==0)return new[]{0,0};
   if(!Token(text[l])&&l>0&&Token(text[l-1]))l--;
   if(!Token(text[l]))return new[]{0,0};
   r=l+1;
  }
  while(l<r&&!Token(text[l]))l++;
  while(r>l&&!Token(text[r-1]))r--;
  while(l>0&&Token(text[l-1]))l--;
  while(r<text.Length&&Token(text[r]))r++;
  return new[]{l,r-l};
 }
 public void SelectWord(int click){
  var range=Span(line.Text,line.SelectionStart,line.SelectionLength,click);
  line.Select(range[0],range[1]);Lookup();
 }
 public string Phrase(){return line.SelectedText.Trim();}
 void RemoveBand(){
  if(band!=null){band.Dispose();band=null;}
  guide.Text=Ui.T("在英文框单击查一个词，拖选查短语。","Click a word or drag across a phrase in the text box.");
 }
 void MakeBand(Caption cap){
  if(!direct||time!=startTime||cap.Words.Count==0||viewport.Width<300||viewport.Height<220)return;
  try{
   var map=new WordMap(cap,viewport);
   if(map.Area.IsEmpty||map.Area.Width<=0||map.Area.Height<=0||map.Area.IntersectsWith(Bounds))return;
   band=new SubtitlePick(map,(start,count)=>{
    string selected=map.Text.SelectionText(start,count);if(string.IsNullOrEmpty(selected))return;
    line.Focus();
    if(map.Text.SelectionJoined(start,count)){
     writing=true;line.Text=selected;writing=false;line.SelectAll();
    }else{
     line.Select(start,count);line.ScrollToCaret();
    }
    Lookup();
   });
   band.Show(this);
   if(!band.Render()){RemoveBand();return;}
   guide.Text=Ui.T("直接点画面下方带线的单词，或拖选短语。英文框也可选。","Select underlined words in the video or use the text box.");
  }catch{RemoveBand();}
 }
 protected override void OnDeactivate(EventArgs e){if(band!=null)band.Hide();base.OnDeactivate(e);}
 protected override void OnActivated(EventArgs e){
  base.OnActivated(e);
  if(band!=null&&!band.IsDisposed&&!band.Visible){band.Show(this);band.Render();}
 }
 void Display(string value){
  answer.Text=value;answer.Select(0,0);answer.ScrollToCaret();
 }
 void ShowExplanation(string phrase,string result){
  var saved=Lesson.Local(phrase);
  var lesson=Lesson.Parse(result);
  if(lesson!=null&&(saved==null||lesson.Complete)){
   selected.Text="DeepSeek  ·  "+phrase;
   Display(lesson.Format());return;
  }
  string reason=(result.StartsWith(Ui.T("请求已超时","Request timed out"))||result.StartsWith(Ui.T("连接失败","Connection failed"))||result.StartsWith("DeepSeek ")||
   result.StartsWith(Ui.T("密钥","Invalid API key"))||result.StartsWith(Ui.T("请求过于频繁","Too many requests")))?result:Ui.T("本次返回的解释不完整。","The response was incomplete.");
  if(saved!=null){
   selected.Text=Ui.T("本地习语  ·  ","Offline idiom  ·  ")+phrase;
   Display(saved.Format()+"\r\n\r\n"+reason+Ui.T(" 已保留本地详解。"," Offline explanation kept."));
  }else{
   selected.Text=Ui.T("离线词典  ·  ","Offline dictionary  ·  ")+phrase;
   Display(reason+"\r\n\r\n"+Lexicon.Explain(phrase));
  }
 }
 void Lookup(){
  CancelRequest();ControlsState();string phrase=Phrase();
  if(band!=null)band.Mark(line.SelectionStart,line.SelectionLength);
  bool whole=phrase.Length>0&&phrase==line.Text.Trim();
  zh.Text=whole&&chinese.Length>0?Ui.T("画面中文  ·  ","Chinese subtitle  ·  ")+chinese:"";
  if(phrase.Length==0){
   selected.Text=Ui.T("等待选词","Select a word");
   Display(Ui.T("单击查词，拖选查短语。需要整句时，点右上角「选整句」。\r\n\r\n遇到俚语，选中整个表达再点「语境解释」，看字面画面、引申含义和例句。\r\n\r\n按空格继续看，保留面板。看到下一句再按 Alt + Q 刷新。","Click a word, drag across a phrase or choose Full line. Definitions are in Chinese.\r\n\r\nFor slang, select the whole expression and click Explain for a literal reading, figurative meaning and examples.\r\n\r\nPress Space to resume. Press Alt + Q to refresh the line."));
   return;
  }
  var lesson=Lesson.Local(phrase);
  selected.Text=(lesson==null?Ui.T("离线词典  ·  ","Offline dictionary  ·  "):Ui.T("本地习语  ·  ","Offline idiom  ·  "))+phrase;
  Display(lesson!=null?lesson.Format():whole&&context.Checked?Lexicon.InLine(phrase,line.Text):Lexicon.Explain(phrase));
 }
 async void ReadAt(double point){
  RemoveBand();chinese="";int id=++job;time=Math.Max(0,point);Reading=true;editing=false;CancelRequest();
  ControlsState();writing=true;line.Clear();writing=false;
  info.Text=TimeSpan.FromSeconds(time).ToString(@"mm\:ss")+Ui.T("  ·  正在本机识别","  ·  Reading locally");
  zh.Text="";selected.Text=Ui.T("离线词典","Offline dictionary");answer.Text=Ui.T("正在识别英文台词…","Reading English subtitles…");
  string path=file;int layout=season;double captureAt=time;string movie=moviePath;SubtitleText source=subtitleText;Rectangle zone=QuickChoice.GenericZone(viewport);
  var choice=prepared;prepared=null;
  var imageBeforePanel=beforeShow;beforeShow=null;
  Caption cap=null;string reason=Ui.T("没有读到英文，请试试前后 2 秒或手动输入。","No English detected. Try two seconds earlier or later, or type the line.");
  try{
   if(choice!=null)cap=choice.Text;
   else if(path!=null)cap=await Task.Run(async ()=>{
    using(var bitmap=Frame.FromFile(path,captureAt)){
     if(bitmap==null)return null;
     return await Frame.Read(bitmap,layout);
    }
   });
   else if(!string.IsNullOrEmpty(movie)||direct&&!zone.IsEmpty){
    cap=await Task.Run(async ()=>{
     Caption found=null;
     if(!zone.IsEmpty)using(var shot=imageBeforePanel??Frame.Capture(zone)){
      imageBeforePanel=null;
      if(shot!=null)found=await Frame.ReadScreen(shot,zone);
     }
     var subtitles=source;
     if(subtitles==null&&!string.IsNullOrEmpty(movie))try{subtitles=SubtitleText.LoadEmbedded(movie,captureAt);}catch{}
     if(subtitles!=null){
      if(found!=null)subtitles.Apply(found,captureAt);
      if((found==null||string.IsNullOrEmpty(found.English))&&!subtitles.Approximate){
       string exact=subtitles.TextAt(captureAt);
       if(!string.IsNullOrEmpty(exact))found=new Caption{English=exact};
      }
     }
     return found;
    });
    if(cap==null)reason=Ui.T("没有识别到画面字幕。可点「选视频」指定当前文件，或直接输入台词。","No visible subtitles. Use Video to select the current file or type the line.");
   }else reason=Ui.T("没有匹配本机视频。可点「选视频」指定当前文件，或直接输入台词。","File not matched. Use Video to select it or type the line.");
   if(path!=null&&cap==null)reason=Ui.T("取帧失败。请确认视频文件可读且本机 FFmpeg 可用，或直接输入。","Frame unavailable. Check the file and FFmpeg or type the line.");
  }catch{reason=Ui.T("本机识别不可用，可直接在上方输入英文。","OCR unavailable. Type the English line above.");}
  finally{if(imageBeforePanel!=null)imageBeforePanel.Dispose();}
  if(IsDisposed||id!=job)return;
  Reading=false;
  bool ok=cap!=null&&!string.IsNullOrWhiteSpace(cap.English);
  bool joined=choice!=null&&choice.Joined&&!string.IsNullOrWhiteSpace(choice.Phrase);
  info.Text=TimeSpan.FromSeconds(time).ToString(@"mm\:ss")+"  ·  "+(ok?(joined?Ui.T("手动范围","Custom area"):Ui.T("本机识别","Local OCR")):Ui.T("手动输入","Manual input"));
  chinese=cap==null?"":cap.Chinese;
  writing=true;line.Text=ok?(joined?choice.Phrase:cap.English.Substring(0,Math.Min(400,cap.English.Length))):"";writing=false;
  editing=!ok;ControlsState();
  if(ok){
   line.Focus();line.Select(0,0);
   if(joined){line.SelectAll();}
   else{
    MakeBand(cap);
    if(choice!=null){line.Select(choice.Start,choice.Count);line.ScrollToCaret();}
   }
   Lookup();
  }
  else{answer.Text=reason+Ui.T(" 按 Enter 完成输入。"," Press Enter to finish.");line.Focus();}
 }
 void Ask(){
  if(request!=null||editing||Reading)return;
  string phrase=Phrase();string text=context.Checked?line.Text.Trim():"";if(phrase.Length==0)return;
  var key=Secret.Load();
  if(key.Length==0){Configure();return;}
  RunExplanation(phrase,token=>Translator.Explain(phrase,text,key,token));
 }
 async void RunExplanation(string phrase,Func<CancellationToken,Task<string>> fetch){
  var cts=new CancellationTokenSource();request=cts;
  if(ContainsFocus)answer.Focus();
  api.Enabled=false;
  selected.Text=Ui.T("语境解释  ·  ","Context  ·  ")+phrase;answer.Text=Ui.T("正在向 DeepSeek 查询…","Asking DeepSeek…");
  string result;
  try{result=await fetch(cts.Token);}
  catch(OperationCanceledException){result=Ui.T("请求已超时。你仍可以继续使用离线词典。","Request timed out. Offline lookup is still available.");}
  catch{result=Ui.T("连接失败或响应格式异常，请检查网络及 API 设置。离线词典仍可使用。","Connection failed or invalid reply. Check your network and API settings. Offline lookup is still available.");}
  finally{cts.Dispose();}
  if(IsDisposed||request!=cts)return;
  request=null;api.Enabled=true;ShowExplanation(phrase,result);
 }
 bool HandleShortcut(Keys key,bool repeat){
  if(key==Keys.Escape){if(!repeat)Close();return true;}
  if(key==Keys.Space&&!editing){if(!repeat)PlayNow();return true;}
  if(key==(Keys.Alt|Keys.Q)){if(!repeat)RefreshNow();return true;}
  return false;
 }
 // Process keystrokes before WinForms gives them to a button, checkbox or read-only edit.
 // Only keyboard messages for this form's own child controls are eligible.
 public bool PreFilterMessage(ref Message m){
  if((m.Msg!=0x100&&m.Msg!=0x104)||IsDisposed||Disposing||!IsHandleCreated||!Visible||!Enabled)return false;
  if(m.HWnd!=Handle&&!IsChild(Handle,m.HWnd))return false;
  Keys key=(Keys)m.WParam.ToInt32();
  if(key!=Keys.Space&&key!=Keys.Escape&&key!=Keys.Q)return false;
  return HandleShortcut(key|ModifierKeys,(m.LParam.ToInt64()&0x40000000)!=0);
 }
 protected override bool ProcessCmdKey(ref Message m,Keys key){
  if(key==Keys.Enter&&editing){ToggleEdit();return true;}
  if(HandleShortcut(key,(m.LParam.ToInt64()&0x40000000)!=0))return true;
  return base.ProcessCmdKey(ref m,key);
 }
 void DropFilter(){
  if(filterInstalled){Application.RemoveMessageFilter(this);filterInstalled=false;}
 }
 protected override void Dispose(bool disposing){if(disposing){DropFilter();if(beforeShow!=null){beforeShow.Dispose();beforeShow=null;}}base.Dispose(disposing);}
 protected override void OnFormClosed(FormClosedEventArgs e){DropFilter();job++;RemoveBand();CancelRequest();base.OnFormClosed(e);}
}
