# learn.py out minutes [start]: PPO. The network plays, sees what came of it, and does more of what worked.
import torch,torch.nn as nn,numpy as np,time,sys,os
from env import *
out,mins=sys.argv[1],float(sys.argv[2]); seed=int(os.environ.get('SEED','1')); torch.manual_seed(seed); torch.set_num_threads(os.cpu_count())
N,T=int(os.environ.get('N',512)),128; GAM,LAM=float(os.environ.get('GAM',0.99)),0.95; ENT=float(os.environ.get('ENT',0.006)); LR=float(os.environ.get('LR',4e-4)); COST=float(os.environ.get('COST',0.35)); H=int(os.environ.get('H',160))
class Net(nn.Module):
    def __init__(s):
        super().__init__(); s.a=nn.Linear(OBS,H); s.b=nn.Linear(H,96); s.p=nn.Linear(96,6); s.v=nn.Sequential(nn.Linear(OBS,H),nn.Tanh(),nn.Linear(H,64),nn.Tanh(),nn.Linear(64,1))
        for l,g in((s.a,1.4),(s.b,1.4),(s.p,0.01)): nn.init.orthogonal_(l.weight,g); nn.init.zeros_(l.bias)
    def pi(s,x): return s.p(torch.relu(s.b(torch.relu(s.a(x)))))
if __name__=='__main__':
    if len(sys.argv)>3: H=torch.load(sys.argv[3])['a.weight'].shape[0]   # as big as the one it goes on from
    net=Net(); 
    if len(sys.argv)>3: net.load_state_dict(torch.load(sys.argv[3]))
    opt=torch.optim.Adam(net.parameters(),LR,eps=1e-5); A=Arena(os.environ.get('LIB','train.bin'),N,seed); L.setCost(COST); L.setWander(float(os.environ.get('WANDER',0.85))); print('land',L.land(b'land.bin'),flush=True); o=torch.from_numpy(A.o.copy()); t0=time.time(); steps=0; k=0; best=-9; roll=np.zeros((0,5)); fights=0
    while time.time()-t0<mins*60:
        frac=(time.time()-t0)/(mins*60); lr=LR*max(0.08,1-frac)
        for g in opt.param_groups: g['lr']=lr
        X=torch.empty(T,N,OBS); Ac=torch.empty(T,N,dtype=torch.long); Lp=torch.empty(T,N); V=torch.empty(T+1,N); R=torch.empty(T,N); D=torch.empty(T,N); St=[]
        with torch.no_grad():
            for t in range(T):
                X[t]=o; q=net.pi(o).log_softmax(-1); a=(q-torch.log(-torch.log(torch.rand_like(q)+1e-9)+1e-9)).argmax(-1); Ac[t]=a; Lp[t]=q.gather(-1,a[:,None])[:,0]; V[t]=net.v(o)[:,0]
                ob,r,d,st=A.step(a.numpy()); o=torch.from_numpy(ob.copy()); R[t]=torch.from_numpy(r); D[t]=torch.from_numpy((d>0).astype(np.float32))
                R[t]+=torch.from_numpy((d==2).astype(np.float32))*GAM*V[t]   # ran out of time, not out of life
                if d.any(): St.append(st[d>0].copy())
            V[T]=net.v(o)[:,0]; G=torch.zeros(T+1,N)
            for t in reversed(range(T)): dl=R[t]+GAM*V[t+1]*(1-D[t])-V[t]; G[t]=dl+GAM*LAM*(1-D[t])*G[t+1]
        adv=G[:T].reshape(-1); ret=(G[:T]+V[:T]).reshape(-1); x=X.reshape(-1,OBS); ac=Ac.reshape(-1); lp=Lp.reshape(-1); adv=(adv-adv.mean())/(adv.std()+1e-6); n=len(x); B=4096
        for e in range(3):
            for i in torch.randperm(n).split(B):
                xb=x[i]; q=net.pi(xb).log_softmax(-1); l=q.gather(-1,ac[i][:,None])[:,0]; ra=(l-lp[i]).exp(); ent=-(q.exp()*q).sum(-1).mean()
                loss=-torch.min(ra*adv[i],ra.clamp(.8,1.2)*adv[i]).mean()+0.5*((net.v(xb)[:,0]-ret[i])**2).mean()-ENT*ent
                opt.zero_grad(); loss.backward(); nn.utils.clip_grad_norm_(net.parameters(),0.5); opt.step()
        steps+=n; k+=1; S=np.concatenate(St) if St else np.zeros((0,5)); fights+=len(S); roll=np.concatenate([roll,S])[-6000:]
        if k%int(os.environ.get('SAY',15))==0:
            m=roll[:,3]>=0; print(f'{(time.time()-t0)/60:5.1f} min {steps/1e6:6.1f}M moves {fights:7d} fights | lived {1-roll[:,0].mean():.3f} lost {roll[:,1].mean():.3f} kills {roll[:,2].mean():.2f} speed {roll[m,3].mean():.2f} | ent {ent.item():.2f}',flush=True); torch.save(net.state_dict(),out)
    torch.save(net.state_dict(),out); net.eval()
    with torch.no_grad(): print('EXAM',exam('exam.bin',lambda o: net.pi(torch.from_numpy(o)).argmax(-1).numpy(),12)[0],flush=True)
