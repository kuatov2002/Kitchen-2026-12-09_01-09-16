using System;
using System.Collections.Generic;
using System.Linq;
using Edgar.Geometry;
using Edgar.GraphBasedGenerator.Common;
using Edgar.GraphBasedGenerator.Common.Doors;
using Edgar.GraphBasedGenerator.Grid2D;
using UnityEngine;

namespace Kitchen
{
    /// <summary>A room of the concept graph, then of the finished layout.</summary>
    public class RoomNode
    {
        public int id;
        public RoomType type;
        public string want;                // a tag the template must have ("toad", "utensil"…), or null
        public char rise;                  // '^' the way on leaves through the ceiling, 'v' through the floor
        public RoomNode parent;            // the room it hangs on; the main path is a chain of parents
        public bool main;                  // on the way to the exit
        public bool hidden;                // its door is a cracked wall
        public int depth;                  // how many main rooms lie before it
        public RoomTemplate template;
        public Vector2Int pos;             // bottom-left cell in the level
        public readonly List<(RoomDoor door, RoomNode to)> doors = new();
        public RectInt Rect => new(pos.x, pos.y, template.w, template.h);
    }

    public class LevelLayout
    {
        public string biome;
        public int seed;
        public List<RoomNode> rooms;
        public RectInt bounds;
        public RoomNode Start => rooms[0];
    }

    /// <summary>Turns a biome's concept graph into a layout of hand-made rooms. The graph is ours; Edgar finds
    /// positions so that doors meet and rooms never overlap. The main path enters rooms on the left (or through the
    /// floor and ceiling) and leaves on the right, so the way on is always the same way. Same seed, same level.</summary>
    public static class LevelGenerator
    {
        /// <summary>The graph as text: rooms of the main path in order; after a colon the branches of that room.
        /// "combat/utensil" wants a tag, "?cursed" appears in half of the levels, "{a|b}" is one of the two, "*secret" hides behind a cracked wall, "combat>treasure" is a branch of two rooms,
        /// "climb^" goes on up through its ceiling, "combatv" down through its floor.</summary>
        public static List<RoomNode> Graph(string pattern, System.Random rng, bool simple = false)
        {
            var list = new List<RoomNode>();
            RoomNode prev = null;
            RoomNode Add(string word, RoomNode parent, bool main)
            {
                bool hidden = word[0] == '*';
                word = word.TrimStart('*', '?');
                string want = null;
                int slash = word.IndexOf('/');
                if (slash >= 0) { want = word.Substring(slash + 1); word = word.Substring(0, slash); }
                char rise = word[^1] is '^' or 'v' ? word[^1] : ' '; word = word.TrimEnd('^', 'v');
                var n = new RoomNode { rise = rise, id = list.Count, type = (RoomType)Enum.Parse(typeof(RoomType), word, true), want = want, parent = parent, main = main, hidden = hidden, depth = parent == null ? 0 : parent.depth + (main ? 1 : 0) };
                list.Add(n);
                return n;
            }
            // "{timed|cursed|treasure}" is one of them, a different one from seed to seed
            if (pattern.StartsWith("plan ")) pattern = Plan(pattern, rng, simple);
            pattern = System.Text.RegularExpressions.Regex.Replace(pattern, @"\{([^}]*)\}", m => { var o = m.Groups[1].Value.Split('|'); return o[rng.Next(o.Length)]; });
            foreach (var token in pattern.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = token.Split(':');
                prev = Add(parts[0], prev, true);
                for (int i = 1; i < parts.Length; i++)
                    if (!parts[i].Contains('?') || rng.Next(2) == 0) { var at = prev; foreach (var word in parts[i].Split('>')) at = Add(word, at, false); }
            }
            return list;
        }

        public static int Attempts;      // layouts tried since the last reset (the tests and tuning read it)

        /// <summary>The graphs of a biome stand in its room file, before the first room: "graph start combat…", "first start…" for the teaching run.</summary>
        public static (string first, string[] graphs) Graphs(string text)
        {
            var lines = text.Split('\n').Select(l => l.Trim()).TakeWhile(l => !l.StartsWith("==")).ToList();
            return (lines.FirstOrDefault(l => l.StartsWith("first "))?.Substring(6) ?? "", lines.Where(l => l.StartsWith("graph ") || l.StartsWith("plan ")).Select(l => l.StartsWith("plan ") ? l : l.Substring(6)).ToArray());
        }

