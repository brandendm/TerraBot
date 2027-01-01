"""run.py: a whole speedrun as a board game. No blocks, only the situation and what to do next; thousands of runs a second. (run.py learn MINUTES OUT | play NET | check)

Every choice takes minutes, may kill, and gives something. Where the numbers come from, best first:
  measured  the way to the Wall (240 test games), deaths before and after it, the Twins (the network's own fights), damage of weapons (data/arms.csv, real game)
  computed  minutes of work for an item (data/items.csv: recipes, drops, shops)
  guessed   every boss after the Twins, and how fast a perfect player does the steps after the Wall
SKILL: how much longer the bot of today takes for a step after the Wall than it should. 1 = as computed. Today it is about 6."""
import csv, json, os, sys, math, time, numpy as np
here = os.path.dirname(os.path.abspath(__file__)); D = here + '/../data/'
STEP = dict(Start=0, Caves=1, Evil=2, Hell=3, Dungeon=4, Wall=5, Altars=6, Mythril=7, Adamantite=8, Mech=9, Mechs=10, Plantera=11, Golem=12, Late=13, Cultist=14, Moon=15)
# name, step it belongs to (what must be done first is in open_()), life, damage a second taken in a real fight on foot with no defense, hit (damage of one hit), minutes to get ready, night only
BOSS = [('Evil boss', 5000, 2.5, 26, 4, 0), ('Skeletron', 4400, 3.5, 32, 3, 1), ('Wall of Flesh', 2200, 2.2, 45, 30, 0), ('Destroyer', 26000, 3.2, 60, 4, 1), ('Twins', 43000, 6.5, 60, 4, 1), ('Skeletron Prime', 28000, 7, 60, 4, 1), ('Plantera', 30000, 8, 70, 6, 0), ('Golem', 39000, 7, 80, 5, 0), ('Cultist', 32000, 9, 90, 2, 0), ('Pillars', 60000, 7, 80, 3, 0), ('Moon Lord', 145000, 11, 100, 1, 0)]   # life of the Wall and the Destroyer: as if hit once a shot (arrows go through many of its parts), fitted to what the bot does
B = {n: i for i, (n, *_) in enumerate(BOSS)}; NB = len(BOSS); GIVEUP = 600.
KINDS = ['Weapon', 'Armor', 'Moving', 'Tool', 'Other']; F = 20

def load():
    """The items worth thinking about: for each stage and kind the best few that the bot can use, by net cost, and what each does."""
    items = {int(r['id']): r for r in csv.DictReader(open(D + 'items.csv'))}; arms = {}
    if os.path.exists(D + 'arms.csv'):
        for r in csv.DictReader(open(D + 'arms.csv')): arms[int(r['id'])] = (float(r['near']), max(float(r['middle']), .8 * float(r['far'])), float(r['hits']))
    pick = {}; count = {}
    for r in sorted(csv.DictReader(open(D + 'stages.csv')), key=lambda r: (int(r['stage']), float(r['net']))):
        i = int(r['id']); k = (r['stage'], r['kind']); lim = dict(Weapon=6, Armor=9, Moving=5, Tool=3, Other=2).get(r['kind'], 0)
        if r['ranged'] != '1' or i in pick or i not in items or count.get(k, 0) >= lim: continue
        if r['name'] in ('Bomb', 'StickyBomb', 'Dynamite', 'StickyDynamite'): continue
        count[k] = count.get(k, 0) + 1; pick[i] = r
    out = []
    for i, r in pick.items():
        it = items[i]; k = r['kind']; n = r['name']; dmg, use = float(it['damage']), max(6., float(it['use_time'])); hit = dmg + 10
        if k == 'Weapon' and i in arms and arms[i][2] > 0: near, mid, h = arms[i]; hit = max(near, mid) / h + 6; rate = h if near >= mid else h * mid / max(near, 1)
        else: rate = 60 / use * .8
        slot = -1
        if k == 'Armor': slot = 0 if any(s in n for s in ('Helm', 'Mask', 'Hat', 'Hood', 'Head', 'Cap', 'Gi')) else 2 if any(s in n for s in ('Greaves', 'Leggings', 'Pants', 'Legs')) else 1
        speed = float(r['saves']) if k in ('Moving', 'Tool', 'Other') else 0
        out.append(dict(id=i, name=n, kind=KINDS.index(k), step=int(it['step']), work=float(it['minutes_of_work']), hit=hit, rate=rate, defense=float(it['defense']) if k == 'Armor' else 0, slot=slot, wings='Wings' in n or n in ('Jetpack', 'Hoverboard'), hook='Hook' in n or n == 'IvyWhip', boots='Boots' in n, pick=110 if n in ('CobaltPickaxe', 'CobaltDrill') else 130 if n in ('PalladiumPickaxe', 'PalladiumDrill') else 150 if 'Mythril' in n else 165 if 'Orichalcum' in n else 180 if 'Adamantite' in n or 'Titanium' in n else 200 if n in ('Drax', 'PickaxeAxe') or 'Chlorophyte' in n else 100 if n == 'MoltenPickaxe' else 0, speed=speed, mirror='Mirror' in n))
    names = {o['name'] for o in out}
    for n in ('MoltenPickaxe',):   # nothing after the altars goes without it
        if n not in names: i = next(i for i, q in items.items() if q['name'] == n); q = items[i]; out.append(dict(id=i, name=n, kind=3, step=int(q['step']), work=float(q['minutes_of_work']), hit=0, rate=0, defense=0, slot=-1, wings=False, hook=False, boots=False, pick=100, speed=5, mirror=False))
    return [o for o in out if not (o['kind'] == 3 and o['pick'] == 0 and not o['mirror'] and o['speed'] < 1)]

