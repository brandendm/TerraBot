"""why.py RUN ARM CAUSE N : the last lines before each death by that cause"""
import os; AB=os.environ.get('AB',os.path.expanduser('~/ab'))
import json,re,collections,sys
run,arm,kind,n=sys.argv[1],sys.argv[2],sys.argv[3],int(sys.argv[4]); R=[r for r in json.load(open(AB+'/games.json')) if r['run']==run and r['name'].startswith(arm+'-')]; k=0
for r in R:
    t=open(r['f'],errors='replace').read()
    for m in re.finditer(r'\[(\d+)\] died at \((\d+),(\d+)\) while [^\n]*: '+kind+r'[^\n]*',t):
        k+=1
        if k>n: break
        a=int(m[1]); L=[l for l in t[max(0,m.start()-12000):m.end()].split('\n') if re.match(r'\[\d+\]',l) and int(re.match(r'\[(\d+)\]',l)[1])>a-700 and not re.search(r'plan |slow|\]   \||goal set|hook: |crafted|before the',l)]
        print('==',r['name']); print(*[l[:180] for l in L][-7:],sep='\n')
