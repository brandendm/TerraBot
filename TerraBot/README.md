# TerraBot

Goal: speedrun Terraria (Moon Lord, Normal, random worlds) using only the inputs a player has.

## Layout
- `Core/Grid.cs`: what a tile means to the bot (solid, hurts, minable, how long to mine)
- `Core/Ghost.cs`: copy of the player's physics. Matched the real game to 0.0 px over 300 random jumps
- `Core/PathFinder.cs`: A* over standing spots, costs in game ticks. Also holds the goals
- `Core/Runner.cs`: turns path steps into inputs, restocks blocks, finds air, notices when stuck
- `Core/BotPlayer.cs`: applies the inputs once per tick
- `Core/Fighter.cs`: predicts enemies, dodges, picks weapon and aim
- `Core/Gear.cs`: wood, stone, workbench, crafting, armor, and the healing shelter
- `Core/Caver.cs`: explores caves for chests, life crystals, pots and ore (only what would be on screen)
- `Core/Smith.cs`, `Core/Stash.cs`: ore to armor and tools; accessories, potions, junk
- `Core/Bosses/`: boss fights, one job each
- `Core/PickUp.cs`: collects what a boss dropped
- `Core/HellRun.cs`: down to hell, bridge, guide doll
- `Core/Burrow.cs`, `Core/Tune.cs`: digging in at night; the numbers tests may vary
- `Core/DirtRun.cs`: gathers dirt on the surface for boss runways
- `Core/IJob.cs`: the shape every job has. New work goes in as a new job
- `UI/Viewer.cs`, `UI/FastForward.cs`: for the viewer only (night vision, free camera, speed)
- `UI/`: overlay, keys, `/bot` command

## Rules
- No teleporting, spawning items or editing tiles. Inputs only
- Everything it does goes to `TerraBot-log.txt` in the tModLoader save folder

## Tried and dropped
Sitting out nights in a shelter (`Shelter.SitOutNights`): fewer coast runs finished than pushing on.

## Known problems
- Waiting for a Voodoo Demon is luck: typically 14 minutes, now and then over an hour
- The Demolitionist sometimes moves in late, and without him there is no dynamite
- Lava, hot floors and Hellbats are most of the deaths in hell, Wall Creepers and the underground desert most of those in the caves
- Gearing up in the caves is the longest part, close to 40 minutes

## Where it is
It beats the Wall of Flesh in 129 of 144 whole games on random small worlds, typically after about 78 minutes. See the main README.

## Next
Fewer deaths and less time up to the Wall, then Hardmode. Class for the first full clear: ranger.
