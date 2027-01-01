import sys,time; sys.path.insert(0,'/home/claude/terrabot/brain'); from movelearn import *
Q=C.CDLL('/tmp/mv.so'); lands('test'); net=load(Net(),'/tmp/live4.pt'); S=L.size(); act=play(net); G=.99
def val(o):
    with torch.no_grad(): return net.v(torch.from_numpy(o)).squeeze(-1).numpy()
class View(Trips):
    def __init__(s,m): s.n=len(m)//S; s.m=m; n=s.n; s.o=np.zeros((n,OBS),np.float32); s.r=np.zeros(n,np.float32); s.d=np.zeros(n,np.uint8); s.st=np.zeros((n,4),np.float32); L.see(P(s.m),n,P(s.o))
def run(g,K,H,F,n=160,seed=4242,lesson=-1,V=True):
    L.set_lesson(lesson); T=Trips(n,seed,g); seen=np.zeros(n,bool); res=np.zeros((n,4)); k=0; o=T.o; torch.manual_seed(1)
    while seen.mean()<1:
        if K>1 and k%F==0:
            live=np.where(~seen)[0]; m=np.repeat(T.m.reshape(n,S)[live],K,0).reshape(-1).copy(); W=View(m); Q.reseed(P(W.m),W.n,C.c_uint(k*7+3)); on=np.ones(W.n,bool); tot=np.zeros(W.n); acts=[]; w=W.o
            for h in range(H):
                a=act(w); acts.append(a); w,r,d,_=W.step(a); tot+=on*r*G**h; on&=d==0
            if V: tot+=on*val(w)*G**H
            b=tot.reshape(-1,K).argmax(1)+np.arange(len(live))*K; plan=np.zeros((F,n,5),int)
            for f in range(F): plan[f,live]=acts[f][b]
        a=plan[k%F] if K>1 else act(o)
        o,r,d,st=T.step(a); new=(d>0)&~seen; res[new]=st[new]; seen|=d>0; k+=1
    t=res[:,0]==2; L.set_lesson(-1); return f'there {t.mean():.3f} dead {(res[:,0]==1).mean():.3f} speed {res[t,3].sum()/max(1,res[t,2].sum()):.1f}'
ks={'no hook':(wear(run=6,pick=100,swing=18,blocks=50),-1),'lava':(DANGERS['DANGER, lava: pickaxe, hook'],1),'monsters':(SETS['MONSTERS, caves'],-1)}
for nm,(g,l) in ks.items():
    for K,H,F in ((1,0,1),(8,30,8),(16,45,8)): t=time.time(); print(nm,'copies',K,'look ahead',H*4/60,'s:',run(g,K,H,F,lesson=l),f'({time.time()-t:.0f}s)',flush=True)
