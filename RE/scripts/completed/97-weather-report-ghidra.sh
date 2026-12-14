#!/usr/bin/env bash
# C06: Weather Report (0x246) primary/availability and the second Battle Phase it grants (which flag, which phase
# transition reads it). No live duel.
set -euo pipefail
cd "$(dirname "$0")/../../.."
python3 RE/scripts/export_ghidra_visual_bundle.py \
  --targets 00585F50 0057FA60 005AE3E0 00571BC0 \
  --disassemble --instruction-count 256 --retry-missing \
  --output scratch/ghidra-weather-report.zip
