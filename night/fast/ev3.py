import json,re,collections,sys
run=sys.argv[1] if len(sys.argv)>1 else '52388133296'
R=[r for r in json.load(open('/root/ab/games.json')) if r['run']==run]
c=collections.Counter(); g=collections.defaultdict(set); woke=0; lost=0; rows=[]
for r in R:
    t=open(r['f'],errors='replace').read(); st=None; ev=[(int(m[1]),m[2]) for m in re.finditer(r'\[(\d+)\] (.*)',t)]
    seen=False; last=''; prev=None
    w=[a for a,s in ev if 'Wall of Flesh woke up' in s]; woke+=len(w); lost+=len(w)-bool(r['won'])
    for a,s in ev:
        if s.startswith('the Guide: '):
            last=s
        if 'Wall of Flesh woke up' in s: seen=True
        if re.match(r'min at GOAL \d+ [67] ',s):
            if not last: k='no state yet'
            elif 'no Guide' in last: k='Guide dead'+(' after a lost Wall fight' if seen else ', never a Wall')
            elif 'no room' in last: k='no room'
            else:
                h='his True' in last; i='in True' in last; d='day,' in last
                k=f"{'off ' if 'off True' in last else ''}{'his' if h else 'not his'} {'in' if i else 'out'} {'day' if d else 'night'}"
            c[k]+=1; g[k].add(r['name'])
print('Walls woken',woke,'lost',lost,'games',len(R))
for k,v in c.most_common(18): print(f'{k:45} {v/3/len(R):.2f} min a game, in {len(g[k])} games, {v/3/len(g[k]):.1f} min each')
