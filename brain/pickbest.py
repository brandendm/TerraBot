"""pickbest.py DIR OUT: the same exam for every learner's newest network, those of the mod and the best so far; the winners go to OUT for the game, which takes them over by itself (Nets.cs).
DIR/move/*.bin and DIR/twins/*.bin are the candidates; best.bin in each is the one that is out now and stays unless it is clearly beaten (two standard errors, on a second exam with new trips)."""
import sys,os,glob,hashlib,time,json,re,numpy as np,torch,torch.nn as nn
D,O=sys.argv[1:3]; os.makedirs(O,exist_ok=True); MAKE=1; here=os.path.dirname(os.path.abspath(__file__)); rows=[]
def into(net,f):
    b=np.fromfile(f,'<f4'); at=0
    if len(b)!=sum(p.numel() for p in net.p.parameters()) or not np.isfinite(b).all(): return None
    with torch.no_grad():
        for m in net.p:
            if isinstance(m,nn.Linear):
                for p in (m.weight,m.bias): p.copy_(torch.from_numpy(b[at:at+p.numel()].copy()).view_as(p)); at+=p.numel()
    return net
def pick(kind,fresh,score,small,big):
    F=sorted(glob.glob(f'{D}/{kind}/*.bin')); S={}; same={}
    for f in F:
        h=hashlib.sha256(open(f,'rb').read()).hexdigest()
        if h in same: continue
        net=into(fresh(),f)
        if net is None: print('does not fit',f); continue
        same[h]=f; S[f]=score(net,small,99); print(kind,os.path.basename(f),[round(v,3) for v in S[f][:3]],flush=True)
    if not S: return
    now=f'{D}/{kind}/best.bin'; now=now if now in S else max(S,key=lambda f:S[f][0]) ; top=[f for f in sorted(S,key=lambda f:-S[f][0]) if f!=now][:2]; res={f:score(into(fresh(),f),big,4711) for f in [now]+top}; best=now
    for f in top:
        d=res[f][0]-res[best][0]; e=(res[f][3]**2+res[best][3]**2)**.5; print(kind,'second exam',os.path.basename(f),round(d,4),'+-',round(e,4)); best=f if d>2*e else best
    b=open(best,'rb').read(); open(f'{O}/{kind}.bin','wb').write(b); who=os.path.basename(best)[:-4]; when=time.strftime('%d %b %H:%M',time.gmtime())
    old=[l.split('|') for l in open(f'{D}/best.txt')] if os.path.exists(f'{D}/best.txt') else []; old=[l for l in old if l[0]==kind]
    if who=='best' and old: when,who=old[0][4],old[0][5].strip()
    rows.append(f"{kind}|{MAKE}|{hashlib.sha256(b).hexdigest()}|{100*res[best][1]:.0f}% {'there' if kind=='move' else 'won'}, {100*res[best][2]:.0f}% dead|{when}|{who}")
def trips(net,f,n,seed=7):
    """n tries at a stuck place from its own start with its own gear: 1 dead, 2 there, for each."""
    import ctypes as C,lessons,movelearn as M; L=M.L; P=M.P; act=M.play(net); d=lessons.read(f); t=d['ground']; g=d['gear'] if d['gear'] is not None else np.array(M.wear(run=6),np.float32); z=L.size(); m=np.zeros(n*z,np.uint8); o=np.zeros((n,M.OBS),np.float32); st=np.zeros(6,np.float32); over=np.zeros(n,int); at=lambda i:C.c_void_p(int(m.ctypes.data+i*z))
    for i in range(n): L.place(at(i),P(t),P(g),*map(int,d['start']),*map(int,d['goal']),C.c_uint(i*104729+seed))
    for _ in range(2000):
        live=np.nonzero(over==0)[0]
        if not len(live): break
        L.see(P(m),n,P(o)); a=act(o).astype(np.int32)
        for i in live: q=a[i].copy(); over[i]=L.one(at(i),P(q),P(st))
    return over
