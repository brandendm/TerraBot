import sys,glob,os,re,statistics as S,collections,math
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); import shift
D=sys.argv[1];A=sys.argv[2:];g={}
for f in glob.glob(D+'/**/*-*',recursive=True):
    m=re.fullmatch(r'(\w+)-(\d+)',os.path.basename(f))
    if os.path.isdir(f) and m and m[1] in A:
        x=shift.game(f)
        if x: g[m[1],m[2]]=x
W=[w for w in sorted({k[1] for k in g}) if all((a,w) in g for a in A)]; print(len(W),'worlds')
for a in A:
    x=[g[a,w] for w in W]; b=[g[A[0],w] for w in W]; d=[p['min']-q['min'] for p,q in zip(b,x)]; dd=[p['deaths']-q['deaths'] for p,q in zip(b,x)]
    z=lambda d: S.mean(d)/(S.stdev(d)/math.sqrt(len(d))) if any(d) else 0
    def st(s): return sum(len(re.findall(r'min at GOAL \d+ \d '+s,q['log'])) for q in x)/3/len(x)
    des=sum(len(re.findall(r'died at.*(?:Antlion|Cactus|Basilisk|Ghoul)',q['log'])) for q in x)
    print(a,'won',sum(q['won'] for q in x),'median %.1f mean %.1f'%(S.median(q['min'] for q in x),S.mean(q['min'] for q in x)),'faster %.1f z %.2f'%(S.mean(d),z(d)),'deaths',sum(q['deaths'] for q in x),'z %.2f'%z(dd),'desert',des,'cave %.1f bridge %.1f doll %.1f wall %.1f'%tuple(st(s) for s in('Get stronger','Build a bridge','Get the Guide','Beat the Wall')))
