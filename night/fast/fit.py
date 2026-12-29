"""Price tags from real games. Hidden arms never touch the fit."""
import json,re,sys,numpy as np
HIDE={('52273613653','w1'),('52273613653','w2'),('52273613653','w3'),('52279197226','x3'),('52289728385','q2'),('52209142098','c2'),('52209142098','c1')}
G=[r for r in json.load(open('../games.json')) if r['run']!='local' and r['traj'] and r['first4']]
A={}
for l in open('../arms.txt'):
    r,a=l.split(); n,s=a.split('~',1); A[(r,n)]=dict((x.split('=')[0],float(x.split('=')[1])) for x in s.split(';') if x)
use=[]
for r in G:
    k=(r['run'],r['name'].split('-')[0]); r['arm']=k; q=[x for x in r['traj'] if x[0]<=r['first4']]
    if not q: continue
    r['L'],r['D']=q[-1][1],q[-1][2]; a=A.get(k,{}); old=r['run'] in ('52199954699','52209142098','52214336897','52220845333')
    r['cap']=a.get('Cave',40); r['out']=(r['first4']-r['first3'])/3600>=r['cap']-1
    # The last bit of armor goes on after the last line of the log: it left because it had enough.
    if not r['out'] and not a.get('Sturdy'): r['L']=max(r['L'],a.get('Hearty',200 if old else 160)); r['D']=max(r['D'],a.get('Plated',9 if old else 7))
    use.append(r)
runs=sorted({r['run'] for r in use})
# How lucky the world was: strength gathered in the first 12 minutes underground, in thirds.
def early(r):
    t0=r['traj'][0][0]; q=[x for x in r['traj'] if x[0]<=min(t0+12*3600,r['first4'])][-1]; m=max(1,(q[0]-t0)/3600); return ((q[1]-100)/20+q[2]/2.0)/m
e=np.array([early(r) for r in use]); c1,c2=np.quantile(e,[.33,.67])
for r,x in zip(use,e): r['luck']=int(x>c1)+int(x>c2)
def feat(L,D,T,K): l=np.minimum(L,300)/100; d=np.minimum(D,14)/10; return np.stack([np.ones_like(l),l,l*l,d,d*d,l*d,T/30,(K==0)*1.,(K==2)*1.],-1)
tr=[r for r in use if r['arm'] not in HIDE]
w=[r for r in tr if r['won']]
L=np.array([r['L'] for r in w],float);D=np.array([r['D'] for r in w],float);T=np.array([r['first4']/3600 for r in w]);Y=np.array([(r['won']-r['first4'])/3600 for r in w])
F=feat(L,D,T,np.array([r['luck'] for r in w])); R=np.array([[r['run']==q for q in runs[1:]] for r in w],float)
X=np.hstack([F,R]); lam=np.diag([0]+[1]*8+[.5]*(len(runs)-1)); b=np.linalg.solve(X.T@X+lam,X.T@Y); res=Y-X@b
off=dict(zip(runs,[0]+list(b[9:]))); print('downstream R2',round(1-res.var()/Y.var(),3),'resid sd',round(res.std(),1),'coef',b[:9].round(2))
# chance of not finishing
Lx=np.array([r['L'] for r in tr],float);Dx=np.array([r['D'] for r in tr],float);Tx=np.array([r['first4']/3600 for r in tr]);Z=np.array([not r['won'] for r in tr],float)
Fx=feat(Lx,Dx,Tx,np.array([r['luck'] for r in tr]));c=np.zeros(9)
for _ in range(60):
    p=1/(1+np.exp(-Fx@c)); H=(Fx*(p*(1-p))[:,None]).T@Fx+np.diag([.01]+[3]*8); c+=np.linalg.solve(H,Fx.T@(Z-p)-np.array([0]+[3]*8)*c)
# caves, 20 s at a time
P=[]
for r in tr:
    t=r['traj']; s=t[0][0]
    for a,bb in zip(t,t[1:]):
        if a[0]>=r['first4'] or bb[0]-a[0]!=1200: continue
        P.append(((a[0]-s)/3600,a[1],a[2],bb[1]-a[1],bb[2]-a[2],r['luck']))
P=np.array(P); print(len(tr),'games',len(P),'cave steps')
S=[(r['first3']/3600,r['traj'][0][1],r['traj'][0][2],r['luck']) for r in tr]
with open('prices.txt','w') as f:
    f.write(' '.join(map(str,b[:9]))+'\n'+' '.join(map(str,c))+'\n'); f.write(f'{len(res)}\n'+' '.join(f'{x:.3f}' for x in res)+'\n'); f.write(f'{len(S)}\n'+'\n'.join('%f %d %d %d'%x for x in S)+'\n')
    f.write(f'{len(P)}\n'+'\n'.join('%.2f %d %d %d %d %d'%tuple(x) for x in P)+'\n')
json.dump(dict(off=off,arms={f'{k[0]} {k[1]}':v for k,v in A.items()}),open('meta.json','w'))
import collections
O=collections.defaultdict(list)
for r in use:O[r['arm']].append(r)
json.dump({f'{k[0]} {k[1]}':[ [r['won'] and r['won']/3600, r['first4']/3600, r['L'], r['D'], int(r['name'].split('-')[1]) ] for r in v] for k,v in O.items()},open('real.json','w'))
