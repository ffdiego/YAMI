#!/usr/bin/env bash
# V55/C06: the native Type window (type 4: layout 00442050, click 004420D0, focus 004420A0, constructor 00441C90 height)
# and its request handler 005A9870 with the CPU rule (005B0540 owned-card check), plus the type-name getter 00402590
# and the vtable 005DAEC0. No live duel.
set -euo pipefail
cd "$(dirname "$0")/../../.."
python3 RE/scripts/export_ghidra_visual_bundle.py \
  --targets 00442050 00442090 00402590 005A9870 \
  --disassemble --instruction-count 160 --retry-missing \
  --memory 005DAEC0:64 --instruction-window 00441E40:60 \
  --output scratch/ghidra-type-window.zip
python3 RE/scripts/export_ghidra_visual_bundle.py \
  --targets 004420D0 004420A0 00441C90 005B0540 \
  --disassemble --instruction-count 200 --retry-missing \
  --output scratch/ghidra-type-window2.zip
