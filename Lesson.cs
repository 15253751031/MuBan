using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

sealed class Lesson {
 public string literal,link,meaning,tone,example,translation;
 public bool Complete {
  get {return !string.IsNullOrWhiteSpace(literal)&&!string.IsNullOrWhiteSpace(link)
   &&!string.IsNullOrWhiteSpace(meaning)&&!string.IsNullOrWhiteSpace(tone)
   &&!string.IsNullOrWhiteSpace(example)&&!string.IsNullOrWhiteSpace(translation)
   &&literal.Trim()!=meaning.Trim()&&link.Trim()!=meaning.Trim()&&link.Trim()!=literal.Trim();}
 }
 public string Format(){
  var rows=new List<string>();
  if(!string.IsNullOrWhiteSpace(literal))rows.Add("【字面】"+literal);
  if(!string.IsNullOrWhiteSpace(link))rows.Add("【怎么理解】"+link);
  if(!string.IsNullOrWhiteSpace(meaning))rows.Add("【实际意思】"+meaning);
  if(!string.IsNullOrWhiteSpace(tone))rows.Add("【语气】"+tone);
  if(!string.IsNullOrWhiteSpace(example))rows.Add("\r\n【例句】"+example+(string.IsNullOrWhiteSpace(translation)?"":"\r\n"+translation));
  return string.Join("\r\n",rows);
 }
 static string Field(Dictionary<string,object> data,string name){
  object val;if(!data.TryGetValue(name,out val))return "";
  return Regex.Replace(val as string??"", @"\s+"," ").Trim();
 }
 public static Lesson Parse(string raw){
  if(string.IsNullOrWhiteSpace(raw))return null;
  string s=raw.Trim();
  if(!s.StartsWith("{"))return null;
  try{
   var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(s);
   if(data==null)return null;
   string kind=Field(data,"kind");
   var result=new Lesson{literal=Field(data,"literal"),link=Field(data,"link"),meaning=Field(data,"meaning"),
    tone=Field(data,"tone"),example=Field(data,"example"),translation=Field(data,"translation")};
   if(result.meaning.Length==0)return null;
   if(kind=="figurative"&&!result.Complete)return null;
   if(kind!="figurative"&&kind!="plain")return null;
   return result;
  }catch(ArgumentException){return null;}catch(InvalidOperationException){return null;}
 }
 public static Lesson Local(string selection){
  string key=Lexicon.Normalize(selection);
  // Bound the match to the selection so clicking only "daisies" stays a word lookup.
  if(Regex.IsMatch(key,@"^(?:(?:he|she|it|i|you|we|they|someone|somebody)(?:'s|'re|'m| (?:is|are|am|was|were|will be))? |(?:be|is|are|was|were) )?(?:push|pushing|pushed|pushes) up (?:the )?daisies$")){
   bool he=key.StartsWith("he is pushing ")||key.StartsWith("he's pushing ");
   return new Lesson{
    literal=(he?"“他正从底下把雏菊往上顶。”":"“从底下把雏菊往上顶。”")+"push up 是往上顶，daisies 是雏菊。",
    link="想象坟头长着雏菊，花越长越高，就像下面埋着的人在往上推。明明人已经死了，却说他还在忙着顶花，笑点就在这儿。",
    meaning=he?"“他都入土了。” 译成“他去世了”也准确，但少了那份调侃。":"指人已经死了。说成“都入土了”能保留那份调侃。",
    tone="带黑色幽默，可能显得刻薄。和家属交谈时用 passed away 更委婉。",
    example="By then, we'll both be pushing up daisies.",
    translation="等到那时候，咱俩早就入土了。"
   };
  }
  if(Regex.IsMatch(key,@"^(?:well )?(?:it's |it is )?your funeral$"))return new Lesson{
   literal="那可是你的葬礼。",link="把一个坏决定的后果夸张到要办葬礼的地步。说话人已经劝过，接下来就由你自己承担后果。",
   meaning="“随你吧，到时候可别后悔。”",tone="不耐烦的警告，常带挖苦，通常没有真的预言死亡。",
   example="You're going to wake the boss? It's your funeral.",translation="你要把老板叫醒？那你就自求多福吧。"};
  if(Regex.IsMatch(key,@"^(?:(?:it's |it is )?a )?piece of cake$"))return new Lesson{
   literal="一块蛋糕。",link="形容任务时，可以把它想成吃块蛋糕一样轻松。说到甜点时也可能就是一块蛋糕。",
   meaning="“小菜一碟”，做起来很容易。",tone="日常口语，可以用来安慰别人，也可能显得有点得意。",
   example="After that climb, the walk home was a piece of cake.",translation="爬完那座山，走回家简直小菜一碟。"};
  if(Regex.IsMatch(key,@"^(?:oh )?give me a break$"))return new Lesson{
   literal="让我歇一歇。",link="如果对方一直刁难你，你想要的休息就是让他别再为难你。听到离谱的话时，也可以用它打断对方。",
   meaning="催得太紧时是“饶了我吧”，不相信时是“得了吧”。",tone="重读 break 往往透出不耐烦。也可能真是在请求休息。",
   example="You did all that in a minute? Give me a break!",translation="你一分钟就干完了？得了吧！"};
  if(Regex.IsMatch(key,@"^toot (?:my|your|his|her|one's|our|their) own (?:horn|whistle)$"))return new Lesson{
   literal="自己给自己吹号或吹哨。",link="想象有人吹号为你庆功。连号都自己吹，就成了自己给自己喝彩。",
   meaning="自吹自擂。常见说法是 toot your own horn，换成 whistle 有俏皮的效果。",
   tone="常用否定句作铺垫，假装谦虚，接着就要夸自己。",
   example="I hate to toot my own horn, but I nailed it.",translation="我不想自夸，不过这事我干得确实漂亮。"};
  return null;
 }
}
