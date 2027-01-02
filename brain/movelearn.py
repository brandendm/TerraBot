# movelearn.py MINUTES OUT [START]: one network learns to get from A to B with whatever it carries (move.c). Nobody shows it how a hook or wings are used.   movelearn.py worth NET: what each item saves
import ctypes as C,numpy as np,torch,torch.nn as nn,time,sys,os,json,glob,gzip
torch.set_num_threads(os.cpu_count()); here=os.path.dirname(os.path.abspath(__file__)); L=C.CDLL(here+'/move.so'); OBS=L.obs(); P=lambda a:a.ctypes.data_as(C.c_void_p); HEADS=(3,3,10,2,6); keep=[]
TEST=2 # the last two worlds are never practised on
def lands(which):
    F=sorted(glob.glob(here+'/land/*.gz')); F=F[:-TEST] if which=='practice' else F[-TEST:] 
    for f in F: b=np.frombuffer(gzip.open(f).read(),np.uint8); w,h=b[:8].view(np.int32); g=b[8:].copy(); keep.append(g); L.land(P(g),int(w),int(h))
class Trips:
    def __init__(s,n,seed,g=None,far=0): s.n=n; s.m=np.zeros(n*L.size(),np.uint8); s.o=np.zeros((n,OBS),np.float32); s.r=np.zeros(n,np.float32); s.d=np.zeros(n,np.uint8); s.st=np.zeros((n,4),np.float32); G=np.array(g,np.float32) if g is not None else None; L.begin(P(s.m),n,C.c_uint(seed),P(G) if g is not None else None,far); L.see(P(s.m),n,P(s.o))
    def step(s,a): a=a.astype(np.int32).copy(order='C'); L.step(P(s.m),s.n,P(a),P(s.r),P(s.d),P(s.o),P(s.st)); return s.o,s.r,s.d,s.st
class Net(nn.Module):
    def __init__(s,H=320):
        super().__init__(); K=H//2; f=lambda k:nn.Sequential(nn.Linear(OBS,H),nn.ReLU(),nn.Linear(H,K),nn.ReLU(),nn.Linear(K,k)); s.p=f(sum(HEADS)); s.v=f(1); nn.init.orthogonal_(s.p[4].weight,.01)
        with torch.no_grad(): s.p[4].bias[6]=2.; s.p[4].bias[16]=2.; s.p[4].bias[18]=1.   # a hook and a dash now and then, not twenty times a second
def mask(o,q): # what one hasn't got can't be used
    q=q.clone(); no=o[:,3]==0; q[:,7:16]=torch.where(no[:,None],-1e9,q[:,7:16]); q[:,17]=torch.where(o[:,8]==0,-1e9,q[:,17]); q[:,19:24]=torch.where(o[:,OBS-11:OBS-6]==0,-1e9,q[:,19:24]); return q
