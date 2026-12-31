"""killers.py RUN...: what killed the bot in the unchanged games of these runs, for the page in the menu (TerraBot/Stats/deaths.csv).
One line a cause: cause|deaths|during what mostly|deaths before the Wall|minute it typically happens."""
import sys, re, glob, collections, os, statistics as S
AB = os.environ.get('AB', os.path.expanduser('~/ab')); D = collections.defaultdict(list); games = won = none = 0
for run in sys.argv[1:]:
    for f in glob.glob((run if os.path.isdir(run) else f'{AB}/raw/{run}') + '/**/*.log', recursive=True):
        if not re.match(r'b-\d+', os.path.basename(f)): continue
        t = open(f, errors='replace').read(); games += 1; w = re.search(r'^\[(\d+)\] census \w*won\|', t, re.M); won += bool(w); k = 0
        for m in re.finditer(r'^\[(\d+)\] died at \S+ while ([^\n]*?): ([^:(\n]*) \((?:day|night)\)', t, re.M):
            if w and int(m[1]) > int(w[1]): break
            k += 1; doing = re.sub(r'\d+', 'N', m[2]); doing = 'fighting or dodging' if re.match('dodging|fighting|swinging', doing) else re.split(r'[,(%]', doing)[0].strip(); D[{'other 7': 'buried in sand', 'other 255': 'unknown'}.get(m[3].strip(), m[3].strip())].append((doing, int(m[1]) / 3600))
        none += k == 0
if games < 60: sys.exit('too few games to say anything')
os.makedirs('TerraBot/Stats', exist_ok=True)
with open('TerraBot/Stats/deaths.csv', 'w') as o:
    o.write(f'#|{games}|{won}|{none}|{sum(map(len, D.values()))}\n')
    for c, l in sorted(D.items(), key=lambda q: -len(q[1])): o.write(f"{c}|{len(l)}|{collections.Counter(d for d, _ in l).most_common(1)[0][0]}|{S.median(m for _, m in l):.0f}\n")
print(open('TerraBot/Stats/deaths.csv').read()[:1800])
