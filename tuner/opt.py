"""The tuner: cross-entropy search over the numbers in a parameter list.
ask state params tune.cs -> candidates file;  tell state results-dir -> next state;  exam results-dir -> verdict.
Every round all candidates play the same fights. The best quarter decides where the next round looks."""
import json,sys,random,re,glob,os,math
N=72; KEEP=18
def params(f): return [(q[0],float(q[1]),float(q[2])) for q in (l.split() for l in open(f)) if q and q[0]!='#']
def now(cs,name):
    a,_,b=name.partition('+')
    if b: return now(cs,a)-now(cs,b)
    m=re.search(r'\b'+name+r'\s*=\s*(-?[\d.]+)f?',open(cs).read()); return float(m[1])
def line(P,x):
    V={}
    for (n,lo,hi),v in zip(P,x):
        a,_,b=n.partition('+'); V[a]=lo+(hi-lo)*v+(V[b] if b else 0)
    return ';'.join(f'{k}={v:.4g}' for k,v in V.items())
def results(d):
    R={}
    for f in glob.glob(d+'/**/*.txt',recursive=True):
        for l in open(f,errors='replace'):
            m=re.search(r'CAND (\S+) (\d+) (\d+) (\d+) (\d+)',l)
            if m: k=R.setdefault(m[1],[0,0,0,0,[]]); w,n,d_,c=map(int,m.groups()[1:]); k[0]+=w;k[1]+=n;k[2]+=d_;k[3]+=c;k[4].append((os.path.basename(f),w/n,c/n))
    return R
what=sys.argv[1]
if what=='ask':
    st,pf,cs,out=sys.argv[2:6]; P=params(pf)
    S=json.load(open(st)) if os.path.exists(st) else None
    if not S or S['names']!=[p[0] for p in P]:
        x=[min(1,max(0,(now(cs,n)-lo)/(hi-lo))) for n,lo,hi in P]; S=dict(names=[p[0] for p in P],gen=0,mean=x,sd=[0.07]*len(P),log=[])
    rnd=random.Random(1000+S['gen']); X=[S['mean']]
    while len(X)<N-1:   # in pairs, one step this way and the same step back
        z=[rnd.gauss(0,1) for _ in P]
        for s in (1,-1): X.append([min(1,max(0,m+s*d*q)) for m,d,q in zip(S['mean'],S['sd'],z)])
    S['cands']=X[:N-1]; json.dump(S,open(st,'w'))
    open(out,'w').write('def|\n'+''.join(f'c{i}|{line(P,x)}\n' for i,x in enumerate(S['cands'])))
    print('round',S['gen'])
elif what=='tell':
    st,d,pf=sys.argv[2:5]; S=json.load(open(st)); R=results(d); P=params(pf)
    got=sorted((R[f'c{i}'][3]/R[f'c{i}'][1],i) for i in range(len(S['cands'])) if f'c{i}' in R and R[f'c{i}'][1]>0)
    if len(got)<KEEP*2: sys.exit('too few results')
    el=[S['cands'][i] for _,i in got[:KEEP]]; w=[math.log(KEEP+1)-math.log(k+1) for k in range(KEEP)]; sw=sum(w)
    new=[sum(a*e[j] for a,e in zip(w,el))/sw for j in range(len(P))]
    sd=[math.sqrt(sum(a*(e[j]-S['mean'][j])**2 for a,e in zip(w,el))/sw) for j in range(len(P))]
    S['mean']=[0.3*a+0.7*b for a,b in zip(S['mean'],new)]; S['sd']=[max(0.015,0.4*a+0.6*b) for a,b in zip(S['sd'],sd)]
    f=lambda k:(round(100*R[k][0]/R[k][1],1),round(R[k][3]/R[k][1]/3600,2)) if k in R else None
    S['log'].append(dict(gen=S['gen'],today=f('def'),middle=f('c0'),best=f(f'c{got[0][1]}'),top_quarter=round(sum(c for c,_ in got[:KEEP])/KEEP/3600,2),all=round(sum(c for c,_ in got)/len(got)/3600,2),fights=sum(r[1] for r in R.values())))
    S['gen']+=1; S.pop('cands'); S['set']=line(P,S['mean']); json.dump(S,open(st,'w'),indent=1)
    print('| round | today: won %, minutes | middle | best | fights |\n|---|---|---|---|---|'); [print(f"| {l['gen']} | {l['today']} | {l['middle']} | {l['best']} | {l['fights']} |") for l in S['log']]; print('\n`'+S['set']+'`')
elif what=='exam':
    R=results(sys.argv[2]); A=dict((f,(w,c)) for f,w,c in R['def'][4]); B=dict((f,(w,c)) for f,w,c in R['new'][4]); k=[f for f in A if f in B]
    for name,i,u in (('won',0,100),('minutes',1,1/3600)):
        D=[(B[f][i]-A[f][i])*u for f in k]; m=sum(D)/len(D); se=math.sqrt(sum((x-m)**2 for x in D)/(len(D)-1)/len(D)); print(f"{name}: today {sum(A[f][i] for f in k)/len(k)*u:.2f}, tuned {sum(B[f][i] for f in k)/len(k)*u:.2f}, difference {m:+.2f} +-{2*se:.2f}  ")
    print('fights each:',R['def'][1])
