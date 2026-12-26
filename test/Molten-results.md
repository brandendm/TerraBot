# Molten Pickaxe — paired 40-minute benchmark

**Do not merge the candidate. Target 12/20 not achieved.** The code is on `chatgpt`, based on main 0.10.8 (`ee0e8896374a786a5cb5f27af421747dd724bc34`). The baseline is [b7ff64c](https://github.com/brandendm/TerraBot/commit/b7ff64cfa67ecdc3b96d7edbc2a4b72b026cf8f4), [CI run 51984540258](https://github.com/brandendm/TerraBot/actions/runs/51984540258). The tested candidate is [c3f7a45](https://github.com/brandendm/TerraBot/commit/c3f7a45fd555b461f88ed657561e39e219472751), [CI run 51985613503](https://github.com/brandendm/TerraBot/actions/runs/51985613503). The protected movement/town/boss files match main unchanged. Earlier checkpoints and subsequent Hardmode stages are not modified.

## Method

Five repetitions on each of 303-, 310-, 612-, 613-bridge, matched by checkpoint and seed (`rep*7919+13`). Restore the recorded inventories and location (no extra items or NPCs); set Hardmode and enter the Molten job directly, since the saved bridges predate the Wall/Pwnhammer. Ordinary deaths and respawns continue. Stop as soon as the pick is actually in the inventory or after 144,000 update ticks (40 game minutes). All 40 reached the cap, with zero harness exceptions. Purchases are summed from paid shop transaction logs and explosive usage from local-player explosive projectile spawns. [Per-run CSV](Molten-runs.csv) retains the complete terminal metrics and parsed death causes. This is an isolated stage test, not a completed Wall fight or an altar test.

| Metric | Baseline | Candidate |
|---|---:|---:|
| Molten Pickaxe | 0/20 (0%) | 0/20 (0%) |
| Median minutes to successful pick | N/A | N/A |
| Median elapsed game minutes | 40 | 40 |
| Deaths | 482 | 818 |
| Mean deaths/run | 24.1 | 40.9 |
| Median deaths/run | 14.5 | 21.5 |
| Respawns | 480 | 817 |
| Explosives bought | 0 | 0 |
| Explosives used | 105 (5.25/run) | 0 |
| >=60 hellstone | 3/20 | 0/20 |
| Any obsidian | 0/20 | 0/20 |
| Harness errors | 0 | 0 |

| Checkpoint | Wins before/after | Avg deaths before | Avg deaths after | Explosives used before/after |
|---|---:|---:|---:|---:|
| 303-bridge | 0/5 / 0/5 | 9.6 | 15.0 | 37 / 0 |
| 310-bridge | 0/5 / 0/5 | 49.6 | 92.4 | 24 / 0 |
| 612-bridge | 0/5 / 0/5 | 10.8 | 37.2 | 37 / 0 |
| 613-bridge | 0/5 / 0/5 | 26.4 | 19.0 | 7 / 0 |

## Failure analysis

- **Missing vendors:** All four saved worlds initially contain only the Guide and Old Man. Every revised run reached the town-search phase (median 3.39 game minutes, range 1.08–10.87), but none found a Merchant to trade with; none recorded a sale or purchased dynamite. All 20 remained blocked on shopping or healing. Original purses were 1.8190g, 1.1903g, 0.8116g and 2.0216g respectively, before any legitimate sales. The saves do not represent a working post-Wall town plus Wall loot.
- **Obsidian:** Every run in both cohorts ended with none. The old route used 105 explosives and three runs acquired 60+ hellstone, but could not progress to the bars. The new gate deliberately prevented departure without supplies; obsidian collection, dynamite tunnelling and forging were **not exercised** in the revised 20.
- **Hardmode deaths:** 18/20 candidate runs died at least ten times; 310 alone accounted for 462 of 818 deaths. The game's death labels most frequently recorded Rain (435), Possessed Armor (136) and Werewolf (74); Rain is the raw engine label, not an inferred exact damage mechanism. Deaths rose by 69.7% overall. No death was suppressed or ended a trial early.

## Next dependency (not edited)

Use fresh, legitimately earned finished-bridge/post-Wall checkpoints from 0.10.8 with the Merchant and Demolitionist settled, real post-Wall loot, and enough actual saleable items to afford potions and at least 30 dynamite. If these NPCs are not available during a real playthrough, the pre-Wall Village/market readiness gate needs to ensure both are actually reachable and protected before descent. Do not inject supplies, fake a town, or bypass the buying gate. The candidate's mining safety implementation is unvalidated until this prerequisite is satisfied, so this branch must remain experimental.
