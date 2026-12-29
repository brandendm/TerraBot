# seat.sh NAME start checkpoint [seed] | seat.sh NAME < orders | seat.sh NAME end
N=$1; C=/root/seats/$N; D=/root/fr/seat-$N
if [ "$2" = start ]; then pkill -9 -f "fr/seat-$N/w.wld"; sleep 1; rm -rf $D $C; mkdir -p $D/Mods $C; cp /root/save/Mods/* $D/Mods/; [ "$3" = fresh ] || cp /root/snap/$3/w.* $D/; cd /root/tml
 A=""; [ "$3" = fresh ] && A="-autocreate 1 -worldname s$4 -seed $4"
 TB_SEAT=$C TB_SET="$SET" TB_FAST=1 TB_CMD="cockpit $3" nohup setsid dotnet tModLoader.dll -server -nosteam -tmlsavedirectory $D -savedirectory $D -world $D/w.wld $A -port $((RANDOM%20000+20000)) > $C/server.log 2>&1 < /dev/null &
 for i in $(seq 300); do [ -e $C/out.ready ] && break; sleep 0.5; done; echo "seat $N ready"; exit; fi
if [ "$2" = end ]; then pkill -9 -f "fr/seat-$N/w.wld"; rm -rf $D; exit; fi
n=$(cat $C/out.ready); cat > $C/orders; mv $C/orders $C/in; for i in $(seq ${WAIT:-5000}); do [ "$(cat $C/out.ready)" != "$n" ] && break; sleep 0.1; done; cat $C/out.$((n+1))
