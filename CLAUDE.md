# TerraBot

A tModLoader mod (C#, Terraria 1.4.4.9) that plays Terraria by itself and speedruns it on random worlds. It goes ranger. Today it gets from an empty character to beating the Wall of Flesh. The goal is Moon Lord, and in the end a world class player, "the Stockfish of Terraria", that improves with little babysitting.

Branden owns it and gives ideas; Claude makes the decisions. Be direct and concise with him, no jargon, say plainly when something may be luck. Also read `TerraBot/AGENTS.md` (hard rules), `docs/METHODS.md` (everything tried, with numbers: don't repeat it), `studio/README.md` and `night/ROUTINE.md`.

## Rules he set

- Player inputs only, no cheats. React only to what would be on screen. No seed is hard-coded. It must not slow the game down.
- He tests on his own PC. No long tests there. Files on his PC by hand only when he says so **and** the game is closed (last line of tModLoader's `client.log` is `Send: shutdown`).
- **Updates go in by themselves since 31 December (his wish):** Quick Start (`QuickStart/`, a second mod) takes new versions from the branch `release` and loads them without closing the game. `bash tools/release.sh` puts the last commit there, and it is on his PC minutes later. So: raise the version, only what has passed its tests or what he asked for, and tell him in the next message what is new. By hand only if that fails, then with the game closed.
- Never upload his worlds, characters or logs. This repository is public.
- Whole-game tests run on GitHub, up to about 40 minutes. Everything new sits behind a setting in `TerraBot/Core/Tune.cs`, is tested old against new on the same unused worlds, and is kept only if it wins or a bug is clearly gone with nothing worse. Failures are written down too.
- The average times in `Goals.cs` come only from test games, never from his play.
- When logs don't explain something, use the cockpit (`test/Cockpit.cs`): step into the game and look.
- Order of work he agreed: rank the slowest pieces, then take the worst ones first. For the opening: dynamite, quarrying, digging down, ore. Then potions and items: teach the facts, let evolution find when to use them.
- ChatGPT works on branch `chatgpt`. Leave that branch alone.

## Where things are

| Place | What |
|---|---|
| `TerraBot/Core/` | `BotPlayer` (each tick), `HellRun` (bridge, demon hunt), `Caver`, `Market` and `Lodge` (shops, houses), `Trips`, `Runner` + `PathFinder` + `Ghost` (movement), `LifeLine` (hook), `Fighter` + `Mini` (looks ahead in fights), `Tomb` (pyramids), `Bosses/` (Wall), `Tune` (all settings) |
| `test/` | The rig: the mod plus a harness on a dedicated server. `Harness.cs` has the drills, `library/` 771 recorded moments |
| `mini/` | Mini Terraria: `fight.c`, a fast copy of the fights. `gunzip -k mini/*.bin.gz` before use |
| `studio/` | The Terraria studio, a page he and Claude share |
| `tuner/` | Evolution for the Wall fight. Found nothing better than today's numbers |
| `tools/` | `game.sh` one game or drill here, `fetch.sh RUN` results of a GitHub test, `arms.py`, `deaths.py`, `why.py` |
| `tools/census.py`, `docs/AVERAGES.md` | What the bot has at each step, medians over test games, renewed after every GitHub test from arm `b`. The practice starts (`Practice.cs`) use it through `Typical.cs` |
| `tools/evolve.py`, `tools/score.py` | The planner tunes its own numbers every night (workflow `evolve`), log `night/EVOLVE.md` |
| `night/` | The nightly run: `scout.py` ranks problems, `ROUTINE.md`, `LOG.md` |

## How to work

1. Setup, on Linux (or WSL): .NET 8, tModLoader unzipped to `~/tml` (version in `.github/workflows/tests.yml`), then `bash test/build.sh`. Defaults: `TML=~/tml OUT=~/tb FR=~/fr AB=~/ab`.
2. Quick check: `CMD="hell2 drop 50 1 1 20 84" bash tools/game.sh a 21811`. The last number is the hook; without it the result is misleadingly bad.
3. Whole games: write `ARM-SEED|SEED|all 150|1900|Setting=1;Other=0|` lines into `test/jobs.txt` (workflow `tests`) or `test/jobs2.txt` (`tests2`) and push. 360 games take about 18 minutes. A push that changes the same file again cancels a running test. Name the unchanged arm `b`. Games repeat exactly (same world, settings and dice), see "Quicker tests" in METHODS.
4. `bash tools/fetch.sh RUN` (needs `gh`; without it the last `tests` run is in `logs.tar.xz` (over 95 MB in parts, `logs.tar.xz.aa`...; if only the collecting failed, put the run into `test/collect.txt`) on the `results` branch, unpack to `$AB/raw/RUN/all`). In `arms.py`, "+-" is one standard error, so a difference below twice that may be luck. Look at games won first, then minutes. Two sets of the same version differ by about 4 wins and 4 minutes.
   Quicker, for choosing: the **save-state gym** (`test/gym.txt`, workflow `gym`, `tools/gym.py` tells how). It replays one piece (caves, down to the finished bridge, hunt) of 100 saved games, worlds 26001 to 26100, so 300 plays (three settings, 100 worlds) take 6.5 minutes, where 360 whole games take 18, and the noise is about two thirds. Results: branch `results-gym`. Whole games on unused worlds still decide.
5. Version for him: raise `TerraBot/build.txt`, add it to `CHANGELOG.md` (a line in plain words, and a row in the table once it has played 100 whole games; README has the newest numbers too), build it with plain `dotnet build -c Release` in `TerraBot/` (needs `tModLoader.targets` in the folder above), check that the installed file has the same sha256.
   GitHub builds with .NET 10 (other rules for spans): a push that starts a test isn't a running test, look at its `build` job after two minutes.
6. Fetch before every push. The nightly run (3:37 AM Central) pushes to `main` too; never overwrite its changes.

Used seeds: up to 30222. Take new ones above that, but not the gym's 26001 to 26100.

## Where it stands (29 December 2026, 0.25.3)

- 0.25.2, 120 worlds: 113 won, typical win 52 minutes, 1.57 deaths a game. With `Cash=50000` (5 gold before leaving the caves): 119 won, 48.6 minutes, 1.22 deaths. All games counted, unfinished ones as 130 minutes: 8.4 +-3.2 minutes better. A shorter-bridge test pointed the same way. It is on in 0.25.3.
- **0.26.0 (installed 31 Dec 3:02 AM, sha256 d690ce44; 0.25.7 kept in `_to_delete/TerraBot 0.25.7` on his PC):** menu button on past the Wall, speed slider up to 64x, five practice starts later in the run (`Practice.cs`, gifts, no real run; add one with every boss that gets built).
- **0.25.8 (built, not installed):** `Flinch=2`, the freeze fix. 117 of 120 won, median 44.8, 1.94 deaths.
- **0.25.7 (30 Dec, installed 30 Dec 8:30 AM, built again from 72e4571, sha256 d7d01650; 0.25.4 kept in `_to_delete/TerraBot 0.25.4` on his PC):** `Refill=450`, digs up ash in hell when it is short of blocks for a bridge: -4.1 +-1.5 minutes on 100 worlds, 98 won against 97, 1.87 deaths, typical win 45.5 minutes. Also has `Sink=160`, `Blocks=650` and what 0.25.6 had. Goal times from this run.
- **0.25.5 (built, not installed; sha256 0be06f54):** `Yank=30` and `Poise=1` on, neither proven faster, nothing worse. The two together are first played in the run on worlds 26221 to 26340 (`b` new, `o` 0.25.4, `s` `Supply=1`, `c` `Bed=1`).
- **0.25.4 (was installed 29 to 30 Dec):** `Ember`, the hook lets go when it cannot place its block, `Lode` (finish the vein, then smith), `Settled=0.5` (the Guide at home: 20 sticks will do). `Route` (hook moves in the planner), `Pool`, `Low`, `Errand`: no gain, off. See METHODS, "Routes with the hook".
- 0.25.3 also knows a pyramid's tunnel from the caves (`Under`, `Tomb.Below`): 17 of 18 chests in the drill. In a later repeat of two, one start took over 100 seconds where it had taken 27, so look at that once.
- `Evade=1` (the hook may end a dodge): 4.8 +-3.2 faster, wins equal, more deaths. Off, being tested again.
- **0.25.3 on 120 worlds (run 52529538923): 118 won, median 50.2 minutes, 0.90 deaths.** `Evade` and `Cash=80000` did not help.
- `Ember` (hot tiles exact in the look-ahead): 119 won against 117, minutes and deaths within luck. On, since the mistake is gone. `Blocks=650`: not proven, off.
- The same 360 games on the quicker rig (run 52543912340): 116, 117 and 114 won against 119, 117 and 115, minutes within luck. So the quicker rig gives the same picture.
- **Gym, down to the finished bridge** (run 52547511680): `Blocks=650` -2.0 +-1.5 minutes but more deaths (0.45 against 0.27 a play), `550` -0.8 +-1.9. Whole games: 650 won fewer in both runs (115:117, 114:117). Stays at 850.
- **31 Dec, 0.26.15:** `Lungs=1` on (water caves). Challenges (`Duel.cs`), build your own fight (`Own.cs`, `UI/Picker.cs`), recordings (`Tape.cs`). **When his PC can be reached, read `TerraBot-review.txt` in his save folder**: OPEN lines are challenges he won with the same gear; compare the two recordings in `TerraBot duels/`, fix, mark DONE. Never upload them.
- **31 Dec, 0.26.18: the network beats the real Twins** (METHODS, "The network against the real Twins"): `brain/` learns on GitHub every 6 hours, `Brain.cs` + `Bosses/NetFight.cs` play it, page `UI/Lab.cs`. Next: wings on the route, the network into the real run, then a fast copy of Prime and the Destroyer.
- **31 Dec, 0.26.23: the mover** (`brain/move.c`, `movelearn.py`, workflow `move`; `Mover.cs` plays it, `Moves.cs` and `UI/Lab.cs` show it). Agreed order: mover into real runs (needs enemies, digging), real success rates into the board game `brain/run.py`, then the board game chooses the goals after the Wall.
- **1 Jan, 0.27.0:** `Crowd` + `School` (coaching in the game), `Journey` (the whole game as a swarm, same as `brain/run.py`), `Film`, `Nets` (networks from branch `best` by themselves). Hard spots he sends arrive as issues (workflow `spot`). Next: the swarm's plans played in the real game on GitHub, and their real times back into `data/steps.csv`.
- **1 Jan, 0.28.0: Branden's lessons come first.** Open issues "Lesson: ..." (from real games) and `TerraBot lessons/*.txt` on his PC starting with OPEN: watch the film (`/tmp`-style reader: METHODS), fix the behaviour, test, close the issue or mark DONE, tell him which of his lessons went in.
- **1 Jan, night: the loop** (his idea: let the bots find the problems by getting stuck). After every `tests` and `real` run the workflow `loop` ranks what costs the most (`night/loop.py` to `night/STUCK.md`, `data/loop.json`, `data/loop_history.csv`), keeps stuck places for practice (`data/stuck/`, hardest first, also in the menu's "stuck in real games") and gives the mover's practice the monsters that really kill it. Read `night/STUCK.md` before choosing what to do.
- Off after losing or proving nothing: short bridge (faster, but loses to the Wall), `Widow`, `Lean`, `Unweb`, `Spiders`, `Dawn`, `Pocket`, `HellBox`, `Rooms`, `Rush`, `Relay`, `Roof`.

Minutes of a winning game (0.25.2): demon hunt 5.7, quarrying 5.6, ore 5.3, digging down 4.9, back to the bridge 4.6, exploring 3.9, dodging 3.6, to the caves 3.3.

Facts worth knowing: the Merchant needs 50 silver, the Nurse an eaten life crystal, the Demolitionist the Merchant and an explosive in the bag; they move in by day only. Finishing is mostly gated by being ready (bridge, room for the Guide, at least 24 dynamite) for the second night. About one hell spawn in 88 is a Voodoo Demon.

## Next

**Changed on 30 December: past the Wall first.** 97% of games beat it; polishing that part further is slow and won't reach Moon Lord. The plan is `docs/ROUTE.md`: a rough version of every step, each with a save point, bosses the bot can't reach yet from made-up starts with realistic gear. Then the gym and evolution for the details.

00000. **Night of 1 January:** `Retrace=2`, `Straight=1` (on, 0.26.31): after a death it goes back to the altars instead of digging at home. First altar 34 to 47 of 100 whole games, worm 19 to 28, Destroyer 6 to 11. Next: souls and chunks after the anvil.
0000. **Night of 31 December:** `Basket` (on, in 0.26.1) ends a freeze that lost 26 of 100 games past the Wall. Now 57 of 100 get the Molten Pickaxe, 15 the worm, 6 the Destroyer (44, 6, 1 before). See METHODS, "Nothing to do". Next: a second worm after a lost Destroyer fight; "no way to get that" (9 games). Games repeat past the Wall too since 31 December, 2:30 PM (rig only, METHODS).
000. **State of 31 December, 2:40 AM.** The repeater right after the first altar (`Arm`, on) halves the dying after the pickaxe; it was the weapon, not the armor. Whole games from nothing (`Beyond` line): 29 of 72 pickaxes, 9 worms, 2 Destroyers (4 over both arms), the first ever. Next: souls and chunks (`Meat` in test), the hammer given up on, sleeping in the bed until dark (time runs five times as fast), graveyards (`Biomes=2`).
00. **State of 30 December, evening.** Two lines of work. (a) From right after the Wall with molten gear given, the planner makes the Mechanical Worm in about 50 of 72 worlds and kills the Destroyer in 24 to 30 (branch `after`, `tools/score.py`, tuned by `evolve`). (b) Whole games from nothing, `Beyond=1;Cash=100000;Bunk=420;Bed=1;Bombard=1;Glaze=600;Obsidian=24;Pails=7;Pour=1` (all off by default): about 70 of 72 beat the Wall, 28 make the Molten Pickaxe (15 to 22 before the 75 sticks), 1 the worm. What stops (b), in this order: too little dynamite left for hellstone (with 20 or more left 14 of 22 make it, but the median is 11), the way on after the pickaxe (1 of 28 gets the worm), about 45 deaths after the Wall with 5 defense, obsidian (3 minutes from full buckets to the first lava: a faster way down). Small local tests have misled four times that day; 72 worlds decide.
0. **The planner** (`Quest`, `Blueprint`, `Book`; drills `quest`, `book`): replaces hand-written steps between the bosses. Compared with them on 72 worlds, branch `after` (jobs.txt of 30 Dec, `q` planner, `s` hand-written). Then the Destroyer behind it: 52 of 72 worms, 21 Destroyers within 90 minutes from right after the Wall, molten gear given (run 52802285804, score 54.6). Biggest wastes: 33 of 90 minutes on the way to corrupted land, 9 deaths a game.
1. Step 1 (`Molten=2;Obsidian=24;Pails=7;Pour=1`, all off): 5 of 400 whole games now get the Molten Pickaxe with nothing given. METHODS, "Obsidian, and the first Molten Pickaxe". Next: silk for a bed in hell in every game (`Bed`, `Camp`), then find out why 43 of 91 never begin; then armor and bow with the new pickaxe.
2. From made-up starts: the Destroyer (`Bombard`, 7 of 10; Wyverns are the problem), altars to mythril anvil (`Hardrock`, 6 of 6) and repeater (5 of 6), souls (`Harvest`, too slow, no worm yet), chunks before the Wall (`Butcher`, 8 of 9). None of it is in real runs yet. Then: join the steps, Prime and the Twins.
3. Then the other steps of ROUTE.md.
4. `Sink=160` and `Refill=450` are on since 30 December, both in 0.25.7.
5. The studio's "Every round".
