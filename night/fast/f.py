import json,re,numpy as np,sys
run=sys.argv[1] if len(sys.argv)>1 else '52388133296'
R=[r for r in json.load(open('/root/ab/games.json')) if r['run']==run]
K=['village','50 silver','explosive','life','Merchant','Nurse','Demolitionist']
arms=sorted({r['name'].split('-')[0] for r in R})
rows=[]
for r in R:
    t=open(r['f'],errors='replace').read(); rows.append([r['name'].split('-')[0]]+[float(m[1]) if (m:=re.search('FIRST '+k+r' at ([\d.]+)',t)) else np.nan for k in K]+[r['won']/3600 if r['won'] else 130, (r['first4'] or np.nan)/3600])
A=np.array([x[1:] for x in rows]); n=np.array([x[0] for x in rows])
for a in arms+['all']:
    B=A if a=='all' else A[n==a]
    print(a,len(B),' '.join(f"{k}:{np.nanquantile(B[:,i],.25):.0f}/{np.nanmedian(B[:,i]):.0f}/{np.nanquantile(B[:,i],.75):.0f}" for i,k in enumerate(K)),'| day-one Merchant %.0f%% Demolitionist %.0f%%'%(100*(B[:,4]<12.5).mean(),100*(B[:,6]<12.5).mean()))
d=A[:,6]; w=A[:,7]
for nm,m in (('Merchant day one',A[:,4]<12.5),('not',~(A[:,4]<12.5)),('Demo before 13',d<13),('Demo 13-26',(d>=13)&(d<26)),('Demo 26-34',(d>=26)&(d<34)),('Demo 34+',d>=34)): print(nm,m.sum(),'finish mean %.1f median %.1f'%(w[m].mean(),np.median(w[m])) if m.sum() else '')
early=A[:,1]<10; print('50 silver before min 10: %.0f%%, of those Merchant on day one %.0f%%'%(100*early.mean(),100*(A[early,4]<12.5).mean()))