s_night = lambda i: BOSS[i][5] > 0   # a night boss leaves at dawn

class Game:
    """N runs side by side. Actions: the items, then the bosses, then: break altars, look for hearts, sleep until night."""
    def __init__(s, n, seed=0, skill=1., noise=.25):
        s.I = load(); s.K = len(s.I); s.A = s.K + NB + 3; s.n = n; s.rng = np.random.default_rng(seed); s.skill = skill; s.noise = noise; g = lambda k: np.array([float(o[k]) for o in s.I], np.float32)
        s.cost, s.step_, s.hit, s.rate, s.defense, s.kind, s.wing, s.hook, s.boot, s.pick, s.speed, s.mirror = map(g, ('work', 'step', 'hit', 'rate', 'defense', 'kind', 'wings', 'hook', 'boots', 'pick', 'speed', 'mirror')); 
        # SKILL 0: as slow as the bot really is, step by step (data/steps.csv, from whole test games). What wasn't measured counts as the ore steps or the soul steps, whichever it resembles.
        s.real = skill == 0; s.slow = np.ones(s.K, np.float32); s.slowb = 1.; s.skill = skill if skill else 1.
        if s.real:
            q = {r['step']: float(r['median']) / float(r['computed']) for r in csv.DictReader(open(D + 'steps.csv'))}; ore, far = q['CobaltRepeater'], q['MechanicalWorm']
            for i, o in enumerate(s.I): s.slow[i] = q.get(o['name'], ore if o['kind'] in (0, 1) and o['step'] in (6, 7, 8) else far if o['step'] >= 6 else ore)
            s.slowb = q['ALTARS']; s.noise = .8
        s.slot = g('slot').astype(int); s.step_ = s.step_.astype(int); s.blife = np.array([b[1] for b in BOSS], np.float32); s.bdps = np.array([b[2] for b in BOSS], np.float32); s.bhit = np.array([b[3] for b in BOSS], np.float32); s.bprep = np.array([b[4] for b in BOSS], np.float32); s.bnight = np.array([b[5] for b in BOSS], bool)
        s.ready = json.load(open(D + 'twins_fit.json')) if os.path.exists(D + 'twins_fit.json') else dict(a=0., b=3., wings=.2); s.reset(np.ones(n, bool), True)
    def reset(s, m, first=False):
        if first:
            n = s.n; s.t = np.zeros(n, np.float32); s.own = np.zeros((n, s.K), bool); s.beat = np.zeros((n, NB), bool); s.altar = np.zeros(n, bool); s.hearts = np.zeros(n, np.float32); s.deaths = np.zeros(n, np.float32); s.tries = np.zeros((n, NB), np.float32)
        s.t[m] = 4.; s.own[m] = False; s.beat[m] = False; s.altar[m] = False; s.hearts[m] = 5.; s.deaths[m] = 0; s.tries[m] = 0
    # what one is worth now
    def body(s):
        w = np.where(s.own[:, :] & (s.kind == 0), 1, 0); best = np.zeros((s.n, 2), np.float32)
        s.power = lambda d: np.maximum(np.max(np.where(w > 0, np.maximum(s.hit - d / 2, 1) * s.rate, 0), 1), 11.)
        df = sum(np.max(np.where(s.own & (s.slot == k), s.defense, 0), 1) for k in range(3)); s.df = df + 1; wings = (s.own & (s.wing > 0)).any(1); hook = (s.own & (s.hook > 0)).any(1); boots = (s.own & (s.boot > 0)).any(1); s.fly = wings; s.pk = np.max(np.where(s.own, s.pick, 0), 1)
        s.quick = 1 - .06 * hook - .08 * boots - .10 * wings - .10 * (s.own & (s.mirror > 0)).any(1) - np.where(s.pk >= 100, .06, 0); s.hook_, s.boots_ = hook, boots
    def open_(s):
        b = s.beat; hard = b[:, B['Wall of Flesh']]; mechs = b[:, [3, 4, 5]]; one = np.ones(s.n, bool); evil = b[:, 0] | hard
        return np.stack([one, one, evil, one, b[:, 1], hard, hard & s.altar & (s.pk >= 100), hard & s.altar & (s.pk >= 110), hard & s.altar & (s.pk >= 150), mechs.any(1), mechs.all(1), b[:, 6], b[:, 7], b[:, 7], b[:, 8], b[:, 10]], 1)
    def odds(s):
        """Chance to win against each boss: how long one lives against how long it takes. The shape and the worth of wings come from the network's real fights with the Twins."""
        lives = s.hearts * 20 + 150 + (s.hearts >= 20) * 50; o = np.zeros((s.n, NB), np.float32); kill = np.zeros_like(o)
        for i, (n, life, dps, hit, _, _) in enumerate(BOSS):
            guard = 24 if i >= 3 else 10; k = life / s.power(guard) * 1.15; take = dps * np.maximum(hit - s.df / 2, hit * .08) / hit * np.where(s.fly, s.ready['wings'] if i == 4 else max(.3, s.ready['wings']), 1.) * np.where(s.boots_, .85, 1) * np.where(s.hook_, .95, 1); o[:, i] = 1 / (1 + np.exp(-np.clip(s.ready['a'] + s.ready['b'] * np.log(lives / take / k), -30, 30))) * np.where(s_night(i) & (k > 440), 0, 1); kill[:, i] = k / 60
        s.kill = kill; return o * .985
    def night(s): c = s.t % 24.; return (c > 11.) & (c < 18.), np.where(c <= 11., 11. - c, np.where(c >= 18, 35. - c, 0))   # a run starts in the morning; nights are nine minutes, the first two thirds are good to begin a fight
    def mask(s):
        s.body(); op = s.open_(); m = np.zeros((s.n, s.A), bool); can = op[:, s.step_] & ~s.own; w = s.own & (s.kind == 0); bestp = s.power(15)[:, None]; worth = np.ones((s.n, s.K), bool)
        p = np.maximum(s.hit - 7.5, 1) * s.rate; worth &= ~((s.kind == 0) & (p[None] <= bestp * 1.02)); 
        for k in range(3): cur = np.max(np.where(s.own & (s.slot == k), s.defense, 0), 1)[:, None]; worth &= ~((s.slot == k) & (s.defense[None] <= cur))
        worth &= ~((s.pick > 0) & (s.pick[None] <= s.pk[:, None])); worth &= ~((s.wing > 0) & s.fly[:, None]); worth &= ~((s.hook > 0) & s.hook_[:, None]); worth &= ~((s.boot > 0) & s.boots_[:, None]); m[:, :s.K] = can & worth
        b = s.beat; hard = b[:, 2]; e = np.zeros((s.n, NB), bool); e[:, 0] = True; e[:, 1] = True; e[:, 2] = True; e[:, 3:6] = (hard & s.altar)[:, None]; e[:, 6] = op[:, 10]; e[:, 7] = b[:, 6]; e[:, 8] = b[:, 7]; e[:, 9] = b[:, 8]; e[:, 10] = b[:, 9]; m[:, s.K:s.K + NB] = e & ~b; m[:, s.K + NB] = hard & ~s.altar; m[:, s.K + NB + 1] = s.hearts < 20; m[:, s.K + NB + 2] = ~s.night()[0]; s.m = m; return m
    def see(s):
        """State, and for every choice what it would bring: so a new item needs no new network."""
        m = s.mask(); s.o = s.odds(); ni, wait = s.night(); hard = s.beat[:, 2]; st = np.concatenate([np.stack([s.t / 100, ni, wait / 24, s.hearts / 20, s.df / 60, np.log(s.power(15)) / 6, s.fly, s.hook_, s.boots_, s.pk / 200, s.altar, hard, s.quick, s.deaths / 20], 1), s.beat], 1).astype(np.float32)
        f = np.zeros((s.n, s.A, F), np.float32); K = s.K; f[:, :K, 0] = np.log1p(s.cost * np.where(hard[:, None], s.slow[None], 1) * s.slack(hard)[:, None]) / 4; f[:, :K, 1] = np.where(s.kind == 0, np.log(np.maximum(np.maximum(s.hit - 7.5, 1) * s.rate / s.power(15)[:, None], .1)), 0)
        for k in range(3): cur = np.max(np.where(s.own & (s.slot == k), s.defense, 0), 1)[:, None]; f[:, :K, 2] += np.where(s.slot == k, (s.defense[None] - cur) / 15, 0)
        f[:, :K, 3] = s.wing; f[:, :K, 4] = s.hook; f[:, :K, 5] = s.boot; f[:, :K, 6] = s.pick / 200; f[:, :K, 7] = s.mirror; f[:, :K, 8] = s.speed / 20; f[:, :K, 9] = 1; f[:, K:K + NB, 10] = s.o; f[:, K:K + NB, 11] = np.log1p(s.kill) / 3; f[:, K:K + NB, 12] = np.arange(NB) / NB; f[:, K:K + NB, 13] = 1; f[:, K:K + NB, 14] = s.tries / 3; f[:, K + 3:K + 6, 15] = 1; f[:, K + 6:K + NB, 16] = 1; f[:, K + NB, 17] = 1; f[:, K + NB + 1, 18] = 1; f[:, K + NB + 2, 19] = 1; return st, f, m
    def slack(s, hard): return np.where(hard, s.skill, 1.)
    def work(s, i, minutes, hard, r):
        """Minutes of ordinary work: noise, getting about, and dying at it. Before the Wall 1.35 deaths in 43 minutes, after it 25 in 65 with 6 defense; a real weapon halves that (all measured)."""
        d = minutes * s.slack(hard[i]) * s.quick[i] * np.exp(s.noise * r.standard_normal(len(i)) - (0 if s.real else s.noise ** 2 / 2)); rate = np.where(hard[i], .38 * np.exp(-(s.df[i] - 6) / 14) * np.where(s.power(15)[i] > 45, .5, 1), .035 * np.exp(-(s.df[i] - 5) / 12)); dead = r.poisson(np.minimum(rate * d, 60)); s.deaths[i] += dead; s.t[i] += d + dead * np.where(hard[i], 1.6, 1.2)
    def step(s, a):
        r = s.rng; K = s.K; t0 = s.t.copy(); b0 = s.beat.copy(); hard = s.beat[:, 2].copy(); it = np.nonzero(a < K)[0]
        if len(it): s.work(it, s.cost[a[it]] * np.where(hard[it], s.slow[a[it]], 1), hard, r); s.own[it, a[it]] = True
        bo = np.nonzero((a >= K) & (a < K + NB))[0]
        if len(bo):
            j = a[bo] - K; first = s.tries[bo, j] == 0; s.work(bo, np.where(first, s.bprep[j], s.bprep[j] * .4), hard, r); ni, wait = s.night(); s.t[bo] += np.where(s.bnight[j], wait[bo], 0); win = r.random(len(bo)) < s.o[bo, j]; k = s.kill[bo, j]; s.t[bo] += np.where(win, k, np.minimum(k, 6) * r.random(len(bo)) + 1.5); s.beat[bo, j] |= win; s.tries[bo, j] += 1; s.deaths[bo] += ~win
        al = np.nonzero(a == K + NB)[0]
        if len(al): s.work(al, np.full(len(al), 5. * s.slowb), hard, r); s.altar[al] = True
        he = np.nonzero(a == K + NB + 1)[0]
        if len(he): s.work(he, 1.5 + .25 * s.hearts[he], hard, r); s.hearts[he] += 1
        sl = np.nonzero(a == K + NB + 2)[0]
        if len(sl): s.t[sl] += s.night()[1][sl] / 5 + .3   # in a bed time runs five times as fast
        new = (s.beat & ~b0)[:, 2:].sum(1); won = s.beat[:, 10]; over = won | (s.t > (3000. if s.real else GIVEUP)); lim = 3000. if s.real else GIVEUP; gain = .3 * new - (s.t - t0) / (lim / 10) - np.where(over & ~won, 3., 0); info = np.stack([won, s.t, s.deaths], 1)[over].copy(); s.reset(over); return gain.astype(np.float32), over, info
    def name(s, a): return s.I[a]['name'] if a < s.K else BOSS[a - s.K][0].upper() if a < s.K + NB else ['ALTARS', 'a heart', 'sleep till night'][a - s.K - NB]

