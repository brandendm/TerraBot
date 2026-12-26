# WallFight round 2 — 0.9.9

Base: main 2298e96 (already contains V2). ControlV2.txt is the exact WallFight.cs from that commit. All candidates use that same rest of Core and identical test-only instrumented harness. Only WallFight.cs changes in Core. No added items, buffs, stats, spawns or enemy changes in the controller. The existing wake fixture still supplies the same 32 dynamite to both variants.

## Full local development runs

All versions below ran on snapshots 303, 612, 613, repetitions 17–32, with TML v2026.10.3.1. Each CSV contains all 48 first-fight results. These are development runs used to select a candidate, not blind confirmation.

| Controller | 303 | 612 | 613 | Total |
|---|---:|---:|---:|---:|
| V2 (0.9.9 control) | 16/16 | 9/16 | 12/16 | 37/48 |
| V5: closer middle gap + variable loft | 11/16 | 4/16 | 10/16 | 25/48 |
| V6: short ground pulses, visible laser risk, flying NPC turn approximation, fallback bow | 14/16 | 11/16 | 13/16 | 38/48 |
| V7: aim-only, wide gap, visible terrain approximation | 12/16 | 10/16 | 14/16 | 36/48 |
| V8: V6 + air correction & shallow-air throws, midphase loft | 13/16 | 11/16 | 13/16 | 37/48 |
| V9: V6 + close-Hungry ground-pulse preference | 13/16 | 13/16 | 15/16 | 41/48 |

V5 rejected: more boss damage per stick on 612, much more Hungry damage. V7 and V8 rejected: worse overall than V6. V9 retains the V2 gap and throw approach; it gives additional cost to a jump near a visible Hungry, and can choose a brief forward ground pulse when contact is otherwise predicted. The V9 projectile predictor considers only nearby on-screen shots/NPCs and legal input/terrain paths. On 612 the total Eye Laser damage was 1,702 (V2), 1,358 (V6) and 1,269 (V9); the Hungry damage was 259, 753 and 477 respectively. V9 was frozen after the complete batch, before the new repetitions and holdout.

The test-only WallStickMeter observes spawn, hit and blast events. `../stick_summary.py LOGS OUTPUT.csv` summarizes each first fight, including sticks with observed blasts that did not hit the boss, and sticks whose blast fell over 350 pixels below launch. These are observed explosions only; sticks still live when a fight ends, or whose kill hook happens after fight completion, are not counted as misses. The `sticks-v*.csv` files accompany the first-fight CSVs. `v*.patch` reproduces each candidate relative to the exact V2 control.

## Independent confirmation protocol

- GitHub: 48 V2 and 48 frozen V9, identical fixture repetitions 33–48 on 303/612/613, alternating versions across two shards.
- Additional local matched hard-bridge check: 48 V2 and 48 frozen V9, reps 73–88, scheduled before GitHub results were available.
- Local holdout: 48 V2 and 48 frozen V9 on 402/611/614, identical reps 57–72. New 600-tile bridges were built using V2 from the existing corresponding hell checkpoints, using `from 35 SEED-hell hell snap` with no TB_DEMONS during construction. 402 and 611 are new to Wall fight tests; 614 was regenerated on 0.9.9 (the seed was previously held out, never used for tuning). Hash manifest: holdout.sha256.
- Fixture preflight: 203's snapshot saved the player on the surface, and 201's inventory was full so the fixture's 32 dynamite did not enter the bag. These are not suitable for a dynamite combat-only benchmark. All preflight attempts are reported separately; the valid replacements were selected by fixture suitability, not candidate wins, before V9 validation.

## Holdout result — frozen controller

All 96 scheduled starts had exactly 32 dynamite, and all first fights terminated. No tuning was done against these bridges.

| Bridge | V2 | V9 |
|---|---:|---:|
| 402 | 14/16 | 15/16 |
| 611 | 16/16 | 15/16 |
| 614 | 16/16 | 14/16 |
| **Total** | **46/48** | **44/48** |

V9 exceeds the 38/48 absolute goal, but it did **not** improve the holdout win rate relative to V2 (two fewer wins). Total observed incoming damage fell from 3,341 to 1,819, and Eye Laser damage from 1,884 to 363. Mean wake-to-terminal time was 26.2s vs 26.0s. The V9 losses on 614 were dominated by Demon/Demon Sickle/Bone Serpent damage, not Eye Lasers. The 96 individual results and stick events are in holdout-paired.csv and holdout-sticks.csv.

Fixture audit, separate from the matched holdout: all 64 control preflight attempts are in fixture-audit.csv, including 201's 16 zero-dynamite losses, 203's 16 no-wake attempts, 402's 13/16 and 611's 15/16. The actual matched holdout included all runs in the predeclared new repetitions 57–72, with no excluded losses or retries.


## Matched GitHub result

[Run 51913728496](https://github.com/brandendm/TerraBot/actions/runs/51913728496), commit 4dd612a, finished successfully, zero test crashes. All 96 scheduled first fights were counted.

| Bridge | V2 | V9 |
|---|---:|---:|
| 303 | 16/16 | 15/16 |
| 612 | 6/16 | 14/16 |
| 613 | 14/16 | 14/16 |
| **Total** | **36/48** | **43/48** |

Both original thresholds pass on this independent matched batch (>=38 overall, >=10/16 on 612). On 612 the mean observed incoming damage per second was 4.39 vs 3.19; eight additional wins. Full results: github-paired.csv, github-sticks.csv.

### Combat diagnostics (GitHub)

Across all 48 fights the observed incoming damage was 6,592 (V2) vs 5,091 (V9); Eye Laser damage 4,064 vs 2,640. Hungry damage rose from 626 to 830, so contact damage remains a leak. In 612, observed blasts with no boss hit fell from 75/318 (23.6%) to 59/347 (17.0%); unobserved fuses are not included in those denominators. On the same bridge, the mean first sampled gaps at 75/50/25/10% HP were 739/898/913/901 pixels vs 748/893/909/868 pixels (only fights reaching each threshold contribute). V9's target spacing constants are unchanged; differences are actual movement, knockback and avoidance, not a new target schedule.

## Additional local confirmation (fresh repetitions)

Both versions ran the same 303/612/613 snapshots, reps 73–88. All 96 starts had 32 dynamite and all first-fight results were counted. This batch was scheduled before the GitHub result was known; V9 was unchanged.

| Bridge | V2 | V9 |
|---|---:|---:|
| 303 | 13/16 | 15/16 |
| 612 | 11/16 | 12/16 |
| 613 | 12/16 | 15/16 |
| **Total** | **36/48** | **42/48** |

Files: hard-paired.csv, hard-sticks.csv.

## Handoff

Across the three independent matched confirmation batches (GitHub, new bridges, extra local), stock won 118/144 (81.9%) and frozen V9 won 129/144 (89.6%). Including the development comparison, V2 won 155/192 (80.7%) and V9 won 170/192 (88.5%). On 612 across the three difficult-bridge batches (including development), V2 won 26/48 and V9 won 39/48. The absolute goal passed in each complete V9 batch, including >=10/16 on 612 whenever present. The held-out win rate regressed slightly despite substantially less damage; this is not a claim of universal superiority. The independent comparisons support V9 for the original hard-bridge leak. No further tuning on the holdouts or independent repetition sets. No push to main.
