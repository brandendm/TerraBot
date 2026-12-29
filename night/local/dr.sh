# dr.sh name checkpoint rep limit "settings"
D=/root/fr/dr-$1; rm -rf $D; mkdir -p $D/Mods; cp /root/save/Mods/* $D/Mods/; cp /root/snap/$2/w.* $D/; cd /root/tml
TB_HOME=/root TB_FAST=1 TB_CMD="from 60 $2 hunt grenades drill$3" TB_SET="$5" timeout $4 dotnet tModLoader.dll -server -nosteam -tmlsavedirectory $D -savedirectory $D -world $D/w.wld -port $((RANDOM%20000+20000)) > $D/o.txt 2>&1 </dev/null
grep -a DRILL $D/o.txt $D/TerraBot-log.txt > /tmp/dr-$1.txt; tail -3 $D/o.txt | cut -c1-300 >> /tmp/dr-$1.txt
