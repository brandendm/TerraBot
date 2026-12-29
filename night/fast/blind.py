from clock import *; import sys
O=load('52388133296'); P=Prices(O); N=1000000
def m(**k): return play(P,N,np.random.default_rng(7),**k)[0]
base=m(); q=lambda x:f'{x.mean()-base.mean():+.1f} mean, {np.median(x)-np.median(base):+.1f} median'
print('now %.1f'%base.mean(),'dig lag now: mean %.1f median %.1f'%(P.dig.mean(),np.median(P.dig)))
print('stick for the floor, about 1 to 2 min:',q(m(dig=np.array([1,1.3,1.6,2.]))))
for f in(.9,.75,.5): print(f'50 silver at {f} of the time:',q(m(coin=lambda c:c*f)))
for d in(2,5): print(f'caves {d} min shorter:',q(m(cave=lambda c:c-d)))
print('caves over as soon as the Demolitionist is there:',q(m(cave=lambda c:c*0)))
print('bridge 5 min sooner:',q(m(down=np.maximum(3,P.down-5))))
print('all: coin .5, caves -5, bridge -5, stick:',q(m(coin=lambda c:c*.5,cave=lambda c:c-5,down=np.maximum(3,P.down-5),dig=np.array([1,1.3,1.6,2.]))))
