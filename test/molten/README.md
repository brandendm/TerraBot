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

## 0.13.0.3 results and 0.13.0.4 isolated Hellstone diagnostic

[Run 52071969121](https://github.com/brandendm/TerraBot/actions/runs/52071969121), commit fe8ce91ca1b0f21059b00df2256a16970a939d56. Full immutable archive `test/postwall-fixtures-v3.tar.xz`, Git blob 89f29fc5762a75392cd1d8d0bd37194bcebfb0ca. See v3-runs.csv and v3-metrics.json.

| Cohort | Runs | Obsidian gate | Molten-stage deaths | Hellstone / wins |
|---|---:|---:|---:|---:|
| Original matched replay worlds | 21 | 7 | 244 | 0 / 0 |
| New earned post-Wall saves | 6 | 0 | 75 | 0 / 0 |
| Fresh full games | 12 (4 entered Molten) | 2 | 23 | 0 / 0 |

Nine Wall victories had no deaths within ten seconds of the logged handoff. The old natural-launch preconditions prevented any hellstone dynamite throw in this batch, despite the bot observing dry ore. The old water-bucket reaction logs likewise show no newly created obsidian; the earned gates came from real existing obsidian, not bucket manipulation. Neither candidate meets the success bar.

The new `molten-hell-real` replay restores only the already-earned gate checkpoints from the archive. The recorded phase is Hellstone, and the completed historical shopping bookkeeping is restored; the actual inventory, world, NPCs and money are unchanged. This deliberately isolates the later bottleneck; it does **not** establish that the whole route works. Five independent worlds (5701, 5705, 5711, 5742, 5747) each have three paired RNG seeds, with exact preceding code in ControlV3.cs.txt vs the new candidate. Four additional snapshots from three of those same worlds assess alternate entry positions, not independent holdouts. Six real post-Wall runs retain the upstream integration gate. Primary outcomes: actual hellstone acquisition and pickaxe, deaths, dry/unsafe drops, real thrown sticks, blast outcome, and plan rejection counts. Win counts include deaths and all scheduled attempts; no gifts, forced Hardmode, NPC spawning, or world edits.

### 0.13.0.4 diagnostic result and corrected comparison

[Run 52074074880](https://github.com/brandendm/TerraBot/actions/runs/52074074880), tested commit 6d23c4cdbf236529e1ec3c802d5b9871a0b08f20. Both mods compiled; all 40 jobs completed. **The control selection was invalid:** a missing delimiter put the variant token into TB_DEMONS. This stage-only path returns before the optional demon-spawn section, but the labelled controls actually loaded the candidate. Do not treat them as baseline runs. The final collect step could not push to results-chatgpt (HTTP 403); the complete 80 text files from the ten official artifacts are pinned in `v4-diagnostic-logs.tar.xz` (Git blob 9753deee76836d40000b0f967960bfebbb6c79d6). The exact initial list and generated results are v4-diagnostic-jobs.txt, v4-diagnostic-runs.csv, v4-diagnostic-metrics.json. Run v4_report.py against the extracted archive and job list to reproduce them.

| Actual cohort | Attempts | Runs with ore | Ore obtained | Deaths | Pickaxes |
|---|---:|---:|---:|---:|---:|
| Correctly labelled candidate | 15 | 2 | 9 | 243 | 0 |
| Mislabelled candidate (not controls) | 15 | 2 | 18 | 196 | 0 |
| Alternate earned snapshot candidate | 4 | 0 | 0 | 58 | 0 |
| Full Molten-stage candidate | 6 | 0 | 0 | 64 | 0 |
| Total | 40 | 4 | 27 | 561 | 0 |

The first real ore acquisition is a narrow positive result, not a reliable pickaxe or proof of safety. Five distinct earned snapshots were attempted; ore was recovered on two independent worlds (5701 and 5747). The new controller actually performed bore-and-blast actions rather than just scouting. Some ore was initially beside lava; ordinary collection only targets drops whose neighbourhood is dry when assessed, but these logs do not independently prove every pickup was dry. The real obstacle remains high deaths, failed return/descent, and the many rejected bores or unanchored roofs. Corrected benchmark: fifteen old-controller replays on the same snapshots/RNG as the correctly labelled original candidate runs; five repeat candidate runs (rep 3) confirm selection provenance. Every job now includes `RESULT TEST_VARIANT` with its actual tmod SHA-256. The corrected comparison is pending; neither branch nor stage is ready for use.
