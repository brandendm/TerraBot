# TerraBot

A tModLoader mod (C#, Terraria 1.4.4.9) that plays Terraria by itself and speedruns it on random worlds. It goes ranger. Today it gets from an empty character to beating the Wall of Flesh. The goal is Moon Lord, and in the end a world class player, "the Stockfish of Terraria", that improves with little babysitting.

Branden owns it and gives ideas; Claude makes the decisions. Be direct and concise with him, no jargon, say plainly when something may be luck. Also read `TerraBot/AGENTS.md` (hard rules), `docs/METHODS.md` (everything tried, with numbers: don't repeat it) and `night/ROUTINE.md`.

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
| `TerraBot/` | The mod. `Core/`: `BotPlayer` (each tick), `HellRun` (bridge, demon hunt), `Caver`, `Market` and `Lodge` (shops, houses), `Trips`, `Quest` + `Blueprint` + `Book` (the planner after the Wall), `Keeper` (bed in hell), `Runner` + `PathFinder` + `Ghost` (movement), `LifeLine` (hook), `Fighter` + `Mini` (looks ahead in fights), `Tomb` (pyramids), `Bosses/`, `Tune` (all settings). `UI/`: the menu and its pages. `Brain/`: the networks it ships |
| `QuickStart/` | The second mod: takes updates from the branch `release` |
| `test/` | The rig: the mod plus a harness on a dedicated server. `Harness.cs` has the drills, `library/` 771 recorded moments, `checkpoints/` saved games, `jobs.txt`, `jobs2.txt` and `jobs3.txt` the whole-game tests, `gym.txt` the gym |
| `tools/` | Starting and reading tests: `game.sh`, `fetch.sh RUN`, `arms.py` (compare), `deaths.py`, `why.py`, `phases.py`, `wallfights.py`, `averages.py`, `census.py` (what the bot has at each step, `docs/AVERAGES.md`), `evolve.py` + `score.py` (the planner tunes its numbers at night), `spots.py`, `release.sh` |
| `night/` | `loop.py` (what costs the most, `STUCK.md`), `scout.py` (the same for the way to the Wall), `ROUTINE.md`, `LOG.md`, `EVOLVE.md` |
| `brain/` | The networks that learn on GitHub: Twins (`twins.c`, `learn.py`), movement (`move.c`, `movelearn.py`), the game on paper (`run.py`), lessons and spots from the game |
| `data/`, `films/`, `phone/` | Numbers made by the workflows; saved films; the page for the phone |
| `docs/` | `METHODS.md` (everything tried), `ROUTE.md` (the plan to Moon Lord), `HISTORY.md` (older states and plans) |

Workflows by themselves: `tests`, `tests2`, `gym` (a push to their list), `loop` (after tests and real games), `real` (games to watch), `scout`, `evolve` (nights), `brain`, `move`, `journey` (practice), `best` (hourly exam), `spot` (issues from the game), `discover` (by hand).

## How to work

1. Setup, on Linux (or WSL): .NET 8, tModLoader unzipped to `~/tml` (version in `.github/workflows/tests.yml`), then `bash test/build.sh`. Defaults: `TML=~/tml OUT=~/tb FR=~/fr AB=~/ab`.
2. Quick check: `CMD="hell2 drop 50 1 1 20 84" bash tools/game.sh a 21811`. The last number is the hook; without it the result is misleadingly bad.
3. Whole games: write `ARM-SEED|SEED|all 150|1900|Setting=1;Other=0|` lines into `test/jobs.txt` (workflow `tests`) or `test/jobs2.txt` (`tests2`) and push. 360 games take about 18 minutes. A push that changes the same file again cancels a running test. Name the unchanged arm `b`. Games repeat exactly (same world, settings and dice), see "Quicker tests" in METHODS.
4. `bash tools/fetch.sh RUN` (needs `gh`; without it the last `tests` run is in `logs.tar.xz` (over 95 MB in parts, `logs.tar.xz.aa`...) on the `results` branch, unpack to `$AB/raw/RUN/all`). In `arms.py`, "+-" is one standard error, so a difference below twice that may be luck. Look at games won first, then minutes. Two sets of the same version differ by about 4 wins and 4 minutes.
   Quicker, for choosing: the **save-state gym** (`test/gym.txt`, workflow `gym`, `tools/gym.py` tells how). It replays one piece (caves, down to the finished bridge, hunt) of 100 saved games, worlds 26001 to 26100, so 300 plays (three settings, 100 worlds) take 6.5 minutes, where 360 whole games take 18, and the noise is about two thirds. Results: branch `results-gym`. Whole games on unused worlds still decide.
5. Version for him: raise `TerraBot/build.txt`, add it to `CHANGELOG.md` (a line in plain words, and a row in the table once it has played 100 whole games; README has the newest numbers too), build it with plain `dotnet build -c Release` in `TerraBot/` (needs `tModLoader.targets` in the folder above), check that the installed file has the same sha256.
   GitHub builds with .NET 10 (other rules for spans): a push that starts a test isn't a running test, look at its `build` job after two minutes.
6. Fetch before every push. The nightly run (3:37 AM Central) pushes to `main` too; never overwrite its changes.

Used seeds: up to 30830. Take new ones above that, but not the gym's 26001 to 26100.

## Where it stands (2 January 2027, 0.28.3)

- **To the Wall:** 97% of games, typically after 43 to 46 minutes. Good enough for now.
- **After it** (games of 150 minutes, 120 worlds): Molten Pickaxe 55, first altar 40, Mechanical Worm 14, Destroyer beaten 3. Nobody has fought Prime in a whole game. About 30 deaths a game, 8 in 10 of them before the pickaxe.
- **Whole games past the Wall need** `Beyond=1;Cash=100000;Bunk=420;Bed=1;Bombard=1;Glaze=600;Obsidian=24;Pails=7;Pour=1` (off by default, the real run sets them itself).
- **Read `night/STUCK.md` before choosing what to do** (Branden's idea: the bots find the problems by getting stuck). After every `tests` and `real` run it ranks what costs the most. Stuck places go to `data/stuck/` for practice, hardest first.
- **The trainer page** (`phone/trainer/`, an artifact on claude.ai, slug 0de6e824-d675-4ded-9be6-832260b27190, private): he judges how the bot died (collection `answers`), plays that moment or a hard place (`runs`), phone or computer, and it saves itself. Look there first: read `answers` and `runs` with the artifact's database tools; runs: save them as a .json list, `python3 brain/phone.py FILE.json`. After using them write one plain line into `news` ({text, at}). New films and places: `bash tools/trainer.sh DIR`, publish every file of DIR again.
- **Runs he plays on his phone** (`phone/play.html`; give him the link with the commit in it, `raw.githack.com/brandendm/TerraBot/COMMIT/phone/play.html`, because the one with `main` shows old versions for a while) arrive in the chat as lines `TBPHONE:...`: save them to a file, `python3 brain/phone.py FILE` (needs `brain/move.so`), push the new files in `brain/lessons/`, tell him. After a change to `brain/move.c` or `foes.h` run `phone/engine/build.sh` too.
- **Branden's lessons come first:** one line he pastes into the chat ("Lesson: ... Game g..., minute, second, film"), open issues "Lesson: ..." or "Hard spot ...", and on his PC `TerraBot lessons/*.txt` and `TerraBot-review.txt` starting with OPEN (read only, never upload). Watch the film, fix it, test it, tell him.
- **Networks:** the Twins are beaten by one (not yet in the real run); the mover is still worse than the bot's own legs on real trips with monsters (10 dead against 5 of 160).
- **Settings that lost were taken out on 2 January** (`docs/METHODS.md`, "Clean-up"). What is off in `Tune.cs` is waiting for a test or is part of the line above.

Minutes of a winning game (0.25.2): demon hunt 5.7, quarrying 5.6, ore 5.3, digging down 4.9, back to the bridge 4.6, exploring 3.9, dodging 3.6, to the caves 3.3.

Facts worth knowing: the Merchant needs 50 silver, the Nurse an eaten life crystal, the Demolitionist the Merchant and an explosive in the bag; they move in by day only. Finishing is mostly gated by being ready (bridge, room for the Guide, at least 24 dynamite) for the second night. About one hell spawn in 88 is a Voodoo Demon.

## Next

1. **The bed in hell:** `Keep=120` uses it (348 of 2714 deaths instead of 46 of 2637), but brought no more pickaxes (44 against 43 of 120) and 4.6 +-1.5 more deaths. Off. Before trying again: find out what it dies of down there, right after waking up.
2. **Obsidian** (`Glaze`): since 2 January 65 of 100 games have the 20 pieces before the Wall (48 before; `Nugget`, `Drench`), yet no more Molten Pickaxes (46 against 44). Find out what stops the 31 games that have the obsidian and no pickaxe.
3. **A better bow before the pickaxe:** it is the weapon that stops the dying, not the armor (27.6 deaths an hour, 11.2 with a Molten Fury, 25.5 with platinum armor).
4. After the Destroyer: pick up the hallowed bars, a source of lenses for the planner, then Prime and the Twins (the network for the Twins is there).
5. The other steps of `docs/ROUTE.md`.
