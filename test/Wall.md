# Wall of Flesh checkpoint benchmark

## Recommendation

Use **32 Dynamite** with the existing Demon Bow and the checkpoint's own arrows. Run **/wallfight dynamite** (also the default) from the outside end of a completed bridge. Other settings are grenade, bomb and bee. There is no automatic shopping, housing, NPC spawning or inventory grant in the mod. Budget 6 gold 40 silver at the Demolitionist's base price. Verify the Guide is alive and supply one doll. The bot walks inward until it sees a usable lava opening, picks a chute behind itself, and drops the doll. The job is single player only.

The final default won **31/48** in [Wall-audit.csv](Wall-audit.csv), filter mode wall-dynamite-680. Wins by checkpoint were 303 8/12, 310 5/12, 612 11/12, 613 7/12. Mean kill time 26.9 seconds, average 837 boss HP left including wins or 2,364 on losses. Maximum progress 442 tiles. The Hungry caused 11 of the 17 deaths. Rerun on independent bridges before merging.

The final change suppresses jumps onto roofs, holds throws during rapid vertical movement, and waits for the Wall to come within 755 pixels in the first phase. The target gaps are 680, 750 and 925 px at >84%, >68% and remaining health respectively. WallControls aims the bow when a throw cannot be lined up. Timed explosives tear up the bridge **behind** the runner. Do not count on reusing it for a second attempt.

Audit of the final four variants found zero self-hits and zero missing solid deck tiles underfoot or ahead during 191 fights. The rig snapshots solid deck tiles at first boss detection, then checks for losses each tick through the end of combat. This does not cover the deliberate opening while summoning, later explosions after the trial ends, or other terrain. One additional 640-pixel start died to a Demon before summoning. No guarantee on unseen worlds.

|Setting|Fights|Wins|Deaths|Mean HP left|Best HP left|Mean tiles|Mean spent|Self-hit runs|Causes|
|---|---:|---:|---:|---:|---:|---:|---:|---:|---|
|wall-dynamite-680|48|31|17|837|0|324|24|0|The Hungry 11, Eye Laser 3, Demon 1, Demon Sickle 1, Hellbat 1|
|wall-dynamite-700-45|48|28|20|1240|0|329|24|0|The Hungry 8, Hellbat 3, Demon Sickle 3, Eye Laser 3, Leech 2, Demon 1|
|wall-dynamite-640|47|21|26|1168|0|328|24|0|The Hungry 14, Eye Laser 6, Demon Sickle 4, Hellbat 2|
|wall-dynamite-760|48|14|34|1271|0|362|25|0|The Hungry 17, Eye Laser 13, Hellbat 2, Leech 1, Demon 1|

## Equal comparison

