# learn.py MINUTES OUT [START ...]: a network teaches itself the Twins (PPO). Nobody shows it anything; it plays, and does more of what worked. Starts from the best net so far.
import ctypes as C,numpy as np,torch,torch.nn as nn,time,sys,os,json
torch.set_num_threads(os.cpu_count()); here=os.path.dirname(os.path.abspath(__file__)); L=C.CDLL(here+'/twins.so'); OBS=L.obs(); P=lambda a:a.ctypes.data_as(C.c_void_p)
class Arena:
    def __init__(s,n,seed,g=None):
        s.n=n; s.f=np.zeros(n*L.size(),np.uint8); s.o=np.zeros((n,OBS),np.float32); s.r=np.zeros(n,np.float32); s.d=np.zeros(n,np.uint8); s.st=np.zeros((n,3),np.float32)
        G=np.array(g,np.int32) if g else None; L.begin(P(s.f),n,C.c_uint(seed),P(G) if g else None); L.see(P(s.f),n,P(s.o))
    def step(s,a): a=a.astype(np.int32); L.step(P(s.f),s.n,P(a),P(s.r),P(s.d),P(s.o),P(s.st)); return s.o,s.r,s.d,s.st
class Net(nn.Module):
    def __init__(s,H=256):
        super().__init__(); f=lambda k:nn.Sequential(nn.Linear(OBS,H),nn.ReLU(),nn.Linear(H,128),nn.ReLU(),nn.Linear(128,k)); s.p=f(9); s.v=f(1); nn.init.orthogonal_(s.p[4].weight,.01)
# life, defense, damage of a hit, ticks between shots, wing time, half the runway in pixels, floors
GEAR={'today: repeater, 6 defense, no wings':[300,6,74,19,0,672,1],'adamantite armor':[400,36,82,19,0,1600,3],'adamantite and wings':[400,36,82,19,100,1600,3],'hallowed, wings, better arrows':[400,50,100,17,130,1600,3]}
def exam(act,n=400):
    out={}
    for k,g in GEAR.items():
        A=Arena(n,99,g); seen=np.zeros(n,bool); res=np.zeros((n,3)); o=A.o
        while not seen.all(): o,r,d,st=A.step(act(o)); new=(d>0)&~seen; res[new]=st[new]; seen|=d>0
        out[k]=[round(float((res[:,0]==2).mean()),3),round(float(res[:,1].mean()),3),round(float(np.median(res[:,2])))]
    return out
def play(net): return lambda o: net.p(torch.from_numpy(o)).argmax(-1).numpy()
def away(o):  # the hand-written way: away from Spazmatism, jump when it charges
    x=np.where(o[:,21]>0,o[:,22],o[:,37]); return ((x<0)*2+3*(o[:,30]>0)).astype(int)
def flat(net): return np.concatenate([np.concatenate([m.weight.detach().numpy().ravel(),m.bias.detach().numpy().ravel()]) for m in net.p if isinstance(m,nn.Linear)]).astype('<f4').tobytes()
def show(net,rows,d):
    # For the game and its charts: the net as it is now and how it got there. A loop outside sends it to the branch brain-live-N.
    if not d: return
    os.makedirs(d,exist_ok=True); open(d+'/net.tmp','wb').write(flat(net)); os.replace(d+'/net.tmp',d+'/net.bin'); open(d+'/curve.tmp','w').write('\n'.join(rows)+'\n'); os.replace(d+'/curve.tmp',d+'/curve.csv')
