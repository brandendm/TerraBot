# keep.py DIR: takes the best of this round's learners if it beats the best so far, writes brain/PROGRESS.md. The exam is always the same 400 fights for each gear.
import json,glob,sys,shutil,os,time
score=lambda e: sum(2*w+l for w,l,_ in e.values())/len(e)
old=json.load(open('brain/best.json')); runs=sorted(((score((j:=json.load(open(f)))['exam']),f,j) for f in glob.glob(sys.argv[1]+'/**/*.pt.json',recursive=True)),key=lambda t:-t[0])
if not runs: sys.exit('nothing came back')
s,f,j=runs[0]; win=s>score(old['exam']); total=old.get('total',old['fights'])+sum(r[2]['fights'] for r in runs)
if win: shutil.copy(f[:-5],'brain/best.pt'); old=j
old['total']=total; json.dump(old,open('brain/best.json','w')); new=not os.path.exists('brain/PROGRESS.md')
with open('brain/PROGRESS.md','a') as o:
    if new: o.write("# The network that teaches itself the Twins\n\nEach round: 3 learners, about 5 hours, starting from the best so far. Fights won and share of the Twins' life gone, in the practice copy, not in the real game.\n\n| Round ended (UTC) | Practice fights so far | "+' | '.join(old['exam'])+" | Better? |\n|"+'---|'*(len(old['exam'])+3)+'\n')
    o.write(f"| {time.strftime('%d %b %H:%M',time.gmtime())} | {total/1e6:.2f} million | "+' | '.join(f'{100*w:.0f}% won, {100*l:.0f}% gone, {t} s' for w,l,t in j['exam'].values())+f" | {'yes, kept' if win else 'no'} |\n")

# All curves of all rounds, for the chart in the game, and the best net as plain numbers.
import csv
h='brain/history.csv'; r=1+max([int(l.split(',')[0]) for l in open(h).read().split('\n')[1:] if l],default=0) if os.path.exists(h) else 1
with open(h,'a') as o:
    if r==1: o.write('round,learner,minute,fights,won,gone,seconds,exam_none,exam_adamantite,exam_wings,exam_hallowed\n')
    for s2,f2,j2 in sorted(runs,key=lambda t:t[1]):
        c=f2[:-5]+'.csv'
        if os.path.exists(c):
            for l in open(c).read().split('\n')[1:]:
                if l: o.write(f'{r},{os.path.basename(f2)[0]},{l}\n')
if win:
    import torch,numpy as np
    d=torch.load('brain/best.pt'); open('TerraBot/Brain/twins.bin','wb').write(np.concatenate([d[f'p.{k}.{n}'].numpy().ravel() for k in (0,2,4) for n in ('weight','bias')]).astype('<f4').tobytes())
