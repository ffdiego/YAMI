# 92 — timing of the original's command queue while it plays a replay (Replay Mode), under Proton.
# Logs every change of the head command (00A550A0/00A550A4) seen by the dispatcher 005B9470 with
# wall-clock time, the dispatcher call count (i) and the main loop counter 005F2FB4 (f), and every enqueue (005B9170). No screenshots (see 89 for those).
# Output: JSON lines in $YUGIRE_PROBE_OUT. Drive the menu with scripts/native_replay_play.py.
set confirm off
set pagination off
set debuginfod enabled off
handle SIGUSR1 SIGUSR2 nostop noprint pass
python
import gdb, json, os, time
out = open(os.environ.get("YUGIRE_PROBE_OUT", "/tmp/replay-timing.jsonl"), "a", buffering=1)
def reg(n): return int(gdb.parse_and_eval("$" + n)) & 0xffffffff
def read(a, s=4): return int.from_bytes(gdb.selected_inferior().read_memory(a, s), "little")
state = dict(n=0, last=None)
class Dispatch(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x005b9470", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        state["n"] += 1
        key = (read(0x00a550a0), read(0x00a550a4))
        if key != state["last"]:
            state["last"] = key
            if (key[0] & 0xfff) == 0x14:
                # 00403700 (Joey's Set reaction) fires only outside the turn window [005EB558, +8) and writes the turn
                # there; boot leaves -8. The attract demo before the replay leaves its own value, which suppressed the
                # turn-0 reaction in -speedy runs (chainlink seq 6, 14/12/2026). Restore the boot value at each duel start.
                previous = read(0x005eb558)
                gdb.selected_inferior().write_memory(0x005eb558, (0xfffffff8).to_bytes(4, "little"))
                out.write(json.dumps(dict(k="w", i=state["n"], t=round(time.time(), 3), previous=previous)) + "\n")
            out.write(json.dumps(dict(k="d", i=state["n"], t=round(time.time(), 3), a=key[0], b=key[1], s=read(0x005eb618), f=read(0x005f2fb4))) + "\n")
        return False
class Enqueue(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x005b9170", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        esp = reg("esp")
        out.write(json.dumps(dict(k="e", i=state["n"], t=round(time.time(), 3),
                                  args=[read(esp + 4 * j) for j in range(1, 5)])) + "\n")
        return False
class Rng(gdb.Breakpoint):
    # 0055C140, the presentation RNG (seeded with GetTickCount): log its caller so that gaps where a Joey reaction
    # selector drew can be left out of the comparison (they vary between runs of the original).
    def __init__(self): super().__init__("*0x0055c140", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        out.write(json.dumps(dict(k="r", i=state["n"], t=round(time.time(), 3), c=read(reg("esp")))) + "\n")
        return False
Dispatch(); Enqueue(); Rng()
end
continue
quit
