#!/usr/bin/env python3
"""census.py DIR [ARM]: averages of what the bot has at every step of a run, over the test games in DIR (arm b unless another is named).

Reads the "census" lines (TerraBot/Core/Census.cs). A group (step, far or not) is replaced once 40 or more games of one run reach it, or when there is
nothing better yet. Writes data/census.json, docs/AVERAGES.md to read, and TerraBot/Core/Typical.cs, from which the practice starts take what they give.
Numbers are medians. Bag: what at least half of the games carry, in its median amount; tools: the one of middling power. Twins (iron and lead ...) count as one.
Only test games, never anything a person played."""
import sys, os, re, glob, json, collections, statistics as S
R = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); NEED = 40
I = {}
for l in open(R + '/data/items.txt', encoding='utf8'):
    a = l.rstrip('\n').split('|'); I[int(a[0])] = dict(name=a[1], pick=int(a[2]), axe=int(a[3]), hammer=int(a[4]), bow=int(a[5]), defense=int(a[6]), melee=int(a[7]), most=int(a[8]))
TWIN = [('Lead', 'Iron'), ('Tungsten', 'Silver'), ('Platinum', 'Gold'), ('Tin', 'Copper'), ('Palladium', 'Cobalt'), ('Orichalcum', 'Mythril'), ('Titanium', 'Adamantite'), ('Crimtane', 'Demonite')]
WOOD = {'Boreal Wood', 'Palm Wood', 'Rich Mahogany', 'Ebonwood', 'Shadewood', 'Ash Wood', 'Pearlwood'}
def kin(i):
    n = I.get(i, {}).get('name', str(i))
    if n == 'Vertebra': return 'Rotten Chunk'
    if n in WOOD: return 'Wood'
    if n.endswith(' Torch'): return 'Torch'
    for a, b in TWIN:
        if n.startswith(a + ' '): return b + n[len(a):]
    return n
def role(i):
    t = I.get(i)
    if not t: return None
    for r in ('pick', 'bow', 'axe', 'hammer', 'melee'):
        if t[r] > 0: return r
