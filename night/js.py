import re,sys
def show(r,s):
    try: L=open(f'/root/fr/wg-{r}-{s}/TerraBot-log.txt',errors='ignore').read().split('\n')
    except Exception as e: print(r,s,'none'); return
    n=0;out=[];d=0;t=0
    for l in L:
        m=re.match(r'\[(\d+)\] (.*)',l)
        if not m: continue
        t=int(m[1])/3600;x=m[2]
        if x.startswith('chest: ') and len(x)>8:n+=1
        if 'died at' in x:d+=1
        g=re.search(r'sold (\d+) things for ([\d.]+) gold, bought (\d+)',x)
        if g: out.append(f'{t:.0f}m chests {n} sold {g[2]}g sticks {g[3]} deaths {d}')
        if 'Wall of Flesh defeated' in x: out.append(f'WON {t:.0f}m')
        if x.startswith('caving done'): out.append(f'{t:.0f}m '+x[12:60])
    print(r,s,' | '.join(out), f'| end {t:.0f}m chests {n} deaths {d}')
B={21802:'pc',21804:'pd',21811:'pc',21812:'pc',21813:'pd',21814:'pd'}
for s in map(int,sys.argv[1].split(",")):
    pass
    for r in sys.argv[2:]: show(r,s)