def baseline(s, st, f, m, how):
    """random: anything legal. greedy: a boss once the odds are good, else the best improvement for its minutes. bot: what the bot does today."""
    n = s.n; K = s.K; r = s.rng
    if how == 'bot':
        ix = {o['name']: i for i, o in enumerate(s.I)}; a = np.full(n, -1)
        for c in [K + 2, ix['MoltenPickaxe'], K + NB, ix.get('CobaltRepeater', 0), ix.get('CobaltHelmet', 0), ix.get('CobaltBreastplate', 0), ix.get('CobaltLeggings', 0), K + 3]: a = np.where((a < 0) & m[:, c], c, a)
        g = baseline(s, st, f, m, 'greedy'); return np.where(a < 0, g, a)
    if how == 'random': return np.where(m, r.random(m.shape), -1).argmax(1)
    a0 = np.array([i for i, o in enumerate(s.I) if o['name'] == 'MoltenPickaxe']); need = {'greedy': .6, 'rush': .25}[how]; a = np.full(n, -1); seq = [2, 4, 3, 5, 6, 7, 8, 9, 10]
    for j in seq: a = np.where((a < 0) & m[:, K + j] & (s.o[:, j] >= need), K + j, a)
    a = np.where((a < 0) & m[:, K + NB], K + NB, a); val = (f[:, :K, 1].clip(0) * 6 + f[:, :K, 2].clip(0) * 5 + f[:, :K, 3] * 12 + f[:, :K, 4] * 3 + f[:, :K, 5] * 3 + f[:, :K, 6] * 4 + f[:, :K, 7] * 3) / (s.cost * np.where(s.beat[:, 2:3], s.slow[None], 1) * s.slack(s.beat[:, 2])[:, None] + 1); val = np.where(m[:, :K], val, -1); q = val.argmax(1); a = np.where((a < 0) & (val.max(1) > .15), q, a); a = np.where((a < 0) & m[:, K + NB + 1], K + NB + 1, a); a = np.where((a < 0) & (val.max(1) > 0), q, a); left = m[:, K:K + NB] & (np.arange(NB) >= 2); a = np.where(m[:, a0[0]] & s.beat[:, 2], a0[0], a); return np.where(a < 0, np.where(left.any(1), K + left.argmax(1), m.argmax(1)), a)

