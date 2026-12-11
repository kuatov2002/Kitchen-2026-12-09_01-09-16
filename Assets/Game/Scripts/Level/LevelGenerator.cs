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
        public static List<RoomNode> Graph(string pattern, System.Random rng)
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
            return (lines.FirstOrDefault(l => l.StartsWith("first "))?.Substring(6) ?? "", lines.Where(l => l.StartsWith("graph ")).Select(l => l.Substring(6)).ToArray());
        }

        // the way on and the ways aside never swap doors: a room says which is which
        class Socket : IDoorSocket { public bool IsCompatibleWith(IDoorSocket o) => ReferenceEquals(this, o); }
        static readonly Socket On = new(), Aside = new(), Hidden = new();
        static bool CanEnter(RoomDoor d, RoomNode n, RoomTemplate t) => n.main ? d.side != Side.Right && (d.role == Role.In || d.role == Role.Any && !t.doors.Any(o => o.role == Role.In)) : !n.hidden || d.side != Side.Bottom;      // a hidden room is never under a ladder in plain sight
        static bool CanGoOn(RoomDoor d, RoomTemplate t, RoomNode n) => d.side != Side.Left && (d.role == Role.Out || d.role == Role.Any && !t.doors.Any(o => o.role == Role.Out)) && (n.rise == '^' ? d.side == Side.Top : n.rise != 'v' || d.side == Side.Bottom);
        static bool CanTurn(RoomDoor d, RoomNode n, RoomTemplate t) => !n.main || d.role == Role.Any && d.side != Side.Left;

        public static LevelLayout Generate(string biome, IReadOnlyList<RoomTemplate> templates, string[] patterns, int seed)
        {
            // a graph that Edgar cannot lay out with these rooms gets other rooms, then another graph: never a broken level
            for (int attempt = 0; attempt < 24; attempt++)
            {
                Attempts++;
                var rng = new System.Random(seed * 31 + attempt);
                var nodes = Graph(patterns[(int)(((uint)seed * 2654435761u >> 13) + (uint)(attempt / 6)) % patterns.Length], rng);      // seeds next to each other get unlike graphs
                if (nodes.Count == 1) { nodes[0].template = templates.First(t => t.type == nodes[0].type); nodes[0].pos = Vector2Int.zero; }   // the tavern, the field kitchen
                else if (Place(nodes, templates, rng) == null) continue;
                var level = new LevelLayout { biome = biome, seed = seed, rooms = nodes };
                int x0 = nodes.Min(n => n.pos.x), y0 = nodes.Min(n => n.pos.y), x1 = nodes.Max(n => n.Rect.xMax), y1 = nodes.Max(n => n.Rect.yMax);
                level.bounds = new RectInt(x0, y0, x1 - x0, y1 - y0);
                return level;
            }
            throw new InvalidOperationException($"no layout for {biome} seed {seed}");
        }

        static LayoutGrid2D<int> Place(List<RoomNode> nodes, IReadOnlyList<RoomTemplate> templates, System.Random rng)
        {
            var desc = new LevelDescriptionGrid2D<int> { MinimumRoomDistance = 0, RoomTemplateRepeatModeDefault = RoomTemplateRepeatMode.AllowRepeat };
            var byName = new Dictionary<string, RoomTemplate>();
            var used = new Dictionary<string, int>();
            // three candidates per room, and no room is a candidate twice while there are others: a level never shows one room two times
            var fits = nodes.ToDictionary(n => n, n => templates.Where(t => t.type == n.type && (n.want == null ? !t.tags.Contains("special") : t.tags.Contains(n.want) || n.want == "utensil" && !t.tags.Contains("special")) && HasDoors(t, n, nodes) && Meets(t, n)).OrderBy(_ => rng.Next()).ToList());
            foreach (var n in nodes.OrderBy(n => fits[n].Count))
            {
                if (fits[n].Count == 0) { Debug.LogWarning($"[Level] no template for {n.type}/{n.want}{n.rise} with {nodes.Count(k => k.parent == n)} ways on"); return null; }      // another graph then
                int rivals = nodes.Count(k => k.type == n.type && k.want == n.want), bases = fits[n].Select(Base).Distinct().Count();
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
            var gen = new GraphBasedGeneratorGrid2D<int>(desc, new GraphBasedGeneratorConfiguration<int> { RoomsCanTouch = true, EarlyStopIfIterationsExceeded = 4000 });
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
