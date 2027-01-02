namespace TerraBot.Core
{
    /// <summary>
    /// The numbers that are judgement calls rather than facts about the game. In one place so that a test run can try
    /// other values and keep whichever does better.
    /// </summary>
    public static class Tune
    {
        /// <summary>Life below which it walls in to heal, and the life it leaves at.</summary>
        public static float HealAt = 110f, HealTo = 150f;
        /// <summary>Seconds it gives a box to close while something is around, and how long before it tries again.</summary>
        public static float BoxTime = 7f, BoxAgain = 10f;
        /// <summary>How bad a hit has to look before it dodges, and how much braver each dodge makes it.</summary>
        public static float Dodge = 8f, Nerve = 2f;
        /// <summary>Extra cost per step over the surface, on a normal night and under a blood moon.</summary>
        public static float Night = 6f, BloodNight = 45f;
        /// <summary>Stop travelling and finish the fight when an enemy in plain sight is this close, in pixels. 0 is never.</summary>
        /// <summary>1: the houses go up near where it is, not only near spawn.</summary>
        public static float Nearby = 1f;
        /// <summary>1: walkers that are being left behind don't get an arrow.</summary>
        public static float Pass = 1f;
        public static float Stand = 0f, StandSeconds = 12f;
        /// <summary>Closer than this it swings a sword rather than shooting, in pixels.</summary>
        public static float Swing = 0f;
        /// <summary>1 swings the sword up close when that does clearly more damage than the bow. Off: 27 more deaths out of 342 with it.</summary>
        public static float Blade = 0f;
        /// <summary>1 weighs the air it has left against the way out, 0 turns back at fixed marks. Off: it ended up building its way up more often.</summary>
        public static float Breath = 0f;
        /// <summary>1: under water it goes on while the air lasts for the way ahead, and turns back at half a breath if it doesn't know the way out. 0: turns back once a quarter is gone, even right before the exit (Branden beat it 13 seconds to 74 there).</summary>
        public static float Puddle = 0f;  // lava that burns the feet but does not count as being in it (the game says so only when the middle of the body is in) is lava too
        public static float Below = 1f;   // the challenge through hell: stay in hell. The old goal drew it up to the surface
        /// <summary>1: with a hook, up to the last air by the hook alone, breathe hanging there, let go and dig on (Branden's way). No building up, no turning back early.</summary>
        public static float Yoyo = 1f;
        /// <summary>1: the lid over its own hole goes on under water too. What is in the hole sinks down with it, air stays above, and a jump is a breath.</summary>
        public static float Plug = 1f;
        public static float Lungs = 1f;   // 2: and the planner may use life as air
        /// <summary>Straight up when out of breath, and straight down when caught out at night (off: no fewer deaths with it). 0 is off.</summary>
        public static float Air = 1f, Dig = 0f, Lid = 1f, Guard = 1f;
        /// <summary>1 fights the Eye of Cthulhu on the way, 0 leaves it out.</summary>
        public static float Eye = 0f;
        /// <summary>Minutes at most in the caves before going to hell.</summary>
        public static float Cave = 40f;
        /// <summary>1 keeps out of the underground desert: Antlion Chargers and rolling cactus are what kills in the caves.</summary>
        public static float Dunes = 1f;
        /// <summary>Throws a grenade at a Bone Serpent when it catches at least this many parts of it. 0 never does.</summary>
        public static float Grenades = 3f;
        /// <summary>Waits for the Voodoo Demon on the best stretch of the bridge, this many tiles long. 0 patrols all of it.</summary>
        public static float Haunt = 0f;
        /// <summary>How far off, in pixels, it walks toward a Voodoo Demon. They are born 1000 to 1300 out, and are let go of when nobody comes near.</summary>
        public static float Seek = 1700f;
        /// <summary>Seconds it will spend on a Voodoo Demon that turns up while the bridge is being built.</summary>
        public static float Early = 40f;
        /// <summary>A room for the Guide over the lava. He moves in at night, and with the floor gone there is no need for a doll.</summary>
        public static float Lodge = 1f;
        /// <summary>1: a stick of dynamite through the wall for the Guide's floor, instead of the pickaxe.</summary>
        public static float Blast = 1f;
        /// <summary>1: tries harder for a room for the Guide: less than perfect places, with less wood, and another place after a failed one.</summary>
        public static float Rooms = 0f;
        /// <summary>1: digs him out at nine tenths of its life, without waiting another 75 seconds for the rest.</summary>
        public static float Eager = 1f;
        /// <summary>Houses with roof and inner walls of platforms: half a wood each, and hardly any dirt to dig. The ends stay solid, zombies walk through platforms.</summary>
        public static float Planks = 1f;
        /// <summary>Speed potions the moment they help, bottled jumps worn, and long drops ended with one.</summary>
        public static float Hurry = 1f;
        /// <summary>The hook: a throw has to save this many ticks. 0 leaves it in the bag.</summary>
        public static float Hook = 25f;
        /// <summary>Pyramids in sight are looted, and flying on what is in them.</summary>
        public static float Tomb = 1f, Glide = 1f;
        /// <summary>Close narrow holes overhead while digging down.</summary>
        public static float Cap = 1f;
        /// <summary>Climbing with the hook: up the wall, a block underfoot, and again.</summary>
        public static float Climb = 1f;
        /// <summary>1: up a building it hooks the platform overhead and jumps up through it, where it would stack blocks. Seen from Branden, who was faster that way.</summary>
        public static float Rungs = 0f;
        /// <summary>Longest dive it plans, in ticks of real time. A full breath lasts 1400.</summary>
        public static float Dive = 850f;
        /// <summary>Bombs and a rope straight down to hell.</summary>
        public static float Shaft = 1f;
        /// <summary>1: routes are planned with the hook: to a wall or ceiling, one block underfoot, on from there. 0: only shortcuts along a route on foot.</summary>
        public static float Route = 0f;
        /// <summary>1: a vein is mined out before it sets up to smith. 0: as soon as there is enough for one piece.</summary>
        public static float Lode = 1f;
        /// <summary>1: out of breath twice in the same water, and the way goes around it. 0: down and up again for as long as it takes.</summary>
        public static float Pool = 0f;
        /// <summary>1: went for hell without dynamite, woke up at home, and he who sells it has moved in: buy it now, not after the bridge. 0: straight down again.</summary>
        public static float Errand = 0f;
        /// <summary>1: the Guide lives over the lava, so no doll is needed. 0.5: the usual 20 sticks will do. 1: 24, and with fewer it goes and buys them (no gain). 0: with money for more than it has it waited for a doll, for good. 2: hurt, it gets well next to his room as well, not on patrol (lost: 78 of 98 hunts won against 86).</summary>
        public static float Settled = 0.5f;
        /// <summary>The bridge: how much of its life is enough to build on while no potion can be drunk yet. 0: under 80% it stands and waits, up to a minute.</summary>
        public static float Onward = 0f;
        /// <summary>Yanking itself along: a throw at the floor ahead is worth it from this many ticks saved, however long the rest of the way is. 0: every throw has to save a fifth of the whole way.</summary>
        public static float Yank = 30f;
        /// <summary>The bridge under fire. 1: sidesteps what would hit and keeps building, instead of walking off from every shot in sight. 2: also shoots whoever fires at it before it lays the next block. 0: walks off.</summary>
        public static float Poise = 1f;
        /// <summary>1: no arrow into a block. Against the Wall every shot is flown ahead first, the arrow counts at its full width, and when one enemy is behind a block the next one is aimed at.</summary>
        // Sure: 0.5 only in the fight with the Wall, 1 everywhere.
        public static float Sure = 0f;
        /// <summary>1: woke up at home short of dynamite, with the man who sells it right there: that before arrows and potions, after every death. 0: only the Merchant, once a trip.</summary>
        public static float Supply = 0f;
        /// <summary>Blocks for the bridge out of dirt and mud wherever the way down passes some; stone only in the last so many rows above hell. 0: a tunnel right below the first stone.</summary>
        public static float Soft = 0f;
        /// <summary>1: the Guide's room, once blown to pieces, is built again from the nearest piece of deck that still stands, the way back to it doesn't count as building time, and what fails is tried somewhere else. 0: it tried to lay a floor in mid-air, gave up after 150 s, and never had a room again.</summary>
        public static float Anew = 1f;
        /// <summary>Hardmode, and still the bow and armor from before: nothing out there is worth a fight. 1: swings away along its route, takes no risk in passing. 2: also walls itself in and heals much earlier. 0: as ever.</summary>
        public static float Meek = 0f;
        /// <summary>While meek: what a tile of open cave costs the planner, in ticks, so that it digs its own way through the rock instead, where nothing can get at it.</summary>
        public static float Mole = 0f;
        /// <summary>1: after the Wall it gets away from its own last sticks before it heals, crafts or goes for the loot.</summary>
        public static float Wicks = 1f;
        /// <summary>1: after the Wall it fetches the Pwnhammer and the rest of what it dropped.</summary>
        public static float Spoils = 1f;
        /// <summary>1: on open stretches of a trip the movement network drives (Pilot.cs). WheelLeast: only if the stretch takes the old legs at least so many ticks.</summary>
        /// <summary>1: stuck for 40 seconds, and the movement network gets the keys for up to 20.</summary>
        public static float Rescue = 0f;
        public static float Wheel = 0f, WheelLeast = 120f;
        /// <summary>1: with the Molten Pickaxe made it goes for the Pwnhammer again, if it gave up on it right after the Wall (15 of 72 games).</summary>
        public static float Encore = 1f;
        /// <summary>1: past the Wall it goes again for whatever is missing until the Destroyer is dead. 0: it stops after the first try. 2: without a hammer only that, with the bed left in hell until it has it.</summary>
        public static float Stubborn = 1f;
        /// <summary>From so many rows of lava over the Pwnhammer on it digs a tunnel through the rock to within reach of it. 0: never, as before; then half of those were never picked up.</summary>
        public static float Sunk = 3f;
        /// <summary>1: it jumps into the lava for the Pwnhammer. In Classic the bag stays when it dies, so it wakes up with it.</summary>
        public static float Martyr = 1f;
        /// <summary>1: with a bed along it sleeps in the sky box until dark, before the Destroyer: time runs five times as fast.</summary>
        public static float Nap = 1f;
        /// <summary>1: wears the Ranger Emblem the Wall may drop (15% more arrow damage). It used to sell it.</summary>
        public static float Badge = 1f;
        /// <summary>Seconds it may spend on a cobalt or palladium repeater, right after the first altar, before anything else for the worm.</summary>
        public static float Arm = 900f;
        /// <summary>1: the planner finishes a trip to the shop even when the plan no longer needs it. 0: as before, it could stand there with nothing to do for the rest of the game.</summary>
        public static float Basket = 1f;
        /// <summary>Within so many tiles of its bedroom in hell it mends it when the bed doesn't work, and it leaves it by the door. Until the Molten Pickaxe is made. 0: off.</summary>
        public static float Keep = 0f;
        /// <summary>1: after the Destroyer on to Skeletron Prime and the Twins. 0: it stops there.</summary>
        public static float Mechs = 1f;
        /// <summary>Up to this far it also shoots what the game's line of sight does not see but an arrow would reach: in a corner it stood there and let itself be shot. 0: off.</summary>
        public static float Peer = 260f;
        /// <summary>1: when "dodging" means standing in a corner and losing life without a shot, it stops that and gets on with what it was doing. 0: off.</summary>
        public static float Nook = 0f;
        /// <summary>1: on the way to the altars it knows what it is doing after a death: back to the altar it saw instead of a tunnel at home, the walk back is no lost time, no second look at a stretch without altars, and no search for corruption in hell. 2: the same patience on the way to souls and chunks. 0: as before.</summary>
        public static float Retrace = 2f;
        /// <summary>1: no stopping to hunt for chunks before the first altar is broken (it pays for the bow). 0: hunts on the way there.</summary>
        public static float Straight = 1f;
        /// <summary>Minutes of walking back it is given for one altar before it may do something else.</summary>
        public static float RetraceMax = 15f;
        /// <summary>Minutes it may spend before hell on the six rotten chunks or vertebrae the Mechanical Worm needs: before the Wall falls that is easy, afterwards it takes 200 seconds apiece.</summary>
        public static float Meat = 0f;
        /// <summary>Only for the test rig: 1 counts the biomes like the real game does.</summary>
        public static float Biomes = 2f;
        /// <summary>Arrows for a hardmode trip. With what was left after the Wall it was out of them after a few minutes and stood there with a bow for a club.</summary>
        public static float Fletch = 1200f;
        /// <summary>Seconds it digs on for hardmode armor once it has the repeater. Ten minutes of it never gave a full set.</summary>
        public static float Mail = 0f;
        /// <summary>Seconds it hunts for chunks while breaking altars. In hardmode hardly any drop: 0, they are fetched before the Wall.</summary>
        public static float Chunks = 0f;
        /// <summary>1: a route that is being worked out is not thrown away by the next flinch at the same place. 2: nor when it hops about there.</summary>
        public static float Flinch = 2f;
        /// <summary>1: dynamite over the edge of the platform at the Destroyer.</summary>
        /// <summary>The box over the Destroyer: this many rows over the ground, and how far to look for low ground.</summary>
        public static float Rise = 62f, Scout = 0f;
        /// <summary>Seconds for twenty pieces of obsidian on the way down to hell (needs Obsidian, Pails, Pour). 0 is off.</summary>
        public static float Glaze = 0f;
        /// <summary>Rows below the middle between caves and bottom where it looks for water and lava together. 0: higher up, as before.</summary>
        public static float LavaRow = 0f;
        /// <summary>Buckets for it. One brings about five pieces.</summary>
        public static float Buckets = 3f;
        /// <summary>After the Wall in a whole run: the planner goes on, Molten Pickaxe, Mechanical Worm, Destroyer.</summary>
        public static float Beyond = 0f;
        /// <summary>Seconds for a bed and walls to take along to hell (needs Bed). 0 is off.</summary>
        public static float Bunk = 0f;
        /// <summary>How much it minds a thin vein or lava below when it blasts for ore.</summary>
        public static float Bother = 0f;   // an enemy that takes longer than this many seconds to kill isn't stopped for, unless it is on top of it
        public static float Blasts = 1f;   // bombs go where they reach the ore, by the exact circle of the game, and never under lava. 0: anywhere within an arm's reach, as before
        public static float Rich = 1f;
        // The planner (Quest). tools/evolve.py changes these by itself: one per line, so that it can.
        /// <summary>Seconds by which altars, chunks and souls are liked better than their price says: what to do first.</summary>
        public static float AltarFirst = 200f;
        public static float MeatFirst = 0f;
        public static float SoulFirst = 0f;
        /// <summary>How far aside for ore on the way to something else; how much cheaper what it is at already looks; seconds without headway before it does something else.</summary>
        public static float Aside = 45f;
        public static float Loyal = 0.6f;
        public static float Patience = 240f;
        /// <summary>Seconds a block of way counts for; columns it paces to either side while hunting; rows below the caves' top where it hunts.</summary>
        /// <summary>1: looks for corrupted land in the caves, where its stripes run through aslant, not just under the surface. Wary: routes keep away from what is on screen and takes this part of the life or more in one hit.</summary>
        public static float Deeper = 0f;
        public static float Wary = 0f;
        public static float WayCost = 0.12f;
        public static float Pace = 22f;
        public static float HuntDeep = 40f;

        public static float Bombard = 0f;
        /// <summary>1: with obsidian in the bag it blasts hellstone after the Wall and makes the Molten Pickaxe, then molten armor.</summary>
        public static float Molten = 0f;
        /// <summary>Blocks for the bridge by digging straight down wherever there is solid rock underfoot; a tunnel sideways only in the last so many rows above hell. 0: only the tunnel, right below the first stone.</summary>
        public static float Sink = 160f;
        /// <summary>In hell with fewer blocks than this it digs up ash until it has 150 more than that, before it starts a bridge. 0: starts with what it has, even with none.</summary>
        public static float Refill = 450f;
        /// <summary>Obsidian it wants in the bag: what is in sight on its way through the caves is taken along, with the pickaxe or a bomb. A hellstone bar takes one, the Molten Pickaxe twenty. 0: walks past it.</summary>
        public static float Obsidian = 0f;
        /// <summary>Buckets it makes of spare iron or lead, at most, for water to pour on lava where it doesn't find enough of it. 0: none.</summary>
        public static float Pails = 0f;
        /// <summary>1: empties them over the first lava with firm ground next to it, in the caves. 0: carries them full to hell, for after the Wall.</summary>
        public static float Pour = 0f;
        /// <summary>Minute of the run from which it leaves the caves for hell with what it has, to have the bridge by the second night. 0: stays until it is strong and rich enough.</summary>
        public static float Curfew = 0f;
        /// <summary>1: on its way along the bridge it goes through a crater to the other side, instead of back up where it came from, for good.</summary>
        public static float Through = 1f;
        /// <summary>A Voodoo Demon under solid rock, where no window can be opened: after so many seconds it is left behind, for the next one to be born. 0: walks up and down above it for as long as it lives.</summary>
        public static float Shun = 0f;
        /// <summary>1: no perfect place for the Guide's room on the whole bridge, then one with a step next to it, or with rock under the floor that a stick will take along.</summary>
        public static float Loose = 0f;
        /// <summary>1: walls and platforms of the Guide's room out of stone when wood is short. 16 wood will do instead of 34.</summary>
        public static float Stony = 1f;
        /// <summary>1: at home with too little wood for the Guide's room, some trees before going down again.</summary>
        public static float Logs = 1f;
        /// <summary>What a row of height costs when it looks for a place to blast down from, in ticks. 0: the nearest place, even on top of a mountain.</summary>
        public static float Low = 0f;
        /// <summary>How far it goes out of its way for gems while it has no hook yet.</summary>
        public static float Gems = 24f;
        /// <summary>Which way to go down in the caves: 1 keeps to the side the jungle is on (test only, it is told which), 0 the old way.</summary>
        public static float Jungle = 0f;
        /// <summary>Finishes a crossing in the caves, even where the way leads up.</summary>
        public static float Cross = 1f;
        /// <summary>How far out of its way it goes for a pot until it has the 50 silver the Merchant wants to see.</summary>
        public static float Silver = 0f;
        /// <summary>1: until there are 50 silver for the Merchant, no ore, only chests, crystals and pots.</summary>
        public static float Rush = 0f;
        /// <summary>1: hangs a new rope from wherever a shaft ended with bombs left.</summary>
        public static float Relay = 0f;
        /// <summary>1: goes up for air only where the pocket stays dry, and looks further to the sides for one.</summary>
        public static float Pocket = 0f;
        /// <summary>1: the hook as a lifeline when nothing else keeps it out of lava.</summary>
        public static float Line = 1f;
        /// <summary>1: swaps the hot tiles on its way for plain blocks before it steps on them.</summary>
        public static float Pave = 1f, Rearm = 1, Trap = 35, Fresh = 1, Disarm = 1, Unweb = 0, Spiders = 0, Hearts = 1, Dawn = 0;
        /// <summary>Tiles of bridge, at most 520, and blocks in the bag before it goes down for it.</summary>
        public static float Span = 520f, Blocks = 650f;
        /// <summary>Wood in the bag before it goes down into the caves. 0 is whatever the houses left over.</summary>
        public static float Timber = 60f;
        /// <summary>1: 24 sticks are enough to go without another trip home, and a flooded hole that took its breath four times is left alone.</summary>
        public static float Lean = 0f;
        /// <summary>1: goes home to see to the Guide when he is dead or has no room, and doesn't let the lifeline catch it over and over in one spot.</summary>
        public static float Widow = 0f;
        /// <summary>1: knows that cobweb stops a fall, lets go of a hook that leads nowhere, and gives a lost girl a wide berth.</summary>
        public static float Knot = 1f;
        /// <summary>1: the hook may end a dodge, by swinging on along the route, and no dodge breaks into a swing.</summary>
        public static float Evade = 0f;
        /// <summary>1: knows a pyramid by its tunnel as well, down in the caves.</summary>
        public static float Under = 1f;
        /// <summary>Tiles it stays away from the ends of the bridge while it hunts. New monsters turn up 62 to 84 tiles away, where there is ground.</summary>
        public static float Rim = 40f;
        /// <summary>Copper it wants to be worth before it leaves the caves for good. 0 doesn't look.</summary>
        public static float Cash = 50000f;
        /// <summary>1: off a hot floor in long jumps, with one decision and no second thoughts.</summary>
        public static float Leaps = 1f;
        /// <summary>1: a soft landing also where only one foot comes down in water, thin ice is no floor to fall on, and no deep drop where a fall killed it before.</summary>
        public static float Footing = 1f;
        /// <summary>1: a bump in the deck is still the deck.</summary>
        public static float Bump = 1f;
        /// <summary>1: from the caves straight on to hell while there is no Demolitionist yet, home for dynamite after the bridge.</summary>
        public static float Ahead = 1f;
        /// <summary>Sticks for the Wall before the first bomb for the shaft. With 24 it lost four first fights in ten, out of sticks; with 39 one in twenty-five.</summary>
        public static float Sticks = 36f;
        /// <summary>1: a roof of blocks over its head when water runs down the shaft.</summary>
        public static float Roof = 0f;
        /// <summary>How much stone is kept for arrows on the way through hell.</summary>
        public static float Quiver = 24f;
        /// <summary>Picks the place to drop the doll from all of the bridge, before walking there; and only where the lava is deep enough to burn it.</summary>
        public static float Lips = 1f;
        /// <summary>So many monsters stuck below, and it goes to its other place.</summary>
        public static float Clog = 2.5f;
        /// <summary>Seconds it waits for somebody to move in before it goes to build the bridge. 0 waits as long as it takes.</summary>
        public static float Idle = 0f;
        /// <summary>1 brakes at the edge of a deep drop when no jump works out.</summary>
        public static float Brink = 1f;
        /// <summary>Extra cost of landing next to a pressure plate.</summary>
        public static float Plates = 90f;
        /// <summary>Or sooner, with this much life and defense.</summary>
        public static float Hearty = 120f, Plated = 4f;
        /// <summary>Life plus fifteen times defense that will do as well: plenty of the one makes up for the other.</summary>
        public static float Sturdy = 0f;
        /// <summary>1 brings a bed to hell and sets the spawn point there.</summary>
        public static float Bed = 0f;
        /// <summary>Dynamite at the Wall: this much further ahead than it gets in one fuse, give or take Slack. 0 is the old fixed distances.</summary>
        public static float Bow = 1f, Lead = 0f, Slack = 110f;
        /// <summary>Tiles it patrols on the bridge before turning around. 0 is the whole length.</summary>
        /// <summary>Destroyer: how high the platform is over the highest ground around, and how far from its pillar.</summary>
        public static float Perch = 50f, PerchGap = 45f, PerchHalf = 26f;
        /// <summary>How long the jump key stays down for each block of a pillar.</summary>
        public static float Hop = 1f;
        /// <summary>1 goes back down to hell the way it went before.</summary>
        public static float Trail = 1f;
        /// <summary>1 looks over the land roughly before planning a long trip, and how firmly it then goes by that.</summary>
        public static float Flow = 1f, FlowGreed = 1.3f;
        /// <summary>1 keeps to its path through a dodge, and notices when it is pacing up and down.</summary>
        public static float Hold = 1f;
        /// <summary>1 knows how worms, bats and slimes move, 0 guesses the same for all.</summary>
        public static float Models = 1f;
        /// <summary>How many ticks ahead a dodge is weighed, and how long it sticks to one.</summary>
        public static float Look = 100f, Commit = 9f;
        /// <summary>Seconds of walking and digging a bit of ore or a pot is worth. 0 finds out the hard way.</summary>
        public static float Weigh = 9f;
        /// <summary>1 doesn't wall itself in with a worm around. 1 keeps shooting while it gets off hot ground, and walks away from whatever is there.</summary>
        public static float Open = 1f, HotFight = 1f;
        /// <summary>1 keeps the bow at point blank. 1 aims by the way the target moves. Range at which it stops digging to shoot. How much a point of life makes a target less attractive.</summary>
        public static float Point = 1f, Aim = 1f, Hands = 190f, Weak = 0.5f;
        /// <summary>1 weighs dodges of two moves in a row as well.</summary>
        public static float Plans = 0f;
        /// <summary>Extra cost of a step through a spider nest. 1 doesn't try to dodge while stuck in cobweb.</summary>
        public static float Nest = 90f, Web = 1f;
        /// <summary>1 digs itself out of sand first. 1 sticks to one way off hot ground (off: it changes nothing).</summary>
        public static float Sand = 1f, Steady = 0f, Cool = 1f, Toast = 25f, Breather = 0.3f;
        /// <summary>Part of its life below which it drinks a potion.</summary>
        public static float Drink = 0.42f;
        /// <summary>Columns of the bridge it should have seen in two and a half minutes of hunting, or it goes to the other end.</summary>
        public static float Roam = 260f;
        /// <summary>At the Wall: extra distance, range at which small fry gets shot between throws and instead of one, 1 for all kinds and not only bats, and the hurt a hop has to save.</summary>
        public static float WallGap = 0f, WallNear = 335f, WallClose = 105f, WallHungry = 0f, WallHop = 5f;
        /// <summary>
        /// The Wall fight, all numbers the tuner may turn: how far ahead it runs in the three stages of the Wall's life and where those begin, how far a stick may be thrown in each and at least,
        /// how it is thrown, how dangerous lasers and the Hungry count, what a hop and a dash cost, and how it keeps away from its own sticks.
        /// </summary>
        public static float WGap1 = 680f, WGap2 = 750f, WGap3 = 925f, WHp1 = 0.84f, WHp2 = 0.62f, WMax1 = 755f, WMax2 = 825f, WMax3 = 955f, WMin = 370f, WDown = 70f, WBack = 100f, WLoft = 820f, WLoftHp = 0.5f,
            WLaser = 1.65f, WHungry = 1.35f, WJump = 9f, WNear = 135f, WHopBase = 2f, WDash = 1.5f, WFuse = 145f, WClear = 235f;
        /// <summary>Playing it out first: on, how close something has to be, how many ticks ahead, what is not worth dodging, and what getting on is worth.</summary>
        public static float Peek = 1f, PeekNear = 600f, PeekFar = 90f, PeekCare = 0.02f, PeekHunt = 0.3f, PeekPrey = 1f, PeekWay = 0.1f;
        /// <summary>1 looks ahead with strangers around as well, by the rougher rules it has for them.</summary>
        public static float PeekWild = 1f;
        /// <summary>This close, an enemy counts even without a clear line of sight.</summary>
        public static float Close = 130f;
        /// <summary>1 holds fire when the arrow would hit a block on the way.</summary>
        public static float Clear = 1f;
        /// <summary>The end of the Wall: 1 finishes it with arrows, from this close, and with this many arrows to go; sticks go this far ahead once it runs.</summary>
        public static float Finish = 0f, FinishGap = 600f, FinishShots = 0f, Late = 150f;
        /// <summary>How much the judge's opinion counts, after how many ticks of looking ahead it is asked, and from what outlook on it moves without a hit in sight. Explore is for teaching it.</summary>
        public static float Judge = 0.3f, JudgeAt = 40f, JudgeCare = 0.25f, Explore = 0f, Gen = 1f;
        /// <summary>In a fight: how fast it calms down, how much better a dodge has to be, when it thinks two moves ahead, what a jump costs, from how far it sees them coming.</summary>
        public static float Calm = 0.04f, Gain = 1f, PlanAt = 4f, Leap = 0f, See = 600f;
        /// <summary>Extra damage it counts for what sets it on fire, and extra for a hit that kills. How much hurt ahead makes it think again halfway a dodge (0 is never). 1 tries more kinds of jumps.</summary>
        public static float Scald = 0f, Fatal = 0f, Again = 0f, Fine = 0f;
        /// <summary>1 drinks when the next hit could kill. Part of its life below which it takes fighting potions.</summary>
        public static float Mortal = 0f, Sips = 0.75f;
        /// <summary>The same two while hunting on the bridge, where being careful only means waiting longer.</summary>
        public static float HuntCare = 0.7f, HuntSee = 420f;
        /// <summary>How bad: thorns, a long fall, ending up in lava, head under water. How much more a hit counts the sooner it comes, and what getting along is worth.</summary>
        public static float Thorns = 45f, Plunge = 70f, Burn = 120f, Head = 8f, Soon = 1.6f, Press = 0.012f;
        /// <summary>Which one it shoots: more for one that hits hard, and more for the one it is shooting at already.</summary>
        public static float Fierce = 0f, Stick = 0f;
        /// <summary>1 looks where it is going to come down on the bridge.</summary>
        public static float Holes = 0f;
        /// <summary>How fast and how far down before a fall counts as one.</summary>
        public static float FallV = 6f, FallD = 9f;
        /// <summary>1 clears the spot a step starts from when it is not in it yet.</summary>
        public static float Body = 1f;
        /// <summary>Seconds it goes out of its way for a life crystal it happens to see, whatever it is doing.</summary>
        public static float Dip = 7f;   // life crystals under water: taken if there is air at most this many blocks above them. 0: left alone, as before
        public static float Grip = 0f;   // no hell without a hook: at most this many more minutes in the caves to get one, and gems count double meanwhile
        public static float Snatch = 15f;
        /// <summary>A chest in sight while cutting wood or digging dirt up top is emptied first, if it is no more seconds away than this.</summary>
        public static float Crate = 15f;
        /// <summary>The network that steers in a fight: 0 off, 1 when it is time to dodge, 2 whenever something it knows is this close. Which one: 0 is pilot.bin, n is pilotn.bin.</summary>
        public static float Pilot = 0f, PilotNear = 260f, PilotGen = 0f;
        public static float Leg = 200f;
        /// <summary>1 walls in on the bridge too when hurt and out of potions.</summary>
        public static float HellBox = 0f;
        /// <summary>After each leg it goes back this many tiles, then on again: what appeared behind it gets a chance to catch up. 0 turns around for good.</summary>
        public static float Back = 70f;
        /// <summary>Platform windows spread over the bridge, so that what gets under it comes up and gets shot instead of taking up room. 0 is none.</summary>
        public static float Glass = 0f;   // 12 before it went to the demons by itself. Now they only cost: a minute to put in, one to brick up, and a holed deck in the fight
        /// <summary>1: looking ahead, hot tiles hurt as in the game: 5 life every 10 ticks, and life grows back. Before, they cost twice that.</summary>
        public static float Ember = 1f;
        /// <summary>How far it shoots, in pixels.</summary>
        public static float Range = 520f;
    }
}