def test(act, n=2000, seed=5, skill=1.):
    s = Game(n, seed, skill); seen = np.zeros(n, bool); res = np.zeros((n, 3))
    for _ in range(600):
        st, f, m = s.see(); a = act(s, st, f, m); _, over, info = s.step(a); new = over & ~seen; full = np.zeros((n, 3)); full[over] = info; res[new] = full[new]; seen |= over
        if seen.all(): break
    w = res[:, 0] > 0; return dict(won=round(float(w.mean()), 3), median=round(float(np.median(np.where(w, res[:, 1], 9999))), 1), best=round(float(res[w, 1].min()), 1) if w.any() else None, deaths=round(float(res[:, 2].mean()), 1))

def nets():
    import torch, torch.nn as nn
    class Net(nn.Module):
        def __init__(s, S=14 + NB, H=128):
            super().__init__(); s.a = nn.Sequential(nn.Linear(S, H), nn.ReLU(), nn.Linear(H, H), nn.ReLU()); s.b = nn.Sequential(nn.Linear(F, 64), nn.ReLU()); s.c = nn.Sequential(nn.Linear(H + 64, 64), nn.ReLU(), nn.Linear(64, 1)); s.v = nn.Sequential(nn.Linear(S, H), nn.ReLU(), nn.Linear(H, H), nn.ReLU(), nn.Linear(H, 1)); nn.init.orthogonal_(s.c[2].weight, .01)
        def forward(s, st, f, m): h = s.a(st); q = s.c(torch.cat([h[:, None].expand(-1, f.shape[1], -1), s.b(f)], -1))[..., 0]; return q.masked_fill(~m, -1e9)
    return Net
