#!/usr/bin/env python3
"""score.py DIR: how far every game got from right after the Wall (drill quest ... boss), one number each. 100 is the Destroyer dead at once, 0 is nothing.
Every step is worth its points, a little less the later it comes; standing still for over 20 seconds costs."""
import glob, re, sys, collections, statistics as st
STEPS = [(r'altar2@(\d+)', 10), (r'(?:Cobalt|Palladium)Bar@(\d+)', 10), (r'(?:Mythril|Orichalcum)Anvil@(\d+)', 15), (r'WORM@(\d+)', 30), (r'box@(\d+)', 10), (r'GOT DESTROYER (\d+)s', 25)]
def score(text, limit=5400):
    m = re.search(r'RESULT quest .*', text)
    if not m: return None
    s = 0.
    for rx, points in STEPS:
        x = re.search(rx, m[0])
        if x: s += points * (1 - 0.4 * min(1, int(x[1]) / limit))
    x = re.search(r'RESULT stood (\d+)s', text)
    return s - (min(10, int(x[1]) / 60) if x else 0)
def games(d):
    out = collections.defaultdict(dict)
    for f in glob.glob(d + '/**/*.txt', recursive=True):
        m = re.search(r'/([a-z]\w*)-(\d+)\.txt$', f); v = m and score(open(f, errors='ignore').read())
        if v is not None: out[m[1]][m[2]] = v
    return out
def against(a, b):
    """Mean difference a - b over worlds both played, and one standard error."""
    d = [a[w] - b[w] for w in a if w in b]
    return (st.mean(d), st.stdev(d) / len(d) ** .5, len(d)) if len(d) > 2 else (0, 99, len(d))
if __name__ == '__main__':
    g = games(sys.argv[1]); base = g.get('b')
    for a in sorted(g): print(a, len(g[a]), f'score {st.mean(g[a].values()):.1f}', '' if a == 'b' or not base else 'against b: %+.1f +-%.1f on %d worlds' % against(g[a], base))
