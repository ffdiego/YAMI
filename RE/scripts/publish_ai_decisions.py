#!/usr/bin/env python3
"""Publish the AI badge: decisions of the original's Joey that our CPU repeats.

The replays are private, so the measure is typed into docs/architecture/ai-decision-score.json after running
`Joey.Lab ydr-decisions --both` (docs/plans/AI.md, I07). Only duels compared before anything was adjusted to them count:
a score over duels the CPU was adjusted to says nothing.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DOCS = ROOT.parent / "docs/architecture"
SCORE = DOCS / "ai-decision-score.json"
BADGE = DOCS / "badges/ai.json"


def generated(text: str) -> str:
    score = json.loads(text)
    same, compared, duels = (score.get(key) for key in ("same", "compared", "duels"))
    if score.get("schemaVersion") != 1 or not all(type(n) is int for n in (same, compared, duels)):
        raise ValueError("Unsupported AI score")
    if not 0 <= same <= compared or compared == 0 or duels < 1 or score.get("adjustedTo") is not False:
        raise ValueError("The AI score needs a set of duels the CPU was not adjusted to")
    pct = 100 * same / compared
    badge = {"schemaVersion": 1, "label": "AI",
             "message": f"{same}/{compared} decisões ({pct:.2f}%)",
             "color": "brightgreen" if pct >= 70 else "blue" if pct >= 20 else "orange"}
    return json.dumps(badge, indent=2, ensure_ascii=False) + "\n"


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args(argv)
    expected = generated(SCORE.read_text(encoding="utf-8"))
    if args.check:
        if not BADGE.is_file() or BADGE.read_text(encoding="utf-8") != expected:
            parser.error("Generated AI badge out of date")
    else:
        BADGE.write_text(expected, encoding="utf-8")
    print(json.loads(expected)["message"])
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
