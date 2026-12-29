#!/bin/bash
# play.sh round|exam machine number: four games side by side on one machine, each with its own share.
HERE=$(cd "$(dirname "$0")/.." && pwd); O=~/tb; mkdir -p $O/tune $O/r; W=$2; G=$3
for k in 0 1 2 3; do (
  me=$((W*4+k)); D=$O/r/$k; mkdir -p $D/Mods; cp $O/mods/enabled.json $O/mods/TerraBot.tmod $D/Mods/; cp $HERE/test/checkpoints/303-hell/w.* $D/
  if [ $1 = round ]; then C="tune $HOME/fights/train $O/mods/plan/cands.txt 75 $me 72 $((G*240)) 240 $((G+1))"; else C="tune $HOME/fights/exam $O/mods/plan/exam.txt 75 0 1 $((me*37)) 100 $((1000+me))"; fi
  cd ~/tml; TB_FAST=1 TB_HOME=$O TB_CMD="$C" timeout -k 5 3000 dotnet tModLoader.dll -server -nosteam -tmlsavedirectory $D -savedirectory $D -world $D/w.wld -port $((21000+k)) > $D/o.txt 2>&1 < /dev/null
  grep -a "CAND\|FAIL\|ERR \|nhandled" $D/o.txt > $O/tune/$1-$me.txt ) & done; wait
cat $O/tune/*.txt | cut -c1-160; grep -q CAND $O/tune/*.txt
