# body.py: is the copy of the body in move.c right? Plays the keys of the real game's traces (drill "body") and says how far off it is after half a second, one and two.
import ctypes as C,numpy as np,glob,os,sys
here=os.path.dirname(os.path.abspath(__file__)); L=C.CDLL(here+'/move.so'); P=lambda a:a.ctypes.data_as(C.c_void_p); keep=[]
GEARS={}
def gear(s): return np.array([6.25 if s&8 and s&1 else 6 if s&1 else 3,5.01,15,440 if s&2 else 300 if s&4 else 0,14 if s&2 else 10,2 if s&2 else 1,100 if s&8 else 0,1 if s&16 else 0,16.9 if s&32 else 0,20,0,0,0,0,0,0,0,0],np.float32)
def load(f,i): b=np.fromfile(f,np.uint8); w,h=b[:8].view(np.int32); g=b[8:].copy(); keep.append(g); L.land(P(g),int(w),int(h)); return i
def main(d='/tmp/land'):
    only=sys.argv[2:]
    n=0
    for f in sorted(glob.glob(d+'/*.body*')):
        s=int(f.split('.body')[1])
        if only and str(s) not in only: continue
        load(f.split('.body')[0]+'.bin',n); parts=[]; 
        for l in open(f):
            v=l.split()
            if v[0]=='P': parts.append((tuple(map(float,v[1:])),[]))
            else: parts[-1][1].append(list(map(float,v)))
        E=[]; first=[]
        for (x,y),r in parts:
            r=np.array(r); a=r[:,:4].astype(np.int32).copy(order='C'); out=np.zeros((len(r),4),np.float32); m=np.zeros(L.size(),np.uint8); L.trace(P(m),n,int(x//16)-110,int(y//16)-75,C.c_float(x),C.c_float(y),P(gear(s)),P(a),len(r),P(out)); e=np.hypot(out[:,0]-r[:,4],out[:,1]-r[:,5]); E.append(e); w=np.nonzero(e>4)[0]; first.append((w[0] if len(w) else 999,x,y,r,out))
        E=np.array([np.pad(e,(0,240-len(e)),mode='edge') for e in E]); print(f'gear {s:2}: {len(E)} walks, off by more than a quarter block after 0.5 s {np.mean(E[:,29]>4):.0%}, 1 s {np.mean(E[:,59]>4):.0%}, 2 s {np.mean(E[:,119]>4):.0%}, 4 s {np.mean(E[:,239]>4):.0%}; middle {np.median(E[:,119]):.1f} px at 2 s'); n+=1
        if len(sys.argv)>1:
            for k,x,y,r,out in sorted(first,key=lambda q:q[0])[:int(sys.argv[1])]:
                if k==999: continue
                print('  start',x,y,'tick',k); [print('    ',r[j][:4].astype(int),'real',r[j][4:].round(2),'copy',out[j].round(2)) for j in range(max(0,k-3),min(k+2,len(r)))]
if __name__=='__main__': main()
