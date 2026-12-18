using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Who waits where. A room has more places for beasts than it uses: how many come is counted from the length of the fighting
    /// way through it, so a long hall holds a crowd and a closet one; which of the places are taken differs from seed to seed.</summary>
    public partial class Level
    {
        /// <summary>Units of the way per one light beast at the start of a biome and at its end.</summary>
        public const float StepFirst = 9f, StepLast = 6.5f;
        int _elitesPlaced, _garnishedPlaced, _placed, _ambushes; bool _garnishedPick;
        public const int MostBeasts = 90;      // a level is a crowd, not a flood      // per level: a garnished beast or two waits outside the arena, an event and not a crowd

        static float Cost(EnemyData d) => (d.weight == Weight.Heavy ? 1.5f : d.flies ? 1.2f : 1f) * (d.pack > 1 ? 0.55f * d.pack : 1f);

        /// <summary>Steps through the air of a room from a point to every cell of it.</summary>
        Dictionary<Vector2Int, int> Spread(RoomNode n, Vector2 from)
        {
            var dist = new Dictionary<Vector2Int, int>(); var q = new Queue<Vector2Int>();
            var a = new Vector2Int(Mathf.FloorToInt(from.x), Mathf.FloorToInt(from.y + 0.1f)); dist[a] = 0; q.Enqueue(a);
            while (q.Count > 0)
            {
                var p = q.Dequeue();
                foreach (var d in new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down })
                {
                    var to = p + d;
                    if (dist.ContainsKey(to) || !n.Rect.Contains(to) || Solid(to.x, to.y)) continue;
                    dist[to] = dist[p] + 1; q.Enqueue(to);
                }
            }
            return dist;
        }

        /// <summary>The standing place farthest along the air from where Tim comes in.</summary>
        Vector2? Far(Room r, RoomNode n)
        {
            var far = Spread(n, Entry(n)); Vector2? best = null; int most = -1;
            foreach (var (p, d) in far)
            {
                if (d <= most || !(Solid(p.x, p.y - 1) || ShelfAt(p.x, p.y - 1)) || Cell(p.x, p.y) != '.' || Cell(p.x, p.y + 1) != '.' || things.Exists(o => o.room == r && (o.pos - new Vector2(p.x + 0.5f, p.y)).sqrMagnitude < 4f)) continue;
                most = d; best = new Vector2(p.x + 0.5f, p.y);
            }
            return best;
        }

        void Settle(Room r, List<(char c, Vector2 at, int id)> marks, System.Random rng)
        {
            var n = r.node; bool arena = n.type == RoomType.Arena;
            int last = Mathf.Max(1, Layout.rooms.Where(x => x.main).Max(x => x.depth));
            float progress = n.depth / (float)last;
            var entry = Entry(n); var far = Spread(n, entry);
            int Far(Vector2 p) => far.TryGetValue(new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y + 0.1f)), out int d) ? d : 999;

            // the way that is fought for: to the door that leads on (a branch: to its far end), and a third of every way aside
            float way = 0f;
            if (n.main) foreach (var (d, to) in n.doors) if (to != n.parent && to.parent == n) { var h = DoorWorld(n, d).center; float s = 999f; foreach (var kv in far) if ((kv.Key + new Vector2(0.5f, 0.5f) - h).sqrMagnitude < 9f) s = Mathf.Min(s, kv.Value); if (s < 900f) way = to.main ? Mathf.Max(way, s) : way + s / 3f; }
            if (way <= 0f && far.Count > 0) way = marks.Count > 0 ? marks.Max(m => Far(m.at) % 999) : 0f;
            float budget = way / Mathf.Lerp(StepFirst, StepLast, progress);
            // a hall with floors above its way has room for more
            budget *= 1f + 0.5f * Mathf.Clamp01(far.Count / Mathf.Max(1f, way * 7f) - 1f);
            budget *= (1f + 0.12f * Mathf.Max(0, Biome.tier - 1)) * Biome.density;      // the deeper the floor, the thicker the game, as in Dead Cells
            budget = Mathf.Clamp(budget, 1f, 10f);      // a crowd, not a flood: one room never holds more than ten light beasts' worth

            // nobody lies in wait right behind the door Tim comes through, nor on the edge of a ladder that comes up
            if (n.parent != null && !arena)
            {
                for (int i = marks.Count - 1; i >= 0 && marks.Count > 1; i--) if (Far(marks[i].at) < 10f) marks.RemoveAt(i);
            }
            // nor on the lip of any doorway, the way on included: whoever climbs out of a shaft has his hands full
            if (!arena)
            {
                var holes = n.doors.Select(d => DoorWorld(n, d.door).center).ToList();
                for (int i = marks.Count - 1; i >= 0 && marks.Count > 1; i--) if (holes.Any(h => (h - marks[i].at).sqrMagnitude < 30f)) marks.RemoveAt(i);
            }
            // a beast stands by the way the player really takes through the room, not in a wing he never sees: the shortest way from the door in
            // to the door on, and every place is as far from it as the air between them says
            var near = new Dictionary<Vector2Int, int>();
            if (n.main && !arena)
            {
                var on = n.doors.Where(d => d.to.parent == n && d.to.main).Select(d => DoorWorld(n, d.door).center).ToList();
                if (on.Count > 0)
                {
                    var goal = far.Keys.OrderBy(c => (c + new Vector2(0.5f, 0.5f) - on[0]).sqrMagnitude).First();
                    var path = new Queue<Vector2Int>(); var c0 = goal; int guard = 0;
                    while (far.TryGetValue(c0, out int dc) && dc > 0 && guard++ < 4000)
                    {
                        near[c0] = 0; path.Enqueue(c0);
                        var step = new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down }.Select(d => c0 + d).Where(x => far.TryGetValue(x, out int dx) && dx == dc - 1).FirstOrDefault();
                        if (step == default) break; c0 = step;
                    }
                    while (path.Count > 0)
                    {
                        var p = path.Dequeue();
                        foreach (var d in new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down })
                        {
                            var q = p + d; if (near.ContainsKey(q) || !far.ContainsKey(q)) continue;
                            near[q] = near[p] + 1; path.Enqueue(q);
                        }
                    }
                }
            }
            int Off(Vector2 p) => near.Count == 0 ? 0 : near.TryGetValue(new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y + 0.1f)), out int d) ? d : 99;
            for (int i = marks.Count - 1; i >= 0 && marks.Count > 1; i--) if (Off(marks[i].at) > 11) marks.RemoveAt(i);
            // nor on the top of a ladder inside the room: whoever climbs it comes up with his hands full
            for (int i = marks.Count - 1; i >= 0 && marks.Count > 1; i--)
            {
                int x = Mathf.FloorToInt(marks[i].at.x), y = Mathf.FloorToInt(marks[i].at.y + 0.1f);
                // a ladder is three boards over one another: nobody waits at its top or at its foot, nor a step to either side
                bool lad = false;
                for (int dx = -3; dx <= 3 && !lad; dx++) for (int dy = -1; dy <= 6 && !lad; dy++) lad = ShelfAt(x + dx, y - dy) && ShelfAt(x + dx, y - dy - 2) && ShelfAt(x + dx, y - dy - 4) && !ShelfAt(x + dx - 3, y - dy) && !ShelfAt(x + dx + 3, y - dy);
                if (lad) marks.RemoveAt(i);
            }
            var here = new List<(Vector2 at, EnemyData data)>(); int k = 0; float spent = 0f;
            void Take((char c, Vector2 at, int id) m)
            {
                int fx = Mathf.FloorToInt(m.at.x), fy = Mathf.FloorToInt(m.at.y - 0.5f);
                bool board = Enumerable.Range(-2, 5).Count(d => Solid(fx + d, fy)) < 5;      // a mole digs only into a floor wide enough to stalk along
                _garnishedPick = false;
                var data = Pick(m.c, progress, rng, here, board);
                if (!data || _placed >= MostBeasts) return;
                _placed += Mathf.Max(1, data.pack);
                here.Add((m.at, data)); spent += Cost(data);
                int wave = arena ? (m.c == 'E' ? 2 : k++ / 2) : 0;
                for (int i = 0; i < Mathf.Max(1, data.pack); i++)
                {
                    float x = m.at.x + (i == 0 ? 0f : i == 1 ? 1.1f : -1.1f);
                    if (i > 0 && RoomTemplate.IsSolid(Cell(Mathf.FloorToInt(x), Mathf.FloorToInt(m.at.y)))) x = m.at.x;
                    r.spawns.Add(new Spawn { id = m.id + i * PackId, pos = new Vector2(x, m.at.y), data = data, elite = (m.c == 'E' || _garnishedPick) && i == 0, wave = wave });
                }
            }
            // a wing the way does not pass through has something for whoever goes there anyway: at a beast's place nobody took, which the room check
            // has proved one can get to
            var wing = marks.ToList();
            void Wing()
            {
                if (near.Count == 0 || Run.done.Contains(n.id * 100 + 95)) return;
                var spot = wing.Where(m => Off(m.at) > 13 && !things.Exists(o => o.room == r && (o.pos - m.at).sqrMagnitude < 9f)).OrderByDescending(m => Off(m.at)).FirstOrDefault();
                if (spot.c != 0) things.Add(new Morsel(this, r, n.id * 100 + 95, spot.at, Off(spot.at) > 20 ? 5 : 2));
            }
            wing = marks.ToList();
            if (arena)
            {
                var holes = n.doors.Select(d => DoorWorld(n, d.door).center).ToList(); foreach (var m in marks) if (!holes.Any(h => (h - m.at).sqrMagnitude < 30f)) Take(m);      // nobody waits on the lip of an arena's doorway either
                // the last wave of an arena always brings a garnished one
                if (r.spawns.Count > 0 && !r.spawns.Any(s => s.elite) && _garnishedPlaced < 3) { int lastWave = r.spawns.Max(s => s.wave); var pick = r.spawns.Where(s => s.wave == lastWave && s.id < PackId && !s.data.flies).OrderBy(_ => rng.Next()).FirstOrDefault() ?? r.spawns.Where(s => s.id < PackId).OrderByDescending(s => s.wave).FirstOrDefault(); if (pick != null) pick.elite = true; }
                return;
            }
            // places are taken one by one, each as far from the taken ones as it goes, give or take: no empty half of a room, and no two seeds alike
            while (marks.Count > 0 && spent < budget - 0.35f)
            {
                var m = marks.OrderByDescending(m => (here.Count == 0 ? 0f : Mathf.Min(11f, here.Min(h => Mathf.Abs(h.at.x - m.at.x) + 1.5f * Mathf.Abs(h.at.y - m.at.y)))) + (float)rng.NextDouble() * 6f - 0.8f * Mathf.Max(0, Off(m.at) - 4)).First();
                marks.Remove(m); Take(m);
            }
            if (n.main && n.type is RoomType.Combat or RoomType.Climb && r.spawns.Count >= 2)
            {
                var ground = r.spawns.Where(s => s.id < PackId && !s.data.flies && s.data.pack <= 1 && !s.elite).ToList();
                // one or two garnished beasts per level stand in the halls past its first third, not only in the arena
                // past the middle with none yet: this room has one for sure (a level of small rooms gets its garnish too)
                if (progress > 0.3f && _elitesPlaced < 2 && Biome.garnished.Count == 0 && (rng.NextDouble() < 0.3 || progress > 0.55f && _elitesPlaced == 0) && ground.Count > 0) { ground[rng.Next(ground.Count)].elite = true; _elitesPlaced++; }
                // an ambush: two of the room's beasts are not standing about but come up out of the floor when Tim is halfway through
                var hidden = ground.Where(s => !s.elite && s.data.weight != Weight.Heavy).ToList();
                if (hidden.Count < 2) hidden = ground.Where(s => !s.elite).ToList();      // a floor of heavy beasts (the mine) hides heavy ones
                // two of different kinds when the room has them: an ambush is a mixed pair, not always the same two
                if (progress > 0.15f && (rng.NextDouble() < 0.4 || progress > 0.45f && _ambushes < 2) && hidden.Count >= 2) { _ambushes++; var a = hidden[rng.Next(hidden.Count)]; var b = hidden.Where(s => s != a).OrderBy(s => s.data == a.data ? 1 : 0).ThenBy(_ => rng.Next()).First(); a.wave = b.wave = 1; }
            }
            wing.RemoveAll(m => here.Any(h => h.at == m.at)); Wing();
        }

        EnemyData Pick(char mark, float progress, System.Random rng, List<(Vector2 at, EnemyData data)> here, bool board)
        {
            bool Knows(EnemyData b) => b && (b.needs == "" || Game.Meta != null && Game.Meta.flags.Any(f => f.StartsWith(b.needs)));
            int Same(EnemyData b) => here.Count(h => h.data == b);
            // the King's own guests: whatever he keeps from the other floors comes only with parsley
            if (mark is 'e' or 'E' && Biome.garnished.Count > 0 && here.Count(h => Biome.garnished.Contains(h.data)) < 1 && _garnishedPlaced < 3 && rng.NextDouble() < 0.5) { _garnishedPlaced++; _garnishedPick = true; return Biome.garnished[rng.Next(Biome.garnished.Count)]; }
            EnemyData Draw(List<EnemyData> from)
            {
                // a kind that is already here gives way to the others: groups come out mixed
                float total = from.Sum(b => Share(b)), v = (float)rng.NextDouble() * total;
                foreach (var b in from) { v -= Share(b); if (v <= 0f) return b; }
                return from[^1];
            }
            float Share(EnemyData b) => Mathf.Max(0.05f, b.frequency) / Mathf.Pow(1 + Same(b), 2);
            var can = Biome.beasts.Where(b => Knows(b) && b.minDepth <= progress + 0.001f && Same(b) < b.most && !(board && b.id.Contains("mole")) && !(b.pack > 1 && here.Count(h => h.data.pack > 1) >= 2)).ToList();      // two packs a room at most: a crowd of mice is one kind of fight, not the room
            if (mark is not ('e' or 'E'))
            {
                var due = can.Where(b => b.likes.Contains(mark)).ToList(); if (due.Count > 0) return Draw(due);      // too early for it or enough of it: somebody else keeps its place
            }
            can = can.Where(b => !b.flies && b.moveSpeed > 0f).ToList();
            if (can.Count == 0) can = Biome.beasts.Where(b => Knows(b) && !b.flies && b.moveSpeed > 0f).ToList();
            if (can.Count == 0) can = Biome.beasts;
            return Draw(can);
        }
    }
}
