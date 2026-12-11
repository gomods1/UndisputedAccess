#!/bin/sh
# Stage a release: build the mod and the loader plugin and copy what ships into release/payload
# (committed: GitHub cannot build the mod, it references the game's own assemblies).
# Then:  git commit -am "Release X.Y.Z" && git tag -a vX.Y.Z -m vX.Y.Z && git push --follow-tags
# The Release workflow adds MelonLoader 0.7.3 and Prism 0.18.3 (official downloads, checked by
# SHA-256), zips it as UndisputedAccess-vX.Y.Z.zip and attaches installer/UndisputedAccessibilityInstaller.exe.
# The installer is built in ../installer (build_installer.bat) and only needs copying when it changes:
#   tools/release.sh installer
set -e
ROOT=$(cd "$(dirname "$0")/.." && pwd)
cd "$ROOT"

version=$(sed -n 's/.*MelonInfo(typeof(UndisputedAccess.Main), "Undisputed Access", "\([0-9.]*\)".*/\1/p' src/UndisputedAccess/Main.cs)
[ -n "$version" ] || { echo "No version in Main.cs" >&2; exit 1; }
grep -q "^## $version\$" CHANGELOG.md || { echo "CHANGELOG.md has no '## $version' section" >&2; exit 1; }

python tools/extract_strings.py >/dev/null

for p in UndisputedAccess InteropFix; do
  OUT=$(dotnet build "src/$p" -c Release 2>&1) || { echo "$OUT" | grep -E " error " | sort -u; echo BUILD FAILED; exit 1; }
done

P=release/payload
rm -rf "$P"
mkdir -p "$P/Mods" "$P/Plugins" "$P/UndisputedAccess"
cp src/UndisputedAccess/bin/Release/UndisputedAccess.dll "$P/Mods/"
cp src/InteropFix/bin/Release/UndisputedInteropFix.dll "$P/Plugins/"
cp README.md CUES.md CHANGELOG.md "$P/UndisputedAccess/"

if [ "$1" = installer ]; then
  mkdir -p installer
  cp ../installer/target/release/UndisputedAccessibilityInstaller.exe installer/
fi
[ -f installer/UndisputedAccessibilityInstaller.exe ] || { echo "installer/UndisputedAccessibilityInstaller.exe is missing: run tools/release.sh installer" >&2; exit 1; }

echo "Staged $version:"
find "$P" -type f | sort
