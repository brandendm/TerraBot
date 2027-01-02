#!/usr/bin/env python3
"""spots.py LOGS...: places where the test games got stuck (lines SPOT in TerraBot-log), for everybody to practise: data/stuck/*.lvl and index.txt. One of a kind, the commonest jobs first, 80 at most.
A spot stays until the network gets there nine times in ten (data/spots.csv, brain/pickbest.py); the hardest come first in the index, and so first in the menu's "stuck in real games"."""
import sys,re,glob,base64,struct,gzip,hashlib,collections,os,csv
out='data/stuck'; os.makedirs(out,exist_ok=True); got={}; why=collections.Counter(); doing={}
for d in sys.argv[1:]:
    for f in glob.glob(d+'/**/*.log',recursive=True)+([d] if os.path.isfile(d) else []):
        last='?'
        for l in open(f,errors='replace'):
            m=re.search(r'stuck at .* for 40 seconds while (.*?), \d+ steps',l)
            if m: last=re.sub(r'[\d.:,()-]+','',m[1]).strip()[:40]; why[last]+=1
            m=re.search(r'SPOT ([A-Za-z0-9+/=]{50,90000})\s*$',l)
            if m:
                b=base64.b64decode(m[1]); raw=gzip.decompress(b); got.setdefault(hashlib.sha256(raw).hexdigest()[:10],(b,last))
def deadly(b):
    "Lava at the feet from the start: whoever is put there is dead before he can do anything."
    r=gzip.decompress(b)[9:]; x,y=struct.unpack('<2i',r[:8]); t=r[36:36+33000]; return any(t[j*220+i]==4 for j in range(y,y+4) for i in (x,x+1))
got={h:v for h,v in got.items() if not deadly(v[0])}
for k,n in why.most_common(25): print(n,k)
groups=collections.defaultdict(list); [groups[w].append((h,b)) for h,(b,w) in sorted(got.items())]; pick=[]
while len(pick)<80 and any(groups.values()):
    for w,_ in why.most_common():
        if groups[w] and len(pick)<80: pick.append(groups[w].pop())
now={r['spot']:float(r['now']) for r in csv.DictReader(open('data/spots.csv'))} if os.path.exists('data/spots.csv') else {}
old=[(os.path.basename(f)[:-4],open(f,'rb').read()) for f in sorted(glob.glob(out+'/*.lvl'))]; old=[(h,b) for h,b in old if now.get(h,0)<90 and not deadly(b)]; fresh=[(h,b) for h,b in pick if h not in {o for o,_ in old} and now.get(h,0)<90]; pick=(old[-50:]+fresh)[:80] if len(old)+len(fresh)>80 else old+fresh
pick.sort(key=lambda q:now.get(q[0],50))
for f in glob.glob(out+'/*.lvl'): os.remove(f)
for h,b in pick: open(f'{out}/{h}.lvl','wb').write(b)
open(out+'/index.txt','w').write('\n'.join(h+'.lvl' for h,_ in pick)+'\n'); print(len(got),'spots,',len(pick),'kept')
