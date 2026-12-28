# TerraBot

A bot that plays Terraria by itself, on random worlds, with only the inputs a player has. The goal is a full Moon Lord speedrun. It is a [tModLoader](https://github.com/tModLoader/tModLoader) mod for Terraria 1.4.4.

**It beats the Wall of Flesh.** Starting from nothing on a random small world, it gears up, builds houses, buys dynamite, digs to the Underworld, builds a bridge there, gets a Guide Voodoo Doll and wins the fight, without help.

## How well it plays

Whole games on 144 random small worlds it had never seen, Classic difficulty, December 27, 2026:

| | |
|---|---|
| Beat the Wall of Flesh | 129 of 144 (90%) |
| Typical time to beat it | about 78 minutes of game time |
| Fastest | 41 minutes |
| Deaths per game | 2.2 |

A game counts as lost if the Wall still stands after 150 minutes. These games were played in the test setup, not timed as official speedruns.

It plays as a ranger, with a bow, and dynamite for the Wall.

**Not done yet:** everything after the Wall. It stops when Hardmode starts, so the mechanical bosses, Plantera, Golem, the Lunatic Cultist and Moon Lord are still to come. It also still loses the odd game, mostly while waiting for the doll or because it can't get dynamite.

## It keeps improving on its own

- **Night shift** (`night/`): tries other settings in recorded fights, then plays whole games on new worlds with and without them. A change is only kept if it clearly wins. [Latest report](https://github.com/brandendm/TerraBot/blob/night/REPORT.md)
- **School** (`mini/`): a small, fast copy of Terraria's fights, where a network practices dodging. More than 22 million fights so far. It is not better than the bot's own dodging yet, so the bot doesn't use it. [Latest report](https://github.com/brandendm/TerraBot/blob/nets/REPORT.md)

## Try it
You need Terraria and tModLoader, single player, Classic difficulty.
1. Copy the `TerraBot` folder into `Documents/My Games/Terraria/tModLoader/ModSources`. If your Documents folder is in OneDrive, it is there.
2. In the game: Workshop, Develop Mods, Build + Reload.
3. Enter a world and press O for the menu.

Use a new character and world. The bot digs, builds and throws things away.

## How it is tested
`test/Harness.cs` runs the bot in a headless server, much faster than real time. `test/jobs.txt` is a list of tests. Changing it on `main` runs them all on GitHub, and the outcome goes to the `results` branch. Some tests start from checkpoints with gear handed out; the runs named `all` start from nothing and get nothing.

To run them yourself: put a tModLoader release in `~/tml`, then `bash test/build.sh` and `bash test/run.sh test/jobs.txt`.

## Who made it
Branden's project. Written by Claude and ChatGPT. Rules for changes are in `TerraBot/AGENTS.md`.

Not affiliated with Re-Logic or the tModLoader team.
