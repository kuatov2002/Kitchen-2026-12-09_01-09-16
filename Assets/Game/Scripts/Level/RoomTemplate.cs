using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    public enum RoomType { Start, Intro, Combat, Climb, Campfire, Treasure, Secret, Shop, Event, Timed, Cursed, Arena, Exit, FieldKitchen, Boss, Key }

    public enum Side { Left, Right, Top, Bottom }

    /// <summary>What a doorway of a main room is for: D any, [ the way in, ] the way on (then D leads only aside). A mirrored room is walked the other way round.</summary>
    public enum Role { Any, In, Out }

    /// <summary>An opening of three cells in the border of a room. Left and right doors stand on the floor of the room.</summary>
    [Serializable]
    public struct RoomDoor
    {
        public Side side;
        public int at;      // left/right: lowest open row; top/bottom: leftmost open column
        public Role role;
        public const int Size = 3;
    }

    /// <summary>One hand-made room, written as text (Assets/Game/Data/Rooms): one character is one unit of the world.
    /// # stone   - wooden shelf (one-way)   = hanging plank (one-way)   D a door (3 cells in the border)   ^ spikes
    /// e enemy (s t m… a species' own place)   E elite or a tougher enemy   j jam jar   C campfire   T chest   K cursed chest
    /// U utensil   p portion   P bundle of provision   L kitchen lift   N spice merchant   V event   X way out   Y second way out
    /// @ Tim   S cracked wall   h hazard of the biome (an oven)   a fire alarm bell   b flour sack   > < conveyor belts
    /// [ ] a door in, a door on (Role)   ~ water by the clock   { } a chute of water running left, right   % rotten board   * ice stone   _ ice shelf   v icicle   c mine cart
    /// " vine that swings   ( bud that throws up   ; bog   ' drop of dew   + roast on a spit   | tray on chains   everything else is air.</summary>
    public class RoomTemplate
    {
        public string name, biome;
        public RoomType type;
        public int w, h;
        public char[] cells;               // row 0 is the bottom
        public readonly List<RoomDoor> doors = new();
        public readonly HashSet<string> tags = new();

        public char this[int x, int y] => x < 0 || y < 0 || x >= w || y >= h ? '#' : cells[y * w + x];
        public static bool IsSolid(char c) => c is '#' or 'D' or '[' or ']' or 'S' or '*';
        static bool IsDoor(char c) => c is 'D' or '[' or ']';
        public static bool IsShelf(char c) => c is '-' or '=' or '>' or '<' or '_' or '%' or '"' or '+';
        public static bool IsWater(char c) => c is '~' or '{' or '}';

        /// <summary>Rows of the little shelves that hang under a hole in the ceiling: every second row, from the hole down to the first
        /// surface the room itself has there. They appear only when the door is used.</summary>
        public List<int> Ladder(int at)
        {
            var rows = new List<int>();
            int y = h - 2;
            while (y > 1 && IsSolid(this[at + 1, y])) y--;            // a thick ceiling: the hole goes through it
            for (; y > 1; y -= 2)
            {
                rows.Add(y);
                int s = y - 1;
                while (s > 0 && !IsSolid(this[at + 1, s]) && !IsShelf(this[at + 1, s])) s--;
                if (y - s <= 2) break;
            }
            return rows;
        }

        public RoomTemplate Mirrored()
        {
            var m = new RoomTemplate { name = name + "~", biome = biome, type = type, w = w, h = h, cells = new char[w * h] };
            foreach (var t in tags) m.tags.Add(t);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) m.cells[y * w + x] = cells[y * w + (w - 1 - x)] switch { '>' => '<', '<' => '>', '{' => '}', '}' => '{', '[' => ']', ']' => '[', var c => c };
            m.FindDoors();
            return m;
        }

        void FindDoors()
        {
            doors.Clear();
            for (int y = 0; y + 2 < h; y++)
            {
                Run(Side.Left, y, 0, y, 0, 1);
                Run(Side.Right, y, w - 1, y, 0, 1);
            }
            for (int x = 1; x + 2 < w - 1; x++)
            {
                Run(Side.Bottom, x, x, 0, 1, 0);
                Run(Side.Top, x, x, h - 1, 1, 0);
            }
        }

        void Run(Side side, int at, int x, int y, int dx, int dy)
        {
            char c = this[x, y];
            if (!IsDoor(c) || this[x + dx, y + dy] != c || this[x + dx * 2, y + dy * 2] != c || this[x - dx, y - dy] == c) return;
            doors.Add(new RoomDoor { side = side, at = at, role = c == '[' ? Role.In : c == ']' ? Role.Out : Role.Any });
        }

        /// <summary>Parses a biome's file. A room starts with "== name type [tags…]", its rows follow top to bottom.</summary>
        public static List<RoomTemplate> Parse(string biome, string text)
        {
            var list = new List<RoomTemplate>();
            RoomTemplate cur = null;
            var rows = new List<string>();
            void Close()
            {
                if (cur == null) return;
                while (rows.Count > 0 && rows[^1].Trim().Length == 0) rows.RemoveAt(rows.Count - 1);
                cur.h = rows.Count; cur.w = 0;
                foreach (var r in rows) cur.w = Mathf.Max(cur.w, r.Length);
                cur.cells = new char[cur.w * cur.h];
                for (int y = 0; y < cur.h; y++)
                {
                    string r = rows[cur.h - 1 - y];
                    if (r.Length != cur.w) throw new FormatException($"{biome}/{cur.name}: row {cur.h - 1 - y} is {r.Length} wide, not {cur.w}");
                    for (int x = 0; x < cur.w; x++) cur.cells[y * cur.w + x] = r[x];
                }
                cur.FindDoors();
                list.Add(cur);
                cur = null; rows.Clear();
            }
            foreach (var raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r', ' ');
                if (line.StartsWith("=="))
                {
                    Close();
                    var p = line.Substring(2).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    cur = new RoomTemplate { biome = biome, name = p[0], type = (RoomType)Enum.Parse(typeof(RoomType), p[1], true) };
                    for (int i = 2; i < p.Length; i++) cur.tags.Add(p[i]);
                }
                else if (cur != null && line.Length > 0 && !line.StartsWith("//")) rows.Add(line);
            }
            Close();
            return list;
        }
    }
}