def player(net):
    import torch
    def act(s, st, f, m):
        with torch.no_grad(): return net(torch.from_numpy(st), torch.from_numpy(f), torch.from_numpy(m)).argmax(-1).numpy()
    return act

def flat(net):
    import torch.nn as nn; return np.concatenate([np.concatenate([q.weight.detach().numpy().ravel(), q.bias.detach().numpy().ravel()]) for part in (net.a, net.b, net.c, net.v) for q in part if isinstance(q, nn.Linear)]).astype('<f4').tobytes()   # as Journey.cs reads it
def table(out):
    """Items, bosses and numbers for the game's copy of this board (TerraBot/Core/Journey.cs)."""
    g = Game(2, 0, 0.); z = lambda v: format(float(v), '.9g')
    with open(out, 'w') as h:
        for i, o in enumerate(g.I): h.write('|'.join(['item', str(o['id']), o['name'], str(o['kind']), str(o['step']), str(o['slot'])] + [z(v[i]) for v in (g.cost, g.hit, g.rate, g.defense, g.wing, g.hook, g.boot, g.pick, g.speed, g.mirror, g.slow)]) + '\n')
        for b in BOSS: h.write('boss|' + '|'.join([b[0]] + [z(v) for v in b[1:]]) + '\n')
        h.write('rest|' + '|'.join(z(v) for v in (g.ready['a'], g.ready['b'], g.ready['wings'], g.slowb, g.noise)) + '\n')
