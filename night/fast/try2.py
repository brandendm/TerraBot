import numpy as np,time
from clock import *
rng=np.random.default_rng(1); O=load('52388133296'); H=load('52377053171'); N=400000
S=lambda x:'%.1f/%.1f'%(np.nanmean(x),np.nanmedian(x))
P=Prices(O); t0=time.time(); T,d,f5,b,w=play(P,N,rng); print('runs a second: %.1f million'%(N/(time.time()-t0)/1e6))
A=P.A; print('mean/median       model      real'); 
for n,x,y in(('Demolitionist',d,A['dem']),('to hell from',f5,A['f5']),('bridge done',b,A['bridge']),('Wall awake',w,A['woke']),('won',T,A['won'])): print(f'{n:14}',S(x),S(y))
# hidden arms: prices from the other arms, only the one thing that differs exchanged for its own measured first-hand number
for a in 'bso':
    rest=[r for r in O if r['arm']!=a]; me=[r for r in O if r['arm']==a]; Q=Prices(rest); D=Prices(me).down
    x=play(Q,N,rng,down=D)[0]; y=play(Q,N,rng)[0]; print('arm',a,'model %.1f'%x.mean(),'real %.1f'%np.nanmean(col(me,'won')),'| others model %.1f real %.1f'%(y.mean(),np.nanmean(col(rest,'won'))))
