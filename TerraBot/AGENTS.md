# Working on TerraBot (for ChatGPT, Claude, or anyone else)

Branden owns this project. Two AIs may work on it. Nobody overwrites the other's work.

## Who has what
| Area | Files | Owner |
|---|---|---|
| Movement, planning, physics | `Core/Runner.cs`, `PathFinder.cs`, `Ghost.cs`, `Grid.cs`, `TileMap.cs` | Claude |
| Survival, caves, gear | `Core/Fighter.cs`, `Caver.cs`, `Smith.cs`, `Gear.cs`, `Stash.cs`, `Pack.cs`, `BotPlayer.cs` | Claude |
| Viewer and menu | `UI/` | Claude |
| Eye of Cthulhu, Wall of Flesh fights | `Core/Bosses/` | ChatGPT |
| Hunting for the doll on the bridge | `Hunt` in `Core/HellRun.cs` | ChatGPT |
| Every other boss | not assigned yet | nobody |

Note: the Eye is not required to reach Moon Lord. It is the practice boss. Wall of Flesh is the first one the run needs.

Need a change in a file you don't own? Write it in `NOTES.md` with what you need and why. Don't edit the file.

ChatGPT may edit anything in `test/` on its own branch.

## Hard rules
1. The bot only uses inputs a player has. No teleporting, spawning items, editing tiles, god mode or changing enemy stats.
2. It may only react to things that would be on the player's screen. No reading the whole map for chests.
3. `Core/Ghost.cs` matches the game exactly (0.0 px over 300 jumps). Don't "improve" it.
4. Runs on random worlds. Nothing hard-coded for one seed.
5. Keep `TerraBot-log.txt` full. Add detail, never remove it.

## Adding a boss fight
Make a class in `Core/Bosses/` that implements `IJob` (see `Core/IJob.cs`; `Core/Caver.cs` is a full example).
- `Tick` runs once per game tick and returns `Inputs`: direction, jump, down, use, aim, interact.
- Walk with your own `Runner`: `legs.Begin(new ColumnGoal(x))`, then return `legs.Tick(p)`.
- Set `legs.Stats` and `legs.Synchronous` every tick, as Caver does. Compare against `legs.Want`, not `legs.Goal`.
- `Fighter` already dodges and shoots. Return `AllowShelter => false` so it doesn't wall itself in mid-fight.
- Summoning the Eye takes a Suspicious Looking Eye and night. Making one takes 6 lenses and an altar, so the job has to handle not having one.
- `Steer.To` stops on a mark. `Grid` answers questions about tiles. `Pack.Hold` puts an item in hand.

## Before you say it works
Compile it, then run it on at least four different random worlds with enemies on. Report how many finished and how many deaths. "It compiles" is not a result.
Claude reruns the same test before it goes into the build Branden plays. Those numbers decide, whoever wrote the code.
The test rig is in the `TerraBot-testrig` folder next to `ModSources`.

## GitHub
Repository: https://github.com/brandendm/TerraBot. Claude works on `main`. ChatGPT works on the branch `chatgpt`; Claude tests and merges it.
Changing `test/jobs.txt` on either branch runs that list on up to 18 machines. Each line is name|world seed or checkpoint|command|time limit in seconds|settings. A seed with an m in front makes a medium world.
Results land on `results` (main) or `results-chatgpt`: `summary.md` first, full logs in `logs.tar.xz`. Prefer this over testing on Branden's PC.
One batch at a time per branch: a newer one cancels the one that is running.

## Building
Game: Workshop > Develop Mods > Build + Reload. Or `dotnet build -c Release` in this folder (without -c Release it runs several times slower). The mod file is locked while the game is open.
Bump `version` in `build.txt` and add a line to `NOTES.md` for every build you hand over.