def sample(net, out, n=40, steps=70):
    """For the test that the copy is the same: states of random and played runs with everything that comes out of them."""
    import torch; g = Game(n, 3, 0.); rows = []
    with open(out, 'wb') as h:
        for k in range(steps):
            st, f, m = g.see(); q = net(torch.from_numpy(st), torch.from_numpy(f), torch.from_numpy(m)).detach().numpy(); v = net.v(torch.from_numpy(st))[:, 0].detach().numpy(); i = k % n
            np.concatenate([[g.t[i], g.altar[i], g.hearts[i], g.deaths[i]], g.beat[i], g.tries[i], g.own[i], st[i], f[i].ravel(), m[i], np.where(m[i], q[i], 0), [v[i]]]).astype('<f4').tofile(h); g.step(baseline(g, st, f, m, 'random' if k % 3 else 'greedy'))
def learn(mins, out, skill=1., start=None):
    import torch, torch.nn as nn; torch.set_num_threads(os.cpu_count()); net = nets()(); N, T = 384, 48; GAM, LAM = 1., .95; LR = 6e-4; opt = torch.optim.Adam(net.parameters(), LR, eps=1e-5); s = Game(N, int(time.time()), skill); t0 = time.time(); k = 0; roll = []; runs = 0
    if start and os.path.exists(start): net.load_state_dict(torch.load(start))
    st, f, m = s.see(); tt = torch.from_numpy
    if not (start and os.path.exists(start)):   # school first: copy the two simple plans, so that it starts by winning; then it is on its own
        half = np.arange(N) < N // 2; ts = time.time(); hist = []
        while time.time() - ts < min(100, mins * 12):
            a = np.where(half, baseline(s, st, f, m, 'rush'), baseline(s, st, f, m, 'greedy')); q = net(tt(st), tt(f), tt(m)).log_softmax(-1); loss = -(q.gather(-1, tt(a)[:, None])).mean(); opt.zero_grad(); loss.backward(); opt.step(); x = st; r, over, _ = s.step(a); hist.append((x, r, over)); st, f, m = s.see()
        V = net.v(tt(st))[:, 0].detach().numpy() * 0; X, R = [], []
        for x, r, over in reversed(hist): V = r + V * (1 - over); X.append(x); R.append(V.copy())
        X = tt(np.concatenate(X[60:]).astype(np.float32)); R = tt(np.concatenate(R[60:]).astype(np.float32))
        for _ in range(300): i = torch.randint(len(X), (2048,)); l = ((net.v(X[i])[:, 0] - R[i]) ** 2).mean(); opt.zero_grad(); l.backward(); opt.step()
        print(f'school: copies {loss.item():.2f}, value off by {l.item() ** .5:.2f}', test(player(net), 500, skill=skill), flush=True)
    live = os.environ.get('LIVE', ''); sent = -1e9; top = None; rows = ['minute,runs,won,median']; worth = lambda q: q['won'] * 3000 - q['won'] * q['median']
    while (used := (time.time() - t0) / 60) < mins:
        if live and used - sent > 6:   # an exam, always the same runs; what does best so far goes to the game
            sent = used; q = test(player(net), 1500, skill=skill); rows.append(f"{used:.1f},{runs},{q['won']},{q['median']}"); print('exam', q, flush=True)
            if top is None or worth(q) > worth(top): top = q; open(live + '/net.tmp', 'wb').write(flat(net)); os.replace(live + '/net.tmp', live + '/net.bin'); torch.save(net.state_dict(), live + '/best.pt'); json.dump(q, open(live + '/exam.json', 'w'))
            open(live + '/curve.csv', 'w').write('\n'.join(rows) + '\n')
        for g in opt.param_groups: g['lr'] = LR * max(.1, 1 - used / mins)
        X, Fe, M, A, L, V, R, E = [], [], [], [], [], [], [], []
        with torch.no_grad():
            for _ in range(T):
                x, fe, ma = tt(st), tt(f), tt(m); q = net(x, fe, ma).log_softmax(-1); a = torch.distributions.Categorical(logits=q).sample(); X.append(x); Fe.append(fe); M.append(ma); A.append(a); L.append(q.gather(-1, a[:, None])[:, 0]); V.append(net.v(x)[:, 0]); r, over, info = s.step(a.numpy()); R.append(tt(r)); E.append(tt(over.astype(np.float32))); roll += list(map(tuple, info)); runs += len(info); st, f, m = s.see()
            V.append(net.v(tt(st))[:, 0]); G = torch.zeros(N); Ad = [None] * T
            for t in reversed(range(T)): G = R[t] + GAM * V[t + 1] * (1 - E[t]) - V[t] + GAM * LAM * (1 - E[t]) * G; Ad[t] = G
        x, fe, ma, a, l, ad = map(torch.cat, (X, Fe, M, A, L, Ad)); ret = ad + torch.cat(V[:-1]); ad = (ad - ad.mean()) / (ad.std() + 1e-6); ent_w = .004 * max(.05, 1 - used / mins)
        for _ in range(3):
            for i in torch.randperm(len(x)).split(2304):
                q = net(x[i], fe[i], ma[i]).log_softmax(-1); p = q.exp(); ra = (q.gather(-1, a[i][:, None])[:, 0] - l[i]).exp(); ent = -(p * q.clamp(min=-50)).sum(-1).mean(); loss = -torch.min(ra * ad[i], ra.clamp(.8, 1.2) * ad[i]).mean() + .5 * ((net.v(x[i])[:, 0] - ret[i]) ** 2).mean() - ent_w * ent; opt.zero_grad(); loss.backward(); nn.utils.clip_grad_norm_(net.parameters(), .5); opt.step()
        k += 1; roll = roll[-1500:]
        if k % 20 == 0 and roll: z = np.array(roll); w = z[:, 0] > 0; print(f'{used:5.1f} min {runs:8d} runs | Moon Lord dead {w.mean():.3f} median {np.median(np.where(w, z[:, 1], 9999)):.0f} min, deaths {z[:, 2].mean():.1f} | ent {ent.item():.2f}', flush=True)
    torch.save(net.state_dict(), out); print(runs, 'runs;', test(player(net), skill=skill)); return net

