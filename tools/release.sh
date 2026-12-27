#!/usr/bin/env bash
# Builds the files of a release: YAMI for Windows and Linux, ready to run without .NET installed.
#   tools/release.sh [output folder, default scratch/release]
# The original game's files are never included. Two players need copies made from the same commit, so commit first.
set -euo pipefail
cd "$(dirname "$0")/.."
out=${1:-scratch/release}
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' src/Directory.Build.props)
[ -z "$(git status --porcelain --untracked-files=no)" ] || { echo "There are changes not committed: both players would have the same version with different code." >&2; exit 1; }
mkdir -p "$out"
for rid in win-x64 linux-x64; do
    folder="$out/$rid/YAMI"
    rm -rf "${out:?}/$rid"
    dotnet publish src/YAMI.App -c Release -r "$rid" --self-contained -o "$folder" -nologo -v q \
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -p:DebugSymbols=false
    rm -f "$folder/YAMI.Lab.runtimeconfig.json" # the game only uses it as a library
    sed 's/\r*$/\r/' tools/release/LEIA-ME.txt > "$folder/LEIA-ME.txt" # Notepad
    mkdir -p "$folder/user/packs" "$folder/user/decks" # a place to drop files before the first run
    if find "$folder" -iname '*.dat' -o -iname '*.ydc' | grep -q .; then echo "Files of the original game in $folder." >&2; exit 1; fi
    if [ "$rid" = win-x64 ]; then
        file="YAMI-$version-windows-x64.zip"; rm -f "$out/$file"; (cd "$out/$rid" && zip -qr "../$file" YAMI)
    else
        file="YAMI-$version-linux-x64.tar.gz"; tar -C "$out/$rid" -czf "$out/$file" YAMI
    fi
    (cd "$out" && ls "$rid/YAMI" && du -h "$file" && sha256sum "$file")
done
