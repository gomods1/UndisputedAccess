#!/bin/sh
# Build the mod, stop the game, copy the DLLs, relaunch. Usage: tools/deploy.sh [nolaunch]
set -e
ROOT=/c/Users/Nitropc/code/mods/undisputed
G=/s/steam/steamapps/common/Undisputed
OUT=$(dotnet build "$ROOT/src/UndisputedAccess" -c Release 2>&1); echo "$OUT" | grep -E " error |Errores" | sort -u; echo "$OUT" | grep -qE " 0 Errores| 0 Error" || { echo BUILD FAILED; exit 1; }
powershell -NoProfile -Command "Get-Process Undisputed -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 2"
rm -f $G/UserData/UndisputedAccess/speech.log
cp "$ROOT/src/UndisputedAccess/bin/Release/UndisputedAccess.dll" "$G/Mods/"
cp "$ROOT/src/InteropFix/bin/Release/UndisputedInteropFix.dll" "$G/Plugins/"
[ "$1" = nolaunch ] && exit 0
powershell -NoProfile -ExecutionPolicy Bypass -File "$ROOT/tools/launch.ps1"
