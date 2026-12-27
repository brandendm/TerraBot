#!/usr/bin/env python3
"""Count scheduled attempts and verify the controller actually selected.
Usage: python v4_report.py extracted-log-dir jobs-file output-directory
The first 0.13.0.4 diagnostic had six-field control rows; those ran the
candidate, are explicitly marked as mislabelled, and are never baselines.
"""
import csv, json, re, sys
from collections import Counter
from pathlib import Path
root, jobs, out = map(Path, sys.argv[1:4])
out.mkdir(parents=True, exist_ok=True)
rows = []
for spec in jobs.read_text().splitlines():
    if not spec or spec.startswith('#'):
        continue
    parts = spec.split('|')
    name, fixture, command = parts[:3]
    label = name.split('-')[1]
    variant = parts[6] if len(parts) > 6 else ''
    cohort = 'mislabelled-candidate' if label == 'control' and variant != 'molten-control-v3' else label
    path = root / name
    txt = (path / (name + '.txt')).read_text(errors='replace') if (path / (name + '.txt')).exists() else ''
    log = (path / (name + '.log')).read_text(errors='replace') if (path / (name + '.log')).exists() else ''
    result = re.search(r'^RESULT MOLTEN (.*)$', txt, re.M)
    fields = dict(re.findall(r'(\w+)=(\S+)', result[1].split(' doing=')[0])) if result else {}
    proof = re.search(r'^RESULT TEST_VARIANT (\S+) mod_sha=(\w+)', txt, re.M)
    def number(k):
        return int(fields[k]) if fields.get(k, '').isdigit() else None
    surveys = re.findall(r'molten hellstone survey .*?visible=(\d+) dry=(\d+)', log)
    blasts = [dict(re.findall(r'(\w+)=(\S+)', x)) for x in re.findall(r'molten hell tunnel blast .*', log)]
    ore_first = re.search(r'\[(\d+)\] molten hellstone inventory: [1-9]\d*/', log)
    rows.append(dict(name=name, fixture=fixture, cohort=cohort, finished=bool(result),
        actual_variant=proof[1] if proof else variant or 'candidate',
        mod_sha=proof[2] if proof else '',
        error='FAIL ' in txt or 'ERR ' in txt, win=number('win'), deaths=number('deaths'),
        hellstone=number('hellstone'), obsidian=number('obsidian'), bars=number('hellbars'), used=number('used'),
        reached_hell=bool(surveys), dry_ore_seen=max((int(x[1]) for x in surveys),default=0),
        plans=log.count('molten hell tunnel planned'), bored=log.count('molten hell tunnel bored'),
        throws=log.count('molten hell tunnel throw'), released=sum(x.get('released')=='True' for x in blasts),
        blasts=len(blasts), dry_drops=sum(int(x.get('dropsDry',0)) for x in blasts),
        wet_drops=sum(int(x.get('dropsWet',0)) for x in blasts),
        no_bore=log.count('molten no dry bore'), old_no_cover=log.count('molten no covered dry launch'),
        reasons=json.dumps(Counter(re.findall(r'molten hell tunnel rejected .*?: ([^\n]+)',log))),
        first_ore_tick=int(ore_first[1]) if ore_first else None, reason=fields.get('reason','')))
with (out/'runs.csv').open('w',newline='') as f:
    w=csv.DictWriter(f,fieldnames=list(rows[0]),lineterminator='\n'); w.writeheader(); w.writerows(rows)
metrics={}
for kind in sorted({r['cohort'] for r in rows}):
    group=[r for r in rows if r['cohort']==kind]
    metrics[kind]=dict(scheduled=len(group), **{k:sum(r[k] or 0 for r in group)
        for k in ['finished','error','win','deaths','hellstone','bars','used','reached_hell','plans','bored',
                  'throws','released','blasts','dry_drops','wet_drops','no_bore','old_no_cover']},
        any_hellstone=sum((r['hellstone'] or 0)+(r['bars'] or 0)>0 for r in group),
        mod_shas=sorted({r['mod_sha'] for r in group if r['mod_sha']}))
(out/'metrics.json').write_text(json.dumps(metrics,indent=2)+'\n')
print(json.dumps(metrics,indent=2))
