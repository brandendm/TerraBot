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

## Independent confirmation (scheduled)

- GitHub: 48 V2 and 48 frozen V9, identical fixture repetitions 33–48 on 303/612/613, alternating versions across two shards.
- Local holdout: 48 V2 and 48 frozen V9 on 402/611/614, identical reps 57–72. New 600-tile bridges were built using V2 from the existing corresponding hell checkpoints, using `from 35 SEED-hell hell snap` with no TB_DEMONS during construction. 402 and 611 are new to Wall fight tests; 614 was regenerated on 0.9.9 (the seed was previously held out, never used for tuning). Hash manifest: holdout.sha256.
- Fixture preflight: 203's snapshot saved the player on the surface, and 201's inventory was full so the fixture's 32 dynamite did not enter the bag. These are not suitable for a dynamite combat-only benchmark. All preflight attempts are reported separately; the valid replacements were selected by fixture suitability, not candidate wins, before V9 validation.
