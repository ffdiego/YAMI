#!/usr/bin/env bash
# What the light effects (E10) and the shockwave (E14) cost on this machine's graphics card, at their worst and without a pause.
# Usage: RE/scripts/measure_effects.sh [Joey.App options, e.g. --window-scale=1.8]. It opens the game's window for half a minute.
set -euo pipefail
root="$(cd "$(dirname "$0")/../.." && pwd)"
cd "$root"
dotnet build src/Joey.App -c Release -nologo -v q >/dev/null
dotnet src/Joey.App/bin/Release/net10.0/Joey.App.dll "$root/../passion/data.dat" --no-audio --no-music --enhanced --measure-effects \
    --duel-script=RE/scripts/fixtures/effects-table.txt "$@" 2>&1 | grep -E "\[effects\]|Renderer:|Version:"
