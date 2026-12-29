import sys, pathlib, re, csv, collections, statistics
root=pathlib.Path(sys.argv[1]); out=pathlib.Path(sys.argv[2]) if len(sys.argv)>2 else None
rows=[]
for f in sorted(root.rglob('*.log')):
 if not re.fullmatch(r'\d+-bridge-\d+\.log',f.name):continue
 t=f.read_text(errors='replace').splitlines()
 wave=next((i for i,line in enumerate(t) if 'the Wall of Flesh woke up' in line),None)
 r={'group':f.parent.name,'seed':f.name.split('-')[0],'rep':int(f.stem.rsplit('-',1)[1]),'result':'no wake','initial_life':None,'initial_sticks':None,'seconds':None,'end_life':None,'end_sticks':None,'wall_left':None,'damage':0,'dmg_by_cause':'','life_per_s':None,'dmg_per_stick':None,**{f'gap{j}':None for j in (75,50,25,10)}}
 if wave is not None:
  ini=re.search(r'woke up, (\d+) dynamite, life (\d+)',t[wave]);r['initial_sticks'],r['initial_life']=map(int,ini.groups()) if ini else (None,None)
  end=next((i for i in range(wave+1,len(t)) if 'Wall of Flesh defeated' in t[i] or 'Wall of Flesh not beaten' in t[i]),None)
  nextwake=next((i for i in range(wave+1,len(t)) if 'the Wall of Flesh woke up' in t[i]),len(t))
  if end is not None and end>nextwake:end=None
  part=t[wave:end+1 if end is not None else nextwake]
  def tick(line):return int(re.search(r'^\[(\d+)\]',line)[1])
  if end is not None:
   r['result']='win' if 'Wall of Flesh defeated' in t[end] else 'loss'
   fin=re.search(r'dynamite left (\d+), life (-?\d+)',t[end]);r['end_sticks'],r['end_life']=map(int,fin.groups()) if fin else (None,None)
   r['seconds']=round((tick(t[end])-tick(t[wave]))/60,2)
  else:r['result']='unfinished'
  hurt=collections.Counter()
  for line in part:
   m=re.search(r'wall hurt (\d+) by (.+?), life ',line)
   if m:hurt[m[2]]+=int(m[1])
   m=re.search(r'fight (\d+)s wall (-?\d+) gap (-?\d+).* life (-?\d+) sticks (\d+)',line)
   if m:
    sec, hp,gap,life,sticks=map(int,m.groups())
    if hp>=0:
     r['wall_left']=hp
     for j in (75,50,25,10):
      if hp<=8000*j/100 and r[f'gap{j}'] is None:r[f'gap{j}']=gap
    if end is None:r['seconds'],r['end_life'],r['end_sticks']=sec,life,sticks
  if r['result']=='win':r['wall_left']=0
  r['damage']=sum(hurt.values());r['dmg_by_cause']=';'.join(f'{k}:{v}' for k,v in hurt.most_common())
  if r['seconds']:r['life_per_s']=round(r['damage']/r['seconds'],2)
  sticks=(r['initial_sticks'] or 0)-(r['end_sticks'] or 0)
  if sticks>0 and r['wall_left'] is not None:r['dmg_per_stick']=round((8000-r['wall_left'])/sticks,1)
 rows.append(r)
if not rows:sys.exit('No first-fight logs found')
if out:
 with open(out,'w') as fd:
  writer=csv.DictWriter(fd,fieldnames=rows[0].keys());writer.writeheader();writer.writerows(rows)
for group in sorted(set(r['group'].rsplit('-',1)[0] for r in rows)):
 print(group)
 for seed in sorted(set(r['seed'] for r in rows)):
  sub=[r for r in rows if r['group'].rsplit('-',1)[0]==group and r['seed']==seed]
  if not sub:continue
  hurt=collections.Counter()
  for r in sub:
   for v in r['dmg_by_cause'].split(';'):
    if v:
     k,n=v.rsplit(':',1);hurt[k]+=int(n)
  def mean(key):
   v=[r[key] for r in sub if r[key] is not None];return round(statistics.mean(v),2) if v else None
  print(seed, sum(r['result']=='win' for r in sub), '/',len(sub), collections.Counter(r['result'] for r in sub), 'hp/s',mean('life_per_s'),'stks left',mean('end_sticks'),'DPS/stick',mean('dmg_per_stick'),'gaps',[mean(f'gap{j}') for j in (75,50,25,10)],'damage',hurt.most_common(8))
