"""How well the small copy follows the real game: the same fights, the same keys, side by side.
accuracy.py setup.bin still.film run.film out.json   (films come from film.sh)"""
import sys,json,struct,collections,ctypes as C,numpy as np,os
H=os.path.dirname(os.path.abspath(__file__)); L=C.CDLL(H+'/engine/native.so'); P=C.c_void_p; L.create.restype=P; L.create.argtypes=[C.c_int,C.c_int]; L.place.argtypes=[P,C.c_int,P,P]; L.scene.argtypes=[P,P]; L.one.argtypes=[P,C.c_int,C.c_int]; L.map.argtypes=[P,P]; L.setCalm(1)
NAME={1:'Slimes',16:'Mother Slime',59:'Lava Slime',60:'Hellbat',62:'Demon',24:'Fire Imp'}
def setup(f):
    d=open(f,'rb').read(); n,=struct.unpack_from('i',d); o=4; F=[]
    for _ in range(n):
        pl,life,mx,df,head,c=struct.unpack_from('6i',d,o); o+=24; m=[struct.unpack_from('5f',d,o+20*i) for i in range(c)]; o+=20*c; F.append((pl,head,[int(q[0]) for q in m]))
    return F
def films(f):
    R={}
    for l in open(f): a=l.split(' ',3); R[int(a[0])]=(int(a[1]),int(a[2]),json.loads(a[3]))
    return R
def split(fr):
    """player, life, {enemy: (x,y,life)}, shots"""
    e=fr.index(-1,3); M={fr[i]:(fr[i+1],fr[i+2],fr[i+3]) for i in range(3,e,4)}; return fr[0],fr[1],fr[2],M,fr[e+1:]
def mini(places,luck,acts,ticks):
    n=1; f=L.create(1,1); k=np.array([places],np.int32); u=np.array([luck],np.int32); L.place(f,1,k.ctypes.data,u.ctypes.data); o=np.zeros(1024,np.float32); out=[]
    for t in range(ticks):
        if t%3==0:
            c=L.scene(f,o.ctypes.data); m=int(o[16]); M={int(o[17+10*i]):(float(o[19+10*i]),float(o[20+10*i]),float(o[23+10*i])) for i in range(m)}; out.append((float(o[0]),float(o[1]),float(o[4]),M,bool(o[7])))
        mp=mini.mp; L.map(f,mp.ctypes.data) if t==0 else None; cx=int(o[0]/16)-mp[1]; cy=int(o[1]/16)-mp[2]
        if o[7] or cx<14 or cy<14 or cx>mp[3]-16 or cy>mp[4]-16: break
        a=acts(t//3); L.one(f,a%3-1,int(a>=3))
    L.scene(f,o.ctypes.data); return out,o.copy(),bool(o[7])
mini.mp=np.zeros(5,np.int32)
if __name__=='__main__':
    L.load(sys.argv[1].encode() if 0 else (H+'/../mini/train.bin').encode()); S=setup(sys.argv[1]); err=collections.defaultdict(lambda:collections.defaultdict(list)); hurt=collections.defaultdict(lambda:[0,0]); fights=[]; lived=[0,0,0]
    for pol,file in (('still',sys.argv[2]),('run',sys.argv[3])):
        for i,(pl,dead,F) in films(file).items():
            place,head,ids=S[i]; sim,last,gone=mini(place,500,lambda t:1 if pol=='still' else 1+head,840); worst=0; lived[0]+=1; lived[1]+=not dead; lived[2]+=not gone
            for t in (15,30,60,120):
                j=t//3
                if j>=len(F) or j>=len(sim): break
                x,y,l,M,_=split(F[j]); q=sim[j]; pe=((x-q[0])**2+(y-q[1])**2)**.5; err['Player'][t].append(pe)
                for k,(mx,my,ml) in M.items():
                    if k in q[3] and k<len(ids): e=((mx-q[3][k][0])**2+(my-q[3][k][1])**2)**.5; err[NAME[1 if ids[k]<0 else ids[k]]][t].append(e); worst=max(worst,e if t==60 else 0)
            if len(F)>20 and len(sim)>20: x=split(F[20]); fights.append(dict(i=i,place=place,pol=pol,off=round(worst),who=[NAME[1 if q<0 else q] for q in ids],life=[x[2],round(sim[20][2])],dead=[dead,int(gone)],n=len(F)))
    K=[dict(name=n,n=len(v[15]),**{f'e{t}':round(float(np.median(v[t])),1) for t in v},**{f'close{t}':round(100*float(np.mean(np.array(v[t])<24))) for t in v}) for n,v in err.items()]
    K.sort(key=lambda k:k.get('close60',0)); json.dump(dict(kinds=K,lived=lived,fights=fights),open(sys.argv[4],'w'))
    for k in K: print(k)
    print('fights, lived in the game, lived in the copy',lived)
