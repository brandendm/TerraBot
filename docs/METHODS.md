# What worked and what didn't

An honest list of how this bot has been improved, with the numbers. "Games" are whole games from nothing on random small worlds, 150 minutes of game time at most. Two sets of 100 games of the *same* version easily differ by 4 wins and 4 minutes, so small differences below mean little.

Last updated December 28, 2026.

## The method that works: get in, look, drill, prove

1. **Get in the game.** `test/Cockpit.cs` puts Claude in the game itself. Time stands still between orders, so there is no rush and no screenshots. It has senses instead: what is in sight, where every monster is and where it is heading, what was born where, what the bot is thinking and why. It can take the controls, or let the bot play and watch.
2. **Look for waste in whole games.** `night/scout.py` ranks what costs the most minutes and games.
3. **Build a drill.** A rare moment, over and over. A Voodoo Demon turns up about every ten minutes in a real game. `test/Drill.cs` sends in about 230 in five minutes, born where they were born in real games.
4. **Prove it on whole games**, old against new, on the same worlds. A better drill score alone doesn't count.

The idea of having Claude play and understand the game from the inside, so the bot can learn from that, is Branden's.

### What it found

The hunt for the Guide Voodoo Doll cost more time than anything else. The effort had gone into making more demons appear. Watching from inside showed that the bot was wasting nearly half of those that did.

| Change | Measured on | Before | After | Verdict |
|---|---|---|---|---|
| Walk toward a demon as soon as there is one, over steps and out of ruins | drill | 51-56% caught | 78% caught | Works |
| The same | 144 real hunts | 44% caught, doll in 54 of 72 | 68% caught, doll in 71 of 72 | Works. The old version got 66 of 72 in another set, so part of the gap is luck |
| The same, by itself | 100 games each | 94 won, 69.9 min | 92 won, 70.0 min | No gain by itself |
| Also take a demon that turns up while the bridge is being built | drill | 47% caught | 71% caught | Works |
| Both together | 100 games each | 94 won, 69.9 min | 98 won, 66.2 min | Works. Other sets since then: 92 to 96 won |
| No platform "windows" in the bridge beforehand | 100 games each | 96 won, 67.3 min | 96 won, 65.5 min | Kept. Wall fights won: 96 of 100, against 96 of 112 |

Times are the median time to beat the Wall.

### Bugs found by reading the lost games

- With the doll in the bag, it dropped it into a film of lava too thin to burn it, or gave up after five tries. It now looks over the whole bridge first.
- It waited up to an hour for the Guide, because a hole in a wall had turned five rooms into one.
- It went to and fro between the two ends of hell and never arrived.
- About a third of deaths in hell were with no arrows left. It now keeps stone and wood for more.
- It paced on one spot for two hours. It now breaks out after eight minutes, with a Magic Mirror or dynamite.

- With no lava under the bridge it built the next one over a spot without lava too. It now looks first.
- It went up and down the same shaft in the caves, in nearly half of all games, for over an hour in the worst. Branden spotted it while watching. Fixed in 0.17.2.

These went in together, so there is no separate number for each.

## Other things that worked

| Method | Result |
|---|---|
| **Looking ahead**: play 36 plans 1.5 seconds into the future on an exact copy of Terraria's fight rules, and take the best | Wins 92 to 96% of practice fights. The neural network wins 86%, standing still 76% |
| **Leaving the caves sooner** (160 life and 7 defense) | About 5 minutes faster, fewer deaths |
| **Grenades at Bone Serpents** | Dead in about 3 seconds, once 8 minutes. The doll doesn't come any sooner for it |

## What didn't work

| Method | Result |
|---|---|
| **Training a neural network to dodge** (AlphaZero style, then copying the look-ahead) | Flat at about 86% over 30 million practice fights, never as good as looking ahead. Stopped |
| Looking ahead in more situations | Better in saved fights (66.5 to 69.6%, and 82.5 to 85.3%), no change in whole games: 91 won against 91 |
| Hunting only on the best stretch of the bridge | Worse. Slimes pile up underneath and nothing new appears |
| A bridge floor of platforms | Worse: 26.5 minutes to the doll instead of 21.5, and nearly twice the deaths |
| Building the bridge instead of waiting for the Demolitionist | No gain, tried twice: 90 won against 90, later 95 against 97 |
| Battle Potions for more monsters | About 22 minutes to the doll against 25, not worth fetching the ingredients |
| Leaving the caves even sooner (120 life, 4 defense) | 9 minutes less in the caves, but then a longer wait for the Demolitionist. No clear gain |
| Going further for pots, for the first 50 silver | No gain, the silver doesn't come any sooner |
| Other rhythms of walking up and down while hunting | All the same |

## 0.17.0 in the end

| Set | Won | Typical time | Deaths a game |
|---|---|---|---|
| 200 new worlds | 187 (93.5%) | 69 min | 1.5 |
| The old behavior on the first 100 of those, for comparison | 96 of 100 (0.17.0: 96) | 72 min (0.17.0: 69) | 1.5 (0.17.0: 1.4) |
| After fixing three bugs from the lost games, 100 other new worlds | 97 of 100 | 61 min | 1.1 |
| The first automatic nightly run, 100 more new worlds | 95 of 100 | 66 min | 1.5 |

So it is clearly better at the doll and somewhat faster overall. It is not a leap yet.

## What holds it back now

Townspeople only move in by day. The Merchant wants to see 50 silver first, and the Demolitionist, who sells the dynamite, only comes after him. The first night falls about 11 minutes in, before there is usually that much money, so nobody comes until the second morning: the Merchant around minute 23, the Demolitionist around minute 28. Rushing the caves can't change that. Building the bridge in the meantime doesn't help either: 63.5 and 64.8 minutes in two sets of 100 games, against 61.1 without.

## Learned from a world-record run (28 Dec 2026)

Branden pointed out two things from record runs: dynamite straight down to hell, and houses made of platforms. The run watched was Sn0wMak3r's 46:32 (random seed, no major glitches, Terraria 1.4.5.8).

| What the runner does | In the bot? | Result so far |
|---|---|---|
| Kills the Guide in lava instead of hunting for his doll | Yes, 0.18.0 (`Lodge`) | Full games: it woke the Wall in most of them, no doll needed. Two faults found and fixed: a stuck roof block, and the hunt staying too close for him to move in |
| Platform houses | Yes, 0.18.0 (`Planks`) | Houses stood at about 4 min instead of about 6.5 (3 worlds, old and new). 1.4.4 needs a solid floor block per room, so ours stay on the ground with solid ends |
| Shopkeepers on day one, chest loot sold for about 21 gold, 109 dynamite bought | Not yet | Our bot has about 1 gold left after shopping |
| Dynamite shaft, surface to hell in about 2.5 min | Not yet | Needs the money first |

These are small checks, not a 100-game proof. The nightly run should compare `Lodge` 0/1 and `Planks` 0/1 on the same worlds.

### Using what it finds for speed (0.19.0, `Hurry`)

Branden's point: the runner uses every potion and movement item the moment it helps. The bot now drinks Swiftness when running, Mining when digging and Builder when building. It wears a Cloud, Blizzard or Sandstorm in a Bottle (it used to sell them) and saves the extra jump for landings, so it can drop up to 80 tiles instead of 22. Tried with gifted items on two worlds: drops of up to 74 tiles, no fall deaths. Not measured over many games.

Not done: double jumps to cross gaps, Flying Carpet, Featherfall and Gravitation potions.

### Where chests are (20 fresh small worlds)

Per area the underground jungle has about twice the chests of the caves near spawn, worth 2 to 3 times the gold. Only telling the bot to head for the jungle side (`Jungle=1`) did not get it more chests: it needs a trip that goes from chest to chest.

### Grappling hooks (0.20.1, `Hook`, `Gems`)

Branden's idea. Anything that shoots a hook counts (Grappling Hook, gem hooks, Web Slinger and so on). While it follows a path the bot plays out one throw a tick with the game's own collision: throw, pull, let go, land. It only throws when it comes down on its own path further on, and sooner. Without a hook it mines gems and crafts one from 15 of a kind.

| Check | Result |
|---|---|
| Hook given at the start, same 3 worlds with and without | With: won at 40 and 41 min, third still going at 38. Without: 57 and 44, third still going at 57 (early version) |
| Getting its own | 5 of 6 worlds, minute 9 to 29 |
| Swings that land on the path | About a quarter at first, about 80% now |
| Saved by the swings themselves | 81 to 177 s a game with a hook from the start (3 games) |

Did not work at first: walking on while the hook flies (the forecast is off), letting the walking code run during a swing (it dropped the swing and left the bot hanging), counting a landing as missed because the path had already moved on. Not used in hell, where a swing that ends a bit off means lava.

Open: 6 deaths in those last 3 games. The ones looked at were not during a swing, but that is too few games to rule it out.

### Bomb shaft and water (0.21.0, `Shaft`, `Dive`)

**Shaft.** Record runs stay in the air above their dynamite (Flying Carpet) and drop behind the blasts. The bot hangs on a rope instead and makes it longer as it goes. Tried alone, with 150 bombs and rope given: about 480 to 610 rows in 153 to 181 s when it got to the end of its bombs, about 3 to 4 rows a bomb. Went wrong on the way: aiming while moving (bombs on ledges), climbing away from bombs with a long fuse, a ledge the bombs drop past, being knocked off next to its own bombs (3 deaths in the trials; it now hangs higher and shoots what comes close). Not yet seen in a whole game: the first ones had no money left for rope, which is fixed but untested.

**Water.** Reported by Branden: dig down, up for air, dig down again. The planner makes water three times as dear to avoid it, and the breath clock read that price as time. Now paths carry the real time as well, dives up to 1050 ticks are planned, and half a path may not end under water. See below: the tests could not have shown it.

### Water never moved in the tests (found 28 Dec, fixed)

On a dedicated server `Liquid.curMaxLiquid` stays 0, so in every test up to 0.21.0 no water ever flowed. Tunnels dug out of a lake stayed dry, in the planner's head as well. **All earlier test times are from worlds with frozen water, so a little too good.** The harness sets it now.

With water moving, in Branden's own world from eight places in and around the pools where he saw it loop (75 s each, copper pickaxe; first column is the old settings, which already carried part of the other fixes):

| | old | 0.21.1 |
|---|---|---|
| Up for air | 13 | 5 |
| Under water | 140 s | 72 s |
| Drowned | 0 | 0 |

It loops less, but it did not get down faster (448 s and 468 s in all): instead of diving it digs its way round, and that is slow with a copper pickaxe. What changed: water follows the planner into its tunnels, breath is counted in real ticks, half a path may not end under water, and once past the middle it goes through instead of back, on a bit of life if need be.

### Climbing with the hook (0.21.1, `Climb`)

Hook the wall high up, one block underfoot, stand, again. Seen in games: 93 ticks for a climb the planner put at 469. Rare so far, a few times a game.

**Lid (0.21.2, `Cap`).** Branden: monsters fall into the narrow holes it digs. With more digging down ahead it puts two blocks overhead, once a hole. No time lost on three descents (212 and 213 s).

### Pyramids and the Flying Carpet (0.22.0, `Tomb`, `Glide`)

Branden's idea. 4 of 20 fresh small worlds had a pyramid. By the game's own dice the chest holds a Flying Carpet 4 times in 9, a Sandstorm in a Bottle 4 in 9, a Pharaoh's set 1 in 9. The bot loots one that is on its screen (sand on top or not, the same rule as for ore and chests in the dark) and looks across a desert it stands at the edge of, once a side, 70 s at most. Started near them, it got the chest in 4 of 4, in 59 to 112 s.

On the carpet it hovers for five seconds and runs half again as fast (4.5 instead of 3, measured). The bot plays flights out in advance like throws of the hook, from a jump or straight off a swing, and uses the carpet to land softly. Only seen in a few flights so far.

### Can a hook pull you through a gap that is too small? No.

Tried in the real game: Grappling Hook, 34 positions each. Tunnels 1 and 2 high: 0 got in. Tunnels 3 high: all. Shafts 1 wide: 0. Shafts 2 wide: 20 of 34. The body keeps its size on the line. Slopes were not tried.

### 0.22.1
- Building site: the walk to it now counts. In one of the owner's worlds the bot walked 1100 blocks to a flat spot and used up its dirt on the way. Out of dirt it now builds with spare wood, and a failed village gets a second try.
- `Pass`: walkers being left behind, or on another level, don't get an arrow. Three worlds each way, about 16 minutes: roughly 12% fewer arrow batches per minute, 1 death with it and 0 without. Too few games to call.
- Shooting takes 0.2 to 0.4% of the ticks in which the hands had work to do, so this is about survival and arrows, not time.
- One-block gap with a hook: a person reports doing it. The fixed-throw test and the random-key test (hook rarely attached) both failed to copy it. `Watch.cs` records it when a player does it by hand.

### The fast version, first try (28 Dec, `night/fast`)
Runs reduced to decisions, prices from 3,900 real test games. About 65,000 runs a second on one core.
- **Failed its first test.** Asked what leaving the caves earlier or later does to the finish time, on seven hidden experiments: 2.7 minutes off on average for the change against its control. Guessing "nothing changes" is 2.4 off. Its plans are not to be trusted yet, and no plan was taken from it.
- Why: life and defense explain 7% of what the rest of a run takes. The same world played twice differs by about 18 minutes, nearly as much as two different worlds (20).
- What the table showed (569 wins of late versions): fastest quarter 49 minutes, slowest 97. The Guide Voodoo Doll takes 3 minutes in the first and 27 in the last, waiting for dynamite 2 and 10. The caves take 20 and 24.
- An experiment of 100 worlds a side has noise of about 2.6 minutes, 400 a side 1.3.

### Whole games of 0.22.1 and 0.22.2 (28 Dec)
- 300 games of 0.22.1 found what nobody had seen: with the bomb shaft on, a third of the shafts ran out of rope and the bot hung there until the end. Won 33 of 50 with it, 49 of 50 without. Also in 0.21.0.
- 0.22.2 lets go or climbs down, buys rope for the bombs it has, and gets back on after a fall. 300 games on 100 new worlds: won 97 (all new moves), 93 (no shaft), 95 (no shaft, hook or pyramids). Mean of the wins 60.0, 60.6 and 61.6 minutes, medians 54.5, 57.7 and 60.0. The differences are inside the noise (about 2.7).
- The shaft does make the way to the bridge shorter: 13.7 minutes against 19.9 and 18.1. Part of that is lost again in the next stage, 8.3 against 4.7 and 6.2.
- Correction: the table above about the doll taking 27 minutes in slow games is from versions before 0.18, before the Guide went into the lava.

