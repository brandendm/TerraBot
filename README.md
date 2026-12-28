# TerraBot

A bot that plays Terraria by itself, on random worlds, with only the inputs a player has. The goal is a full Moon Lord speedrun. It is a [tModLoader](https://github.com/tModLoader/tModLoader) mod for Terraria 1.4.4.

**It beats the Wall of Flesh.** Starting from nothing on a random small world, it gears up, builds houses, buys dynamite, digs to the Underworld, builds a bridge there, gets a Guide Voodoo Doll and wins the fight, without help.

## How well it plays

Whole games on random small worlds, Classic difficulty, December 28, 2026:

| | 0.16.0 (100 games) | 0.17.0 (400 games) |
|---|---|---|
| Beat the Wall of Flesh within 150 minutes | 91% | 95% (379) |
| Typical time to beat it | about 75 minutes of game time | about 67 minutes |
| Fastest | 42 minutes | 38 minutes |
| Deaths | 2.3 on average | 1.4 on average, one or none in 7 of 10 games |

The two versions played different worlds, and worlds differ. On the same 100 worlds, with the old behavior switched back on, both won 96 and 0.17.0 was 4 minutes faster on average.

These games were played in the test setup, not timed as official speedruns.

It plays as a ranger, with a bow, and dynamite for the Wall.

**Not done yet:** everything after the Wall. It stops when Hardmode starts, so the mechanical bosses, Plantera, Golem, the Lunatic Cultist and Moon Lord are still to come. It also still loses the odd game, mostly from bad luck waiting for the doll, or in a world where it keeps dying in hell.

## How it gets better

Claude gets in the game itself, with built-in senses instead of screenshots, finds out what goes wrong, builds a drill for it, and then proves the fix on whole games. That works far better than what came before: training a neural network got stuck at 86% of practice fights over 30 million of them, and is stopped. Every night 100 new worlds are played on GitHub, and a list of what costs the most is written from them: [latest list](https://github.com/brandendm/TerraBot/blob/scout/PROBLEMS.md). Fixing what is on it is still done by hand. The old night shift, which tried out settings, is paused.

**[What worked and what didn't, with numbers](docs/METHODS.md)**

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
