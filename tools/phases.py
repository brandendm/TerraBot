import re,glob,sys,collections,statistics as S,os,math
D=sys.argv[1];A=sys.argv[2:]
G={};
for f in glob.glob(D+'/**/*.log',recursive=True):
    m=re.search(r'(\w+)-(\d+)\.log$',f)
    if m and m[1] in A: G[m[1],m[2]]=open(f,errors='replace').read()
W=[w for w in {k[1] for k in G} if all((a,w) in G for a in A)];print(len(W))
for a in A:
    d=collections.Counter();c=collections.Counter();T=collections.defaultdict(list);doing=collections.Counter()
    for w in W:
        t=G[a,w];goal='?'
        b=re.search(r'\[(\d+)\] bridge done',t); g=re.search(r'\[(\d+)\] got the Guide Voodoo Doll',t)
        if b and g: T['hunt'].append(max(0,(int(g[1])-int(b[1]))/3600))
        if b: T['bridge at'].append(int(b[1])/3600)
        if b and not g: T['no doll'].append(1)
        if b and g and int(g[1])<int(b[1]): T['early'].append(1)
        for l in t.splitlines():
            m=re.search(r'min at GOAL \d+ \d+ ([^|]+)\|([^|]*)\|[^|]*\|\|? ?(.*)',l)
            if m: goal=m[1].strip()[:22]; doing[goal[:12]+'/'+re.sub(r'[\d(].*|dodging.*',lambda q:'dodging' if q[0][0]=='d' else '',m[3]).strip()[:26]]+=1/3
            if '] died at' in l: d[goal]+=1
        for m in re.finditer(r'carrier gone.*doll near (\w+)',t): c[m[1]]+=1
    print(a,dict(d)); print('  ',{k:(round(S.mean(v),1),round(S.median(v),1),len(v)) for k,v in T.items()},'caught',c['True']/max(1,sum(c.values())))
    R=globals().setdefault('R',{});R[a]=doing
b=R[A[0]];
for a in A[1:]:
    x=R[a];print(a,'minus',A[0]);
    for k in sorted(set(b)|set(x),key=lambda k:-abs(x[k]-b[k]))[:16]: print('  %.2f  %.2f -> %.2f  %s'%((x[k]-b[k])/len(W),b[k]/len(W),x[k]/len(W),k))
