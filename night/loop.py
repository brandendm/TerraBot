#!/usr/bin/env python3
"""The loop: whole games find the problems by getting stuck in them (Branden's idea, 1 January 2027). loop.py FOLDER NAME [pattern]

Reads the logs of whole games and counts what cost the most MINUTES A GAME, before and after the Wall:
- a death: from dying until the bot is back within 60 tiles of the place, or dies again, ten minutes at most; by who killed it
- standing still: on the same few tiles for over a minute and a half, with nothing it waits for
- a job given up on: the seconds that the log says went into it ("roost: not worth more, 600s", "no headway", "can't")
Each problem gets a name for who can fix it: "network" (reactions and footwork: practice), "bug" (it stands still or gives up: Claude).
Writes night/STUCK.md, data/loop.json (the phone page shows it, the mover's practice takes its monsters from it) and a line in data/loop_history.csv."""
import sys, os, re, json, glob, collections, datetime
from datetime import timezone
WAIT = re.compile(r'waiting|healing|getting well|sleeping|resting|hunting|shop|building houses|catching its breath|at the camp|until|for the night|building|build a|bridge|blasting|digging|dust settle|picking up|setting up|crafting|making|getting wood|nothing to do here|calling|fighting|Wall|shelter')
def tidy(s): return re.sub(r'\s+', ' ', re.sub(r'\(.*|[\d:].*', '', s)).strip(' ,.-')[:60]
def games(d, pat):
    for f in sorted(glob.glob(d + '/**/*.log', recursive=True)):
        if re.match(pat, os.path.basename(f)): yield f
def look(f, P):
    name = os.path.basename(f)[:-4]; won = None; dead = None; spot = None; doing = ''; end = 0; deaths = [0, 0]; time = [0, 0]; milestones = set(); old = 0; bed = None; up = None
    def add(kind, who, mins, t, note=''):
        p = P[(kind, who, 'after' if won is not None and t >= won else 'before')]; p['min'] += mins; p['n'] += 1; p['games'].add(name); p['where'].append((round(mins, 1), name, t, note))
    def still(t):
        nonlocal spot
        if spot and (spot['last'] - spot['t']) / 3600 >= 1.5 and not WAIT.search(spot['doing']) and spot['doing'] and not spot['doing'].startswith('dodging'): add('stands still while ' + spot['doing'], 'bug', (spot['last'] - spot['t']) / 3600, spot['t'], str(spot['at']))
        spot = None
    for l in open(f, errors='replace'):
        m = re.match(r'\[(\d+)\] (.*)', l)
        if not m: continue
        t, l = int(m[1]), m[2]
        if t < old: continue
        old = end = t
        c = re.match(r'census \w*?([a-z]+\d*)\|', l)
        if c:
            milestones.add(c[1])
            if c[1] == 'won' and won is None: won = t
        d = re.match(r'died at \((-?\d+),(-?\d+)\) while (.*?): ([^(:,]*)', l)
        if d:
            if dead: add(dead[1], dead[2], min(10, (t - dead[0]) / 3600), dead[0], dead[4])
            still(t); killer = re.sub(r' at$', '', d[4].strip()); killer = {'other 7': 'buried in sand', 'other 255': 'unknown'}.get(killer, killer); after = won is not None; deaths[after] += 1
            up = None; bugged = re.match(r'Dynamite|Bomb|Explosives|lava|fall|drowning|buried|unknown|poison', killer); dead = (t, 'killed by ' + killer, 'bug' if bugged else 'network', (int(d[1]), int(d[2])), tidy(d[3])); continue
        g = re.match(r'min at GOAL \d+ \d+ .*\|\| ?(.*)', l)
        if g: doing = tidy(g[1])
        p = re.match(r'plan(?: ahead)? \((-?\d+),(-?\d+)\)', l)
        r = re.search(r'roost: (?:bed is ready|wakes up here).*me at \(-?\d+,(\d+)\)', l)
        if r: bed = int(r[1])
        if 'census' in l and 'pickaxe|' in l: bed = up = None
        if p:
            x, y = int(p[1]), int(p[2])
            # It has a bed in hell and woke up at home: what the way back costs.
            if bed and dead and up is None and t > dead[0] + 600: up = t if y < bed - 250 else 0
            if up and bed and (y > bed - 120 or t > up + 36000): add('woke up at home with a bed in hell', 'bug', (t - up) / 3600, up); up = 0
            if dead and t > dead[0] + 600 and abs(x - dead[3][0]) < 60 and abs(y - dead[3][1]) < 60: add(dead[1], dead[2], min(10, (t - dead[0]) / 3600), dead[0], dead[4]); dead = None
            elif dead and t > dead[0] + 36000: add(dead[1], dead[2], 10, dead[0], dead[4]); dead = None
            if spot and abs(x - spot['at'][0]) <= 12 and abs(y - spot['at'][1]) <= 10: spot['last'] = t
            else: still(t); spot = dict(t=t, last=t, at=(x, y), doing=doing)
        elif spot and g: spot['doing'] = spot['doing'] or doing; spot['last'] = t if not p and t - spot['last'] < 2400 else spot['last']
        q = re.search(r"(?:not worth|gave up|gives up|no headway|can't|takes too long|taking too long|still doesn't work|no way|missing|no room|nothing to call|no bed|not enough|stood around|set aside)", l)
        if q and not l.startswith(('plan', 'replan', 'hook', 'market: done')):
            s = re.search(r'(\d+)s\b|(\d+) seconds', l); mins = min(15, int(next(v for v in s.groups() if v)) / 60) if s else .01
            add('gives up: ' + tidy(re.sub(r'\bat \(.*?\)', '', l)), 'bug', mins, t)
    if dead: add(dead[1], dead[2], min(10, (end - dead[0]) / 3600), dead[0], dead[4])
    still(end); return dict(won=won is not None, deaths=deaths, steps=milestones, minutes=end / 3600, after=(end - won) / 3600 if won else 0)
