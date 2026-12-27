#!/bin/bash
# run.sh jobs-file [parallel] [shard] [shards]: runs the tests in a list, results in $OUT/b and $OUT/summary.
# A line is name|world seed or checkpoint|command|time limit in seconds|settings|TB_DEMONS|variant
export HERE=$(cd "$(dirname "$0")" && pwd) TML=${TML:-$HOME/tml} OUT=${OUT:-$HOME/tb}
P=${2:-$(nproc)}; SHARD=${3:-0}; SHARDS=${4:-1}
mkdir -p $OUT/b $OUT/r $OUT/summary; [ -e $OUT/checkpoints ] || cp -r $HERE/checkpoints $OUT/checkpoints
# Extract only earned checkpoint files from the immutable published results.
for archive in "$HERE/postwall-fixtures.tar.xz" "$HERE/postwall-fixtures-v2.tar.xz"; do
  [ -f "$archive" ] || continue
  tmp="$(mktemp -d)"
  pattern='./live-*/postwall-checkpoint/*'
  [ "$archive" != "$HERE/postwall-fixtures-v2.tar.xz" ] || pattern='./v2-live-*/postwall-checkpoint/*'
  tar -xJf "$archive" -C "$tmp" --wildcards "$pattern" || exit 1
  for dir in "$tmp"/*/postwall-checkpoint; do
    [ -f "$dir/w.wld" ] && [ -f "$dir/w.twld" ] && [ -f "$dir/p.txt" ] || exit 1
    name="$(basename "$(dirname "$dir")")"
    mkdir -p "$OUT/checkpoints/$name"
    cp "$dir"/{w.wld,w.twld,p.txt} "$OUT/checkpoints/$name/" || exit 1
  done
  rm -rf "$tmp"
done
# Only actual obsidian-gate checkpoints from 0.13.0.3 qualify for the
# isolated Hellstone replay. Never manufacture a world/inventory for this job.
archive="$HERE/postwall-fixtures-v3.tar.xz"
if [ -f "$archive" ]; then
  tmp="$(mktemp -d)"
  tar -xJf "$archive" -C "$tmp" --wildcards './v3-*/obsidian-checkpoint/*' || exit 1
  for dir in "$tmp"/*/obsidian-checkpoint; do
    [ -f "$dir/w.wld" ] && [ -f "$dir/w.twld" ] && [ -f "$dir/p.txt" ] || exit 1
    name="$(basename "$(dirname "$dir")")-obsidian"
    mkdir -p "$OUT/checkpoints/$name"
    cp "$dir"/{w.wld,w.twld,p.txt} "$OUT/checkpoints/$name/" || exit 1
  done
  rm -rf "$tmp"
fi
one(){ IFS='|' read -r n w c l s demons variant <<< "$1"
  # A missing delimiter must not silently turn a control into a candidate.
  case "$demons" in control|control-v2|molten-control*) echo "INVALID variant in TB_DEMONS field: $n" >&2; return 1;; esac
  case "$variant" in ""|control|control-v2|molten-control|molten-control-v3) ;; *) echo "UNKNOWN variant: $variant ($n)" >&2; return 1;; esac
  D=$OUT/r/$n; rm -rf $D; mkdir -p $D/Mods $OUT/b/$n; cp "$OUT/mods/enabled.json" "$D/Mods/"; if [ "$variant" = control ] || [ "$variant" = control-v2 ] || [ "$variant" = molten-control ] || [ "$variant" = molten-control-v3 ]; then cp "$OUT/mods/$variant/TerraBot.tmod" "$D/Mods/"; else cp "$OUT/mods/TerraBot.tmod" "$D/Mods/"; fi
  if [ -d "$OUT/checkpoints/$w" ]; then cp $OUT/checkpoints/$w/w.* $D/; A=""; else A="-autocreate ${SIZE:-1} -worldname s$w -seed $w"; [[ "$w" == m* ]] && A="-autocreate 2 -worldname s$w -seed ${w#m}"; fi
  local envargs=(); [ -z "$demons" ] || envargs+=("TB_DEMONS=$demons");
  cd $TML; env "${envargs[@]}" TB_JOB="$n" TB_HOME=$OUT TB_FAST=1 TB_CMD="$c" TB_SET="$s" timeout -k 5 $((l+200)) dotnet tModLoader.dll -server -nosteam -tmlsavedirectory $D -savedirectory $D -world $D/w.wld $A -port $((RANDOM%20000+20000)) > $D/o.txt 2>&1 < /dev/null
  printf "RESULT TEST_VARIANT %s mod_sha=%s\n" "${variant:-candidate}" "$(sha256sum "$D/Mods/TerraBot.tmod" | cut -d' ' -f1)" > "$OUT/b/$n/$n.txt"
  grep -aE "MOMENT|RESULT|FAIL|ERR |TESTDONE|nhandled|^ [0-9]+min at" $D/o.txt | cut -c1-900 >> $OUT/b/$n/$n.txt; tail -c 3000 $D/o.txt | grep -a "rror\|xception" | head -5 >> $OUT/b/$n/$n.txt
  [ "${c%% *}" = multi ] || cp $D/TerraBot-log.txt $OUT/b/$n/$n.log 2>/dev/null
  rm -rf $D; echo "$(date +%T) $n: $(grep -c . $OUT/b/$n/$n.txt) lines"; }
export -f one
grep -v '^#' "$1" | grep . | tr -d '\r' | awk -v s=$SHARD -v n=$SHARDS '(NR-1)%n==s' | tr '\n' '\0' | xargs -0 -P $P -I{} bash -c 'one "$1"' _ {}