def plan(act, skill=1., n=1500, seed=11):
    """How it plays: when each thing happens in the winning runs, and in how many of them."""
    s = Game(n, seed, skill); log = [[] for _ in range(n)]; done = np.zeros(n, bool); won = np.zeros(n, bool); end = np.zeros(n)
    for _ in range(600):
        st, f, m = s.see(); a = act(s, st, f, m); t = s.t.copy()
        for i in np.nonzero(~done)[0]: log[i].append((s.name(a[i]), t[i]))
        _, over, info = s.step(a); full = np.zeros((n, 3)); full[over] = info; new = over & ~done; won[new] = full[new, 0] > 0; end[new] = full[new, 1]; done |= over
        if done.all(): break
    from collections import defaultdict; C = defaultdict(list)
    for i in np.nonzero(won)[0]:
        seen = set()
        for nme, t in log[i]:
            if nme not in seen or nme in ('a heart',): seen.add(nme); C[nme].append(t)
    W = max(1, won.sum()); rows = [(np.median(v), k, len(v) / W) for k, v in C.items()]; return [(round(float(t), 1), k, round(float(p), 2)) for t, k, p in sorted(rows) if p > .3], round(float(np.median(end[won])), 1) if won.any() else None

if __name__ == '__main__':
    w = sys.argv[1] if len(sys.argv) > 1 else 'check'; sk = float(os.environ.get('SKILL', 1))
    if w == 'check':
        g = Game(10); print(g.K, 'items,', g.A, 'choices'); t = time.time(); [print(f'skill {k}: {h:7}', test(lambda s, st, f, m: baseline(s, st, f, m, h), 1000, skill=k)) for k in (1, 0) for h in ('random', 'rush', 'greedy', 'bot')]; print(round(time.time() - t), 's')
    if w == 'table': table(sys.argv[2])
    if w in ('flat', 'sample'):
        import torch; net = nets()(); net.load_state_dict(torch.load(sys.argv[2])); open(sys.argv[3], 'wb').write(flat(net)) if w == 'flat' else sample(net, sys.argv[3])
    if w == 'learn': learn(float(sys.argv[2]), sys.argv[3], sk, sys.argv[4] if len(sys.argv) > 4 else None)
    if w == 'play':
        import torch; net = nets()(); net.load_state_dict(torch.load(sys.argv[2])); print(test(player(net), skill=sk)); rows, med = plan(player(net), sk); print('typical win', med); [print(f'{t:6.1f}  {k:28} {100 * p:.0f}%') for t, k, p in rows]
