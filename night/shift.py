#!/usr/bin/env python3
"""The night shift: gets the bot's settings better on its own, round after round.

shift.py plan STATE        decides what this round is about and writes test/jobs-night.txt
shift.py judge STATE RUNS  reads what came out, keeps or drops, writes STATE/REPORT.md

A round either looks for something better (every saved death played over and over with settings turned up and down), or tries
what was found against what the bot uses now, both on the same brand-new worlds, whole games. Only whole games decide."""
import sys, os, re, json, glob, math, random, shutil, collections, statistics
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.dirname(HERE)
WORLDS, LOOPS, KNOBS, LIMIT = int(os.environ.get('WORLDS', 72)), int(os.environ.get('LOOPS', 72)), 24, 150.
ENOUGH, GIVEUP, SURE = 140, 430, 2.2   # worlds before anything is decided, worlds after which it gives up, how sure it has to be

def tune():
    """Every setting and its value in the code."""
    t = open(f'{ROOT}/TerraBot/Core/Tune.cs').read()
    return {m[1]: float(m[2]) for l in re.findall(r'public static float ([^;]+);', t) for m in re.finditer(r'(\w+) = (-?[\d.]+)f', l)}
def pool(): return {q[0]: (float(q[1]), float(q[2])) for q in (l.split() for l in open(f'{HERE}/pool.txt')) if q and q[0][0] != '#'}
def load(d):
    s = {'round': 0, 'seed': 7001, 'best': {}, 'try': None, 'tally': [], 'why': '', 'history': [], 'trend': [], 'deaths': {}, 'slow': {}, 'spots': []}
    if os.path.exists(f'{d}/state.json'): s.update(json.load(open(f'{d}/state.json')))
    known = tune(); s['best'] = {k: v for k, v in s['best'].items() if k in known}
    return s
def text(b): return ';'.join(f'{k}={v:g}' for k, v in sorted(b.items()))

def plan(d):
    s = load(d); lib = f'{ROOT}/test/library'; n = 0
    for f in glob.glob(f'{d}/moments/*.mom'): x = f'{lib}/night-{n:04}'; os.makedirs(x, exist_ok=True); shutil.copy(f, x + '/00.mom'); n += 1
    jobs = []
    if s['try'] is None:
        now = tune(); now.update(s['best']); p = {k: v for k, v in pool().items() if k in now}; r = random.Random(s['round'] * 7919 + 5); L = []
        for k in r.sample(sorted(p), min(KNOBS, len(p))):
            lo, hi = p[k]
            if (lo, hi) == (0, 1) and now[k] in (0, 1): a, b = 0, 1
            else: w = (hi - lo) * r.uniform(0.1, 0.25); a, b = max(lo, now[k] - w), min(hi, now[k] + w)
            if b > a: L.append(f'{k} {a:.4g} {b:.4g}')
        open(f'{ROOT}/test/night.list', 'w').write('\n'.join(L) + '\n')
        for i in range(LOOPS): jobs.append(f"evo-{i}|303-hell|evolve LIB 14 1200 {i} {LOOPS} night.list|2000|{text(s['best'])}|")
    else:
        for i in range(WORLDS):
            w = s['seed'] + i; jobs += [f"old-{w}|{w}|all 150|1100|{text(s['best'])}|", f"new-{w}|{w}|all 150|1100|{text(s['try'])}|"]
    open(f'{ROOT}/test/jobs-night.txt', 'w').write('\n'.join(jobs) + '\n')
    print(f"round {s['round'] + 1}: {'looking for something better' if s['try'] is None else 'trying ' + text(s['try'])}, {len(jobs)} jobs, {n} extra deaths to learn from")

def game(folder):
    """One whole game: minutes to the Wall's death (150 when it isn't), deaths. None when the machine let it down."""
    n = os.path.basename(folder); log, out = f'{folder}/{n}.log', f'{folder}/{n}.txt'
    if not (os.path.exists(log) and os.path.exists(out)): return None
    o = open(out, errors='replace').read(); t = open(log, errors='replace').read(); e = re.findall(r'errs=(\d+)', o)
    if 'RESULT gameticks' not in o or e and int(e[-1]) > 100: return None
    m = re.search(r'\[(\d+)\] Wall of Flesh defeated', t)
    return {'min': min(LIMIT, int(m[1]) / 3600) if m else LIMIT, 'won': bool(m), 'deaths': len(re.findall(r'\] died at', t)), 'log': t}