def mid(v): v = sorted(v); return v[(len(v) - 1) // 2] if v else 0
def ids(s): return [int(x) for x in s.split(',') if x]
def average(G):
    n = len(G); o = dict(n=n)
    for k in ('t', 'life', 'hp', 'mana', 'def', 'deaths', 'coins', 'y', 'hell', 'altars', 'clock'): o[k] = round(S.median(int(g[k]) for g in G))
    o['away'] = round(S.median(abs(int(g['dx'])) for g in G)); o['day'] = round(S.mean(int(g['day']) for g in G), 2); o['houses'] = round(S.mean(int(g['houses']) for g in G), 2)
    B = [g for g in G if 'bfrom' in g]
    if len(B) * 2 >= n:
        d = 1 if sum(int(g['bdir']) for g in B) >= 0 else -1; o['bridge'] = [round(S.median(int(g['bfrom']) for g in B if int(g['bdir']) == d)), d, round(S.median(int(g['blen']) for g in B)), round(S.median(int(g['brow']) for g in B))]
    # Armor: per place the piece of middling strength.
    arm = []
    for slot in range(3):
        v = []
        for g in G:
            for i in ids(g['armor']):
                nm = I[i]['name'].lower(); s = 0 if re.search('helm|hat|mask|hood|goggles|cap|headgear', nm) else 2 if re.search('greaves|leggings|pants|cuisses|boots', nm) else 1
                if s == slot: v.append(i)
        if len(v) * 2 >= n: arm.append(sorted(v, key=lambda i: (I[i]['defense'], i))[(len(v) - 1) // 2])
    o['armor'] = arm; w = [ids(g['wears']) for g in G]; k = mid([len(x) for x in w]); o['wears'] = [i for i, c in collections.Counter(i for x in w for i in set(x)).most_common(k)]
    h = [int(g['hook']) for g in G if g['hook'] != '0']; o['hook'] = collections.Counter(h).most_common(1)[0][0] if len(h) * 2 >= n else 0
    per = collections.Counter(i for g in G for i in set(ids(g['people']))); o['people'] = [i for i, c in per.items() if c * 2 >= n]
    bag = []; best = collections.defaultdict(list); amount = collections.defaultdict(list); which = collections.defaultdict(collections.Counter)
    for g in G:
        mine = collections.Counter(); top = {}
        for q in g['items'].split(','):
            if not q: continue
            i, c = map(int, q.split(':')); r = role(i)
            if r:
                if r not in top or I[i][r] > I[top[r]][r]: top[r] = i
                continue
            mine[kin(i)] += c; which[kin(i)][i] += 1
        for r, i in top.items(): best[r].append(i)
        for a, c in mine.items(): amount[a].append(c)
    for r, v in best.items():
        if len(v) * 2 >= n: bag.append([sorted(v, key=lambda i: (I[i][r], i))[(len(v) - 1) // 2], 1])
    for a, v in amount.items():
        if len(v) * 2 >= n: bag.append([which[a].most_common(1)[0][0], int(mid(v + [0] * (n - len(v)))) or int(mid(v))])
    o['items'] = bag; return o
def main():
    root, arm = sys.argv[1], sys.argv[2] if len(sys.argv) > 2 else 'b'; G = collections.defaultdict(list)
    for f in glob.glob(root + '/**/*.log', recursive=True):
        if not re.match(re.escape(arm) + r'-\d+', os.path.basename(f)): continue
        for m in re.finditer(r'^\[\d+\] census (\w+)\|(.*)$', open(f, errors='replace').read(), re.M):
            g = dict(x.split('=', 1) for x in m[2].split('|') if '=' in x)
            if 'items' in g: G[('far' if g['far'] == '1' else 'wall') + '/' + m[1]].append(g)
    J = R + '/data/census.json'; D = json.load(open(J)) if os.path.exists(J) else {}; new = 0
    for k, v in G.items():
        if len(v) >= NEED or len(v) >= 3 and len(v) >= D.get(k, {}).get('n', 0): D[k] = average(v); new += 1
    if not new: print('census: nothing to add'); return
    D = dict(sorted(D.items(), key=lambda q: (q[0].split('/')[0], q[1]['t']))); json.dump(D, open(J, 'w'), indent=0)
    nm = lambda i: I[i]['name']
    with open(R + '/docs/AVERAGES.md', 'w') as o:
        o.write('# What the bot has at each step\n\nMedians over test games, written by `tools/census.py` after every test. `far`: runs that go on past the Wall; `wall`: runs that stop there. `m10`, `m20` ...: after so many minutes.\nThe practice starts in the menu give out exactly this.\n\n| Step | Games | Minute | Hearts | Defense | Deaths | Gold | Bridge |\n|---|---|---|---|---|---|---|---|\n')
        for k, v in D.items(): o.write(f"| {k} | {v['n']} | {v['t']/60:.0f} | {v['life']/20:g} | {v['def']} | {v['deaths']} | {v['coins']/10000:.1f} | {str(v['bridge'][2]) + ' long, starts ' + str(abs(v['bridge'][0])) + ' from home' if 'bridge' in v else ''} |\n")
        for k, v in D.items():
            o.write(f"\n**{k}** ({v['n']} games): wears {', '.join(nm(i) for i in v['armor'] + v['wears'] + ([v['hook']] if v['hook'] else [])) or 'nothing'}. Carries " + ', '.join((f'{c} ' if c > 1 else '') + nm(i) for i, c in sorted(v['items'], key=lambda q: -q[1])) + '.\n')
    def line(k, v): return f"{k}|{v['n']}|{v['life']}|{v['mana']}|{v['coins']}|{','.join(map(str, v['armor']))}|{','.join(map(str, v['wears']))}|{v['hook']}|{','.join(map(str, v.get('bridge', [])))}|{','.join(f'{i}:{c}' for i, c in v['items'])}"
    with open(R + '/TerraBot/Core/Typical.cs', 'w') as o:
        o.write('namespace TerraBot.Core\n{\n    /// <summary>Written by tools/census.py: medians over test games, see docs/AVERAGES.md. Step, games, life, mana, coins, armor, accessories, hook, bridge (start from home, way, length, row under the top of hell), bag.</summary>\n    public static class Typical\n    {\n        public static readonly string[] Lines =\n        {\n')
        for k, v in D.items(): o.write(f'            "{line(k, v)}",\n')
        o.write('        };\n    }\n}\n')
    print(f'census: {new} steps from', max(len(v) for v in G.values()), 'games')
main()
