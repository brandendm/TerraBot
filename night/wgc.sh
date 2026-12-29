# wg.sh label seed : one whole game
D=/root/fr/wg-$1-$2; rm -rf $D; mkdir -p $D/Mods; cp /root/save/Mods/* $D/Mods/; [ -f /root/fresh/$2.wld ] && cp /root/fresh/$2.wld $D/w.wld; [ -f /root/fresh/$2.twld ] && cp /root/fresh/$2.twld $D/w.twld; cd /root/tml
TB_HOME=/root TB_FAST=1 TB_CMD="${CMD:-all 150}" TB_SET="$3" timeout -k 3 ${4:-170} dotnet tModLoader.dll -server -nosteam -tmlsavedirectory $D -savedirectory $D -world $D/w.wld -autocreate 1 -worldname s$2 -seed $2 -port $((RANDOM%20000+20000)) > $D/o.txt 2>&1 </dev/null
echo "== $2 $(grep -c 'died at' $D/TerraBot-log.txt) deaths; $(grep GOAL $D/TerraBot-log.txt | tail -1 | cut -c1-150)"; grep "eight minutes\|trapped\|defeated after\|rror" $D/TerraBot-log.txt | cut -c1-140 | head -8
