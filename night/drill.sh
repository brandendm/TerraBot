# h2.sh label kind n seed mobs secs timeout "SET" worlds...
L=$1; export CMD="hell2 $2 $3 $4 $5 $6 ${HOOK:-0}"; T=$7; SET=$8; shift 8
(for s in "$@"; do echo "$L $s ${SET:-Shaft=1} $T"; done) | xargs -P 3 -L1 bash /tmp/wgc.sh >/dev/null 2>&1
for s in "$@"; do echo "== $L $s"; grep "RESULT\|ERR\|nhandled" /root/fr/wg-$L-$s/o.txt | cut -c1-160 | head -${N:-14}; done
