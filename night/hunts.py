import glob,re,collections,statistics as S,sys
R=collections.defaultdict(list);C=collections.defaultdict(list)
for f in glob.glob(sys.argv[1]+'/**/[a-z][0-9]-*-*.log',recursive=True):
    a=f.split('/')[-1].split('-')[0]; t=open(f,errors='replace').read(); s=re.search(r'\[(\d+)\]',t); m=re.search(r'\[(\d+)\] got the Guide Voodoo Doll',t)
    w=re.search(r'\[(\d+)\] the Wall of Flesh woke|Wall launch',t); e=int(m[1]) if m else None
    T=((e-int(s[1]))/3600 if e else 60); ld=re.findall(r'census: ([\d.]+) min in hell, (\d+) births.*?load ([\d.]+)',t); R[a].append((min(T,60),bool(m),len(re.findall('died at',t)),int(ld[-1][1])/float(ld[-1][0]) if ld else None,float(ld[-1][2]) if ld else None))
    for g in re.finditer(r'carrier gone after (-?\d+)s: last life (\d+), near (\d+)s, in sight (\d+)s.*?doll near (\w+), wall (\w+)',t): C[a].append((g[5]=='True' or g[6]=='True',int(g[4])))
for a in sorted(R):
    x=R[a];c=C[a];b=[q[3] for q in x if q[3]];l=[q[4] for q in x if q[4]]; h=sum(q[0] for q in x)/60
    print(f"{a} runs {len(x)} doll {sum(q[1] for q in x)} mean {S.mean(q[0] for q in x):.1f} median {S.median(q[0] for q in x):.1f} deaths/h {sum(q[2] for q in x)/h:.2f} births/min {S.mean(b) if b else 0:.1f} load {S.mean(l) if l else 0:.1f} | demons/h {len(c)/h:.2f} caught {sum(q[0] for q in c)/max(1,len(c)):.0%} unseen {sum(q[1]==0 for q in c)/max(1,len(c)):.0%}")
