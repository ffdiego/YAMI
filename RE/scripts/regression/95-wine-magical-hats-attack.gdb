# 95 — C06: what happens to a declared attack when Magical Hats answers it, in a live duel under Proton.
# Logs every enqueue 005B9170 (opcode word and arguments) (k="e"), every prompt text 005BF800 (k="t"), every window
# request 005BF9A0 (k="w") and every call of the Magical Hats primary 00587A90 with its state byte (k="h").
# Drive the duel with scripts/proton_drive.py and force the decks with scripts/native_force_cards.py.
# Output: JSON lines in $YUGIRE_PROBE_OUT.
set confirm off
set pagination off
set debuginfod enabled off
handle SIGUSR1 SIGUSR2 nostop noprint pass
python
import gdb, json, os, time
out = open(os.environ.get("YUGIRE_PROBE_OUT", "/tmp/magical-hats.jsonl"), "a", buffering=1)
def reg(n): return int(gdb.parse_and_eval("$" + n)) & 0xffffffff
def read(a, s=4): return int.from_bytes(gdb.selected_inferior().read_memory(a, s), "little")
def emit(k, **f): out.write(json.dumps(dict(k=k, t=round(time.time(), 3), caller=read(reg("esp")), **f)) + "\n")
class Enqueue(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x005b9170", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        esp = reg("esp"); emit("e", args=[read(esp + 4 * j) for j in range(1, 5)])
        return False
class Text(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x005bf800", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        a = read(reg("esp") + 4)
        emit("t", dlg=a if a < 0x10000 else -1)
        return False
class Window(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x005bf9a0", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        esp = reg("esp"); emit("w", type=read(esp + 4), arg=read(esp + 8))
        return False
class Hats(gdb.Breakpoint):
    def __init__(self): super().__init__("*0x00587a90", type=gdb.BP_HARDWARE_BREAKPOINT, internal=True)
    def stop(self):
        emit("h", state=read(0x00a55c8a, 2))
        return False
Enqueue(); Text(); Window(); Hats()
end
continue
quit
