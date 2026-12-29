#!/usr/bin/env python3
"""averages.py GLOB...: how long each goal takes on average, in seconds, over the test games that beat the Wall.

These numbers go into Averages in TerraBot/Core/Goals.cs by hand. The mod never changes them itself, whatever is played with it."""
import sys, glob, re, statistics as S, collections
G = []
for pat in sys.argv[1:]:
    for f in glob.glob(pat, recursive=True):
        t = open(f, errors='replace').read(); w = re.search(r'\[(\d+)\] Wall defeated', t)
        if not w: continue
        per = collections.Counter(); last = 0
        for m in re.finditer(r'^\[(\d+)\] min at GOAL \d+ (\d) ', t, re.M):
            a = int(m[1])
            if a > int(w[1]): break
            per[int(m[2])] += a - last; last = a
        per[7] += int(w[1]) - last; G.append((per, int(w[1])))
print(len(G), 'games won')
for s in range(1, 8): v = [g[0][s] / 60 for g in G]; print(s, round(S.mean(v)), 'median', round(S.median(v)))
print('stray', sum(g[0][0] for g in G) / 60 / len(G), 'whole', round(S.mean(g[1] for g in G) / 60), round(sum(S.mean(g[0][s] for g in G) for s in range(0, 8)) / 60))
