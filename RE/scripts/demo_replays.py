#!/usr/bin/env python3
"""Turn the duels of the original's attract demo into .ydr replays.

Usage: demo_replays.py PROBE.jsonl OUT_DIR
PROBE is the output of scripts/regression/96-wine-demo-replays.gdb. In the demo both players are the original's own AI, so
these files are decisions of Joey that nobody chose or adjusted: a validation set for `Joey.Lab ydr-decisions`.
The layout is the one 0044AD50 reads (docs/29-replay-ydr.md); the 8-byte save id is left at zero. The last duel of a
session is written up to its last finished turn; run the script again on the grown capture to complete it.
Card ids: the decks in memory hold internal indexes; scratch/allcards.txt maps them to resource ids.
"""
import json
import re
import struct
import sys
from pathlib import Path

root = Path(__file__).resolve().parents[2]


def resource_ids():
    ids = {}
    for line in (root / "scratch" / "allcards.txt").read_text(encoding="utf-8", errors="replace").splitlines():
        found = re.match(r"#(\d+)\s+idx (\d+)\s", line)
        if found:
            ids[int(found[2])] = int(found[1])
    return ids


def deck(source, ids):
    """Main deck, then the lists at +BE and +A0; counts at +DC, +E0 and +DE (00449EF0)."""
    out = b""
    for at, count_at, most in ((0, 0xDC, 80), (0xBE, 0xE0, 15), (0xA0, 0xDE, 15)):
        count = min(struct.unpack_from("<H", source, count_at)[0], most)
        cards = [ids[index] for index in struct.unpack_from(f"<{count}H", source, at)]
        out += struct.pack(f"<H{count}H", count, *cards)
    return out


def replay(duel, records, ids):
    sources = [bytes.fromhex(text) for text in duel["decks"]]
    lists = [sources[int(duel["association"] != 0)], sources[int(duel["association"] != 1)]]
    head = b"YGR\0" + bytes(8) + struct.pack("<4I", duel["version"], duel["association"], duel["first"], duel["seed"])
    return head + b"".join(deck(source, ids) for source in lists) + struct.pack("<I", len(records)) + b"".join(records)


def main():
    probe, folder = Path(sys.argv[1]), Path(sys.argv[2])
    folder.mkdir(parents=True, exist_ok=True)
    ids, duels = resource_ids(), []
    for line in probe.read_text().splitlines():
        row = json.loads(line)
        if row["k"] == "duel":
            duels.append((row, []))
        elif row["k"] == "r" and duels:
            duels[-1][1].append(bytes.fromhex(row["w"]))
    for duel, records in duels:
        ended = any(struct.unpack_from("<H", record)[0] & 0xFFF == 4 for record in records)
        if duel["mode"] != 7 or not records:
            continue
        if not ended:  # what the last turn did is only half known
            turns = [i for i, record in enumerate(records) if struct.unpack_from("<H", record)[0] & 0xFFF == 3]
            if not turns:
                continue
            records = records[:turns[-1] + 1]
        path = folder / f"demo-{duel['seed']}.ydr"
        path.write_bytes(replay(duel, records, ids))
        print(f"{path}: {len(records)} records{'' if ended else ' (cut)'}")


if __name__ == "__main__":
    main()