def load(net,f): # an older net without hands gets them, and all it knew stays
    d=torch.load(f); n=net.state_dict(); k=len(d['p.4.bias'])
    if k<sum(HEADS): n['p.4.weight'][:k]=d['p.4.weight']; n['p.4.bias'][:k]=d['p.4.bias']; d['p.4.weight']=n['p.4.weight']; d['p.4.bias']=n['p.4.bias']
    w=d['p.0.weight'].shape[1]
    if w<OBS: # and one that never saw a monster gets eyes for them, blind at first
        for a in ('p.0.weight','v.0.weight'): z=torch.zeros_like(n[a]); z[:,:w]=d[a]; d[a]=z
    h,H=d['p.0.weight'].shape[0],n['p.0.weight'].shape[0]
    if h!=H and h<H: # a bigger one: the new cells listen from the start and get a say only as they learn
        for c in 'pv':
            for l,nxt in ((0,2),(2,4)):
                a=n[f'{c}.{l}.weight'].clone(); b=n[f'{c}.{l}.bias'].clone(); q=d[f'{c}.{l}.weight']; a[:q.shape[0],:q.shape[1]]=q; a[:q.shape[0],q.shape[1]:]=0; b[:q.shape[0]]=d[f'{c}.{l}.bias']; d[f'{c}.{l}.weight']=a; d[f'{c}.{l}.bias']=b
            q=d[f'{c}.4.weight']; a=torch.zeros(q.shape[0],H//2); a[:,:q.shape[1]]=q; d[f'{c}.4.weight']=a
    elif h>H: net.__init__(h)
    net.load_state_dict(d); return net
def parts(q): return [x.log_softmax(-1) for x in q.split(HEADS,-1)]
# run, jump speed, jump height, hook range, speed, count, wing time, cloud jumps, dash speed, rest, no fall damage
FOOT=[3,5.01,15,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0]
def wear(**k): g=list(map(float,FOOT)); names=['run','js','jh','hr','hs','hn','wings','cloud','ds','dd','nofall','pick','swing','blocks','life','def','dps','foes']; [g.__setitem__(names.index(a),b) for a,b in k.items()]; return g
DANGERS={'DANGER, lava: pickaxe, hook':wear(run=6,hr=300,hs=10,hn=1,pick=100,swing=18,blocks=50,life=400,**{'def':12}),'DANGER, cactus and sand: pickaxe, hook':wear(run=6,hr=300,hs=10,hn=1,pick=100,swing=18,blocks=50,life=400,**{'def':12}),'DANGER, cactus and sand: 200 life':wear(run=6,pick=55,swing=13,blocks=50,life=200,**{'def':8})}
SETS={'on foot':wear(),'Hermes Boots':wear(run=6),'Cloud in a Bottle':wear(cloud=1),'Shiny Red Balloon':wear(js=6.51,jh=20),'Lucky Horseshoe':wear(nofall=1),'Amethyst Hook':wear(hr=300,hs=10,hn=1),'Diamond-class Hook':wear(hr=440,hs=15,hn=1),'Ivy Whip':wear(hr=400,hs=14,hn=3),'Tabi':wear(ds=16.9,dd=20),'Shield of Cthulhu':wear(ds=14.5,dd=30),'Wings':wear(wings=100),'Boots and Amethyst Hook':wear(run=6,hr=300,hs=10,hn=1),'Boots, Ivy Whip, Cloud':wear(run=6,hr=400,hs=14,hn=3,cloud=1),'Boots and Wings':wear(run=6,wings=100),'Boots, Dual Hook, Wings, Tabi':wear(run=6.75,hr=440,hs=17,hn=3,wings=160,ds=16.9,dd=20,nofall=1),'Iron pickaxe':wear(pick=40,swing=13,blocks=50),'Pickaxe, Boots, Hook':wear(run=6,hr=300,hs=10,hn=1,pick=40,swing=13,blocks=50),'Molten Pickaxe, Boots, Hook':wear(run=6,hr=300,hs=10,hn=1,pick=100,swing=18,blocks=50),'Molten Pickaxe, everything':wear(run=6.75,hr=440,hs=17,hn=3,wings=160,ds=16.9,dd=20,nofall=1,pick=100,swing=18,blocks=50),'MONSTERS, caves':wear(run=6,hr=300,hs=10,hn=1,pick=40,swing=13,blocks=50,life=200,**{'def':12},dps=20,foes=3),'MONSTERS, after the Wall, today':wear(run=6,hr=300,hs=10,hn=1,pick=100,swing=18,blocks=50,life=400,**{'def':8},dps=40,foes=13),'MONSTERS, after the Wall, armored':wear(run=6,hr=440,hs=15,hn=1,pick=100,swing=18,blocks=50,life=400,**{'def':30},dps=70,foes=13)}; SETS.update(DANGERS)
def flat(net): return np.concatenate([np.concatenate([m.weight.detach().numpy().ravel(),m.bias.detach().numpy().ravel()]) for m in net.p if isinstance(m,nn.Linear)]).astype('<f4').tobytes()   # as Mover.cs reads it
AFTER={'today: 5 defense, no hook':wear(run=6,life=300,**{'def':5},dps=45,pick=100,swing=18,blocks=80,foes=13),'today: 5 defense, hook':wear(run=6,hr=400,hs=13,hn=1,life=300,**{'def':5},dps=45,pick=100,swing=18,blocks=80,foes=13),'molten armor, hook':wear(run=6,hr=400,hs=13,hn=1,life=400,**{'def':25},dps=60,pick=100,swing=18,blocks=80,foes=13),'good armor, hook':wear(run=6,hr=440,hs=15,hn=1,life=400,**{'def':40},dps=90,pick=100,swing=18,blocks=80,foes=13),'good armor, wings':wear(run=6,hr=440,hs=15,hn=1,wings=100,life=400,**{'def':40},dps=90,pick=100,swing=18,blocks=80,foes=13)}
def play(net):
    def act(o):
        with torch.no_grad(): x=torch.from_numpy(o); return torch.stack([torch.distributions.Categorical(logits=p).sample() for p in parts(mask(x,net.p(x)))],-1).numpy()
    return act
def exam(net,n=300,seed=99,sets=SETS):
    out={}; act=play(net)
    for k,g in sets.items():
        L.set_lesson(1 if 'DANGER, lava' in k else 2 if 'DANGER, cact' in k else -1)
        T=Trips(n,seed,g); seen=np.zeros(n,bool); res=np.zeros((n,4)); o=T.o
        while seen.mean()<1: o,r,d,st=T.step(act(o)); new=(d>0)&~seen; res[new]=st[new]; seen|=d>0
        there=res[:,0]==2; out[k]=[round(float(there.mean()),3),round(float((res[:,0]==1).mean()),3),round(float(res[:,1].mean()),3),round(float(res[there,3].sum()/max(1,res[there,2].sum())),2)]
    L.set_lesson(-1); return out
def together(net,folder): # several machines, one network: every few minutes each takes the middle of its own and what the others last sent (the workflow fetches it)
    mine=net.state_dict(); D=[]
    for f in sorted(glob.glob(folder+'/*.pt')):
        try: d=torch.load(f); D+=[d] if d.keys()==mine.keys() and all(d[k].shape==mine[k].shape and torch.isfinite(d[k]).all() for k in mine) else []
        except Exception as e: print('skipped',f,type(e).__name__)
    if D: net.load_state_dict({k:sum([mine[k]]+[d[k] for d in D])/(len(D)+1) for k in mine})
    return len(D)
def main():
    if sys.argv[1]=='flat': net=Net(); load(net,sys.argv[2]); open(sys.argv[3],'wb').write(flat(net)); return
    if sys.argv[1]=='worth':
        lands('test'); net=Net(); load(net,sys.argv[2]); print('share that got there, died, share of the way, blocks a second (of those that got there)'); [print(f'{k:32}',v) for k,v in exam(net,800,sets=AFTER if os.environ.get('SPECIAL')=='1' else SETS).items()]; return
    lands('practice'); mins,out=float(sys.argv[1]),sys.argv[2]; torch.manual_seed(int(os.environ.get('SEED',1))); net=Net(int(os.environ.get('H',320))); trips=steps=0
    for s in sys.argv[3:]:
        if os.path.exists(s): load(net,s); print('goes on from',s)
    import lessons; lessons.mix(L,C,P); L.set_price(C.c_float(float(os.environ.get('PRICE') or .5))); N,T=int(os.environ.get('N',1024)),64; EP=int(os.environ.get('EP',3)); TEAM=os.environ.get('TEAM',''); MB=int(os.environ.get('MB',8192)); GAM,LAM=float(os.environ.get('GAM',.99)),.95; LR=float(os.environ.get('LR',3e-4)); ENT=float(os.environ.get('ENT',.004)); opt=torch.optim.Adam(net.parameters(),LR,eps=1e-5); EX=lessons.load(L,C,P,OBS,keep); EX=EX and (torch.from_numpy(EX[0]),torch.from_numpy(EX[1])); fresh=time.time(); EXAMPLE=.02; L.set_special(int(os.environ.get('SPECIAL',0))); L.set_focus(int(os.environ.get('FOCUS',60))); A=Trips(N,int(time.time())%1000003+int(os.environ.get('SEED',1))*7919*1031); os.environ.get('REPLAY','0')=='1' and L.replays(N); o=torch.from_numpy(A.o.copy()); t0=time.time(); roll=np.zeros((0,4)); k=0; good=None; rows=['minute,trips,there,died,way,speed']; live=os.environ.get('LIVE',''); sent=-1e9; live and os.makedirs(live,exist_ok=True)
    while (used:=time.time()-t0)<mins*60:
        for g in opt.param_groups: g['lr']=LR*max(.1,1-used/mins/60)
        if time.time()-fresh>240:   # spots and runs that were sent while this round is on (the workflow fetches them)
            fresh=time.time(); m_=lessons.load(L,C,P,OBS,keep,lambda *a:None)
            if m_: m_=(torch.from_numpy(m_[0]),torch.from_numpy(m_[1])); EX=m_ if not EX else (torch.cat([EX[0],m_[0]]),torch.cat([EX[1],m_[1]])); print('new examples',len(m_[0]),flush=True)
        X=torch.empty(T,N,OBS); Ac=torch.empty(T,N,len(HEADS),dtype=torch.long); Lp=torch.empty(T,N); V=torch.empty(T+1,N); R=torch.empty(T,N); D=torch.empty(T,N); St=[]
        with torch.no_grad():
            for t in range(T):
                X[t]=o; q=parts(mask(o,net.p(o))); a=torch.stack([torch.distributions.Categorical(logits=x).sample() for x in q],-1); Ac[t]=a; Lp[t]=sum(x.gather(-1,a[:,i:i+1])[:,0] for i,x in enumerate(q)); V[t]=net.v(o)[:,0]
                ob,r,d,st=A.step(a.numpy()); o=torch.from_numpy(ob.copy()); R[t]=torch.from_numpy(r); D[t]=torch.from_numpy((d>0).astype(np.float32)); St.append(st[d>0].copy())
            V[T]=net.v(o)[:,0]; G=torch.zeros(T+1,N)
            for t in reversed(range(T)): G[t]=R[t]+GAM*V[t+1]*(1-D[t])-V[t]+GAM*LAM*(1-D[t])*G[t+1]
        adv=G[:T].reshape(-1); ret=(G[:T]+V[:T]).reshape(-1); x=X.reshape(-1,OBS); ac=Ac.reshape(-1,len(HEADS)); lp=Lp.reshape(-1); adv=(adv-adv.mean())/(adv.std()+1e-6)
        for e in range(EP):
            for i in torch.randperm(len(x)).split(MB):
                q=parts(mask(x[i],net.p(x[i]))); b=ac[i]; l=sum(z.gather(-1,b[:,j:j+1])[:,0] for j,z in enumerate(q)); ra=(l-lp[i]).clamp(-8,8).exp(); ent=-sum((z.exp()*z.clamp(min=-50)).sum(-1).mean() for z in q)
                loss=-torch.min(ra*adv[i],ra.clamp(.8,1.2)*adv[i]).mean()+.5*((net.v(x[i])[:,0]-ret[i])**2).mean()-ENT*ent
                if EX: j_=torch.randint(len(EX[0]),(512,)); loss=loss-EXAMPLE*sum(z.gather(-1,EX[1][j_][:,j:j+1])[:,0].clamp(min=-8).mean() for j,z in enumerate(parts(mask(EX[0][j_],net.p(EX[0][j_])))))   # a little towards what was praised
                opt.zero_grad()
                if not torch.isfinite(loss): print('skipped a step: ratio',float(ra.max()),'l',float(l.min()),float(lp[i].min()),'ret',float(ret[i].abs().max()),'adv',float(adv[i].abs().max()),flush=True); continue
                loss.backward(); nn.utils.clip_grad_norm_(net.parameters(),.5); opt.step()
        steps+=N*T; k+=1; S=np.concatenate(St); trips+=len(S); S=S[S[:,0]<10]; roll=np.concatenate([roll,S])[-4000:]
        if k%15==0 and len(roll) and True: w=roll[:,0]==2; rows.append(f'{used/60:.1f},{trips},{w.mean():.3f},{(roll[:,0]==1).mean():.3f},{roll[:,1].mean():.3f},{roll[w,3].sum()/max(1,roll[w,2].sum()):.2f}'); print(rows[-1],f'ent {ent.item():.2f}',flush=True); torch.save(net.state_dict(),out)
        if live and used-sent>=300 and len(rows)>1: sent=used; open(live+'/net.tmp','wb').write(flat(net)); os.replace(live+'/net.tmp',live+'/net.bin'); r=rows[1:]; open(live+'/curve.tmp','w').write('\n'.join(rows[:1]+r[::max(1,len(r)//40)])+'\n'); torch.save(net.state_dict(),live+'/full.tmp'); os.replace(live+'/full.tmp',live+'/full.pt'); os.replace(live+'/curve.tmp',live+'/curve.csv'); c=together(net,TEAM) if TEAM else 0; c and print('together with',c,flush=True)
    torch.save(net.state_dict(),out); open(out+'.csv','w').write('\n'.join(rows)+'\n'); print(json.dumps(exam(net,150,sets=AFTER if os.environ.get('SPECIAL')=='1' else SETS)))
if __name__=='__main__': main()