def main():
    d, run = sys.argv[1], sys.argv[2]; pat = sys.argv[3] if len(sys.argv) > 3 else r'[bg]-?\d+'; P = collections.defaultdict(lambda: dict(min=0., n=0, games=set(), where=[])); G = [look(f, P) for f in games(d, pat)]; n = len(G)
    if n < 10: sys.exit(f'only {n} games, too few to say anything')
    if sum(g['after'] for g in G) / n < 20: sys.exit('these games stop at the Wall: not for this list')
    rows = sorted(({'what': k[0], 'who': k[1], 'part': k[2], 'min': round(p['min'] / n, 2), 'times': p['n'], 'games': len(p['games']), 'see': [dict(min=a, game=b, tick=c, note=e) for a, b, c, e in sorted(p['where'], reverse=True)[:5]]} for k, p in P.items()), key=lambda r: -r['min'])
    rows = [r for r in rows if r['games'] >= max(2, n // 40)]; step = {s: sum(s in g['steps'] for g in G) for s in ('won', 'pickaxe', 'altar', 'worm', 'destroyed')}; when = datetime.datetime.now(timezone.utc).strftime('%Y-%m-%d %H:%M'); foes = collections.Counter()
    for r in rows:
        if r['what'].startswith('killed by ') and r['who'] == 'network': foes[r['what'][10:]] += r['times']
    json.dump(dict(run=run, when=when, games=n, steps=step, deaths=[round(sum(g['deaths'][i] for g in G) / n, 1) for i in (0, 1)], problems=rows[:60], foes=dict(foes.most_common(40))), open('data/loop.json', 'w'), indent=0)
    with open('night/STUCK.md', 'w') as o:
        o.write(f'# What costs the most\n\nMade by `night/loop.py` from {n} whole games (run {run}, {when} UTC). Minutes a game. Overlaps are possible, so the column does not add up to a game.\nReached: ' + ', '.join(f'{k} {v}' for k, v in step.items()) + '. See a place again: the same world and settings repeat exactly, the tick is in the log.\n')
        for who, head in (('bug', 'Bugs and bad decisions (Claude)'), ('network', 'Reactions and footwork (practice)')):
            o.write(f'\n## {head}\n\n| minutes a game | what | when | times | games | worst places (game, tick) |\n|---|---|---|---|---|---|\n')
            for r in [r for r in rows if r['who'] == who][:20]: o.write(f"| {r['min']} | {r['what'].replace('|', '/')} | {r['part']} the Wall | {r['times']} | {r['games']} | {', '.join(s['game'] + ' ' + str(s['tick']) for s in r['see'][:3])} |\n")
    h = 'data/loop_history.csv'; new = not os.path.exists(h)
    with open(h, 'a') as o:
        if new: o.write('when,run,games,won,pickaxe,altar,worm,destroyed,deaths_before,deaths_after,worst_bug,minutes\n')
        b = next((r for r in rows if r['who'] == 'bug'), None); dd = [round(sum(g['deaths'][i] for g in G) / n, 1) for i in (0, 1)]; o.write(f"{when},{run},{n},{','.join(str(v) for v in step.values())},{dd[0]},{dd[1]},{b['what'].replace(',', ' ') if b else ''},{b['min'] if b else ''}\n")
    print(open('night/STUCK.md').read())
if __name__ == '__main__': main()
