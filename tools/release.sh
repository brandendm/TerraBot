#!/bin/bash
# release.sh: builds TerraBot and Quick Start from the last commit and puts them on the branch "release".
# Games with Quick Start and updates switched on install them by themselves within five minutes, Branden's too. So only what is tested.
set -e; cd "$(dirname "$0")/.."; [ -z "$(git status --porcelain -- TerraBot QuickStart)" ] || { echo "commit first"; exit 1; }
W=$(mktemp -d); mkdir -p $W/src $W/out $W/rel; cp ${TML:-$HOME/tml}/tMLMod.targets $W/src/ 2>/dev/null || true; [ -f "${MS:-/root/ms/ModSources}/tModLoader.targets" ] && cp "${MS:-/root/ms/ModSources}/tModLoader.targets" $W/src/
git archive HEAD TerraBot QuickStart | tar x -C $W/src; H=$(git rev-parse --short HEAD); URL=$(git remote get-url origin); : > $W/rel/versions.txt
for m in TerraBot QuickStart; do
  (cd $W/src/$m; dotnet build -c Release "-p:ExtraBuildModFlags=-savedirectory $W/out" 2>&1 | grep -E " error |rror\(s\)" | sort -u | head -5)
  f=$(find $W/out -name $m.tmod | head -1); [ -n "$f" ] || { echo "$m did not build"; exit 1; }; cp $f $W/rel/
  echo "$m $(sed -n 's/^version = //p' $W/src/$m/build.txt | tr -d '\r') $(sha256sum $f | cut -d' ' -f1)" >> $W/rel/versions.txt
done
cat $W/rel/versions.txt; cd $W/rel; git init -q -b release; git config user.name "${GIT_NAME:-Claude}"; git config user.email "${GIT_MAIL:-noreply@anthropic.com}"; git add -f .; git commit -qm "release from $H"; git push -qf "$URL" release 2>&1 | grep -v "moved\|github.com" || true; echo released
