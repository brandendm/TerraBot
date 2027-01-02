"""Lessons and votes from the game (folder brain/lessons, made on the page "Watch a crowd"), ready for practice.

What keeps a clumsy lesson or vote from doing harm:
- They are at most a tenth of all trips (set_lessons), however many there are.
- A lesson without a way from start to goal is left out, and so is one that nobody at all has managed in 50 tries or more.
- The marks are never changed. "Well done" counts as an example only if that run arrived, was above the average of its crowd, and comes out the same when it is gone through once more here.
- An example pulls only a little (EXAMPLE in movelearn.py). "Not like that" only makes the place come up more often.
- And as always the network of a round is kept only if it does better than the old one on worlds neither has seen (movekeep.py).
"""
import glob,gzip,os,sys,struct,numpy as np
here=os.path.dirname(os.path.abspath(__file__)); N=220*150
def text(b): n=b[0]; return b[1:1+n].decode(),b[1+n:]
def read(f):
    b=gzip.open(f).read(); kind,b=text(b)
    if kind=='lesson 1':
        v=struct.unpack('<9i',b[:36]); t=np.frombuffer(b[36:36+N],np.uint8).copy(); g=np.frombuffer(b[36+N:36+N+72],'<f4').copy() if len(b)>=36+N+72 else None; return dict(kind='lesson',gear=g,start=v[:2],goal=v[2:4],blank=v[6],runs=v[7],made=v[8],ground=t)
    if kind=='run 1':
        v=struct.unpack('<10i',b[:40]); g=np.frombuffer(b[40:120],'<f4'); t=np.frombuffer(b[120:120+N],np.uint8).copy(); n=struct.unpack('<i',b[120+N:124+N])[0]; k=np.frombuffer(b[124+N:124+N+n],np.uint8).reshape(-1,5).astype(np.int32)
        return dict(kind='run',start=v[:2],goal=v[2:4],vote=v[4],over=v[5],seed=v[6],loosen=v[7],blank=v[8],gear=g[:18].copy(),score=g[18],average=g[19],ground=t,keys=k)
    raise ValueError(kind)
# What kills the bot in whole games, by the names of brain/foes.h: half of the monsters in practice come in that proportion.
KIN=['Possessed Armor','Armored Skeleton','Skeleton','Chaos Elemental','Basilisk','Antlion Charger','Wall Creeper','Herpling','Illuminant Slime|Toxic Sludge|Corrupt Slime|Lava Slime','Illuminant Bat','Giant Bat','Cave Bat','Hellbat','Wraith','Floaty Gross','Dune Splicer','World Feeder|Digger|Bone Serpent|Tomb Crawler','Skeleton Archer|Flaming Arrow','Fire Imp|Burning Sphere|Demon|Demon Sickle']
def mix(L,C,P,say=print):
    import json
    try: foes=json.load(open(here+'/../data/loop.json'))['foes']
    except Exception: return
    assert L.kins()==len(KIN); w=np.array([sum(foes.get(k,0) for k in n.split('|')) for n in KIN],np.float32); L.set_mix(P(w),len(w)); say('monsters by what kills the bot:',{n.split('|')[0]:round(float(v/w.sum()),2) for n,v in zip(KIN,w) if v>0} if w.sum() else 'none')
done=set()
def load(L,C,P,OBS,keep,say=print):
    """Hands the lessons to move.so; gives back the looks and keys of the good examples."""
    X=[];A=[];places=examples=left=0; L.use_mix(0)
    for f in sorted(glob.glob(here+'/lessons/*.lvl')+glob.glob(here+'/lessons/*.run')+glob.glob(here+'/../data/stuck/*.lvl')):
        if f in done: continue   # taken before; new ones come in while a round runs
        done.add(f)
        try: d=read(f)
        except Exception as e: say('left out',os.path.basename(f),e); left+=1; continue
        t=d['ground']
        if len(t)!=N or t.max()>13 or d['blank'] not in (1,2): say('left out',os.path.basename(f),'not an empty hall, and not sent by its owner'); left+=1; continue
        if d['kind']=='lesson' and d['runs']>=50 and d['made']==0 and not os.path.basename(f).startswith('spot '): say('left out',os.path.basename(f),'nobody has ever managed it'); left+=1; continue   # one that was sent counts even so: that it is hard is the point
        keep.append(t); L.lesson(P(t),*map(int,d['start']),*map(int,d['goal'])); places+=1; d['gear'] is not None and np.isfinite(d['gear']).all() and L.lesson_gear(P(d['gear']))
        if d['kind']!='run' or d['vote']<1 or d['over']!=2 or d['score']<d['average']: continue
        m=np.zeros(L.size(),np.uint8); st=np.zeros(6,np.float32); o=np.zeros(OBS,np.float32); L.place(P(m),P(t),P(d['gear']),*map(int,d['start']),*map(int,d['goal']),C.c_uint(d['seed']&0xffffffff)); d['loosen'] and L.loosen(P(m)); x=[];over=0
        for k in d['keys']:
            L.see(P(m),1,P(o)); x.append(o.copy()); k=k.copy(); over=L.one(P(m),P(k),P(st))
            if over: break
        if over!=2: say(os.path.basename(f),'does not come out the same here: a place only'); continue
        X+=x; A+=list(d['keys'][:len(x)]); examples+=1
    L.use_mix(1); say(f'{places} lessons, {examples} examples with {len(X)} looks, {left} left out'); return (np.array(X,np.float32),np.array(A,np.int64)) if X else None
if __name__=='__main__':
    for f in sys.argv[1:]: d=read(f); print(os.path.basename(f),{k:(v if not hasattr(v,'__len__') or len(v)<20 else f'{len(v)} long') for k,v in d.items()})
