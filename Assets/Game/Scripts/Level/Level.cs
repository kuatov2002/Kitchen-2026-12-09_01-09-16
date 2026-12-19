using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Kitchen
{
    /// <summary>A biome being played: builds the generated layout in the world, wakes rooms up as Tim comes near, counts them
    /// cleared, locks the arena, keeps the run save in step. Every object and enemy has an id, so a reload finds the same level
    /// with the same things already taken.</summary>
    public partial class Level : Place
    {
        public static new Level I { get; private set; }

        public class Spawn { public int id; public Vector2 pos; public EnemyData data; public bool elite; public int wave; }

        public class Room
        {
            public RoomNode node;
            public Rect rect;                         // the whole room, walls included
            public Rect inner;                        // the air inside
            public readonly List<Spawn> spawns = new();
            public readonly List<Enemy> alive = new();
            public bool awake, cleared;
            public int hurtMark = -1;
            public int wave = -1;                     // an arena's current wave
            public bool locked;
            public bool ambush;                       // beasts still under the floor: they come up when Tim is halfway through
            public readonly List<Solid> gates = new();
            public readonly List<GameObject> gateLooks = new();
            public Vector2 reward;
        }

        public RunSave Run { get; private set; }
        public BiomeData Biome { get; private set; }
        public LevelLayout Layout { get; private set; }
        public readonly List<Room> rooms = new();
        public Room Current { get; private set; }
        public int CleanStreak { get; private set; }
        public float Time { get => Run.biomeTime; private set => Run.biomeTime = value; }

        public const int ClearedId = 100000, PackId = 1000000;      // a pack's second and third beast: the mark's id + 1, 2 million
        char[] _grid; int _w, _h; Vector2Int _origin;
        Vector2 _safe; float _safeT, _since = 9f; Room _before;
        Transform _root;

        // ------------------------------------------------------------------ building
        public void Build(RunSave run, BiomeData biome, bool firstRun)
        {
            I = this; Enter(); Water.Forget();
            Run = run; Biome = biome;
            Content.Skin = biome.Skin;
            _root = new GameObject("Biome").transform; _root.SetParent(transform, false);
            var graphs = firstRun && !string.IsNullOrEmpty(biome.firstGraph) ? new[] { biome.firstGraph } : biome.graphs;
            Layout = LevelGenerator.Generate(biome.id, Content.Rooms(biome.id), graphs, Seed(run, biome));
            const int margin = 12;
            _origin = new Vector2Int(Layout.bounds.xMin - margin, Layout.bounds.yMin - margin);
            _w = Layout.bounds.width + margin * 2; _h = Layout.bounds.height + margin * 2;
            _grid = new char[_w * _h];
            for (int i = 0; i < _grid.Length; i++) _grid[i] = '#';
            foreach (var n in Layout.rooms) Stamp(n);
            BuildSolids();
            LevelMesh.Build(_root, _grid, _w, _h, _origin, biome, Shader.Find("Kitchen/Level"));
            foreach (var r in rooms) { Populate(r); LevelDecor.Dress(_root, r, biome, this); }
            Ladder(default);
            foreach (var d in run.drops) if (d.room < rooms.Count) things.Add(new GadgetStand(this, rooms[d.room], d));
            Camera.main.backgroundColor = biome.dark * 0.55f + new Color(0, 0, 0, 1f);
            if (!LevelLook.Build(_root, this, biome)) LevelDecor.Far(_root, biome, Layout.bounds);      // a biome drawn in layers brings its own backdrop
        }

        public static int Seed(RunSave run, BiomeData b) { int h = run.seed; foreach (char c in b.id) h = h * 31 + c; return h & 0x3fffffff; }

        /// <summary>The level as it was built, for the map (Tour).</summary>
        public void Cells(out char[] grid, out int w, out int h, out Vector2Int origin) { grid = _grid; w = _w; h = _h; origin = _origin; }
        char Cell(int x, int y) { x -= _origin.x; y -= _origin.y; return x < 0 || y < 0 || x >= _w || y >= _h ? '#' : _grid[y * _w + x]; }
        void Set(int x, int y, char c) { x -= _origin.x; y -= _origin.y; if (x >= 0 && y >= 0 && x < _w && y < _h) _grid[y * _w + x] = c; }
        public bool ShelfAt(int x, int y) => RoomTemplate.IsShelf(Cell(x, y));
        public bool Solid(int x, int y) => RoomTemplate.IsSolid(Cell(x, y));

        void Stamp(RoomNode n)
        {
            var t = n.template;
            for (int y = 0; y < t.h; y++)
            for (int x = 0; x < t.w; x++)
            {
                char c = t[x, y];
                if (RoomTemplate.IsSolid(c) && c != '*') c = '#';
                Set(n.pos.x + x, n.pos.y + y, c);
            }
            // the doors that are used: cut through the border and, under a hole in the floor, through the whole floor
            foreach (var (d, _) in n.doors)
                for (int i = 0; i < RoomDoor.Size; i++)
                {
                    var (x, y, dx, dy) = d.side switch
                    {
                        Side.Left => (0, d.at + i, 1, 0), Side.Right => (t.w - 1, d.at + i, -1, 0),
                        Side.Bottom => (d.at + i, 0, 0, 1), _ => (d.at + i, t.h - 1, 0, -1)
                    };
                    for (int k = 0; k < Deep && RoomTemplate.IsSolid(t[x, y]); k++, x += dx, y += dy) Set(n.pos.x + x, n.pos.y + y, '.');
                }
            // a way down stays open, but a one-cell step on its left edge lets whoever wants to climb back out
            foreach (var (d, to) in n.doors)
                if (d.side == Side.Bottom && n.main && to.main && to.parent == n) { int top = Thick(t, d.at); Set(n.pos.x + d.at, n.pos.y + Mathf.Max(0, top - 1), '-'); }
            // under a hole in the ceiling hang shelves: the steps up into the room above
            foreach (var (d, to) in n.doors)
            {
                if (d.side == Side.Top) foreach (int y in t.Ladder(d.at)) for (int i = 0; i < RoomDoor.Size; i++) if (t[d.at + i, y] == '.') { Set(n.pos.x + d.at + i, n.pos.y + y, '-'); _rungs.Add((n.pos.x + d.at + i, n.pos.y + y)); }
                // a hole that only leads aside is boarded over: walking on does not drop Tim into it, down + jump does
                if (d.side == Side.Bottom && !(n.main && to.main && to.parent == n) && !(to.hidden && to.parent == n))      // a way that comes up from below has boards too: the last step out of the shaft
                {
                    int top = Thick(t, d.at);
                    for (int i = 0; i < RoomDoor.Size; i++) { Set(n.pos.x + d.at + i, n.pos.y + top, '-'); if (top > 0) Set(n.pos.x + d.at + i, n.pos.y + top - 1, '-'); }
                }
            }
            rooms.Add(new Room { node = n, rect = new Rect(n.pos.x, n.pos.y, t.w, t.h), inner = new Rect(n.pos.x + 1, n.pos.y + 1, t.w - 2, t.h - 2) });
        }

        /// <summary>Stone becomes as few rectangles as possible: whole rows first (a floor is one piece from wall to wall), equal rows joined downward.</summary>
        void BuildSolids()
        {
            var a = Arena.I;
            a.Clear();
            a.bounds = new Rect(_origin.x + 1, _origin.y + 1, _w - 2, _h - 2);
            bool NearAir(int i)
            {
                int x = i % _w, y = i / _w;
                for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++)
                { int nx = x + dx, ny = y + dy; if (nx >= 0 && ny >= 0 && nx < _w && ny < _h && !RoomTemplate.IsSolid(_grid[ny * _w + nx])) return true; }
                return false;
            }
            var open = new Dictionary<(int, int), int>();      // run (x0, x1) -> top row it began on
            for (int y = _h - 1; y >= -1; y--)
            {
                var row = new List<(int, int)>();
                if (y >= 0)
                    for (int x = 0; x < _w;)
                    {
                        int i = y * _w + x;
                        if (!RoomTemplate.IsSolid(_grid[i]) || !NearAir(i)) { x++; continue; }
                        int x0 = x;
                        while (x < _w && RoomTemplate.IsSolid(_grid[y * _w + x]) && NearAir(y * _w + x)) x++;
                        row.Add((x0, x));
                    }
                foreach (var k in open.Keys.Where(k => !row.Contains(k)).ToList())
                {
                    int top = open[k]; open.Remove(k);
                    a.Add(new Rect(_origin.x + k.Item1, _origin.y + y + 1, k.Item2 - k.Item1, top - y), false, true, "stone");
                }
                foreach (var r in row) if (!open.ContainsKey(r)) open[r] = y;
            }
            foreach (var r in rooms)
                foreach (var (d, _) in r.node.doors)
                {
                    if (d.side != Side.Bottom) continue;
                    var hole = Through(r.node, d);
                    if (Cell(Mathf.FloorToInt(hole.center.x), Mathf.FloorToInt(hole.yMax) - 1) == '.') { var s = a.Add(new Rect(hole.x, hole.yMax - 0.2f, hole.width, 0.2f), true, false, "home"); s.homeOnly = s.hatch = true; }
                }
            for (int y = 0; y < _h; y++)
            for (int x = 0; x < _w; x++)
            {
                char c = _grid[y * _w + x];
                if (!RoomTemplate.IsShelf(c)) continue;
                int x0 = x;
                while (x < _w && _grid[y * _w + x] == c) x++;
                var rect = new Rect(_origin.x + x0, _origin.y + y + 0.8f, x - x0, 0.2f);
                if (c == '"') { things.Add(new Vine(this, rect)); continue; }
                if (c == '+') { things.Add(new Roast(this, rect)); continue; }
                if (c == '%') { for (int k = x0; k < x; k += 3) things.Add(new RottenBoard(this, null, -1, new Rect(_origin.x + k, rect.y, Mathf.Min(3, x - k), 0.2f))); continue; }
                a.Add(rect, true, false, c == '-' ? "shelf" : "plank").hatch = InFloor(_origin.x + x0, _origin.y + y);
                if (c is '>' or '<') { Arena.I.solids[^1].belt = c == '>' ? 1.6f : -1.6f; things.Add(Biome.Skin == "king" ? new PlateBelt(this, rect, c == '>' ? 1.6f : -1.6f) : new Belt(this, rect, c == '>' ? 1.6f : -1.6f)); }
                else if (!Enumerable.Range(_origin.x + x0, x - x0).All(i => _rungs.Contains((i, _origin.y + y)))) { LevelDecor.Shelf(_root, rect, c == '=', Biome, this); if (c == '_') LevelDecor.Ice(_root, rect); }
            }
        }

        /// <summary>Boards that close a hole in a floor (stone on both sides of them).</summary>
        public readonly List<(SpriteRenderer look, int to)> lanterns = new();
        const int Deep = 9;      // the thickest floor a doorway is cut through
        public const float HotTime = 420f;
        readonly HashSet<(int, int)> _rungs = new();      // boards that are only steps of a ladder: they are drawn as one
        public bool Rung(int x, int y) => _rungs.Contains((x, y));
        List<Rect> _ladders; readonly List<Rect> _shafts = new();
        /// <summary>The top of this ladder is an open hole in a floor: he hops out of it.</summary>
        public override bool OpenTop(Rect ladder) => _shafts.Contains(ladder);
        public override int FloorBeside(Rect ladder, int want)
        {
            bool Free(int s) { int x = Mathf.FloorToInt(s > 0 ? ladder.xMax + 0.5f : ladder.xMin - 0.5f), y = Mathf.RoundToInt(ladder.yMax); return Solid(x, y - 1) && !Solid(x, y) && !Solid(x, y + 1); }
            return Free(want) || !Free(-want) ? want : -want;
        }
        /// <summary>Three boards or more, one over another, each a step from the next: it looks like a ladder, so it is one.</summary>
        public override Rect Ladder(Vector2 feet, bool up = true)
        {
            if (_ladders == null)
            {
                _ladders = new List<Rect>();
                // a hole in the ceiling is one ladder from what stands under it up to the floor of the room above, whatever boards it crosses
                foreach (var r in rooms)
                    foreach (var (d, to) in r.node.doors)
                    {
                        if (d.side != Side.Top) continue;
                        var rows = r.node.template.Ladder(d.at); var back = to.doors.Find(x => x.to == r.node); if (rows.Count == 0 || back.to == null) continue;
                        float x = r.node.pos.x + d.at, low = r.node.pos.y + rows[^1] + 0.95f, top = Through(to, back.door).yMax;
                        var foot = Arena.I.SurfaceBelow(x + 1.5f, low - 0.1f); float y = foot != null ? foot.Top : low;
                        // standing on a board, it goes on down while something is near below: nobody has to look for the way round to its foot
                        for (; foot != null && foot.oneWay && !InStone(foot); y = foot.Top)
                        {
                            foot = Arena.I.SurfaceBelow(x + 1.5f, y - 0.1f);
                            if (foot == null || foot.homeOnly || y - foot.Top > 5.1f || Bites(r.node, d.at, Mathf.RoundToInt(foot.Top) - r.node.pos.y)) break;
                        }
                        _shafts.Add(new Rect(x, y, 3f, top - y));
                        // one piece of ladder from each foothold to the next, so its rungs always meet the boards
                        var steps = Arena.I.solids.Where(s => s.oneWay && !s.homeOnly && s.rect.xMin < x + 1.5f && s.rect.xMax > x + 1.5f && s.Top > y + 0.1f && s.Top < top - 0.1f).Select(s => s.Top).Append(top).OrderBy(v => v).ToList();
                        Rungs(x, 3f, steps.Prepend(y));
                    }
                _ladders.AddRange(_shafts);
                foreach (var g in Arena.I.solids.Where(s => s.oneWay && !s.homeOnly && s.name is "shelf" or "plank" && s.rect.width < 3.6f).GroupBy(s => (Mathf.RoundToInt(s.rect.xMin), Mathf.RoundToInt(s.rect.width))))
                {
                    var run = new List<Solid>();
                    void Close()
                    {
                        if (run.Count >= 3) { var under = Arena.I.SurfaceBelow(run[0].rect.center.x, run[0].rect.yMin - 0.05f); float y = under != null && run[0].Top - under.Top < 2.6f ? under.Top : run[0].Top; var l = new Rect(run[0].rect.x, y, run[0].rect.width, run[^1].Top - y); foreach (float sx in new[] { l.xMin - 0.5f, l.xMax + 0.5f }) { int ty = Mathf.FloorToInt(l.yMax + 0.1f); if (!Solid(Mathf.FloorToInt(sx), ty)) continue; while (Solid(Mathf.FloorToInt(sx), ty) && ty < l.yMax + 4f) ty++; if (ty - l.yMax < 3.2f) { l.yMax = ty; _shafts.Add(l); } }      // against a cliff it goes on to the top
                            _ladders.Add(l); if (!_shafts.Any(h => h != l && h.Overlaps(l))) Rungs(l.x, l.width, run.Select(b => b.Top).Prepend(y).Append(l.yMax)); }
                        run.Clear();
                    }
                    foreach (var s in g.OrderBy(s => s.Top)) { if (run.Count > 0 && s.Top - run[^1].Top > 2.2f) Close(); run.Add(s); }
                    Close();
                }
            }
            Rect best = default;      // where one ladder ends another may begin: up takes the one that goes higher, down the one that goes lower
            foreach (var l in _ladders) if (feet.x > l.xMin - (feet.y > l.yMax - 0.2f ? 1.4f : 0.9f) && feet.x < l.xMax + (feet.y > l.yMax - 0.2f ? 1.4f : 0.9f) && feet.y > l.yMin - 0.15f && feet.y < l.yMax + 0.1f) if (best.width <= 0f || (up ? l.yMax > best.yMax : l.yMin < best.yMin)) best = l;
            return best;
        }

        /// <summary>Where a thrown beast ends at once: spikes, an oven's mouth, a flytrap's.</summary>
        public bool DeadlyFor(Enemy e)
        {
            var b = e.body.Rect;
            foreach (var th in things) if (th is Spikes s && s.area.Overlaps(b) || th is Oven o && Mathf.Abs(o.pos.x + o.Dir * 0.8f - b.center.x) < 0.9f && Mathf.Abs(o.pos.y + 0.6f - b.center.y) < 1.2f || th is Boiler k && Mathf.Abs(k.pos.x - b.center.x) < 0.9f && b.yMin > k.pos.y + 0.8f && b.yMin < k.pos.y + 2.2f) return true;
            foreach (var f in Combat.Enemies) if (f is Flytrap && f != e && !f.dead && f.Hurtbox.Overlaps(b)) return true;
            return false;
        }

        void Rungs(float x, float w, IEnumerable<float> levels)
        {
            float from = float.NaN;
            foreach (float v in levels)
            {
                if (v - from > 0.3f && LevelDecor.Stretch(_root, "ladder", new Rect(x, from, w, v - from), 1) is { } l)
                {
                    if (l.sprite.name == Biome.Skin + "_ladder") { l.drawMode = SpriteDrawMode.Tiled; l.size = new Vector2(l.sprite.bounds.size.x, v - from); }      // drawn rungs repeat, they are not stretched
                    else l.color = new Color(0.84f, 0.76f, 0.74f);
                }
                from = v;
            }
        }

        /// <summary>Spikes, an oven or a cauldron where a ladder would end: then it stops at the board above.</summary>
        static bool Bites(RoomNode n, int at, int y) { for (int i = -1; i <= RoomDoor.Size; i++) for (int k = -2; k <= 0; k++) if (n.template[at + i, Mathf.Clamp(y + k, 0, n.template.h - 1)] is '^' or 'h' or 'o') return true; return false; }
        /// <summary>A board over a hole in a floor or against a wall, not one that stands free in a room.</summary>
        bool InStone(Solid b) { int y = Mathf.FloorToInt(b.Top - 0.5f); return Solid(Mathf.FloorToInt(b.rect.xMin) - 1, y) || Solid(Mathf.CeilToInt(b.rect.xMax), y); }
        bool InFloor(int x, int y) => Solid(x - 1, y) && Solid(x + RoomDoor.Size, y);

        // ------------------------------------------------------------------ what lives in a room
        void Populate(Room r)
        {
            var n = r.node; var t = n.template;
            var rng = new System.Random(Layout.seed ^ (n.id * 7919 + 13));
            var marks = new List<(char c, Vector2 at, int id)>();
            int serial = 0;
            for (int y = 0; y < t.h; y++)
            for (int x = 0; x < t.w; x++)
            {
                char c = t[x, y];
                if (c == '.' || RoomTemplate.IsSolid(c) || RoomTemplate.IsShelf(c) || RoomTemplate.IsWater(c) || c is 'l' or ';') continue;
                int id = n.id * 100 + serial++;
                var at = new Vector2(n.pos.x + x + 0.5f, n.pos.y + y);
                if (char.IsLetter(c) && (char.IsLower(c) && c is not ('p' or 'j' or 'h' or 'a' or 'b' or 'v' or 'c') || c == 'E')) { marks.Add((c, at, id)); continue; }
                if (c == '^') { if (x > 0 && t[x - 1, y] == '^') continue; int x1 = x; while (t[x1, y] == '^') x1++; things.Add(new Spikes(this, r, id, at, x1 - x)); continue; }
                // a jar or a sack whose floor was cut away for a door stands beside the hole
                if (c is 'j' or 'b') { if (Arena.I.SurfaceBelow(at.x, at.y + 0.1f) is not { } fl || fl.Top < at.y - 0.3f) { if (Arena.I.SurfaceBelow(at.x - 3f, at.y + 0.1f) is { } le && le.Top > at.y - 0.3f) at.x -= 3f; else if (Arena.I.SurfaceBelow(at.x + 3f, at.y + 0.1f) is { } ri && ri.Top > at.y - 0.3f) at.x += 3f; else continue; } }
                // a chest or a pot at the foot of a ladder that is really used moves aside
                if (c is 'T' or 'C' or 'K' or 'U' or 'N' or 'V') foreach (var (d, _) in n.doors)
                    if (d.side == Side.Top && Mathf.Abs(x - d.at - 1) < 3)
                        foreach (int dx in new[] { 3, -3, 4, -4, 5, -5 }) { int to = d.at + 1 + dx; if (to > 1 && to < t.w - 2 && t[to, y] == '.' && (RoomTemplate.IsSolid(Cell(n.pos.x + to, n.pos.y + y - 1)) || RoomTemplate.IsShelf(Cell(n.pos.x + to, n.pos.y + y - 1)))) { at.x = n.pos.x + to + 0.5f; break; } }
                var thing = Thing.Make(c, this, r, id, at, rng);
                if (thing != null) things.Add(thing);
            }
            Pools(r, n, t);
            r.reward = new Vector2(r.rect.center.x, r.rect.yMin + 2f);
            r.cleared = Run.done.Contains(ClearedId + n.id);
            if (n.type == RoomType.Arena && r.cleared) things.Add(new Chest(this, r, n.id * 100 + 99, r.reward, Chest.Kind.Arena));   // won before the reload, maybe not opened

            Settle(r, marks, rng); bool arena = n.type == RoomType.Arena;
            if (arena && r.spawns.Count > 0)
            {
                // two, then three or four, then the garnished one with company
                var first = r.spawns.Where(s => s.wave < 2).GroupBy(s => s.id % PackId).Select(g => g.First()).ToList();
                for (int i = 0; i < first.Count && i < 3; i++)
                    r.spawns.Add(new Spawn { id = first[i].id + 4 * PackId, pos = new Vector2(2f * r.rect.center.x - first[i].pos.x, first[i].pos.y), data = first[i].data, wave = i == 0 ? 1 : 2 });
            }
            foreach (var (d, to) in n.doors)
                if (to.hidden && to.parent == n) things.Add(new CrackedWall(this, r, 90000 + to.id, Through(n, d)));
            if (n.type == RoomType.Key) foreach (var (d, to) in n.doors) if (to == n.parent) things.Add(n.template.tags.Contains("tin") ? new CanDoor(this, r, 92000 + n.id, DoorWorld(n, d)) : n.template.tags.Contains("tiles") ? null : new FireWall(this, r, 92000 + n.id, DoorWorld(n, d)));
            things.RemoveAll(x => x == null);
            // a gadget asked of a room that has no crate for it lies at the far end of the fight
            if (n.want == "utensil" && !things.Any(x => x is GadgetStand && x.room == r) && !Run.done.Contains(n.id * 100 + 96) && Far(r, n) is { } top) things.Add(new GadgetStand(this, r, n.id * 100 + 96, top, rng));
            if (Game.Meta?.Guest("frog") != null && Biome.tier > 0 && Biome.boss == "" && n.type is RoomType.Start or RoomType.Campfire or RoomType.Exit && Biome.beasts.Count > 0) Stop(r, n, t);
            if (n.type == RoomType.Timed) foreach (var (d, to) in n.doors) if (to == n.parent) things.Add(new TimedGate(this, r, 91000 + n.id, DoorWorld(n, d)));
            // the far end of a long branch, or an arena aside, has a dumbwaiter back to the mouth of the branch: no walk back, and nothing of the way skipped
            if (!n.main && !Layout.rooms.Any(k => k.parent == n) && (!n.parent.main || n.type == RoomType.Arena))
            {
                var first = n; while (!first.parent.main) first = first.parent;
                var root = first.parent; var mouth = root.doors.Find(d => d.to == first);
                if (mouth.to != null && FreeFloor(r, n, t) is { } at && Beside(root, mouth.door) is { } back) things.Add(new ShortCut(this, r, n.id * 100 + 97, at, back));
            }
        }

        void Stop(Room r, RoomNode n, RoomTemplate t) { if (FreeFloor(r, n, t) is { } at) things.Add(new LiftStop(this, r, n.id * 100 + 98, at)); }

        /// <summary>Where one stands in a room just inside one of its doors.</summary>
        Vector2? Beside(RoomNode n, RoomDoor d)
        {
            var h = DoorWorld(n, d).center; Vector2? best = null; float bd = 99f;
            for (int y = n.pos.y + 1; y < n.pos.y + n.template.h - 1; y++)
            for (int x = n.pos.x + 1; x < n.pos.x + n.template.w - 1; x++)
            {
                if (!(Solid(x, y - 1) || ShelfAt(x, y - 1)) || Cell(x, y) != '.' || Cell(x, y + 1) != '.') continue;
                float dd = (new Vector2(x + 0.5f, y) - h).magnitude; if (dd < 2.5f || dd >= bd) continue;
                bd = dd; best = new Vector2(x + 0.5f, y);
            }
            return best;
        }

        /// <summary>A free stretch of floor, the lowest first, away from doors and from whatever else stands there.</summary>
        Vector2? FreeFloor(Room r, RoomNode n, RoomTemplate t)
        {
            for (int y = 2; y < t.h - 3; y++)
            for (int x = 3; x < t.w - 3; x++)
            {
                bool free = true;
                for (int k = -1; k <= 1 && free; k++)
                {
                    int cx = n.pos.x + x + k, cy = n.pos.y + y;
                    free = (Solid(cx, cy - 1) || ShelfAt(cx, cy - 1)) && Cell(cx, cy) == '.' && Cell(cx, cy + 1) == '.' && t[x + k, y] == '.';
                }
                var at = new Vector2(n.pos.x + x + 0.5f, n.pos.y + y);
                if (!free || things.Exists(o => o.room == r && (o.pos - at).sqrMagnitude < 5f) || n.doors.Any(d => d.door.side is Side.Left or Side.Right && Mathf.Abs(d.door.at - y) < 2 && Mathf.Abs((d.door.side == Side.Left ? 0 : t.w - 1) - x) < 4)) continue;
                return at;
            }
            return null;
        }

        /// <summary>Water cells join into pits: one rectangle per run of equal columns.</summary>
        void Pools(Room r, RoomNode n, RoomTemplate t)
        {
            int serial = 60;
            for (int x = 0; x < t.w;)
            {
                (int y0, int y1, char c) Col(int cx) { int a = -1, b = -1; char k = '.'; for (int y = 0; y < t.h; y++) if (RoomTemplate.IsWater(t[cx, y]) || t[cx, y] == ';') { if (a < 0) a = y; b = y; k = t[cx, y]; } return (a, b, k); }
                var first = Col(x);
                if (first.y0 < 0) { x++; continue; }
                int x0 = x; while (x < t.w && Col(x) == first) x++;
                var pit = new Rect(n.pos.x + x0, n.pos.y + first.y0, x - x0, first.y1 - first.y0 + 1);
                things.Add(first.c == ';' ? new Bog(this, r, n.id * 100 + serial++, pit) : new Water(this, r, n.id * 100 + serial++, pit, first.c == '}' ? 2f : first.c == '{' ? -2f : 0f));
            }
        }

        /// <summary>Ice underfoot: a floor of ice stone, an ice shelf, or the crust a frost slime left.</summary>
        public Rect IcedOver;      // an arena that has turned to ice
        public override bool Slippery(Vector2 feet)
        {
            if (IcedOver.Contains(feet)) return true;
            if (Cell(Mathf.FloorToInt(feet.x), Mathf.FloorToInt(feet.y - 0.3f)) is '*' or '_') return true;
            foreach (var p in Patch.Active) if (p.kind == Patch.Kind.Ice && Mathf.Abs(p.pos.x - feet.x) < p.width * 0.5f && Mathf.Abs(p.pos.y - feet.y) < 0.3f) return true;
            return false;
        }

        /// <summary>The whole plug of a hidden door: for a hole in the floor it reaches up to the surface.</summary>
        /// <summary>How much stone lies over a doorway in the floor, where it is thinnest: steps beside it may be higher.</summary>
        static int Thick(RoomTemplate t, int at)
        {
            int least = Deep - 1;
            for (int i = 0; i < RoomDoor.Size; i++) { int top = 0; while (top < least && RoomTemplate.IsSolid(t[at + i, top + 1])) top++; least = Mathf.Min(least, top); }
            return least;
        }

        static Rect Through(RoomNode n, RoomDoor d)
        {
            var r = DoorWorld(n, d);
            if (d.side == Side.Bottom) { int top = Thick(n.template, d.at); r.yMax += top; }
            return r;
        }

        /// <summary>The hole of a door in the world, both border walls included when it lies to the side of this room.</summary>
        public static Rect DoorWorld(RoomNode n, RoomDoor d) => d.side switch
        {
            Side.Left => new Rect(n.pos.x - 1, n.pos.y + d.at, 2, 3),
            Side.Right => new Rect(n.pos.x + n.template.w - 1, n.pos.y + d.at, 2, 3),
            Side.Bottom => new Rect(n.pos.x + d.at, n.pos.y - 1, 3, 2),
            _ => new Rect(n.pos.x + d.at, n.pos.y + n.template.h - 1, 3, 2),
        };

        // ------------------------------------------------------------------ entering
        /// <summary>Where Tim stands when he starts in this room: his mark, or just inside the door he came through.</summary>
        public Vector2 Entry(RoomNode n)
        {
            var t = n.template;
            for (int y = 0; y < t.h; y++) for (int x = 0; x < t.w; x++) if (t[x, y] == '@') return new Vector2(n.pos.x + x + 0.5f, n.pos.y + y);
            foreach (var (d, to) in n.doors)
            {
                if (to != n.parent) continue;
                if (d.side is Side.Left or Side.Right) return new Vector2(n.pos.x + (d.side == Side.Left ? 1.6f : t.w - 1.6f), n.pos.y + d.at);
                if (d.side == Side.Top) return new Vector2(n.pos.x + d.at + 1.5f, n.pos.y + t.h - 3f);
                foreach (int x in new[] { d.at - 2, d.at + 4 }) if (x > 0 && x < t.w - 1) { int y = 1; while (y < t.h && RoomTemplate.IsSolid(t[x, y])) y++; return new Vector2(n.pos.x + x + 0.5f, n.pos.y + y); }
            }
            return new Vector2(n.pos.x + t.w * 0.5f, n.pos.y + 3f);
        }

        public void Begin()
        {
            // through the white door one lands by the fire in the middle
            if (Run.shortcut) { Run.shortcut = false; var fire = Layout.rooms.Where(r => r.main && r.type == RoomType.Campfire).OrderBy(r => r.depth).FirstOrDefault(); if (fire != null) Run.room = fire.id; }
            var n = Layout.rooms[Mathf.Clamp(Run.room, 0, Layout.rooms.Count - 1)];
            // back where he stood, unless a locked fight is going on there
            var stood = new Vector2(Run.x, Run.y);
            bool back = stood != Vector2.zero && rooms[n.id].inner.Contains(stood + new Vector2(0f, 0.2f)) && (n.type is not (RoomType.Arena or RoomType.Boss) || Run.done.Contains(ClearedId + n.id));
            Tim.Init(back ? stood : Entry(n));
            if (back) { Tim.SetInvulnUntil(GameTime.Now + 1f); Combat.QuietUntil = GameTime.Now + 1.5f; }
            Tim.hp = Run.hp; Tim.snacks = Run.snacks;
            _safe = Tim.body.pos;
            Enter(rooms[n.id], false);
            LevelCamera.I.Cut();
        }

        void Enter(Room r, bool save = true)
        {
            if (Current != null && Current != r && Current.hurtMark >= 0 && !Current.cleared) Current.hurtMark = -2;   // left a fight: no longer a clean room
            if (Current != null && Current != r && !r.cleared && r.node.type != RoomType.Boss) Combat.QuietUntil = GameTime.Now + (Mathf.Abs(Tim.body.vel.y) > 1f || Tim.Climbing ? 1.7f : Run.seen.Contains(r.node.id) ? 0.9f : 1.4f);
            if (Current != r) { _before = Current; _since = 0f; }
            Current = r;
            if (r.hurtMark == -1) r.hurtMark = Tim.HurtCount;
            Run.room = r.node.id; foreach (var (l, to) in lanterns) if (l) l.color = Run.seen.Contains(to) || to == r.node.id ? new Color(0.36f, 0.33f, 0.4f) : Color.white;      // the way already walked is dark
            if (!Run.seen.Contains(r.node.id)) { Run.seen.Add(r.node.id); Telemetry.Log("room", r.node.type.ToString(), r.node.template.name); }
            var f = r.rect; float pad = 1.5f, low = Biome.id == "tavern" ? -1.1f : pad;      // the tavern's cellar stones need not fill the screen
            LevelCamera.I.frame = new Rect(f.x - pad, f.y - low, f.width + pad * 2f, f.height + pad + low); LevelCamera.I.Glide();
            foreach (var other in rooms) if (!other.awake && Close(other)) Wake(other);
            if (r.node.type == RoomType.Boss)
            {
                // the whole arena is in the frame, whatever happens in it
                LevelCamera.I.still = true; LevelCamera.I.wantSize = Mathf.Max(LevelCamera.Size, Mathf.Max(f.height * 0.5f, f.width * 0.5f / Mathf.Max(1.2f, Camera.main.aspect)));
                LevelCamera.I.frame = f;
            }
            if (save) SaveRun();
        }

        /// <summary>How far past the side of this room the camera may look through an open doorway: the whole half screen when Tim is
        /// in it, nothing 14 units away. The rooms on both sides of a door let go alike, so crossing it moves the frame by nothing.</summary>
        public float Peek(int dir, float half)
        {
            if (Current == null || !Tim) return 0f;
            float best = 0f;
            foreach (var (d, to) in Current.node.doors)
            {
                if (d.side != (dir > 0 ? Side.Right : Side.Left) || to.hidden && !Run.seen.Contains(to.id)) continue;
                var w = DoorWorld(Current.node, d);
                if (Tim.body.pos.y > w.yMin - 2.5f && Tim.body.pos.y < w.yMax + 0.5f) best = Mathf.Max(best, half * Mathf.Clamp01(1f - Mathf.Abs(w.center.x - Tim.body.pos.x) / 14f));
            }
            return best;
        }

        /// <summary>The same for a hole in the ceiling or the floor Tim is near: the frame looks up the shaft or down it.</summary>
        public float PeekY(int dir, float half)
        {
            if (Current == null || !Tim) return 0f;
            float best = 0f;
            foreach (var (d, to) in Current.node.doors)
            {
                if (d.side != (dir > 0 ? Side.Top : Side.Bottom) || to.hidden && !Run.seen.Contains(to.id)) continue;
                var w = DoorWorld(Current.node, d);
                if (Tim.body.pos.x > w.xMin - 2f && Tim.body.pos.x < w.xMax + 2f) best = Mathf.Max(best, half * Mathf.Clamp01(1f - Mathf.Abs(w.center.y - Tim.body.pos.y) / 9f));
            }
            return best;
        }

        bool Close(Room r) => r == Current || r.node.parent == Current.node || Current.node.parent == r.node;

        public void SaveRun()
        {
            if (Tim.state == Player.State.Dead || Run != Game.Run) return;   // the tavern is not part of a run
            Run.hp = Tim.hp; Run.snacks = Tim.snacks; Run.x = _safe.x; Run.y = _safe.y;
            SaveSystem.Save(Run);
        }

        // ------------------------------------------------------------------ beasts
        void Wake(Room r)
        {
            r.awake = true;
            if (r.cleared) return;      // cleared before a reload: a pack's straggler that fled is not brought back
            if (r.node.type == RoomType.Arena && !Tour.Active) return;
            var list = r.spawns.Where(s => !Run.done.Contains(s.id) && s.wave == 0).ToList();
            r.ambush = r.node.type != RoomType.Arena && r.spawns.Any(s => s.wave == 1 && !Run.done.Contains(s.id));
            int elites = 0;      // the garnished stand in the level itself (Settle); an order or a star brings more
            if (Run.vip == "elites" && list.Count > 0 && Run.vipLeft > 0) elites = Mathf.Max(elites, 1);
            if (Stars.On("garnish") && list.Count > 1) elites++;
            foreach (var s in list)
            {
                bool elite = s.elite || elites > 0 && r.node.type == RoomType.Combat;
                if (elite && !s.elite) elites--;
                Put(r, s, elite);
            }
            if (r.spawns.Count == 0 || list.Count == 0 && !r.ambush) Clear(r, false);
        }

        /// <summary>An order for garnished beasts: every fight still ahead has one, the rooms that are already awake too.</summary>
        public void Garnish()
        {
            foreach (var r in rooms)
            {
                if (!r.awake || r.cleared || r == Current || r.node.type != RoomType.Combat || r.alive.Count == 0 || r.alive.Any(e => e.elite)) continue;
                var e = r.alive[0]; var s = r.spawns.Find(x => x.id == e.spawnId);
                r.alive.Remove(e); e.ForceRemove();
                if (s != null) Put(r, s, true);
            }
        }

        Enemy Put(Room r, Spawn s, bool elite)
        {
            var e = EnemyPool.I.Take(s.data);
            if (!e) return null;
            e.zone = r.inner; e.beyond = 2.5f; e.spawnId = s.id; e.patience = r.node.want == "toad" ? 1.8f : 1f; e.elite = elite; e.facing = s.pos.x > r.rect.center.x ? -1 : 1;
            var at = s.pos;
            if (!s.data.flies) { var under = Arena.I.SurfaceBelow(at.x, at.y + 0.2f); if (under != null && under.Top > at.y - 1.5f) at.y = under.Top; }      // over a hole it stays on the floor of its own room
            e.Init(at);
            r.alive.Add(e);
            return e;
        }

        public override void OnEnemyKilled(Enemy e)
        {
            Run.kills++; if (e.elite) Run.elites++;
            Game.I?.OnKill(e);
            if (e.spawnId >= 0) Run.done.Add(e.spawnId);
            if (Run.curse > 0 && --Run.curse == 0) { Sfx.I?.Play("snack_done", 0.8f, 0.9f); Fx.I?.Spawn("vfx_pop-cloud", Tim.Center, 0, 0.8f, 1, Fx.CloudOrder); }
            Coins.Drop(e.Center, e.IsBoss ? 30 : e.elite ? 5 : 1);
            if (e.IsBoss) Loot.BossReward(this, e);
            if (e.elite) Loot.EliteBonus(this, e);
            Vip.Killed(this, e);
            var r = rooms.Find(x => x.alive.Contains(e));
            if (r == null) return;
            r.alive.Remove(e);
            foreach (var o in r.alive) o.Alert();          // the pop wakes the rest of the room
            if (e.data.pack > 1)
            {
                // the last of a pack leaves the portion; the others stand up in fright and give whoever is quick an opening
                if (!r.alive.Any(o => o.data == e.data && o.spawnId % PackId == e.spawnId % PackId)) Provision.Spawn(e.Center + new Vector2(0f, 0.2f));
                foreach (var o in r.alive) if (o is Mouse m && (o.body.pos - e.body.pos).sqrMagnitude < 16f) m.Scare(0.7f, false);
            }
            if (r.alive.Count > 0 || r.ambush || _ambush.Exists(a => a.r == r)) return;
            if (r.node.type == RoomType.Arena) { _waveT = 0.9f; return; }
            TimeManager.I?.SlowMo(FeelSettings.I.lastEnemySlowScale, FeelSettings.I.lastEnemySlowTime);
            Sfx.I?.Play("wave_clear", 0.8f);
            Clear(r, true);
        }

        void Clear(Room r, bool fought)
        {
            if (r.cleared) return;
            r.cleared = true;
            Run.done.Add(ClearedId + r.node.id);
            if (!fought) return;
            bool clean = r.hurtMark == Tim.HurtCount;
            CleanStreak = clean ? CleanStreak + 1 : 0;
            if (clean) { Run.cleanRooms++; Vip.CleanRoom(this); }
            Telemetry.Log("cleared", r.node.template.name, clean ? "clean" : "");
            SaveRun();
        }

        // ------------------------------------------------------------------ the locked arena
        float _waveT;
        readonly List<(Spawn s, float t)> _arriving = new();

        /// <summary>An ambush: the hidden ones come up out of the floor (dust, a rustle, 0.6 s) once Tim is in the middle of their room, never under his feet.</summary>
        void TickAmbush()
        {
            var r = Current;
            if (r == null || !r.ambush || Tour.Active || Tim.state == Player.State.Dead) return;
            float mid = r.inner.center.x;
            if (Mathf.Abs(Tim.body.pos.x - mid) > r.inner.width * 0.2f && !r.spawns.Any(s => s.wave == 1 && !Run.done.Contains(s.id) && Mathf.Abs(s.pos.x - Tim.body.pos.x) < 5f)) return;
            r.ambush = false;
            foreach (var s in r.spawns.Where(s => s.wave == 1 && !Run.done.Contains(s.id)))
            {
                var at = s;
                if (Mathf.Abs(s.pos.x - Tim.body.pos.x) < 3f && Mathf.Abs(s.pos.y - Tim.body.pos.y) < 2f) at = new Spawn { id = s.id, data = s.data, elite = s.elite, wave = s.wave, pos = s.pos + new Vector2(s.pos.x >= Tim.body.pos.x ? 3f : -3f, 0f) };
                _ambush.Add((r, at, 0f));
            }
            Sfx.I?.Play("wave_start", 0.5f, 1.15f);
        }
        readonly List<(Room r, Spawn s, float t)> _ambush = new();
        void TickRising(float dt)
        {
            for (int i = _ambush.Count - 1; i >= 0; i--)
            {
                var (r, s, t) = _ambush[i]; t += dt; _ambush[i] = (r, s, t);
                if ((int)(t / 0.15f) != (int)((t - dt) / 0.15f)) Fx.I?.Spawn("vfx_dust", s.pos + new Vector2((int)(t / 0.15f) % 2 == 0 ? 0.3f : -0.3f, 0f), 0, 1.1f, 1, 18);
                if (t < 0.6f) continue;
                _ambush.RemoveAt(i);
                // an order for garnish reaches an ambush too: the last to rise is dressed, if none of the room is yet
                bool vip = Run.vip == "elites" && Run.vipLeft > 0 && r.node.type == RoomType.Combat && !_ambush.Any(a => a.r == r) && !r.alive.Any(x => x.elite);
                var e = Put(r, s, s.elite || vip);
                if (e) { e.fx.Squash(1.4f, 0.6f); Sfx.I?.Play("spawn", 0.5f, x: s.pos.x); e.Alert(); }
            }
        }

        void TickArena(float dt)
        {
            var r = Current;
            if (r == null || r.node.type != RoomType.Arena || r.cleared || Tour.Active) return;
            if (!r.locked)
            {
                if (Tim.body.pos.x > r.inner.xMin + 3f && Tim.body.pos.x < r.inner.xMax - 3f && Tim.Grounded && Tim.body.pos.y < r.inner.yMax - 4f && !NearDoor(r)) Lock(r);
                return;
            }
            for (int i = _arriving.Count - 1; i >= 0; i--)
            {
                var (s, t) = _arriving[i];
                t += dt; _arriving[i] = (s, t);
                if ((int)(t / 0.15f) != (int)((t - dt) / 0.15f)) Fx.I?.Spawn("vfx_dust", s.pos + new Vector2((int)(t / 0.15f) % 2 == 0 ? 0.3f : -0.3f, 0f), 0, s.elite ? 1.7f : 1.1f, 1, 18);
                if (t < 0.6f) continue;
                _arriving.RemoveAt(i);
                var e = Put(r, s, s.elite);
                if (e) { e.fx.Squash(1.4f, 0.6f); Sfx.I?.Play("spawn", 0.5f, x: s.pos.x); _alertT = 0.6f; }
            }
            if (_alertT > 0f && (_alertT -= dt) <= 0f) foreach (var e in r.alive) e.Alert();
            if (r.alive.Count > 0 || _arriving.Count > 0) return;
            if ((_waveT -= dt) > 0f) return;
            int last = r.spawns.Count > 0 ? r.spawns.Max(s => s.wave) : -1;
            List<Spawn> next;
            do { r.wave++; next = r.spawns.Where(s => s.wave == r.wave && !Run.done.Contains(s.id)).ToList(); } while (next.Count == 0 && r.wave <= last);   // waves beaten before a reload stay beaten
            if (next.Count == 0)
            {
                Unlock(r);
                TimeManager.I?.SlowMo(FeelSettings.I.lastEnemySlowScale, FeelSettings.I.lastEnemySlowTime);
                Sfx.I?.Play("wave_clear", 0.9f);
                r.hurtMark = r.hurtMark == Tim.HurtCount ? r.hurtMark : -2;
                Clear(r, true);
                things.Add(new Chest(this, r, r.node.id * 100 + 99, r.reward, Chest.Kind.Arena) { fresh = true });
                return;
            }
            foreach (var s in next)
            {
                var at = s;
                if (Mathf.Abs(s.pos.x - Tim.body.pos.x) < 3f && Mathf.Abs(s.pos.y - Tim.body.pos.y) < 2f)      // never on top of Tim
                    at = new Spawn { id = s.id, data = s.data, elite = s.elite, wave = s.wave, pos = new Vector2(Tim.body.pos.x > r.rect.center.x ? r.inner.xMin + 5f : r.inner.xMax - 5f, s.pos.y) };
                _arriving.Add((at, 0f));
                if (s.elite) Sfx.I?.Play("elite_in", 0.9f, 1f, 0f, x: s.pos.x);
            }
            Sfx.I?.Play("wave_start", 0.6f);
        }
        float _alertT;

        bool NearDoor(Room r)
        {
            foreach (var (d, _) in r.node.doors) { var h = DoorWorld(r.node, d); if (new Rect(h.x - 1f, h.y - 2.2f, h.width + 2f, h.height + 4.4f).Overlaps(Tim.body.Rect)) return true; }
            return false;
        }

        void Lock(Room r)
        {
            r.locked = true; r.wave = -1; _waveT = 0.5f;
            foreach (var (d, _) in r.node.doors)
            {
                var hole = DoorWorld(r.node, d);
                r.gates.Add(Arena.I.Add(hole, false, false, "gate"));
                r.gateLooks.Add(LevelDecor.Gate(_root, hole, d.side, Biome));
            }
            LevelCamera.I.still = true;
            LevelCamera.I.frame = new Rect(r.rect.x + 0.3f, r.rect.y + 0.2f, r.rect.width - 0.6f, r.rect.height + 0.4f);
            Sfx.I?.Play("gate_close", 0.9f); Fx.I?.Shake(0.2f, Vector2.down);
            Telemetry.Log("arena", "locked");
        }

        void Unlock(Room r)
        {
            r.locked = false;
            foreach (var g in r.gates) Arena.I.Remove(g);
            foreach (var g in r.gateLooks) Destroy(g);
            r.gates.Clear(); r.gateLooks.Clear();
            LevelCamera.I.still = false;
            Enter(r, false);
            Sfx.I?.Play("gate_close", 0.6f, 1.25f);
        }

        // ------------------------------------------------------------------ the frame
        public override void Tick(float dt)
        {
            if (dt > 0f && Tim.state != Player.State.Dead)
            {
                Run.time += dt; Run.biomeTime += dt;
                // "while it is hot": after seven minutes the soup goes cold by two a time, never to the last drop
                if (Stars.On("while_hot") && Biome.tier > 0 && Run.biomeTime > HotTime && (int)(Run.biomeTime / 10f) != (int)((Run.biomeTime - dt) / 10f)) { Tim.hp = Mathf.Max(1f, Tim.hp - 2f); Fx.I?.Spawn("vfx_steam", Tim.Center, 0f, 0.8f, 1, Fx.CloudOrder); Sfx.I?.Play("freeze", 0.35f, 1.4f); }
            }
            var c = Tim.Center;
            if (Current == null || !Current.rect.Contains(c))
            {
                // the frame changes when Tim stands in the next room or is well inside it: a jump under an opening does not flick the camera to and fro
                var r = rooms.Find(x => x.rect.Contains(c));
                var q = r?.rect ?? default; float deep = Mathf.Min(Mathf.Min(c.x - q.xMin, q.xMax - c.x), Mathf.Min(c.y - q.yMin, q.yMax - c.y));
                _since += dt;
                // back over the threshold he has just crossed: only when he really goes there
                bool back = r != null && r == _before && _since < 2.5f;
                if (r != null && r != Current && (Current == null || (back ? deep > 2.6f || Tim.Grounded && deep > 1.2f : Tim.Grounded || deep > 1.8f))) Enter(r);
            }
            foreach (var e in Combat.Ticking) e.asleep = !e.dead && !e.IsBoss && (Mathf.Abs(e.body.pos.x - c.x) > 26f || Mathf.Abs(e.body.pos.y - c.y) > 16f);
            RoomDirector.SpreadEnemies(dt);
            TickArena(dt); TickAmbush(); TickRising(dt);
            // the last firm ground, for whoever lands on spikes
            if (Tim.Grounded && Tim.state is Player.State.Move or Player.State.Attack)
            {
                _safeT += dt;
                if (_safeT > 0.15f && Tim.body.ground != null && Tim.body.pos.x > Tim.body.ground.rect.xMin + 1f && Tim.body.pos.x < Tim.body.ground.rect.xMax - 1f && Tim.body.ground.belt == 0f && Tim.body.ground.name is not ("spit" or "tray") && !NearSpikes(Tim.body.pos)) _safe = Tim.body.pos;      // not on what turns or moves: it would throw him off again
            }
            else _safeT = 0f;
            base.Tick(dt);
            if (Tim.state != Player.State.Dead) Run.hp = Tim.hp;
            Run.snacks = Tim.snacks;
        }

        bool NearSpikes(Vector2 p) { foreach (var t in things) if (t is Spikes s && p.x > s.area.xMin - 0.6f && p.x < s.area.xMax + 0.6f && Mathf.Abs(p.y - s.area.yMin) < 1.5f) return true; return false; }

        public void BackToSafety()
        {
            Fx.I?.Spawn("vfx_pop-cloud", Tim.Center, 0, 0.7f, 1, Fx.CloudOrder);
            Tim.Relocate(_safe); Tim.Steady(0.4f);
            Fx.I?.Spawn("vfx_dust", _safe, 0, 1f, 1, 18);
        }

        public override void MarkLimits(float x0, float x1, out float lo, out float hi)
        {
            var c = Current != null ? Current.rect : new Rect(-1e5f, 0f, 2e5f, 0f);   // marks stop at the walls of the room
            lo = c.xMin; hi = c.xMax;
        }

        public void MarkUsed(int id) { if (!Run.done.Contains(id)) Run.done.Add(id); }

        protected override void OnDestroy() { base.OnDestroy(); if (I == this) I = null; }
    }
}
