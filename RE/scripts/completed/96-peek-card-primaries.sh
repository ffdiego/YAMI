#!/usr/bin/env bash
# C06: primaries and availabilities of Inspection (0x489) and Patrol Robo (0x243): how the native shows the card
# looked at (hand card at random / one opponent Set card) and how the face-down target is chosen. No live duel.
set -euo pipefail
cd "$(dirname "$0")/../../.."
python3 RE/scripts/export_ghidra_visual_bundle.py \
  --targets 0058C2E0 00585E70 00581CD0 0057D8B0 0057AA30 0057F9F0 00594B70 \
  --disassemble --instruction-count 384 --retry-missing \
  --output scratch/ghidra-peek-card-primaries.zip
