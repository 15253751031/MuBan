using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

// Reads a normal (non-danmaku) sidecar subtitle. OCR finds where the words are;
// this file supplies the exact spelling so tight kerning does not turn one word
// into another.
sealed class SubtitleText {
 sealed class Cue {
  public double Start,End;public string Text;
 }
 readonly List<Cue> cues;
 readonly bool approximate;
 static readonly Dictionary<string,int> embeddedStreams=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
 public bool Approximate{get{return approximate;}}
 SubtitleText(List<Cue> value,bool near=false){cues=value;approximate=near;}
 public static SubtitleText LoadEmbedded(string videoPath,double time){
  if(string.IsNullOrEmpty(videoPath)||!File.Exists(videoPath))return null;
  string ffmpeg=Frame.Ffmpeg();if(ffmpeg==null)return null;
  string probe=Path.Combine(Path.GetDirectoryName(ffmpeg),"ffprobe.exe");if(!File.Exists(probe))return null;
  int stream=EmbeddedStream(probe,videoPath);if(stream<0)return null;
  double start=Math.Max(0,time-10);
  string args="-hide_banner -loglevel error -ss "+start.ToString("0.###",CultureInfo.InvariantCulture)+" -i \""+videoPath+"\" -map 0:"+stream+" -t 14 -f srt pipe:1";
  string output=Run(ffmpeg,args,5000);if(string.IsNullOrWhiteSpace(output))return null;
  return ParseTimedText(output,start,true);
 }
 static int EmbeddedStream(string probe,string videoPath){
  lock(embeddedStreams){
   int cached;if(embeddedStreams.TryGetValue(videoPath,out cached))return cached;
  }
  string output=Run(probe,"-v error -select_streams s -show_entries stream=index,codec_name:stream_tags=language -of compact=p=0:nk=0 \""+videoPath+"\"",3000);
  int english=-1,fallback=-1;
  if(!string.IsNullOrEmpty(output)){
   foreach(var line in output.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
    int index=-1;string codec="",language="";
    foreach(var part in line.Split('|')){
     if(part.StartsWith("index=",StringComparison.OrdinalIgnoreCase))int.TryParse(part.Substring(6),out index);
     else if(part.StartsWith("codec_name=",StringComparison.OrdinalIgnoreCase))codec=part.Substring(11).Trim();
     else if(part.StartsWith("tag:language=",StringComparison.OrdinalIgnoreCase))language=part.Substring(13).Trim();
    }
    if(index<0||!IsText(codec))continue;
    if(fallback<0)fallback=index;
    if(english<0&&(language.StartsWith("en",StringComparison.OrdinalIgnoreCase)||language.Equals("eng",StringComparison.OrdinalIgnoreCase)))english=index;
   }
  }
  int selected=english>=0?english:fallback;
  lock(embeddedStreams)embeddedStreams[videoPath]=selected;
  return selected;
 }
 static bool IsText(string codec){
  return codec.Equals("subrip",StringComparison.OrdinalIgnoreCase)||codec.Equals("ass",StringComparison.OrdinalIgnoreCase)||
   codec.Equals("ssa",StringComparison.OrdinalIgnoreCase)||codec.Equals("mov_text",StringComparison.OrdinalIgnoreCase)||
   codec.Equals("webvtt",StringComparison.OrdinalIgnoreCase)||codec.Equals("text",StringComparison.OrdinalIgnoreCase)||
   codec.Equals("srt",StringComparison.OrdinalIgnoreCase);
 }
 static string Run(string exe,string arguments,int timeout){
  try{
   var info=new ProcessStartInfo(exe,arguments){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
   using(var process=Process.Start(info)){
    var output=process.StandardOutput.ReadToEndAsync();
    var error=process.StandardError.ReadToEndAsync();
    if(!process.WaitForExit(timeout)){try{process.Kill();}catch{}return null;}
    if(process.ExitCode!=0)return null;
    return output.GetAwaiter().GetResult();
   }
  }catch{return null;}
 }
 public static SubtitleText Load(string videoPath){
  if(string.IsNullOrEmpty(videoPath))return null;
  string dir=Path.GetDirectoryName(videoPath),stem=Path.GetFileNameWithoutExtension(videoPath);
  if(string.IsNullOrEmpty(dir)||string.IsNullOrEmpty(stem)||!Directory.Exists(dir))return null;
  var candidates=new List<string>();
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(string ext in new[]{".ass",".ssa",".srt",".vtt"})Add(candidates,seen,Path.Combine(dir,stem+ext));
  foreach(string tag in new[]{".en",".eng",".english",".en-us",".zh-en",".zh_en",".bilingual",".双语",".中英"}){
   foreach(string ext in new[]{".ass",".ssa",".srt",".vtt"})Add(candidates,seen,Path.Combine(dir,stem+tag+ext));
  }
  try{
   foreach(var file in Directory.GetFiles(dir,stem+".*")){
    string ext=Path.GetExtension(file);
    if(!ext.Equals(".ass",StringComparison.OrdinalIgnoreCase)&&!ext.Equals(".ssa",StringComparison.OrdinalIgnoreCase)&&
       !ext.Equals(".srt",StringComparison.OrdinalIgnoreCase)&&!ext.Equals(".vtt",StringComparison.OrdinalIgnoreCase))continue;
    string name=Path.GetFileName(file);
    if(name.IndexOf("danmaku",StringComparison.OrdinalIgnoreCase)>=0||name.IndexOf("弹幕",StringComparison.OrdinalIgnoreCase)>=0)continue;
    Add(candidates,seen,file);
   }
  }catch{}
  foreach(var file in candidates){
   try{
    var text=FromFile(file);
    if(text!=null&&text.cues.Count>0)return text;
   }catch{}
  }
  return null;
 }
 static void Add(List<string> list,HashSet<string> seen,string path){
  if(File.Exists(path)&&seen.Add(path))list.Add(path);
 }
 static SubtitleText FromFile(string file){
  if(new FileInfo(file).Length>16000000)return null;
  string ext=Path.GetExtension(file);
  if(ext.Equals(".srt",StringComparison.OrdinalIgnoreCase)||ext.Equals(".vtt",StringComparison.OrdinalIgnoreCase))return ParseTimed(file);
  return ParseAss(file);
 }
 static SubtitleText ParseAss(string file){
  var list=new List<Cue>();
  bool events=false;string[] fields=null;int start=1,end=2,text=9;int dialogues=0,moving=0;
  foreach(var raw in File.ReadLines(file,Encoding.UTF8)){
   var line=raw.Trim();
   if(line.StartsWith("[",StringComparison.Ordinal)&&line.EndsWith("]",StringComparison.Ordinal)){
    events=line.Equals("[Events]",StringComparison.OrdinalIgnoreCase);continue;
   }
   if(!events)continue;
   if(line.StartsWith("Format:",StringComparison.OrdinalIgnoreCase)){
    fields=line.Substring(7).Split(',').Select(x=>x.Trim()).ToArray();
    start=Array.FindIndex(fields,x=>x.Equals("Start",StringComparison.OrdinalIgnoreCase));
    end=Array.FindIndex(fields,x=>x.Equals("End",StringComparison.OrdinalIgnoreCase));
    text=Array.FindIndex(fields,x=>x.Equals("Text",StringComparison.OrdinalIgnoreCase));
    continue;
   }
   if(!line.StartsWith("Dialogue:",StringComparison.OrdinalIgnoreCase))continue;
   if(fields==null||start<0||end<0||text<0)continue;
   string body=line.Substring(9).TrimStart();
   var parts=body.Split(new[]{','},fields.Length);
   if(parts.Length<fields.Length)continue;
   dialogues++;string rawText=parts[text];
   if(rawText.Contains(@"\move(")||rawText.Contains(@"\pos("))moving++;
   double a,b;if(!Stamp(parts[start],out a)||!Stamp(parts[end],out b)||b<=a)continue;
   string value=Clean(rawText);if(value.Length==0)continue;
   list.Add(new Cue{Start=a,End=b,Text=value});
  }
  // The moving count can only be trusted after the complete file is known.
  if(moving>20&&moving*2>=dialogues)return null;
  return list.Count>0?new SubtitleText(list.OrderBy(c=>c.Start).ToList()):null;
 }
 static SubtitleText ParseTimed(string file){
  return ParseTimedText(File.ReadAllText(file,Encoding.UTF8),0,false);
 }
 static SubtitleText ParseTimedText(string input,double offset,bool near){
  string all=input.Replace("\r\n","\n").Replace('\r','\n');
  var list=new List<Cue>();
  foreach(var block in Regex.Split(all,"\n\\s*\n")){
   var lines=block.Split('\n');int timing=-1;
   for(int i=0;i<lines.Length;i++)if(lines[i].Contains("-->")){timing=i;break;}
   if(timing<0)continue;
   var bounds=lines[timing].Split(new[]{"-->"},StringSplitOptions.None);if(bounds.Length!=2)continue;
   double a,b;if(!Stamp(bounds[0],out a)||!Stamp(bounds[1],out b)||b<=a)continue;
   var text=new StringBuilder();for(int i=timing+1;i<lines.Length;i++){if(text.Length>0)text.Append(' ');text.Append(lines[i]);}
   string value=Clean(text.ToString());if(value.Length==0)continue;
   list.Add(new Cue{Start=a+offset,End=b+offset,Text=value});
  }
  return list.Count>0?new SubtitleText(list.OrderBy(c=>c.Start).ToList(),near):null;
 }
 static bool Stamp(string value,out double seconds){
  seconds=0;var m=Regex.Match(value.Trim(),@"(?:(\d+):)?(\d+):(\d+(?:[.,]\d+)?)");
  if(!m.Success)return false;
  int h=m.Groups[1].Success?int.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture):0;
  int n=int.Parse(m.Groups[2].Value,CultureInfo.InvariantCulture);
  double s=double.Parse(m.Groups[3].Value.Replace(',','.'),CultureInfo.InvariantCulture);
  seconds=h*3600+n*60+s;return true;
 }
 static string Clean(string raw){
  string text=Regex.Replace(raw,@"\{[^}]*\}","");
  text=text.Replace(@"\N","\n").Replace(@"\n","\n").Replace(@"\h"," ");
  text=Regex.Replace(text,@"<[^>]+>","");
  text=WebUtility.HtmlDecode(text).Replace('’','\'').Replace('‘','\'');
  var lines=new List<string>();
  foreach(var part in text.Split('\n')){
   string line=part.Trim();if(line.Length==0||!Regex.IsMatch(line,@"[A-Za-z]{2}"))continue;
   if(Regex.IsMatch(line,@"[\u4e00-\u9fff]")){
    var m=Regex.Match(line,@"[A-Za-z][A-Za-z0-9\s.,!?;:'""()\-]*");
    if(m.Success)line=m.Value;
   }
   line=Regex.Replace(line,@"\s+"," ").Trim();
   if(line.Length>0)lines.Add(line);
  }
  return string.Join(" ",lines).Trim();
 }
 public string TextAt(double time){
  var active=cues.Where(c=>time>=c.Start-0.05&&time<=c.End+0.05).Select(c=>c.Text).ToList();
  if(active.Count==0){
   Cue near=cues.OrderBy(c=>time<c.Start?c.Start-time:time>c.End?time-c.End:0).FirstOrDefault();
   if(near==null)return null;
   double distance=time<near.Start?near.Start-time:time>near.End?time-near.End:0;
   if(distance>0.45)return null;
   active.Add(near.Text);
  }
  var unique=new List<string>();foreach(var value in active)if(!unique.Contains(value))unique.Add(value);
  return unique.Count==0?null:string.Join(" ",unique);
 }
 public bool Apply(Caption caption,double time){
  if(caption==null)return false;
  string exact=null;
  if(approximate){
   double best=0;
   foreach(var cue in cues){
    double score=Similarity(cue.Text,caption.English);
    if(score>best){best=score;exact=cue.Text;}
   }
   if(best<0.52)return false;
  }else{
   exact=TextAt(time);if(string.IsNullOrEmpty(exact))return false;
   if(!Similar(exact,caption.English))return false;
  }
  return caption.Correct(exact);
 }
 static bool Similar(string exact,string ocr){return Similarity(exact,ocr)>=0.52;}
 static double Similarity(string exact,string ocr){
  string a=Letters(exact),b=Letters(ocr);if(a.Length<2||b.Length<2)return 0;
  int longest=Math.Max(a.Length,b.Length),shortest=Math.Min(a.Length,b.Length);
  if(shortest*2<longest)return 0;
  return 1.0-Distance(a,b)/(double)longest;
 }
 static string Letters(string value){
  var b=new StringBuilder();foreach(char c in value??"")if(char.IsLetterOrDigit(c))b.Append(char.ToLowerInvariant(c));return b.ToString();
 }
 static int Distance(string a,string b){
  var d=new int[a.Length+1,b.Length+1];
  for(int i=0;i<=a.Length;i++)d[i,0]=i;for(int j=0;j<=b.Length;j++)d[0,j]=j;
  for(int i=1;i<=a.Length;i++)for(int j=1;j<=b.Length;j++){
   int cost=a[i-1]==b[j-1]?0:1;
   d[i,j]=Math.Min(Math.Min(d[i-1,j]+1,d[i,j-1]+1),d[i-1,j-1]+cost);
  }
  return d[a.Length,b.Length];
 }
}
