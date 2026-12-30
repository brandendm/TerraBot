# The planner tuning itself

Written by tools/evolve.py, one round a night. The score is how far a game gets from right after the Wall, 0 to 100 (tools/score.py). +- is one standard error.

## Round 1 (eight changes)

Today's numbers: score 49.4 on 45 worlds.

- Patience=347: +1.2 +-3.5 on 45 worlds
- Aside=26;MeatFirst=-145;HuntDeep=20: +1.2 +-2.9 on 45 worlds
- WayCost=0.234: +0.7 +-1.0 on 45 worlds
- AltarFirst=474: +0.0 +-0.0 on 45 worlds
- HuntDeep=76;Aside=40;Patience=477: -0.4 +-4.1 on 45 worlds
- Loyal=1: -1.7 +-2.3 on 45 worlds
- Loyal=0.89;AltarFirst=514;SoulFirst=-200: -2.9 +-2.8 on 45 worlds
- AltarFirst=-91: -5.2 +-3.7 on 45 worlds

None of them better. New ones next time.
