#!/usr/bin/env python3
"""prices.py DIR...: what every errand of the planner really took in test games ("RESULT spent" lines), written to TerraBot/Core/Prices.cs.
A price with little behind it stays close to the old one."""
import glob, re, sys, collections, os
T = collections.defaultdict(lambda: [0, 0]); P = os.path.join(os.path.dirname(__file__), '..', 'TerraBot', 'Core', 'Prices.cs')
for d in sys.argv[1:]:
    for f in glob.glob(d + '/**/*.txt', recursive=True):
        for n, t, g in re.findall(r'RESULT spent ((?:Mine|Hunt) \d+ \w+ \w+): \d+s, there (\d+)s, got (\d+)', open(f, errors='ignore').read()):
            T[n][0] += int(t); T[n][1] += int(g)
old = dict((a, float(b)) for a, b in re.findall(r'\["([^"]+)"\] = ([\d.]+)f', open(P).read())) if os.path.exists(P) else {}
new = dict(old)
for n, (t, g) in T.items():
    if t < 300: continue
    new[n] = round((t + 3 * old.get(n, t / max(g, 1))) / (g + 3), 1)
open(P, 'w').write("using System.Collections.Generic;\n\nnamespace TerraBot.Core\n{\n    /// <summary>Seconds for one, on the spot, measured in test games. Written by tools/prices.py.</summary>\n    public static class Prices\n    {\n        public static readonly Dictionary<string, float> Known = new()\n        {\n" + "".join(f'            ["{k}"] = {v}f,\n' for k, v in sorted(new.items())) + "        };\n    }\n}\n")
for k, v in sorted(new.items()): print(k, old.get(k), '->', v)
