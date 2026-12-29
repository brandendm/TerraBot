import json,re,collections,numpy as np
R=[r for r in json.load(open('/root/ab/games.json')) if r['run'] in('52436862252','52441015626','52388133296')]
F=[];end=collections.Counter();late=[]
for r in R:
    t=open(r['f'],errors='replace').read()
    W=[(int(m[1]),int(m[2]),int(m[3])) for m in re.finditer(r'\[(\d+)\] the Wall of Flesh woke up, (\d+) dynamite, life (\d+)',t)]
    if not W: 
        continue
    a,dy,li=W[0]; nxt=W[1][0] if len(W)>1 else 10**9
    win=bool(r['won'] and r['won']<nxt and r['won']-a<3600*5)
    d=[x for x in r['deaths'] if a<=x<a+3600*4]; 
    q=[x for x in r['traj'] if x[0]<=r['first4']]; mx=re.findall(r'\[(\d+)\] died at .*?max (\d+)',t)
    df=re.findall(r'defense (\d+) of',t); de=int(df[-1]) if df else 0
    st=re.search(r'gap ([\d]+)',t[t.find('the Wall of Flesh woke'):][:3000])
    fight=t[t.find(f'[{a}]'):]; h=re.findall(r'\[(\d+)\] fight \d+s wall (\d+) gap (-?\d+) .*? life (\d+) sticks (\d+)',fight)
    h=[(int(x[0]),int(x[1]),int(x[2]),int(x[3]),int(x[4])) for x in h if int(x[0])<a+3600*4]
    F.append((win,dy,li,de,min([x[1] for x in h if x[1]>0] or [8000]),h[-1][4] if h else -1,len(h),bool(d)))
    if not win and d:
        m=re.search(r'\[%d\] died at \S+ while ([^:]*): ([^(]*)'%d[0],t); end[m[2].strip() if m else '?']+=1; late.append((r['name'],min([x[1] for x in h if x[1]>0] or [8000]),h[-1][4] if h else None))
A=np.array(F,float); w=A[:,0]==1; print('first fights',len(A),'won %.0f%%'%(100*w.mean()),'died in losses %.0f%%'%(100*A[~w,7].mean()))
for i,n in((1,'dynamite'),(2,'life at start'),(3,'defense')):
    q=np.quantile(A[:,i],[0,.25,.5,.75,1]); print(n,[(f'{q[k]:.0f}-{q[k+1]:.0f}',f'{100*A[(A[:,i]>=q[k])&(A[:,i]<=q[k+1]),0].mean():.0f}%') for k in range(4)])
print('losses: wall hp left median %.0f, sticks left median %.0f, out of sticks %.0f%%'%(np.median(A[~w,4]),np.median(A[~w,5]),100*(A[~w,5]<=1).mean())); print(end.most_common(8)); print(late[:14])
