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

## 0.13.0.2 conclusion and 0.13.0.3 follow-up

Full official result [run 52069621543](https://github.com/brandendm/TerraBot/actions/runs/52069621543), tested commit a423bbe263b2908e74a7bd020eaa2fd639e702d7, results commit c2e6aa9ae6cb794539bc17677caff2009e7a7a06. The archive `test/postwall-fixtures-v2.tar.xz` (Git blob 32fc07ca96714fc1877bbb91dce03a37a5b79f85) pins both true post-Wall checkpoints from the eight handoff probes, along with the previous run logs. The replay script extracts only these earned saves. `v2_report.py` produces the recorded v2 CSV and metrics; pass extracted logs, v2-jobs.txt and output directory.

- 0.13.0.1 vs 0.13.0.2, 21 matched attempts each: 0 vs 0 pickaxes, 5 vs 3 obsidian gates, 225 vs 155 deaths, no hellstone. Same original seven world/player snapshots.
- Eight fresh retests: six Wall wins, two Molten entries; five of six observed wins followed by death to residual dynamite within ten seconds. Pwnhammer memory worked but the bot frequently turned back into its own live blast.
- 0.13.0.3 is a new experimental candidate, not a proven improvement. Twenty-one matched 40-minute replays on the original seven saves use the same three RNG seeds; six extra replays use the two new true saves not used to tune the previous version. Eight full fresh handoff repeats and four new seeds (5751–5754). Logs capture first-10-second handoff deaths, actual reaction tile counts, dry hellstone and launch failures, and an independent checkpoint at the actual obsidian gate. No gifts, no NPC spawning, no tile edits, no later stage tested.
