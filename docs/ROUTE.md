# From the Wall to Moon Lord (plan, 30 December 2026)

For Terraria 1.4.4.9, classic, random world, ranger, no glitches. Recipes, health and drops were read from the game's own code (`facts` and `blast` in test/Harness.cs). The order comes from runners' guides (sources at the end). Nothing after step 0 is built yet unless it says so.

## What decides the route

- **In 1.4.4.9 dynamite does not break hardmode ore.** Cobalt to chlorophyte, tried in the game: 56 of 56 tiles still there. (The 45:27 record does it, but on 1.4.5.8.)
- **Dynamite does break hellstone once the Wall is dead** (56 to 0, every piece dropped), not before. The bot stands in hell with a dozen sticks left over. So: hellstone and obsidian, bars at a Hellforge from a ruined house, Molten Pickaxe (20 bars = 60 hellstone + 20 obsidian, pick 100), and with that cobalt or palladium. No evil boss needed.
- **Dynamite kills the Destroyer.** 80,000 life shared by all segments, and one stick hits every segment in reach. All guides do it from a box in the sky: a chest layer below, sticks on top of it.
- Every mechanical boss gives 15 to 30 Hallowed Bars. 12 are a Hallowed Repeater (50 damage), so the Destroyer comes first.
- Skeletron has to be dead for the cultists to appear (with Golem). With hardmode gear he is small: 4,400 life.

## Steps, each with a save point behind it

| # | Step | Needs | Notes |
|---|---|---|---|
| 0 | Pwnhammer from the Wall's box | Wall dead | Built (`Spoils`), 4 of 6 |
| 1 | Molten Pickaxe, Molten Armor (25 defense), Molten Fury | 240 hellstone, 80 obsidian, Hellforge, anvil | Still in hell, with dynamite. The pickaxe alone is a quarter of that. Without the armor nobody survives the caves: 0 of 20. Roughly built (`Molten`, off): 3 of 10 in 10 minutes, with obsidian and a bed as gifts. Missing: obsidian by water buckets (7), a bed near the bridge |
| 1b | Home | | By Recall Potion or mirror, else by dying: half the coins, no walk |
| 2 | Break 3 or more altars (**roughly built**, `Hardrock`) | Pwnhammer | Each one brings ore, in turns: cobalt/palladium, mythril/orichalcum, adamantite/titanium. Wraiths come |
| 3 | Cobalt or Palladium Pickaxe (**roughly built**: 5 of 6) | 45 or 54 ore | Pick 110 or 130, needed for mythril or orichalcum. Repeater from 30 or 36 more ore |
| 4 | Mythril or Orichalcum Anvil (**roughly built**: 6 of 6 in 10 to 29 minutes, real biomes) | 40 or 48 ore | |
| 5 | (half built: souls in hardmode with `Harvest`, too slow; chunks before the Wall with `Butcher`, 8 of 9) Souls of Night, chunks or vertebrae, 5 iron or lead bars | caves under the corruption or crimson | 6 + 6 + 5 for a Mechanical Worm. 9 of each soul in all; Lens x3, Bone x30 for the other two |
| 6 | The Destroyer, by night | Worm, about 85 dynamite, 3 chests, 105 blocks | **Roughly built** (`Bombard`): 7 of 10 from a made-up start, box included |
| 7 | Hallowed Repeater, ichor or holy arrows | 12 bars, Ichor x1 per 150 arrows | |
| 8 | Skeletron, Skeletron Prime, the Twins | Old Man; Skull; Eye | Same or next night. Prime 28,000, the Twins 20,000 and 23,000 |
| 9 | Pickaxe Axe | 18 bars and one soul of each kind | Not needed for the temple; the bulb may need it, to be checked |
| 10 | Plantera | a bulb in the underground jungle | 30,000 life. A long vertical shaft to circle in. Drops the Temple Key |
| 11 | Golem | Temple Key, a power cell from a temple chest | Head 25,000, body 15,000 |
| 12 | Lunatic Cultist | Golem and Skeletron dead | 32,000 life, at the dungeon entrance. Don't hit the copies |
| 13 | Four pillars | | 100 kills each, then 20,000 life. Vortex first: Phantasm (18 fragments) |
| 14 | Moon Lord | | Two hands 25,000, head 45,000, core 50,000 |

## How it gets built

1. A save point after every step, from real games as far as the bot gets.
2. For steps it can't reach yet: a made-up start with the gear a run would have by then (`gear up to here`), so that all bosses can be worked on at once.
3. First a rough version of everything. Then the slowest and deadliest pieces, by the gym, and evolution for the numbers in the fights.
4. What counts in the end are whole games without any help.

## Notes for the next bosses (from TerraBlind and AutoTerraMod, see METHODS "Other bots")

- Before each: is it ready? Seconds to kill it against seconds it stays alive, from the bow, arrows, defense, life and potions it has.
- The Twins: Spazmatism first, 40 tiles off, change direction the moment a charge starts.
- Prime: away from the head.
- Plantera: circle at 40 tiles to half life, then only distance.

## Sources

- Steam, "Speedrun Guide" (random seed, classic): https://steamcommunity.com/sharedfiles/filedetails/?id=2972129857
- speedrun.com, seeded Moon Lord route for 1.3.5.3: https://www.speedrun.com/terraria/guides/nk70y
- Avid Achievers, all bosses: https://avidachievers.com/speedruns/terraria-speedrun-guide/
- Terraria Wiki, The Destroyer: https://terraria.wiki.gg/wiki/The_Destroyer
- The record run, 45:27 on 1.4.5.8, watched on 29 December (see METHODS): https://www.youtube.com/watch?v=bb0EeXFcPos
