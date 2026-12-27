import ctypes as C, numpy as np, os
L=C.CDLL(os.path.join(os.path.dirname(os.path.abspath(__file__)),'fight.so')); L.create.restype=C.c_void_p; L.create.argtypes=[C.c_int,C.c_int]
P=C.c_void_p; L.see.argtypes=[P,C.c_int,P]; L.step.argtypes=[P,C.c_int,P,P,P,P,P]; L.place.argtypes=[P,C.c_int,P,P]; L.setCost.argtypes=[C.c_float]; L.setWander.argtypes=[C.c_float]
OBS=L.obsSize()
class Arena:
    def __init__(s,file,n,seed=1):
        s.places=L.load(file.encode()); s.n=n; s.f=L.create(n,seed); s.o=np.zeros((n,OBS),np.float32); s.r=np.zeros(n,np.float32); s.d=np.zeros(n,np.uint8); s.st=np.zeros((n,5),np.float32); L.see(s.f,n,s.o.ctypes.data)
    def step(s,a): a=np.ascontiguousarray(a,np.int32); L.step(s.f,s.n,a.ctypes.data,s.r.ctypes.data,s.d.ctypes.data,s.o.ctypes.data,s.st.ctypes.data); return s.o,s.r,s.d,s.st
    def place(s,k,luck): k=np.ascontiguousarray(k,np.int32);luck=np.ascontiguousarray(luck,np.int32); L.place(s.f,s.n,k.ctypes.data,luck.ctypes.data); L.see(s.f,s.n,s.o.ctypes.data); return s.o
def exam(file,act,reps=6,seed=0):
    """Every place reps times with the same luck for everybody. act(obs)->actions"""
    a=Arena(file,1); n=a.places*reps; a=Arena(file,n); o=a.place(np.tile(np.arange(a.places),reps),np.repeat(np.arange(reps),a.places)+1000*seed+7); fin=np.zeros(n,bool); R=np.zeros((n,4))
    for t in range(290):
        o,r,d,st=a.step(act(o)); new=(d>0)&~fin; R[new]=st[new][:,:4]; fin|=new
        if fin.all(): break
    m=R[:,3]>=0; return dict(lived=1-R[:,0].mean(),lost=R[:,1].mean(),kills=R[:,2].mean(),speed=R[m,3].mean(),n=n),R
