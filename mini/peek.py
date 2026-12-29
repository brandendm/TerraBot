import sys,time; from both import *
L.search.argtypes=[P,C.c_int,P,P,C.c_int,C.c_int,C.c_float,C.c_int,P,C.c_int]; L.spent.restype=C.c_long
def run(span,dice,way,T=(6,15,30),every=3,f='exam.bin',reps=1):
    a=Arena(f,1); m=a.places; ks=np.tile(np.arange(m),reps); a=Arena(f,len(ks)); a.place(ks,np.repeat(np.arange(reps),m)+500); T=np.array(T,np.int32); plan=np.ones((a.n,3),np.int32)
    h=np.array([tell(a,i)[3] for i in range(a.n)]); x0=np.array([tell(a,i)[109] for i in range(a.n)]); act=np.zeros(a.n,np.int32); t0=time.time(); d0=L.spent(1)
    for t in range(280): L.search(a.f,a.n,act.ctypes.data,plan.ctypes.data,span,dice,way,len(T),T.ctypes.data,every); L.once(a.f,a.n,act.ctypes.data,a.o.ctypes.data)
    S=np.array([tell(a,i) for i in range(a.n)]); w=time.time()-t0; print('span %d dice %d way %.2f T %s every %d: lived %.3f hurt %.1f kills %.2f speed %.2f | %.1f ms a decision'%(span,dice,way,T,every,1-S[:,4].mean(),S[:,108].mean(),S[:,6].mean(),(h*(S[:,109]-x0)/np.maximum(1,S[:,5]))[h!=0].mean(),2000*w/(L.spent(1)-d0)),flush=True)
if __name__=='__main__':
    for q in [(60,1,0),(60,1,.1),(60,1,.1,(6,20),6),(60,1,.1,(12,),6),(90,1,.1,(6,20),6),(45,1,.1,(6,20),6),(60,2,.1,(6,20),6),(60,1,.3,(6,20),6)]: run(*q)