def main():
    mins,out=float(sys.argv[1]),sys.argv[2]; torch.manual_seed(int(os.environ.get('SEED',1))); net=Net(); steps=0
    for s in sys.argv[3:]:
        if os.path.exists(s): net.load_state_dict(torch.load(s)); print('goes on from',s)
    L.mix(C.c_float(float(os.environ.get('NOWINGS',.5))),C.c_float(float(os.environ.get('SHORT',0)))); live=os.environ.get('LIVE',''); rows=['minute,fights,won,gone,seconds,exam_none,exam_adamantite,exam_wings,exam_hallowed']; sent=-1e9
    N,T=1024,128; GAM,LAM=.997,.95; LR=float(os.environ.get('LR',3e-4)); ENT=float(os.environ.get('ENT',.004)); opt=torch.optim.Adam(net.parameters(),LR,eps=1e-5); A=Arena(N,int(time.time())); o=torch.from_numpy(A.o.copy()); t0=time.time(); roll=np.zeros((0,3)); k=0; fights=0
    while (used:=time.time()-t0)<mins*60:
        for g in opt.param_groups: g['lr']=LR*max(.1,1-used/mins/60)
        X=torch.empty(T,N,OBS); Ac=torch.empty(T,N,dtype=torch.long); Lp=torch.empty(T,N); V=torch.empty(T+1,N); R=torch.empty(T,N); D=torch.empty(T,N); St=[]
        with torch.no_grad():
            for t in range(T):
                X[t]=o; q=net.p(o).log_softmax(-1); a=torch.distributions.Categorical(logits=q).sample(); Ac[t]=a; Lp[t]=q.gather(-1,a[:,None])[:,0]; V[t]=net.v(o)[:,0]
                ob,r,d,st=A.step(a.numpy()); o=torch.from_numpy(ob.copy()); R[t]=torch.from_numpy(r); D[t]=torch.from_numpy((d>0).astype(np.float32)); St.append(st[d>0].copy())
            V[T]=net.v(o)[:,0]; G=torch.zeros(T+1,N)
            for t in reversed(range(T)): G[t]=R[t]+GAM*V[t+1]*(1-D[t])-V[t]+GAM*LAM*(1-D[t])*G[t+1]
        adv=G[:T].reshape(-1); ret=(G[:T]+V[:T]).reshape(-1); x=X.reshape(-1,OBS); ac=Ac.reshape(-1); lp=Lp.reshape(-1); adv=(adv-adv.mean())/(adv.std()+1e-6)
        for e in range(3):
            for i in torch.randperm(len(x)).split(8192):
                q=net.p(x[i]).log_softmax(-1); l=q.gather(-1,ac[i][:,None])[:,0]; ra=(l-lp[i]).exp(); ent=-(q.exp()*q).sum(-1).mean()
                loss=-torch.min(ra*adv[i],ra.clamp(.8,1.2)*adv[i]).mean()+.5*((net.v(x[i])[:,0]-ret[i])**2).mean()-ENT*ent; opt.zero_grad(); loss.backward(); nn.utils.clip_grad_norm_(net.parameters(),.5); opt.step()
        steps+=N*T; k+=1; S=np.concatenate(St); fights+=len(S); roll=np.concatenate([roll,S])[-4000:]
        if k%20==0: print(f'{used/60:6.1f} min {steps/1e6:7.1f}M moves {fights:8d} fights | won {(roll[:,0]==2).mean():.3f} their life gone {roll[:,1].mean():.3f} seconds {np.median(roll[:,2]):.0f} | ent {ent.item():.2f}',flush=True)
        if live and used-sent>=600 and len(roll)>=1000:
            sent=used
            with torch.no_grad(): e=exam(play(net),100)
            rows.append(f'{used/60:.0f},{fights},{(roll[:,0]==2).mean():.3f},{roll[:,1].mean():.3f},{np.median(roll[:,2]):.0f},'+','.join(f'{v[0]:.2f}' for v in e.values())); show(net,rows,live)
    torch.save(net.state_dict(),out); open(out+'.csv','w').write('\n'.join(rows)+'\n')
    with torch.no_grad(): json.dump({'exam':exam(play(net)),'fights':fights,'moves':steps},open(out+'.json','w'))
    print(open(out+'.json').read())
if __name__=='__main__': main()
