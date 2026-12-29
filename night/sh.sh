export CMD="hell 25" TB_GIVE="166:150,965:900,9:60,3:60"; L=$1; shift; T=$1; shift
(for s in "$@"; do echo "$L $s Shaft=1 $T"; done) | xargs -P 3 -L1 bash /tmp/wgc.sh >/dev/null 2>&1
for s in "$@"; do echo "== $s"; grep -v "plan (\|slow:\|GOAL\|  | " /root/fr/wg-$L-$s/TerraBot-log.txt | cut -c1-190 | head -${N:-20}; grep "xception\|   at Terra" /root/fr/wg-$L-$s/o.txt | head -4; done