def learn(s, runs):
    import numpy as np
    knobs = [l.split() for l in open(f'{ROOT}/test/night.list') if l.strip()]; X, Y, F = [], [], []
    for f in glob.glob(f'{runs}/**/evo-*.txt', recursive=True):
        for l in open(f, errors='replace'):
            q = l.split()
            if len(q) != 11 or q[0] != 'EVO' or len(q[2]) != len(knobs): continue
            X.append([1. if c == '1' else -1. for c in q[2]]); a = list(map(int, q[3:])); Y.append(a[0] - a[4])
    if len(X) < 4000: return f'only {len(X)} pairs of fights came back, nothing decided'
    X, Y = np.array(X), np.array(Y, float); A = X.T @ X; b = np.linalg.solve(A, X.T @ Y); e = Y - X @ b
    se = np.sqrt(np.diag(np.linalg.inv(A)) * (e @ e) / (len(X) - len(knobs))); z = b / se
    pick = [i for i in np.argsort(-abs(z)) if abs(z[i]) >= 2.5][:5]
    now = tune(); now.update(s['best']); new = dict(s['best'])
    for i in pick:
        v = float(knobs[i][2] if z[i] > 0 else knobs[i][1])
        if abs(v - now[knobs[i][0]]) > 1e-6: new[knobs[i][0]] = v
    said = ', '.join(f"{knobs[i][0]} to {knobs[i][2] if z[i] > 0 else knobs[i][1]} ({abs(b[i]) * 100:.1f}% more survive)" for i in pick)
    if new == s['best']: return f'{2 * len(X):,} fights, nothing better found'
    s['try'], s['tally'], s['why'] = new, [], said
    return f'{2 * len(X):,} fights. Worth trying: {said}'

def duel(s, runs, d):
    g = {os.path.basename(f): game(f) for f in glob.glob(f'{runs}/old-*') + glob.glob(f'{runs}/new-*') if re.fullmatch(r'(old|new)-\d+', os.path.basename(f))}
    # Only worlds where both games came through.
    got = [(w, g[f'old-{w}'], g[f'new-{w}']) for w in range(s['seed'], s['seed'] + WORLDS) if g.get(f'old-{w}') and g.get(f'new-{w}')]
    s['seed'] += WORLDS
    s['tally'] += [[a['min'], b['min'], a['won'], b['won'], a['deaths'], b['deaths']] for _, a, b in got]
    if got:
        old = [a for _, a, _ in got]; watch(s, [(w, a) for w, a, _ in got])
        s['trend'].append([s['round'], len(old), sum(a['won'] for a in old), round(statistics.median(a['min'] for a in old), 1), round(sum(a['deaths'] for a in old) / len(old), 2)])
    os.makedirs(f'{d}/moments', exist_ok=True); fresh = sorted(f for w, _, _ in got for f in glob.glob(f'{runs}/old-{w}/*.mom'))
    random.Random(s['round']).shuffle(fresh)
    for i, f in enumerate(fresh[:60]): shutil.copy(f, f"{d}/moments/{s['round']:05}-{i:02}.mom")
    for f in sorted(glob.glob(f'{d}/moments/*.mom'))[:-600]: os.remove(f)
    T = s['tally']; n = len(T)
    if n < 2: return 'no games came back, trying again'
    x = [a[0] - a[1] for a in T]; mean = sum(x) / n; z = mean / max(1e-9, statistics.stdev(x) / math.sqrt(n)); wins = [sum(a[2] for a in T), sum(a[3] for a in T)]
    line = f"{n} worlds: beat the Wall {wins[1]} times against {wins[0]}, {abs(mean):.1f} min {'faster' if mean >= 0 else 'slower'} on average (sureness {z:+.1f}), deaths {sum(a[5] for a in T)} against {sum(a[4] for a in T)}"
    if n >= ENOUGH and z >= SURE and wins[1] >= wins[0]:
        s['best'], s['try'], s['tally'] = s['try'], None, []; return '**KEPT.** ' + line
    if n >= ENOUGH and z < 0.5 or n >= GIVEUP: s['try'], s['tally'] = None, []; return 'Dropped. ' + line
    return 'Not sure yet, more worlds next round. ' + line

