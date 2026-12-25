# TerraBot

A bot that plays Terraria by itself, on random worlds, with only the inputs a player has. The goal is a full Moon Lord speedrun. It is a [tModLoader](https://github.com/tModLoader/tModLoader) mod for Terraria 1.4.4.

**Work in progress.** It can gear up, beat the Eye of Cthulhu, dig down to the Underworld, build a bridge there and get a Guide Voodoo Doll. It has not beaten the Wall of Flesh yet, and it still dies a lot. `TerraBot/NOTES.md` has the honest numbers.

## Try it
You need Terraria and tModLoader, single player, Classic difficulty.
1. Copy the `TerraBot` folder into `Documents/My Games/Terraria/tModLoader/ModSources`. If your Documents folder is in OneDrive, it is there.
2. In the game: Workshop, Develop Mods, Build + Reload.
3. Enter a world and press O for the menu.

Use a new character and world. The bot digs, builds and throws things away.

## How it is tested
`test/Harness.cs` runs the bot in a headless server, much faster than real time. `test/jobs.txt` is a list of tests. Changing it on `main` runs them all on GitHub, and the outcome goes to the `results` branch. Some tests start from checkpoints with gear handed out; the runs named `all` start from nothing, apart from the Eye's summoning item if none was found.

To run them yourself: put a tModLoader release in `~/tml`, then `bash test/build.sh` and `bash test/run.sh test/jobs.txt`.

## Who made it
Branden's project. Written by Claude and ChatGPT. Rules for changes are in `TerraBot/AGENTS.md`.

Not affiliated with Re-Logic or the tModLoader team.