        /// <summary>A concept graph made up for one seed from the biome's plan: "plan intro/toad intro/climb fork key". The skeleton is always
        /// the biome's (a start, 10-12 rooms on the way, one or two campfires, an arena on the way or aside, two or three climbs, a gadget, three
        /// or four branches: a hidden room, a reward at the end of one to three rooms, a hot door well into the biome, now and then a cursed chest),
        /// but where each beat falls, which climbs go up or down and where the branches hang differ every time.</summary>
        public static string Plan(string plan, System.Random rng, bool simple = false)
        {
            var words = plan.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Skip(1).ToList();
            var intros = words.Where(w => w.StartsWith("intro/")).ToList();
            int n = 10 + rng.Next(3) + (words.Contains("long") ? 2 : 0);      // rooms on the way, the start and the way out included; a biome of small rooms (the mine) has more of them
            var slot = new string[n]; var aside = new List<string>[n];
            for (int i = 0; i < n; i++) aside[i] = new List<string>();
            bool board = rng.Next(5) < 3;
            slot[n - 1] = words.Contains("fork") ? "exit/fork" : "exit";
            bool Free(int i) => i > 0 && i < n - 1 && slot[i] == null;
            int Pick(int lo, int hi, Func<int, bool> ok) { var c = Enumerable.Range(lo, Math.Max(0, hi - lo + 1)).Where(ok).ToList(); return c.Count == 0 ? -1 : c[rng.Next(c.Count)]; }
            // campfires: one early, one late, never side by side with the arena; one of them keeps the shop, or the shop stands aside
            bool two = rng.Next(7) > 0, shopAside = rng.Next(10) < 3, arenaAside = rng.Next(10) < 3;
            if (arenaAside && shopAside) shopAside = false;
            if (arenaAside || shopAside) board = true;      // no more than four branches: the order hangs on the start then
            int c1 = two ? Pick(3, 5, Free) : Pick(n / 2 - 1, n / 2 + 1, Free); slot[c1] = "campfire";      // a single campfire stands in the middle
            int c2 = two ? Pick(Math.Max(c1 + 3, n - 4), n - 2, Free) : -1; if (c2 > 0) slot[c2] = "campfire";
            if (!shopAside) { int s = c2 > 0 && rng.Next(2) == 0 ? c2 : c1; slot[s] += "/shop"; }
            if (c2 > 0 && rng.Next(3) == 0) slot[slot[c2] == "campfire" ? c2 : c1] += "/lift";
            slot[0] = board ? "start/board" : "start";
            if (intros.Count > 0 && rng.Next(10) < 4 && Free(1)) slot[1] = intros[rng.Next(intros.Count)];
            if (!arenaAside) { int a = Pick(4, n - 3, i => Free(i) && slot[i - 1]?.StartsWith("campfire") != true && slot[i + 1]?.StartsWith("campfire") != true); if (a > 0) slot[a] = "arena"; else arenaAside = true; }
            // climbs, some of them going up through a ceiling or down through a floor: only into a fight or another climb
            int climbs = 2 + rng.Next(2);
            for (int k = 0; k < climbs; k++) { int c = Pick(1, n - 3, Free); if (c > 0) slot[c] = "climb"; }
            for (int i = 1; i < n - 1; i++) slot[i] ??= "combat";
            for (int i = 1; i < n - 2 && !simple; i++)
                if (slot[i] is "climb" or "combat" && slot[i + 1] is "climb" or "combat" && (i < 2 || !slot[i - 1].EndsWith("^") && !slot[i - 1].EndsWith("v")))
                {
                    // a biome that goes down (the mine) or up (the garden) says so in its plan
                    int r = rng.Next(10); if (words.Contains("flat") ? r > 0 || slot[i] != "climb" : !(slot[i] == "climb" ? r < 6 : r < 3)) continue;      // the King's halls stay level, all but now and then
                    slot[i] += words.Contains("down") ? "v" : words.Contains("up") ? "^" : r % 2 == 0 ? "^" : "v";      // a biome with a way (down, up) never turns back on it
                }
            int u = Pick(2, n - 3, i => slot[i] == "combat"); if (u > 0) slot[u] += "/utensil";
            // the branches hang off fights and climbs, never off a room that goes up or down
            bool Rises(int i) => slot[i].Contains('^') || slot[i].Contains('v');
            // nor off the room right after one: it is entered through its floor or ceiling, and few rooms have a side door to spare then
            bool Host(int i) => i > 0 && i < n - 1 && (slot[i].StartsWith("combat") || slot[i].StartsWith("climb") || slot[i] == "arena") && !Rises(i) && !Rises(i - 1) && aside[i].Count == 0;
            void Hang(string what, int lo, int hi, bool fight = true) { int h = Pick(Math.Max(1, lo), Math.Min(n - 2, hi), i => Host(i) && (fight || slot[i] != "arena")); if (h < 0) h = Pick(1, n - 2, i => Host(i) && (fight || slot[i] != "arena")); if (h > 0) aside[h].Add(what); }
            // what must hang first; then, while there are fewer than four branches, what may. The early half gets the hidden room and the order,
            // the late half the long branch and the curse: the way never runs dry of choices
            int half = n / 2;
            Hang("*secret", 1, half);
            Hang(new[] { "treasure", "combat>treasure", "climb>treasure", "combat>combat>treasure" }[rng.Next(4)], half, n - 2);
            if (arenaAside) { int h = Pick(Math.Max(1, half - 1), n - 2, i => Host(i) && !slot[i - 1].StartsWith("campfire") && !slot[i + 1].StartsWith("campfire")); if (h > 0) aside[h].Add("arena"); else Hang("arena", half - 1, n - 2); }      // not beside a fire either
            if (shopAside) Hang("shop", 3, n - 2);
            if (!board) { int h = Pick(1, 4, i => Host(i)); if (h > 0) aside[h].Add("event"); else slot[0] = "start/board"; }      // the order is given early or not as a branch at all
            int Count() => aside.Sum(a => a.Count);
            // every level has its arena: if neither the way nor a branch got one, a fight past the fourth room becomes it
            if (!slot.Any(x => x != null && x.StartsWith("arena")) && !aside.Any(l => l.Any(x => x.Contains("arena"))))
            { int a = Pick(4, n - 3, i => slot[i] == "combat" && aside[i].Count == 0); if (a < 0) a = Pick(4, n - 2, i => slot[i].StartsWith("combat") || slot[i].StartsWith("climb")); if (a > 0) slot[a] = "arena"; }
            if (simple) return string.Join(" ", Enumerable.Range(0, n).Select(i => slot[i] + string.Concat(aside[i].Select(a => ":" + a))));
            if (Count() < 4 && rng.Next(10) < 7) Hang("timed", 4, n - 3, false);      // never behind a locked arena: the hot door is a race
            if (Count() < 4 && words.Contains("key") && rng.Next(10) < 5) Hang("key", 3, n - 2);
            if (Count() < 4 && rng.Next(10) < 4) Hang("cursed", half, n - 3);      // a curse with no fights left to lift it is no choice
            return string.Join(" ", Enumerable.Range(0, n).Select(i => slot[i] + string.Concat(aside[i].Select(a => ":" + a))));
        }

