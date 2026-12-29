# Wall first-fight benchmarks (0.9.7)

Control: exact [a21d51e](https://github.com/brandendm/TerraBot/commit/a21d51ee3a45701d2901b012fb6f20951e21fb12) WallFight.cs, frozen in Control.txt. The test build uses the same other Core files and same instrumented harness for both versions. No changes to production Core outside WallFight.cs. The existing wake fixture supplies its 32 dynamite to both variants; no new inventory/stat grants or enemy spawning were introduced in the controller. This is a combat test, not a fresh-world route test.

## Results

All scheduled first fights count, even deaths and incomplete fights. Only the first `the Wall of Flesh woke up` to the first terminal `defeated` or `not beaten` in each log is scored. The ordinary summary may count later wins, so use the CSVs below.

| Batch | 303 | 612 | 613 | Total |
|---|---:|---:|---:|---:|
| [Initial stock GitHub](https://github.com/brandendm/TerraBot/actions/runs/51907967570) | 9/16 | 4/16 | 10/16 | 23/48 |
| [V1 matched GitHub](https://github.com/brandendm/TerraBot/actions/runs/51908703421) stock | 14/16 | 6/16 | 9/16 | 29/48 |
| V1 matched GitHub candidate | 10/16 | 9/16 | 11/16 | 30/48 |
| Local stock | 12/16 | 1/16 | 12/16 | 25/48 |
| Local V1 | 11/16 | 5/16 | 14/16 | 30/48 |
| Local V2 | 15/16 | 10/16 | 13/16 | 38/48 |
| [V2 matched GitHub](https://github.com/brandendm/TerraBot/actions/runs/51909285442) stock | 10/16 | 5/16 | 12/16 | 27/48 |
| V2 matched GitHub candidate | 14/16 | 9/16 | 13/16 | 36/48 |

V1's widening at 53% improved stick use but exposed the player to the Hungry. V2 widens at 62%, retains a long gap, uses a modest upward throw only when the slow Wall is far away, and considers visible incoming projectiles and nearby hostile mobs. V2 met both goals locally but was two wins short overall and one short on 612 in the same-batch GitHub repeat; this is not a claim of a guaranteed 38/48.

## Blind V2 validation

The 614, 615, and 616 bridge checkpoints were built without the candidate, from the existing `*-hell` snapshots using `from 35 SEED-hell hell snap` on the 0.9.7 control (no TB_DEMONS during construction). Each saved bridge is 600 tiles. No tuning used these bridges. Both versions restore identical world/player snapshots and run repetitions 17–32. This local batch uses the same tModLoader version as CI; hash manifest: holdout.sha256.

| New bridge | Stock | V2 |
|---|---:|---:|
| 614 | 9/16 | 12/16 |
| 615 | 10/16 | 15/16 |
| 616 | 12/16 | 13/16 |
| Total | 31/48 | 40/48 |

## Further trials (not promoted)

V3 scaled all hostile projectile damage in the hop predictor, increased sight range, and allowed pre-visibility dodges. This addressed a concrete diagnostic: Eye Laser projectiles crossing the player's position at about 27 px/tick were often beneath the raw-damage risk threshold. The matched local V3 control won 26/48 (303 15, 612 2, 613 9); V3 won 34/48 (303 13, 612 10, 613 11). It reduced Eye Laser damage on 612 from 2,150 to 958, but Hungry damage increased from 176 to 936. V3 was not promoted. See local-v3-paired.csv and v3.patch.

V4 restricted the stronger risk multiplier and 600-pixel lookahead to visible Eye Lasers with no nearby enemy within 135 pixels. It preserved V2 behavior for other threats and did not add pre-visibility dodges. It won 36/48 locally (303 13, 612 10, 613 13). This was an unpaired follow-up using the same fixture repetitions as the local V2 candidate. It did not beat V2 overall, so it was not promoted. V2 remains the branch controller. See local-v4.csv and v4.patch.

## Individual-run files

- baseline-097.csv: initial 48 stock fights.
- paired-v1.csv: 96 matched GitHub first fights.
- local-stock.csv: 48 stock local fights.
- local-v1-smoke.csv: 2 initial V1 local smoke tests; local-v1.csv: 48 full V1 local tests.
- local-v2-612.csv and local-v2-303-613.csv together contain the 48 local V2 runs (no overlap).
- paired-v2.csv: 96 matched GitHub first fights.
- holdout-v2.csv: all 96 blind validation first fights.
- local-v2-laser-diagnostic.csv: four extra V2 logging-only trials, not in the performance tables.
- local-v3-paired.csv: all 96 matched local first fights for the rejected V3; v3.patch reproduces the test controller relative to V2.

- local-v4.csv: all 48 first fights for the rejected V4; v4.patch reproduces it relative to V2.

`first_fights.py LOG_DIRECTORY OUTPUT.csv` preserves every log outcome (win/loss/unfinished/no wake) and first fight damage by injury source, terminal stock, initial life, seconds from wake to terminal log, estimated damage per stick, and first sampled gap at/below each health threshold. Damage per stick includes arrow damage; it is only a proxy. A death's terminal life can already be the respawn value; losses can include the delay before the terminal log. A last boss HP sample can precede the actual death by a second or more.

Reproduce the paired runs with the seven fields in test/jobs.txt: name|checkpoint|command|timeout|settings|wake|control or candidate. `test/build.sh` builds a disposable second mod from Control.txt if a control job is present. Only the test runner sets TB_DEMONS. The GitHub jobs were kept to two test shards (eight multi jobs); the accidental full workflow triggered by the required fast-forward was automatically cancelled by the baseline push.