def moves():
    import movelearn as M; M.lands('test'); sets={**M.SETS,**{k:v for k,v in list(M.AFTER.items())}}; I=here+'/../data/stuck/index.txt'; hard=[here+'/../data/stuck/'+l for l in (open(I).read().split() if os.path.exists(I) else []) if os.path.exists(here+'/../data/stuck/'+l)][:24]
    def score(net,n,seed):
        e=M.exam(net,n,seed,sets); v=list(e.values()); k=len(v); s=[a[0]-.5*a[1]+.02*a[3] for a in v]; err=(sum((a[0]*(1-a[0])+.25*a[1]*(1-a[1])+a[0]*a[1]) for a in v)/n)**.5/k; all_=sum(s)/k
        # A quarter of the mark is for the places where real games got stuck. Without them a network that had learned four of those (0 to 49% before, 98 to 100% after, 2 January) was passed over, because on ordinary trips it was only a little better.
        if hard:
            q=max(10,n//10); h=[trips(net,f,q,seed) for f in hard]; there=[(o==2).mean() for o in h]; w=.25; all_=(1-w)*all_+w*sum((o==2).mean()-.5*(o==1).mean() for o in h)/len(h); err=(((1-w)*err)**2+(w*1.5/len(h))**2*sum(p*(1-p) for p in there)/q)**.5; print('   stuck places',round(100*sum(there)/len(h)),'%',flush=True)
        return all_,sum(a[0] for a in v)/k,sum(a[1] for a in v)/k,err
    pick("move",M.Net,score,80,400)
def twins():
    import learn as T
    def score(net,n,seed):
        act=T.play(net); W=[];L=[]; R=0
        for k,g in T.GEAR.items():
            A=T.Arena(n,seed,g); seen=np.zeros(n,bool); res=np.zeros((n,3)); o=A.o
            while not seen.all(): o,r,d,st=A.step(act(o)); new=(d>0)&~seen; res[new]=st[new]; seen|=d>0
            W.append((res[:,0]==2).mean()); L.append(res[:,1].mean())
        k=len(W); return sum(2*w+l for w,l in zip(W,L))/k,sum(W)/k,1-sum(W)/k,2.5*(sum(w*(1-w) for w in W)/n)**.5/k
    pick('twins',T.Net,score,400,1500)
def spots():
    # How the winner does on every spot that was sent from the game: 200 trips each from its own start with its own gear. data/spots.csv: number, percent when first looked at, percent now, name.
    import csv,ctypes as C,lessons,movelearn as M; L=M.L; P=M.P; F=sorted(glob.glob(here+'/lessons/spot *.lvl'))[-30:]+sorted(glob.glob(here+'/../data/stuck/*.lvl'))[:80]; out=here+'/../data/spots.csv'; old={r['spot']:r for r in csv.DictReader(open(out))} if os.path.exists(out) else {}
    net=into(M.Net(),f'{O}/move.bin'); act=M.play(net); rows=[]; n=200
    for f in F:
        d=lessons.read(f); k=os.path.basename(f)[:-4]; k=k[5:] if k.startswith('spot ') else k; t=d['ground']; g=d['gear'] if d['gear'] is not None else np.array(M.wear(run=6),np.float32); z=L.size(); m=np.zeros(n*z,np.uint8); o=np.zeros((n,M.OBS),np.float32); st=np.zeros(6,np.float32); over=np.zeros(n,int); at=lambda i:C.c_void_p(int(m.ctypes.data+i*z))
        for i in range(n): L.place(at(i),P(t),P(g),*map(int,d['start']),*map(int,d['goal']),C.c_uint(i*104729+7))
        for _ in range(2000):
            live=np.nonzero(over==0)[0]
            if not len(live): break
            L.see(P(m),n,P(o)); a=act(o).astype(np.int32)
            for i in live: q=a[i].copy(); over[i]=L.one(at(i),P(q),P(st))
        v=round(100*float((over==2).mean())); rows.append((k,old.get(k,{}).get('first',v),v)); print('spot',rows[-1],flush=True)
    with open(out,'w') as h: h.write('spot,first,now,\n'); [h.write(f'{a},{b},{c},\n') for a,b,c in rows]
moves(); twins()
if glob.glob(here+'/lessons/spot *.lvl') or glob.glob(here+'/../data/stuck/*.lvl'): spots()
open(f'{O}/best.txt','w').write('\n'.join(rows)+'\n'); print(open(f'{O}/best.txt').read())