def watch(s, games):
    """What goes wrong and where time goes, the newest rounds counting most."""
    died, slow = collections.Counter(), collections.Counter(); spots = []
    for w, a in games:
        for m in re.finditer(r'\[(\d+)\] died at (\(\S+?\)) while (.*?): (.*?) \(', a['log']): died[re.sub(r' at$', '', m[4]) + ', while ' + re.sub(r'[\d(].*', '', m[3]).strip()] += 1
        for m in re.finditer(r'min at GOAL .*\|\| (.*)', a['log']): slow[re.sub(r'[\d(].*', '', 'dodging' if m[1].startswith('dodging') else m[1]).strip()] += 1 / 3
        stuck = collections.Counter((m[2], m[3]) for m in re.finditer(r'\[(\d+)\] (replan: taking too long|\s+HOPPING).*?(\(\d+,\d+\))', a['log']))
        for (what, at), k in stuck.items():
            if k >= 3: spots.append([k, w, at, 'hopping' if 'HOP' in what else 'taking too long'])
        q = collections.Counter(m[1] for m in re.finditer(r'goal set: (.*)', a['log']))
        for what, k in q.items():
            if k >= 60: spots.append([k, w, what, 'keeps setting the same goal'])
    n = len(games)
    for name, c in (('deaths', died), ('slow', slow)):
        old = s[name]; s[name] = {k: round(0.6 * old.get(k, c[k] / n) + 0.4 * c[k] / n, 4) for k in set(old) | set(c)}; s[name] = dict(sorted(s[name].items(), key=lambda q: -q[1])[:40])
    s['spots'] = (sorted(spots, reverse=True)[:8] + s['spots'])[:24]

def report(s, d):
    now = tune(); R = [f"# Night shift, round {s['round']}", '', 'Written by the machines themselves. Whole games on brand-new random worlds decide what is kept.', '', '## What the bot uses now', '']
    R += [f'- {k}: {v:g} (in the code: {now[k]:g})' for k, v in sorted(s['best'].items()) if abs(now[k] - v) > 1e-6] or ['- The settings in the code. Nothing has beaten them yet.']
    if s['try'] is not None: R += ['', '## Being tried', '', f"- {text(s['try'])}", f"- {len(s['tally'])} worlds so far, decided from {ENOUGH} on"]
    R += ['', '## How it plays', '', '| round | games | beat the Wall | typical minutes | deaths a game |', '|---|---|---|---|---|'] + [f'| {a} | {b} | {c} | {m} | {x} |' for a, b, c, m, x in s['trend'][-15:]]
    R += ['', '## What kills it (per 100 games)', ''] + [f'- {v * 100:.0f}: {k}' for k, v in list(s['deaths'].items())[:12]]
    R += ['', '## Where the time goes (minutes a game)', ''] + [f'- {v:.1f}: {k}' for k, v in list(s['slow'].items())[:12]]
    R += ['', '## Places it got stuck (world seed, spot)', ''] + [f'- world {w}, {at}: {what}, {k} times' for k, w, at, what in s['spots'][:16]]
    R += ['', '## Every round', ''] + [f'- {h}' for h in reversed(s['history'][-80:])]
    open(f'{d}/REPORT.md', 'w').write('\n'.join(R) + '\n'); open(f'{d}/best.txt', 'w').write(text(s['best']) + '\n')

def judge(d, runs):
    s = load(d); s['round'] += 1
    said = learn(s, runs) if s['try'] is None else duel(s, runs, d)
    s['history'].append(f"round {s['round']}: {said}"); json.dump(s, open(f'{d}/state.json', 'w'), indent=1); report(s, d); print(s['history'][-1])

if __name__ == '__main__': plan(sys.argv[2]) if sys.argv[1] == 'plan' else judge(sys.argv[2], sys.argv[3])