All 160 actual fights are in [Wall-comparison.csv](Wall-comparison.csv). Four worlds, ten fights per weapon on each. [Main run](https://github.com/brandendm/TerraBot/actions/runs/51811350672) had one empty job (dgrenade-440r7). [Replacement](https://github.com/brandendm/TerraBot/actions/runs/51811730242) used the same combat code for four missing fights. None of the zero-summon trials count.

|Setting|Fights|Wins|Deaths|Mean HP left|Best HP left|Mean tiles|Mean spent|Self-hit runs|Causes|
|---|---:|---:|---:|---:|---:|---:|---:|---:|---|
|wall-bee-440|40|30|10|1577|0|481|113|0|other 255 5, The Hungry 2, Wall of Flesh 2, Eye Laser 1|
|wall-dynamite-440|40|0|40|5743|2542|343|7|0|The Hungry 34, Eye Laser 2, Hellbat 2, Demon Sickle 1, Demon 1|
|wall-bomb-440|40|0|40|7154|5138|332|10|0|The Hungry 31, Hellbat 4, Leech 1, Eye Laser 1, Demon 1, Demon Sickle 1, other 255 1|
|wall-grenade-440|40|0|40|7559|3855|332|15|3|The Hungry 27, Eye Laser 4, other 255 2, Wall of Flesh 2, Demon Sickle 2, Leech 1, lava 1, Hellbat 1|

HP includes zero for wins. Unknown damage codes remain as logged. Tiles count maximum distance from the original outer end of the bridge, including the approach to the lava opening. Values above 900 include travel past the bridge. Self-hit runs count player-attributed damage. A rearward aim cannot guarantee immunity from a close interception or knockback. The baseline lacked the later deck audit.

## Inventory and procedure

All four checkpoints had a living Guide and 200 maximum life with 12 defense. Restore the world, time, inventory and current life for each attempt. Add only the selected stack and one missing doll. Use a real item drop. No spawned NPCs. Natural enemy spawns. Tests use the repository's headless GitHub harness. Runs repeat the same four terrain layouts.

|Seed|Starting life|Arrows|Doll supplied|Bombs already present|
|---|---:|---:|---|---:|
|303|168|90|yes|5|
|310|200|184|no|3|
|612|184|95|yes|5|
|613|200|134|yes|1|

Added 160 Grenades, 32 Dynamite, 80 Bombs or 180 Beenades. Existing bombs stayed in inventory. The most bombs spent in any comparison run was 68. No added arrows, healing, armor or accessories. Only the selected throwable is used by WallControls. The Demon Bow covers unsafe or unavailable throws.

In each CSV, stock and arrows show starting/remaining quantities. Seconds run from first Wall detection to the end of the trial. A negative spawn or HP value means no Wall detected. Mode names encode weapon, initial gap in pixels and, where present, throw elevation in pixels per 100 horizontal. The baseline used 440 px and 70 px downward for timed explosives. Each row is identified by job, checkpoint and within-job repetition.

## Launch troubleshooting

[Wall-launch.csv](Wall-launch.csv) includes 160 failed starts on 310 (doll missed lava) and 401 (no Guide). The rig's console tail repeated lines containing "errors". Only the original five repetitions per job and world were counted. [Wall-diagnostics.csv](Wall-diagnostics.csv) includes the ten follow-ups and sixteen flight tests. 401 also lacked a Guide on standalone load and was dropped. On 310, aligning the opening over clear lava fixed the launch. Those pilots used earlier safety logic and include self-damage.

## Tuning without another boss

The Demon Bow fills gaps. The original grenade safety check often left the bot using its bow in close combat. Bombs and dynamite initially required ground contact and forward speed, so most dynamite was still in inventory at death. The comparison passes gave priority to the no-extra-boss weapon with the lowest average remaining HP when wins tied.

[Wall-sweeps.csv](Wall-sweeps.csv) includes the 64 gap pilots and all 144 angle trials, with two pre-fight deaths in the angle trials. A gap of 600 instead of 440 cut mean remaining HP from 5,743 to 4,294 (16 pilots). Then allowing more backward throws with active escape from live fuses produced 24 wins in 142 fights. The strongest small sample won 5 of 12 with a 680 px starting gap and downward throw. The -45 and -95 suffixes in these filenames denote positive rises of 45 and 95, while no elevation suffix denotes 70 downward.

[Wall-spacing.csv](Wall-spacing.csv) covers the next 192 starts, one of which ended before summon. Waiting until the Wall was within 790 px and widening the gap before the second Hungry reach increase produced the following results. At 720 pixels, eight runs on 310 died to their own dynamite. The 680 setting had zero self-hits.

|Setting|Fights|Wins|Deaths|Mean HP left|Best HP left|Mean tiles|Mean spent|Self-hit runs|Causes|
|---|---:|---:|---:|---:|---:|---:|---:|---:|---|
|wall-dynamite-760|47|22|26|1913|0|327|24|1|The Hungry 17, Hellbat 2, Dynamite 1, Eye Laser 1, Wall of Flesh 1, Bone Serpent 1, lava 1, Demon Sickle 1|
|wall-dynamite-680|48|20|28|2159|0|325|23|0|The Hungry 16, Hellbat 3, lava 2, other 255 2, Leech 1, Wall of Flesh 1, Demon Sickle 1, Fire Imp 1, Demon 1|
|wall-dynamite-720|48|17|31|2643|0|311|21|8|The Hungry 14, Dynamite 8, Wall of Flesh 2, Eye Laser 2, Hellbat 2, lava 1, Leech 1, poison or burning 1|
|wall-dynamite-680-45|48|9|39|1812|0|370|25|0|The Hungry 26, Hellbat 5, Eye Laser 4, other 255 3, Leech 1|

The table counts deaths across starts, including pre-summon deaths. Causes, HP and tile averages are combat only. All tables use rounded arithmetic means, including wins. Settings were tuned on these same four worlds, so these are repeatability measurements, not success rates on unseen terrain.

GitHub Actions logs are published on a rolling results branch. The CSVs retain the results as each batch finishes. Source and job lists are in the commit for each run.

|Phase|Run|
|---|---|
|Initial launch|[51810461288](https://github.com/brandendm/TerraBot/actions/runs/51810461288)|
|Guide checks|[51810795800](https://github.com/brandendm/TerraBot/actions/runs/51810795800)|
|Throw tracing|[51811064715](https://github.com/brandendm/TerraBot/actions/runs/51811064715)|
|Comparison|[51811350672](https://github.com/brandendm/TerraBot/actions/runs/51811350672)|
|Replacement and gap pilots|[51811730242](https://github.com/brandendm/TerraBot/actions/runs/51811730242)|
|Angles|[51811957439](https://github.com/brandendm/TerraBot/actions/runs/51811957439)|
|Spacing|[51812296356](https://github.com/brandendm/TerraBot/actions/runs/51812296356)|
|Deck audit|[51812649445](https://github.com/brandendm/TerraBot/actions/runs/51812649445)|

## Original planning notes (superseded by the tests above)

### Classic Wall, before the first fight

Recommend testing 180 Beenades, no other additions. Need 44.45 effective boss damage per throw. A 900-tile deck needs about 69 DPS or better, excluding startup. The Hungry can absorb hits, but bees can pursue moving targets and leave the road intact. This is a Queen Bee route dependency, currently missing from the bot. If buying supplies without an extra boss is mandatory, grenades are the affordable alternative but require near-perfect contact.

One nominal eye hit per use except for the explicitly hypothetical swarm. Ignore crits, misses, animation gaps, travel, fuses, damage variation and multiple-part hits. Seconds are sustained firing time at 60 Hz. Tiles are rounded up using the five Classic speed bands from NOTES (2.0725 px/tick weighted by health). Actual fights can take much longer. Mouth defense subtracts 6 per hit.

|Weapon|Damage assumption|Uses|Seconds|Tiles|Risk and obtainable supply at base prices|
|---|---:|---:|---:|---:|---|
|Dynamite|250|32|21.3|166|Potentially lethal self-blast, long fuse, destroys deck. 6g40s from Demolitionist.|
|Sticky Dynamite|250|32|21.3|166|Same risk and cost plus 32 gel from slimes. Sticks to terrain, not a moving target.|
|Bomb|100|80|33.3|260|Heavy self-hit, fuse and craters. 2g40s at 3s each.|
|Grenade|60|134|100.5|782|Own splash measured at 53 in previous tests. Preserves deck. 1g50c at 75c each. 180 cost 1g35s.|
|Beenade|4 effective 12-damage eye hits|167|41.8|325|No self-blast or craters. At two effective hits need 334, 83.5 s, 649 tiles. At six need 112, 28 s, 218 tiles. Swarm hits depend on immunity and interception.|
|Demon Bow + Flaming|21|381|158.8|1234|No self-hit. Eye ore bow, buy Wooden Arrows and use 1 torch per 10. At 85% need 449 and 1454 tiles. Arriving with 75 to 300 is short.|

Demolitionist needs housing, Merchant and a qualifying explosive. Find one in pots or chests, sell loot for coins. Shop prices vary. Both snapshots carry enough coins for the grenade minimum, neither for 32 dynamite. No reliable bulk chest route. Queen Bee averages 15 direct Beenades (75% times 10–30) and 21 wax (16–26) per Classic kill. Craft one per wax and grenade at an anvil. Budget about five kills for 180 with 105 purchased grenades (78s75c), or twelve kills from drops alone. Use jungle hive larvae and craft Abeeminations for repeats. No duplication. These are expectations, not guarantees.

References: [drops](https://terraria.wiki.gg/wiki/List_of_drops), [Beenade](https://terraria.wiki.gg/wiki/Beenade), [Dynamite](https://terraria.wiki.gg/wiki/Dynamite), [Sticky](https://terraria.wiki.gg/wiki/Sticky_Dynamite), [Bomb](https://terraria.wiki.gg/wiki/Bomb), [Grenade](https://terraria.wiki.gg/wiki/Grenade), project NOTES and checkpoint inventories.
