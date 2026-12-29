"""Blind prediction for the Sticks test: what 12 sticks more and the bombs they cost do to a run, from games already played."""
import json,re,numpy as np
R=[r for r in json.load(open('/root/ab/games.json')) if r['run'] in('52436862252','52441015626','52388133296')]
X=[]
for r in R:
    t=open(r['f'],errors='replace').read(); m=re.search(r'bought \d+ bombs at [\d.]+ silver for the shaft, (\d+) in the bag',t); w=re.search(r'\[(\d+)\] the Wall of Flesh woke up, (\d+) dynamite',t)
    if not m or not r['won'] or not w or not r['first5']: continue
    nw=len(re.findall('the Wall of Flesh woke',t)); br=re.search(r'\[(\d+)\] bridge done',t)
    X.append((int(m[1]),int(w[2]),nw==1,r['won']/3600-int(w[1])/3600,(int(br[1])/3600-r['first5']/3600) if br else np.nan))
A=np.array(X,float); bombs,st,one,rest,down=A.T; ok=~np.isnan(down)
b=np.polyfit(bombs[ok],down[ok],1); print(len(A),'way down: %.1f min + %.3f a bomb'%(b[1],b[0]))
loss=rest[one==0].mean()-rest[one==1].mean(); print('a lost first fight costs %.1f min'%loss)
p=lambda s:np.interp(s,[20,22,24,30,36,40],[.55,.60,.67,.90,.93,.96])
def run(s,gold,n=200000,rng=np.random.default_rng(3)):
    g=rng.choice(gold,n); sticks=np.minimum(s,20+(g-0)//.2); left=np.maximum(0,g-(sticks-20)*.2); bm=np.minimum(170,left/.032); return ((1-p(sticks-1))*loss+b[0]*bm).mean()
gold=np.where(st>=36,8.,(bombs*.032+(np.minimum(st,24)-20)*.2)); base=run(24,gold)
for s in(30,36): print(f'Sticks={s} against 24: {run(s,gold)-base:+.1f} min')
