#!/bin/bash
# Builds the test copy of the mod. Needs TML (folder with tModLoader.dll). Leaves it in $OUT/mods.
set -e
HERE=$(cd "$(dirname "$0")" && pwd); TML=${TML:-$HOME/tml}; OUT=${OUT:-$HOME/tb}
S=$OUT/src; rm -rf "$S"; mkdir -p "$S" "$OUT/save" "$OUT/mods"
cp -r "$HERE/../TerraBot" "$S/TerraBot"; cp "$HERE/Harness.cs" "$HERE/Moments.cs" "$S/TerraBot/"
# Include the stock Hunt in the disposable rig only. All other code is shared.
H="$S/TerraBot/Core/HellRun.cs"
sed -i "/if (done != null) return Hunt(p, here, stats);/i\\            if (done != null \&\& HarnessCommand.StockHunt) return ControlHunt(p, here, stats);" "$H"
sed -i "/class HellRun : IJob/{n;r $HERE/hunt/Control.txt
}" "$H"
grep -q 'Inputs ControlHunt(' "$H"
grep -q 'HarnessCommand.StockHunt' "$H"
echo "<Project><Import Project=\"$TML/tMLMod.targets\" /></Project>" > "$S/tModLoader.targets"
sed -i 's/side = Client/side = NoSync/' "$S/TerraBot/build.txt"; sed -i '/Autoload(Side/d' "$S"/TerraBot/UI/*.cs
cd "$S/TerraBot"; dotnet build -p:ExtraBuildModFlags="-savedirectory $OUT/save -tmlsavedirectory $OUT/save"
cp "$OUT/save/Mods/TerraBot.tmod" "$OUT/mods/"; echo '["TerraBot"]' > "$OUT/mods/enabled.json"; ls -l "$OUT/mods"

# Matched combat controls use the same copied mod and instrumented harness.
# Keep both historical controllers intact for reproducibility.
for variant in control control-v2; do
  if grep -q "|$variant$" "$HERE/jobs.txt"; then
    stock=Control.txt
    [ "$variant" != control-v2 ] || stock=ControlV2.txt
    cp "$HERE/wall/$stock" "$S/TerraBot/Core/Bosses/WallFight.cs"
    mkdir -p "$OUT/mods/$variant"
    dotnet build -t:Rebuild -p:ExtraBuildModFlags="-savedirectory $OUT/save -tmlsavedirectory $OUT/save"
    cp "$OUT/save/Mods/TerraBot.tmod" "$OUT/mods/$variant/TerraBot.tmod"
  fi
done


# Paired Molten comparison: use the previous stage implementation, not a
# recreated approximation, with the same harness/world/inventory/RNG.
if grep -q '|molten-control$' "$HERE/jobs.txt"; then
  cp "$HERE/../TerraBot/Core/Bosses/WallFight.cs" "$S/TerraBot/Core/Bosses/WallFight.cs"
  cp "$HERE/molten/Control.cs.txt" "$S/TerraBot/Core/Hardmode.cs"
  mkdir -p "$OUT/mods/molten-control"
  dotnet build -t:Rebuild -p:ExtraBuildModFlags="-savedirectory $OUT/save -tmlsavedirectory $OUT/save"
  cp "$OUT/save/Mods/TerraBot.tmod" "$OUT/mods/molten-control/TerraBot.tmod"
fi


if grep -q '|molten-control-v3$' "$HERE/jobs.txt"; then
  cp "$HERE/../TerraBot/Core/Bosses/WallFight.cs" "$S/TerraBot/Core/Bosses/WallFight.cs"
  cp "$HERE/molten/ControlV3.cs.txt" "$S/TerraBot/Core/Hardmode.cs"
  mkdir -p "$OUT/mods/molten-control-v3"
  dotnet build -t:Rebuild -p:ExtraBuildModFlags="-savedirectory $OUT/save -tmlsavedirectory $OUT/save"
  cp "$OUT/save/Mods/TerraBot.tmod" "$OUT/mods/molten-control-v3/TerraBot.tmod"
fi
