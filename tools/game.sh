#!/bin/bash
# game.sh LABEL SEED ["Setting=1;Other=0"] [SECONDS] : one game on this machine, into $FR/LABEL-SEED. Run test/build.sh first.
# CMD="all 150" plays a whole game, 150 minutes of game time. Drills (see test/Harness.cs):
#   CMD="hell2 drop|lava|hot|any|wet|weak|weakcave|boulder N SEED MOBS SECONDS HOOK" : dropped somewhere dangerous N times. HOOK 84 is the Grappling Hook; leave it 0 only on purpose
#   CMD="tunnel N SEED SECONDS HOOK" : beside a pyramid's tunnel (worlds 22037, 24991, 24939 have one)
TML=${TML:-$HOME/tml}; OUT=${OUT:-$HOME/tb}; D=${FR:-$HOME/fr}/$1-$2; rm -rf $D; mkdir -p $D/Mods; cp $OUT/mods/*.* $D/Mods/; cd $TML
TB_FAST=1 TB_CMD="${CMD:-all 150}" TB_SET="$3" timeout -k 3 ${4:-300} dotnet tModLoader.dll -server -nosteam -tmlsavedirectory $D -savedirectory $D -world $D/w.wld -autocreate 1 -worldname s$2 -seed $2 -port $((RANDOM%20000+20000)) > $D/o.txt 2>&1 </dev/null
grep "RESULT\|nhandled" $D/o.txt | cut -c1-200 | tail -30; L=$D/TerraBot-log.txt; [ -f $L ] && echo "$(grep -c 'died at' $L) deaths; $(grep GOAL $L | tail -1 | cut -c1-150)"
