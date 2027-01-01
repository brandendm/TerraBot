# TerraBot

**Watch the bots live in a browser or on a phone:** [real games](https://raw.githack.com/brandendm/TerraBot/main/phone/index.html) (the page is `phone/index.html`).

A bot that plays Terraria by itself, on random worlds, with only the inputs a player has. The goal is a full Moon Lord speedrun. It is a [tModLoader](https://github.com/tModLoader/tModLoader) mod for Terraria 1.4.4.

**It beats the Wall of Flesh.** Starting from nothing on a random small world, it gears up, builds houses, buys dynamite, digs to the Underworld, builds a bridge there, gets a Guide Voodoo Doll and wins the fight, without help.

## How well it plays

Whole games from nothing on random small worlds, Classic difficulty:

| | 0.16.0 (27 Dec 2026) | 0.17.0 (28 Dec) | 0.25.7 (30 Dec, newest) |
|---|---|---|---|
| Games | 100 | 400 | 100 |
| Beat the Wall of Flesh | 91% | 95% | **98%** |
| Typical time to beat it | about 75 minutes of game time | about 67 minutes | **45.5 minutes** |
| Under 40 minutes | none | – | 37% |
| Fastest | 42 minutes | 38 minutes | 29.5 minutes |
| Deaths a game | 2.3 | 1.4 | 1.9 |

The fastest win of any version took 19.7 minutes (0.25.0). The versions played different worlds, and worlds differ. These games were played in the test setup, not timed as official speedruns. The setup left out the monsters of the corruption, crimson, jungle, snow and dungeon until 30 December; with them it won 111 of 120, without 113.

**[Version history: every version, with the numbers](CHANGELOG.md)**

It plays as a ranger, with a bow, and dynamite for the Wall.

## Past the Wall

The released version stops soon after the Wall. The next steps are being built and work from practice starts with gear handed out, not in whole games yet:

- Altars, a cobalt or palladium pickaxe and the hardmode anvil: 6 of 6 worlds, in 10 to 29 minutes.
- The Destroyer, with dynamite, from a box in the sky that it builds itself: 7 of 10.
- A Molten Pickaxe with nothing given, in whole games: 5 of 400.

Still to come: the other mechanical bosses, Plantera, Golem, the Lunatic Cultist and Moon Lord. [The plan](docs/ROUTE.md).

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

## Playing together with the bot (new)

1. Go into a world in single player with your own character.
2. Open the menu (O) and click "Play with the bot: it joins as a second character".

It has its own character, things and deaths, and starts its run by itself. "Watch the bot" in the menu puts the view on it, F6 lets you steer it, "Send the bot away" ends it. Every world remembers the bot's character. Your own things stay yours; the world is the same for both, so its Wall of Flesh is yours too.
