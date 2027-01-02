#!/bin/bash
# run.sh jobs-file [parallel] [shard] [shards]: runs the tests in a list, results in $OUT/b and $OUT/summary.
# A line is name|world seed or checkpoint|command|time limit in seconds|settings|TB_DEMONS
export HERE=$(cd "$(dirname "$0")" && pwd) TML=${TML:-$HOME/tml} OUT=${OUT:-$HOME/tb}
P=${2:-$(nproc)}; SHARD=${3:-0}; SHARDS=${4:-1}
mkdir -p $OUT/b $OUT/r $OUT/summary $OUT/worlds; [ -e $OUT/checkpoints ] || cp -r $HERE/checkpoints $OUT/checkpoints
one(){ IFS='|' read -r n w c l s demons <<< "$1"; D=$OUT/r/$n; rm -rf $D; mkdir -p $D/Mods $OUT/b/$n; cp "$OUT/mods/enabled.json" "$D/Mods/"; cp "$OUT/mods/TerraBot.tmod" "$D/Mods/"
  # All games on a world load the same file. It is made first, by a server that does nothing else: a game in the process that made the world runs differently.
  local W="$OUT/checkpoints/$w"; if [ ! -d "$W" ]; then W="$OUT/worlds/${SIZE:-1}-$w"
    ( flock 8; [ -d "$W" ] && exit; A="-autocreate ${SIZE:-1} -worldname s$w -seed $w"; [[ "$w" == m* ]] && A="-autocreate 2 -worldname s$w -seed ${w#m}"
      cd $TML; TB_HOME=$OUT TB_FAST=1 TB_CMD=make TB_KEEP="$W" timeout -k 5 300 dotnet tModLoader.dll -server -nosteam -tmlsavedirectory $D -savedirectory $D -world $D/w.wld $A -port $((RANDOM%20000+20000)) > $D/make.txt 2>&1 < /dev/null; rm -f $D/w.* ) 8> "$W.lock"; fi
  cp $W/w.* $D/ || { echo "no world $w"; tail -5 $D/make.txt; }
  local dice=${w//[^0-9]/}; dice=${dice:-1}   # the same dice for every arm on a world
  local envargs=(); [ -z "$demons" ] || envargs+=("TB_DEMONS=$demons");
  # The gym: every play in a process of its own, or the ones after the first would play worse.
  local plays=("") g; if [ "${c%% *}" = gym ]; then read -ra g <<< "$c"; plays=(); local sets=${g[4]//[^\/]/} k j; for ((j=0;j<g[3];j++)); do for ((k=0;k<=${#sets}+(${#g[4]}>0);k++)); do plays+=("$k $j"); done; done; fi
  cd $TML; : > $D/o.txt; for play in "${plays[@]}"; do cp $W/w.* $D/; env "${envargs[@]}" TB_ARM="$play" TB_HOME=$OUT TB_FAST=1 TB_DICE=${TB_DICE:-$dice} TB_CMD="$c" TB_SET="$s" timeout -k 5 $((l+200)) dotnet tModLoader.dll -server -nosteam -tmlsavedirectory $D -savedirectory $D -world $D/w.wld -port $((RANDOM%20000+20000)) >> $D/o.txt 2>&1 < /dev/null; done
  grep -aE "MOMENT|EVO|^GYM|^PROF|RESULT|FAIL|ERR |TESTDONE|nhandled|^ [0-9]+min at" $D/o.txt | cut -c1-900 > $OUT/b/$n/$n.txt; tail -c 3000 $D/o.txt | grep -a "rror\|xception" | head -5 >> $OUT/b/$n/$n.txt
  [ "${c%% *}" = multi ] || [ "${c%% *}" = gym ] || cp $D/TerraBot-log.txt $OUT/b/$n/$n.log 2>/dev/null
  rm -rf $D; echo "$(date +%T) $n: $(grep -c . $OUT/b/$n/$n.txt) lines"; }
export -f one
# Which machine a line belongs to: all games on a world go together, first one arm on every world, then the next, so that the world is there by then.
Q=$(mktemp -d); export Q CLAIMS SHARD
grep -v '^#' "$1" | grep . | tr -d '\r' | awk -F'|' -v n=$SHARDS '{ if (!($2 in at)) at[$2] = k++; print at[$2] % n "\t" (nth[$2]++) "\t" $0 }' | sort -s -n -t$'\t' -k1,1 -k2,2 | awk -F'\t' '{ print $1 "\t" (c[$1]++) "\t" $3 }' > $Q/all
# With CLAIMS (a ref prefix, on GitHub) a machine that is done takes over what others haven't started. The later part of every list is up for that, and whoever starts
# one of those first puts a ref there: git lets only one of them through. If that fails for another reason the owner just plays it.
awk -F'\t' '{ n[$1]++; l[NR] = $0; m[NR] = $1; i[NR] = $2 } END { for (k = 1; k <= NR; k++) print l[k] "\t" (i[k] >= n[m[k]] * 0.4 ? "open" : "own") }' $Q/all > $Q/list
awk -F'\t' -v s=$SHARD '$1 == s' $Q/list > $Q/mine; echo 0 > $Q/at
# The commit is empty on purpose: with the repository's files in it GitHub refuses it ("workflows permission") once a workflow on main has changed, and every machine waits for ever (2 January, five hours lost).
claim(){ local c=$(git -C $HERE commit-tree "$(git -C $HERE mktree < /dev/null)" -m "$SHARD $BASHPID $RANDOM $(date +%N)"); timeout 60 git -C $HERE push -q --force-with-lease="$CLAIMS/$1:" origin "$c:$CLAIMS/$1" 2> $Q/err.$me && return 0; grep -q "workflow" $Q/err.$me && { tail -1 $Q/err.$me; return 2; }; grep -qE "stale info|rejected|already exists|cannot lock" $Q/err.$me && return 1; tail -1 $Q/err.$me; return 2; }
worker(){ export me=$BASHPID; local k line m i job kind r
  while :; do
    k=$( { flock 9; k=$(cat $Q/at); echo $((k+1)) > $Q/at; echo $k; } 9> $Q/lock ); line=$(sed -n "$((k+1))p" $Q/mine); [ -z "$line" ] && break
    IFS=$'\t' read -r m i job kind <<< "$line"
    if [ -n "$CLAIMS" ] && [ "$kind" = open ]; then claim $m-$i; [ $? = 1 ] && continue; fi
    one "$job"
  done
  [ -z "$CLAIMS" ] && return
  while :; do
    timeout 60 git -C $HERE ls-remote origin "$CLAIMS/*" 2>/dev/null > $Q/refs.$me || return; sed 's/.*\///' $Q/refs.$me > $Q/taken.$me
    # from the machine with the most left, its last one
    line=$(awk -F'\t' 'FILENAME != L { t[$1]; next } $4 == "open" && !($1 "-" $2 in t) { n[$1]++; l[$1] = $0 } END { for (m in n) if (n[m] > b) { b = n[m]; w = l[m] } print w }' L=$Q/list $Q/taken.$me $Q/list); [ -z "$line" ] && return
    IFS=$'\t' read -r m i job kind <<< "$line"; claim $m-$i; r=$?; [ $r = 2 ] && return; [ $r = 1 ] && { sleep 0.$RANDOM; continue; }
    echo "taking over $m-$i"; one "$job"
  done; }
export -f claim worker
for k in $(seq $P); do sleep 0.2; bash -c worker & done; wait; rm -rf $Q
