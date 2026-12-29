# trace.sh out scenes ticks type count
D=/root/fr/tr$$; rm -rf $D; mkdir -p $D/Mods; cp /root/save/Mods/* $D/Mods/; cp /root/snap/303-hell/w.* $D/; cd /root/tml
TB_FAST=1 TB_CMD="trace /root/lib/train $1 $2 $3 $4 $5 ${6:-0}" timeout -k 3 280 dotnet tModLoader.dll -server -nosteam -tmlsavedirectory $D -savedirectory $D -world $D/w.wld -port $((RANDOM%20000+20000)) > $D.txt 2>&1 < /dev/null; grep -a "RESULT\|FAIL\|ERR \|xception" $D.txt | head -5; rm -rf $D
