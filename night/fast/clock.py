"""Fast version 2: a run as a handful of events on Terraria's own clock. Rules are the game's; prices come from real games.
Rules: day until 11.25 min, then 9 min night and 15 min day in turn. A townsperson at most every 2 min, by day: Merchant (50 silver), Nurse (life crystal), Demolitionist (explosive, Merchant).
The Guide moves by night only."""
import json,re,sys,numpy as np
def night(t): return ((t-11.25)%24)<9
def dusk(t): return np.where(night(t),t,t+(24-((t-11.25)%24)))          # the first moment at or after t that is night
def check(t):                                                             # next 2-minute look for a townsperson, by day
    k=np.ceil(t/2)*2
    for _ in range(8): k=np.where(night(k),k+2,k)
    return k
def load(run):
    out=[]
    for r in json.load(open('/root/ab/games.json')):
        if r['run']!=run: continue
        t=open(r['f'],errors='replace').read(); g=lambda p:(lambda m:float(m[1]) if m else np.nan)(re.search(p,t)); s=lambda p:(lambda m:int(m[1])/3600 if m else np.nan)(re.search(p,t))
        out.append(dict(arm=r['name'].split('-')[0],seed=r['name'].split('-')[1],coin=g(r'FIRST 50 silver at ([\d.]+)'),expl=g(r'FIRST explosive at ([\d.]+)'),life=g(r'FIRST life at ([\d.]+)'),mer=g(r'FIRST Merchant at ([\d.]+)'),dem=g(r'FIRST Demolitionist at ([\d.]+)'),
          c=(r['first4'] or np.nan)/3600,f5=(r['first5'] or np.nan)/3600,bridge=s(r'\[(\d+)\] bridge done'),room=s(r"\[(\d+)\] the Guide's room is done"),dug=s(r'\[(\d+)\] the Guide is in, at'),woke=s(r'\[(\d+)\] the Wall of Flesh woke'),wokes=len(re.findall('the Wall of Flesh woke',t)),won=r['won']/3600 if r['won'] else np.nan,doll=s(r'\[(\d+)\] got the Guide Voodoo')))
    return out
def col(R,k): return np.array([r[k] for r in R],float)
class Prices:
    def __init__(s,R):
        s.R=R; A={k:col(R,k) for k in R[0] if k not in('arm','seed')}; s.A=A
        ok=~np.isnan(A['coin'])&~np.isnan(A['expl'])&~np.isnan(A['life'])&~np.isnan(A['c']); s.first=np.stack([A[k][ok] for k in('coin','expl','life','c')],1)   # one world's luck stays together
        q=A['f5']-np.maximum(A['c'],A['dem']); s.shop=q[~np.isnan(q)]
        d=A['bridge']-A['f5']; s.down=d[~np.isnan(d)&(d>0)]
        m=A['room']-A['bridge']; s.room=m[~np.isnan(m)]; s.noroom=np.isnan(A['room']).mean()
        ready=np.maximum(A['bridge'],dusk(A['room'])); e=A['woke']-ready; use=~np.isnan(e)&~np.isnan(A['dug'])&(e>0); s.dig=e[use]
        x=A['doll']-A['bridge']; s.hunt=np.nanmean(np.where(np.isnan(x),40,x).clip(1,90))
        s.fight=(A['won']-A['woke'])[(A['wokes']==1)&~np.isnan(A['won'])&~np.isnan(A['woke'])]; s.p=(A['wokes'].sum()-(~np.isnan(A['won'])).sum())/max(1,A['wokes'].sum()); s.p=max(.03,s.p)
        o=(A['won']-A['woke'])[(A['wokes']>1)&~np.isnan(A['won'])]; s.again=o if len(o)>4 else np.array([15.,20,30])
def town(coin,expl,life):
    m=check(coin); n=check(np.maximum(m+.01,life)); d=check(np.maximum(m+.01,expl)); d=np.where(d==n,check(d+.01),d); return m,d
def play(P,n,rng,dig=None,coin=None,down=None,cave=None):
    k=rng.integers(len(P.first),size=n); C=P.first[k]; coinT=C[:,0] if coin is None else coin(C[:,0]); c=C[:,3] if cave is None else cave(C[:,3])
    m,d=town(coinT,C[:,1],C[:,2]); pick=lambda a:a[rng.integers(len(a),size=n)]
    f5=np.maximum(c,d)+pick(P.shop); b=f5+pick(P.down if down is None else down); room=b+pick(P.room); hunt=b+rng.exponential(P.hunt,n)+2
    ready=np.maximum(b,dusk(room))+pick(P.dig if dig is None else dig); ready=np.where(rng.random(n)<P.noroom,1e9,ready); w=np.minimum(ready,hunt)
    lost=rng.random(n)<P.p; return w+np.where(lost,pick(P.again),pick(P.fight)),d,f5,b,w
