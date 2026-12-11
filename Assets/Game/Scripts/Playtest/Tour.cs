using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Kitchen
{
    /// <summary>A level shown for review (Tools/levels): the map of what was really built as JSON, and a fly-through in which Tim is
    /// carried along a given path while the beasts live their lives and never notice him. Only the playtest stand starts it.</summary>
    public static class Tour
    {
        public static bool Active;
        static readonly List<(float t, Vector2 at)> Keys = new();
        static float _t; static int _i;

        /// <summary>Lines "seconds x y"; returns the length of the flight.</summary>
        public static float Begin(string file)
        {
            Keys.Clear(); _t = 0f; _i = 0;
            foreach (var l in File.ReadAllLines(file)) { var p = l.Split(' '); if (p.Length == 3) Keys.Add((F(p[0]), new Vector2(F(p[1]), F(p[2])))); }
            return Keys[^1].t;
        }
        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        public static void Tick(float dt, Player tim)
        {
            if (Keys.Count == 0) { tim.Carry(tim.body.pos, dt); return; }
            _t += dt;
            while (_i < Keys.Count - 2 && Keys[_i + 1].t < _t) _i++;
            var (a, b) = (Keys[_i], Keys[Mathf.Min(_i + 1, Keys.Count - 1)]);
            tim.Carry(Vector2.Lerp(a.at, b.at, Mathf.InverseLerp(a.t, b.t, _t)), dt);
        }

        /// <summary>Everything a reviewer or a check wants to know of the level that stands now.</summary>
        public static string Map(Level l)
        {
            var sb = new StringBuilder(); var inv = CultureInfo.InvariantCulture;
            string N(float v) => v.ToString("0.##", inv);
            l.Cells(out var grid, out int w, out int h, out var o);
            sb.Append($"{{\"biome\":\"{l.Biome.id}\",\"seed\":{Game.Run.seed},\"x\":{o.x},\"y\":{o.y},\"w\":{w},\"h\":{h},\"rows\":[");
            for (int y = h - 1; y >= 0; y--) sb.Append(y < h - 1 ? "," : "").Append('"').Append(new string(grid, y * w, w).Replace("\\", "\\\\").Replace("\"", "\\\"")).Append('"');
            sb.Append("],\"rooms\":[").Append(string.Join(",", l.rooms.Select(r =>
            {
                var n = r.node; var e = l.Entry(n);
                return $"{{\"id\":{n.id},\"type\":\"{n.type}\",\"name\":\"{n.template.name}\",\"main\":{(n.main ? "true" : "false")},\"hidden\":{(n.hidden ? "true" : "false")},\"parent\":{n.parent?.id ?? -1},\"depth\":{n.depth},\"rect\":[{n.pos.x},{n.pos.y},{n.template.w},{n.template.h}],\"entry\":[{N(e.x)},{N(e.y)}],"
                    + "\"doors\":[" + string.Join(",", n.doors.Select(d => { var q = Level.DoorWorld(n, d.door); return $"{{\"side\":\"{d.door.side}\",\"to\":{d.to.id},\"rect\":[{N(q.x)},{N(q.y)},{N(q.width)},{N(q.height)}]}}"; })) + "],"
                    + "\"spawns\":[" + string.Join(",", r.spawns.Select(s => $"{{\"id\":\"{s.data.id}\",\"x\":{N(s.pos.x)},\"y\":{N(s.pos.y)},\"elite\":{(s.elite ? "true" : "false")},\"wave\":{s.wave},\"flies\":{(s.data.flies ? "true" : "false")},\"heavy\":{(s.data.weight == Weight.Heavy ? "true" : "false")}}}")) + "]}";
            })));
            sb.Append("],\"things\":[").Append(string.Join(",", l.things.Where(t => !t.gone).Select(t => $"{{\"kind\":\"{t.GetType().Name}\",\"room\":{t.room?.node.id ?? -1},\"x\":{N(t.pos.x)},\"y\":{N(t.pos.y)}" + (t is ShortCut c ? $",\"to\":[{N(c.to.x)},{N(c.to.y)}]" : "") + "}"))).Append("]}");
            return sb.ToString();
        }
    }
}
