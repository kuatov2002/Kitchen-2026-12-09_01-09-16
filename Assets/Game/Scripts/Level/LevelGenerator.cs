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
        /// "combat/utensil" wants a tag, "?cursed" appears in half of the levels, "*secret" hides behind a cracked wall.</summary>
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
                var n = new RoomNode { id = list.Count, type = (RoomType)Enum.Parse(typeof(RoomType), word, true), want = want, parent = parent, main = main, hidden = hidden, depth = parent == null ? 0 : parent.depth + (main ? 1 : 0) };
                list.Add(n);
                return n;
            }
            foreach (var token in pattern.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = token.Split(':');
                prev = Add(parts[0], prev, true);
                for (int i = 1; i < parts.Length; i++)
                    if (!parts[i].Contains('?') || rng.Next(2) == 0) Add(parts[i], prev, false);
            }
            return list;
        }

        public static int Attempts;      // layouts tried since the last reset (the tests and tuning read it)

        static bool CanEnter(RoomDoor d, RoomNode n) => !n.main || d.side != Side.Right;
        static bool CanLeave(RoomDoor d, RoomNode n) => d.side != Side.Left;

        public static LevelLayout Generate(string biome, IReadOnlyList<RoomTemplate> templates, string[] patterns, int seed)
        {
            // a graph that Edgar cannot lay out with these rooms gets other rooms, then another graph: never a broken level
            for (int attempt = 0; attempt < 24; attempt++)
            {
                Attempts++;
                var rng = new System.Random(seed * 31 + attempt);
                var nodes = Graph(patterns[(int)((uint)(seed + attempt / 6) % patterns.Length)], rng);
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
            foreach (var n in nodes)
            {
                int kids = nodes.Count(k => k.parent == n);
                // three candidates per room, the least used first, so a level never shows one room twice while others wait
                var fits = templates.Where(t => t.type == n.type && (n.want == null ? !t.tags.Contains("special") : t.tags.Contains(n.want)) && HasDoors(t, n, kids)).ToList();
                if (fits.Count == 0) throw new InvalidOperationException($"no template for {n.type}/{n.want} with {kids} ways on");
                var pick = fits.OrderBy(t => used.TryGetValue(Base(t), out var u) ? u : 0).ThenBy(_ => rng.Next()).Take(3).ToList();
                foreach (var t in pick) used[Base(t)] = (used.TryGetValue(Base(t), out var u) ? u : 0) + 1;
                var list = new List<RoomTemplateGrid2D>();
                foreach (var t in pick)
                {
                    string key = n.id + "|" + t.name;
                    byName[key] = t;
                    list.Add(new RoomTemplateGrid2D(PolygonGrid2D.GetRectangle(t.w, t.h), new ManualDoorModeGrid2D(Doors(t, n, kids)), key, null, null));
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

        static bool HasDoors(RoomTemplate t, RoomNode n, int kids)
        {
            int enter = t.doors.Count(d => CanEnter(d, n)), leave = t.doors.Count(d => CanLeave(d, n));
            return (n.parent == null || enter > 0) && leave >= kids && t.doors.Count >= kids + (n.parent == null ? 0 : 1);
        }

        static List<DoorGrid2D> Doors(RoomTemplate t, RoomNode n, int kids)
        {
            var list = new List<DoorGrid2D>();
            foreach (var d in t.doors)
            {
                var (a, b) = d.side switch
                {
                    Side.Left => (new EdgarVector2Int(0, d.at), new EdgarVector2Int(0, d.at + 3)),
                    Side.Right => (new EdgarVector2Int(t.w, d.at), new EdgarVector2Int(t.w, d.at + 3)),
                    Side.Bottom => (new EdgarVector2Int(d.at, 0), new EdgarVector2Int(d.at + 3, 0)),
                    _ => (new EdgarVector2Int(d.at, t.h), new EdgarVector2Int(d.at + 3, t.h)),
                };
                bool enter = n.parent != null && CanEnter(d, n), leave = kids > 0 && CanLeave(d, n);
                if (enter) list.Add(new DoorGrid2D(a, b, null, DoorType.Entrance));      // a door open both ways is two doors: Edgar never pairs undirected with directed
                if (leave) list.Add(new DoorGrid2D(a, b, null, DoorType.Exit));
            }
            return list;
        }
    }
}
