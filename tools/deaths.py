"""deaths.py RUN [N] : causes of death per 100 games, for each arm"""
import os; AB=os.environ.get('AB',os.path.expanduser('~/ab'))
import json,re,collections,sys
run=sys.argv[1]; R=[r for r in json.load(open(AB+'/games.json')) if r['run']==run]; C=collections.defaultdict(collections.Counter);N=collections.Counter();T=collections.Counter()
for r in R:
    a=r['name'].split('-')[0]; N[a]+=1; t=open(r['f'],errors='replace').read(); end=r['won'] or r['end']; T[a]+=end/216000
    for m in re.finditer(r'\[(\d+)\] died at [^\n]*? while [^\n]*?: ([^:(\n]*) \((?:day|night)\), \d+ arrows',t):
        if int(m[1])<=end: C[a][m[2].strip()]+=1
arms=sorted(N); tot=collections.Counter()
for a in arms: tot.update(C[a])
print('deaths per 100 runs'.ljust(24),*[f'{a:>7}' for a in arms]); print('ALL'.ljust(24),*[f'{100*sum(C[a].values())/N[a]:7.0f}' for a in arms]); print('runs, no death %',*[f"{a}:{100*sum(1 for r in R if r['name'].split('-')[0]==a and not [d for d in r['deaths'] if d<=(r['won'] or r['end'])])/N[a]:.0f}" for a in arms])
for k,_ in tot.most_common(int(sys.argv[2]) if len(sys.argv)>2 else 22): print(k.ljust(24),*[f'{100*C[a][k]/N[a]:7.0f}' for a in arms])