        // the way on and the ways aside never swap doors: a room says which is which
        class Socket : IDoorSocket { public bool IsCompatibleWith(IDoorSocket o) => ReferenceEquals(this, o); }
        static readonly Socket On = new(), Aside = new(), Hidden = new();
        static bool CanEnter(RoomDoor d, RoomNode n, RoomTemplate t) => n.main ? d.side != Side.Right && (d.role == Role.In || d.role == Role.Any && !t.doors.Any(o => o.role == Role.In)) : !n.hidden || d.side != Side.Bottom;      // a hidden room is never under a ladder in plain sight
        static bool CanGoOn(RoomDoor d, RoomTemplate t, RoomNode n) => d.side != Side.Left && (d.role == Role.Out || d.role == Role.Any && !t.doors.Any(o => o.role == Role.Out)) && (n.rise == '^' ? d.side == Side.Top : n.rise != 'v' || d.side == Side.Bottom);
        static bool CanTurn(RoomDoor d, RoomNode n, RoomTemplate t) => !n.main || d.role == Role.Any && d.side != Side.Left;

        public static LevelLayout Generate(string biome, IReadOnlyList<RoomTemplate> templates, string[] patterns, int seed)
        {
            _down = patterns.Any(p => p.Contains(" down")); _up = patterns.Any(p => p.Contains(" up"));
            // a graph that Edgar cannot lay out with these rooms gets other rooms, then another graph: never a broken level
            for (int attempt = 0; attempt < 48; attempt++)
            {
                Attempts++;
                var rng = new System.Random(seed * 31 + attempt);
                var nodes = Graph(patterns[(int)(((uint)seed * 2654435761u >> 13) + (uint)(attempt / 6)) % patterns.Length], rng, attempt >= 16);      // a seed that will not lay out gets a plainer plan: a level is never late      // seeds next to each other get unlike graphs
                if (nodes.Count == 1) { nodes[0].template = templates.First(t => t.type == nodes[0].type); nodes[0].pos = Vector2Int.zero; }   // the tavern, the field kitchen
                else if (Place(nodes, templates, rng) == null) continue;
                if (nodes.GroupBy(k => Base(k.template)).Any(g => g.Count() > 1)) continue;      // Edgar chose the same room for two places: never shown twice
                var level = new LevelLayout { biome = biome, seed = seed, rooms = nodes };
                int x0 = nodes.Min(n => n.pos.x), y0 = nodes.Min(n => n.pos.y), x1 = nodes.Max(n => n.Rect.xMax), y1 = nodes.Max(n => n.Rect.yMax);
                level.bounds = new RectInt(x0, y0, x1 - x0, y1 - y0);
                return level;
            }
            throw new InvalidOperationException($"no layout for {biome} seed {seed}");
        }

