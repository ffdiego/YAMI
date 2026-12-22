# 96 — the attract demo's duels as replay data, under Proton. In the demo (scene mode 7) the original plays both sides by
# itself, so every duel holds decisions of Joey on both. Logs, for each duel: the header fields and the two source decks
# at 005BFEB0, and every replay record at its recorder 00449D50. Build the .ydr files with scripts/demo_replays.py.
# YUGIRE_DEMO_SPEED (updates per second, default 600) replaces the 60 of -speedy at 005EB618. No clicks are needed.
set confirm off
set pagination off
set debuginfod enabled off
handle SIGUSR1 SIGUSR2 nostop noprint pass
python
import gdb, json, os, time
out = open(os.environ.get("YUGIRE_PROBE_OUT", "/tmp/demo-replays.jsonl"), "a", buffering=1)
speed = int(os.environ.get("YUGIRE_DEMO_SPEED", "600"))
def reg(n): return int(gdb.parse_and_eval("$" + n)) & 0xffffffff
def raw(a, n): return bytes(gdb.selected_inferior().read_memory(a, n))
def read(a, s=4): return int.from_bytes(raw(a, s), "little")
def log(**row): out.write(json.dumps(row) + "\n")
class Begin(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x005bfeb0", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        esp = reg("esp")
        log(k="duel", t=round(time.time(), 2), mode=read(0x005f3294), version=read(0x005f3284), association=read(0x005f3288),
            first=read(0x005f328c), seed=read(0x005f3290), args=[read(esp + 4 * j) for j in range(1, 4)],
            decks=[raw(0x00a54e60 + 0xe2 * j, 0xe2).hex() for j in range(2)])
        return False
class Record(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x00449d50", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        log(k="r", w=raw(read(reg("esp") + 4), 8).hex())
        return False
Begin(); Record()
log(k="speed", was=read(0x005eb618), now=speed)
gdb.selected_inferior().write_memory(0x005eb618, speed.to_bytes(4, "little"))
end
continue
quit
