# The nightly fixing run

For the Claude session that does it. One problem a night, proven or dropped. Nobody is watching, so decide yourself and write down what you decided.

0. **The loop first (Branden's idea, since 1 January 2027):** `night/STUCK.md` is made by itself after every set of whole games (`night/loop.py`, workflow `loop`), past the Wall too, in minutes a game. Take the topmost line under "Bugs" that isn't being worked on; `data/loop_history.csv` shows whether it gets better. The lines under "practice" need nothing: the mover's practice takes its monsters from there and its places from `data/stuck/`.
1. **Read** `PROBLEMS.md` and `past/` on the `scout` branch, `docs/METHODS.md` (what was tried already: don't repeat it), and `night/LOG.md` (earlier nights). If there is no list from tonight, GitHub has dropped the schedule (29 and 30 Dec): start it with `gh api -X POST repos/brandendm/terrabot/actions/workflows/scout.yml/dispatches -f ref=main`, it takes about 13 minutes.
2. **Pick one** problem: the most minutes a game that looks like a bug or a bad decision, not bad luck. Lost games count first. Something tried twice without gain is off the list.
3. **Understand it.** Download the runs (`gh run list -w scout`, `gh run download ID -D DIR`) and read the logs of the worst worlds around the moment. Artifacts are kept 7 days.
4. **Fix it** in `TerraBot/`, behind a setting in `TerraBot/Core/Tune.cs` so that old and new can be compared. Rules: `TerraBot/AGENTS.md`. Player inputs only, no cheats.
5. **Build**: a tModLoader release in `~/tml` (version in `.github/workflows/tests.yml`), then `bash test/build.sh`. If the container can't, the workflow's build job will tell.
6. **Prove it**: whole games, old against new, on the same 100 worlds nobody used yet. Write `a0-WORLD|WORLD|all 150|1900|Setting=0|` and `a1-WORLD|WORLD|all 150|1900||` lines into `test/jobs2.txt`, push to `main`, wait for the `tests2` run (about 30 minutes), download, and compare:
   `python3 night/arms.py DIR a0 a1`, `python3 night/phases.py DIR a0 a1`, `python3 night/wallfights.py 'DIR/**/a1-*.log'`.
   Two sets of the same version differ by 4 wins and 4 minutes. Keep a change if it clearly wins, or if the log shows the bug is gone and nothing got worse. Otherwise set it off by default.
   `drill` jobs (`from 60 613-bridge hunt grenades drill`) test the demon hunt quickly.
7. **Write down** the outcome, good or bad: a line in `night/LOG.md` with date, problem, change, numbers and verdict, and the table in `docs/METHODS.md`. README numbers only from sets of 100 or more, never the best set alone.
8. **Deliver** only when the kept changes since the last delivered version clearly add up: bump `TerraBot/build.txt`, and send Branden the built `TerraBot.tmod`. Never install it on his computer; he says when.

At most two proving runs a night. Leave `main` building. Don't touch the `chatgpt` branch.

Goal times on the panel (`Average` in `TerraBot/Core/Goals.cs`) come only from test games: `python3 night/averages.py GLOB`, on sets of 100 or more, when a new version is delivered. Branden does not want his own play to change them, so the mod never writes them.

## First thing next (added 28 Dec)

Prove on the same worlds, small and medium: `Ahead=0` against `1`, `Hearty=160;Plated=7` against the default, `Bump=0` against `1`, `Pass=0` against `1` (deaths, hits taken and arrows, not time), `Nearby=0` against `1`, `Lodge=0` against `1`, `Planks=0` against `1`, `Cross=0` against `1`, `Hurry=0` against `1`, `Shaft=0` against `1`, `Dive=0` against `1050` (count "low on air" in the logs), `Hook=0` against `25` (first of all: compare deaths as well as time). Watch for: houses that fail for want of torches (`Village.Second` is untested), rooms with fewer townspeople alive, the Guide not moving in.

## Standing still at home (added 29 Dec, asked by Branden)

In 22 of 100 games of 0.24.7 (scout run 52505577207) it stood in town doing nothing until the Demolitionist came: over 5 minutes in 11, 18 minutes in g-181660. `Ahead` (straight on to hell) only gets asked once, after the first caving trip. It doesn't cover: no mirror or potion for the way home, coming home from a second trip for coins or bombs, and coming home from hell with the bridge done and too little dynamite. Give it something useful there within reach of home: the bridge and the Guide's room if they aren't done, else wood for the room, then chests for money, back when he can move in (by day). Prove it on 100 worlds. Building the bridge while waiting (`Idle`) gave nothing twice before, so count minutes standing still and wins, not only the time.

## The studio comes first (added 29 Dec)

Branden flags problems and hands in ideas in the Terraria studio. Read `studio/README.md` and do its "Every round" before picking a problem from the scout's list: open flags, then waiting ideas, then the scout. Write the outcome back into each one, and keep `status/now` up to date.

## Version history (added 30 Dec)

Every new version gets a line in `CHANGELOG.md`, in plain words. Once it has played at least 100 whole games it gets a row in the table and a point in the chart, and `README.md` gets the newest numbers.

## The planner tunes itself (since 30 December 2026)

The workflow `evolve` plays by itself every night at 10:07 PM Central, some 400 games, and changes `Tune.cs` when something won twice (see `tools/evolve.py`). The nightly run does not repeat that work. It reads the last round in `night/EVOLVE.md` and the logs of that run (`tools/fetch.sh RUN`, `tools/score.py`), then takes the worst **stopper** that no number can fix: a missing skill or a bug. `RESULT stood` lists where a game stood still for over 20 seconds and what it was doing: anything there that comes up in several games is a bug, even if nobody has seen it. Put both into the morning report in `night/LOG.md`, in five lines or fewer.

## Lessons from Branden (added 1 Jan)

Before the scout's list: open issues titled "Lesson: ..." in the repository, opened by him only. Each names a real game, a minute and a film (branch real-live-N, or the same world and settings again) and what the bot should have done. One that fits several films goes first. Close it with the numbers when it is in.
