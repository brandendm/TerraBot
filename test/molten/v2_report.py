#!/usr/bin/env python3
"""Summarize 0.13.0.2 from extracted official logs, counting every scheduled attempt."""
import csv, re, sys, json
from pathlib import Path
from collections import Counter
root=Path(sys.argv[1]); jobs=Path(sys.argv[2]); out=Path(sys.argv[3]); out.mkdir(parents=True,exist_ok=True)
rows=[]
for spec in jobs.read_text().splitlines():
    if not spec or spec.startswith('#'):continue
    name,fixture,cmd,*_=spec.split('|')
    variant='live' if cmd.startswith('postwall') else name.split('-')[0]
    path=root/name
    txt=(path/(name+'.txt')).read_text(errors='replace') if (path/(name+'.txt')).is_file() else ''
    log=(path/(name+'.log')).read_text(errors='replace') if (path/(name+'.log')).is_file() else ''
    result=re.search(r'^RESULT MOLTEN (.*)$',txt,re.M)
    enter=re.search(r'^RESULT POSTWALL (.*)$',txt,re.M)
    miss=re.search(r'^RESULT POSTWALL_MISS (.*)$',txt,re.M)
    terminal=result or miss
    fields=dict(re.findall(r'(\w+)=(\S+)',terminal[1].split(' doing=')[0])) if terminal else {}
    def num(k):return int(fields[k]) if fields.get(k,'').isdigit() else None
    wall=bool(enter or fields.get('wall')=='True') if variant=='live' else None
    stage=log if variant!='live' else log.partition('hardmode stage Hammer finished')[2]
    handoff=re.search(r'\[(\d+)\] hardmode Wall loot handoff:',log)
    immediate=0; selfblast=0
    if handoff:
        tick=int(handoff[1])
        for death in re.finditer(r'\[(\d+)\] died at (.*)',log[handoff.end():]):
            if int(death[1])-tick>600:break
            immediate+=1
            selfblast+=bool(re.search(r': (?:Dynamite|Sticky Dynamite|Bouncy Dynamite) \(',death[2]))
    row=dict(name=name,variant=variant,fixture=fixture,wall=wall,entered=bool(enter) if variant=='live' else bool(result),
             result=bool(terminal),win=num('win'),deaths=num('deaths') if result else None,respawns=num('respawns'),
             obsidian=num('obsidian'),hellstone=num('hellstone'),bought=num('bought'),used=num('used'),
             shop_gate='molten stocked:' in stage,obsidian_gate=bool(re.search(r'molten obsidian gate passed|molten route \w+ -> Hellstone',stage)),
             bucket_fill=stage.count('molten liquid filled water bucket'),bucket_pour=stage.count('molten liquid poured water'),
             immediate_deaths=immediate,immediate_selfblast=selfblast,
             reason=terminal[1].partition(' reason=')[2].partition(' doing=')[0] if terminal else '',
             doing=terminal[1].partition(' doing=')[2] if terminal else '')
    rows.append(row)
with (out/'v2-runs.csv').open('w',newline='') as f:
    w=csv.DictWriter(f,fieldnames=list(rows[0]),lineterminator='\n');w.writeheader();w.writerows(rows)
s={}
for v in ('control','candidate','live'):
    a=[r for r in rows if r['variant']==v]
    s[v]=dict(scheduled=len(a),terminal=sum(r['result'] for r in a),entered=sum(r['entered'] for r in a),
       wall_wins=sum(bool(r['wall']) for r in a) if v=='live' else None,wins=sum(r['win']==1 for r in a),
       obsidian_gate=sum(r['obsidian_gate'] for r in a),any_obsidian=sum((r['obsidian'] or 0)>0 for r in a),any_hellstone=sum((r['hellstone'] or 0)>0 for r in a),
       **{k:sum(r[k] or 0 for r in a) for k in ['deaths','respawns','bought','used','bucket_fill','bucket_pour','immediate_deaths','immediate_selfblast']})
(out/'v2-metrics.json').write_text(json.dumps(s,indent=2)+'\n');print(json.dumps(s,indent=2))
