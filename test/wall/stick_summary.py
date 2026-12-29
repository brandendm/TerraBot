"""Summarize the test-only WallStickMeter events within each first fight."""
import csv
import pathlib
import re
import statistics
import sys

rows = []
for f in sorted(pathlib.Path(sys.argv[1]).rglob("*.log")):
    if not re.fullmatch(r"\d+-bridge-\d+\.log", f.name):
        continue
    active = {}
    sticks = []
    woke = False
    for line in f.read_text(errors="replace").splitlines():
        if "the Wall of Flesh woke up" in line:
            if woke:
                break
            woke = True
        if not woke:
            continue
        if "Wall of Flesh defeated" in line or "Wall of Flesh not beaten" in line:
            break
        m = re.search(r"stick spawn (\d+) pos (-?\d+),(-?\d+) vel ([\d.-]+),([\d.-]+)", line)
        if m:
            ident = int(m[1])
            state = dict(x=int(m[2]), y=int(m[3]), vx=float(m[4]), vy=float(m[5]), damage=0)
            active[ident] = state
            sticks.append(state)
        m = re.search(r"stick hit (\d+) .+ (\d+)$", line)
        if m and int(m[1]) in active:
            active[int(m[1])]["damage"] += int(m[2])
        m = re.search(r"stick blast (\d+) pos (-?\d+),(-?\d+) p -?\d+,-?\d+ wall (-?\d+),(-?\d+) hp (-?\d+)", line)
        if m and int(m[1]) in active:
            state = active.pop(int(m[1]))
            state["blast"] = True
            state["dx"] = abs(int(m[2]) - state["x"])
            state["dy"] = int(m[3]) - state["y"]
            if int(m[6]) > 0:
                state["x_error"] = abs(int(m[2]) - int(m[4]))
    blasts = [q for q in sticks if q.get("blast")]
    err = [q["x_error"] for q in blasts if "x_error" in q]
    rows.append({
        "group": f.parent.name, "seed": f.name.split("-")[0], "rep": int(f.stem.rsplit("-", 1)[1]),
        "spawned": len(sticks), "observed_blasts": len(blasts),
        "blasts_without_boss_hit": sum(q["damage"] == 0 for q in blasts),
        "blasts_below_launch_350px": sum(q["dy"] > 350 for q in blasts),
        "boss_damage_events_total": sum(q["damage"] for q in sticks),
        "median_horizontal_error_px": round(statistics.median(err), 1) if err else "",
    })
if not rows:
    sys.exit("no first-fight logs")
with open(sys.argv[2], "w", newline="") as out:
    writer = csv.DictWriter(out, fieldnames=rows[0].keys())
    writer.writeheader()
    writer.writerows(rows)
