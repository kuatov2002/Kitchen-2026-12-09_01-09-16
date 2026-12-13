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
        const float GlowScale = 1.4f, PropScale = 1.25f;      // light is drawn as a solid flat shape; on the wall it is see-through, like in the references

        /// <summary>Letters of a variant for a paired comparison (Tools/visual): set by the environment of a fly-through copy, empty in the game.</summary>
        public static readonly string Variant = System.Environment.GetEnvironmentVariable("KITCHEN_LOOK") ?? "";

        static readonly List<(Vector2 apex, float halfK, float len)> Cones = new();      // half width per unit of drop
        static readonly List<(Rect box, SpriteRenderer sr)> Dressed = new();

        public static bool Build(Transform root, Level level, BiomeData b)
        {
            Cones.Clear(); Dressed.Clear();
            string k = b.Skin;
            if (Content.Family(k + "_back0_").Count == 0) return false;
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
                    for (int c = Mathf.FloorToInt(top) - 1; c > top - 2.5f; c--) if (level.ShelfAt(x, c) || level.Solid(x, c)) goto skip;      // a board right under the lamp would leave a stub of a cone
                    bool stone = level.Solid(x, floor - 1);
                    float len = top - floor + (stone ? 2.5f : 0f);      // past the stone it lands on (hidden behind it), so beside a ledge it dissolves rather than stops
                    if (!wedge || len < 3f) goto skip;
                    var l = LevelDecor.Put(root, lamp.name, new Vector2(x + 0.5f, ceil - drop), 3, LampScale); if (!l) goto skip;
                    if (Content.Spr(k + "_halo") is { } bulb && bulb.name == k + "_halo" && LevelDecor.Put(root, bulb.name, new Vector2(x + 0.5f, ceil - drop - lampH * 0.62f), 2, 0.55f) is { } bh) bh.color = new Color(1f, 1f, 1f, 0.45f);      // the glass glows
                    if (drop > 0.05f && LevelDecor.Put(root, chain.name, new Vector2(x + 0.5f, ceil - drop * 0.5f), 3) is { } ch) { ch.drawMode = SpriteDrawMode.Tiled; ch.size = new Vector2(chain.bounds.size.x, drop + 0.1f); }
                    float s = len / wedge.bounds.size.y, sx = Mathf.Clamp(1.25f * len / wedge.bounds.size.x, 0.6f, 3f);      // about 65 degrees, as in the reference frame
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
                        for (int f = Mathf.FloorToInt(top) - 1; f >= floor; f--)
                        {
                            // every top inside the cone at this height (stone or a board, not a ladder) gets a flat light rim along its edge
                            float half = (top - f) / len * bw * 0.45f;      // the cone's half width at this height
                            bool Top(int c) => level.Solid(c, f - 1) && !level.Solid(c, f) || level.ShelfAt(c, f - 1) && !level.Rung(c, f - 1) && !level.ShelfAt(c, f);
                            for (int c = Mathf.FloorToInt(x + 0.5f - half); c <= Mathf.FloorToInt(x + 0.5f + half); c++)
                            {
                                if (!Top(c)) continue;
                                int a = c; while (c + 1 <= x + 0.5f + half && Top(c + 1)) c++;
                                float x0 = Mathf.Max(a, x + 0.5f - half), x1 = Mathf.Min(c + 1, x + 0.5f + half), wide = x1 - x0;
                                if (wide < 0.8f) continue;
                                if (LevelDecor.Put(root, pool.name, new Vector2((x0 + x1) * 0.5f, f + (level.Solid(a, f - 1) ? 0.12f : 0.06f)), 3) is { } pl)
                                { pl.color = new Color(1f, 1f, 1f, 0.4f); pl.transform.localScale = new Vector3(wide / pool.bounds.size.x, 3.2f, 1f); }
                            }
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

        /// <summary>A wedge of light as one picture with its own outline: a fan of rays from the lamp, each ending on the first top (stone or a board)
        /// it meets, so a board under the lamp throws a shadow that widens away from it. The geometry is the drawn wedge's own pixels (no seams).</summary>
        static SpriteRenderer Cone(Transform root, Level level, Sprite wedge, Vector2 apex, float sx, float sy)
        {
            var tex = wedge.texture; var rect = wedge.textureRect; float ppu = wedge.pixelsPerUnit;
            float w = wedge.bounds.size.x * sx, h = wedge.bounds.size.y * sy;
            const int Rays = 28;
            var pts = new Vector2[Rays + 2]; var tri = new ushort[Rays * 3];
            Vector2 Px(float dx, float dy) => new Vector2(Mathf.Clamp(rect.width * 0.5f + dx / w * rect.width, 0f, rect.width), Mathf.Clamp(rect.height + dy / h * rect.height, 0f, rect.height));
            pts[0] = Px(0f, 0f);
            for (int i = 0; i <= Rays; i++)
            {
                float k = Mathf.Lerp(-0.5f, 0.5f, i / (float)Rays) * w / h;      // the ray's run per unit of drop
                float t = h;
                for (float d = 0.6f; d < h; d += 0.1f)
                {
                    float x = apex.x + k * d, y = apex.y - d; int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
                    if (level.Solid(cx, cy) || level.ShelfAt(cx, cy) && !level.Rung(cx, cy)) { t = Mathf.Min(h, apex.y - (cy + 1)); break; }
                }
                pts[i + 1] = Px(k * t, -t);
                if (i < Rays) { tri[i * 3] = 0; tri[i * 3 + 1] = (ushort)(i + 1); tri[i * 3 + 2] = (ushort)(i + 2); }
            }
            var sp = Sprite.Create(tex, rect, new Vector2(0.5f, 1f), ppu, 0, SpriteMeshType.FullRect);
            sp.OverrideGeometry(pts, tri);
            var go = new GameObject("light"); go.transform.SetParent(root, false); go.transform.position = apex; go.transform.localScale = new Vector3(sx, sy, 1f);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sharedMaterial = CombatWorld.I.spriteMaterial; sr.sortingOrder = -6; sr.color = new Color(1f, 1f, 1f, Light);
            return sr;
        }

        // ------------------------------------------------------------------ dressing

        /// <summary>The floor of a room gets its things: props standing against the wall (outlined, behind everyone), now and then a cluster of glowing mushrooms.</summary>
        static void Floor(Transform root, Level level, Level.Room r, string k, System.Random rng, List<Rect> taken)
        {
            var props = Content.Family(k + "_prop"); var glow = Content.Family(k + "_glow"); var pools = Content.Spr(k + "_halo") is { } hp && hp.name == k + "_halo" ? new List<Sprite> { hp } : new List<Sprite>();
            if (props.Count == 0 && glow.Count == 0) return;
            var p = r.node.pos; var t = r.node.template;
            int glows = 0, last = -1; var used = new HashSet<int>();
            for (int y = p.y + 1; y < p.y + t.h - 1; y++)
            for (int x = p.x + 1; x < p.x + t.w - 1; x++)
            {
                if (level.Solid(x, y) || !level.Solid(x, y - 1)) continue;            // a floor cell: air on stone
                if (rng.NextDouble() > 0.26) continue;
                bool wallBy = level.Solid(x - 1, y) || level.Solid(x + 1, y);
                bool lit = glow.Count > 0 && glows < 3 && rng.NextDouble() < (wallBy ? 0.7 : 0.15);      // glowing clusters gather in the corners, as in the reference frame
                var list = lit ? glow : props; if (list.Count == 0) continue;
                int i = rng.Next(list.Count);
                if (!lit) { for (int tries = 0; tries < list.Count && used.Contains(i); tries++) i = (i + 1) % list.Count; if (used.Contains(i)) continue; }
                var s = list[i]; var sz = s.bounds.size * (lit ? GlowScale : PropScale);
                var box = new Rect(x + 0.5f - sz.x * 0.5f, y, sz.x, sz.y);
                if (!Fits(level, box) || taken.Exists(o => o.Overlaps(box))) continue;
                var put = LevelDecor.Put(root, s.name, new Vector2(box.center.x, y - 0.04f), 3, lit ? GlowScale : PropScale, rng.Next(2) == 0);
                if (put && !lit) Dressed.Add((box, put));
                if (put && !lit) { put.transform.rotation = Quaternion.Euler(0f, 0f, (float)rng.NextDouble() * 8f - 4f); put.color = Dressing; }      // nothing stands ruler-straight; a step toward the room's violet, so Tim keeps his colours
                if (lit) { glows++; if (pools.Count > 0 && LevelDecor.Put(root, pools[rng.Next(pools.Count)].name, new Vector2(box.center.x, y + sz.y * 0.5f), -6, GlowScale) is { } hl) hl.color = new Color(1f, 1f, 1f, 0.3f); }      // a soft halftone glow behind the cluster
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
                int x1 = x; while (level.ShelfAt(x1 + 1, y)) x1++;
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
        public SpriteRenderer lamp; SpriteRenderer _sr;
        void Awake() => _sr = GetComponent<SpriteRenderer>();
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
    public class Frame : MonoBehaviour
    {
        const int Order = 25;          // telegraphs are 26 and up
        const float Spacing = 8.5f, Speed = 1.4f;
        readonly SpriteRenderer[] _sr = new SpriteRenderer[12];
        readonly Dictionary<int, float> _alpha = new();
        List<Sprite> _low, _high; Level _level;

        public void Make(List<Sprite> low, List<Sprite> high, Level level)
        {
            _low = low; _high = high; _level = level;
            for (int i = 0; i < _sr.Length; i++)
            {
                var go = new GameObject("edge"); go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sharedMaterial = CombatWorld.I.spriteMaterial; sr.sortingOrder = Order; _sr[i] = sr;
            }
        }

        static int Hash(int i) { unchecked { uint h = (uint)i * 2654435761u; h ^= h >> 15; h *= 0x2c1b3c6du; h ^= h >> 12; return (int)(h & 0x7fffffff); } }

        /// <summary>The share of open air under a box: 0 all stone, 1 all air.</summary>
        float Air(float x0, float x1, float y0, float y1)
        {
            if (!_level) return 0f;
            int n = 0, air = 0;
            for (int a = 0; a < 6; a++) for (int b = 0; b < 4; b++)
            {
                float x = Mathf.Lerp(x0, x1, (a + 0.5f) / 6f), y = Mathf.Lerp(y0, y1, (b + 0.5f) / 4f);
                n++; if (!_level.Solid(Mathf.FloorToInt(x), Mathf.FloorToInt(y))) air++;
            }
            return air / (float)n;
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (!cam || _low == null) return;
            float s = cam.orthographicSize, view = 2f * s, halfW = s * cam.aspect, dt = Time.unscaledDeltaTime;
            Vector2 c = cam.transform.position;
            for (int band = 0; band < 2; band++)
            {
                var set = band == 0 ? _low : _high; bool top = band == 1;
                float track = c.x * Speed + band * Spacing * 0.5f;
                int i0 = Mathf.FloorToInt((track - halfW * 1.3f) / Spacing);
                for (int j = 0; j < 6; j++)
                {
                    var sr = _sr[band * 6 + j];
                    if (set.Count == 0) { sr.enabled = false; continue; }
                    int i = i0 + j, h = Hash(i * 2 + band);
                    var sp = set[h % set.Count]; var sz = sp.bounds.size;
                    float u = i * Spacing - track, x = c.x + u;      // its place against the middle of the frame
                    float scale = Mathf.Min(view * (top ? 0.24f : 0.26f) / sz.y, halfW * 0.42f / sz.x), w = sz.x * scale, hgt = sz.y * scale;
                    float y = top ? c.y + s + 0.02f * view : c.y - s - 0.02f * view;
                    sr.sprite = sp; sr.enabled = true;
                    sr.transform.position = new Vector3(x, y, 0f);
                    sr.transform.localScale = new Vector3((h & 1) == 0 ? scale : -scale, scale, 1f);
                    // whole or not at all: only near a side of the frame and only over stone (a half-seen one looks like a ghost)
                    float air = top ? Air(x - w * 0.45f, x + w * 0.45f, y - hgt * 0.9f, y - 0.1f) : Air(x - w * 0.48f, x + w * 0.48f, y + 0.1f, y + hgt * 1.05f);
                    _alpha.TryGetValue(i * 2 + band, out float a);
                    float side = Mathf.Abs(u) / halfW, room = top ? 0.25f : 0.05f;      // a rising one never reaches the floor line      // hanging ones may cover a little air at the very top of the frame
                    float want = a > 0.5f ? (side > 0.45f && air < room + 0.15f ? 1f : 0f) : (side > 0.58f && air < room ? 1f : 0f);      // hysteresis: no flicker
                    if (top && side > 0.72f && !LevelLook.Variant.Contains('t')) want = 1f;      // the very top corners are always framed, as in the references: the fight keeps to the middle band
                    a = want; _alpha[i * 2 + band] = a;      // whole or not at all: a half-faded one reads as a ghost
                    sr.color = new Color(1f, 1f, 1f, a);
                }
            }
            if (_alpha.Count > 400) _alpha.Clear();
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
