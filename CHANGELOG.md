# Version history

How TerraBot got from "dies on the way down" to beating the Wall of Flesh in 98 of 100 worlds. Newest first. The details, including everything that failed, are in [docs/METHODS.md](docs/METHODS.md).

## Next version

- **Obsidian:** it makes a gold or platinum pickaxe before it looks for obsidian (at most five minutes, else it doesn't look), and empties all its buckets over the same lava instead of one here and one there. 100 worlds: 65 games with the 20 pieces for the Molten Pickaxe against 48. Molten Pickaxes 46 against 44, so no gain there yet.
- Cleaned up: 30 settings that had lost their tests are gone, with the code behind them. It plays exactly the same.

## 0.28.3 (1 January, evening): no more standing in corners

- Squeezed into a corner it thought it could not see a monster its arrows would reach, and stood there until it was dead (Branden saw a bot do nothing and die). On 120 worlds that was logged 306 times before and 7 times now. Molten Pickaxes 55 against 49, altars 40 against 29, worms 14 against 10, all of it perhaps luck; Wall (112 each) and deaths (about 30 a game over 150 minutes) as before.

## 0.28.2 (1 January): underwater caves, and what comes after the Destroyer

- **Underwater caves:** it covers its own hole against the water, and goes up for air with the hook and back down. 110 worlds each: 108 won against 103, 1.95 deaths a game against 2.80, about 5 minutes faster counted over all games (twice the margin of error).
- **After beating the Destroyer it stood still and got killed over and over** (Branden saw it on his phone). A finished fight never gave the controls back. Now it goes on to Skeletron Prime. Checked by replaying the same game; it has not fought Prime in a whole game yet.
- **"That was dumb" no longer needs GitHub:** pick what it should have done, and one line is copied, to paste to Claude.
- In test: in corners it stood still with a tool in its hand, because it thought it could not see a monster its arrows would reach.

## 0.28.1 (1 January): the real games on your phone

- The page `phone/index.html` shows the real games in a browser, with films in pixel art of its own.
- Real games has a button **Pictures for my phone**: it packs the pictures of your own game into a file for your own phone, so that the films there look like Terraria. The file is never sent anywhere.
- The bot itself plays the same as in 0.28.0.

## 0.28.0 (1 January): real games, and "that was dumb"

- **REAL GAMES** (network menu): twelve bots play whole real games on GitHub all day, each in a world of its own. See how far each is, watch a film of every death, every place it got stuck and of what it does right now, and press THAT WAS DUMB to tell it what it should have done. Stuck on its way somewhere? "Show them how" puts you in that very spot.
- **THAT WAS DUMB in your own run**: a button next to the bot's panel. The last minute is saved as a film and you pick what it should have done. "Run away from that", "Heal first", "Don't go there" and "Stop that" work at once, the first two in every later run too. The rest are kept for Claude to build in.

## 0.27.2 (1 January): it asks for help in the real game

- **"I'M STUCK. Can you show me?"** When the bot plays the real game and stands at one spot for 40 seconds with a way to go, knows no way to its next goal, or dies four times at one place, it asks. Take over, get past it with your own keys, give it back: it plans on from there. The spot is kept for the crowd.
- **New place in the crowd: "stuck in real games"**: your own spots, and those where the test games on GitHub got stuck as soon as they are collected.
- **Explanations in the menu**: point at GOOD, BAD, Skip or NEXT TRY and it says what it does. A Help button explains the rest, in the crowd and in the swarm.
- **Stop leads back to the network menu**, not out of everything.

## 0.27.1 (1 January): a fairer Bad

- **Bad on a bot that made it** now means "made it, but not well": a small push, and only for those as slow or slower. Before, it also counted against all that were quicker.
- **The swarm's page says "on paper"** and shows how far real games get.

## 0.27.0 (1 January): the whole game as a swarm, and showing them how

- **THE WHOLE GAME** (network page): 50 to 200 runs at once on a map from the start to Moon Lord, each deciding what to get or fight next. Rate whole runs or click single decisions, let them start later in the game, or try **your own idea**: two teams follow it, two don't, and you see which is faster. It is a board game with the bot's real step times, not the real world; fights after the Twins are still guesses.
- **SHOW THEM HOW**: you play one of the bots yourself, in the same spot with the same gear, and all four teams copy you. In the test one shown run took them from 0 to 75% on a pit of lava nobody had ever jumped.
- **Start closer**: where nobody makes it, they begin nearer to the flag and move back as they learn. It does not get them over one single hard jump (0% before it, 100% behind it, in 24 tries). Then the game says that they need you.
- **SEND THIS SPOT TO GITHUB**: opens a page in your browser with the spot and your own run on it. Press the green button there and the learners practise it. The Movement page shows how it comes along. Nothing is sent before you press it. The page is public.
- **Live from GitHub**: the leading learner is fetched while you train, and takes the place of the weakest team.

## 0.26.38 (1 January): coaching made simple

- **The crowd waits for you.** After every try it stops, shows you one run after the other again, and you say GOOD, BAD or Skip. The next try begins when you press NEXT TRY.
- **Good and Bad next to every bot** in the list. "Bad" during a run takes the bot out at once. Your word also counts, half as much, for all bots that did the same.
- **Plain words**: four teams, Red, Yellow, Green and Blue. Learning is on from the start.
- **Films show the real ground**: the blocks, walls, trees, water and time of day of the world they were made in. Older films still play, with the old simple ground.

## 0.26.37 (1 January): the newest movement network

- The winner of last night's round, 15 million trips of practice in eight learners. On worlds it never saw, on foot 38 to 48%, Amethyst Hook 74 to 83%, iron pickaxe 67 to 87%. Lava and cactuses with pickaxe and hook: 89 and 96%.

## 0.26.36 (1 January): train networks in the game

- **TRAIN THEM** (Movement page, Watch a crowd). Four families of networks learn on this computer from what the crowd does. Praise or prune single bots or whole families; every fifth try the weakest family is pruned and the best one splits. On test lessons: 46% made it before and 95% after 25 tries, and 72% became 93%, with nothing lost elsewhere.
- **An exam guards it.** Yours is only saved if it does better on places nobody practised on, twice, by more than luck. It then appears as "Yours" next to the learners.
- **The newest best networks come from GitHub by themselves.** Every two hours all learners take the same exam there, and the winner becomes "Best so far" here. Can be switched off.
- **Five kits found by evolution against the Twins**, to watch on the Twins page. All the best ones carry a Spider Staff.

## 0.26.35 (1 January): films of the fights, and missions

- **Every fight and race of the bots is filmed** and can be watched again in any world: time line with every hit, second phase and death marked, pause, slow motion to 4x, back and forth, "Before a hit", one bot or the free camera. "Watch it again" right after a fight, or "Films" on the Twins and Movement pages.
- **Records are kept until somebody beats them**: fastest win, least damage taken, closest call, for each kind of fight and number of bots. The last twenty are kept too, and any you choose to keep.
- **The best fights of the test games come from GitHub** (`films/`). Your own stay on your computer; your own turns are never filmed.
- **Missions when building lessons**: what the networks are worst at, as little building jobs (cactuses, lava, sand, spikes, monsters). Open a saved lesson again and it says how many make it now, and how many did when you built it.

## 0.26.34 (1 January): see the marks, give your own, and five against the Twins

- **The marks, as they are given.** In the crowd, "+ closer", "- hurt", "-3 lava" float up from the bots. The leaderboard shows everybody's total: green is above the average of the crowd (more of that from now on), red below (less). For the bot you follow it says where its marks come from. These are exactly the marks of the real practice.
- **"Well done!" and "Not like that"** for the bot you follow. Your vote never changes the marks, so nothing can be spoilt by it: a praised run becomes an example if it arrives and was better than the average, a scolded one makes its place come up more often.
- **Several networks against one pair of Twins** (1, 3 or 5), which then have that many times their life. Boss life on top with whom they are after, life over every head, and a table with damage, damage a second and how long each was chased. All with the same weapon or a different one each.
- **Change gear, weapon, armor, monsters and number while watching**, in a row of buttons under the bar. It begins again at once; no going back through the menus.
- **Practice can take lessons** from empty halls, with safeguards: a tenth of all trips at most, none that nobody can manage.

## 0.26.33 (1 January): build lessons, a leaderboard, real characters

- **Build a lesson** (Movement page, Watch a crowd, BUILD A LESSON): paint lava, cactuses, sand, spikes, walls and platforms with the mouse, in a place of your world or in an empty hall, set start and goal, and let up to 200 bots try it. A bar says what the lesson is worth: best is what some of them manage and most don't. Lessons can be saved and opened again. Nothing in the real world changes. Branden's idea.
- **Leaderboard** on the right: everybody's place, health and time, or what killed them. Click a row to follow that bot.
- **Real characters** in the crowd, each with its own hair and clothes, drawn once and then used as pictures, so 200 cost next to nothing.
- **A golden line** shows the fastest way found so far.

## 0.26.32 (1 January): watch a crowd

- **"Watch a crowd" on the Movement page**: 25, 50, 100 or 200 networks at once on the same trip in your world, each in its own copy of the place. Crosses show where they died, a list shows what stopped them. Click a bot to follow it and see its monsters, cacti and holes, or fly with the free camera. Choose the gear, speed, and the kind of place (anywhere, rolling cactuses, lava), or set the goal yourself. Places where most of them fail are noted down on this computer as lessons. Branden's idea.
- **A newer movement network**, three hours further: much better in lava, better with a hook. Cactuses it still touches too often.

## Progress at a glance

Whole games from nothing on random small worlds, Classic difficulty, played by the bot alone in the test rig. "Typical" is the middle one of the winning times, in minutes of game time.

| Version | Date | Games | Beat the Wall | Typical | Fastest | Under 40 min | Deaths a game |
|---|---|---|---|---|---|---|---|
| 0.9.2 | 25 Dec | – | never | – | – | – | – |
| 0.15.7 | 27 Dec | 144 | 90% | about 78 | 41 | – | – |
| 0.16.0 | 27 Dec | 100 | 91% | about 75 | 42 | none | 2.3 |
| 0.17.0 | 28 Dec | 400 | 95% | about 67 | 38 | – | 1.4 |
| 0.22.2 | 28 Dec | 100 | 97% | 54.5 | 31.8 | 9% | 1.42 |
| 0.24.1 | 28 Dec | 100 | 98% | 54.4 | 34.1 | 19% | 1.74 |
| 0.24.3 | 29 Dec | 120 | 98% | 52.1 | 35.3 | 19% | 1.18 |
| 0.24.4 | 29 Dec | 120 | 97% | 51.9 | 29.1 | 18% | 1.31 |
| 0.25.0 | 29 Dec | 150 | 91% | 47.0 | **19.7** | 27% | 1.45 |
| 0.25.1 | 29 Dec | 120 | 95% | 53.1 | 29.1 | 18% | 1.52 |
| 0.25.2 | 29 Dec | 120 | 94% | 52.1 | 34.2 | 23% | 1.57 |
| 0.25.3 | 29 Dec | 120 | 98% | 50.2 | 29.1 | 24% | **0.90** |
| 0.25.4 | 29 Dec | 240 | 97% | 49.7 | 32.4 | 18% | 1.25 |
| 0.25.5 | 29 Dec | 240 | 98% | 51.4 | 22.4 | 18% | 1.32 |
| 0.25.6 | 30 Dec | 300 | 97% | 50.7 | 22.8 | 30% | 1.93 |
| 0.25.7 | 30 Dec | 100 | **98%** | **45.5** | 29.5 | **37%** | 1.87 |
| 0.25.8 | 30 Dec | 120 | 98% | 44.8 | 30.1 | 35% | 1.94 |

```mermaid
xychart-beta
    title "Typical minutes to beat the Wall of Flesh"
    x-axis ["0.15.7", "0.16.0", "0.17.0", "0.22.2", "0.24.1", "0.24.3", "0.25.2", "0.25.3", "0.25.5", "0.25.6", "0.25.7", "0.25.8"]
    y-axis "minutes" 0 --> 80
    line [78, 75, 67, 54.5, 54.4, 52.1, 52.1, 50.2, 51.4, 50.7, 45.5, 44.8]
```

How to read this:

- **Neighbouring rows are not a fair race.** Each version played its own worlds, and two sets of the *same* version easily differ by 4 wins and 4 minutes. What counts as proof is old against new on the same worlds; those numbers are in METHODS.
- 0.25.0 was the fastest at its best but lost too many games, so its short bridge was taken back in 0.25.1.
- Deaths went up again in 0.25.6 and has stayed up. Nobody has looked into why yet.
- **Until 30 December the test rig left out the monsters that only live in the corruption, crimson, jungle, snow and dungeon.** With them, on 120 worlds: 111 won against 113 without, 2.60 deaths against 2.18, about the same time. So every row above was played in a slightly too easy world.

## 0.26.31 (1 January): back to the altars

- **After a death it goes back to the altars.** Past the Wall, every death threw it back home, and there it went on digging for altars as if it still stood in the corruption. Or it gave up half way back, or forgot the altar it had already seen. Now it remembers where the altars and the corrupted land are, goes back, and doesn't stop to hunt before the first altar is broken. In 100 whole games from nothing: first altar in 47 instead of 34, Mechanical Worm in 28 instead of 19, Destroyer beaten in 11 instead of 6. The way to the Wall is unchanged.

## 0.26.31 (1 January): free camera in races and challenges

- **"Free cam (V)"** in the bar at the top while the bots play. W A S D or arrows fly, Shift is faster, the middle mouse button drags. When the next race starts somewhere else, the camera goes along. "Watch the next one" leads back to a bot.

## Quick Start 0.2.4 (1 January)

- **No more crash when a new world is made right after an update.** The game went to its list of worlds for a moment, and that needs a chosen character; after the mods had been loaded again there was none.

## 0.26.30 (1 January): a race of networks

- **"Bots: 1, 3 or 5" on the Movement page.** They start together and race to the same five flags, each in its own color and on its own way. A list on the left shows the order; "Watch the next one" changes whom the camera follows. Who finds no new flag for 75 seconds is out as stuck. Your own turn is against the best of them. Branden's idea.

## 0.26.29 (1 January): the Guide's room, and eyes for cactus and sand

- **The jump "Bridge built" has the Guide's room now.** It stands over lava with the Guide as its tenant. The bot starts at the far end of the bridge in the late afternoon, with enough blocks for its bedroom. In ten minutes on six worlds the Wall woke in five and was beaten in four. Before, it had 37 wood and 16 blocks, too little for either room.
- **No more log spam** about the bed.
- **The finished network of last night**: 90% of practice trips with a Molten Pickaxe, boots and hook, 80% before.
- **The movement network sees rolling cactus and falling sand**, and doesn't shoot when a cactus stands in the line of fire: an arrow cuts it loose. Handling them well is what it learns in the round that runs now: in practice a cactus now rolls and sand falls, as measured in the game.

## 0.26.28 (1 January): the movement network stops standing about

- **It can no longer choose things that do nothing**, like digging at thin air or at what its pickaxe can't break. It sometimes did that for half a minute, which looked like a freeze. Branden spotted it. On the same 80 trips with a hook: 69 arrived instead of 64, 5 died instead of 10. Without a hook it still dithers at edges; it now has a short memory and a price for standing still, and learns to use them in the next round.

## 0.26.27 (1 January): the movement network grows up

- **A much better movement network.** In the real game it now finishes 135 of 150 random trips with a Molten Pickaxe, boots and hook (120 the evening before) and dies 9 times instead of 21. It sees walls, lava, drops and monsters as plain numbers now, like the Twins' network.
- **Monsters: on or off** in its menu. On, it gets molten armor, a bow and potions, and dodges and shoots by itself.
- It still doesn't drive real runs: there it was no faster than the old way.

## 0.26.26 (31 December): the movement network, hours later

- **The movement network after three more hours of practice**, and now it knows lava shores, spikes, thorns and rolling cactus. In practice: hook 63% of the trips (45 before), wings 89% (73), Molten Pickaxe with boots and hook 87% (68).
- It looks at the lava round it all the time instead of every three seconds.
- Past the Wall it digs a tunnel to a Pwnhammer that lies under lava, or dives for it, and keeps at it until the Destroyer is dead.

## 0.26.25 (31 December)

- Past the Wall it no longer stands still "making Lead Bar" when the only furnace it knows is a far Hellforge.

## 0.26.24 (31 December): the movement network digs

- **The movement network can dig and build under its feet**, if it carries a pickaxe. Two new choices in its menu: "Iron Pickaxe" and "Molten Pick, everything". In the real game it finishes 69 of 100 random trips with an iron pickaxe, 43 with nothing (30 before).
- **Takes life crystals that lie under shallow water**, up to 7 blocks deep. 120 test games each way: the same number won, and no more deaths.

## 0.26.23 (31 December): the network learns to move

- **Movement is in the neural network page.** Pick "Movement", what it carries (nothing, boots, hooks, wings, dash...) and "Watch it move": five flags in the caves of your world, somewhere else each time, no monsters. Your turn after it, if you like.
- Charts of its training, how it does in your game, and what each item is worth: the share of trips it finishes with it.
- Nobody told it what a hook or wings are for. It has only just begun: a round of training every six hours.
- A network's key presses are no longer changed by the bot's own safety rules.

## 0.26.22 (31 December): bombs that reach

- **Bombs go where they reach the ore.** The bot now knows the exact circle a bomb or dynamite clears, stands where it takes the most, never uses a spot again that took nothing, and doesn't blast where lava would run down on it. In the drill about 8 pieces of hellstone a bomb instead of 1.
- It waits for the lava to settle and leaves ore it can't reach standing dry.

## 0.26.21 (31 December): stages of the game

- **Stages, costs** (O, "Stages, costs"): the game in nine stages. For each: what the bot has there in its test games, what guides recommend for a ranger, the bosses ahead, and every item that can be had there and is of use.
- **The cost is what it takes less what it saves.** So the slow thing that pays is cheap: green means it pays for itself. What is impossible at that stage isn't shown. The savings are estimates, except the hook and the wings.
- Money counts seven times as fast in hardmode, so the Megashark is no longer absurdly dear.
- All of it is in `data/stages.csv` for networks.

## 0.26.19 (31 December): what kills it, what things cost

- **What kills the bot** (O, "What kills the bot"): causes of death with pictures, how often, at which minute and during what. From 240 test games, and beside it the bot's deaths on this computer. Yours are never counted.
- **What things cost**: every item in "Build your own fight" shows how far into a run it can be had. The tooltip says what it needs and how much work it is. Sort by cost, or show only what is possible at a stage: the impossible is left out. The same prices are there for the planner and for networks, by stage, in `data/items.csv`; impossible counts as a million minutes.
- **Your turns in challenges are no longer recorded**, only the bot's.

## 0.26.18 (31 December): watch the neural network

- **Neural network page** (O, "NEURAL NETWORK"): watch the network that taught itself the Twins fight them in your game, with the speed slider, again and again. Pick the best one or one of the three that are learning right now, and the gear. Take your own turn with the same gear if you like.
- **Charts**: wins, boss life taken, seconds alive and test results over the hours of training, all rounds or only the running one, fresh every ten minutes. The learning itself runs on GitHub and isn't slowed down.
- **The first Twins ever beaten by the bot.** Real game, test rig: 7 of 8 with adamantite and wings, 8 of 8 with hallowed and wings. Written by hand: 0 of 6. Without wings it still loses, 0 of 6.

## 0.26.17 (31 December)

- **The boss comes every time**: after starting a turn over, a zombie could be taken for the boss, the button went away and nobody came.
- No zombies or slimes from outside in the boss fights any more, only what you called.
- **"Through hell" sends the bot through hell.** It had been told to reach a column at the surface, so it climbed out through the caves. 23 of 24 across instead of 15, in typically 85 seconds.

## 0.26.16 (31 December): ready-made fights

- **Templates** in "Build your own fight": 23 fights to load with one click, every boss with gear one has at that point, and a few silly ones. "Save" keeps your own there, right click deletes it.
- **Safe in the menu**: while you build a fight or look through challenges and practice starts, nothing can hurt your character and enemies near it stand still. Not for a character the bot is playing.
- **Bombs and dynamite** are in the list of weapons now, 14 kinds.

## 0.26.15 (31 December): build your own fight

- **Build your own fight**: O, "Challenge the bot", then "BUILD YOUR OWN FIGHT". Every boss and enemy, armor, weapon, ammo, accessory and potion in slots with pictures, with a search bar. Up to 20 of a kind. The bot fights with bows and guns only; if you pick none it gets a Hallowed Repeater. The Wall of Flesh is missing, it needs hell.
- **Beat the bot with the same gear and it is flagged for review** (`TerraBot-review.txt`, with the name of the recording). Wins with different gear are not flagged.
- **The bot no longer turns round in water with most of its breath left** (`Lungs`, learnt from Branden): 172 of 243 water caves crossed within the time instead of 125, in 100 seconds instead of 152. Whole games: 118 of 120 won against 113, times equal.

## Quick Start 0.2.3 (31 December)

- Looks for a new version as soon as you are back at the title screen, instead of up to five minutes later, and the panel says what it found. Page Down in a world looks again too.

## 0.26.14 (31 December): recordings

- Every turn of a challenge is written down tick by tick, the person's and the bot's: place, speed, keys, mouse, what is in the hand, hook, air, life, every hit and by whom, and what the boss does. Each turn is a file of its own in "TerraBot duels", with YOU or BOT in the name, plus the land, and a line for each in `summary.txt`. Practice alone too. It all stays on your computer.
- No side trips to chests and life crystals during a challenge.

## 0.26.13 (31 December)

- The Twins and Prime: you stand in the arena in full gear, and the boss comes when you call it, with "SUMMON THE BOSS" or the item in your bag. The clock starts then.
- "Just me, for practice" on the arena page: without the bot's turn, and nothing is counted.

## 0.26.12 (31 December): five arenas

For the Twins and Prime, after the weapon. All are 600 blocks long with seven floors.
- Platforms: bare floors.
- Healing: heart statues on timers, campfires, heart lanterns, honey, Bast statues.
- Railroad: two minecart lines from end to end, cart included.
- Speedway: asphalt on the ground floor.
- Everything: all of it in one.

A boss that is outrun comes back into reach instead of flying off.

## 0.26.11 (31 December)

- The arena for the Twins and Prime is 400 blocks wide instead of 190 and has seven floors instead of four. Holy arrows instead of unholy ones.
- Quick Start 0.2.2: Page Down for an update did nothing. It is the game's own key for the map, and a mod doesn't get a key that is taken. Now it reads the keyboard itself, the same for Home and End.

## 0.26.10 (31 December)

- Challenges show where to go: a big arrow with the distance next to your character, and a real flag with a pillar of light at the goal. In the water cave the flag was off the screen at the start and nothing pointed to it.

## 0.26.9 (31 December)

Challenges, all Branden's ideas:
- The Twins and Prime: pick your weapon first. Hallowed Repeater, Daedalus Stormbow, Megashark, Excalibur with Light Disc, or Golden Shower with Crystal Storm: what one can have once the Destroyer is dead. The bot takes the same if it can shoot it, else the repeater.
- Their arena has four floors, five blocks apart, so a plain jump gets you up.
- New: through a water cave.

## 0.26.8 (31 December)

- "Restart my turn" in a challenge: back to the start with a full bag and the land as it was. The box shows which try it is.
- Fixed: striped ground after a challenge. Only the looks were wrong, not the blocks.

## 0.26.7 (31 December)

- The speed slider is on the screen during the bot's turn of a challenge. Your own turn always runs at normal speed.

## 0.26.6 (31 December): challenge the bot

Branden's idea, from his Bedrock bot. Menu (O), "Challenge the bot...": the bot goes first, then you, with the same body, bag and start. During your turn a green shape shows where the bot was at that moment. Afterwards your character, the blocks, the time and the bosses beaten are as before.

- Race down to hell, a cave race over five flags, 300 blocks through hell, the Twins, Skeletron Prime: things it is weak in. What the bot has won three times running is marked as mastered and moves to the end.
- The results are kept in `TerraBot-duels.txt` in the save folder, on your computer only.

## 0.26.5 (31 December)

Playing together, all found by Branden:
- While watching the bot no button on the screen worked, "Back to me" among them: the game reads the mouse in the person's own turn, and that was left out. Escape leads back too now.
- The camera (V) flies with WASD while the bot is a second character; your own one waits out of the game meanwhile.
- The bot begins its run by itself when it joins. An error had stopped it.

## 0.26.4 (31 December)

- It empties a chest it sees up top while cutting wood or digging dirt, if that is no more than 15 seconds away. Found by Branden: it walked past one next to the spawn point. 120 new worlds, new against old: 115 won against 113, typical win 44.4 minutes against 44.8, 1.95 deaths against 2.27. All within luck, so no faster, but nothing worse.

## 0.26.3 (31 December)

- Playing together: while you watch or steer the bot, your own character is out of the game. It stays where it is, nothing sees it and nothing hurts it.
- Steering the bot (F6) now gives you its bag and bar.
- "Go to the bot" in the menu takes your character to it.
- The bot leaves chests alone that you have opened.

## 0.26.2 (31 December)

- **Play with the bot, in one window.** Menu (O), "Play with the bot: it joins as a second character": it comes into your own single player world with a character, a bag and deaths of its own, and starts its run. "Watch the bot" puts the view on it, F6 lets you steer it, "Send the bot away" ends it. Each world keeps the bot's character. Speeding up works. Played for 45 minutes on two worlds in the test rig, not yet with a person.
- Fixed: past the Wall the bot could stand still for the rest of the run after buying dynamite, in 26 of 100 test games. On 100 new worlds, old against new: Molten Pickaxe 44 and 57, Mechanical Worm 6 and 15, Destroyer dead 1 and 6.
- With a bed along it sleeps in its box in the sky until dark, before the Destroyer: about 3.5 minutes from the worm in the bag to the dead boss, where it took 10 (72 fights each, 46 won against 45).

## 0.26.1 (31 December): jumps that match real runs

Every test game now writes down what the bot has at each step (life, bag, armor, money, where the bridge is), and [docs/AVERAGES.md](docs/AVERAGES.md) is renewed after every test. A jump swaps the bag for exactly that, and builds the bridge where it usually stands. Seven jump points instead of five. The bot can also join your own world as a second player from a second game window (see the README); first version, not tried out yet.

## 0.26.0 (31 December): past the Wall

A button in the menu, "New: on past the Wall, to the Destroyer". "Everything up to the Wall" plays as before. Rough: about 4 in 10 games get the Molten Pickaxe, 1 in 8 the Mechanical Worm, and the Destroyer has died in 4 of 144. It takes until minute 130 to 180. Since 30 December a planner works out the steps by itself: it is told an item, and goes through the game's own recipes and drops back to what it can do now.

| Whole games, nothing given (72 worlds) | 30 Dec, morning | 30 Dec, evening | 31 Dec, 2:30 AM |
|---|---|---|---|
| Beat the Wall | 68 | 68 | 68 |
| Molten Pickaxe | 0 | 28 | 29 |
| Mechanical Worm made | 0 | 0 (one lucky drop) | 9 |
| Destroyer killed | 0 | 0 | 2 |

| From right after the Wall, molten gear and Pwnhammer given (72 worlds, 90 minutes) | Hand-written, 70 minutes | Planner |
|---|---|---|
| Mechanical Worm | 8 of 69 (chunks given) | 45 to 52 |
| Destroyer beaten | – | 21 to 30 |

Next: all of these in one go, then the other mechanical bosses. The whole way to Moon Lord is planned in [docs/ROUTE.md](docs/ROUTE.md).

## 0.25: faster and safer (29 and 30 December)

- **0.25.8** Fixed: 90 seconds of hopping on one spot without a route while a monster sat behind a wall (seen by Branden). Same number of wins as without the fix on 120 worlds, speed within luck.
- **0.25.7** Digs up ash in hell when it is short of blocks for a bridge: 4.1 ±1.5 minutes faster on the same 100 worlds. In rock it digs straight down for blocks: about 3 minutes, probably real.
- **0.25.6** 650 blocks for the bridge instead of 850: 6.1 ±2.4 minutes faster. The Guide's room is rebuilt after it was blown up. Fetches the Pwnhammer.
- **0.25.5** Pulls itself along with the hook. Keeps building the bridge under fire.
- **0.25.4** The hook lets go when it can't place its block. Finishes a vein of ore before it smiths.
- **0.25.3** Stays in the caves until it has 5 gold, enough for the dynamite: 119 won against 113. Recognises a pyramid from below. The Terraria studio.
- **0.25.2** No lifeline in cobwebs or on planned jumps. Keeps away from Nymphs.
- **0.25.1** The long bridge again.
- **0.25.0** Short bridge, wood kept for the Guide's room, first life crystal saved for the right moment.

## 0.24: dying less (28 and 29 December)

- **0.24.7** Lands safely in puddles, no longer trusts thin ice. One world had cost it 309 deaths down the same hole.
- **0.24.6**, **0.24.5** Experiments with the first day and with spider nests, switched off.
- **0.24.4** Mines pressure plates from a distance and steps out of the way of boulders: 2 such deaths in 100 games instead of 16.
- **0.24.3**, **0.24.2** The hook as a lifeline over lava and in deadly falls. Off hot floors in one go. Deaths in 100 games: 322 without all that, then 187, then 118.
- **0.24.1**, **0.24.0** From the caves straight on to hell when nobody sells dynamite yet.

## 0.18 to 0.23: tricks from the speedrunners (28 December)

- **0.23.0 to 0.23.3** Dynamite through a window under the Guide's floor. 36 sticks before anything else is bought: 7.4 ±2.7 minutes faster.
- **0.22.0 to 0.22.2** Pyramids and the Flying Carpet. Leaves alone what it can outrun. The bomb shaft no longer hangs on its rope for ever.
- **0.21.0 to 0.21.2** Bombs its way down on a rope. Knows real water. Closes narrow holes above itself.
- **0.20.1** Grappling hooks.
- **0.19.0** Speed potions, bottled jumps for soft landings.
- **0.18.0** The Guide's room stands over the lava, and its floor goes: that wakes the Wall without waiting for a rare doll. Quicker houses.

## 0.16 and 0.17: reliable (27 and 28 December)

- **0.17.1 to 0.17.3** Countdown and version in the menu. No more up and down the same shaft, which Branden spotted by watching.
- **0.17.0** Goes for Voodoo Demons as soon as it sees one, breaks out when it paces.
- **0.16.0** Finds another way when stuck, keeps off traps, brakes at ledges.

## 0.11 to 0.15: learning to fight (26 and 27 December)

- **0.15.2 to 0.15.7** Remembers its bridge, village and way down. Hot floors in its routes. No more jumping in place.
- **0.14.0**, **0.15.0** Plays 36 plans ahead on a copy of the fight rules and takes the best. That beat the neural network, which got stuck at 86% of practice fights.
- **0.12.0**, **0.13.0**, **0.13.1** Looks further ahead, first long runs of whole games.
- **0.11.0 to 0.11.2** Looks over the land before a long trip, knows when its head is under water.

## 0.10: the whole way by itself (26 December)

- **0.10.4 to 0.10.9** Says what it is working towards. Quicker villages. Takes the way down it already dug.
- **0.10.0 to 0.10.3** Longer bridges, mended while it fights. New Wall fight.

## 0.9: the beginning (25 and 26 December)

- **0.9.6 to 0.9.9** Shops for potions, arrows and more dynamite. ChatGPT's Wall fight. Digs itself out of its own houses.
- **0.9.5** Builds houses and buys its own dynamite.
- **0.9.4** The Wall fight joins the trip.
- **0.9.2** First version here. It could gear up, beat the Eye of Cthulhu, dig to hell and build a bridge there. It had not beaten the Wall of Flesh yet and died a lot.
