using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>The still picture around the action: shelves and planks, what stands against the back wall, lanterns over the way on,
    /// and the dark far layers that lag behind the camera. Nothing is ever drawn in front of the play.</summary>
    public static class LevelDecor
    {
        static Material Mat => CombatWorld.I.spriteMaterial;

        public static SpriteRenderer Put(Transform root, string sprite, Vector2 at, int order, float scale = 1f, bool flip = false)
        {
            var s = Content.Spr(sprite);
            if (!s) return null;
            var go = new GameObject(sprite);
            go.transform.SetParent(root, false);
            go.transform.position = at;
            go.transform.localScale = new Vector3(flip ? -scale : scale, scale, 1f);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = s; r.sortingOrder = order; r.sharedMaterial = Mat;
            return r;
        }

        public static SpriteRenderer Stretch(Transform root, string sprite, Rect r, int order)
        {
            var sr = Put(root, sprite, r.center, order);
            if (!sr) return null;
            sr.drawMode = SpriteDrawMode.Sliced;
            sr.size = r.size;
            return sr;
        }

        /// <summary>A shelf or a hanging plank. Its drawn top is the surface Tim stands on.</summary>
        public static void Shelf(Transform root, Rect r, bool hanging, BiomeData b, Level level)
        {
            string name = b.Skin + (hanging ? "_plank" : "_shelf");
            var mids = Content.Family(name + "_m");
            bool drawn = mids.Count > 0;
            // a drawn shelf with no wall at either end hangs on ropes like a plank: brackets need a wall
            int row = Mathf.FloorToInt(r.y);
            bool free = drawn && !hanging && !level.Solid(Mathf.FloorToInt(r.xMin) - 1, row) && !level.Solid(Mathf.FloorToInt(r.xMax), row);
            // with no wall there are no brackets: a low free shelf stands on legs, a high one hangs on ropes from a near vault, else it simply is a plank
            int Down(float x) { int cx = Mathf.FloorToInt(x), d = 0; while (d < 9 && !level.Solid(cx, row - 1 - d)) { if (level.ShelfAt(cx, row - 1 - d)) return 99; d++; } return d; }      // legs only right above the floor; a shelf over a shelf gets none
            bool posts = free && Content.Spr(b.Skin + "_post") is { } ps && ps.name == b.Skin + "_post" && Mathf.Max(Down(r.xMin + 0.3f), Down(r.xMax - 0.3f)) <= 4;
            bool ropes = free && !posts;      // nothing floats: whatever is not on legs hangs on ropes
            if (free && Content.Family(b.Skin + "_plank_m").Count > 0) { name = b.Skin + "_plank"; mids = Content.Family(name + "_m"); if (ropes) hanging = true; }
            if (free && !posts && !ropes) { Pieces(root, r, name, mids, level, false); return; }      // nothing holds it: no knots either
            if (drawn) Pieces(root, r, name, mids, level);
            else
            {
                var s = Content.Spr(name);
                float h = s ? s.bounds.size.y : 0.4f;
                Stretch(root, name, new Rect(r.x - 0.06f, r.yMax + 0.05f - h, r.width + 0.12f, h), 2);
            }
            // ropes go up to the ceiling (a drawn rope up to the stone, past boards), posts go down to the floor: a platform never floats
            if (drawn && !hanging && !posts) return;      // a drawn shelf by a wall hangs on its own brackets
            foreach (float x in new[] { r.xMin + 0.3f, r.xMax - 0.3f })
            {
                int cx = Mathf.FloorToInt(x), y = Mathf.FloorToInt(r.yMax);
                if (hanging)
                {
                    int top = y; while (top < y + 30 && !level.Solid(cx, top) && (drawn ? !(level.ShelfAt(cx, top) && top - y <= 6) : !level.ShelfAt(cx, top))) top++;      // a drawn rope ties to the board above when one is near, else to the stone
                    bool chain = drawn && ((Mathf.FloorToInt(r.x) * 31) & 1) == 0 && Content.Spr(b.Skin + "_chain") is { } chs && chs.name == b.Skin + "_chain";      // every other column of planks hangs on chains: a stack keeps one kind
                    Tile(root, b.Skin + (chain ? "_chain" : "_rope"), x, r.yMax - 0.1f, level.Solid(cx, top) ? top + 0.1f : top + 0.75f, -3, !drawn);      // to a board above: tucked behind it, past its underside
                    if (drawn && level.Solid(cx, top) && Content.Spr(b.Skin + "_hook") is { } hk && hk.name == b.Skin + "_hook") Put(root, hk.name, new Vector2(x, top), 1);      // the rope is tied to a ring in the stone
                }
                else
                {
                    int bottom = y - 2; while (bottom > y - 30 && !level.Solid(cx, bottom) && !level.ShelfAt(cx, bottom)) bottom--;
                    Tile(root, b.Skin + "_post", x, bottom + 0.95f, r.yMax - 0.1f, -3, true);
                    // a diagonal brace from the leg up under the board, toward the middle
                    if (drawn && r.width > 2.5f && Content.Spr(b.Skin + "_brace") is { } br && br.name == b.Skin + "_brace" && Put(root, br.name, new Vector2(x + (x < r.center.x ? 0.45f : -0.45f), r.yMax - 0.75f), -3, 1f, x > r.center.x) is { } bs)
                        bs.color = new Color(0.62f, 0.58f, 0.7f);
                }
            }
        }

        /// <summary>A crust of ice over the top of a floor or a shelf.</summary>
        public static void Ice(Transform root, Rect r) { var s = Stretch(root, "ice_top", new Rect(r.x, r.yMax - 0.3f, r.width, 0.42f), 3); if (s) s.drawMode = SpriteDrawMode.Tiled; }

        /// <summary>A drawn board: an end cap, middle pieces whose joints hide where they meet, the cap turned over; now and then a piece under a checkered cloth.
        /// Pictures hang from their top edge, which is the surface Tim stands on.</summary>
        static void Pieces(Transform root, Rect r, string name, List<Sprite> mids, Level level, bool caps = true)
        {
            var rng = new System.Random(level.Layout.seed ^ Mathf.RoundToInt(r.x * 7919 + r.yMax * 104729));
            var cloth = Content.Family(name + "_cloth");
            var cap = caps ? Content.Spr(name + "_cap") : null;
            float W = r.width + 0.12f, cw = cap ? Mathf.Min(cap.bounds.size.x, W * 0.3f) : 0f, top = r.yMax + 0.05f;
            var picked = new List<Sprite>(); float sum = 0f; int last = -1;
            // one long piece if one fits (stretched or squeezed by at most a third): fewer joints
            Sprite best = null; float fit = 9f;
            foreach (var m in mids) { float k = W / m.bounds.size.x; if (k > 0.7f && k < 1.6f && Mathf.Abs(Mathf.Log(k)) < fit) { fit = Mathf.Abs(Mathf.Log(k)); best = m; } }
            bool clothed = cloth.Count > 0 && W > 3f && rng.Next(4) == 0;      // the cloth lies on a few boards, not on every one
            if (best && !clothed) { picked.Add(best); sum = best.bounds.size.x; } else best = null;
            while (picked.Count == 0 || best == null && sum < W - 2f * cw - 0.2f)
            {
                int k = rng.Next(mids.Count); if (k == last && mids.Count > 1) k = (k + 1) % mids.Count; last = k;
                var m = clothed && picked.Count == 1 ? cloth[rng.Next(cloth.Count)] : mids[k];
                picked.Add(m); sum += m.bounds.size.x;
            }
            if (best) cw = 0f;      // one piece has its own ends: no caps, no joints
            float f = (W - 2f * cw) / sum, x = r.x - 0.06f + cw;
            foreach (var m in picked)
            {
                float mw = m.bounds.size.x * f;
                var sr = Put(root, m.name, new Vector2(x + mw * 0.5f, top), 2);
                if (sr) { sr.transform.localScale = new Vector3(f, 1f, 1f); sr.transform.rotation = Quaternion.Euler(0f, 0f, ((float)rng.NextDouble() * 2f - 1f) * (name.EndsWith("_plank") ? 2f : 1.2f)); }      // pieces lie a little crooked (hanging planks more); the surface stays where it is
                x += mw;
            }
            if (cap && cw > 0f)
            {
                float k = cw / cap.bounds.size.x;      // a short board gets a shorter end
                if (Put(root, cap.name, new Vector2(r.x - 0.06f + cw * 0.5f, top), 2) is { } l) l.transform.localScale = new Vector3(k, 1f, 1f);
                if (Put(root, cap.name, new Vector2(r.x - 0.06f + W - cw * 0.5f, top), 2) is { } rr) rr.transform.localScale = new Vector3(-k, 1f, 1f);
            }
        }

        static void Tile(Transform root, string sprite, float x, float y0, float y1, int order, bool dim = true)
        {
            var s = Content.Spr(sprite);
            if (!s || y1 - y0 < 0.1f) return;
            var sr = Put(root, sprite, new Vector2(x, (y0 + y1) * 0.5f), order);
            if (dim) sr.color = sprite.EndsWith("_post") && sr.sprite.name == sprite ? new Color(0.62f, 0.58f, 0.7f) : new Color(0.34f, 0.32f, 0.36f);      // supports belong to the back wall: only the board itself is a foothold (drawn ones are drawn dim)
            sr.drawMode = SpriteDrawMode.Tiled; sr.size = new Vector2(s.bounds.size.x, y1 - y0);
            if (sprite.EndsWith("_post")) sr.transform.rotation = Quaternion.Euler(0f, 0f, (Mathf.Sin(x * 12.9898f) > 0f ? 1f : -1f) * (2f + Mathf.Abs(Mathf.Sin(x * 78.233f)) * 2f));      // legs lean a little, one way or the other
        }

        public static GameObject Gate(Transform root, Rect hole, Side side, BiomeData b)
        {
            bool lying = side is Side.Top or Side.Bottom;
            var sr = Put(root, "gate", hole.center, 1);
            if (!sr) return new GameObject("gate");
            var size = sr.sprite.bounds.size;
            if (lying) { sr.transform.rotation = Quaternion.Euler(0f, 0f, 90f); sr.transform.localScale = new Vector3(hole.height / size.x, hole.width / size.y, 1f); }
            else sr.transform.localScale = new Vector3(Mathf.Min(1.2f, hole.width / size.x), hole.height / size.y, 1f);
            return sr.gameObject;
        }

        /// <summary>The back wall of a room: big still things on the floor and on the wall, lanterns where the way goes on.</summary>
        public static void Dress(Transform root, Level.Room r, BiomeData b, Level level)
        {
            var t = r.node.template; var rng = new System.Random(level.Layout.seed ^ (r.node.id * 104729 + 5));
            var p = r.node.pos;
            // a place drawn whole (the tavern): one picture standing on the floor
            if (Put(root, b.id + "_room", new Vector2(r.rect.center.x, r.rect.yMin + 2f), -20)) return;
            var floor = new List<string>(); var wall = new List<string>();
            foreach (var s in Content.I.sprites) { if (!s) continue; foreach (var pre in b.backdrop.Length > 0 ? b.backdrop : new[] { b.id }) { if (s.name.StartsWith(pre + "_bg_")) floor.Add(s.name); else if (s.name.StartsWith(pre + "_hang_")) wall.Add(s.name); } }
            if (floor.Count > 0)
            {
                float x = p.x + 2f + (float)rng.NextDouble() * 3f;
                string last = ""; var used = new HashSet<string>();
                while (x < p.x + t.w - 2)
                {
                    string name = floor[rng.Next(floor.Count)];
                    if (!name.Contains("_bg_hero") && rng.NextDouble() < 0.15) { var heroes = floor.FindAll(f => f.Contains("_bg_hero")); if (heroes.Count > 0) name = heroes[rng.Next(heroes.Count)]; }      // the big ones of the reference frame come often
                    for (int k = 0; k < 8 && (name == last || used.Contains(name)); k++) name = floor[rng.Next(floor.Count)];      // no thing twice in a room
                    last = name; used.Add(name);
                    var s = Content.Spr(name);
                    float half = s.bounds.size.x * 0.5f;
                    int y = Ground(t, Mathf.Clamp(Mathf.RoundToInt(x + half - p.x), 1, t.w - 2));
                    if (x + half * 2f < p.x + t.w - 0.8f && Clear(level, x, x + half * 2f, p.y + y, p.y + y + s.bounds.size.y * 0.92f))
                    {
                        var bg = Put(root, name, new Vector2(x + half, p.y + y - 0.05f), name.Contains("_bg_hero") ? -5 : -10, 1f, rng.Next(2) == 0);      // the outlined big ones stand in front of the light on the wall, which would wash out their lines
                        if (bg && name.StartsWith(b.Skin + "_bg_")) bg.transform.rotation = Quaternion.Euler(0f, 0f, (float)rng.NextDouble() * 5f - 2.5f);
                        if (bg && name.Contains("_bg_hero")) bg.color = new Color(0.75f, 0.72f, 0.84f);      // the big coloured ones step back behind the play
                    }
                    x += half * 2f + 0.6f + (float)rng.NextDouble() * 3.5f;
                }
            }
            if (wall.Count > 0)
                for (float x = p.x + 3f + (float)rng.NextDouble() * 4f; x < p.x + t.w - 3; x += 4.5f + (float)rng.NextDouble() * 4.5f)
                {
                    int cx = Mathf.Clamp(Mathf.RoundToInt(x - p.x), 1, t.w - 2), y = t.h - 1;
                    while (y > 0 && RoomTemplate.IsSolid(t[cx, y])) y--;
                    if (y > 5) Put(root, wall[rng.Next(wall.Count)], new Vector2(x, p.y + y + 1.25f), -9, 1f, rng.Next(2) == 0);
                }
            // ice lies on every floor built of ice stone
            for (int y = 0; y < t.h - 1; y++) for (int cx = 0; cx < t.w; cx++)
            {
                if (t[cx, y] != '*' || t[cx, y + 1] == '*') continue;
                int x0 = cx; while (cx < t.w && t[cx, y] == '*' && t[cx, y + 1] != '*') cx++;
                Ice(root, new Rect(p.x + x0, p.y + y, cx - x0, 1f));
            }
            // a lit lantern over every door of the main path that leads on: the way out is never a guess
            foreach (var (d, to) in r.node.doors)
            {
                if (!to.main || to.parent != r.node) continue;
                var hole = Level.DoorWorld(r.node, d);
                float lx = d.side == Side.Right ? hole.xMin - 0.1f : d.side == Side.Left ? hole.xMax + 0.1f : hole.xMax + 0.6f;
                float ly = d.side == Side.Top ? r.rect.yMax - 1.9f : d.side == Side.Bottom ? hole.yMax + 1.6f : hole.yMax + 0.7f;
                var l = Put(root, "lantern_way", new Vector2(lx, ly), 3); if (l) level.lanterns.Add((l, to.id));
                if (l && d.side is Side.Right or Side.Left) l.transform.localScale = new Vector3(d.side == Side.Right ? 1f : -1f, 1f, 1f);
            }
        }

        /// <summary>No stone and no ladder anywhere in the box: a thing against the back wall does not run into a vault, a ledge or the rungs.</summary>
        static bool Clear(Level level, float x0, float x1, float y0, float y1)
        {
            for (int x = Mathf.FloorToInt(x0); x <= Mathf.FloorToInt(x1 - 0.01f); x++)
                for (int y = Mathf.FloorToInt(y0); y <= Mathf.FloorToInt(y1 - 0.01f); y++) if (level.Solid(x, y) || level.Rung(x, y)) return false;      // nor a ladder: a shelf over the rungs reads as a step
            return true;
        }

        static int Ground(RoomTemplate t, int x) { int y = 1; while (y < t.h - 1 && RoomTemplate.IsSolid(t[x, y])) y++; return y; }

        /// <summary>Far layers: flat dark silhouettes tiled across the biome, lagging behind the camera.</summary>
        public static void Far(Transform root, BiomeData b, RectInt bounds)
        {
            var s = Content.Spr(b.Skin + "_far");
            if (!s) return;
            var go = new GameObject("far");
            go.transform.SetParent(root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s; sr.sharedMaterial = Mat; sr.sortingOrder = -30;
            sr.drawMode = SpriteDrawMode.Tiled; sr.size = new Vector2(s.bounds.size.x * 5f, s.bounds.size.y * 5f);
            go.AddComponent<Parallax>().tile = s.bounds.size;
        }
    }

    /// <summary>A tiled backdrop that follows the camera at a fraction of its speed; wraps by whole tiles, so it never ends.</summary>
    [DefaultExecutionOrder(200)]
    public class Parallax : MonoBehaviour
    {
        public Vector2 tile; public float lag = 0.6f;
        void LateUpdate()
        {
            var cam = Camera.main; if (!cam) return;
            Vector2 c = cam.transform.position, at = c * lag;
            var d = c - at;
            at += new Vector2(Mathf.Round(d.x / tile.x) * tile.x, Mathf.Round(d.y / tile.y) * tile.y);
            transform.position = at;
        }
    }
}
