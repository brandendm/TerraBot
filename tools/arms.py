"""arms.py RUN [BASE] : compares the arms of a test world by world. +- is ONE standard error; below twice that it may be luck."""
import os; AB=os.environ.get('AB',os.path.expanduser('~/ab'))
import json,sys,numpy as np,collections
run=sys.argv[1]; B=sys.argv[2] if len(sys.argv)>2 else 'b'; R=[r for r in json.load(open(AB+'/games.json')) if r['run']==run]
A=collections.defaultdict(dict)
for r in R: a,s=r['name'].split('-')[:2]; A[a][s]=r
print('arm games won | mean med of wins | deaths | exc-stage mean minutes 1..7 (wins)')
for a in sorted(A):
    v=list(A[a].values()); w=[x for x in v if x['won']]; t=[x['won']/3600 for x in w]
    print(a,len(v),len(w),'| %.1f %.1f | %.2f |'%(np.mean(t),np.median(t),np.mean([len(x['deaths']) for x in v])),[round(float(np.mean([x['seg'].get(k,0)/3600 for x in w])),1) for k in '1234567'])
C=lambda r: r['won']/3600 if r['won'] else 130
for a in sorted(A):
    if a==B: continue
    s=[k for k in A[a] if k in A[B]]; d=np.array([C(A[a][k])-C(A[B][k]) for k in s]); s2=[k for k in s if A[a][k]['won'] and A[B][k]['won']]; e=np.array([(A[a][k]['won']-A[B][k]['won'])/3600 for k in s2])
    print(f'{a} minus {B}: both won {len(s2)}: {e.mean():+.1f} +-{e.std(ddof=1)/len(e)**.5:.1f} | all, unfinished=130: {d.mean():+.1f} +-{d.std(ddof=1)/len(d)**.5:.1f}')
