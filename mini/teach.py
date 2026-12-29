"""teach.py out minutes [start.pt]: the look-ahead as the teacher. The network plays; at moments that matter the teacher works out what each of the six
moves would come to, and the network learns to pick the good ones. What it saw stays in the bag, so it never forgets an old lesson."""
import torch,torch.nn as nn,numpy as np,time,sys,os,ctypes as C
from env import *
E=os.environ.get; out,mins=sys.argv[1],float(sys.argv[2]); seed=int(E('SEED','1')); torch.manual_seed(seed); np.random.seed(seed); torch.set_num_threads(os.cpu_count())
N=int(E('N','384')); H=int(E('H','256')); H2=int(E('H2','128')); LR=float(E('LR','1e-3')); TAU=float(E('TAU','0.04')); SPAN=int(E('SPAN','60')); WAY=float(E('WAY','0.1')); BAG=int(E('BAG','2500000')); MIX=float(E('MIX','0.25')); PASS=float(E('PASS','1.0'))
L.teach.argtypes=[P,C.c_int,P,C.c_int,C.c_float,C.c_int]; L.state.argtypes=[P,C.c_int,P]; L.pick.argtypes=[P,P,C.c_int,P,C.c_int,C.c_float]
class Net(nn.Module):
    def __init__(s): super().__init__(); s.a=nn.Linear(OBS,H); s.b=nn.Linear(H,H2); s.p=nn.Linear(H2,6)
    def forward(s,x): return s.p(torch.relu(s.b(torch.relu(s.a(x)))))
net=Net()
if len(sys.argv)>3 and sys.argv[3]:
    sd=torch.load(sys.argv[3]); net.load_state_dict({k:v for k,v in sd.items() if k[0] in 'abp'})
opt=torch.optim.AdamW(net.parameters(),LR,weight_decay=1e-4)
A=Arena(E('LIB','train.bin'),N,seed); L.setWander(float(E('WANDER','0.85'))); L.land(b'land.bin'); o=A.o.copy(); st=np.zeros((N,2),np.float32)
X=np.zeros((BAG,OBS),np.float16); Q=np.zeros((BAG,6),np.float32); got=0; roll=np.zeros((0,5)); t0=time.time(); fights=0; say=t0; tg=tt=0; hurry=np.random.rand(N)<MIX
def learn(n,bs=2048):
    top=min(got,BAG); ls=0
    for _ in range(n):
        # Half of it from the newest lessons.
        i=np.concatenate([np.random.randint(0,top,bs//2),(got-1-np.random.randint(0,min(top,200000),bs//2))%BAG]); x=torch.from_numpy(X[i].astype(np.float32)); q=torch.from_numpy(Q[i]); d=(q-q.min(1,keepdim=True)[0]).clamp(max=1.5); w=0.15+d.max(1)[0].clamp(max=1)
        lp=net(x).log_softmax(-1); t=(-d/TAU).softmax(-1); loss=(w*((t*(t.clamp(min=1e-8).log()-lp)).sum(1)+ (lp.exp()*d).sum(1)*2)).mean()
        opt.zero_grad(); loss.backward(); nn.utils.clip_grad_norm_(net.parameters(),1.0); opt.step(); ls+=loss.item()
    return ls/n
loss=0
while time.time()-t0<mins*60:
    frac=(time.time()-t0)/(mins*60)
    for g in opt.param_groups: g['lr']=LR*(1-frac)**1.2+1e-5
    a0=time.time()
    for _ in range(40):
        with torch.no_grad(): act=net(torch.from_numpy(o)).argmax(-1).numpy().astype(np.int32)
        L.state(A.f,N,st.ctypes.data); p=np.where(st[:,0]<450,0.3,0.05); idx=np.flatnonzero((np.random.rand(N)<p)|hurry).astype(np.int32); q=np.zeros((len(idx),6),np.float32)
        if len(idx): L.pick(A.f,idx.ctypes.data,len(idx),q.ctypes.data,SPAN,WAY)
        # The teacher itself plays a few of the fights, so that good play is seen as well.
        h=hurry[idx]; act[idx[h]]=q[h].argmin(1); keep=np.flatnonzero(~h|(np.random.rand(len(idx))<0.35)); k=(got+np.arange(len(keep)))%BAG; X[k]=o[idx[keep]]; Q[k]=q[keep]; got+=len(keep)
        rnd=np.random.rand(N)<0.02; act[rnd]=np.random.randint(0,6,rnd.sum()); ob,r,d,s5=A.step(act); o=ob.copy()
        if d.any(): m=(d>0)&~hurry; roll=np.concatenate([roll,s5[m]])[-4000:]; fights+=int((d>0).sum()); hurry[d>0]=np.random.rand(int((d>0).sum()))<MIX*(1-frac)
    a1=time.time(); tg+=a1-a0
    if got>4000: loss=learn(int(20*PASS))
    tt+=time.time()-a1
    if time.time()-say>120:
        say=time.time(); m=roll[:,3]>=0; print(f'{(say-t0)/60:5.1f} min {got} lessons {fights} fights | lived {1-roll[:,0].mean():.3f} lost {roll[:,1].mean():.3f} speed {roll[m,3].mean():.2f} | loss {loss:.4f} | gather {tg/(tg+tt):.0%}',flush=True); torch.save(net.state_dict(),out)
torch.save(net.state_dict(),out)
with torch.no_grad(): print('EXAM',exam('exam.bin',lambda o: net(torch.from_numpy(o)).argmax(-1).numpy(),12)[0],flush=True)
