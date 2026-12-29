# sr.sh label give secs seeds...
L=$1; export TB_SHAFT=1 CMD="hell 25" TB_GIVE="$2"; T=$3; shift 3
(for s in "$@"; do echo "$L $s Shaft=1 $T"; done) | xargs -P 3 -L1 bash /tmp/wgc.sh >/dev/null 2>&1
for s in "$@"; do F=/root/fr/wg-$L-$s/TerraBot-log.txt; echo "== $L $s exc $(grep -c xception /root/fr/wg-$L-$s/o.txt)"; grep "shaft\|died" $F | cut -c1-200 | tail -${N:-3}; tail -1 $F | cut -c1-110; done
