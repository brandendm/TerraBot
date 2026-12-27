# Molten Pickaxe paired replay, 0.13.0.2

Baseline: [GitHub run 52067211046](https://github.com/brandendm/TerraBot/actions/runs/52067211046), commit a839fe2b632f263983b823075c51deda1ae488f5, results commit 7c1fa00. Raw source archive is pinned byte-for-byte at `test/postwall-fixtures.tar.xz` (Git blob 6e2889a5655c60c3c94277533ca541b855180de4). It contains the original logs and all seven checkpoints taken at the actual Hammer -> Molten boundary, before any Molten action. No generated inventory or forced Hardmode. The run script selectively extracts only world and player snapshots. `live-baseline-runs.csv` and `live-baseline-metrics.json` describe all 20 scheduled jobs; `live_report.py` reproduces them from the raw archive and `live-baseline-jobs.txt` (extract the archive first).

| Baseline milestone | Count |
|---|---:|
| Fresh attempts | 20 |
| Wall wins | 15 |
| Entered Molten with Pwnhammer and real Hardmode | 7 |
| Both vendors present at entry | 7 |
| Stocked with 30 dynamite purchased each | 7 |
| Obtained any obsidian | 2 |
| Obsidian gate passed | 1 |
| Any hellstone, completed pickaxe | 0 |
| Molten-stage deaths / respawns | 50 / 50 |

Comparison: `candidate` is 0.13.0.2, `molten-control` copies the actual preceding Hardmode.cs into the disposable build (one compatibility property for the harness); same harness, NPCs, inventory, enemies and RNG seed per matched pair. Seven save files x three repeats x two variants = 42 stage-only attempts, 40 game minutes each. The eight additional fresh-world runs check Wall-to-Molten handoff on previous Wall wins that missed the Pwnhammer; full games need not reproduce the old outcomes exactly. No item gifts, enemy spawning, NPC spawning, edits to later progression, or intentional changes to the Wall fight. Deaths remain in the denominator. Stop the game on obtaining the Molten Pickaxe, not an altar. Do not promote the candidate on compile or on the convenience of fixture-only results. Compare paired win counts, gates, resources, deaths and timings; check successful full-game runs before proposing a merge.
