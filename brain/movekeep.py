# movekeep.py DIR: takes the best mover of this round (share that gets there on two worlds nobody practised on, over all sets of items), keeps it if it beats the old one, and writes down what each item is worth.
import sys,glob,torch,json,csv,time,os
from movelearn import *
lands('test'); best=None
def score(f): net=Net(); net.load_state_dict(torch.load(f)); e=exam(net,600); return sum(v[0]-.5*v[1]+.02*v[3] for v in e.values())/len(e),e
for f in ([here+'/move.pt'] if os.path.exists(here+'/move.pt') else [])+sorted(glob.glob(sys.argv[1]+'/*.pt')):
    s,e=score(f); print(f,round(s,3)); best=(s,f,e) if best is None or s>best[0]+(.003 if best[1].endswith('move.pt') else 0) else best
s,f,e=best; torch.save(torch.load(f),here+'/move.pt'); new=not os.path.exists(here+'/moves.csv'); 
with open(here+'/moves.csv','a') as h:
    if new: h.write('when,score,from,'+','.join(e)+'\n')
    h.write(f"{time.strftime('%Y-%m-%d %H:%M',time.gmtime())},{s:.3f},{os.path.basename(f)},"+','.join(str(v[0]) for v in e.values())+'\n')
with open(here+'/../data/moves_worth.csv','w') as h: h.write('set,there,died,way,blocks_a_second\n'); [h.write(f'"{k}",'+','.join(map(str,v))+'\n') for k,v in e.items()]
net=Net(); net.load_state_dict(torch.load(here+'/move.pt')); open(here+'/../TerraBot/Brain/move.bin','wb').write(flat(net))
# the curves of this round, for the page in the game
import collections
H=here+'/moves_history.csv'; old=open(H).read().split('\n')[1:] if os.path.exists(H) else []; old=[r for r in old if r]; rnd=max([int(r.split(',')[0]) for r in old],default=0)+1
for f in sorted(glob.glob(sys.argv[1]+'/*.pt.csv')): k=os.path.basename(f)[1]; rows=open(f).read().split('\n')[1:]; rows=[r for r in rows if r]; old+=[f'{rnd},{k},{r}' for r in rows[::max(1,len(rows)//40)]]
open(H,'w').write('round,learner,minute,trips,there,died,way,speed\n'+'\n'.join(old)+'\n')
