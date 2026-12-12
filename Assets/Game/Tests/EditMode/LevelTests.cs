using System.Collections.Generic;
using System.Linq;
using Kitchen;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Rooms, concept graphs and layouts: every hand-made room can be crossed, every generated biome is whole.</summary>
public class LevelTests
{
    static Content C => AssetDatabase.LoadAssetAtPath<Content>("Assets/Game/Data/Content.asset");
    static IEnumerable<string> Biomes => C.biomes.Select(b => b.id);

    [SetUp] public void Load() { Content.I = C; }

    /// <summary>Cells where Tim can stand, reached from a start by walking, falling, dropping and jumping: up to 2 cells onto a shelf,
    /// 3 onto stone (the ledge helps with the last bit), 2 cells across.</summary>
    public static HashSet<Vector2Int> Reach(System.Func<int, int, char> at, int w, int h, IEnumerable<Vector2Int> from)
    {
        bool Solid(int x, int y) => x < 0 || y < 0 || x >= w || y >= h || RoomTemplate.IsSolid(at(x, y));
        bool Shelf(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && RoomTemplate.IsShelf(at(x, y));
        bool Wet(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && RoomTemplate.IsWater(at(x, y));
        bool Free(int x, int y) => !Solid(x, y) && !Solid(x, y + 1);
        bool Stand(int x, int y) => Free(x, y) && (Solid(x, y - 1) || Shelf(x, y - 1) || Wet(x, y));
        var seen = new HashSet<Vector2Int>(); var q = new Queue<Vector2Int>();
        void Land(int x, int y) { while (y > 0 && !Stand(x, y)) { if (Solid(x, y)) return; y--; } var p = new Vector2Int(x, y); if (Stand(x, y) && seen.Add(p)) q.Enqueue(p); }
        foreach (var f in from) Land(f.x, f.y);
        while (q.Count > 0)
        {
            var p = q.Dequeue();
            if (Shelf(p.x, p.y - 1) && !Solid(p.x, p.y - 2)) Land(p.x, p.y - 1);         // down through the shelf
            if (Wet(p.x, p.y) && p.y > 0 && !Solid(p.x, p.y - 1)) Land(p.x, p.y - 1);   // low water: he stands on the bottom
            // a bud throws one up six, a tray rides up four and a jump goes on
            bool lift = false; for (int k = -1; k <= 1; k++) lift |= p.x + k >= 0 && p.x + k < w && at(p.x + k, p.y) is '(' or '|';
            for (int up = 1; lift && up <= 5 && Free(p.x, p.y + up); up++)
                for (int far = -3; far <= 3; far++)
                {
                    bool way = true; for (int k = 1; k <= Mathf.Abs(far); k++) way &= Free(p.x + (far < 0 ? -k : k), p.y + up);
                    if (way && Stand(p.x + far, p.y + up)) Land(p.x + far, p.y + up);
                }
            for (int d = -1; d <= 1; d += 2)
            {
                if (Free(p.x + d, p.y)) Land(p.x + d, p.y);
                for (int up = 1; up <= 3; up++)
                {
                    bool clear = true; for (int k = 1; k <= up; k++) clear &= !Solid(p.x, p.y + k) && !Solid(p.x, p.y + k + 1);
                    if (!clear) break;
                    for (int far = 0; far <= 2; far++)
                    {
                        int x = p.x + d * far, y = p.y + up;
                        bool way = true; for (int k = 1; k <= far; k++) way &= Free(p.x + d * k, y);
                        if (!way) break;
                        if (Stand(x, y) && (Solid(x, y - 1) || up <= 2)) Land(x, y);
                        else if (up == 2 && far > 0) Land(x, y);                          // over a gap and down
                    }
                }
            }
        }
        return seen;
    }

    [Test] public void Rooms_ParseAndHaveDoors([ValueSource(nameof(Biomes))] string biome)
    {
        foreach (var t in Content.Rooms(biome))
        {
            if (t.type is RoomType.FieldKitchen or RoomType.Boss) continue;
            Assert.Greater(t.doors.Count, 0, t.name);
            Assert.GreaterOrEqual(t.h, 7, t.name);
            foreach (var d in t.doors) if (d.side is Side.Left or Side.Right) Assert.IsTrue(RoomTemplate.IsSolid(t[d.side == Side.Left ? 0 : t.w - 1, d.at - 1]), $"{t.name}: a door at {d.at} without a doorstep");
        }
    }

    /// <summary>From any door of a room every other door, every chest, campfire and beast's place can be reached.</summary>
    [Test] public void Rooms_EveryDoorReachesEverything([ValueSource(nameof(Biomes))] string biome)
    {
        var bad = new List<string>();
        foreach (var t in Content.Rooms(biome))
        {
            if (t.name.EndsWith("~") || t.tags.Contains("tiles") || t.type is RoomType.FieldKitchen or RoomType.Boss) continue;
            // the top doors open at once, each with its shelves
            var g = new char[t.w, t.h];
            for (int x = 0; x < t.w; x++) for (int y = 0; y < t.h; y++) g[x, y] = t[x, y];
            foreach (var d in t.doors)
            {
                if (d.side != Side.Top) continue;
                foreach (int y in t.Ladder(d.at)) for (int i = 0; i < 3; i++) if (g[d.at + i, y] == '.') g[d.at + i, y] = '-';
                for (int y = t.h - 1; y > 1 && RoomTemplate.IsSolid(g[d.at, y]); y--) for (int i = 0; i < 3; i++) g[d.at + i, y] = '.';
            }
            var starts = new List<(string n, Vector2Int at, System.Func<HashSet<Vector2Int>, bool> hit)>();
            foreach (var d in t.doors)
            {
                int x = d.side == Side.Left ? 1 : t.w - 2;
                if (d.side is Side.Left or Side.Right) { var p = new Vector2Int(x, d.at); starts.Add(($"{d.side}{d.at}", p, s => s.Contains(p))); }
                else if (d.side == Side.Top)
                {
                    // the ladder of a door in the ceiling ends where the stone it is cut through begins
                    int a = d.at, ceil = t.h - 1; while (ceil > 1 && Enumerable.Range(0, 3).All(k => RoomTemplate.IsSolid(t[a + k, ceil]))) ceil--;
                    starts.Add(($"Top{a}", new Vector2Int(a + 1, t.h - 2), s => s.Any(c => c.x >= a && c.x <= a + 2 && c.y >= ceil - 1)));
                }
            }
            foreach (var a in starts)
            {
                var s = Reach((x, y) => g[x, y], t.w, t.h, new[] { a.at });
                foreach (var b in starts) if (b.n != a.n && !b.hit(s)) bad.Add($"{t.name}: {a.n} -> {b.n}");
                for (int x = 0; x < t.w; x++) for (int y = 0; y < t.h; y++)
                    if (char.IsLetter(t[x, y]) && t[x, y] is not ('D' or 'S' or 'l' or 'f' or 'a' or 'v' or 'g' or 'w') && !s.Any(c => Mathf.Abs(c.x - x) <= 1 && c.y - y is >= -1 and <= 1)) bad.Add($"{t.name}: {a.n} -> '{t[x, y]}' at {x},{y}");
            }
        }
        Assert.IsEmpty(bad, string.Join("\n", bad.Take(40)));
    }

    [Test] public void Generator_40Seeds_WholeBiomes([ValueSource(nameof(Biomes))] string biome)
    {
        var b = Content.Biome(biome);
        var names = new HashSet<string>(); double worst = 0;
        foreach (var graphs in new[] { b.graphs, string.IsNullOrEmpty(b.firstGraph) ? null : new[] { b.firstGraph } })
        {
            if (graphs == null) continue;
            for (int seed = 1; seed <= 40; seed++)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var l = LevelGenerator.Generate(biome, Content.Rooms(biome), graphs, seed);
                worst = System.Math.Max(worst, sw.Elapsed.TotalSeconds);
                foreach (var r in l.rooms)
                {
                    names.Add(r.template.name.TrimEnd('~'));
                    Assert.AreEqual((r.parent != null ? 1 : 0) + l.rooms.Count(k => k.parent == r), r.doors.Count, $"seed {seed}: doors of {r.template.name}");
                    foreach (var (d, to) in r.doors)
                    {
                        // both rooms open the same three cells
                        var mine = Level.DoorWorld(r, d); var back = to.doors.Find(x => x.to == r);
                        Assert.IsNotNull(back.to); var theirs = Level.DoorWorld(to, back.door);
                        Assert.Less((mine.center - theirs.center).magnitude, 0.01f, $"seed {seed}: {r.template.name} - {to.template.name}");
                    }
                    foreach (var o in l.rooms) if (o != r) Assert.IsFalse(o.Rect.Overlaps(r.Rect), $"seed {seed}: {o.template.name} over {r.template.name}");
                }
            }
        }
        Debug.Log($"[LevelTests] {biome}: {names.Count} rooms used, slowest {worst:0.00}s");
        Assert.Less(worst, 6.0, "a biome is laid out in time");
        Assert.GreaterOrEqual(names.Count, Content.Rooms(biome).Count(t => !t.name.EndsWith("~")) * 0.85, "every room gets used");      // cursed and key rooms are rare by design
    }

    [Test] public void Generator_SameSeedSameLevel()
    {
        var a = LevelGenerator.Generate("cellar", Content.Rooms("cellar"), Content.Biome("cellar").graphs, 77);
        var b = LevelGenerator.Generate("cellar", Content.Rooms("cellar"), Content.Biome("cellar").graphs, 77);
        Assert.AreEqual(string.Join("|", a.rooms.Select(r => r.template.name + r.pos)), string.Join("|", b.rooms.Select(r => r.template.name + r.pos)));
    }
}
