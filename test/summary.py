#!/usr/bin/env python3
"""summary.py folder: one line per test, or per group of checkpoint tests. Every run counts, the losses too."""
import sys, os, re, glob, collections
root = sys.argv[1]; groups = collections.OrderedDict(); causes = collections.Counter()
for f in sorted(glob.glob(root + "/**/*.log", recursive=True)):
    d = os.path.basename(os.path.dirname(f)); n = os.path.basename(f)[:-4]
    key = d if n != d else re.sub(r"-?m?\d+(-\d+)?$", "", n)
    t = open(f, errors="replace").read(); g = groups.setdefault(key, collections.Counter()); g["runs"] += 1
    died = re.findall(r"died at .*? while (.*?): (.*?) \(", t); g["deaths"] += len(died); g["clean"] += not died
    for a, b in died: causes[re.sub(r" at \(.*", "", b)] += 1
    g["eye"] += "Eye: defeated" in t; g["bow"] += bool(re.search(r"crafted (Demon|Tendon) Bow", t))
    g["bridge started"] += "building the bridge" in t; g["bridge done"] += "bridge done" in t
    g["guide dead"] += "Guide dead" in t
    out = f[:-4] + ".txt"; e = re.findall(r"errs=(\d+)", open(out, errors="replace").read()) if os.path.exists(out) else []; g["BROKEN"] += bool(e) and int(e[-1]) > 100   # the world stood still: this run proves nothing
    g["bought"] += bool(re.search(r"bought [1-9]\d* dynamite", t))
    g["wall fights"] += t.count("Wall drop"); g["wall won"] += "Wall of Flesh defeated" in t
    g["doll"] += "got the Guide Voodoo Doll" in t; g["ready"] += "ready for the Wall" in t
    m = re.search(r"ready for the Wall after (\d+)", t)
    if m: g["ready minutes"] += int(m[1])
cols = ["runs", "BROKEN", "deaths", "clean", "eye", "bow", "bridge started", "bridge done", "doll", "ready", "guide dead", "bought", "wall fights", "wall won"]
print("| group | " + " | ".join(cols) + " | average minutes to ready |"); print("|" + "---|" * (len(cols) + 2))
for k, g in groups.items(): print(f"| {k} | " + " | ".join(str(g[c]) for c in cols) + f" | {g['ready minutes'] // g['ready'] if g['ready'] else '-'} |")
print("\nDeaths by cause:"); [print(f"- {n} {c}") for c, n in causes.most_common(25)]
bad = [f for f in glob.glob(root + "/**/*.txt", recursive=True) if re.search(r"FAIL|nhandled", open(f, errors="replace").read())]
print(f"\nTests that crashed: {len(bad)}"); [print("- " + os.path.basename(f)) for f in bad[:20]]
arena = [l for f in sorted(glob.glob(root + "/**/*.txt", recursive=True)) for l in [(os.path.basename(f)[:-4], x[x.index("ARENA"):].strip()) for x in open(f, errors="replace") if "RESULT ARENA" in x]]
if arena: print("\nArena:"); [print(f"- {n}: {l}") for n, l in arena]

# Include each Wall attempt, including any pre-summon failure.
for path in sorted(glob.glob(root + "/**/*.txt", recursive=True)):
    with open(path,errors="replace") as stream:
        for line in stream:
            if line.startswith(("RESULT HUNT ", "RESULT WALL ", "RESULT HARDMODE ", "RESULT MOLTEN ", "RESULT MOLTEN_FIXTURE ", "RESULT MOLTEN_GATE ", "RESULT WALL_HANDOFF ", "RESULT POSTWALL ", "RESULT POSTWALL_MISS ", "RESULT POSTWALL_BAG ", "FAIL ", "ERR ")):
                print("    " + os.path.basename(path) + " " + line.rstrip())
