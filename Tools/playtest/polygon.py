"""The feel testing ground: one long room that only the stand loads (dev command `polygon <file>`; the game's data has no such place).
Writes Tools/playtest/polygon.txt: the room (legend - RoomTemplate.cs) and, as comments, what the stand draws and where it can put Tim:
  // label x y text     a number on the back wall (distance, height of a ledge, width of a gap)
  // tick x y h         a post on the floor
  // zone name x y      where `bench zone name` puts Tim
One character is one unit. The floor's top is y = 2. Tim jumps 3 units, grabs a stone ledge 1.25 under its top and a board 1.25 above his jump.

  python Tools/playtest/polygon.py"""
import os

W, H, FLOOR = 326, 20, 2
g = [["." for _ in range(W)] for _ in range(H)]          # g[y][x], y = 0 is the bottom
notes = []


def fill(x0, x1, y0, y1, c="#"):
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            g[y][x] = c


def label(x, y, text):
    notes.append(f"// label {x} {y} {text}")


def zone(name, x, y):
    notes.append(f"// zone {name} {x} {y}")


fill(0, W - 1, 0, FLOOR - 1)
fill(0, W - 1, H - 1, H - 1)
fill(0, 0, 0, H - 1)
fill(W - 1, W - 1, 0, H - 1)

# 1. the running track: 40 units with a post every unit and a number every five
g[FLOOR][3] = "@"
zone("track", 3.5, FLOOR)
for i in range(41):
    notes.append(f"// tick {5 + i} {FLOOR} {0.7 if i % 5 == 0 else 0.25}")
    if i % 5 == 0:
        label(5 + i, FLOOR + 1.2, str(i))

# 2. stone ledges 1 to 5 units high (3 is the jump, 4 the jump and the hands, 5 is out of reach from the floor), four units apart
zone("ledges", 50.5, FLOOR)
for i, h in enumerate((1, 2, 3, 4, 5)):
    x = 54 + i * 8
    fill(x, x + 3, FLOOR, FLOOR + h - 1)
    label(x + 2, FLOOR + h + 2.4, str(h))

# 3. gaps 2 to 7 units wide in a terrace 3 units high: every pit has the floor in it and a way out
fill(100, 186, FLOOR, FLOOR + 2)
zone("gaps", 104.5, FLOOR + 3)
x = 110
for w in (2, 3, 4, 5, 6, 7):
    fill(x, x + w - 1, FLOOR, FLOOR + 2, ".")
    label(x + w / 2, FLOOR + 5.6, str(w))
    x += w + 8

# 4. boards to drop through, 2 to 5 units up (4 is the jump and the hands, 5 is out of reach), then a ladder to a high board
zone("shelves", 189.5, FLOOR)
for i, h in enumerate((2, 3, 4, 5)):
    x = 192 + i * 10
    fill(x, x + 6, FLOOR + h, FLOOR + h, "-")
    label(x + 3.5, FLOOR + h + 2.4, str(h))
for y in (FLOOR + 2, FLOOR + 4, FLOOR + 6, FLOOR + 8):
    fill(232, 234, y, y, "=")
fill(235, 245, FLOOR + 10, FLOOR + 10, "-")
label(240, FLOOR + 12.4, "10")

# 5. low ceilings: 2 units of air (Tim is 1.6), then 3, then a corner to clip with the head
zone("ceiling", 248.5, FLOOR)
fill(251, 259, FLOOR + 2, H - 2)
label(255, FLOOR + 1.2, "2")
fill(262, 270, FLOOR + 3, H - 2)
label(266, FLOOR + 1.6, "3")

# 6. the arena: a dummy, open air above for whatever flies, boards on the far side to dive from
zone("arena", 284.5, FLOOR)
# the dummy is a beast set by the stand (Polygon.Enter): a thing would not stop the swing's step
fill(306, 313, FLOOR + 2, FLOOR + 2, "-")
fill(310, 317, FLOOR + 4, FLOOR + 4, "-")

out = os.path.join(os.path.dirname(__file__), "polygon.txt")
with open(out, "w", encoding="utf-8", newline="\n") as f:
    f.write("// Полигон ощущения: генерирует Tools/playtest/polygon.py, руками не править.\n")
    f.write("\n".join(notes) + "\n")
    f.write("== polygon Start oneway\n")
    for y in range(H - 1, -1, -1):
        f.write("".join(g[y]) + "\n")
print(out, W, "x", H)
