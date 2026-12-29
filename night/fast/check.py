import json,subprocess,numpy as np
from fit import HIDE
m=json.load(open('meta.json'));real=json.load(open('real.json'));old={'52199954699','52209142098','52214336897','52220845333'}
def pol(k):
    s=m['arms'].get(k,{}); o=k.split()[0] in old
    return s.get('Hearty',200 if o else 160),s.get('Plated',9 if o else 7),s.get('Cave',40),s.get('Sturdy',0),m['off'][k.split()[0]]
K=[k for k in real if len(real[k])>50]
out=subprocess.run(['./fast','eval'],input='\n'.join(' '.join(map(str,(int(p[0]),int(p[1]),*p[2:]))) for p in map(pol,K)),capture_output=True,text=True).stdout.split('\n')
err=[];base=[]
for k,l in zip(K,out):
    p=list(map(float,l.split()));v=real[k];w=[x[0] for x in v if x[0]];h=tuple(k.split()) in HIDE
    if h: err.append(p[0]-np.mean(w))
    print('HIDDEN' if h else '      ',k,f'time predicted {p[0]:.1f} real {np.mean(w):.1f} +-{np.std(w)/len(w)**.5:.1f} | caves-end min {np.mean([x[1] for x in v]):.0f} life {p[3]:.0f}/{np.mean([x[2] for x in v]):.0f} def {p[4]:.1f}/{np.mean([x[3] for x in v]):.1f} win {p[1]:.0f}/{100*len(w)/len(v):.0f}')
print('hidden arms: mean abs error %.2f min'%np.mean(np.abs(err)))
