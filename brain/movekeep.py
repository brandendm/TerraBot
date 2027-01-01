# movekeep.py DIR: takes the best mover of this round (share that gets there on two worlds nobody practised on, over all sets of items), keeps it if it beats the old one, and writes down what each item is worth.
import sys,glob,torch,json,csv,time,os
from movelearn import *
lands('test'); best=None
# learners 1 to 6 are specialists for the time after the Wall: their best goes to move_hard.pt; the rest goes on as before
SP=sorted(f for k in '123456' for f in glob.glob(sys.argv[1]+f'/m{k}.pt'))
if SP:
    def hard(f): net=load(Net(),f); e=exam(net,800,sets=AFTER); return sum(v[0]-.5*v[1] for v in e.values())/len(e),e
    H=here+'/move_hard.pt'; top=max([(*hard(f),f) for f in ([H] if os.path.exists(H) else [])+SP],key=lambda q:q[0]); net=load(Net(),top[2]); torch.save(net.state_dict(),H); open(here+'/../TerraBot/Brain/move_hard.bin','wb').write(flat(net)); new=not os.path.exists(here+'/moves_hard.csv')
    with open(here+'/moves_hard.csv','a') as h:
        if new: h.write('when,from,score,set,there,died\n')
        for f in SP+[H]:
            q,e=hard(f); print(f,round(q,3),e); [h.write(f"{time.strftime('%Y-%m-%d %H:%M',time.gmtime())},{os.path.basename(f)},{q:.3f},\"{k}\",{v[0]},{v[1]}\n") for k,v in e.items()]
def score(f): net=Net(); load(net,f); e=exam(net,600); return sum(v[0]-.5*v[1]+.02*v[3] for v in e.values())/len(e),e
for f in ([here+'/move.pt'] if os.path.exists(here+'/move.pt') else [])+[f for f in sorted(glob.glob(sys.argv[1]+'/*.pt')) if f not in SP]:
    s,e=score(f); print(f,round(s,3)); best=(s,f,e) if best is None or s>best[0]+(.003 if best[1].endswith('move.pt') else 0) else best
s,f,e=best; net=Net(); load(net,f); torch.save(net.state_dict(),here+'/move.pt'); new=not os.path.exists(here+'/moves.csv'); 
with open(here+'/moves.csv','a') as h:
    if new: h.write('when,score,from,'+','.join(e)+'\n')
    h.write(f"{time.strftime('%Y-%m-%d %H:%M',time.gmtime())},{s:.3f},{os.path.basename(f)},"+','.join(str(v[0]) for v in e.values())+'\n')
with open(here+'/../data/moves_worth.csv','w') as h: h.write('set,there,died,way,blocks_a_second\n'); [h.write(f'"{k}",'+','.join(map(str,v))+'\n') for k,v in e.items()]
net=Net(); load(net,here+'/move.pt'); open(here+'/../TerraBot/Brain/move.bin','wb').write(flat(net))
# the curves of this round, for the page in the game
import collections
H=here+'/moves_history.csv'; old=open(H).read().split('\n')[1:] if os.path.exists(H) else []; old=[r for r in old if r]; rnd=max([int(r.split(',')[0]) for r in old],default=0)+1
for f in sorted(glob.glob(sys.argv[1]+'/*.pt.csv')): k=os.path.basename(f)[1]; rows=open(f).read().split('\n')[1:]; rows=[r for r in rows if r]; old+=[f'{rnd},{k},{r}' for r in rows[::max(1,len(rows)//40)]]
open(H,'w').write('round,learner,minute,trips,there,died,way,speed\n'+'\n'.join(old)+'\n')
