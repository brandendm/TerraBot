"""school.py plan STATE OUT | school.py grade STATE NETS | school.py report STATE RUNS
Round after round: the best networks so far go on learning with different settings, the best of those go into the next round,
and the winner of each round is tried in the real game against the bot's own rules."""
import sys,os,json,glob,re,shutil,random
MIN=100; SETS=['COST=0.5','COST=0.7 ENT=0.003','COST=0.9 WANDER=0.95','COST=0.7 LR=2e-4 WANDER=0.95','COST=0.5 LR=2e-4','COST=0.7 GAM=0.985','COST=0.7 WANDER=0.7 ENT=0.003','COST=1.0 ENT=0.004','COST=0.6 LR=6e-4 N=1024']
def load(d): return json.load(open(f'{d}/school.json')) if os.path.exists(f'{d}/school.json') else dict(round=0,best=0,since=0,history=[],real=[])
def save(d,s): json.dump(s,open(f'{d}/school.json','w'),indent=1)
def plan(d,out):
    s=load(d); r=random.Random(s['round']*31+1); os.makedirs(out,exist_ok=True); have=sorted(glob.glob(f'{d}/best*.pt')) or [f'mini/s_{k}.pt' for k in 'pen']
    names=[]
    for i,f in enumerate(have): shutil.copy(f,f'{out}/start{i}.pt'); names.append(f'start{i}.pt')
    sets=r.sample(SETS,len(SETS)); jobs=[f'{chr(97+i)}|SEED={1000+s["round"]*20+i} SAY=60 {x}|{MIN}|{names[i%len(names)]}' for i,x in enumerate(sets)]
    jobs.append(f'j|SEED={1000+s["round"]*20+9} SAY=60 COST=0.7 WANDER=0.95 H=224|{MIN}|{"big.pt" if os.path.exists(f"{d}/big.pt") else ""}')
    if os.path.exists(f'{d}/big.pt'): shutil.copy(f'{d}/big.pt',f'{out}/big.pt')
    print(json.dumps(jobs))
def grade(d,nets):
    s=load(d); s['round']+=1; R=[]
    for f in glob.glob(f'{nets}/**/*.txt',recursive=True):
        t=open(f,errors='replace').read(); m=re.search(r"EXAM.*?'lived': (?:np\.float64\()?([\d.]+).*?'lost': (?:np\.float64\()?([\d.]+)",t); n=re.findall(r'(\d+) fights',t); pt=f[:-4]+'.pt'
        if m and os.path.exists(pt): R.append((float(m[1])-0.3*float(m[2]),float(m[1]),pt,t.split('\n')[0],int(n[-1]) if n else 0))
    if not R: print('nothing came back'); s['history'].append(f"round {s['round']}: nothing came back"); save(d,s); return
    R.sort(reverse=True); s['fights']=s.get('fights',0)+sum(q[4] for q in R)
    for q in R:
        if '/j.pt' in q[2]: shutil.copy(q[2],f'{d}/big.pt')
    # The best so far stays in unless three better ones turned up.
    top=[q[2] for q in R[:3]]; tmp=[open(p,'rb').read() for p in top]
    old=f'{d}/best0.pt'; keep=open(old,'rb').read() if os.path.exists(old) and s['best']>R[0][0] else None
    if keep: tmp=[keep]+tmp[:2]
    for i,b in enumerate(tmp): open(f'{d}/best{i}.pt','wb').write(b)
    s['since']=0 if R[0][0]>s['best']+0.002 else s['since']+1; s['best']=max(s['best'],R[0][0])
    s['history'].append(f"round {s['round']}: {sum(q[4] for q in R):,} fights, best survives {R[0][1]*100:.1f}% of fights in places it has never seen ({R[0][3]})"); save(d,s); print(s['history'][-1])
def report(d,runs):
    s=load(d); c={}
    for f in glob.glob(f'{runs}/**/real-*.txt',recursive=True):
        p=int(re.search(r'real-(\d)',os.path.basename(f))[1]); 
        for m in re.finditer(r'MOMENT (\S+) (\d+) (lived|died)',open(f,errors='replace').read()): c.setdefault(p,{})[(m[1],m[2])]=m[3]=='lived'
    if 0 in c:
        n=len(c[0]); s['real'].append([s['round'],n]+[sum(c.get(p,{}).values()) for p in(0,1,2)])
    L=['# The fighting network\n',f"{s.get('fights',0):,} fights so far in this school.\n",'## In the real game\n','Saved dangerous moments, each played to the end by the bot as it is and by the bot with the network.\n','| round | moments | bot as it is | network when it dodges | network whenever something is close |','|---|---|---|---|---|']+['| '+' | '.join(map(str,q))+' |' for q in s['real'][-20:]]+['\n## Rounds\n']+['- '+h for h in reversed(s['history'][-40:])]
    open(f'{d}/REPORT.md','w').write('\n'.join(L)+'\n'); save(d,s)
    print('go' if s['round']<int(os.environ.get('ROUNDS','14')) and s['since']<5 else 'stop')
{'plan':plan,'grade':grade,'report':report}[sys.argv[1]](*sys.argv[2:])
