using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>A biome drawn in layers (wiki: art/game-frame-and-camera): backdrop panels that lag behind the camera with haze between them,
    /// lanterns with flat wedges of light, glowing things, dressing on the floors, cobwebs, dark silhouettes in the stone at the edges of
    /// the frame and motes in the air. Everything is a drawn picture found by name; a biome without "&lt;skin&gt;_back0_0" keeps its old look.</summary>
    public static class LevelLook
    {
        static Material Mat => CombatWorld.I.spriteMaterial;
        const float Light = 0.24f, MaxCone = 5.5f, LampScale = 1.4f;
        static readonly Color Dressing = new(0.82f, 0.79f, 0.93f);
        const float GlowScale = 1.1f, PropScale = 1.25f;      // light is drawn as a solid flat shape; on the wall it is see-through, like in the references

        /// <summary>Letters of a variant for a paired comparison (Tools/visual): set by the environment of a fly-through copy, empty in the game.</summary>
        public static readonly string Variant = System.Environment.GetEnvironmentVariable("KITCHEN_LOOK") ?? "";

        static readonly List<(Vector2 apex, float halfK, float len)> Cones = new();      // half width per unit of drop
        static readonly List<(Rect box, SpriteRenderer sr)> Dressed = new();

        /// <summary>The light of a biome not yet drawn in layers: lamps hung like the Cellar's, their cones and halos in the biome's own accent.</summary>
        static readonly Dictionary<string, Color> Accent = new()
        {
            ["bakery"] = new Color(1f, 0.74f, 0.42f), ["mine"] = new Color(0.55f, 0.95f, 0.9f), ["pantry"] = new Color(0.72f, 0.88f, 1f),
            ["garden"] = new Color(1f, 0.95f, 0.55f), ["king"] = new Color(1f, 0.82f, 0.58f), ["tavern"] = new Color(1f, 0.72f, 0.4f),
        };
        static Color _tint = Color.white;

        public static bool Build(Transform root, Level level, BiomeData b)
        {
            Cones.Clear(); Dressed.Clear();
            string k = b.Skin;
            if (Content.Family(k + "_back0_").Count == 0)
            {
                // lamps and their light from the drawn Cellar set, tinted by the scene's own light: no new picture, no grading
                if (Accent.TryGetValue(b.id == "tavern" ? "tavern" : k, out var tint) && !Variant.Contains('n'))
                {
                    _tint = tint; var lr = new System.Random(level.Layout.seed ^ 0x1a3b); var lt = new List<Rect>();
                    foreach (var t in level.things) lt.Add(new Rect(t.pos.x - 1.2f, t.pos.y - 0.2f, 2.4f, 2.6f));
                    foreach (var r in level.rooms) { foreach (var (d, _) in r.node.doors) { var h = Level.DoorWorld(r.node, d); lt.Add(new Rect(h.x - 1.5f, h.y - 1f, h.width + 3f, h.height + 2f)); } Lamps(root, level, r, "cellar", lr, lt); }
                    _tint = Color.white;
                }
                return false;
            }
            var rng = new System.Random(level.Layout.seed ^ 0x51ed);
            Backdrop(root, k, level.Layout.seed);
            var taken = new List<Rect>();      // what is already dressed, so that nothing piles on anything
            foreach (var t in level.things) taken.Add(new Rect(t.pos.x - 1.2f, t.pos.y - 0.2f, 2.4f, 2.6f));
            foreach (var r in level.rooms)
            {
                foreach (var (d, _) in r.node.doors) { var h = Level.DoorWorld(r.node, d); taken.Add(new Rect(h.x - 1.5f, h.y - 1f, h.width + 3f, h.height + 2f)); }
                Lamps(root, level, r, k, rng, taken);
                Floor(root, level, r, k, rng, taken);
                Webs(root, level, r, k, rng);
                Caps(root, level, r, k, rng);
                Drips(root, level, r, k, rng);
                OnShelves(root, level, r, k, rng, taken);
            }
            LitTops(root, k);
            var air = new GameObject("air").AddComponent<Motes>(); air.transform.SetParent(root, false);
            air.Make(Content.Family(k + "_mote"), level.Layout.seed, level, 80, default);
            // the lanterns over the way on throw a short cone down, cut by what is under it like the others
            if (Content.Spr(k + "_light") is { } wl && wl.name == k + "_light" && !Variant.Contains('n'))
                foreach (var (l, _) in level.lanterns)
                {
                    if (!l) continue;
                    Vector2 at = (Vector2)l.transform.position + new Vector2(0f, -0.35f);
                    int f = Mathf.FloorToInt(at.y); while (f > at.y - 6f && !level.Solid(Mathf.FloorToInt(at.x), f - 1)) f--;
                    float len = at.y - f + (level.Solid(Mathf.FloorToInt(at.x), f - 1) ? 1.2f : 0f);
                    if (len > 1.5f && Cone(root, level, wl, at, 0.45f * len / wl.bounds.size.x * 2f, len / wl.bounds.size.y) is { } cone) cone.gameObject.AddComponent<Follow>().lamp = l;
                    if (Content.Spr(k + "_halo") is { } gl && gl.name == k + "_halo" && LevelDecor.Put(root, gl.name, at + new Vector2(0f, 0.1f), 2, 0.5f) is { } gh)
                    { gh.color = new Color(1f, 1f, 1f, 0.45f); gh.gameObject.AddComponent<Follow>().lamp = l; }      // every lit lantern glows, with a cone or not
                }
            var frame = new GameObject("frame").AddComponent<Frame>(); frame.transform.SetParent(root, false);
            frame.Make(Content.Family(k + "_fg_low"), Content.Family(k + "_fg_high"), level);
            return true;
        }

        // ------------------------------------------------------------------ backdrop

        /// <summary>Layers "&lt;skin&gt;_back&lt;n&gt;_&lt;v&gt;": n = 0 is the farthest; a panel repeats with itself (the variants v of a layer follow each other).
        /// Between layer n and n + 1 lies the haze "&lt;skin&gt;_haze&lt;n&gt;_&lt;v&gt;": a flat band drawn solid, see-through here.</summary>
        static void Backdrop(Transform root, string k, int seed)
        {
            var go = new GameObject("backdrop"); go.transform.SetParent(root, false);
            var bd = go.AddComponent<Backdrop>();
            int n = 0; while (Content.Family(k + "_back" + n + "_").Count > 0) n++;
            float Par(float i) { float t = n == 1 ? 0f : i / (n - 1f); return Mathf.Lerp(0.05f, 0.26f, t * t); }
            for (int i = 0; i < n; i++)
            {
                bd.Add(Content.Family(k + "_back" + i + "_"), Par(i), -40 + i * 2, seed + i * 977, 1f, 0f);
                // the haze lies over the feet of the layer behind which it is named: it fogs layer i + 1 against layer i
                var haze = i > 0 ? Content.Family(k + "_haze" + (i - 1) + "_") : null;
                if (haze != null && haze.Count > 0) bd.Add(haze, Par(i + 0.2f), -39 + i * 2, seed + i * 131, 0.62f, i == 1 ? 0.34f : 0.2f);      // a ribbon at mid height: the floors hide the bottom of the frame
            }
        }

        // ------------------------------------------------------------------ light

        /// <summary>Lanterns hang from the vault where there is room below; each throws a flat wedge of light on the back wall and a pool where it lands.</summary>
        static void Lamps(Transform root, Level level, Level.Room r, string k, System.Random rng, List<Rect> taken)
        {
            var lamp = Content.Spr(k + "_lamp"); var wedge = Content.Spr(k + "_light"); var pool = Content.Spr(k + "_pool");
            var chain = Content.Spr(k + "_chain"); if (chain && chain.name != k + "_chain") chain = null;
            if (!lamp || lamp.name != k + "_lamp") return;
            var p = r.node.pos; var t = r.node.template;
            float next = p.x + 2.5f + (float)rng.NextDouble() * 4f;
            for (int x = p.x + 2; x < p.x + t.w - 2; x++)
            {
                if (x < next) continue;
                // the vault over this column: the lowest stone above an open run of at least six cells
                int y = p.y + 1; while (y < p.y + t.h && level.Solid(x, y)) y++;
                int ceil = y; while (ceil < p.y + t.h && !level.Solid(x, ceil)) ceil++;
                if (ceil >= p.y + t.h || ceil - y < 6 || level.Solid(x - 1, ceil - 1) || level.Solid(x + 1, ceil - 1)) continue;
                for (int c = ceil - 1; c > ceil - 5; c--) if (level.ShelfAt(x, c) || level.Solid(x, c)) goto skip;      // the lamp and the top of its cone hang free
                {
                    // the cone falls to the stone under its middle, at most MaxCone below the lamp (no stone that near: no lamp here);
                    // boards stand in front of it and get a lit edge
                    float lampH = lamp.bounds.size.y * LampScale;
                    float Half(int f, float tp) => (tp - f) * 0.62f;      // the cone's half width at a height (about 65 degrees)
                    bool Covers(int f, float tp)
                    {
                        // a top that spans the whole cone at this height stops it: stone, or boards from side to side
                        for (int c = Mathf.FloorToInt(x + 0.5f - Half(f, tp)); c <= Mathf.FloorToInt(x + 0.5f + Half(f, tp)); c++) if (!level.Solid(c, f - 1) && !(level.ShelfAt(c, f - 1) && !level.Rung(c, f - 1))) return false;
                        return true;
                    }
                    // the first top under the lamp's column: stone, or a board as wide as the cone would be there
                    int floor = ceil - 2; float top = ceil - lampH * 0.8f;
                    while (floor > y && floor > ceil - 18 && !level.Solid(x, floor - 1) && !Covers(floor, top)) floor--;
                    if (!level.Solid(x, floor - 1) && !Covers(floor, top)) goto skip;
                    // too far below: the lamp comes down on a chain, so that its cone reaches the top
                    float drop = Mathf.Max(0f, (top - floor) - MaxCone); top -= drop;
                    if (drop > 0f && (chain == null || drop > 11f)) goto skip;
                    for (float d = 0.3f; d < 3f; d += 0.25f) if (level.ShelfAt(x, Mathf.FloorToInt(top - d)) || level.Solid(x, Mathf.FloorToInt(top - d))) goto skip;      // a board right under the lamp would leave a stub of a cone
                    bool stone = level.Solid(x, floor - 1);
                    float len = top - floor + (stone ? 0.3f : 0f);      // its halftone fall-off ends just on the stone it lands on
                    if (!wedge || len < 3f) goto skip;
                    float s = len / wedge.bounds.size.y, sx = Mathf.Clamp(1.25f * len / wedge.bounds.size.x, 0.6f, 3f);      // about 65 degrees, as in the reference frame
                    {
                        // a wall cutting the cone leaves a jagged stair of light: in a narrow place the cone narrows until it falls free (boards may shade it)
                        float Wide(float f)
                        {
                            float hw = wedge.bounds.size.x * sx * f * 0.5f / len;
                            for (int i = 0; i <= 8; i++)
                                for (float d = 0.6f; d < top - floor - 0.3f; d += 0.2f)
                                    if (level.Solid(Mathf.FloorToInt(x + 0.5f + Mathf.Lerp(-hw, hw, i / 8f) * d), Mathf.FloorToInt(top - d))) return 0f;
                            return f;
                        }
                        float fit = 0f; foreach (float f in new[] { 1f, 0.8f, 0.65f, 0.5f }) if ((fit = Wide(f)) > 0f) break;
                        if (fit <= 0f) goto skip;
                        sx *= fit;
                    }
                    for (float c = ceil - 0.2f; c > ceil - drop - lampH; c -= 0.5f) if (level.ShelfAt(x, Mathf.FloorToInt(c)) || level.ShelfAt(x - 1, Mathf.FloorToInt(c)) && level.ShelfAt(x + 1, Mathf.FloorToInt(c))) goto skip;      // nothing in the way of the chain and the lamp
                    var l = LevelDecor.Put(root, lamp.name, new Vector2(x + 0.5f, ceil - drop), 3, LampScale); if (!l) goto skip;
                    if (Content.Spr(k + "_halo") is { } bulb && bulb.name == k + "_halo" && LevelDecor.Put(root, bulb.name, new Vector2(x + 0.5f, ceil - drop - lampH * 0.62f), 2, 0.55f) is { } bh) bh.color = new Color(_tint.r, _tint.g, _tint.b, 0.45f);      // the glass glows
                    if (drop > 0.05f && LevelDecor.Put(root, chain.name, new Vector2(x + 0.5f, ceil - drop * 0.5f), 3) is { } ch) { ch.drawMode = SpriteDrawMode.Tiled; ch.size = new Vector2(chain.bounds.size.x, drop + 0.1f); }
                    if (!Variant.Contains('n'))
                    {
                        var wd = Variant.Contains('s') && Content.Spr(k + "_lightsoft") is { } soft && soft.name == k + "_lightsoft" ? soft : wedge;
                        Cone(root, level, wd, new Vector2(x + 0.5f, top), sx * wedge.bounds.size.x / wd.bounds.size.x, s * wedge.bounds.size.y / wd.bounds.size.y);
                        Cones.Add((new Vector2(x + 0.5f, top), 0.5f * wedge.bounds.size.x * sx / (wedge.bounds.size.y * s), len));
                    }
                    var motes = new GameObject("beam").AddComponent<Motes>(); motes.transform.SetParent(root, false);
                    float bw = wedge.bounds.size.x * sx;
                    motes.Make(Content.Family(k + "_mote"), x * 31 + ceil, level, 10, new Rect(x + 0.5f - bw * 0.25f, floor + 0.3f, bw * 0.5f, len - 0.6f));
                    if (pool)
                        for (int f = Mathf.FloorToInt(top) - 1; f > floor; f--)      // the stone floor itself gets no rim: on stone it read as a yellow line
                        {
                            // every top inside the cone at this height (stone or a board, not a ladder) gets a flat light rim along its edge
                            float half = (top - f) / len * bw * 0.45f;      // the cone's half width at this height
                            bool Top(int c) => level.ShelfAt(c, f - 1) && !level.Rung(c, f - 1) && !level.ShelfAt(c, f);      // boards only
                            for (int c = Mathf.FloorToInt(x + 0.5f - half); c <= Mathf.FloorToInt(x + 0.5f + half); c++)
                            {
                                if (!Top(c)) continue;
                                int a = c; while (c + 1 <= x + 0.5f + half && Top(c + 1)) c++;
                                float x0 = Mathf.Max(a, x + 0.5f - half), x1 = Mathf.Min(c + 1, x + 0.5f + half), wide = x1 - x0;
                                if (wide < 0.8f) continue;
                                if (LevelDecor.Put(root, pool.name, new Vector2((x0 + x1) * 0.5f, f + (level.Solid(a, f - 1) ? 0.12f : 0.06f)), 3) is { } pl)
                                { pl.color = new Color(_tint.r, _tint.g, _tint.b, 0.4f); pl.transform.localScale = new Vector3(wide / pool.bounds.size.x, 3.2f, 1f); }
                            }
                        }
                    if (stone && Content.Spr(k + "_glowpool1") is { } spot && spot.name == k + "_glowpool1")
                    {
                        // a flat oval of light on the floor where the cone lands, only as wide as the open floor under it: never over an edge or into a wall
                        bool Open(int c) => level.Solid(c, floor - 1) && !level.Solid(c, floor) && !level.ShelfAt(c, floor);
                        float reach = bw * 0.3f; int a0 = x, a1 = x;
                        while (a0 - 1 >= x + 0.5f - reach && Open(a0 - 1)) a0--;
                        while (a1 + 1 < x + 0.5f + reach && Open(a1 + 1)) a1++;
                        float x0 = Mathf.Max(a0 + 0.2f, x + 0.5f - reach), x1 = Mathf.Min(a1 + 0.8f, x + 0.5f + reach);
                        if (x1 - x0 > 1f && LevelDecor.Put(root, spot.name, new Vector2((x0 + x1) * 0.5f, floor + 0.04f), 3) is { } sp)
                        { sp.color = new Color(1f, 1f, 1f, 0.25f); sp.transform.localScale = new Vector3((x1 - x0) / spot.bounds.size.x, 0.35f / spot.bounds.size.y, 1f); }
                    }
                    taken.Add(new Rect(x - 1f, floor, 2f, ceil - floor));
                    next = x + 9f + (float)rng.NextDouble() * 6f;
                }
                skip:;
            }
        }

        /// <summary>A thing standing inside a cone of light gets a flat light rim along its top, as in the references.</summary>
        static void LitTops(Transform root, string k)
        {
            var rim = Content.Spr(k + "_pool"); if (!rim || rim.name != k + "_pool") return;
            foreach (var (box, sr) in Dressed)
                foreach (var (apex, halfK, len) in Cones)
                {
                    float drop = apex.y - box.yMax; if (drop < 0.5f || drop > len) continue;
                    if (Mathf.Abs(box.center.x - apex.x) > halfK * drop - box.width * 0.3f) continue;
                    if (LevelDecor.Put(root, rim.name, new Vector2(box.center.x, box.yMax - 0.08f), 4) is { } r)
                    { r.color = new Color(1f, 1f, 1f, 0.45f); r.transform.localScale = new Vector3(box.width * 0.7f / rim.bounds.size.x, 2.4f, 1f); }
                    break;
                }
        }

        static readonly Dictionary<Texture, Material> _coneMats = new();

        /// <summary>A wedge of light: a fan of rays from the lamp, each ending on the first top (stone or a board) it meets, so a board under the lamp
        /// throws a shadow that widens away from it. Every ray carries the whole drawn wedge from the lamp to its end, so wherever it ends it ends in
        /// the drawing's own halftone fall-off, as in the references; nothing is cut off hard.</summary>
        static Renderer Cone(Transform root, Level level, Sprite wedge, Vector2 apex, float sx, float sy)
        {
            var tex = wedge.texture; var rect = wedge.textureRect;
            float w = wedge.bounds.size.x * sx, h = wedge.bounds.size.y * sy;
            const int Rays = 28;
            // a ray landing on a top stops on its surface; one running into a wall from the side stops where it enters it; over a drop it goes on
            float Hit(float k, float max)
            {
                for (float d = 0.6f; d < max; d += 0.1f)
                {
                    float x = apex.x + k * d, y = apex.y - d; int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
                    bool board = level.ShelfAt(cx, cy) && !level.Rung(cx, cy);
                    if (!board && !level.Solid(cx, cy)) continue;
                    bool top = board || !level.Solid(cx, cy + 1);
                    return Mathf.Clamp(top ? apex.y - (cy + 1) : d, 0.3f, max);
                }
                return max;
            }
            var len = new float[Rays + 1];
            for (int i = 0; i <= Rays; i++) len[i] = Hit(Mathf.Lerp(-0.5f, 0.5f, i / (float)Rays) * w / h, h * 1.6f);
            for (int i = 1; i < Rays; i++) len[i] = Mathf.Min(len[i], Mathf.Max(len[i - 1], len[i + 1]));      // no lone ray slips past the end of a board
            float u0 = rect.xMin / tex.width, u1 = rect.xMax / tex.width, v0 = rect.yMin / tex.height, v1 = rect.yMax / tex.height;
            var v = new List<Vector3> { Vector3.zero }; var uv = new List<Vector2> { new Vector2((u0 + u1) * 0.5f, v1) }; var tri = new List<int>();
            for (int i = 0; i <= Rays; i++)
            {
                float f = i / (float)Rays, k = Mathf.Lerp(-0.5f, 0.5f, f) * w / h, t = len[i];
                v.Add(new Vector3(k * t, -t)); uv.Add(new Vector2(Mathf.Lerp(u0, u1, f), v0));      // the end of every ray is the bottom of the drawing
                if (i < Rays) { tri.Add(0); tri.Add(i + 2); tri.Add(i + 1); }
            }
            var m = new Mesh { name = "light" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            var col = new Color(_tint.r, _tint.g, _tint.b, Light); var cols = new Color[v.Count]; for (int i = 0; i < cols.Length; i++) cols[i] = col; m.colors = cols; m.RecalculateBounds();
            if (!_coneMats.TryGetValue(tex, out var mat) || !mat) _coneMats[tex] = mat = new Material(Shader.Find("Kitchen/Level")) { name = "light", mainTexture = tex };
            var go = new GameObject("light", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(root, false); go.transform.position = apex;
            go.GetComponent<MeshFilter>().sharedMesh = m;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.sortingOrder = -6;
            return r;
        }

        // ------------------------------------------------------------------ dressing

        /// <summary>The floor of a room gets its things: props standing against the wall (outlined, behind everyone), now and then a cluster of glowing mushrooms.</summary>
        static void Floor(Transform root, Level level, Level.Room r, string k, System.Random rng, List<Rect> taken)
        {
            var props = Content.Family(k + "_prop"); var glow = Content.Family(k + "_glow");
            if (props.Count == 0 && glow.Count == 0) return;
            var p = r.node.pos; var t = r.node.template;
            int glows = 0, last = -1; var used = new HashSet<int>();
            for (int y = p.y + 1; y < p.y + t.h - 1; y++)
            for (int x = p.x + 1; x < p.x + t.w - 1; x++)
            {
                if (level.Solid(x, y) || !level.Solid(x, y - 1)) continue;            // a floor cell: air on stone
                if (rng.NextDouble() > 0.26) continue;
                bool wallBy = level.Solid(x - 1, y) || level.Solid(x + 1, y);
                bool lit = glow.Count > 0 && glows < 4 && rng.NextDouble() < (wallBy ? 0.8 : 0.25);      // glowing clusters gather in the corners, as in the reference frame
                var list = lit ? glow : props; if (list.Count == 0) continue;
                int i = rng.Next(list.Count);
                if (!lit) { for (int tries = 0; tries < list.Count && used.Contains(i); tries++) i = (i + 1) % list.Count; if (used.Contains(i)) continue; }
                var s = list[i]; var sz = s.bounds.size * (lit ? GlowScale : PropScale);
                var box = new Rect(x + 0.5f - sz.x * 0.5f, y, sz.x, sz.y);
                if (!Fits(level, box) || taken.Exists(o => o.Overlaps(box))) continue;
                var put = LevelDecor.Put(root, s.name, new Vector2(box.center.x, y - 0.04f), 3, lit ? GlowScale : PropScale, rng.Next(2) == 0);
                if (put && !lit) Dressed.Add((box, put));
                if (put && !lit) { put.transform.rotation = Quaternion.Euler(0f, 0f, (float)rng.NextDouble() * 8f - 4f); put.color = Dressing; }      // nothing stands ruler-straight; a step toward the room's violet, so Tim keeps his colours
                if (lit) glows++;
                else { last = i; used.Add(i); }
                taken.Add(new Rect(box.x - 0.6f, box.y, box.width + 1.2f, box.height));
            }
        }

        /// <summary>Air all over the box, no board or ladder in it or right beside it, and stone under both of its bottom corners.</summary>
        static bool Fits(Level level, Rect b)
        {
            for (int x = Mathf.FloorToInt(b.xMin - 0.6f); x <= Mathf.FloorToInt(b.xMax + 0.6f); x++)
            for (int y = Mathf.FloorToInt(b.yMin); y <= Mathf.FloorToInt(b.yMax + 0.4f); y++)
                if (level.ShelfAt(x, y) || x >= Mathf.FloorToInt(b.xMin) && x <= Mathf.FloorToInt(b.xMax - 0.01f) && y <= Mathf.FloorToInt(b.yMax - 0.01f) && level.Solid(x, y)) return false;
            return level.Solid(Mathf.FloorToInt(b.xMin + 0.1f), Mathf.FloorToInt(b.yMin) - 1) && level.Solid(Mathf.FloorToInt(b.xMax - 0.1f), Mathf.FloorToInt(b.yMin) - 1);
        }

        /// <summary>A slab of stone on a narrow stem (the mushroom rooms) is dressed as a giant mushroom: a drawn cap over the slab, its middle on
        /// the walking surface, and a drawn stem over the pillar.</summary>
        static void Caps(Transform root, Level level, Level.Room r, string k, System.Random rng)
        {
            var caps = Content.Family(k + "_cap"); var stems = Content.Family(k + "_stem");
            if (caps.Count == 0) return;
            var p = r.node.pos; var t = r.node.template;
            for (int y = p.y + 2; y < p.y + t.h - 1; y++)
            for (int x = p.x; x < p.x + t.w; x++)
            {
                if (!level.Solid(x, y) || level.Solid(x, y + 1) || level.Solid(x - 1, y)) continue;
                int x1 = x; while (level.Solid(x1 + 1, y) && !level.Solid(x1 + 1, y + 1)) x1++;
                const int None = int.MinValue;      // world cells can be negative: "no stem yet" is not -1
                int w = x1 - x + 1, s0 = None, s1 = None; bool ok = w >= 4 && !level.Solid(x1 + 1, y);
                for (int c = x; c <= x1 && ok; c++)
                    if (level.Solid(c, y - 1)) { if (s0 == None) s0 = c; else if (s1 != c - 1) ok = false; s1 = c; }
                ok &= s0 != None;
                ok &= s0 > x && s1 < x1 && s1 - s0 < 3;
                if (ok)
                {
                    int bottom = y - 1; while (bottom > p.y && level.Solid(s0, bottom - 1) && !level.Solid(s0 - 1, bottom - 1) && !level.Solid(s1 + 1, bottom - 1)) bottom--;
                    // the stone's own corner stones around the slab and the pillar would poke out of the cap and the stem
                    var corners = root.Find("stone_corners");
                    if (corners) foreach (Transform cr in corners) { var cp = cr.position; if (cp.x > x - 1.2f && cp.x < x1 + 2.2f && cp.y > bottom + 1f && cp.y < y + 2.2f) cr.gameObject.SetActive(false); }      // the floor's corners at the foot stay: without them the floor strip has holes
                    var cap = caps[rng.Next(caps.Count)];
                    var c = LevelDecor.Put(root, cap.name, new Vector2(x + w * 0.5f, y + 1.22f), 3, 1f, rng.Next(2) == 0);      // a little over the walking line: the cap hides the slab's stone rim and the stem's top
                    if (c) c.transform.localScale = new Vector3((w + 0.7f) / cap.bounds.size.x * Mathf.Sign(c.transform.localScale.x), (w + 0.7f) / cap.bounds.size.x, 1f);
                    float hgt = y + 0.45f - bottom;
                    Sprite stem = null; foreach (var st0 in stems) if (!stem || Mathf.Abs(st0.bounds.size.y - hgt) < Mathf.Abs(stem.bounds.size.y - hgt)) stem = st0;
                    if (stem && LevelDecor.Put(root, stem.name, new Vector2((s0 + s1 + 1) * 0.5f, bottom + hgt * 0.5f), 2, 1f, rng.Next(2) == 0) is { } st)
                    {
                        // one piece from the foot up under the cap, wide enough to hide the pillar's own edges
                        float sw = Mathf.Max(stem.bounds.size.x, (s1 - s0 + 1) * 2.2f + 0.6f);      // the drawn stem is narrower than its picture
                        st.transform.localScale = new Vector3(Mathf.Sign(st.transform.localScale.x) * sw / stem.bounds.size.x, hgt / stem.bounds.size.y, 1f);
                        var tuft = Content.Spr(k + "_prop5");
                        if (tuft && tuft.name == k + "_prop5") { LevelDecor.Put(root, tuft.name, new Vector2(s0 - 0.6f, bottom - 0.04f), 3); LevelDecor.Put(root, tuft.name, new Vector2(s1 + 1.6f, bottom - 0.04f), 3, 0.8f, true); }
                    }
                }
                x = x1;
            }
        }

        /// <summary>Moss and jam dripping over the edges of floors here and there, roots hanging from vaults: the repeating stone gets marks of its own.</summary>
        static void Drips(Transform root, Level level, Level.Room r, string k, System.Random rng)
        {
            var drips = Content.Family(k + "_drip"); var roots = Content.Family(k + "_root");
            var p = r.node.pos; var t = r.node.template;
            for (int y = p.y; y < p.y + t.h; y++)
            for (int x = p.x; x < p.x + t.w; x++)
            {
                if (!level.Solid(x, y)) continue;
                if (drips.Count > 0 && !level.Solid(x, y + 1) && level.Solid(x - 1, y) && level.Solid(x + 1, y) && rng.NextDouble() < 0.1)
                { var s = drips[rng.Next(drips.Count)]; LevelDecor.Put(root, s.name, new Vector2(x + 0.5f, y + 1.1f), 1, 1f, rng.Next(2) == 0); x += 4 + rng.Next(4); continue; }      // marks at uneven distances
                if (roots.Count > 0 && !level.Solid(x, y - 1) && level.Solid(x - 1, y) && level.Solid(x + 1, y) && rng.NextDouble() < 0.07)
                { var s = roots[rng.Next(roots.Count)]; LevelDecor.Put(root, s.name, new Vector2(x + 0.5f, y + 0.15f), 1, 1f, rng.Next(2) == 0); x += 4 + rng.Next(4); }
            }
        }

        /// <summary>Odd stones, roots and a few kitchen tiles set into the thick of the stone: the repeating fill gets things of its own.</summary>
        static void Inserts(Transform root, Level level, Level.Room r, string k, System.Random rng)
        {
            var rocks = Content.Family(k + "_rock"); if (rocks.Count == 0) return;
            var p = r.node.pos; var t = r.node.template;
            for (int y = p.y; y < p.y + t.h; y += 2)
            for (int x = p.x; x < p.x + t.w; x += 2)
            {
                bool deep = true;
                for (int dy = -2; dy <= 2 && deep; dy++) for (int dx = -2; dx <= 2 && deep; dx++) deep = level.Solid(x + dx, y + dy);
                if (!deep || rng.NextDouble() > 0.12) continue;
                var s = rocks[rng.Next(rocks.Count)];
                var sr = LevelDecor.Put(root, s.name, new Vector2(x + 0.5f + (float)rng.NextDouble() - 0.5f, y + 0.5f), -1, 1f, rng.Next(2) == 0);
                if (sr) { sr.transform.rotation = Quaternion.Euler(0f, 0f, rng.Next(4) * 90f + (float)rng.NextDouble() * 10f - 5f); sr.color = new Color(1f, 1f, 1f, 0.6f); }
            }
        }

        /// <summary>A basket, a pot or a few mushrooms on a shelf by the wall, behind everyone: kitchen life on the boards too.</summary>
        static void OnShelves(Transform root, Level level, Level.Room r, string k, System.Random rng, List<Rect> taken)
        {
            var small = new List<Sprite>(); foreach (int i in new[] { 3, 4, 5, 6 }) if (Content.Spr(k + "_prop" + i) is { } s && s.name == k + "_prop" + i) small.Add(s);
            var sets = Content.Family(k + "_shelfset");
            if (small.Count == 0 && sets.Count == 0) return;
            var p = r.node.pos; var t = r.node.template;
            for (int y = p.y + 1; y < p.y + t.h - 2; y++)
            for (int x = p.x + 1; x < p.x + t.w - 1; x++)
            {
                if (!level.ShelfAt(x, y) || level.Rung(x, y) || level.ShelfAt(x - 1, y) || level.Solid(x, y + 1) || level.ShelfAt(x, y + 1)) continue;
                int x1 = x; while (level.ShelfAt(x1 + 1, y) && !level.Rung(x1 + 1, y)) x1++;      // a ladder's top rung is not part of the shelf
                bool wall = level.Solid(x - 1, y) || level.Solid(x1 + 1, y);
                if (x1 - x >= 2 && rng.NextDouble() < (wall ? 0.7 : 0.45))      // racks on legs get their jars too
                {
                    // jars and crockery on the shelves by the walls, as in the reference frame; now and then a single thing
                    var list = sets.Count > 0 && (small.Count == 0 || rng.NextDouble() < 0.7) ? sets : small;
                    var s = list[rng.Next(list.Count)];
                    if (s.bounds.size.x > x1 - x + 0.6f) { x = x1; continue; }
                    float at = rng.Next(2) == 0 ? x + 0.3f + s.bounds.size.x * 0.5f : x1 + 0.7f - s.bounds.size.x * 0.5f;
                    var box = new Rect(at - s.bounds.size.x * 0.5f, y + 1, s.bounds.size.x, s.bounds.size.y);
                    if (!taken.Exists(o => o.Overlaps(box)) && !level.Solid(Mathf.FloorToInt(at), y + 1) && !level.Solid(Mathf.FloorToInt(at), y + 2))
                    { if (LevelDecor.Put(root, s.name, new Vector2(at, y + 1.02f), 3, 1f, rng.Next(2) == 0) is { } put) put.color = Dressing; taken.Add(box); }
                }
                x = x1;
            }
        }

        /// <summary>The thick of the stone gets darker flat patches of irregular shape far from the air: the mass reads as deep, not as wallpaper.</summary>
        static void Deep(Transform root, Level level, Level.Room r, string k, System.Random rng)
        {
            var blobs = Content.Family(k + "_deep"); if (blobs.Count == 0) return;
            var p = r.node.pos; var t = r.node.template;
            for (int y = p.y + 1; y < p.y + t.h - 1; y += 3)
            for (int x = p.x + 1; x < p.x + t.w - 1; x += 3)
            {
                bool deep = true;
                for (int dy = -3; dy <= 3 && deep; dy++) for (int dx = -3; dx <= 3 && deep; dx++) deep = level.Solid(x + dx, y + dy);
                if (!deep || rng.NextDouble() > 0.55) continue;
                var s = blobs[rng.Next(blobs.Count)];
                if (LevelDecor.Put(root, s.name, new Vector2(x + 0.5f + (float)rng.NextDouble() - 0.5f, y + 0.5f), -1, 0.9f + (float)rng.NextDouble() * 0.5f, rng.Next(2) == 0) is { } sr)
                { sr.color = new Color(1f, 1f, 1f, 0.5f); sr.transform.rotation = Quaternion.Euler(0f, 0f, rng.Next(4) * 90f); }
            }
        }

        /// <summary>Cobwebs in the upper inside corners, on the back wall.</summary>
        static void Webs(Transform root, Level level, Level.Room r, string k, System.Random rng)
        {
            var webs = Content.Family(k + "_web"); if (webs.Count == 0) return;
            var p = r.node.pos; var t = r.node.template;
            for (int y = p.y + 2; y < p.y + t.h; y++)
            for (int x = p.x; x < p.x + t.w; x++)
            {
                if (level.Solid(x, y) || !level.Solid(x, y + 1) || level.Solid(x, y - 2)) continue;
                bool left = level.Solid(x - 1, y), right = level.Solid(x + 1, y);
                if (left == right || rng.NextDouble() > 0.5) continue;
                var s = webs[rng.Next(webs.Count)];
                LevelDecor.Put(root, s.name, new Vector2(left ? x + s.bounds.size.x * 0.5f : x + 1 - s.bounds.size.x * 0.5f, y + 1), -7, 1f, !left);
            }
        }

    }

    /// <summary>A lantern's cone burns while the lantern does: a lantern over a way already walked goes dark, and so does its light.</summary>
    [DefaultExecutionOrder(220)]
    public class Follow : MonoBehaviour
    {
        public SpriteRenderer lamp; Renderer _sr;
        void Awake() => _sr = GetComponent<Renderer>();
        void LateUpdate() { if (_sr) _sr.enabled = lamp && lamp.enabled && lamp.gameObject.activeInHierarchy && lamp.color.r > 0.6f; }
    }

    /// <summary>Backdrop panels kept around the camera: a layer moves by its share of the camera's travel and scales with the view, so a far
    /// layer barely moves and a near one slides; vertical travel shifts the layers a little and settles back.</summary>
    [DefaultExecutionOrder(200)]
    public class Backdrop : MonoBehaviour
    {
        class Layer { public List<Sprite> panels; public float par, lift, alpha, fade = 1f; public int seed, pick, was; public SpriteRenderer[] live, old; }       // live: the panels kept around the camera
        readonly List<Layer> _layers = new();
        float _ySmooth; bool _started;

        public void Add(List<Sprite> panels, float par, int order, int seed, float alpha, float lift)
        {
            var l = new Layer { panels = panels, par = par, lift = lift, seed = seed, alpha = alpha, live = new SpriteRenderer[3], old = new SpriteRenderer[3] };
            for (int i = 0; i < 6; i++)
            {
                var go = new GameObject("panel"); go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sharedMaterial = CombatWorld.I.spriteMaterial; sr.sortingOrder = order; sr.color = new Color(1f, 1f, 1f, alpha);
                if (i < 3) l.live[i] = sr; else { l.old[i - 3] = sr; sr.enabled = false; }
            }
            _layers.Add(l);
        }

        int _room = int.MinValue;

        /// <summary>The panels of a layer are each made to repeat with themselves, not with each other: a room shows one of them, the next room may fade to another.</summary>
        void Rooms()
        {
            int room = Level.I && Level.I.Current != null ? Level.I.Current.node.id : 0;
            if (room == _room) return;
            bool first = _room == int.MinValue; _room = room;
            foreach (var l in _layers)
            {
                int n = l.panels.Count; if (n < 2) continue;
                int p; unchecked { uint h = (uint)(room * 73856093) ^ (uint)(l.seed * 19349663); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; p = (int)(h % (uint)n); }
                if (p == l.pick) continue;
                l.was = l.pick; l.pick = p; l.fade = first ? 1f : 0f;
            }
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (!cam || _layers.Count == 0) return;
            float s = cam.orthographicSize, view = 2f * s, halfW = s * cam.aspect;
            Vector2 c = cam.transform.position;
            if (!_started) { _ySmooth = c.y; _started = true; }
            _ySmooth = Mathf.Lerp(_ySmooth, c.y, 1f - Mathf.Exp(-Time.unscaledDeltaTime / 1.6f));
            Rooms();
            foreach (var l in _layers)
            {
                var first = l.panels[0];
                float k = view * 1.25f / first.bounds.size.y, pw = first.bounds.size.x * k;
                float ox = c.x * (1f - l.par);
                float shift = Mathf.Clamp((_ySmooth - c.y) * l.par * 0.6f, -0.1f * view, 0.1f * view);
                float bottom = c.y - s - 0.12f * view + shift + l.lift * view;
                int i0 = Mathf.FloorToInt((c.x - halfW - ox) / pw);
                l.fade = Mathf.Min(1f, l.fade + Time.unscaledDeltaTime / 0.8f);
                for (int j = 0; j < 3; j++)
                {
                    int i = i0 + j;
                    for (int set = 0; set < 2; set++)
                    {
                        var sr = set == 0 ? l.live[j] : l.old[j];
                        if (set == 1 && l.fade >= 1f) { sr.enabled = false; continue; }
                        var sp = l.panels[set == 0 ? l.pick : l.was];
                        sr.enabled = true; sr.sprite = sp;
                        float kj = view * 1.25f / sp.bounds.size.y;
                        sr.transform.localScale = new Vector3(kj, kj, 1f);
                        sr.transform.position = new Vector3(ox + (i + 0.5f) * pw, bottom, 0f);      // bottom pivot; the left edge sits at ox + i * pw
                        sr.color = new Color(1f, 1f, 1f, l.alpha * (set == 0 ? l.fade : 1f - l.fade));
                    }
                }
            }
        }
    }

    /// <summary>Dark silhouettes in front of the play, under every danger: a band of them slides past faster than the world (rising ones along
    /// the bottom of the frame, hanging ones along the top). One is seen only near the sides of the frame, and only where it covers stone: over
    /// open air, where anyone can fight, it fades away.</summary>
    [DefaultExecutionOrder(210)]
    /// <summary>Dark silhouettes in the four corners of the frame, cut by its edges as in the references: they belong to the camera, not to the
    /// level. They slide a little faster than the world against the camera's travel; after a slide the next ones come and the old ones dissolve.</summary>
    public class Frame : MonoBehaviour
    {
        const int Order = 25;          // telegraphs are 26 and up
        const float Off = 0.4f, Fade = 5f;      // the share of a silhouette beyond the edge; how fast one dissolves (per second)
        const float Drift = 0.4f, Range = 6f;      // how much faster than the world they slide (parallax), over how far before the next takes over
        float _off; readonly float[] _offWas = new float[4];
        readonly SpriteRenderer[] _sr = new SpriteRenderer[8];      // two per corner: the one shown and the one leaving
        readonly int[] _pick = { -1, -1, -1, -1 };
        List<Sprite> _low, _high; Level _level; int _room = int.MinValue;

        public void Make(List<Sprite> low, List<Sprite> high, Level level)
        {
            _low = low; _high = high; _level = level;
            for (int i = 0; i < _sr.Length; i++)
            {
                var go = new GameObject("edge"); go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sharedMaterial = CombatWorld.I.spriteMaterial; sr.sortingOrder = Order; sr.enabled = false; _sr[i] = sr;
            }
        }

        static int Hash(int i) { unchecked { uint h = (uint)i * 2654435761u; h ^= h >> 15; h *= 0x2c1b3c6du; h ^= h >> 12; return (int)(h & 0x7fffffff); } }

        void LateUpdate()
        {
            var cam = Camera.main; if (!cam || _low == null) return;
            float s = cam.orthographicSize, view = 2f * s, halfW = s * cam.aspect, dt = Time.unscaledDeltaTime;
            Vector2 c = cam.transform.position;
            // the corner pieces are nearer than the play: they slide against the camera's travel; at the end of a slide the next one takes over
            float prev = _off, slide = -c.x * Drift / Range; int step = Mathf.FloorToInt(slide); _off = (slide - step - 0.5f) * Range;
            if (step != _room)
            {
                _room = step;
                for (int k = 0; k < 4; k++)
                {
                    var set = k < 2 ? _low : _high; if (set.Count == 0) continue;
                    int pick = Hash(step * 4 + k) % set.Count;
                    if (set.Count > 1) { int other = _pick[k ^ 1]; if (pick == other) pick = (pick + 1) % set.Count; }      // the two corners of a band differ
                    if (pick == _pick[k]) continue;
                    _pick[k] = pick;
                    (_sr[k], _sr[k + 4]) = (_sr[k + 4], _sr[k]); _offWas[k] = prev;      // the shown one leaves where it was, the spare one comes
                    var sr = _sr[k]; sr.sprite = set[pick]; sr.enabled = true; sr.color = new Color(1f, 1f, 1f, 0f);
                    sr.transform.localScale = new Vector3(Hash(step * 8 + k) % 2 == 0 ? 1f : -1f, 1f, 1f);
                }
            }
            for (int i = 0; i < 8; i++)
            {
                var sr = _sr[i]; if (!sr.enabled || !sr.sprite) continue;
                int k = i % 4; bool top = k >= 2, right = (k & 1) == 1;
                var sz = sr.sprite.bounds.size;
                float scale = Mathf.Min(view * (top ? 0.2f : 0.18f) / sz.y, halfW * 0.36f / sz.x), w = sz.x * scale;      // small enough to keep off the fight
                float x = (right ? c.x + halfW - w * (0.5f - Off) : c.x - halfW + w * (0.5f - Off)) + (i < 4 ? _off : _offWas[k]);
                float y = top ? c.y + s + 0.02f * view : c.y - s - 0.02f * view;
                sr.transform.position = new Vector3(x, y, 0f);
                sr.transform.localScale = new Vector3(Mathf.Sign(sr.transform.localScale.x) * scale, scale, 1f);
                float a = Mathf.MoveTowards(sr.color.a, i < 4 ? 1f : 0f, Fade * dt);
                sr.color = new Color(1f, 1f, 1f, a);
                if (i >= 4 && a <= 0f) sr.enabled = false;
            }
        }
    }

    /// <summary>Dust and spores floating in the air around the camera: they belong to the world, drift up and sway, and wrap around the view.</summary>
    [DefaultExecutionOrder(200)]
    public class Motes : MonoBehaviour
    {
        struct Mote { public SpriteRenderer sr; public Vector2 at; public float phase, rise, size; }
        Mote[] _m = new Mote[0];
        float _t; Level _level; Rect _area;       // an area (a beam of light) keeps its motes; without one they wrap around the view

        public void Make(List<Sprite> sprites, int seed, Level level, int count, Rect area)
        {
            if (sprites.Count == 0) return;
            var rng = new System.Random(seed); _level = level; _area = area;
            _m = new Mote[count];
            var cam = Camera.main; Vector2 c = area.width > 0f ? area.center : cam ? (Vector2)cam.transform.position : Vector2.zero;
            if (area.width > 0f) sprites = sprites.GetRange(0, 1);      // in a beam: spores only
            for (int i = 0; i < _m.Length; i++)
            {
                var go = new GameObject("mote"); go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sharedMaterial = CombatWorld.I.spriteMaterial; sr.sortingOrder = 6;
                sr.sprite = sprites[rng.Next(sprites.Count)];
                var span = area.width > 0f ? area.size : new Vector2(30f, 18f);
                _m[i] = new Mote { sr = sr, at = c + new Vector2(((float)rng.NextDouble() - 0.5f) * span.x, ((float)rng.NextDouble() - 0.5f) * span.y), phase = (float)rng.NextDouble() * 6.28f,
                                   rise = 0.12f + (float)rng.NextDouble() * 0.25f, size = 0.6f + (float)rng.NextDouble() * 0.7f };
            }
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (!cam) return;
            float dt = Time.unscaledDeltaTime; _t += dt;
            float s = cam.orthographicSize + 1f, hw = s * cam.aspect + 1f;
            Vector2 c = cam.transform.position;
            if (_area.width > 0f) { c = _area.center; hw = _area.width * 0.5f; s = _area.height * 0.5f; if (Mathf.Abs(c.x - cam.transform.position.x) > cam.orthographicSize * cam.aspect + hw + 1f) return; }
            for (int i = 0; i < _m.Length; i++)
            {
                ref var m = ref _m[i];
                m.at += new Vector2(Mathf.Sin(_t * 0.7f + m.phase) * 0.12f, m.rise) * dt;
                if (m.at.x < c.x - hw) m.at.x += 2f * hw; else if (m.at.x > c.x + hw) m.at.x -= 2f * hw;
                if (m.at.y < c.y - s) m.at.y += 2f * s; else if (m.at.y > c.y + s) m.at.y -= 2f * s;
                m.sr.transform.position = m.at;
                float a = 0.55f + 0.45f * Mathf.Sin(_t * 1.3f + m.phase * 2f);
                if (_level && _level.Solid(Mathf.FloorToInt(m.at.x), Mathf.FloorToInt(m.at.y))) a = 0f;      // nothing floats inside the stone
                m.sr.color = new Color(1f, 1f, 1f, a);
                m.sr.transform.localScale = Vector3.one * m.size;
            }
        }
    }
}
