#!/usr/bin/env python3
"""gym.py FOLDER [gym.txt] : what the save-state gym found. b is today's bot, 1, 2, ... the sets of settings in the order of the line.

A line in test/gym.txt:  NAME|WORLD-STAGE|gym STAGE MINUTES REPS SETTINGS/SETTINGS|SECONDS||     for example  g-26001|26001-down|gym down 40 2 Blocks=650/Shaft=0|900||
Stages: caves (houses stand, until it leaves for hell), down (until the bridge is done), hunt (until the Wall is beaten).
New saved games:         s-WORLD|WORLD|all 90 save|900||
The saved games are for choosing. What wins here still has to prove itself in whole games on worlds nobody used."""
import sys,glob,re,collections,statistics as S,math
R=collections.defaultdict(dict); sets={}; cap={}
if len(sys.argv)>2:
    for l in open(sys.argv[2]):
        m=re.search(r'\|gym (\w+) (\d+) \d+ ?(\S*?)\|',l)
        if m: cap[m[1]]=int(m[2]); sets[m[1]]=['today']+m[3].split('/')
for f in glob.glob(sys.argv[1]+'/**/*.txt',recursive=True):
    for l in open(f,errors='replace'):
        q=l.split()
        if len(q)>=7 and q[0]=='GYM': w,s=q[1].rsplit('-',1); R[s,q[2]][w,q[3]]=(int(q[4]),int(q[5])/3600,int(q[6]))
def cost(s,x): return x[1] if x[0] else cap.get(s,x[1])*1.5     # not done in time: that, and half as much again
for s in sorted({k[0] for k in R}):
    print(f'\n**{s}** (minutes of game time; +- is one standard error, over worlds; below twice that it may be luck)\n\n| | plays | done | minutes when done | deaths a play | against b, all counted | settings |\n|---|---|---|---|---|---|---|')
    B=R[s,'b']
    for a in sorted((k[1] for k in R if k[0]==s),key=lambda a:(a!='b',a)):
        x=R[s,a]; ok=[v[1] for v in x.values() if v[0]]; by=collections.defaultdict(list)
        for k in x:
            if k in B: by[k[0]].append(cost(s,x[k])-cost(s,B[k]))
        d=[S.mean(v) for v in by.values()]; diff=f'{S.mean(d):+.2f} +-{S.stdev(d)/math.sqrt(len(d)):.2f}' if a!='b' and len(d)>1 else ''
        name=sets.get(s,[]); i=0 if a=='b' else int(a); print(f"| {a} | {len(x)} | {len(ok)} | {S.mean(ok) if ok else 0:.1f} | {S.mean(v[2] for v in x.values()):.2f} | {diff} | {name[i] if i<len(name) else ''} |")
