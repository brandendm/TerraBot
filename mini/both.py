# both.py setup out.bin reps | both.py compare out.bin real.txt policy : the same fights here and in the real game
import sys,struct,re,collections; from env import *; from cmp import net
F='train.bin'; L.tell.argtypes=[P,C.c_int,P]; L.once.argtypes=[P,C.c_int,P,P]; L.setCalm(1)
NAMES=['Slime','Mother','LavaSl','Hellbat','Demon','Imp','Ball','Sickle/lava']
def start(reps,luck0):
    a=Arena(F,1); m=a.places; ks=np.tile(np.arange(m),reps); a=Arena(F,len(ks)); o=a.place(ks,np.repeat(np.arange(reps),m)+luck0); return a,ks,o
def tell(a,i): b=np.zeros(120,np.float32); L.tell(a.f,i,b.ctypes.data); return b
def play(pol,reps,luck0,again=0):
    a,ks,o=start(reps,luck0); g=net(pol)[0] if pol.endswith('.pt') else None; h=np.array([tell(a,i)[3] for i in range(a.n)])
    x0=np.array([tell(a,i)[109] for i in range(a.n)])
    for t in range(280):
        act=g(o) if g else np.where(h>0,2,np.where(h<0,0,1)) if pol=='run' else np.full(a.n,1)
        act=np.ascontiguousarray(act,np.int32); L.once(a.f,a.n,act.ctypes.data,a.o.ctypes.data); o=a.o
    return ks,np.array([tell(a,i) for i in range(a.n)])
if __name__=='__main__':
    if sys.argv[1]=='setup':
        a,ks,_=start(int(sys.argv[3]),500); w=open(sys.argv[2],'wb'); w.write(struct.pack('i',a.n))
        for i in range(a.n): b=tell(a,i); n=int(b[7]); w.write(struct.pack('iiiiii',int(ks[i]),int(b[0]),int(b[1]),int(b[2]),int(b[3]),n)); w.write(b[8:8+5*n].tobytes())
        print(a.n,'fights')
    elif sys.argv[1]=='gate':
        # both.py gate still.txt run.txt : stops the training when the small copy and the real game no longer agree
        bad=0
        for pol,file in(('still',sys.argv[2]),('run',sys.argv[3])):
            R={}
            for l in open(file,errors='replace'):
                q=l.split()
                if len(q)>14 and q[0]=='LOOP': R[int(q[1])]=list(map(float,q[2:15]))
            ks,S=play(pol,1,500); idx=sorted(R); r=np.array([R[i] for i in idx]); s=S[idx]; a,b=1-s[:,4].mean(),1-r[:,0].mean(); print(pol,len(idx),'fights, lived here %.3f, in the game %.3f'%(a,b)); bad|=len(idx)<600 or abs(a-b)>0.06
            for k in range(7):
                x,y=s[:,100+k].mean(),r[:,4+k].mean(); off=abs(x-y)/max(x,y,.01); wrong=max(x,y)>2 and off>0.35; bad|=wrong; print('  %-12s %.1f %.1f %s'%(NAMES[k],x,y,'WRONG' if wrong else ''))
        print('NO MATCH' if bad else 'MATCH'); sys.exit(int(bad))
    else:
        R={}
        for l in open(sys.argv[2],errors='replace'):
            q=l.split()
            if len(q)>14 and q[0]=='LOOP': R[int(q[1])]=list(map(float,q[2:15]))
        ks,S=play(sys.argv[3],int(sys.argv[4]),500); idx=sorted(R); r=np.array([R[i] for i in idx]); s=S[idx]
        print(len(idx),'fights | lived  sim %.3f real %.3f | kills sim %.2f real %.2f | taken sim %.1f real %.1f'%(1-s[:,4].mean(),1-r[:,0].mean(),s[:,6].mean(),r[:,2].mean(),s[:,108].mean(),r[:,3].mean()))
        print('hurt a fight   '+'  '.join('%s %.1f/%.1f'%(NAMES[k],s[:,100+k].mean(),r[:,4+k].mean()) for k in range(8))+'  other real %.1f'%r[:,12].mean(),'(sim/real)')
