#!/bin/sh
# Build a release zip: dist/UndisputedAccess-<version>.zip with only the mod's own files plus prism.dll and its licences.
set -e
ROOT=/c/Users/Nitropc/code/mods/undisputed
V=$(grep -o 'MelonInfo(typeof(UndisputedAccess.Main), "Undisputed Access", "[0-9.]*"' $ROOT/src/UndisputedAccess/Main.cs | grep -o '[0-9][0-9.]*')
OUT=$ROOT/dist/UndisputedAccess-$V
PRISM=/c/Users/Nitropc/code/libs/prism/prism-windows-x64
dotnet build $ROOT/src/UndisputedAccess -c Release >/dev/null
dotnet build $ROOT/src/InteropFix -c Release >/dev/null
rm -rf $OUT && mkdir -p $OUT/Mods $OUT/Plugins $OUT/prism-licences
cp $ROOT/src/UndisputedAccess/bin/Release/UndisputedAccess.dll $OUT/Mods/
cp $ROOT/src/InteropFix/bin/Release/UndisputedInteropFix.dll $OUT/Plugins/
cp $PRISM/dynamic/release/bin/prism.dll $OUT/
cp -r $PRISM/LICENSES $OUT/prism-licences/ && cp $PRISM/NOTICE $OUT/prism-licences/
cp $ROOT/README.md $ROOT/CUES.md $OUT/
(cd $ROOT/dist && rm -f UndisputedAccess-$V.zip && 7z a -tzip UndisputedAccess-$V.zip UndisputedAccess-$V >/dev/null)
echo "$ROOT/dist/UndisputedAccess-$V.zip"
