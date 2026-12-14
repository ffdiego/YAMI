#!/usr/bin/env bash
# C06: Earthshaker (0x449) and Scroll of Bewitchment (0x5A8) primaries/preparations: how the Attribute is chosen (dialog,
# opcode, CPU pick) and applied. No live duel.
set -euo pipefail
cd "$(dirname "$0")/../../.."
python3 RE/scripts/export_ghidra_visual_bundle.py \
  --targets 0058A690 00584500 00581740 005971A0 005BCCC0 00441C90 00442640 00442C00 00442DF0 00442A70 00442A40 00442210 00442220 00442420 \
  --disassemble --instruction-count 512 --retry-missing \
  --output scratch/ghidra-attribute-choice.zip
