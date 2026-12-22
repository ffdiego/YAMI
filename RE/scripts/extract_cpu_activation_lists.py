#!/usr/bin/env python3
"""List the Spells and Traps Joey plays by himself, from the table at VA 005DD0A8..005DD980 of joey_pc.exe.

Each entry is a resource ID (uint16, padded to 4) and the function that says whether he wants to play the card; 00581040
always says yes. Usage: extract_cpu_activation_lists.py joey_pc.exe
"""
import hashlib
import struct
import sys

SHA256 = "db8fe7b7ea4b12f18a9bb1777b5f5b8eab254011db2a52571a0264725505b6de"
BASE = 0x400000  # the sections of this file sit at their virtual offsets
LISTS = {
    "responses, first list (005B3B50)": (0x5DD0A8, 0x5DD308),
    "responses, second list (005B3B90)": (0x5DD308, 0x5DD3C8),
    "stage 1, before the Normal Summon (005B62F0)": (0x5DD3C8, 0x5DD4C0),
    "stage 2, after it (005B6630)": (0x5DD4C0, 0x5DD850),
    "battle (005B6660)": (0x5DD850, 0x5DD858),
    "monster effects (005B6690)": (0x5DD858, 0x5DD8D0),
    "stage 7, end of the turn (005B69D0)": (0x5DD8D0, 0x5DD980),
}


def main() -> int:
    if len(sys.argv) != 2:
        print(__doc__)
        return 2
    data = open(sys.argv[1], "rb").read()
    if hashlib.sha256(data).hexdigest() != SHA256:
        print("unexpected executable", file=sys.stderr)
        return 1
    for name, (start, end) in LISTS.items():
        print(f"# {name}")
        for address in range(start, end, 8):
            card, function = struct.unpack_from("<HxxI", data, address - BASE)
            print(f"{address:08X} {card:5d} {function:08X}{' always' if function == 0x581040 else ''}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
