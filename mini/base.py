import numpy as np,time
from env import *
rng=np.random.default_rng(1)
def rnd(o): return rng.integers(0,6,len(o))
def still(o): return np.ones(len(o),int)
G=slice(16+8*14,None)
def run(o):
    d=np.sign(o[:,12]).astype(int); g=o[:,G].reshape(len(o),15,21,2); w=np.where(d>0,g[:,8,12,0]+g[:,7,12,0]+g[:,8,11,0],g[:,8,8,0]+g[:,7,8,0]+g[:,8,9,0])>0
    return (d+1)+3*((w|(o[:,3]>0))&(rng.random(len(o))<0.95))
for n,f in(('stands still',still),('random',rnd),('runs for the goal',run)):
    t=time.time(); print(n,exam('exam.bin',f)[0],round(time.time()-t,1),'s')