### 0.23.0 (28 Dec, evening)
- Why the Guide stage took over 10 minutes in a quarter of the games, minute by minute: he was already in his room but by day stood where the pickaxe couldn't reach the floor; digging anyway made him homeless; the way down cut through his roof; no room at all.
- **A stick of dynamite through a window in the wall** (`Blast`, `Eager`): works by day as well and wherever he stands. 100 worlds: 62.4 minutes with it against 66.1, paired -4.3 +-3.3. Likely, not certain.
- **Coins before ore** (`Rush`): the 50 silver came at minute 11 instead of 14, the Merchant on day one in 39% instead of 33%. The run got longer, +4.5 +-2.9, with 2.3 deaths instead of 1.6: the armor was missing. Off.
- Fast version 2 (`night/fast/clock.py`: the game's day, night and moving-in rules as events, 1.8 million runs a second on one core). Blind predictions in `predictions-0.23.txt`, written before the games: the stick no change (measured -4.3 +-3.3), coins sooner a gain of 1 to 2 minutes (measured a loss of 4.5 +-2.9). It doesn't know that skipping ore costs armor and lives. Not good enough to choose plans.
- Next: 79 of 283 games had no room for part of the hunt, 17 minutes each. The deck there isn't level or has rock below.

### 0.23.1 and 0.23.2
- **A new rope from where a shaft ended, and a roof against water on the rope** (`Relay`, `Roof`): in the rig, starting with all the bombs, four of six shafts went 550 rows or more. In full games (99 pairs of the 240 games in when this was read) the way to the bridge took 15.6 minutes with them and 15.4 without, with 18 drownings against 13. Finish: 2.6 +-3.5 faster, from the stage after, which they don't touch. Off in 0.23.2.

### Lost Wall fights (28 Dec, night)
400 first fights: won 77%. By sticks in the bag at the start: 20-23 won 55%, 23-24 67%, 24-39 92%, 39-40 96%. Three in four losses were out of sticks, the Wall at 1,200 of 8,000. Health and armor made hardly any difference. Since the bomb shaft (0.20) it bought only 24 before spending the rest on bombs. Now 36 first (`Sticks`), being compared; prediction written before in `night/fast/predictions-sticks.txt`.

### 0.23.3 and the sticks (28 Dec, night)
- **36 sticks before the first bomb instead of 24** (`Sticks`): 7.4 +-2.7 minutes faster over 91 worlds both won, first fight won without dying 87% against 65%. 30 sticks: about the same as 36. The blind prediction said 5.6. On.
- **Trying harder for a room for the Guide** (`Rooms`): 136 of 150 won with it, 144 without; time 1.3 +-2.5 worse. Off. Not looked into why.

### Straight on to hell (0.24, 28 Dec, night)
100 worlds each. The Demolitionist mostly comes at minute 27, by the game's rules; the bridge and the Guide's room don't need his dynamite.
- **Out of the caves at 120 life and 4 defense, and straight on to hell when he isn't there yet** (`Ahead`, `Hearty`, `Plated`): 58.0 against 61.4 minutes, paired -4.3 +-2.8, 98 won against 97. Under 40 minutes: 19% against 9%. On, as 0.24.1.
- Most of it is the earlier way out of the caves: that alone -3.3 +-2.3. Written down before: -6 for both, 0 to -1 for that alone. Right direction, wrong reason.
- Also in 0.24: no longer hops on one spot of the bridge for hours with everything in the bag (`Bump`; 41 of 1093 games), and can dig itself out of the Guide's room. Neither measured separately.

## Dying less (0.24.2 to 0.24.4)

Deaths per 100 full games, on worlds the change had not been tuned on:

| Version | Deaths | Won | What changed |
|---|---|---|---|
| all three off (run 52466540947, o) | 322 | 99 of 106 | hot floors, block swap and lifeline switched off |
| 0.24.2 (same run, b) | 187 | 114 of 120 | off hot floors in jumps, stone swapped in for hot tiles, the hook as a lifeline |
| 0.24.3 (run 52470232045, b) | 118 | 118 of 120 | lifeline leaves jumps to a rope alone, lets go the way the game does, hook to the air under water, arrows before every trip down |

- 0.24.2 was no faster (+2.9 +-2.5 min): the lifeline cut in on jumps to its own shaft rope, and two games fell down the same shaft 19 more times. 0.24.3 is 4.9 +-2.5 min faster than itself without the lifeline.
- Letting go of a hook gives a jump only when the hook is level with the body. Anything else is just a drop with the pull still on.
- 17% of deaths came with fewer than 15 arrows, in under a tenth of the games. It woke up at night with none and walked back down.
- Shelter in hell: worse in the drill (19 against 2 deaths of 180). Stays off.
- Boulder drill: 9 deaths of 450 before, 0 after; most were from walling in while one was rolling.
- **0.24.4** (run 52475122088, 120 worlds each): pressure plates are mined from a distance, boulders are played out by the game's rules, no Wall fight starts while the potion is on cooldown. Boulders, explosives and javelins together 16 to 2 deaths per 100 games, all deaths 149 to 126, time unchanged (+0.1 +-2.8).
- Swinging a blade to get out of cobweb: worse in the nest drill (75 against 58 deaths of 180). Off (`Unweb`).
- Not shopping or quarrying in spider nests (`Spiders`): being tested, off until then.

### Falling down the same hole (29 Dec, night, `Footing`)
With a jump bottle or a carpet the bot takes drops of up to 80 rows and softens the landing. Three faults, all reproduced in a shaft made for it before anything was changed:
- **A puddle under one foot.** Solid ground on one side and water in a hole on the other: it took that for water that breaks the fall, and never pressed jump. 45 rows cost 200 life, 75 rows were deadly from full life. Now 0 in both. The first guess, a thin film of water over the whole floor, was wrong: that always worked.
- **Thin ice** holds whoever walks on it and breaks row after row under whoever falls on it. The planner took it for a floor. 40 rows of it cost 300 life, now 0. World 24096 (ice): 7 to 9 deaths by falling in each of four old games, 0 in the one new game.
- It took the same deadly drop again after waking up, 309 times in one game. Now no drop of more than 20 rows onto a place where a fall killed it.

100 new worlds each way (run 52500732106): won 94 with and 96 without, 1.6 +-3.7 minutes faster, deaths 135 against 126. That is noise both ways: neither fault came up in any of the 100 old games, so this only shows that nothing broke badly. Kept for the bug.

`Spiders` (run 52479152740, 120 worlds each): won 110 with it, 119 without. One of the lost games is the 309 falls and has nothing to do with it, the others were not looked into. Stays off.

## The tuner, and what everything waits for (29 Dec, night)

- **The tuner** (`tuner/`, workflow `tuner`): 71 variations of 26 numbers of the Wall fight against today's, on the same 420 saved fights, round after round without anybody. Two clean rounds: today's numbers won 76%, the best variation 76 and 78%, noise about 3. No gain, stopped. First it lost two goes to combinations that make no sense (keeping further away than it may throw) and to copies of fights where the Wall never woke.
- **One hell spawn in 88 is a Voodoo Demon**: about one per 9 minutes, whatever the bot does. The Guide's room over the lava is the way that can be planned, and he only moves in at night (minutes 35 to 44).
- **Wood** (`Timber` 60): one game in five had none left for that room and ended 14 minutes later. 117 of 120 won against 112, -3.1 +-2.4 minutes (one standard error). On.
- **First crystal kept by day** (`Hearts`): the Nurse asks for an eaten one and takes the Demolitionist's place. Demolitionist on day one in 9 of 100 games instead of 4; 99 won against 97, -2.7 +-3.0. On.
- **Pots worth more on day one** (`Dawn`): no Merchant any sooner. Off.
- **Short bridge** (`Span` 320, `Blocks` 520): two first tests -2.8 +-4.0 and -4.3 +-3.5, then as a package 136 of 150 won against 145, and 90 of 100 against 97 (+0.6 +-3.4). Fewer demons come to a short bridge. Off.
- **Home for a dead Guide, letting go of the lifeline** (`Widow`), **24 sticks will do** (`Lean`): only tried together with the short bridge. Off until tried alone.
- 0.25.1 is the long bridge with `Timber`, `Hearts` and the landing fix `Footing`. All +- here are one standard error.
- **5 gold in the bag before it leaves the caves** (`Cash`), on the short bridge, run 52514591396: median 41.3 minutes against 46.5, -5.2 +-3.7, 90 won against 88. To be repeated on the long bridge.
- **0.25.2** (`Knot`), after three things Branden saw in 0.25.1: cobweb stops a fall, so no lifeline there; a planned jump is played out before the lifeline calls it deadly (it had hooked itself back 84 times in one game); a drop waited 44 s because patience went by penalties; a lost girl is a Nymph. `Evade` (the hook may end a dodge) is off until tested.

## 0.25.3, and hot tiles in the look-ahead (29 Dec, day)

- **0.25.3** (run 52529538923, 120 worlds): 118 won, median 50.2 minutes, 0.90 deaths a game, the best set so far. Going from 5 to 8 gold (`Cash` 80000): +2.9 +-2.6 minutes, 119 won. The hook ending a dodge (`Evade`): -0.4 +-2.4 minutes, 115 won, deaths +0.21 +-0.17. Neither helped, both stay off.
- **Hot tiles cost twice too much in Mini Terraria and in the mod's look-ahead.** The timer was set back to 20 every tick, so "every other tick" was every tick: 60 life a second, the game takes 30 (5 every 10 ticks). Burning also slowed the wrong things: the game halves acceleration and leaves the higher top speed alone. And life never grew back. All three are now `Player.UpdateLifeRegen`, read from the game's code.
- Found through two fights Branden recorded. Same keys, many rolls of the dice: place 314 died in 100% of 2,000 before, now 0% (game 0 of 40). Place 158 100% before, now 3% (game 0 to 5 of 40).
- Over all 1,542 comparison fights hardly anything changes (204 end differently before, 202 now): few of them touch hot tiles. The rest is not explained yet. Damage rolls are not the same in both, so part of it is luck; how much was not measured.
- In the mod behind `Ember`, off. 771 saved fights with the bot's own dodging: 168 died with it, 178 without (24 against 14 where only one died), which may be luck. Being tested on whole games.
- **Too many blocks?** It quarries up to 850, a bridge takes about 550, and the typical game still has about 340 at the first count afterwards. `Blocks` 650 is being tested.

## Quicker tests, and games that repeat (29 Dec)

- Run 52534998080, 120 worlds: `Ember` 119 won against 117, -1.8 +-3.1 minutes, deaths 1.44 against 1.50. That may be luck, but the mistake is gone and nothing got worse: on. `Blocks=650` 115 against 117, -0.9 +-2.9 minutes: not proven, off.
- Where the time went: of 75 seconds for a short game, about 45 were starting up. Ten of them the server looked for a router to open a port in (`Netplay.UseUPNP`), 20 it made the world, once for every arm. And the slowest of 18 machines needed 24 minutes where the quickest took 10.7.
- Now: no router, every world made once per machine and loaded by all arms, machines that are done take over from the others (`refs/claims`, see `test/run.sh`), plants far from the player and the homes grow at a quarter of the speed, and nothing is computed only for the eye.
- **A game can be repeated exactly**: same world, same settings, same dice (`TB_DICE`, the world's number unless given): four copies were equal in all of 50,400 ticks. It took three things: always load the world instead of playing on in the process that made it, roll the chances the game rolls while loading again, and no clock in the dodge search (`Fighter.Unhurried`, only in tests: 2.5 ms of real time meant that a busy machine dodged worse).
- To look for where two runs part: `TB_PRINT=file`. For where time goes: `TBPROF=1`, or `2` for every method of the bot.
- Measured: 360 whole games 17.8 minutes instead of 24. That came from less waiting; simulating a game itself only went from 129 to 123 seconds. The same games won 116, 117 and 114 against 119, 117 and 115 on the old rig, all minutes within luck.
- The gym, 300 plays on 100 worlds: 6.5 minutes. One standard error 1.5 to 1.9 minutes, against 2.5 to 2.7 for whole games. Blocks 650: -2.0 +-1.5 minutes, deaths 0.45 against 0.27 a play; 550: -0.8 +-1.9, 89 of 100 bridges done against 93. Neither proven.

## Routes with the hook, and six things Branden saw in play (29 Dec, day)

- **Hanging on the hook.** When the block underfoot could not be placed it kept clicking, and it only let go with nothing in use: 90 seconds, until the watchdog. With placing made impossible: 3 standstills in four worlds before, none after. Fixed for good, no setting.
- **`Route`: hook moves in the planner.** Throws land where planned (58 ticks planned, 53 taken; half blocks hold the hook 4 px lower, minecart tracks catch it early). Yet nothing gained: gym -0.8 +-1.4 minutes, deaths 0.37 against 0.27. Off.
- **`Pool`** (around water that ran it out of breath twice): gym -1.6 +-1.3, but in whole games as many trips for air with `Route` as without any of it. **`Low`** (blast down from low ground): +0.1 +-1.5. **`Errand`** (dynamite when it wakes up at home): comes up in 2 or 3 of 120 games. Off.
- Whole games (run 52554862366, 120 worlds): today 118 won, 1.16 deaths; `Pool Low Lode Errand` 115 won, +0.1 +-2.5 minutes, 1.41 deaths; the same with `Route` 117, -0.2 +-2.7, 1.43. No proof of anything, so off.
- **`Lode`** (finish the vein, then smith): gym -1.5 +-1.2, deaths equal. Alone in whole games (run 52563717107, 120 worlds): 113 won against 110, -2.0 +-1.8 minutes, 1.27 deaths against 1.44. Each within luck, but both point the same way and the waste is plain. On.
- **The Guide at home and not used.** With coins for more it waited for 28 sticks, and nothing sent it shopping. `Settled=1` (24, and home for more): 85 of 98 hunts won against 86, +2.5 +-2.6 minutes, the trip eats the gain. `Settled=2` (get well next to his room): 78 won, +5.9 +-2.6, worse. With `Widow`: 83, +4.4 +-2.8. `Settled=0.5` (20 will do, no trip): 110 won both, 116 of 120 games the same, the wait for 28 gone (17 half-minutes to 0). On.
- **A Crawdad in a narrow flooded shaft** (drill `arena ... p_Crawdad:1`): 7 to 10 of 10 lost at 98 life, whatever fight setting is on. Open.
- The gym's arms do not repeat exactly within one process: the same code in two arms gave 1 minute and 25. Only averages over many worlds count.

## Yanks, the bridge under fire, arrows into blocks (29 Dec, evening)

- **`Yank`** (Branden's idea: hook the floor ahead, again and again). By hand on a flat track of 150 tiles: 423 ticks against 853 on foot with a gem hook, 344 with the Grappling Hook. The bot threw once there, because a throw had to save a fifth of the whole way left. Without that rule: 435 ticks against 792. Gym: caves `15` +0.6 +-1.3 minutes, `30` -0.3 +-1.1; down `15` -0.7 +-1.3, deaths 0.48 against 0.27. About twice the throws at `30`, yet hardly any minutes. Whole games decide. Drill: `yank HOOK [height] [bumps]`.
- **`Onward`** (hurt and the potion not ready: build on instead of standing there): -0.3 +-1.5 and -0.7 +-1.4, deaths 0.39 and 0.41 against 0.27. Off.
- **`Poise`** (under fire it sidesteps and keeps building; fireballs count as shots; 2 also shoots back first): `1` -1.2 +-1.2, deaths 0.40 against 0.27; `2` 0.0 +-1.4.
- **`Sure`** (no arrow into a block; the Wall fight never looked): three saved fights, arrows in blocks 30 to 11, hits 43 to 56. **But 98 hunts (run 52576433979): 77 won against 87, 1.01 deaths against 0.55, +5.9 +-2.7 minutes.** In the Wall fight itself it works: arrows into blocks 229 against 785, hits 1,680 against 1,548, and he died there equally often (18 each). The extra deaths come from elsewhere, probably the retrying of other targets during the hunt (not looked into). Off. Next try: the Wall fight only.

- Whole games, each alone (run 52576433902, 120 worlds, today 115 won, 1.25 deaths): `Yank=30` 115 won, -1.1 +-2.2 minutes, 1.31 deaths; `Poise=1` 116 won, -0.2 +-2.1, 1.12 deaths; `Sure=1` 113 won, +1.0 +-3.1, 1.38. No gain proven, all may be luck. `Yank` and `Poise` on in 0.25.5: nothing worse, and each is for something Branden saw go wrong. The two together: next run.
- **`Bed`** now works both ways (drill `bedtrip`, 4 of 4 saved games): a hole in the doorway, the mirror goes home, back in hell one platform mends it in about 3 seconds and the mirror leads to the bed again.
- **`Supply`**: after dying it woke up next to the shops, bought potions and arrows, and left without dynamite. Of 38 trips home for too little dynamite in 120 games, 17 came after a lost fight.
- One big shopping trip before the first way down: not built. The Demolitionist mostly is not there yet, and going ahead without him was 4.3 +-2.8 minutes quicker. A lava bucket for the Guide: not built, digging out his floor takes 10 seconds in the middle (10 of 68 took over 20).

## The same runner, 45:27 (watched 29 Dec 2026, in stills: no sound, no captions)

https://www.youtube.com/watch?v=bb0EeXFcPos, random seed, Terraria 1.4.5.8 (we play 1.4.4.9). Times are the run's own clock.

- Pyramid within the first minute, platform houses up at 2:16, in the jungle caves by 4:50, back home at about 6:20 to shop.
- **One shopping trip, then straight down:** leaves home at about 7:15, digs a shaft with dynamite, in hell at about 9:40. Potions, blocks and dynamite are all in the bag by then.
- **Room with a bed in hell** (10:12 to 10:20) at the bridge. After Skeletron and the dungeon it drinks a Recall Potion at 14:28 and stands in that room a second later. No second way down. How he got home with the spawn point already in hell (Branden asked): at 10:24 he takes a platform out of the bedroom, and going home then says the bedroom is missing a wall and puts him at the surface. By 14:29 the same bed works again. How the hole got closed was not seen. To be tried in 1.4.4.9.
- **Short bridge:** built from about 9:48 to 10:06, a few screens long at most, joined to ash that was there already.
- The Wall is up at about 14:35, dead at 14:55. Ours: 30 s in the middle, so the fight is not where we lose. Our bridge is finished at minute 41 in the middle.
- After the Wall (for later): hardmode ore by dynamite, shimmer at about 24:00, mechanical bosses together, pillars, Moon Lord dead at 45:27.

For us, in this order: the bed (`Bed` exists and is off, no numbers written down), one trip with everything instead of coming home after the bridge, dynamite shaft earlier.


## 30 December, night

- **The gym was unfair: whoever played later in the same process played worse.** The same settings three times: 89, 78 and 77 of 98 hunts. Every play now has its own process, and equal settings give equal games to the tick. Judged again: `Sure` (1 and 0.5), `Settled=2`, `Widow`, `Bed`, `Route`, `Pool`, `Onward`: no gain proven either way. `Poise` off: +1.2 +-0.7, so it stays on.
- **`Bed`** (run 52585540878): -5.2 +-2.6 minutes; on 120 new worlds (52693455676) -0.4 +-2.6. Luck. Off. The same run: `Yank` and `Poise` against without: 0.0 +-2.8.
- **`Blocks=650`** instead of 850 (run 52705923603): -6.1 +-2.4 minutes, 115 won, typical win 44.3. Gym: -1.3 +-0.9. **On.**
- **The Guide's room after it was blown up** (`Anew`, `Stony`, `Logs`): the floor was laid in mid-air and it never had a room again. Drill `reroom`: 0 of 3 before, 32 of 33 after. Saved hunts: 94 of 98 done against 89, 3.4 +-1.5 minutes. Whole games (52697020096): +0.9 +-1.0, no gain. On, the bug is gone.
- A mistake in counting on the way: "taking too long" is also a line of the route planner. It made the room look like the culprit in 139 games; it was about 0.7 minutes a game in one run, 0.05 to 0.2 in the others.
- `Through` (craters in the bridge): one game went back and forth for 50 minutes. Whole games: -0.4 +-1.4. On. `Shun` (leaves a demon under solid rock): -0.6 +-0.4, off. `Loose`: no gain, off.
- `Soft` (quarry in dirt first): no gain, more deaths. **`Sink` (straight down through rock for the blocks)**: gym -0.7 +-0.9, with `Blocks=720` -2.1 +-0.8. Whole games decide.
- **The second night.** 48% of games win in night 2, at minute 40 on average; the rest at about 72. The bridge missing at minute 42 is the main reason (36% of games). Leaving the caves early goes along with winning early, but **making it leave early (`Curfew` 19, 21, 23; run 52706477152) gained nothing**: +1.0 +-1.8, +1.9 +-1.9, +2.3 +-1.6. The early leavers were the easy worlds.

## Past the Wall: first steps

- Route and facts: docs/ROUTE.md.
- **Pwnhammer** (`Spoils`): nobody had ever picked it up. First try 0 of 4, killed by its own last sticks. Waiting for those: 4 of 6, within 16 seconds.
- **Home from hell on foot in hardmode** (drill `home`, save points from real games, mirrors taken away): 0 of 20 make it, whatever it does. `Meek` 1 (swings along, no risks) and 2 (heals earlier), `Mole` 15 and 50 (digs its own way) all the same. One save starts at home and has to be left out of the count. So: gear first, from hellstone, while still in hell; and home by dying or by potion.

- **`Sink=160`** in whole games: -3.8 +-2.6 (52715298555, 118 won against 117) and -2.5 +-2.3 on 180 new worlds (52720552245, 175 against 175). Together about -3.1 +-1.7: just short of proven, but the gym pointed the same way and nothing is worse. **On.** With `Blocks=720`: -3.2 +-2.8, 115 won. No.
- **Obsidian**: none in hell. On screen before the Wall in about two thirds of games, 20 or more in 11 of 30. Water on lava: one bucket gives about 3 (drill `pour`), four buckets 7 to 11, in hell too. So about 7 buckets of water for the pickaxe.
- **Hellstone** (`Molten`, drill `molten SNAP N SECS OBSIDIAN bed`, real saves after the Wall; gifts: 80 obsidian, and with `bed` it comes back to where it started after dying):
  - Without the bed 0 of 16: with 5 defense it lives about 100 seconds. The bag is kept on dying, so a bed in hell is what makes this step possible.
  - 1 (throws only from open floor): 3 to 63 hellstone in 15 minutes. 2 (digs into the rock first): 58 to 109 for most.
  - Half the ore ends up in lava in the crater. It doesn't burn: blocks into the lava, dig them out, pick it up (23 to 60 in one go).
  - Last count, 10 minutes each: **3 of 10 have the Molten Pickaxe** (390 to 511 seconds), one more had the bars but no anvil. Still off.
  - Its own dynamite: it rolls and falls after whoever goes down, so away means sideways. Still the cause of some deaths.

## Blocks in hell (30 December, nightly run)

- **`Refill=450`**: with too few blocks for a bridge it digs up ash, down there, until it has 600. Before, it quarried only on the way down. After a failed bridge it began the next with whatever was left, often none: in 11 of 100 games, 67 bridges, up to twenty in one game. Usually only dying and coming down again with new blocks ended it.
- Run 52731129956, 100 new worlds: **-4.1 +-1.5 minutes** with all games counted, 98 won against 97, deaths 1.87 against 1.95. The 84 games in which it never came up are the same to the tick; the other 16 are 25.8 +-7.1 minutes faster (13 faster, 3 slower). No start with under 200 blocks left. **On.**
- It gets about 110 blocks a minute. What didn't work: a strip along the ground it stands on (4 to 14 blocks in a minute). That is often a ledge one block thick; the thick banks are next to it.
- Open: 6 bridges still ended out of blocks, and in three of the 16 games it was slower (27173: 90 to 127 minutes, the others by 4 or less). Not looked into. A bridge that only ran out of blocks could be carried on instead of starting another; not tried.

- **The Destroyer with dynamite** (`Bombard`, `SkyBox`, bench `worm SNAP N SECS 120,51,molten,300,100 3 80 34 10 [make]`; made-up start: molten armor, 300 life, 100 sticks, no hardmode gear):
  - From the open platform: sticks over the edge do almost nothing, lasers kill it.
  - A closed box with a hole one block wide in the floor: hardly any damage. The worm hangs 15 to 35 rows below, so chests have to be there: on the ground 0 of 24, 34 rows below the box 3 of 3 and 7 of 10 in the first two tries.
  - Under the chests blocks, not platforms: sticks fall through platforms. What a chest stands on doesn't break.
  - The use key has to be let go between sticks, or only one is thrown.
  - Wyverns killed it in nearly every lost fight. Above the village 19 of 24 against 16 of 30 elsewhere; may be luck, no townspeople were counted near the box.
  - **Building the box itself (36 seconds) and fighting: 7 of 10 on ten worlds.** 40 to 57 seconds of fight, 60 to 83 sticks. The three losses: two Wyverns, one Probe.

- **The rig had no biomes** (since the very first version): `UpdateBiomes` was switched off, so corruption, crimson, jungle, snow and dungeon never sent their own monsters and no soul could drop. Counted now like the client does (`Tune.Biomes`, rig only). Whole games with against without on 120 worlds (52742883830): 111 won against 113, 2.60 deaths against 2.18, -1.1 +-2.6 minutes. Within luck, so older results still hold, but compare new runs only with new runs.
- **Water on the lava in the crater** (`Molten`, `Phase.Quench`): 1 to 1.5 obsidian a bucket, not 3, since the lava there is shallow. Obsidian before the Wall is being built separately (`Pail`, `Glass`).
- **Altars** (`Hardrock`, drill `altars SNAP N SECS`; made-up start at home: molten armor, pickaxe and bow, Pwnhammer, 300 life): in the corruption nearly all of them lie 5 to 30 rows below the surface line, 15 to 30 apart. A tunnel sideways 22 rows below it.
  - After the Wall there are new stripes of corruption without altars: no altar within a few seconds of tunnel, on it goes.
  - It stood still for minutes between "deeper" and "sideways" at one depth: fixed.
  - **4 of 6 have the mythril or orichalcum anvil after 9 to 14 minutes**, a fifth has the pickaxe.
- **Parts for the Mechanical Worm** (`Harvest`, drill `souls`): waiting in a tunnel 0 to 3 souls in 15 minutes, since 13 to 17 monsters sit behind rock and nothing new spawns. Digging to them: 28 souls instead of 10 in six worlds. With 21 minutes: 6 souls in 3 of 6, but at most 4 of the 6 chunks. **No worm yet.** On the surface at night Werewolves kill it again and again. Better: take chunks along while breaking altars.

## Obsidian, and the first Molten Pickaxe in a whole game (30 December, morning)

- **`Obsidian=24`** (`Core/Glass.cs`): takes along what is on screen in the caves. With a pickaxe of 55 or more, which only 44 of 100 games have by the Wall; else with a bomb, which breaks it too. Before, any obsidian in the bag was sold. 100 worlds (52741619579): 23 have 20 or more at the Wall, 56 none; about 18 seconds a game; 97 won against 94, -1.0 +-2.5 minutes. Costs nothing measurable.
  - Most of it lies under water: it gave up the moment its head was under. Now it uses 60% of a breath.
- **`Pails`, `Pour`** (`Core/Pail.cs`, drill `pail TRIES BUCKETS BOMBS SECS`): buckets from spare iron or lead once defense is enough, filled at a pool on the way. `Pour=1` empties them over lava in the caves, 0 carries them to hell for `Molten`. 100 worlds (52745451240): `Pails=7;Pour=1` 29 with 20 or more obsidian (against 23 without buckets on other worlds, may be luck); `Pails=14` carried along: 24, and 23 arrive with 7 or more full buckets. Only about 3 buckets a game get made. 91 and 93 won against 95, within luck.
- **End to end, nothing given, `Molten=2`: 5 of 400 whole games have the Molten Pickaxe** (27388, 27486, 27525 and, with `Wicks=0`, 27482, 27505). The first times ever, and far from reliable.
- What stops the rest, of 91 that beat the Wall: 43 never begin (not enough obsidian or water, no anvil or no stick, or the game was over; not told apart yet), 25 die before the Pwnhammer is in the bag, 23 begin in hell and live 20 seconds to 5 minutes there. After dying it wakes up at home, and with 5 defense the hardmode caves can't be crossed.
- **`Wicks`**: the Wall falls, and it healed or crafted next to its own last sticks. 100 worlds (52750513338): killed by them within 15 seconds 1 against 7. **But no more Pwnhammers for it: 70 against 71**, something else gets it soon after. On, since the bug is gone and nothing is worse.
- Next: a bed in hell in every game. The room is built (`Camp`), silk is missing: 1 of 6 local games with `Bed=1` had one ready, one had 21 of the 35 cobwebs. So cobwebs on the way, like the obsidian.
- Two games in 52750513338 were played twice by different machines. Count worlds, not files.

- **Altars to souls in one go** (drill `souls SNAP 1 2400 all`, 40 minutes, real biomes, molten gear and six chunks given; six worlds):
  - First: 7 to 19 deaths each, no worm. Fixed: smithing without a furnace for ever (it was left standing where something had chased it away: `Smith.Hard` fetches its stations), the new anvil is used, no workbench needed, no digging into the dungeon before Skeletron is dead (13 deaths by the Guardian in one world), 6 altars instead of 3.
  - Now: **6 of 6 have the anvil (10 to 29 minutes), 5 of 6 a cobalt or palladium repeater, 2 to 8 deaths.** Hardmode armor: none within ten minutes of digging for it. Souls: 0 to 7. No worm yet: hunting starts after 20 to 25 minutes and gets one soul every 2 to 3 minutes.
- **Chunks in hardmode**: about two monsters in five minutes that drop any. **Before the Wall** (`Butcher`, drill `meat`): 8 of 9 have six after 3 to 13 minutes, 7 of them without dying. Not joined to the real run yet.
- **Wyverns** come only if the box is above row 0.45 of the surface line plus 48. With low ground within 500 blocks that works in 5 of 10 worlds (drill `low`). Not built yet.

- **Arrows** (`Quiver`, `Fletch=1200`): after the Wall it had wood for a few minutes of arrows, then none for half an hour. Now it cuts wood at home for 1,200 and goes home by potion when they run out. Deaths in the same six worlds in 40 minutes: 29 before, 16 after. No more digging for armor (`Mail=0`), it never made a full set.
- **The first Mechanical Worm made by itself** (drill `souls SNAP 1 5400 all boss`, world 26475, minute 50; molten gear and six chunks given). Of the first three worlds done one worm, one lost its hardmode anvil before crafting, one found no corrupted caves.

- **90 seconds on one spot without a route** (seen by Branden in 0.25.7, medium world, 30 December): a monster behind a wall makes it flinch every few ticks, and every flinch threw away the route the planner was still working out. With routes taking 3 ticks or more it never got one, and nothing was written in the log. Drill `flinch SNAP EVERY SECS`: a flinch every 2, 3 or 6 ticks, 83 of 90 seconds without a route before, 1.7 after (`Flinch=1`). The rig had hidden it: thinking time carried over from a thrown away route to the next. Also new: a planner that hasn't answered for 8 seconds is asked again. Whole games: running on worlds 27541 to 27660.
  - It was hopping, and a route only starts from the ground. `Flinch=2`: a route being worked out survives small hops, and after a third of a second in the air it plans from where it comes down. Drill (`flinch SNAP 4 90 hop`): 77 seconds without a route before, 1.7 now, and it arrives.
  - 360 whole games (52784264380, worlds 27661 to 27780): `Flinch=2` 117 won, 1.94 deaths; without 116 won, 2.23 deaths; `Flinch=1` 115 won, 2.07 deaths. In worlds both won, without was 4.5 +-2.8 minutes faster, which may be luck. No silent gap over 35 seconds in any of the three, so whole games can't show the freeze; the drill does. On in 0.25.8.

- **The planner** (`Book`, `Blueprint`, `Quest`, 30 December): works back from any item through the game's own recipes, drops, bestiary homes; only ores and their depths are written down by hand. For the Mechanical Worm it found the same route as the hand-written steps, in 1 to 45 ms. First three worlds, 50 minutes each, molten gear given: 3 of 3 the hardmode anvil (20 to 29 minutes), no worm, 1 to 3 parts missing. Known gaps: it finds no way to a Lens, it cannot buy, and it walks back over the surface at night (18 deaths in one world, mostly werewolves).
  - **Against the hand-written steps** (52789750078, 72 worlds, 70 minutes, the same molten gear; the hand-written side also got its six chunks as a gift): 6 of 64 worms for the planner (31 more had the anvil), 8 of 69 for the hand-written steps, 7.8 deaths against 3.8. A draw. The planner lost about 18 of 70 minutes to its own crafting (it forgot the furnace it had just put down, or stood out of reach of its anvil) and more to walking up and down between places.
  - Fixed: stations are remembered and fetched, shop is only set up for a pickaxe, a rare station or the goal, `Atlas` remembers what land it saw and where it has been, underground by night. Hardmode anvil in three local worlds: 14, 9 and 45 minutes before, now 14 and 10; first worm at 45 minutes with one death.
  - `RESULT spent` in the drill gives what each errand really took. First numbers: a Soul of Night about 80 seconds on the spot, a chunk 200 seconds or more (the rough guess was 58), so chunks belong before the Wall (`Butcher`).
  - **Second round, the same worlds** (52795909640, 60 of 72 counted): 12 worms, 7.8 deaths; **15 more had every ingredient in the bag** and could not finish: the anvil stood somewhere far away, put down and left when something killed the bot. Fixed: it goes back for it.
  - **Learned prices** (`Prices`, `tools/prices.py`): seconds for one, measured in those games. My guesses for ore, souls and rotten chunks were right within a third; vertebrae in the crimson caves take 998 seconds on the spot, not 69.
- **Right after the Wall to the Destroyer in one go** (drill `quest SNAP 5400 MechanicalWorm boss`): the planner makes the worm, then the three chests, then digs ore to sell until there is money for 75 sticks (`Fund`), then the old box fight. World 27245: worm at 27 minutes, box with 47 sticks, boss down to 21%; with `Fund` 90 sticks, killed by a Wyvern.
  - One stick takes 1,000 to 1,640 off it (four fights), so 50 to 80 sticks. Arrows through the hole in the floor: about 10 damage each, tried and taken out.
  - **72 worlds, 90 minutes from right after the Wall with molten gear given** (52802285804): **52 made the Mechanical Worm, 21 killed the Destroyer.** 19 of the 21 at minute 62 or 86, which are the nights: a worm ten minutes earlier would mean the night at 38.
  - Lost: 12 died in the fight or just before it (Wyvern 7, the boss itself 3, Probe 2, one other), 5 never got the box up; 39 times it fell off the pillar while building, 8 times its chests stood in the failed one (now it builds with as many as it has).
  - **Wyverns** (52802870422, 576 fights from a finished box): with the box below row 0.45 of the surface line plus 48, 57 of 60 won; higher up about half. Height over the ground alone changes little: 50 rows 90 of 144, 58: 69, 66: 79, 80: 80. `Scout=350` looks for low ground first. First tries in real terrain: at 50 rows the worm reaches the box itself, so not lower than about 60.
  - **A box it builds itself** (52808240968, 72 worlds each): 62 rows up 53 won, 75 rows 40, 62 with looking for low ground 49, 75 with it 39. Both heights together 102 of 144 against 79. `Rise=62`, `Scout=0`. The walk to low ground costs lives by day and the ground there is uneven.
- **The planner tunes itself** (`tools/evolve.py`, `tools/score.py`, workflow `evolve`, every night 10:07 PM Central, 30 December on): nine numbers of the planner, among them what to do first after the Wall. Eight random changes on 45 worlds one night, the best again on 45 others the next, and only what wins there by two standard errors goes into `Tune.cs`. Log: `night/EVOLVE.md`. Score 0 to 100 = how far from right after the Wall; the baseline run 52802285804 has 54.6.
- **The Molten Pickaxe by the planner, nothing given** (drill `quest SNAP 3000 MoltenPickaxe raw`, from right after the Wall, still in hell): it sees a Hellforge at once, blasts hellstone (23 pieces in 80 seconds in one world, all it can get if it doesn't die), and fails on obsidian: none in 25 minutes of hardmode caves with 5 defense, 8 to 11 deaths. New skills: blasting what the pickaxe can't break, working at a forge that stands there.
- **Obsidian belongs before the Wall.** Drill `glass`: every world of six had 156 to 506 pieces in 19 to 39 places, 8 to 15 of them with ten or more, mostly at rows 500 to 820. Too thin to find blind: one good place per 2,800 blocks of tunnel.
  - `Glaze` (drill `glaze SNAP SECS`, from the gym's `down` saves): the planner makes three buckets (4 to 137 seconds, 2 of 9 worlds had no iron near), goes down to where water and lava lie close together, fills and empties buckets there, to and fro between a pool and a lake it knows. 12 minutes at most: 4 of 15 worlds have 20 pieces (after 3 to 11 minutes), 4 more have 10 to 19; average 10. Not in real games yet (`Glaze=0`).
- **First round of `evolve`** (52811688856, 405 games in 70 minutes): eight changes to the planner's numbers, none better than today's (best +1.2 +-3.5). Deeper search for corrupted land (`Deeper`): +0.7 +-1.8; routes around what hits hard (`Wary`): -3.0 +-2.9. Both off. The baseline now: 50 worms and **29 Destroyers of 72** (21 before the lower box and the walk to its foot).
- **The score showed 11.6 minutes a game standing still** for over 20 seconds, which nobody had seen. Five mistakes of 30 December: a goal down in the caves that moved along with every step; at the edge of the world Hardrock counted a turn every tick and gave up in 0 seconds, again and again; the whole cave marked as searched; to a furnace out of reach "arrived" without being at it; the same for a monster behind a wall. Two local worlds after the fix: 36 and 53 seconds.
- **Standstills, two rounds on the same 72 worlds**: standing about 11.6, then 7.6, then 6.5 minutes a game (most of the rest is the wait in the box). Score 49.9, 51.1, 48.3 (+-3): **no gain**, though my two or three local worlds had promised one. Worms 50, 48, 45, Destroyers 29, 30, 24. Deaths went up with it, 9.2, 10.8, 12.5: a bot that is out and about more dies more. So dying is the brake now, not waiting.
- **`Glaze=420` with `Obsidian=24;Pails=7;Pour=1` in whole games** (52834252761, 100 worlds): 98 won against 95, +2.1 +-2.6 minutes. Of the games whose bag was printed, 13 of 31 had 20 or more obsidian, 0 of 33 without. It ran in only 38 games: those that go straight on to hell skipped it (fixed).
- **`Beyond=1`**: whole games go on past the Wall with the planner (Molten Pickaxe, worm, Destroyer). First local ones: Wall at minute 42 with 24 obsidian in the bag, hellstone fails for lack of dynamite, so now it shops for some; one game blew itself up at home 17 times (`breaking out`, fixed).
- **What armor is worth** (52843241887, 72 after-worlds, adamantite as a gift against molten): score 55.0 against 48.3 (+6.7 +-2.8), 36 Destroyers against 24, 52 worms against 45, 5.7 deaths against 12.5. The first change of the day that moved the score on its own.
- **First whole games past the Wall** (`Beyond=1;Bombard=1;Glaze=420;Obsidian=24;Pails=7;Pour=1`, 52843241854, 72 worlds, 200 minutes, nothing given): 68 beat the Wall (median minute 50), 54 have the Pwnhammer, 23 had 20 obsidian, **none the Molten Pickaxe**. 27.6 deaths after the Wall. All stop at hellstone, some at 55, 58 and 59 of 60.
  - Two mistakes in blasting (`Blow`): with bombs and dynamite in the bag it believed it had thrown one and hadn't; and thrown at the ore the sticks rolled off or fell through the platforms of ruins, 10 to 26 rows too far (28 of 28 in one world). Now it stands on firm ground next to the ore and drops the stick at its feet: 0 of 77 too far. Nine after-worlds, 15 minutes, obsidian and ten sticks given: one Molten Pickaxe (minute 15), four more with 33 to 37 hellstone; before none, best 38.
- **Second round of whole games past the Wall** (52855477569, the same 72 worlds, sticks dropped next to the ore): **15 have the Molten Pickaxe, none before; one of them the Mechanical Worm** (minute 181). Median of the pickaxe: minute 135, best 67; that is 85 minutes after the Wall. 42 deaths after the Wall a game (it goes back to hell from home each time, with 5 to 7 defense). Of the 23 that had 20 obsidian at the Wall and the others not told apart yet.
- **Armor or a bed in hell for the Molten Pickaxe?** (52862168813, 72 after-worlds each, one hour, obsidian and ten sticks given): as it is 22, platinum armor 21, **waking up in hell 43**, both 42. Median minute 40, 47, **13**, 15. The bed it is; platinum armor is worth nothing there. (Known from `Molten` with a bed on 30 December, morning; now with numbers.)
- **`Bunk`** (`Nest`, drill `nest SNAP SECS`): the planner makes the bed from the recipe alone, cobwebs, loom, sawmill, chain, silk, and forty walls, before it goes down. 13 of 15 worlds within 7 minutes, 57 to 346 seconds, no deaths. The hand-written way had managed 1 of 6 (`Carpenter`, it only took cobwebs it happened to have). `Camp` then builds the room as before. `Unbed` takes the bed along after the pickaxe, or every death would lead to hell. In whole games: running.
  - In the first whole games the room never got built: its walls went into the Guide's room, and HellRun goes straight from the bridge to the fight. Now 88 walls instead of 40, and **`Roost`** builds it right after the Wall (it digs ash if blocks are short). Drill `roost SNAP SECS`, bed and walls given: 7 of 12 after-worlds, after 22 to 168 seconds, no deaths in those.
- **Whole games with the bed** (52873297129, 72 worlds, nothing given): 71 beat the Wall, **22 Molten Pickaxes (15 before; may still be luck)**, 1 worm, 41 deaths after the Wall. The Wall comes at minute 60 instead of 50: that is what bed and obsidian cost. 71 made the bed, 36 woke up in hell. With bed **and** 20 obsidian 5 of 7 have the pickaxe, 31 minutes after the Wall; with only one of them 13 of 44; with neither 4 of 20.
  - "No bed" in 16: in all but one of nine looked at, the bedroom stood at the other end of the bridge with the hole from the last trip home. Now `Roost` goes there and mends it.
- **Where the obsidian time goes** (drill `glaze`, the gym's 100 `down` saves): searching deeper brings nothing (`LavaRow` 0, 45, 95: 11, 10, 12 of 100; my idea that lava only lies below a line was no help). Nor do more buckets (3, 5, 7: the same). Buckets are ready after 69 seconds and full 5 seconds later, then it takes 197 seconds to the first lava. Ten minutes instead of seven: 20 of 100 instead of 11. So a faster way down would be worth more than anything else here.
- **Bedroom mended, ten minutes for obsidian** (52882595217, the same 72 worlds): 70 beat the Wall (minute 62), **17 Molten Pickaxes**, no worm, 39 deaths after the Wall. 15, 22 and 17 are the same result; neither the bed nor the longer search has been proven in whole games. 40 woke up in hell, 27 had 20 obsidian, 11 both, and only 2 of those 11 have the pickaxe.
  - Read the nine logs of those with both: **they are out of dynamite.** 0 to 16 sticks left after the Wall, 60 hellstone take 10 to 50. So they go home to buy some (which takes a hole in the bedroom wall, so from then on they wake up at home), and die 40 to 90 times on the way back down, hardly ever in hell. In the drill that promised so much it had ten sticks given on top.
  - Next: buy them before the last way down (`Market.Sticks` 75 with `Beyond`, `Cash=100000`), running on the same worlds.
  - **75 sticks and 10 gold before hell** (52888949744, the same worlds): **28 Molten Pickaxes** against 17 (and 15, 22 before; about two standard errors above their mean), 68 beat the Wall at minute 60 (70 at 62.5): it costs nothing there. The more sticks are left after the Wall, the better: 20 or more 14 of 22, 10 to 19 5 of 14, fewer 9 of 32 (before: nobody had 20). But the median is still only 11 sticks left, so most don't get 75. Kept for `Beyond`.
  - Then nothing: 1 worm out of 28 pickaxes. Median of the pickaxe is minute 144 and the game ends at 200, with 45 deaths after the Wall. Next: what the 28 do after the pickaxe.

### After the Molten Pickaxe: what the 28 did (run 52888949744, read 31 December)

- Median 56 minutes left, 25 deaths an hour, most of them on the surface: Possessed Armor 116, Herpling 48, Armored Skeleton 38.
- **15 of 72 games gave up on the Pwnhammer** right after the Wall (it died, and five minutes don't get it back down) and never went again. Without it there is no altar, so no worm: the planner says "no way to get that" and the game is over without anyone noticing.
- **The one worm was not made.** World 27950 had it in the bag already: any hardmode enemy drops one now and then. So the bot has made none from nothing yet.
- `Fund` looked for ore that only comes with broken altars, with none broken, because it was told three were.

Fixed: `Fund` and the planner go by the altars really broken. New setting `Encore` (off): with the pickaxe made, and so back in hell, it goes for the hammer once more. To be tested on 27881 to 27952 against that run.
- **The rig had no graveyards** (found through a thread Branden sent, 31 December). Seven gravestones within 170 by 125 tiles make one, and there the monsters of the night come by day too. The bot leaves a stone at every death. Going by where it died, 19 of the 68 games past the Wall would have had one on the surface. `Biomes=2` counts them like the game does. It does not explain the deaths in the tests, they had none; the real game is worse than the tests there.
- **Ideas from a guide Branden sent (31 December), checked against the game's code:** sleep in a bed (time and world growth run five times as fast while everyone sleeps): not built. For the wait until dark before the Destroyer, the wait for a Plantera bulb, perhaps for shops at dawn. Jetpack from the Steampunker, who comes after the first mechanical boss. A bed and the Nurse beside Moon Lord. Wrong in it for 1.4.4.9: the Drax or Pickaxe Axe takes one soul of each of the three mechanical bosses, so not right after the Destroyer. In the last three Destroyer runs a kill comes at minute 63, the worm at 42, the walk to the fight at 50 (medians of 137 kills).

- **The Wall's emblem** (from a video Branden sent, "The Ultimate Guide to Surviving Early Hardmode"): the bot sold its Ranger Emblem in 4 of 72 games. `Badge` (off, untested) wears it: 15% more arrow damage.
- **What stops the dying after the pickaxe** (52919840014, 45 worlds, 60 minutes, own gear, only pickaxe and hammer given): 27.6 deaths an hour. Staying out of fights (`Meek` 1 and 2) +0.4 +-1.6 and -0.5 +-1.8, platinum armor -2.1 +-1.9, molten armor -4.6 +-1.6, **Molten Fury -16.5 +-1.7 (11.2 an hour)**. It is the weapon, not the armor. Worms in that run mean nothing: a mistake of the same night counted each altar twice, so only one was broken and there was no mythril or orichalcum. Fixed; run 52921356499 was stopped for it.
- `Arm` (off): a cobalt or palladium repeater (10 or 12 bars) right after the first altar, before the rest of the worm. Three local worlds: made in 268, 541 and 277 seconds, damage 35 to 37.

### A real bow after the first altar: the first Destroyers from nothing (31 December)

- **Drill** (52924233848, 45 worlds, 60 minutes, only pickaxe and hammer given): 0 worms without, **22 with the repeater** (`Arm=900`), 24 with a Molten Fury as a gift. Deaths an hour 28.1, 14.1 (-14.0 +-2.4), 12.1. It is made at minute 8.
- **Whole games from an empty character** (52924233939, 72 worlds, 200 minutes): 27 and 29 Molten Pickaxes, so the same as before (28). Self-made worms 0 before, 3 with `Encore` alone (altars counted right), **9 with `Arm` and `Badge` as well**. **Four games killed the Destroyer**, two in each arm, at minutes 132 to 181: 27881, 27938, 27902, 27907. First times ever with nothing given. Deaths an hour after the pickaxe 25.1, 23.9, 18.7.
- `Encore` itself fetched the hammer in only 2 games; most still give up after ten minutes. All three are on now; they only matter past the Wall.
- What the other 20 with a pickaxe lack: 8 have the hardmode anvil and miss only souls or chunks, 5 have no hammer, 7 never got two altars.
- `Meat` (off): six chunks before hell (`Butcher`). Three local worlds: enough after 233 and 305 seconds, none in 480 in the third. In test with 27881 to 27952.
- **Chunks before hell** (52932702517, `Meat=8`, 72 worlds): 10 worms and 4 Destroyers against 9 and 2, but the Wall falls at minute 72 instead of 60 and 3 fewer get the pickaxe. Within luck: off. Of those with the anvil 10 of 11 get the worm, 9 of 16 without, so chunks do matter; a cheaper way to them would pay.
- **Graveyards** (same run): one came up in 35 of 72 games and did no harm: 68 beat the Wall, 7 worms and 2 lucky ones, 17.6 deaths an hour after the pickaxe against 18.7. The rig has them for good now (`Biomes=2`), as in the real game. Nothing to build.
- **Averages** (`Census`, `tools/census.py`, an idea of Branden's): every test game writes down life, bag, armor, money, people and the bridge at 14 steps and every ten minutes. After each test on GitHub the medians of arm `b` go into `data/census.json`, `docs/AVERAGES.md` and `Typical.cs`, and the practice starts give out exactly that, with the bridge where it usually stands. So always name the unchanged arm `b`, and play far runs as `all 200 far`.


### Other bots (looked up 31 December, an idea of Branden's: AltoClef has Baritone)

- There is no Baritone for Terraria to build on. `Gystre/Terraritone` (2020, 1.3.5) only walks and jumps, no digging; its author gave up on it.
- **`Reisenbug/TerraBlind`** (MIT, so code may be used with its notice): language model on top, game code below. Interesting: `Jev/Fight/Dodge.cs`, `BossBook.cs`, `docs/DODGE_RULES.md` (which hand-written dodge rules were worth keeping). Its 14 minute Wall was one fixed seed with invincibility and spawns off.
- **`CyberZHG/AutoTerraMod`** (no licence: read, don't copy): NPC bots with goals up to Moon Lord. Ideas: `BossReadiness` (is it ready? damage a second against how long it survives, corrected by its own lost fights), `BossRituals` (how each boss is called), `ProgressionGoals` (gear per step).
- `DailySleepy/AiTerra` (CC BY-NC-SA: read, don't copy), `Sprxxx/terrabot` (no licence; README says up to the Eye, its code goes on to Skeletron and the Wall, both marked "not yet measured" in its PLAN.md; draws only every 16th frame to run 27 times as fast on a normal computer), `2Lomi/terraria-tas` (MIT, frame advance and save states, but for 1.4.6.1).
- None of them claims whole runs past the Wall on random worlds without help, as far as their pages say.
- **Read in their code** (the parts on fights, progress, movement and speed, not all of the 380,000 lines):
  - AutoTerraMod, `BossReadiness`: seconds to kill = boss life / (damage after half its defense x shots a second x 0.75 that hit), and less once the arrows run out. Seconds alive = (life + potions the cooldown allows) / (half a hit a second x damage after defense). Ready when alive is 1 to 2 times the kill. Corrected by its own past fights. **To build for Prime and the Twins.**
  - AutoTerraMod, order after the Wall: 3 altars, repeater, mythril anvil, next repeater, next armor; a bow of the next kind before the boss if it is short of damage, armor if it is short of life. An arena of platforms 121 wide, 55 rows up, on a rope, only from the first mechanical boss on. Its fights are simple: stand off, shoot, step aside when a boss faster than 9 comes straight at it within 30 ticks.
  - TerraBlind, `BossBook`: the Twins aim a charge at where you were when it began, so change direction both ways at that moment. Spazmatism first, 40 tiles away, below half life never near it (fire). Retinazer's ram hurts, not its laser. Plantera: circle at 40 tiles until half life, then distance; the tentacles count.
  - TerraBlind, `tests/Forecast`: predicts by running the game's own `Player.Update` on a copy of the player, 120 ticks ahead, instead of a rewrite of the physics. Checked tick by tick against the real one. Worth it where `Ghost` is wrong (wings, bottles). MIT.
  - TerraBlind, `NavigationGrapple.PlanFallCatch`: hook as a safety net in a fall. We have that (`LifeLine`).
  - Sprxxx: unholy arrows go through several parts of the Wall, 41.6 damage an arrow against 10.1 for wooden ones. Matters for the Destroyer too, whose pieces share one life, if dynamite is short; jester's arrows do the same and the bot carries about 48.
  - Sprxxx, fast mode: skips drawing (`SuppressDraw`). Our slider already plays many ticks per picture, which comes to the same. Nothing to gain.

- **`Readiness` and `MechFight`** (31 December, first version, only in the drill `mech SNAP twins|prime GEAR TRIALS`): the Twins and Prime with a Hallowed Repeater and 900 unholy arrows from the Eye's runway. 0 of 9: dead after 9 to 21 seconds with 2 to 14% of its life gone, own armor or adamantite. `Readiness` had said so: it needs 173 to 247 seconds and would live 51 to 73, "ready" 0.2 to 0.3. In truth it lived a third of that, so `Taken` is too kind for them. The lesson: these two are not a matter of turning at the right moment. Three times the damage or a way not to be hit at all (as the box and dynamite were for the Destroyer). Next: dynamite on Prime, who hovers over one; wings; a place they can't reach.
- How the others learn: not one of them is trained. TerraBlind has a small experiment with learning to jump (PPO, 32,768 steps), not in the mod; the rest is written by hand, or a language model decides while it plays. First to last commit: TerraBlind 8 months (3,957 commits), AutoTerraMod 11 months (501), Sprxxx 1 week (411), AiTerra 3 weeks (48, from TerraBlind's code). Ours: since 25 December.
- **`brain/`: a network teaches itself the Twins** (31 December). `twins.c` plays the fight by the game's rules (NPC.cs), with other gear in every fight; `learn.py` is PPO; the workflow `brain` runs a round of 5 hours, 3 learners, every 6 hours, and keeps a net only if it does better in the same exam. `brain/PROGRESS.md`. Check so far: the hand-written way lives 14 (own armor) to 26 seconds (adamantite) in the copy and 9 to 21 in the real game, so the copy is a little too kind. After 6 minutes the net lived 25 to 130 seconds and took 8 to 47% of their life, by hand 14 to 44 seconds and 5 to 24%. NOT yet: fight for fight against the real game, and the net in the mod. Different from the first network (30 million fights, stuck at 86%): that one was up against looking ahead 1.5 seconds, which is enough for small enemies; this fight lasts minutes.

## Nothing to do (31 December, nightly run)

- **`Basket`**: in 30 of 144 whole games past the Wall (52932702517) the bot stood at the shop with "nothing to do" until the end, 17 minutes a game. Buying the sticks made the plan anew without the errand, while its shopping list stayed open. Local check on world 27941: 49 of 110 minutes frozen with `Basket=0`, none with 1, Molten Pickaxe at minute 56.
- 100 new worlds, whole games of 200 minutes (52944012954, 28001 to 28100), old against new: Wall 95 : 95, Pwnhammer 85 : 84, **Molten Pickaxe 44 : 57** (2.1 standard errors), **worm 6 : 15** (2.7), Destroyer 1 : 6 (1.9). 26 games frozen for over five minutes : 1. In those 26 worlds 0 : 16 pickaxes, 0 : 5 worms, 0 : 3 Destroyers; in the other 74 44 : 41, 6 : 10, 1 : 3, which is luck. More deaths a game (39.9 : 48.0) only because it moves; per hour of moving after the Wall 23.1 : 22.9. **On.**
- So whole-game numbers past the Wall from before this fix (`Beyond`, `Arm`, `Meat`, `Bunk`) all have about a fifth of their games lost to this. A verdict of "within luck" there may be worth a second look.
- **Games repeat exactly only up to the Wall.** In all 95 worlds that beat it the two arms went apart before the first trip to the shop, so before the setting could matter; in the nine looked at, on the way to the Pwnhammer. **Found and fixed on 31 December, see "Games repeat past the Wall".** Runs before that have more noise past the Wall.
- `night/far.py DIR A B` compares two sets of such games: how many got how far, and who froze.
- **The bot as a second character in single player** (`Buddy.cs`, 31 December): during its turn `Main.myPlayer`, mouse, keys, open windows, shop and held item are its own, then all is put back. Also for its projectiles, and hostile shots get a second look with it as "me". `Buddy.Me` is the player the bot steers and has to be used instead of `Main.LocalPlayer` everywhere in `Core/`. Drill `buddy SECS`: two worlds, 45 minutes, bridge built on both, no errors. Without a second character two games were the same line for line. Achievements the bot earns count for the person, and its recipes and shop share the game's lists.
- **`Nap=1`, on**: sleeps in the closed sky box until dark, with a bed along (run 52949033203, 72 worlds, drill `nap`, worm, dynamite and bed given, from the late morning): 46 won against 45, median end of a won fight 213 s against 615 s, all 40 that slept won. In whole games it often has no bed along by then, so the gain there is smaller and not measured.
- **`Crate=15`, on**: chests in sight during `Chop`, `DirtRun` and `Walk` up top (run 52953622572, worlds 28101 to 28220): 51 chests in 41 of 120 games. Won 115 of 120 against 113 of 119, both won -0.2 +-1.4 minutes, 1.95 deaths against 2.27: luck. Kept, since the oversight is gone and nothing is worse.
- **Duels** (`Duel.cs`, drill `duel K,K`): Branden against the bot at its weak spots, by turns in a body of its own (`Buddy.Host`), the land copied before and put back after. The bot's own tries so far, few, so only a hint: down to hell 1 of 5 within the time then given (5 to 8 minutes; two choked in sand near the surface, one lava at 98%), five flags 2 of 2 (2:11, 2:25), through hell 300 blocks 1 of 3 in four minutes (it climbs out of hell instead), Twins 40% of their life in 49 s, **Prime 77% in 2:45**. Holding out in hell for three minutes was no weakness (4 of 4) and went.
- **The arena decides more than the fight**: on a finished platform of three floors, 190 long, with adamantite, `MechFight` took 40% off the Twins and 77% off Prime, where it had been 2 to 14% on the short runway it built itself. One try each. Next: a long arena in the drill `mech`, 72 fights.
- **First Skeletron Prime kills** (31 December, challenge arena, bot alone, gear given): 4 of 48 with the Hallowed Repeater, 1 of 8 with the Stormbow, 0 of 8 with the Megashark. Average share of its life gone 51 to 61% (Megashark 36%). Twins 30 to 39%, never won. Floors 9, 6 or 5 blocks apart make no difference that shows.
- **`Route` again, through hell** (Branden: "the bot builds up through the platforms in hell buildings while I just grapple to each platform and jump up"): run 52966877616, 216 pairs, drill `cross 3`: made it 111 without, 97 with, 9.2 +-5.0 s slower. So planning with the hook as it is now is not the answer. The waste is real: 36 of at most 240 seconds go to stacking blocks. Next: a move of its own, hook the platform overhead and go up through it.
- Water cave (drill `cross TRIES 5`): 4 of 9 through within three minutes, one drowned.
- Arena 400 wide, seven floors, holy arrows: Prime 5 of 24 (repeater 2 of 12, 72% of its life on average; Stormbow 3 of 12, 64%), Twins 0 of 24 (35 and 40%). Before, 190 wide, four floors, unholy: 1 of 16 (52%).
- **`Rungs`** (Branden's way up a building: hook the platform overhead, jump up through it). Drill `tower GAP`, six floors: 9.1 s against 18.0 at 10 blocks, 6.6 against 10.6 at 8, 6.4 against 10.2 at 7, no blocks used. The jump off the line only comes once the pull is over (speed exactly 0). Through hell, 72 worlds, 216 pairs: 116 made it against 112, -4.2 +-4.8 s, stacking 37 s against 39: right direction, not proven, and most of the stacking there is not under platforms. Whole games on 28293 to 28412 (run 52969207553) decide.
- Five arenas for the challenges (platforms, healing, railroad, speedway, everything), 600 long. Hearts from statues are candy canes and apples over Christmas (1734, 1867). One or two tries each only: no word on which suits the bot; it doesn't use the carts.
- **`Rungs` in whole games** (run 52969207553, worlds 28293 to 28412): won 116 of 120 both, both won +1.1 +-0.9 minutes, all +1.9 +-1.2. No gain, rather a loss, so off. Fast on a tower, but buildings are a small part of a run.
- **`Lungs`** (Branden crossed the water cave in 13 s, the bot took 74: 28 blocks from the flag it said "low on air" with three quarters of a breath left, and went back). `NeedsAir` turned round at 75% whatever lay ahead. 1: goes on while the air lasts for the way ahead, turns at half if it knows no way out, no digging up while there is a way, and no more than two hook throws that end under water (it drowned after fifteen, three blocks below the air). Drill `cross 4 5`, 22 tries: 11 through in 168 s (middle one) before, 16 in 79 s after, drowned 5 and 6. `2`: the planner counts life as air too: 12 of 22, may be luck. 72 worlds and whole games on 28485 to 28604 decide.
- **Recordings of challenges** (`Tape.cs`): `TerraBot duels/<time> <challenge> YOU try N.csv` and `... BOT.csv` in the save folder, the land as `.txt.gz`, a line a turn in `summary.txt`. For learning from Branden where he wins. He makes mistakes too and doesn't want those copied: take what was faster, not all he did. Never into the repository.
- **`Lungs=1`, on since 0.26.15**: drill `cross` in water caves, run 52975960316, worlds 28413 to 28484, 243 tries an arm: through 125 without, 172 with 1, 167 with 2; median of those through 152, 100, 94 s; -73 +-9 s and -71 +-10 s; drowned 48, 60, 47 (it goes in more often). Whole games, run 52975960321, worlds 28485 to 28604: won 113, 118, 117 of 120, minutes equal (both won -0.0 +-2.4), deaths 1.98, 1.82, 2.37. So 1. Clear for water, nothing measurable for a run. The drowning itself is still open.
- **Own fights** (`Own.cs`, `UI/Picker.cs`, drill `own NAME:n,.../... armor weapons`): any enemy, any gear. One try each, 400 life: Eye, King Slime, Queen Bee, Brain, Eater, Deerclops beaten with Shroomite or Vortex; Plantera 42%, Twins 58%, Queen Slime 54%, Destroyer 14%; Golem, Cultist, Moon Lord, Fishron, Empress next to nothing: it has no plan for them (Golem's body can't be hurt before its head).
- **Review list**: `TerraBot-review.txt` in his save folder, a line starting with OPEN for each challenge he won with the same gear, with the stamp of the recording in `TerraBot duels/`. Look through the open ones, learn, then write DONE. Never upload it.
- **"Through hell" was not through hell** (Branden got 93% of the way, the bot 46%; his recording shows it 265 blocks up in the caves). The challenge and the drill `cross N 2` gave it `ColumnGoal`, whose estimate pays 12 a block for climbing to the surface. With `CaveGoal` at its own row (`Below=1`), same 24 crossings on 6 worlds: 23 there against 15, median about 80 s, never higher than its start. **So the numbers of `Route` and `Rungs` "through hell" (111, 97, 116 of 216) were mostly climbing in caves: measure those two again.** Real runs cross hell with `HellRun`, not touched.
- **`Puddle`** (in test, run of 31 Dec, worlds 28605 to 28724, arms b and p): `Player.lavaWet` is only true when the middle of the body is in the liquid, so a film of lava on the floor burns 80 every 40 ticks and the bot doesn't know. In that recording it stood still in one until it was dead. In a made-up pit 5 wide it got out either way, so the standing still itself is not yet explained (planner: `nodes=1`).
- Challenge bug: `Own.mine` kept the old boss's slot after a restart, a zombie in that slot counted as the boss (drill `own again`: 6 of 6 now).
- **The network against the real Twins** (`Brain.cs`, `Bosses/NetFight.cs`, drill `net GEAR FIGHTS [hand]`, 31 December). Trained only in the practice copy (`brain/twins.c`), 0.74 million fights, about 5 hours on three free machines. In the real game (rig): adamantite and wings 11 of 12 won in about 155 s, hallowed and wings 8 of 8, adamantite without wings 0 of 6 (39% of their life on average), hallowed without 0 of 4 (43%). Written by hand, adamantite and wings: 0 of 6 (32%). First Twins the bot has ever beaten. So a fast exact copy plus self-teaching carries over to the game, and **wings decide**: put them on the route before the mechanical bosses. The arena was 200 wide, three floors nine apart, as in practice.
- Learners now send their net and curve every ten minutes to the branches `brain-live-1..3`; `brain/history.csv` keeps all rounds. Round 2 practises more without wings and with weak ones (`mix()` in twins.c).
- **`Puddle` in whole games** (run 52986771635, worlds 28605 to 28724): won 119 of 120 without, 116 of 119 with; both won -2.3 +-1.2 minutes, all -1.4 +-1.3; deaths 2.21, 2.07. Within luck, so off. In made-up pits and a shaft two wide and 17 deep with a film of lava on the floor the bot survived either way: the standing still from Branden's recording is not reproduced.
- In test: `Rungs` and `Route` through hell again, now that the drill stays in hell (tests2, worlds 28725 to 28796, arms o, r, t).
- **`Rungs` and `Route` really through hell** (run 52991531343, worlds 28725 to 28796, 288 crossings an arm): there 270, 272, 268; median 95, 89, 89 s; both there -2.1 +-2.8 s and -4.1 +-2.8 s; died 14, 15, 17. Within luck. So Branden's way up has now had its fair test: right on a tower, no difference over 300 blocks of hell. Both stay off.
- **A hook before hell**: of 239 games (runs 52975960321, 52986771635, arm b) 145 had one when first in hell. Without: 2.14 deaths, 92 of 94 won, median 40.0 minutes; with: 2.08, 144 of 145, 42.8. No sign that it matters up to the Wall (not a fair comparison: who finds gems has been in the caves longer). `Grip=5` (up to five more minutes for one) in test, worlds 28797 to 28916, arm g; `Dip=7` arm d.
- **`Dip`** (Branden's screenshot: a life crystal under five blocks of water, walked past): anything with water over it was left out. Drill `dip DEPTH [h]`: at 4 and 7 deep taken 8 of 8 times and alive, at 10 one of four drowned, at 13 three of four. So 7.
- **Prices** (`Worth.cs`, `data/items.csv`, drill `worth`): minutes into a run and minutes of work for 3400 items, from recipes, drops, shops and a list of what lies about. `Worth.Now(item)` and `Worth.At(item, step)` give a million for what is impossible at that stage. Money at 35 copper a second makes the Minishark dear, which it is for the bot. Steps after the Wall are guesses.
- **What kills it** (240 games, `tools/killers.py`): lava 38, The Hungry 37, Wall Creeper 30, Antlion Charger 20, Hellbat 16, Bone Serpent 15, burning 15, Demon Sickle 14, falls 12, drowning 12, sand 11, of 324.
- **Stages** (`Stages.cs`, `UI/Ladder.cs`, `data/stages.csv`, Branden's idea): nine stages, for each what is possible and its net cost: minutes of work less minutes saved until there is something better. Weapons: life of the bosses ahead over damage a second, three tries each. Armor: a point of defense saves 0.05 to 1.1 minutes, most right after the Wall, where the bot dies 25 times with 6 defense. Hook measured (81 to 177 s a game), wings from the network's fights. The rest guessed. First answers: hook, Hermes Boots, Magic Mirror and an evil bow before hell; Stormbow or any repeater, a cobalt pickaxe and a cobalt helmet right after the Wall; wings before the mechanical bosses. Next: use it in the planner and as input for a network that chooses what to do next.
- Prime's rules for the fast copy are read (`NPC.cs` aiStyle 32 to 36; bombs, projectile 102, burst on platforms, 40 damage in 128 pixels; laser 100, 25 damage). Not written yet.
- **`Blasts`** (Branden's screenshot: twelve bombs at the same spot, 33 pieces of hellstone before and after each). `FirmGoal` counted a place as good within five blocks of the ore; a bomb takes a circle of less than 4 round its upper left corner (dynamite 7). And after two duds it put the ore on the skip list but kept it as the target. `Blast.cs`: the game's exact circle, stands where it takes most, nowhere with lava on the rim above the feet, a spot that took nothing is never used again, 3 s for the lava to settle. Every broken piece of hellstone leaves lava, so what it can't reach standing dry is left. Drill `blast BOMBS STICKS`, five minutes, hellstone given up by the rock: before, 6 worlds: 28 bombs, 28 pieces, 21 in the bag; after, 12 worlds: 40 bombs, 308 pieces, 135 in the bag, 2 deaths in lava (before none). Whole games past the Wall in test (tests2, worlds 28917 to 28988, b without, n with).
- **`Bother`** (Branden: it stood shooting at an Armored Skeleton its bow hardly scratched): who takes longer than so many seconds to kill isn't stopped for, unless it is within three blocks. In test at 6, arm m in both runs.
- The tests run 52994710737 hung on GitHub for over an hour; the same games run normally here. Cancelled and started again.
- **Weapon test** (`arms FROM TO`, real game): 426 weapons at 10, 30, 60 blocks and from below, `data/arms.csv`. 158 show no damage, many because they need touching or special use: don't read those as useless.
- **The board game** (`brain/run.py`): a whole run as choices (181 items, 11 bosses, altars, hearts, sleep). Odds against the Twins fitted to 72 sets of the network's practice fights; other bosses after the Wall are guesses, and so are the savings of moving items. From nothing it learned nothing (0 wins, 9000 runs). After copying two hand-written plans (280 minutes) seven minutes of learning gave 245 (`run.pt`, SKILL=1: perfect play after the Wall). At SKILL=6, today's bot, no hand-written plan ends within 600 minutes.
- **Next: one network for moving** with any set of moving items (hooks, boots, wings, dashes, mounts) from A to B in random ground. Gives the bot its travel and dodging, and the board game a measured saving for every item instead of a guess.
- **The mover, begun** (`brain/move.c`, `movelearn.py`, workflow `move` every 6 hours, two learners): a copy of the player's body on the ground of eight generated worlds (drill `land`), random sets of boots, hooks, wings, cloud jumps, balloons, dashes. Checked with `body` (random keys in the real game) and `brain/body.py`: on foot the middle error after two seconds is 0.0 pixels, 3% off by a quarter block after half a second; hooks fly and pull with the right speed and timing. Not in it: enemies, digging, building, ropes, mounts. Rough: slopes, webs, wings (33% off after half a second).
  After five minutes of learning on this machine, on worlds it never saw (share of trips finished): on foot 29%, Amethyst Hook 55%, Ivy Whip 67%, wings 73%, everything 84%. It wasn't told what a hook is for. Too early to price items with: boots show no gain yet.
- Found on the way: whatever a network did, the bot's lava guard and "let go of the hook" rule still changed its keys (`BotPlayer.SetControls`). Now an `IRaw` job's keys go in as they are.
- **`Blasts` and `Bother` past the Wall** (53005390606, worlds 28917 to 28988, 180 minutes; b old bombs, n new, m new and `Bother=6`; 68, 71 and 72 games came back): Wall beaten 66, 69, 70. Pickaxe 37, 39, 36. Deaths in lava while blasting 19, 13, 7. Bombs that took nothing: 8 of 484 and 14 of 517. Anvil 9, 15, 6; worm **12, 5, 5**; Destroyer dead 3, 2, 0. So the bug is gone and lava kills less, but whole games get no further, and the fewer worms are either luck or something to look at. `Bother` shows no gain: stays off until the run to the Wall (53005390521) says otherwise.
- **The mover in the real game** (`Mover.cs`, drill `go GEAR TRIPS`, world 28996, 100 random trips each, no enemies): 30, 49 and 75 there on foot, with the Amethyst Hook and with boots and wings; practice said 29, 55 and 74. So what it learns in the copy holds. Page of the networks: "Movement" (`Moves.cs`, `Duel.Travel`, drill `watch GEAR TIMES`).
- **Dip, Grip, Bother** (53005390521, worlds 28797 to 28916, 120 games each; b 117 won, 2.27 deaths): `Dip=7` 116 won, 2.08 deaths, games both won -2.6 +-1.3 minutes, all -1.0 +-1.6: on, since crystals under water are no longer passed by and nothing is worse. `Grip=5` (no hell without a hook) 117 won, +1.3 +-1.7: no gain, off. `Bother=6` 115 won, -1.2 +-2.7: no gain here or past the Wall, off.
- **The mover digs** (31 December): hands as a fifth choice (dig left, right, up, down; a block under the feet), game's pick damage, liquid beside a dug tile runs in, ground kinds 8 (soft) and 9 (can't or mustn't). The way to the goal is now measured in time, digging included, so nothing is out of reach. The old net got the new choice without losing what it knew (`load`). After 7 more minutes of learning, real game (drill `go`, world 28996, 100 trips): nothing 43 (practice 40), iron pickaxe 69 (61), molten pickaxe, boots, hook 65 (68). Most deaths: lava and falls. The exam after learning read freed memory: fixed; the first long run (53012424276) was cancelled for it.
- **The worms after the new bombs** (53005390606): of the games with an altar 12 of 16 made the worm with the old bombs, 10 of 37 with the new. No cause found in the logs; found on the way: a far Hellforge counted as the furnace for a Lead Bar, but the making refused to go there: one game stood still for an hour (`Quest.Next`, fixed). Old against new bombs again on 120 new worlds (tests2, 29031 to 29150, `b` new, `o` old).
- **The board game at the bot's real speed** (`SKILL=0`, `data/steps.csv`): time a step really takes after the Wall, from 211 test games, those cut off counted (Kaplan-Meier). Half of the games need 99 minutes for the Molten Pickaxe (computed: 7), 54 more for the first altar (5), 4 for the repeater (1.6), about 120 for the worm (10). Corrected: cobalt needs pick 100 and so the Molten Pickaxe. Moon Lord on paper, typical run: today's order (Destroyer without armor, hand-written) 2524 minutes and only 69% within 3000; best simple plan 1115; learned in 7 minutes 926 (`brain/run_real.pt`). Its order: pickaxe, altars, all cobalt armor, hook, a better bow, then the Destroyer. Twice as fast: pickaxe -45 minutes, altars -29, everything after the altars -134. Bosses after the Twins are guesses, so trust the order up to the Destroyer, not the total.

## Games repeat past the Wall (31 December, from the cockpit)

- **Why they didn't**: when the Wall dies the game turns the world to hardmode on a background thread (`WorldGen.smCallBack`), with the same dice the running game uses. World 28005 twice with `TB_PRINT`: equal for 164,004 ticks, the liquids part 52 ticks after the Wall's death, the dice 14 ticks later.
- **From the cockpit** (new order `hard`): at the real game's pace it takes 404 ticks, 7 seconds. In the rig, where ticks fly by, 5,850 in one run and 10,868 in the next, 98 and 181 seconds of game. An altar broken in that time doesn't count; otherwise it is noise, the same for every arm, so no earlier verdict turns round because of it.
- **Fixed in the rig only**: converted in one piece at the end of the tick in which the Wall dies. Two worlds, two copies each, with the machine loaded differently: 28005 the same in all 288,000 ticks, 28009 in all 270,000, 35 and 28 minutes past the Wall. The real game is not touched.
- So past the Wall, too, arms are now equal until the setting matters for the first time, and games in which it never comes up drop out of the comparison. After that they part as before.
- **Old against new bombs again, past the Wall** (53027032732, worlds 29031 to 29150, 120 games each, new : old): Wall 113:116, pickaxe 77:69, altar 45:38, repeater 40:32, anvil 30:20, worm 21:11, Destroyer begun 15:4, dead 11:3. Deaths in lava while blasting 12:37. So the fewer worms in the run before were luck, and `Blasts` stays. This run is from before games repeated past the Wall.
- **The mover against the old legs** (drill `go KIT TRIPS [old]`, world 28996, the same 150 random trips, no enemies, there/dead). Nothing: old 29/5, network 70/20. Iron pickaxe: 129/0, network 104/23. Molten pickaxe, boots, hook: 115/2, network 125/20 (blocks a second 7.5 and 9.8). Molten pickaxe, boots, whip: 140/0, network 108/24. So the old legs stay in real runs: the network is faster but dies on one trip in seven.
- **What it died of**: lava three times in four, in the real game also spikes, thorns and rolling cactus, which the practice ground did not have (now kinds 10 and 11, 45 life a touch), thin lava taken for air, and lava seen only every three seconds. Now steps near lava count nine times in the way, death costs three instead of one, lava runs down into what is dug. 13 minutes of learning after that: practice 87% with molten pickaxe, boots, hook (80), deaths 10% (15). Real deaths are still higher than in practice (13% against 10%), mostly at the lava sea above hell.
- Sunk, Martyr, Stubborn (another session's, 53038640401, 100 games each, all on : all off): pickaxe 71:69, altar 44:38, worm 21:16, Destroyer dead 8:6. May be luck, nothing worse.

## The Pwnhammer in the lava (31 December, evening)

- **What stopped the runs**: of 23 games past the Wall that ended without the goal and with time left, 16 had no Pwnhammer. Of 39 hammers never picked up in 305 games, 32 lay under four rows of lava or more; the bot hopped about over them for ten minutes. Why it lies there: the game builds a box of bricks round what the Wall drops, and the stick that kills the Wall blows it open. Left in the box or on the bridge, 90 of 92 were picked up.
- **A shaft of blocks down through the lava does not work**: 1.4.4 refuses any solid block in a tile with lava (`Player.PlaceThing_Tiles_CheckLavaBlocking`). First version, thrown away. The same goes for "filling up the lava" in `Molten`.
- **`Sunk=3`** (three rows or more): things come to whoever is within 42 pixels, through rock as well. Its own search over the tiles finds a tunnel under or beside the lake, never next to lava, and the legs follow it in pieces. **`Martyr=1`**: no tunnel, so it jumps in; in Classic the bag stays when it dies. Only on Classic and Journey characters. Dive first and tunnel second was worse (12 of 25 against 17), so tunnel first.
- **`Stubborn=1`** (`Again`): at the end of the list the run was over for good: fight lost, killed on the way with the worm in the bag, no hammer. Now it goes again for what is missing until the Destroyer is dead.
- Drill `sunk SNAP TRIALS SECS`, 25 tries on five worlds: old 16, new 18, but where both got it often much quicker (264 : 87 seconds, 145 : 23).
- **100 worlds, 200 minutes** (53038640401, 29151 to 29250), old : new: Wall 99 : 99, **hammer 79 : 90** (12 only new, 1 only old, 3.1 standard errors), pickaxe 69 : 70, worm 16 : 21 (7 and 2), Destroyer 6 : 8 (3 and 1), deaths 46.9 : 48.2. All nine dives in the arm without `Stubborn` and all seven with it brought the hammer. Worms and Destroyers may be luck. **All three on**, in 0.26.26.
- `Stubborn` came up in 4 of the games: one of them killed the Destroyer on the second go. **`Stubborn=2`** (off, not tested over many games): without a hammer it only goes for that and leaves the bed in hell. World 29212: seven goes instead of four, still none: 50 rows of lava with a second lake beside it.
- Next: from the pickaxe to the worm. 70 of 100 have the pickaxe (median minute 117), 21 the worm (161).
- **The mover on real trips** (`Wheel.cs`, setting `Wheel`, 31 December evening, his wish): the planner still finds the way; on a stretch of at least two seconds without lava, spikes, enemies, water and much digging the network runs to a place further along, and hands back when one of those turns up, at a deep fall, or when it is slower than the planner expected. Drill `go KIT 150 old`, without : with, there (dead): iron pickaxe 129 (0) : 133 (0), molten pickaxe, boots, hook 127 (0) : 128 (1), with the whip 136 (0) : 137 (0). Where it drives it takes about half the expected time, but that is a small part of the way: 75 to 130 s saved in 150 trips. Its map is drawn on another thread. Whole games in test: 29251 to 29370 to the Wall, 29371 to 29470 past it, b without, w with.
- **Lava lessons**: from the next round on a third of the mover's practice trips begin or end beside lava (`lesson` in `start`).
- **What kills it, 100 games past the Wall** (53038640401, arm b): 201 deaths before the Wall died, 4623 after, 46 a game: Possessed Armor 11%, Armored Skeleton 9%, Dune Splicer 5%, Flaming Arrow 4%, Herpling 4%, burning 4%, then Wraith, Chaos Elemental, Floaty Gross, Illuminant Bat 3% each.
- **Monsters for the mover** (`brain/foes.h`, 31 December evening, his wish: train on what kills it most). 19 kinds in seven ways of moving (walks, hops, bat, ghost, worm, archer, caster), the game's life, damage and armor give or take a quarter, up to four at a time in 60% of the trips; it shoots by itself when the hands are free, drinks at 40% life. Simplified: no jumps through space, worms only the head, fixed hit rate. The old net got eyes for them without losing anything (`load`, `Mover.Wider`). After 14 minutes here: caves 82% there, 14% dead (79, 15), past the Wall with today's armor 75%, 23% (72, 25), with 30 defense 87%, 13% (82, 16). Real game, hardmode, molten armor, 80 trips (`go 261 80 mobs [old]`): network 65 there, 9 dead, 8.9 blocks a second; the whole bot of today 64, 4 dead, 7.1. Three deaths each by Dungeon Guardians, the drill's own fault.
- **Plain travel practice had levelled off**: two more hours on GitHub (53055498226, cancelled) gave nothing over the net it began with. New round with monsters and lava lessons, learner 2 looks twice as far ahead (`GAM` 0.995).
- **`Wheel` to the Wall, first try** (53065182684, worlds 29251 to 29370, 120 games each): 117 won against 119, games both won -0.8 +-2.3 minutes, all +0.1 +-2.5, deaths 2.32 against 2.19. No gain: 49 stretches a game, by its own count 30 s saved, since most of the way is digging, which stays with the old legs. 15 deaths by falling against 2: it ran over edges and handed over in the air. Now it hands back before a drop of more than 20 rows and steers back when it is just over the edge; 2 games and 150 trips without a deadly fall. Again in test: 29471 to 29590.
- **`Wheel` to the Wall, second try, with the edges fixed** (53069932648, worlds 29471 to 29590, 120 games each): 114 won against 116, games both won +3.3 +-2.9 minutes, all +5.7 +-3.2, deaths 2.51 against 2.33, falls 11 against 10. The falls are fixed, but it is not faster, rather slower, though by its own count it saves 29 s a game. Off on the way to the Wall. Two tests, 240 games each: no gain to be had there, the way is mostly digging.
- **`Wheel` past the Wall** (53065182776, first version): hit the two hours of the workflow, 66 games of b and 12 of w came back, too few to say. GitHub was slow; 200 games of 180 minutes are too many on such a night: at most 150, and with the arms mixed.
- **The mover made as easy to learn as the Twins** (31 December, 11:30 PM, his wish). The Twins' network had a few plain numbers and one clear task; the mover had a picture of 621 tiles. Added to it: how far to ground and to lava sixteen ways, how deep seven columns go and what waits there, how much nearer the goal is from 25 places round about, when and how near each monster will come. And after a death, half of the time, it goes back two to four seconds and tries again (`replays`). Four learners, one difference each: 1 only the new eyes, 2 with replays, 3 and looking further ahead (`GAM` 0.995), 4 monsters in 90% of the trips. They begin with learner 1 of the monster round (53068573649, cancelled after 3 h 50): exam on unseen worlds, dead, before : after: caves 14:8%, past the Wall with today's armor 24:19%, with 30 defense 16:11%.
  Checked first: game and copy see the same at the start of 150 trips (mean difference 0.004 to 0.018). Same world and gear without monsters: dead 14% in the game, 10% in the copy. Of 21 deaths 8 to 10 lava, 5 spikes and thorns, 5 falls of 47 to 90 rows at full life. One thing was wrong in the copy: a hook caught and let go in the same moment ended a fall, in the game it doesn't. Fixed, round started again.
- **The plain eyes helped, in the game too** (1 January, 3:30 AM; learner 1 of 53094982030 after 3 h 40). World 28996, molten pickaxe, boots, hook, 150 trips: 135 there, 9 dead (120 and 21 the evening before; old legs 115 to 127, 0 to 2 dead). With hardmode monsters, 28996 and 28995, 80 trips each: 69 and 67 there, 7 and 7 dead; the whole bot of today 64 and 67, 4 and 1 dead. The picture of 621 tiles is still used: hidden, deaths nearly double. Retrying deaths, looking further ahead and more monsters gave nothing to see.
- **Why the Twins were learned in four hours and this wasn't** (Branden's question): they had one narrow job that their gear could do (97% with wings, 0% without). Same here: everything on, 100% of the trips; on foot 35%. After the Wall, one net, by gear (there, dead): 5 defense and no hook 60%, 26%; with a hook 85%, 13%; molten armor 88%, 9%; 40 defense 92%, 5%; and wings 94%, 4%.
- **What the bot really wears after the Wall** (99 games, 53038640401): median 5 defense when the Wall dies and still 5 at the worm, 40% without a hook, 45% boots, 280 life. Armor and a hook for everybody is the next thing to try in the route.
- **A specialist, and a team** (workflow `move` from the next round): learners 1 to 5 practise one network together (each five minutes the middle of all five), for after the Wall only, with that gear up to good armor (`after` in move.c, `SPECIAL=1`, kept in `move_hard.pt`, results `moves_hard.csv`); 6 the same alone, to see what the team is worth; 7 goes on with everything, with 512 cells. Eight trips share one place: the map took nearly all of the world's time (world 53 to 97 thousand decisions a second; the learning is now the slow part, two rounds over each batch instead of three).

- **Standing still, and the desert** (1 January). Branden saw the mover stand about. Three flaws, none to be trained away: it could choose deeds that do nothing (dig at air), it had no memory, and standing for ever scored better than a risky jump. Forbidding empty deeds alone, no practice: time standing in the copy 7.7% to 3.0% (pick, boots, hook), 27% to 19% without a hook; real trips 64 to 69 of 80, deaths 10 to 5. Measured in the game (drill `prickle`): a rolling cactus costs 25 a touch, 70 a hit once loose, is cut loose by arrows, picks and lost ground, rolls up to 7 a tick, throws three to five spikes of 60 each time it bounces; sand falls at .41 a tick, lands on the body and smothers, 20 life a second. A world has about 300 rolling cacti. None of that was in the copy.
- **Practice start at the bridge**: the average bag (37 wood, 16 blocks) is what is left after the rooms are built, so the start has to give the rooms too.
- **The four learners** (run 53094982030, five hours): new eyes only 0.804 of practice trips there at the end, + replays after deaths 0.800, + GAM 0.995 0.796, + monsters in 90% of trips 0.792 (that one has the harder trips). No extra helped; the plain one was kept. All levelled off near 0.80, as the round before did. Real game with monsters, three worlds, 240 trips each (`go 261 80 mobs`): network 205 there, 18 dead, 11.3 blocks a second; today's legs 201 there, 11 dead, 7.7. As reliable and much faster, but it dies more often, so it does not get the wheel yet. Next: the round with memory, empty deeds forbidden, cactus and sand (53127873477).

## Back to the altars after a death (1 January, nightly run)

- **Where the time went** (53038640401, arm `h`, 69 games with the Molten Pickaxe): 3135 minutes between pickaxe and first altar, 650 of them "looking for corruption or crimson", 300 digging down to the altars, 181 in the tunnel there. 109 altars seen, 40 broken. A death threw it back home and it went on with what it had been doing there: dug at home, gave up the altar it had seen as out of reach, and its patience (`Patience`, 240 s) ran out on the way back.
- **`Retrace`**: 1 for the altars, 2 also for hunts (359 places had been written off as "nothing here" from over 40 blocks away). Corrupted land it found by its stone is now remembered too: before, only what the game itself calls a corruption was, and it walked off the other way. World 26960: 43 deaths and no altar in an hour before, both altars and 16 deaths after. **`Straight=1`**: no hunting for chunks before the first altar, which pays for the bow.
- **Drill** `quest SNAP 3600 MechanicalWorm bare` (53124613658, 90 worlds; old, `Retrace=1`, both): first altar 70, 73, 77; second 61, 68, 73; repeater 63, 67, 71; anvil 54, 64, 71 (3.3 standard errors for both); worm 25, 29, 22, which is luck; deaths an hour 19.6, 18.8, 16.7. New word `baredeep`: the same, but it starts down in hell.
- **Whole games** (53133301564, worlds 29591 to 29690, 200 minutes, old : `Retrace=2;Straight=1`): equal up to the pickaxe (Wall 90 : 90, pickaxe 63 : 64, the same minute in 53 of 60). First altar 34 : 47 (2.8), in games where both had the pickaxe 20.1 +-4.8 minutes sooner; worm 19 : 28 (2.0); Destroyer 6 : 11 (1.9); deaths 44.7 : 44.2. Trips to the altars dropped 268 : 52. **Both on.**
- The time spent searching did not go down (724 : 740 minutes in 100 games): it now leads somewhere more often. Which of the two settings does how much is only known from the drill. `Retrace=2` against 1 was never tested by itself.
- Climbing out of hell took 13 minutes over all 100 games, so that part hardly matters.

- **Racing copies of itself before it moves** (1 January, `brain/try/heads.py`; the idea came from Branden's race of five, where one got stuck and another won with the same network). In the practice copy: every half second the network plays K copies of the moment two or three seconds on, with other dice, and follows the one that did best (rewards plus the network's own guess of what follows). 160 trips each, network of two hours into round 53127873477, no training added:
  no hook: 84.4% there, 9.4% dead -> 8 copies, 2 s: 95.6%, 1.9% -> 16 copies, 3 s: 96.3%, 1.3%. Lava: 81.9%, 14.4% -> 96.9%, 0.6% -> 97.5%, 0%. Monsters in caves: 88.1%, 9.4% -> 97.5%, 1.3% -> 98.1%, 0%. Faster too (lava 11.7 -> 15.4 blocks a second).
  Two uses: (a) let it think like that in the game, which needs the practice copy inside the mod and must fit the time of a tick; (b) teach the network what the winners did, as AlphaZero does. Caveat: in the copy its picture of the future is exact but for the dice; in the game it isn't.

- **The practice world inside the mod** (1 January): `TerraBot/Core/Sim.cs` is move.c and foes.h in C#, drill `sim` compares the two: 120 of 120 random trips the same to the last digit (ground, monsters, cactus, sand, what the network sees). `Crowd.cs` shows 25 to 200 networks with it, about 1 to 2 ms a tick for 200 (drill `crowd`). It is also what looking ahead in the real game needs (`brain/try/heads.py`).
  First use: 2000 trips a kit past rolling cacti or lava in test worlds, net of 0.26.31 against the running round after 3.2 hours: hook, cactus 1162 -> 1334 there; iron pick, lava 80 -> 446; iron pick, cactus 1700 -> 1706. So the round learns lava and the hook, but not the cactus: 168 of 294 failures are touching one that stands still. Why: without monsters a touch of 25 life costs 0.06, as much as three steps of the way. A trip past it is cheaper than one around it. To do: the same price for a wound in every trip, and a higher price for the way along a cactus.

- **Lessons and votes** (1 January): made in the game (Crowd.cs), read by `brain/lessons.py`, which also lists what keeps a bad one from doing harm. Files go to `brain/lessons/`, only from empty halls (Branden agreed to those being public; anything with ground of his worlds stays on his PC). A praised run is gone through again in move.c from its dice and keys and must come out the same: 10 of 10 did. Drill `sim` now compares the marks as well: 160 of 160 trips.
- **Five networks against one pair of Twins**, five times their life, hallowed armor, wings, each with another weapon, three fights (drill `team 5 2 3 mixed`): all won, one bot lost in all. Damage a second: Daedalus Stormbow 192 to 207, Megashark 151 to 176, Hallowed Repeater 94 to 169, Adamantite Repeater 107 to 154, Marrow 96 to 129. The Stormbow was first each time. Only three fights, and whoever is chased does less; worth a proper test.

## Films (1 January)

`Film.cs` writes what is where every third tick (bots, foes, up to 90 shots, the ground once), `UI/Cinema.cs` shows it. Checked in the rig: 16 fights and a race written and read back, the longest 6600 pictures, nobody inside rock in 66,000 places. 0.3 MB for one bot, 2 MB for five. Whole game on world 28798 unchanged (141866 ticks). The screen itself can only be judged on a real computer. New films for everybody: put them into `films/` and write their names into `films/index.txt`. Only from test games.

## Training in the game (1 January)

`School.cs`: PPO on the processor, four families of 25 to 50 bots, 2 passes over at most 6000 looks a family, all on one place a try. The measure for good and bad is the usual return at that distance from the goal, over all families, instead of a second network.
- First version: the exam (24 places) called a network better that was 3 points worse on 40 others. Now 60 places, compared place by place, more than twice the standard error, and once more with fresh luck. And the first network holds on (`Hold=.3`), so the rest isn't forgotten.
- On random places it gains nothing measurable in 20 tries: the networks from GitHub have millions of trips. On one lesson it does: Tabi over lava, wall and cactuses 46 to 95%; boots, whip and cloud over a small pit 72 to 93% (25 tries, 1200 trips each). 40 other places 26.9 to 26.4% and 96.6 to 96.2%: unchanged within luck.
- A lesson that nobody manages (0%) teaches nothing, even after 15 tries.
- Seen on the way: in an empty hall with Hermes Boots and a pit of 5 blocks of lava they never even try to jump (0% there, 0% dead). To be practised on GitHub.

`Nets.cs`, `brain/pickbest.py`, workflow `best`: the newest networks for every game, without a new version.

## The scouts against the Twins (1 January, run 53157664227)

48 islands, 50 minutes each, about 27,000 kits, then the best 63 in 25 fights each. The network with its usual kit: 22 of 25 won, 159 seconds. Best kits 23 to 25 of 25 in 90 to 130 seconds. The wins are within luck, the time is not. Spider Staff (or Sanguine Staff) in all of the best; moving like the network beat the hand-made ways of moving in all of them. Daedalus Stormbow and Titanium Repeater are the bows of the best. The accessories look like chance. Next: the network practises with a Spider Staff, and the real run makes one.

## Movement round of 1 January (run 53127873477)

15 million trips, eight learners, five hours. Exam on worlds nobody practised on: 0.990 to 1.097 (winner learner 6, the team for every trip). Learner 8 alone did as well in practice (0.873 there), so the team again gave nothing clear. The specialist for after the Wall: 5 defense and no hook 60 to 75% there, with a hook 85 to 90%, but the general one reaches about the same. Real game with monsters, `go 261 80 mobs` on worlds 28995 and 28996: network 147 of 160 there, 10 dead; the bot's own legs 131 there, 5 dead. More get there, but not fewer die, so it doesn't drive real runs yet.

Coaching (0.26.38): a rating is added to the measured good or bad of every step of that run (1.5), and .5 for runs that ended the same way within 7 blocks, or were as quick. Replays from seed and keys end on the same spot to the pixel. Films since then hold block types, frames, slopes, walls and liquids (`Film.Scene`); `UI/Scenery.cs` draws them.

## Showing them, and the swarm (0.27.0, 1 January)

- **Shown runs** (`Crowd.Play`, `School.Example`): a pit of five blocks of lava, Hermes Boots, an empty hall: 0 of 400, and they never even tried. One shown run (held right, jumped at the edge), up to a quarter of the practice: 20, 60, 56, 56% after tries 2 to 4, and 75.5% of 400 after 12. The pull back to the old network is a quarter as strong on a spot somebody has shown (with the full pull it fell back to 20%).
- Beginning closer (`Wheels`) alone did nothing for that pit: 24 tries, 0% from before it, 100% from behind it, 0 of 400 at the end. There is nothing in between to learn from.
- **Spots from the game** (`brain/take.py`, workflow `spot`): only from the owner's issues, checked and bounded. Two in three practice trips there carry the gear it was hard with. Learners look for new ones every four minutes. `data/spots.csv`: how the best network does there.
- **The swarm** (`Journey.cs`) is `brain/run.py` in C#: 70 states with everything that comes out of them agree to 7e-6. It learns on the processor: 927 to 855 minutes to Moon Lord on paper after five tries of 100 runs (1200 test runs each). Workflow `journey` trains the same on GitHub, three learners, one of them from nothing.

## Asking for help in the real run (0.27.2, 1 January)

`Help.cs`: 40 seconds within 10 tiles, nothing going into the bag or out of it, not healing: a spot with its way is cut out (`SPOT` in the log, `tools/spots.py` collects them into `data/stuck/`, practised by everybody and by the learners). `Rescue=1` (off, in test, worlds 29701 to 29780): the movement network gets the keys for 20 seconds first.

## Real games to watch, and lessons (0.28.0, 1 January)

`Clip.cs` keeps the last 75 seconds of the real run; `Real.cs` writes where a game is and a film (30 to 60 KB) of every death and stuck place; workflow `real` plays twelve whole games at a time, `tools/live.sh` picks what goes to the branches `real-live-1..3`. Lessons arrive as issues titled "Lesson: ..." (open until done) or lie in `TerraBot lessons/` on Branden's PC (first word OPEN; never upload those). `Habits` act at once there: careful with an enemy (counted as if it hit harder), heals up to 80 life earlier. They are not in the test games.
First look: world 30102 beat the Wall in minute 61 and then died 31 times up to minute 133, with 3 defense and 200 life.

## Standing still and dying (1 January, evening, from Branden's phone)

- **After the Destroyer**: `BotPlayer.Think` returned early for `DestroyerFight { Boxed: true }` also when the fight was `Finished`, so the job was never dropped and the bot stood there for the other 77 minutes (real game 100631, 18 deaths). Fixed with `Finished: false` in the pattern. `Mechs=1`: `Again` goes on to Prime. Replay of 100631: souls of night at minute 142. Lenses have no source in the planner (Mechanical Eye "100000000s"), and the hallowed bars were not in the bag after the fight: next.
- **Corners**: of 510 films about 10 end with seconds of standing still, a pickaxe in the hand, next to a monster. Replays repeat exactly. `Fighter.Attack` asks `CanHitLine` with the whole body, which says no when an edge is near; the arrow would have reached it ("in sight False, clear True", 539 arrows, Skeleton Archer at 100 pixels). `Peer=260` shoots then, `Nook=1` ends a dodge that is only standing. Worlds 29891 to 29970, arms b, p, n.
- **`Plug`, `Yoyo` in whole games** (53193719184, 110 worlds): won 103, 106 (Plug), 108 (both); deaths 2.80, 2.16, 1.95; all games counted -3.7 +-2.9 and -5.5 +-2.7 minutes. Both on.
- **Corners, first test** (53205012018, 80 worlds, past the Wall, 150 minutes): the cornered-with-a-clear-shot case went from 197 to 1 over 80 games, deaths 29.8, 27.3 (Peer), 28.5 (Peer and Nook), the differences within luck (-2.5 +-2.0). Wall 74, 75, 74. But Molten Pickaxes 42, 34, 35 and worms 8, 5, 4: perhaps luck, perhaps the hands shooting instead of digging. Not switched on. Now only when the hands are free anyway (`q`), again on worlds 29971 to 30090. `Nook` adds nothing: off.
- **Corners, second test** (53213077021, 120 worlds, arm `q`: `Peer=260` only with free hands): cornered with a clear shot 306 to 7. Wall 112:112, pickaxe 49:55, altar 29:40 (only one of the two reached it: 13 and 23 worlds), anvil 15:23, worm 10:14, Destroyer beaten 4:3, deaths -0.3 +-1.6. On in 0.28.3. Standing in corners was not what most of the 30 deaths come from: armor after the Wall is next.

## The stretch between the Wall and the Molten Pickaxe (1 January, night)

Branden said yes to armor first. Looked before building: armor is not it (52919840014: platinum -2.1 deaths an hour, molten -4.6, Molten Fury -16.5). Instead, from the 120 games of arm q (53213077021):

- 2561 of 3294 deaths after the Wall, and 112 of 152 hours, lie **before the Molten Pickaxe**. A third of that time is "off to the any hell": back down through hardmode caves after waking up at home, and most deaths are there (caverns 1431, hell 487, above 665).
- **Of 2443 deaths there 37 ended in the bed in hell**, though some 60 of 112 games had one that worked. The game lets one wake up only in a closed room; the bot woke up, dug out through the wall, and was home for good after the next death (`Roost` looks only once). Waking up in hell doubles the pickaxes (22 to 43 of 72, 52862168813).
- `Keep=120` (`Keeper.cs`): out by the door (platforms), no path digs through the room, and it mends the room when it is in hell within so many tiles and the bed doesn't work. Replays of four of those worlds: one woke up in hell ten times in a row. Worlds 30103 to 30222, arms b and k.

## The loop (1 January, night, Branden's idea)

He asked whether networks could brute force the whole game and find the problems by getting stuck. The whole game at once: no, GitHub plays some hundred whole games an hour and a choice shows its price hours later. But finding the problems can run by itself: `night/loop.py` counts minutes a game for every death (until it is back where it was), standing still, and job given up on, before and after the Wall, and says whether practice or a fix is needed. Check: on the 120 games in which the broken bed had been found by hand after two days it puts that bug second by itself (4.2 minutes a game). First: 65 of 120 games look for obsidian before the Wall, up to ten minutes, and give up (`glaze`, 5.4 minutes a game).

## Clean-up (2 January)

Branden asked for everything deprecated to go. Git keeps it all: the last commit with it is `b75adff75`.

- **Settings taken out, with the code behind them** (each had lost its test or proven nothing, see above): `Widow`, `Lean`, `HellBox`, `Rooms`, `Loose`, `Rush`, `Relay`, `Roof`, `Evade`, `Pool`, `Low`, `Errand`, `Nook`, `Pocket`, `Glass` (windows in the bridge), `Stand`, `Blade`, `Breath`, `Puddle`, `Dig`, `Haunt`, `Mole`, `Meek`, `Soft`, `Supply`, `Onward`, `Jungle`, `Plans`, `Steady`, and the first fighting network (`Pilot`, 28 December). Don't try them again without a new reason.
- Kept though off: `Route` (hook moves in the planner), `Wheel` and `Rescue` (the mover drives), `Keep`, `Bother`, `Meat`, `Curfew`, `Shun`, and what whole games past the Wall switch on.
- Gone as well: seven workflows nobody used since December (`night`, `school`, `train`, `lab`, `tuner`, `exam`, `collect`), `tuner/`, the trainers in `mini/`, the Wall comparisons of 0.9.x in `test/`, one-off scripts in `night/`.
- Check: two games played again, tick for tick the same as before.
- The bed test (53244231340) ran into the two-hour limit of `tests`: 104 games of b, 6 of k, no answer. The limit is four hours now, and the missing games run by themselves. From b: with the bed used for most deaths 4 of 6 have the pickaxe, typically 11 minutes after the Wall; never used 23 of 77, after 51 minutes.

- **The bed test, all 120 worlds** (53244231340 and 53261486260, games repeat exactly): the fix does what it should, deaths before the pickaxe that end in the bed 348 of 2714 against 46 of 2637. **But no gain:** pickaxe 43:44, altar 27:31, worm 13:10, Destroyer beaten 2:4, all luck; deaths 30.0 to 34.8 (+4.6 +-1.5), that is not. Who wakes up in hell mostly has the pickaxe (14 of 21), but those are the games that were going well anyway: I had read a cause into that. `Keep` stays off.
- **The studio is gone too** (2 January, his wish; unused since 30 December, no open flags or ideas), with `mini/`, the C copy of the fights that only it still used. The bot's own `Mini.cs` stays. Last commit with them: `49bc50a4f`.
- **Practice kept the tests waiting** (2 January): move 8, brain 3 and journey 3 machines held 14 of the 20 GitHub gives us for five hours, so a whole-game test of 240 games had 3 machines from 2:17 to 4:55 AM. Practice has 9 now (move 7, brain 1, journey 1). It learns a little slower; the whole games decide what gets on.
- **Four runs by Branden on his phone** (2 January; `brain/lessons/phone *.run`, taken in by all learners at 08:50 UTC). Network before (04:21) against after that one round (13:06), 300 trips a place with new dice: a7c5eb8c36 0 to 99%, 1a2f99440b 33 to 100, 9fdd1da0bf 34 to 99, 9b3c26c0a1 49 to 98. These four places had been in practice without examples before. They are places it practised on, so this does not say it got better elsewhere: the general exam went 1.112 to 1.122.
- **Tests frozen for five hours** (53271077690): a reservation was a commit with the repository's files, and GitHub refuses those once a workflow on `main` has changed; "rejected" was read as "somebody else has it", for ever. Empty commits now (`test/run.sh`, `claim`). Practice was put back to 14 machines only so that the running obsidian test (53287786421) could go on; cut it to 9 again when that is through (commit 16ffc193).

## Obsidian: the pickaxe first (2 January, nightly run)

- **Where the searches fail** (53213077021, both arms, 211 games that had to look): with a gold or platinum pickaxe 68 of 101 get 20 pieces, with a weaker one 15 of 110, nearly always after the full ten minutes. Those have to blow it out with bombs, and what falls into deep lava is lost. Games with 20 pieces made the Molten Pickaxe in 63 of 109, the others in 41 of 128, but good games are good at everything.
- **`Drench`**: after one bucket it looked where the next could go, found its own water there, and left (the same in 263 of 330 stops in the old arm below; 69 of 237 now). 1: waits 100 ticks, pours on, also onto fresh obsidian with lava beside it. 2: also goes further for what it has seen: no better in the drill (8 of 40 against 11). Alone it does little: drill `glaze`, 40 worlds, 9 and 11.
- **`Nugget`** (seconds): the planner makes the pickaxe first. Drill, 40 worlds without one, 400 seconds allowed: 30 make it, typically after 191 seconds.
- Drill, worlds 26041 to 26075, ten minutes all in all: 20 pieces in 4 (old), 8 (`Nugget=300`), 11 (and `Drench=1`), and quicker each time.
- **Whole games** (53287786421, worlds 30401 to 30500, 150 minutes, old : both): 20 pieces 48 : 65 (3.0 standard errors), out of time 52 : 25, skipped 10, search over 0.9 +-0.4 minutes sooner, Wall 92 : 92, time to the Wall -4.0 +-3.1 where both won, pickaxe 44 : 46, altar 27 : 33, worm 3 : 6, deaths +1.9 +-1.3. **Both on.** The bug is gone and nothing is clearly worse, but more Molten Pickaxes it did not bring: with 20 pieces 29 of 48 and 34 of 65, without 15 of 52 and 12 of 35. Which of the two does how much is only known from the drill.
- **`Rescue`** (the network gets the keys for 20 seconds when the real bot has stood still for 40; 53271077690 and 53309952809 together, worlds 30223 to 30342, 150 minutes, 120 each, old : new): Wall 113 : 113, pickaxe 45 : 44, altar 28 : 29, worm 8 : 8, Destroyer 2 : 2, deaths -0.15 +-0.42. No difference, so off. It got there 22 times out of 26, but was only asked 26 times, where the bot stood still 182 times: mostly there was no way to a place nearby to follow. Being stuck like this is too rare to matter; dying before the pickaxe is what costs the games.
- Practice is at 9 machines again (the obsidian test is through).
- **The tally** (Branden's idea, 2 January; `Toll.cs`, in test, worlds 30501 to 30600): for every monster on screen the hit through the armor, the seconds to kill it with the bow in the bag, and what that leaves of the life it has now. `Tally`: the planner pays for steps near them and thinks again when somebody new stands on the way. `Steel`: heals first while what is near costs more than it has. `Wary` before it only looked at single hard hits.
- **The trainer page** (2 January, his wish: looks like Terraria, works on a computer, helps more and faster). Sixty deaths from real games at a time, most from between the Wall and the pickaxe; one click says what it should have done, a second where to, and any of those moments can be played (the film holds the ground, `film.js` `level`); everything saves itself. Every film kept tested became a place the network can play (14 of 14). Binary files are refused by the viewer: packed as text (`*.pack.json`).
- **The exam passed over what he had taught** (`pickbest.py`): it only looked at ordinary trips, where the new network was +0.0085 +-0.0054, so the old one stayed out and `data/spots.csv` did not move. Stuck places are a quarter of the mark now (24 places, ten tries: 84% there with the old one, 95% and 93% with learners 4 and 7).
- **The mover past the Wall, again** (2 January, Branden: what is it for if nobody uses it?). Drill `go 261 80 mobs`, worlds 28995 and 28996, 160 trips through hardmode caves in molten armor with monsters, there/dead, blocks a second: the bot's own legs 133/3, 8.0; network in use 150/9, 12.8; newest (learner 4) 152/8, 12.4. So it is half as fast again and gives up far less, and dies on one trip in 20 instead of one in 50 (9 against 3: may partly be luck). `Wheel` (1) handed back whenever a monster was within 16 blocks, where it is best. **`Wheel=2`**: only after the Wall, keeps the keys with monsters about, digs, the hands shoot meanwhile. In test: 53... tests2, worlds 30611 to 30730.
- **Fight or leave, by a sum** (Branden, 2 January; `Odds.cs`, in test: tests3, worlds 30731 to 30830). Seconds to kill from bow, arrow and its armor; a hit through the bot's armor; hits until it is dead; all who are close against the life it has now. Against 278 real meetings of one game: in the right order, 2.5 times too high (41 life against 108), scaled by 0.4. `Odds`: from that part of its life it leaves (ninety ticks one way, dodges lean that way, no digging beside it), below four tenths of it it kills first. `OddsLog=1` writes every meeting down ("met"). Seen on the way: with the bow of that time many hardmode monsters take 45 to 160 seconds to kill.
- **For the mover, if `Wheel=2` wins** (Branden's idea): seconds-to-kill among what it sees (life is there, armor is not), and Burning Sphere, Illuminant Slime, World Feeder, Demon among the kinds. New kinds change the dice of recorded runs with monsters.
