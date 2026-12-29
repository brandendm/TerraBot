#!/usr/bin/env python3
"""The scout: goes through whole games and writes down what cost the most, worst first.

scout.py RUNS OUT [pattern]   reads game folders (name-world), writes OUT/PROBLEMS.md and OUT/problems.json

Everything is counted in minutes a game, so that different kinds of trouble can be compared: a stage that took longer than usual, being stuck,
dying, and a lost game (which counts as an hour). Each problem comes with worlds to see it in and the last lines before it happened."""
import sys, os, re, json, glob, collections, statistics as S
LOST = 60.
WAIT = ('waiting', 'hunting', 'healing', 'building', 'defending', 'Wall ')
def tidy(s): return re.sub(r'[\d(:].*', '', 'dodging' if s.startswith('dodging') else s).strip()
def read(folder):
    n = os.path.basename(folder); log = f'{folder}/{n}.log'
    if not os.path.exists(log): return None
    L = [(int(m[1]), m[2]) for m in (re.match(r'\[(\d+)\] (.*)', l) for l in open(log, errors='replace')) if m and 'slow:' not in m[2]]
    if len(L) < 50: return None
    g = dict(name=n, world=n.split('-')[-1], L=L, end=L[-1][0], won=any('Wall defeated' in l for _, l in L), stage=[], pos=[], died=[])
    for t, l in L:
        m = re.match(r'min at GOAL \d+ \d ([^|]*) \| ([^|]*)\|.*\|\| (.*)', l)
        if m: g['stage'].append((t, m[1], m[2].strip(), tidy(m[3])))
        m = re.match(r'plan \((\d+),(\d+)\)|died at \((\d+),(\d+)\)', l)
        if m and m[1]: g['pos'].append((t, int(m[1]), int(m[2])))
        m = re.match(r'died at \((\d+),(\d+)\) while (.*?): (.*?) \(', l)
        if m: g['died'].append((t, int(m[1]), int(m[2]), tidy(m[3]), re.sub(r' at$', '', m[4])))
    return g
def at(g, t):
    r = ('start', '', '')
    for s in g['stage']:
        if s[0] > t + 1300: break
        r = s[1:]
    return r
def before(g, t, k=7): return [f'[{a}] {l[:170]}' for a, l in g['L'] if a <= t and not l.startswith(('plan', 'goal set', 'arrived', '  |', 'min at'))][-k:]
def scout(games):
    P = collections.defaultdict(lambda: dict(cost=0., times=0, where=[], tail=[])); n = len(games)
    def add(kind, cost, g, t):
        p = P[kind]; p['cost'] += cost / n; p['times'] += 1; p['where'].append((round(cost, 1), g['name'], t))
        if cost >= max(c for c, _, _ in p['where']): p['tail'] = before(g, t)
    # Longer than usual in one thing.
    spent = collections.defaultdict(dict)
    for g in games:
        c = collections.Counter((s[1], s[3]) for s in g['stage'])
        for k, v in c.items(): spent[k][g['name']] = v / 3
    for g in games:
        for k, d in spent.items():
            v = d.get(g['name'], 0); usual = S.median([d.get(q['name'], 0) for q in games])
            if v > usual + 5: last = [s[0] for s in g['stage'] if (s[1], s[3]) == k][-1]; add(f'Slow: {k[1]} ({k[0]})', v - usual, g, last)
    # On the same few tiles for minutes, though it is not waiting for anything.
    for g in games:
        i = 0; Q = g['pos']
        while i < len(Q):
            x0 = x1 = Q[i][1]; y0 = y1 = Q[i][2]; j = i
            while j + 1 < len(Q) and Q[j + 1][0] - Q[j][0] < 3600 and max(x1, Q[j + 1][1]) - min(x0, Q[j + 1][1]) <= 34 and max(y1, Q[j + 1][2]) - min(y0, Q[j + 1][2]) <= 26:
                j += 1; x0, x1, y0, y1 = min(x0, Q[j][1]), max(x1, Q[j][1]), min(y0, Q[j][2]), max(y1, Q[j][2])
            m = (Q[j][0] - Q[i][0]) / 3600
            if m >= 4:
                d = at(g, Q[j][0])
                if not d[2].startswith(WAIT): add(f'Stuck: {d[2]} ({d[0]})', m, g, Q[j][0])
            i = j + 1
    # Dying, and what that cost: until it is as far as it was, or five minutes at most for the sake of the count.
    for g in games:
        for k, (t, x, y, what, by) in enumerate(g['died']):
            d = at(g, t); back = next((a for a, l in g['L'] if a > t + 600 and re.match(r'plan \((\d+),(\d+)\)', l) and abs(int(re.match(r'plan \((\d+),(\d+)\)', l)[2]) - y) < 60), g['end']); m = min((back - t) / 3600, 12)
            add(f'Death: {by}, while {what} ({d[0]})', m, g, t)
            near = [q for q in g['died'][:k] if abs(q[1] - x) < 45 and abs(q[2] - y) < 45]
            if len(near) >= 2: add('Dies again and again in the same place', m, g, t)
    # Lost, and how it stood at the end.
    for g in games:
        if g['won']: continue
        s = g['stage'][-1] if g['stage'] else (0, '?', '?', '?'); gave = [l for _, l in g['L'][-6:] if 'giving up' in l or 'no help' in l]
        add('Lost: gave up' if gave else f'Lost: still at "{s[1]}", {re.sub(r"[0-9].*", "", s[2]).strip()}', LOST, g, g['end'])
    return sorted(((k, v) for k, v in P.items()), key=lambda q: -q[1]['cost'])
def write(out, R, games):
    w = [g for g in games if g['won']]; os.makedirs(out, exist_ok=True); won = lambda g: next(t for t, l in g['L'] if 'Wall defeated' in l) / 3600
    T = [f'# What costs the most, over {len(games)} whole games', '', 'Written by night/scout.py. Everything in minutes a game; a lost game counts as an hour.', '', f"Beat the Wall in {len(w)} of {len(games)}, typically after {S.median([won(g) for g in w]):.0f} minutes, {sum(len(g['died']) for g in games) / len(games):.2f} deaths a game." if w else '', '', '| | minutes a game | times | what | worst in |', '|---|---|---|---|---|']
    J = []
    for i, (k, v) in enumerate(R[:40]):
        top = sorted(v['where'], reverse=True)[:3]; T.append(f"| {i + 1} | {v['cost']:.2f} | {v['times']} | {k} | {', '.join(f'{a} ({c:g} min)' for c, a, _ in top)} |"); J.append(dict(what=k, cost=round(v['cost'], 3), times=v['times'], worst=top, before=v['tail']))
    T += ['', '## Just before', '']
    for q in J[:15]: T += [f"### {q['what']}", '', '```'] + q['before'] + ['```', '']
    open(f'{out}/PROBLEMS.md', 'w').write('\n'.join(T) + '\n'); json.dump(J, open(f'{out}/problems.json', 'w'), indent=1)
if __name__ == '__main__':
    pat = sys.argv[3] if len(sys.argv) > 3 else r'\w+-\d+'
    G = [g for g in (read(f) for f in sorted(glob.glob(f'{sys.argv[1]}/**/*-*', recursive=True)) if os.path.isdir(f) and re.fullmatch(pat, os.path.basename(f))) if g]
    R = scout(G); write(sys.argv[2], R, G); print('\n'.join(open(f'{sys.argv[2]}/PROBLEMS.md').read().split('\n')[:42]))
