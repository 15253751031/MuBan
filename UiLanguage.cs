using System;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

// Keep UI language separate from number formats, file matching and lesson content.
static class Ui {
 public static bool English {get; private set;}
 public static string T(string zh,string en){return English?en:zh;}
 public static readonly string Preference=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MPCBE-Danmaku","language.txt");
 public static void Load(string file){
  English=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="zh";
  try{
   string lang=File.ReadAllText(file).Trim();
   if(lang=="en"||lang=="zh-CN")English=lang=="en";
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 public static bool Switch(string file){
  English=!English;
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(file));
   File.WriteAllText(file,English?"en":"zh-CN");
   return true;
  }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
 }
}

// Text kept by a live control or a cached track must follow later switches.
struct UiText {
 readonly string zh,en;
 public UiText(string zh,string en){this.zh=zh;this.en=en;}
 public static implicit operator UiText(string text){return new UiText(text,text);}
 public override string ToString(){return Ui.T(zh,en);}
}

partial class Settings {
 event Action LanguageChanged;
 void Bind(Control c,UiText caption){
  c.Text=caption.ToString();
  LanguageChanged+=()=>c.Text=caption.ToString();
 }
 void BindHint(Control c,UiText caption){
  Hint(c,caption.ToString());
  LanguageChanged+=()=>Hint(c,caption.ToString());
 }
 internal void SwitchLanguage(string file){
  if(study!=null&&study.Visible||quick!=null&&quick.Active){
   MessageBox.Show(this,Ui.T("请先关闭取词窗口，再切换语言。","Close lookup before switching languages."),Text);
   return;
  }
  if(Choosing)episodes.Close();
  string error=failed?details.Text:null;
  bool saved=Ui.Switch(file);
  LanguageChanged();
  RefreshValues();
  if(!failed)RefreshFiles(current);
  else{
   status.Text=Ui.T("暂时无法启动弹幕合成","Cannot start danmaku");
   details.Text=error;
   hz.Text=Ui.T("请重新打开助手","Restart MuBan");
  }
  RefreshHotkeyLabels();
  noticeUntil=0;lastLabel=-1;
  if(sample!=null&&!failed)layoutPreview=true;
  Invalidate(true);
  if(!saved)MessageBox.Show(this,Ui.T("语言已切换，但无法保存。请检查设置目录权限。","Language changed for this session only. Check folder permissions."),Text);
 }
}
