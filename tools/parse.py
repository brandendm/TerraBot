"""parse.py : reads every game under $AB/raw/RUN and writes $AB/games.json"""
import os; AB=os.environ.get('AB',os.path.expanduser('~/ab'))
import glob,re,json,os,sys
from multiprocessing import Pool
def one(f):
    t=open(f,errors='replace').read()
    if ' min at GOAL' not in t: return None
    g=[]
    for m in re.finditer(r'^\[(\d+)\] min at GOAL \d+ (\d) ([^|]*)\|([^|]*)\|',t,re.M): g.append((int(m[1]),int(m[2]),m[4].strip()))
    traj=[]
    for a,k,p in g:
        q=re.search(r'Life (\d+) of (\d+), defense (\d+) of (\d+)',p); 
        if q: traj.append((a,int(q[1]),int(q[3])))
    def first(pat):
        m=re.search(r'^\[(\d+)\] .*(?:'+pat+')',t,re.M); return int(m[1]) if m else None
    seg={}
    last=0
    for a,k,_ in g: seg[k]=seg.get(k,0)+a-last; last=a
    ch=[]
    for m in re.finditer(r'^\[(\d+)\] chest: (.*)',t,re.M):
        gg=re.search(r'Gold Coin(?: x(\d+))?',m[2]); ch.append((int(m[1]),int(gg[1] or 1) if gg else 0))
    return dict(f=f,run=f.split('/')[-4] if 'raw/' in f else 'local',name=f.split('/')[-1][:-4] if 'raw/' in f else f.split('/')[-2],start=int(re.match(r'\[(\d+)\]',t)[1]) if re.match(r'\[(\d+)\]',t) else 0,seg=seg,traj=traj,first3=next((x[0] for x in g if x[1]>=3),None),first4=next((x[0] for x in g if x[1]>=4),None),first5=next((x[0] for x in g if x[1]>=5),None),won=first('Wall defeated'),deaths=[int(x) for x in re.findall(r'^\[(\d+)\] died at',t,re.M)],end=g[-1][0],chests=ch,demo=first('Demolitionist'),lines=t.count('\n'))
if __name__=='__main__':
    F=glob.glob(AB+'/raw/**/*.log',recursive=True)
    with Pool(2) as p: R=[r for r in p.map(one,F,chunksize=16) if r]
    json.dump(R,open(AB+'/games.json','w')); print(len(F),len(R))
