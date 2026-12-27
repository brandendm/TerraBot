#!/usr/bin/env python3
import csv, json, re, statistics, sys
from collections import Counter
from pathlib import Path
root = Path(sys.argv[1]); jobs = Path(sys.argv[2]); out = Path(sys.argv[3]); out.mkdir(parents=True, exist_ok=True)
entries=[]
for l in jobs.read_text().splitlines():
    if not l or l.startswith('#'): continue
    n,seed,command,*_=l.split('|')
    if command.startswith('postwall '): entries.append((n,seed))
def fields(line):
    return dict(re.findall(r'\b(\w+)=([^\s]+)',line.split(' doing=',1)[0]))
def num(d,k):
    try:return int(d.get(k,''))
    except ValueError:return None
def mid(xs):
    return round(statistics.median(xs),2) if xs else None
rows=[]
for name,seed in entries:
    p=root/name; ptxt=p/(name+'.txt'); plog=p/(name+'.log')
    txt=ptxt.read_text(errors='replace') if ptxt.exists() else ''
    log=plog.read_text(errors='replace') if plog.exists() else ''
    stage=re.findall(r'^RESULT POSTWALL '+re.escape(name)+r' (.*)$',txt,re.M)
    miss=re.findall(r'^RESULT POSTWALL_MISS '+re.escape(name)+r' (.*)$',txt,re.M)
    result=re.findall(r'^RESULT MOLTEN '+re.escape(name)+r' (.*)$',txt,re.M)
    r=fields(result[-1]) if result else {}; pre=fields(stage[-1] if stage else miss[-1] if miss else '')
    segment=log.split('hardmode stage Hammer finished',1)[-1] if stage else ''
    inv=re.findall(r'hardmode inventory: stage=Molten .*?hellstone=(\d+) obsidian=(\d+) hellbars=(\d+)',segment)
    terminal=[num(r,'hellstone'),num(r,'obsidian'),num(r,'hellbars')]
    maxes=[max([0]+[int(x[i]) for x in inv]+([terminal[i]] if terminal[i] is not None else [])) for i in range(3)]
    shop_gate='molten stocked:' in segment
    obs_gate=bool(re.search(r'molten obsidian gate passed|molten route \w+ -> Hellstone',segment))
    snap=p/'postwall-checkpoint'
    bought=num(r,'bought'); used=num(r,'used')
    status='completed' if result and num(r,'win')==1 else 'molten_failure' if result else 'postwall_miss' if miss else 'missing_result'
    rows.append(dict(label=name,seed=seed,status=status,wall=bool(stage or pre.get('wall','').lower()=='true'),entered=bool(stage),terminal=bool(result),
      pre_ticks=num(pre,'ticks'),pre_deaths=num(pre,'deaths'),entry_hp=pre.get('hp'),entry_def=num(pre,'def'),entry_coins=num(pre,'coins'),
      merchant=pre.get('merchant'),demolitionist=pre.get('demolitionist'),snapshot=(snap/'w.wld').is_file() and (snap/'p.txt').is_file(),
      win=num(r,'win'),ticks=num(r,'ticks'),deaths=num(r,'deaths'),respawns=num(r,'respawns'),bought=bought,used=used,hp=num(r,'hp'),hellstone=num(r,'hellstone'),obsidian=num(r,'obsidian'),hellbars=num(r,'hellbars'),
      max_hellstone=maxes[0],max_obsidian=maxes[1],max_hellbars=maxes[2],shop_gate=shop_gate,obsidian_gate=obs_gate,coins=num(r,'coins'),errs=num(r,'errs'),reason=(result[-1] if result else miss[-1] if miss else '').partition(' reason=')[2].partition(' doing=')[0],doing=(result[-1] if result else miss[-1] if miss else '').partition(' doing=')[2],
      death_causes=json.dumps(Counter(re.findall(r'died at .*? while .*?: (.*?) \(',segment)),sort_keys=True)))
with (out/'live-postwall-runs.csv').open('w',newline='') as f:
    w=csv.DictWriter(f,fieldnames=list(rows[0]));w.writeheader();w.writerows(rows)
term=[r for r in rows if r['terminal']]; enter=[r for r in rows if r['entered']]; success=[r for r in term if r['win']==1]
metrics=dict(scheduled=len(rows),wall=sum(r['wall'] for r in rows),entered=len(enter),terminal=len(term),completed=len(success),both_vendors=sum(r['merchant']=='True' and r['demolitionist']=='True' for r in enter),snapshot=sum(r['snapshot'] for r in enter),shop_gate=sum(r['shop_gate'] for r in term),obsidian_gate=sum(r['obsidian_gate'] for r in term),any_obsidian=sum(r['max_obsidian']>0 for r in term),any_hellstone=sum(r['max_hellstone']>0 for r in term),bought=sum(r['bought'] or 0 for r in term),used=sum(r['used'] or 0 for r in term),deaths=sum(r['deaths'] or 0 for r in term),respawns=sum(r['respawns'] or 0 for r in term),median_stage_min=mid([r['ticks']/3600 for r in term if r['ticks'] is not None]),median_win_min=mid([r['ticks']/3600 for r in success if r['ticks'] is not None]),statuses=dict(Counter(r['status'] for r in rows)),reasons=dict(Counter(str(r['reason']) for r in rows)),doing=dict(Counter(r['doing'] for r in rows)))
(out/'live-postwall-metrics.json').write_text(json.dumps(metrics,indent=2)+'\n');print(json.dumps(metrics,indent=2))
for r in rows: print(r['label'],r['status'],r['merchant'],r['demolitionist'],r['entry_coins'],r['bought'],r['used'],r['max_obsidian'],r['max_hellstone'],r['doing'])
