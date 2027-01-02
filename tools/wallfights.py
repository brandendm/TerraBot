import glob,re,sys,collections
R=[];S0=set()
for pat in sys.argv[1:]:
  for f in sorted(glob.glob(pat,recursive=True)):
    if 'three' not in f and 'four' not in f and 'two' not in f and '/d/' not in f and 0: continue
    L=open(f,errors='replace').read().splitlines();j=None;mx=None
    for i,l in enumerate(L):
        if 'Wall drop' in l: j=i
        if j and ('Wall of Flesh defeated' in l or 'not beaten' in l) :
            F=[x for x in L[j:i] if re.search(r'fight \d+s wall \d',x)]
            if F:
                lf=int(re.search(r'life (\d+) sticks',F[0])[1]); pre=[int(re.search(r'max (\d+)',x)[1]) for x in L[max(0,j-9000):j] if 'died at' in x]
                h=[int(m[1]) for x in L[max(0,j-4000):j+2] for m in [re.search(r'life (\d+)/(\d+)',x)] if m]
                M=[int(m[2]) for x in L[:j] for m in [re.search(r'life (\d+)/(\d+)',x)] if m]
                mxl=max(M[-1:] or [lf]); mxl=max(mxl,lf); st=int(re.search(r'sticks (\d+)',F[0])[1])
                R.append((lf,mxl,st,'defeated' in l and 'not' not in l))
            j=None
print(len(R),'fights won',sum(r[3] for r in R))
def T(n,k):
    d=collections.defaultdict(list)
    for r in R:d[k(r)].append(r[3])
    print(n,' '.join(f"{a}:{sum(v)}/{len(v)}={sum(v)/len(v):.0%}" for a,v in sorted(d.items())))
T('life/max',lambda r:min(10,int(10*r[0]/r[1]))/10); T('life',lambda r:r[0]//40*40); T('sticks',lambda r:r[2]//5*5); T('max',lambda r:r[1]//40*40)