        static bool _down, _up;      // the biome's way, for Place
        static LayoutGrid2D<int> Place(List<RoomNode> nodes, IReadOnlyList<RoomTemplate> templates, System.Random rng)
        {
            var desc = new LevelDescriptionGrid2D<int> { MinimumRoomDistance = 0, RoomTemplateRepeatModeDefault = RoomTemplateRepeatMode.AllowRepeat };
            var byName = new Dictionary<string, RoomTemplate>();
            var used = new Dictionary<string, int>();
            // three candidates per room, and no room is a candidate twice while there are others: a level never shows one room two times.
            // A climb may be any fight with the right doors: the few climbs of a biome would otherwise come in every level
            var fits = nodes.ToDictionary(n => n, n => templates.Where(t => (t.type == n.type || n.type == RoomType.Climb && n.want == null && t.type == RoomType.Combat) && (n.want == null ? !t.tags.Contains("special") : t.tags.Contains(n.want) || n.want == "utensil" && !t.tags.Contains("special")) && HasDoors(t, n, nodes) && Meets(t, n)).OrderBy(_ => rng.Next()).ToList());
            // a biome with a way (down: the mine, the pantry; up: the garden) does not take a main room that climbs against it, while there are others
            bool down = _down, up = _up;
            bool Against(RoomTemplate t)
            {
                bool Side2(RoomDoor d) => d.side is Side.Left or Side.Right;
                if (!t.doors.Any(d => d.role == Role.In && Side2(d)) || !t.doors.Any(d => d.role == Role.Out && Side2(d))) return false;
                int i = t.doors.First(d => d.role == Role.In && Side2(d)).at, o = t.doors.First(d => d.role == Role.Out && Side2(d)).at;
                return down && o > i + 2 || up && o < i - 2;
            }
            if (down || up) foreach (var n in nodes.Where(n => n.main && n.type is RoomType.Combat or RoomType.Climb)) { var with = fits[n].Where(t => !Against(t)).ToList(); if (with.Count > 0) fits[n] = with; }
            foreach (var n in nodes.OrderBy(n => fits[n].Count))
            {
                if (fits[n].Count == 0) { Debug.LogWarning($"[Level] no template for {n.type}/{n.want}{n.rise} with {nodes.Count(k => k.parent == n)} ways on"); return null; }      // another graph then
                int rivals = nodes.Count(k => (k.type == n.type || k.type is RoomType.Climb or RoomType.Combat && n.type is RoomType.Climb or RoomType.Combat) && k.want == n.want), bases = fits[n].Select(Base).Distinct().Count();
                var pick = fits[n].OrderBy(t => used.TryGetValue(Base(t), out var u) ? u : 0).Take(Mathf.Clamp(bases / rivals, 1, 3)).ToList();
                foreach (var t in pick) used[Base(t)] = (used.TryGetValue(Base(t), out var u) ? u : 0) + 1;
                var list = new List<RoomTemplateGrid2D>();
                foreach (var t in pick)
                {
                    string key = n.id + "|" + t.name;
                    byName[key] = t;
                    list.Add(new RoomTemplateGrid2D(PolygonGrid2D.GetRectangle(t.w, t.h), new ManualDoorModeGrid2D(Doors(t, n, nodes)), key, null, null));
                }
                desc.AddRoom(n.id, new RoomDescriptionGrid2D(false, list));
            }
            foreach (var n in nodes) if (n.parent != null) desc.AddConnection(n.parent.id, n.id);
            var gen = new GraphBasedGeneratorGrid2D<int>(desc, new GraphBasedGeneratorConfiguration<int> { RoomsCanTouch = true, EarlyStopIfIterationsExceeded = 1200 });
            gen.InjectRandomGenerator(rng);
            var layout = gen.GenerateLayout();
            if (layout == null) return null;
            foreach (var r in layout.Rooms)
            {
                var n = nodes[r.Room];
                n.template = byName[r.RoomTemplate.Name];
                n.pos = new Vector2Int(r.Position.X, r.Position.Y);
            }
            foreach (var r in layout.Rooms)
            {
                var n = nodes[r.Room];
                n.doors.Clear();
                foreach (var d in r.Doors)
                {
                    // the line is relative to the room in some versions and absolute in others: normalise by the room's rectangle
                    var a = new Vector2Int(Mathf.Min(d.DoorLine.From.X, d.DoorLine.To.X), Mathf.Min(d.DoorLine.From.Y, d.DoorLine.To.Y));
                    bool vertical = d.DoorLine.From.X == d.DoorLine.To.X;
                    if (a.x >= n.pos.x && a.y >= n.pos.y && a.x <= n.pos.x + n.template.w && a.y <= n.pos.y + n.template.h && !Fits(n.template, a, vertical)) a -= n.pos;
                    if (!Fits(n.template, a, vertical)) a -= n.pos;
                    var door = vertical ? new RoomDoor { side = a.x == 0 ? Side.Left : Side.Right, at = a.y } : new RoomDoor { side = a.y == 0 ? Side.Bottom : Side.Top, at = a.x };
                    n.doors.Add((door, nodes[d.ToRoom]));
                }
            }
            return layout;
        }

