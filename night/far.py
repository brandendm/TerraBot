# far.py DIR A B : whole games past the Wall, two arms on the same worlds
import re,glob,os,sys,statistics as S
D,A,B=sys.argv[1:4]; g={}
for f in glob.glob(D+'/**/*.log',recursive=True):
    m=re.match(r'([a-z]\w*)-(\d+)\.log$',os.path.basename(f))
    if not m or m[1] not in (A,B): continue
    t=open(f,errors='ignore').read(); G=re.findall(r'^\[\d+\] min at GOAL.*$',t,re.M)
    def at(rx):
        x=re.search(r'^\[(\d+)\].*'+rx,t,re.M); return int(x[1])/3600 if x else None
    r=dict(wall=at(r'(?:the Pwnhammer is at|got the Pwnhammer|spoils:)'),hammer=at('got the Pwnhammer after'),pick=at('quest: got Molten Pickaxe'),worm=at('quest: got Mechanical Worm'),fight=at('the Destroyer is here'),dest=at('Destroyer: defeated'))
    r['deaths']=t.count('died at'); r['froze']=sum('nothing to do' in l for l in G)/3; r['end']=len(G)/3.
    r['done']='all 200 ok' in open(f[:-4]+'.txt',errors='ignore').read()
    g[m[1],m[2]]=r
W=sorted({w for a,w in g if (A,w) in g and (B,w) in g}); print(len(W),'worlds in both;',{a:sum(k[0]==a for k in g) for a in (A,B)})
for a in (A,B):
    x=[g[a,w] for w in W]; print(a,{k:sum(r[k] is not None for r in x) for k in('wall','hammer','pick','worm','fight','dest')},'median min',{k:round(S.median([r[k] for r in x if r[k] is not None] or [0])) for k in('wall','pick','worm','dest')},'deaths %.1f'%S.mean(r['deaths'] for r in x),'finished',sum(r['done'] for r in x),'games frozen over 5 min',sum(r['froze']>5 for r in x),'frozen min a game %.1f'%S.mean(r['froze'] for r in x))
for k in('wall','hammer','pick','worm','dest'):
    b=sum(g[B,w][k] is not None and g[A,w][k] is None for w in W); c=sum(g[A,w][k] is not None and g[B,w][k] is None for w in W); print(k,'only new',b,'only old',c,'z %.1f'%((b-c)/max(1,(b+c))**.5))
d=[g[B,w]['deaths']-g[A,w]['deaths'] for w in W]; print('deaths %+.1f +-%.1f'%(S.mean(d),S.stdev(d)/len(d)**.5))
print('still frozen in new:',[(w,round(g[B,w]['froze'])) for w in W if g[B,w]['froze']>5])
