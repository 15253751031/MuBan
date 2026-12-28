import csv,tarfile,io,re,gzip,pathlib
with tarfile.open("ecdict.tgz") as t:
 rows=csv.DictReader(io.TextIOWrapper(t.extractfile("package/assets/ecdict.csv"),encoding="utf-8-sig"))
 data={}; bases={}
 for row in rows:
  orig=row["word"].strip()
  key=orig.lower()
  tr=row["translation"].replace("\\n"," | ").replace("\t"," ").replace("\r"," ").replace("\n"," ").strip()
  if not re.fullmatch(r"[a-z][a-z '-]{0,44}",key) or not tr:continue
  common=bool(row["tag"] or row["collins"] or row['oxford'] or int(row['bnc'] or 0) or int(row['frq'] or 0))
  if not common and (' ' not in key and not row["exchange"] and not row["phonetic"] or tr.startswith(('[化]', '[医]', '[机]', '[计]', '[经]', '[法]', '[电]', '[地名]'))):continue
  score=(common,orig==key,bool(row["phonetic"]))
  if key not in data or data[key][0]<score:
   data[key]=(score,row["phonetic"].strip(),tr[:280])
  if common:
   for field in row['exchange'].split('/'):
    if ':' not in field:continue
    tag,w=field.split(':',1);w=w.lower()
    if tag=='0':bases[key]=w
    if tag in ('3','s','i','p','d','r','t'):bases.setdefault(w,key)
 license=t.extractfile("package/LICENSE").read().decode().replace('\r','')
 for word,base in bases.items():
  if base in data and word not in data and re.fullmatch(r"[a-z][a-z'-]{0,30}",word):data[word]=(None,'','')
 import struct,itertools
 with open("lex.bin","wb") as out:
  for prefix,batch in itertools.groupby(sorted(data),key=lambda s:s[:2]):
   lines=[]
   for word in batch:
    _,ph,tr=data[word];base=bases.get(word,'')
    lines.append("\t".join((word,ph,tr,base if base!=word and base in data else '')))
   block=gzip.compress("\n".join(lines).encode('utf8'),compresslevel=6,mtime=0)
   out.write(prefix.encode('ascii').ljust(2,b'\0')+struct.pack("<i",len(block))+block)
 print(len(data),sum(' ' in w for w in data),pathlib.Path("lex.bin").stat().st_size)
 pathlib.Path('THIRD-PARTY-NOTICES.txt').write_text('ECDICT / https://github.com/skywind3000/ECDICT\n'+pathlib.Path('source.mit').read_text(encoding='utf8')+'\nDictionary data distributed via ecdict@0.0.4, https://www.npmjs.com/package/ecdict\n'+license,encoding='utf-8')

