#!/bin/bash
# Builds the test copy of the mod. Needs TML (folder with tModLoader.dll). Leaves it in $OUT/mods.
set -e
HERE=$(cd "$(dirname "$0")" && pwd); TML=${TML:-$HOME/tml}; OUT=${OUT:-$HOME/tb}
S=$OUT/src; rm -rf "$S"; mkdir -p "$S" "$OUT/save" "$OUT/mods"
cp -r "$HERE/../TerraBot" "$S/TerraBot"; cp "$HERE/Harness.cs" "$S/TerraBot/"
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
