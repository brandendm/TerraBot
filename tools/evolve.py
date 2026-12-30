#!/usr/bin/env python3
"""evolve.py plan OUT | judge DIR: the planner improves its own numbers, a round a night, nobody needed.
Odd rounds try eight random changes on half of the worlds. The best goes on to an even round: against today's numbers on the other half. Only what wins there
(by more than two standard errors) goes into Tune.cs. State in night/evolve.json, what happened in night/EVOLVE.md."""
import json, random, re, sys, os, statistics as st
sys.path.insert(0, os.path.dirname(__file__)); import score
ROOT = os.path.join(os.path.dirname(__file__), '..'); J = ROOT + '/night/evolve.json'; M = ROOT + '/night/EVOLVE.md'; T = ROOT + '/TerraBot/Core/Tune.cs'
# name: smallest, largest, whether changes are factors
KNOBS = {'AltarFirst': (-200, 600, 0), 'MeatFirst': (-200, 600, 0), 'SoulFirst': (-200, 600, 0), 'Aside': (10, 90, 1), 'Loyal': (.3, 1, 1), 'Patience': (90, 600, 1), 'WayCost': (.03, .5, 1), 'Pace': (8, 60, 1), 'HuntDeep': (15, 160, 1)}
def now(): t = open(T).read(); return {k: float(re.search(rf'public static float {k} = (-?[\d.]+)f;', t)[1]) for k in KNOBS}
def load(): return json.load(open(J)) if os.path.exists(J) else {'round': 1, 'tried': []}
def settings(d): return ';'.join(f'{k}={v:g}' for k, v in d.items())
def change(rng, base):
    d = {}
    for k in rng.sample(sorted(KNOBS), rng.choice([1, 1, 2, 3])):
        lo, hi, f = KNOBS[k]; v = base[k] * 2 ** rng.uniform(-1.2, 1.2) if f else base[k] + rng.choice([-1, 1]) * rng.uniform(100, 400)
        d[k] = round(min(hi, max(lo, v)), 3 if hi <= 1 else 0)
    return d
def worlds(s):
    w = [l.split()[0][:5] for l in open(sys.argv[3])]; random.Random(7).shuffle(w); return w[::2] if s['round'] % 2 else w[1::2]
def plan(out):
    s = load(); rng = random.Random(1000 + s['round']); base = now()
    if s['round'] % 2: s['arms'] = {'v%d' % i: change(rng, base) for i in range(1, 9)}
    else: s['arms'] = {'w': s['best']}
    ws = worlds(s); json.dump(s, open(J, 'w'), indent=1)
    with open(out, 'w') as f:
        for a, d in [('b', {})] + list(s['arms'].items()):
            for w in ws: f.write(f'{a}-{w}|{w}-after|quest {w}-after 5400 MechanicalWorm boss|3600|{settings(d)}|\n')
    print('round', s['round'], len(s['arms']) + 1, 'versions on', len(ws), 'worlds')
def judge(d):
    s = load(); g = score.games(d); b = g['b']; res = sorted(((score.against(g[a], b), a) for a in s['arms'] if a in g), reverse=True); lines = [f"\n## Round {s['round']} ({'eight changes' if s['round'] % 2 else 'the best of them again, on other worlds'})\n", f"Today's numbers: score {st.mean(b.values()):.1f} on {len(b)} worlds.\n"]
    for (m, e, n), a in res: lines.append(f"- {settings(s['arms'][a])}: {m:+.1f} +-{e:.1f} on {n} worlds")
    if res and s['round'] % 2:
        (m, e, n), a = res[0]
        if m > e: s['best'] = s['arms'][a]; s['round'] += 1; lines.append('\nThe first of these goes on to other worlds.')
        else: s['round'] += 2; lines.append('\nNone of them better. New ones next time.')
    elif res:
        (m, e, n), a = res[0]
        if m > 2 * e:
            t = open(T).read()
            for k, v in s['arms'][a].items(): t = re.sub(rf'(public static float {k} = )-?[\d.]+f;', rf'\g<1>{v:g}f;', t)
            open(T, 'w').write(t); lines.append('\n**Won again: these are the numbers now.**')
        else: lines.append('\nNot better there: it had been luck. Numbers stay.')
        s['round'] += 1
    s['tried'].append({'arms': s.pop('arms', {}), 'result': {a: [round(x, 2) for x in r] for r, a in res}}); json.dump(s, open(J, 'w'), indent=1)
    if not os.path.exists(M): open(M, 'w').write('# The planner tuning itself\n\nWritten by tools/evolve.py, one round a night. The score is how far a game gets from right after the Wall, 0 to 100 (tools/score.py). +- is one standard error.\n')
    open(M, 'a').write('\n'.join(lines) + '\n'); print('\n'.join(lines))
if __name__ == '__main__': plan(sys.argv[2]) if sys.argv[1] == 'plan' else judge(sys.argv[2])