        static bool Fits(RoomTemplate t, Vector2Int a, bool vertical)
        {
            foreach (var d in t.doors)
                if (vertical ? (d.side is Side.Left or Side.Right) && a.y == d.at && a.x == (d.side == Side.Left ? 0 : t.w)
                             : (d.side is Side.Top or Side.Bottom) && a.x == d.at && a.y == (d.side == Side.Bottom ? 0 : t.h)) return true;
            return false;
        }

        static string Base(RoomTemplate t) => t.name.TrimEnd('~');

        /// <summary>After a way up through a ceiling the next room is entered through its floor, after a way down through its ceiling.</summary>
        static bool Meets(RoomTemplate t, RoomNode n) => !n.main || n.parent == null || n.parent.rise == ' ' || t.doors.Any(d => CanEnter(d, n, t) && d.side == (n.parent.rise == '^' ? Side.Bottom : Side.Top));

        static bool HasDoors(RoomTemplate t, RoomNode n, List<RoomNode> nodes)
        {
            int kids = nodes.Count(k => k.parent == n), aside = nodes.Count(k => k.parent == n && !k.main), hidden = nodes.Count(k => k.parent == n && k.hidden), on = kids - aside;
            int enter = t.doors.Count(d => CanEnter(d, n, t)), go = t.doors.Count(d => CanGoOn(d, t, n)), turn = t.doors.Count(d => CanTurn(d, n, t)), low = t.doors.Count(d => CanTurn(d, n, t) && d.side != Side.Top);
            // a door without a role may serve as any of the three, but only once
            return (n.parent == null || enter > 0) && go >= on && turn >= aside && low >= hidden && t.doors.Count(d => CanEnter(d, n, t) || CanGoOn(d, t, n) || CanTurn(d, n, t)) >= kids + (n.parent == null ? 0 : 1);
        }

        static List<DoorGrid2D> Doors(RoomTemplate t, RoomNode n, List<RoomNode> nodes)
        {
            var list = new List<DoorGrid2D>(); bool on = nodes.Any(k => k.parent == n && k.main), aside = nodes.Any(k => k.parent == n && !k.main && !k.hidden), hidden = nodes.Any(k => k.parent == n && k.hidden);
            foreach (var d in t.doors)
            {
                var (a, b) = d.side switch
                {
                    Side.Left => (new EdgarVector2Int(0, d.at), new EdgarVector2Int(0, d.at + 3)),
                    Side.Right => (new EdgarVector2Int(t.w, d.at), new EdgarVector2Int(t.w, d.at + 3)),
                    Side.Bottom => (new EdgarVector2Int(d.at, 0), new EdgarVector2Int(d.at + 3, 0)),
                    _ => (new EdgarVector2Int(d.at, t.h), new EdgarVector2Int(d.at + 3, t.h)),
                };
                // a door open both ways is two doors: Edgar never pairs undirected with directed
                if (n.parent != null && CanEnter(d, n, t)) list.Add(new DoorGrid2D(a, b, n.main ? On : n.hidden ? Hidden : Aside, DoorType.Entrance));
                if (on && CanGoOn(d, t, n)) list.Add(new DoorGrid2D(a, b, On, DoorType.Exit));
                if (aside && CanTurn(d, n, t)) list.Add(new DoorGrid2D(a, b, Aside, DoorType.Exit));
                if (hidden && CanTurn(d, n, t) && d.side != Side.Top) list.Add(new DoorGrid2D(a, b, Hidden, DoorType.Exit));
            }
            return list;
        }
    }
}
