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
        const float Light = 0.3f;      // light is drawn as a solid flat shape; on the wall it is see-through, like in the references

        public static bool Build(Transform root, Level level, BiomeData b)
        {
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
                Front(root, level, r, k, rng);
            }
            var air = new GameObject("air").AddComponent<Motes>(); air.transform.SetParent(root, false);
            air.Make(Content.Family(k + "_mote"), level.Layout.seed);
            return true;
        }

        // ------------------------------------------------------------------ backdrop

        /// <summary>Layers "&lt;skin&gt;_back&lt;n&gt;_&lt;v&gt;": n = 0 is the farthest, every panel v of a layer shares its left and right edges with the others,
        /// so they follow each other in any order. Haze is a layer of its own.</summary>
        static void Backdrop(Transform root, string k, int seed)
        {
            var go = new GameObject("backdrop"); go.transform.SetParent(root, false);
            var bd = go.AddComponent<Backdrop>();
            int n = 0; while (Content.Family(k + "_back" + n + "_").Count > 0) n++;
            for (int i = 0; i < n; i++)
            {
                var panels = Content.Family(k + "_back" + i + "_");
                float t = n == 1 ? 0f : i / (n - 1f);
                bd.Add(panels, Mathf.Lerp(0.05f, 0.38f, t * t), -40 + i, seed + i * 977);
            }
        }

        // ------------------------------------------------------------------ light

        /// <summary>Lanterns hang from the vault where there is room below; each throws a flat wedge of light on the back wall and a pool where it lands.</summary>
        static void Lamps(Transform root, Level level, Level.Room r, string k, System.Random rng, List<Rect> taken)
        {
            var lamp = Content.Spr(k + "_lamp"); var wedge = Content.Spr(k + "_light"); var pool = Content.Spr(k + "_pool");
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
                for (int c = ceil - 1; c > ceil - 3; c--) if (level.ShelfAt(x, c)) goto skip;
                {
                    var at = new Vector2(x + 0.5f, ceil);
                    var l = LevelDecor.Put(root, lamp.name, at, 3); if (!l) continue;
                    int floor = ceil - 2; while (floor > y && !level.Solid(x, floor - 1) && !level.ShelfAt(x, floor - 1)) floor--;
                    float lampH = lamp.bounds.size.y, top = ceil - lampH * 0.8f, len = top - floor;
                    if (wedge && len > 1.5f)
                    {
                        var w = LevelDecor.Put(root, wedge.name, new Vector2(x + 0.5f, top), -6);
                        float s = len / wedge.bounds.size.y; w.transform.localScale = new Vector3(Mathf.Clamp(s, 0.7f, 1.3f), s, 1f);
                        w.color = new Color(1f, 1f, 1f, Light);
                    }
                    if (pool && LevelDecor.Put(root, pool.name, new Vector2(x + 0.5f, floor), 3) is { } pl) pl.color = new Color(1f, 1f, 1f, Light * 1.3f);
                    taken.Add(new Rect(x - 1f, floor, 2f, ceil - floor));
                    next = x + 9f + (float)rng.NextDouble() * 6f;
                }
                skip:;
            }
        }

        // ------------------------------------------------------------------ dressing

        /// <summary>The floor of a room gets its things: props standing against the wall (outlined, behind everyone), now and then a cluster of glowing mushrooms.</summary>
        static void Floor(Transform root, Level level, Level.Room r, string k, System.Random rng, List<Rect> taken)
        {
            var props = Content.Family(k + "_prop"); var glow = Content.Family(k + "_glow"); var halo = Content.Spr(k + "_halo");
            if (props.Count == 0 && glow.Count == 0) return;
            var p = r.node.pos; var t = r.node.template;
            int glows = 0, last = -1;
            for (int y = p.y + 1; y < p.y + t.h - 1; y++)
            for (int x = p.x + 1; x < p.x + t.w - 1; x++)
            {
                if (level.Solid(x, y) || !level.Solid(x, y - 1)) continue;            // a floor cell: air on stone
                if (rng.NextDouble() > 0.16) continue;
                bool lit = glow.Count > 0 && glows < 2 && rng.NextDouble() < 0.3;
                var list = lit ? glow : props; if (list.Count == 0) continue;
                int i = rng.Next(list.Count); if (!lit && i == last && list.Count > 1) i = (i + 1) % list.Count;
                var s = list[i]; var sz = s.bounds.size;
                var box = new Rect(x + 0.5f - sz.x * 0.5f, y, sz.x, sz.y);
                if (!Fits(level, box) || taken.Exists(o => o.Overlaps(box))) continue;
                LevelDecor.Put(root, s.name, new Vector2(box.center.x, y - 0.04f), 3, 1f, rng.Next(2) == 0);
                if (lit) { glows++; if (halo && LevelDecor.Put(root, halo.name, new Vector2(box.center.x, y + sz.y * 0.45f), -6) is { } hl) hl.color = new Color(1f, 1f, 1f, Light * 1.4f); }
                else last = i;
                taken.Add(new Rect(box.x - 0.6f, box.y, box.width + 1.2f, box.height));
            }
        }

        /// <summary>Air all over the box, and stone under both of its bottom corners.</summary>
        static bool Fits(Level level, Rect b)
        {
            for (int x = Mathf.FloorToInt(b.xMin); x <= Mathf.FloorToInt(b.xMax - 0.01f); x++)
            for (int y = Mathf.FloorToInt(b.yMin); y <= Mathf.FloorToInt(b.yMax - 0.01f); y++)
                if (level.Solid(x, y)) return false;
            return level.Solid(Mathf.FloorToInt(b.xMin + 0.1f), Mathf.FloorToInt(b.yMin) - 1) && level.Solid(Mathf.FloorToInt(b.xMax - 0.1f), Mathf.FloorToInt(b.yMin) - 1);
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

        // ------------------------------------------------------------------ foreground

        /// <summary>Dark silhouettes in front of everything, but only over thick stone: rising from the floor's stone, hanging from the vault's.
        /// They lag the other way (move faster than the play), never farther than keeps them over the stone.</summary>
        static void Front(Transform root, Level level, Level.Room r, string k, System.Random rng)
        {
            var low = Content.Family(k + "_fg_low"); var high = Content.Family(k + "_fg_high");
            if (low.Count == 0 && high.Count == 0) return;
            var p = r.node.pos; var t = r.node.template;
            float next = p.x + (float)rng.NextDouble() * 6f, nextH = p.x + (float)rng.NextDouble() * 8f;
            for (int x = p.x + 1; x < p.x + t.w - 1; x++)
            {
                // the room's own floor: the first air above its bottom stone; the silhouette stands in that stone, its top half a unit under the surface
                if (low.Count > 0 && x >= next)
                {
                    int y = p.y; while (y < p.y + t.h && level.Solid(x, y)) y++;
                    var s = low[rng.Next(low.Count)]; var sz = s.bounds.size;
                    if (Deep(level, x + 0.5f - sz.x * 0.5f, x + 0.5f + sz.x * 0.5f, y - 1, -1, Mathf.CeilToInt(sz.y + 0.6f)))
                    {
                        Fg(root, s, new Vector2(x + 0.5f, y - 0.55f - sz.y), rng.Next(2) == 0);      // bottom pivot
                        next = x + 7f + (float)rng.NextDouble() * 9f;
                    }
                }
                // the vault: the silhouette hangs in its stone, its lowest point half a unit over the underside
                if (high.Count > 0 && x >= nextH)
                {
                    int y = p.y + t.h - 1; while (y > p.y && level.Solid(x, y)) y--;
                    var s = high[rng.Next(high.Count)]; var sz = s.bounds.size;
                    if (Deep(level, x + 0.5f - sz.x * 0.5f, x + 0.5f + sz.x * 0.5f, y + 1, 1, Mathf.CeilToInt(sz.y + 0.6f)))
                    {
                        Fg(root, s, new Vector2(x + 0.5f, y + 1.55f + sz.y), rng.Next(2) == 0);      // top pivot
                        nextH = x + 8f + (float)rng.NextDouble() * 10f;
                    }
                }
            }
        }

        /// <summary>Stone in every column of [x0, x1] for n cells from row y going by step.</summary>
        static bool Deep(Level level, float x0, float x1, int y, int step, int n)
        {
            for (int x = Mathf.FloorToInt(x0) - 1; x <= Mathf.FloorToInt(x1) + 1; x++)
                for (int i = 0; i < n; i++) if (!level.Solid(x, y + i * step)) return false;
            return true;
        }

        static void Fg(Transform root, Sprite s, Vector2 at, bool flip)
        {
            var sr = LevelDecor.Put(root, s.name, at, 40, 1f, flip);
            if (sr) sr.gameObject.AddComponent<Foreground>().anchor = at;
        }
    }

    /// <summary>Backdrop panels kept around the camera: a layer moves by its share of the camera's travel and scales with the view, so a far
    /// layer barely moves and a near one slides; vertical travel shifts the layers a little and settles back.</summary>
    [DefaultExecutionOrder(200)]
    public class Backdrop : MonoBehaviour
    {
        class Layer { public List<Sprite> panels; public float par; public int seed; public SpriteRenderer[] live; }
        readonly List<Layer> _layers = new();
        float _ySmooth; bool _started;

        public void Add(List<Sprite> panels, float par, int order, int seed)
        {
            var l = new Layer { panels = panels, par = par, seed = seed, live = new SpriteRenderer[3] };
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject("panel"); go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sharedMaterial = CombatWorld.I.spriteMaterial; sr.sortingOrder = order; l.live[i] = sr;
            }
            _layers.Add(l);
        }

        int Pick(Layer l, int i)
        {
            int n = l.panels.Count; if (n == 1) return 0;
            int H(int j) { unchecked { uint h = (uint)(j * 73856093) ^ (uint)(l.seed * 19349663); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (int)(h % (uint)n); } }
            int a = H(i); return a == H(i - 1) ? (a + 1) % n : a;
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (!cam || _layers.Count == 0) return;
            float s = cam.orthographicSize, view = 2f * s, halfW = s * cam.aspect;
            Vector2 c = cam.transform.position;
            if (!_started) { _ySmooth = c.y; _started = true; }
            _ySmooth = Mathf.Lerp(_ySmooth, c.y, 1f - Mathf.Exp(-Time.unscaledDeltaTime / 1.6f));
            foreach (var l in _layers)
            {
                var first = l.panels[0];
                float k = view * 1.25f / first.bounds.size.y, pw = first.bounds.size.x * k;
                float ox = c.x * (1f - l.par);
                float shift = Mathf.Clamp((_ySmooth - c.y) * l.par * 0.6f, -0.1f * view, 0.1f * view);
                float bottom = c.y - s - 0.12f * view + shift;
                int i0 = Mathf.FloorToInt((c.x - halfW - ox) / pw);
                for (int j = 0; j < l.live.Length; j++)
                {
                    int i = i0 + j; var sr = l.live[j];
                    var sp = l.panels[Pick(l, i)];
                    sr.sprite = sp;
                    float kj = view * 1.25f / sp.bounds.size.y;
                    sr.transform.localScale = new Vector3(kj, kj, 1f);
                    // panels have a bottom pivot; their left edge sits at ox + i * pw
                    sr.transform.position = new Vector3(ox + (i + 0.5f) * pw, bottom, 0f);
                }
            }
        }
    }

    /// <summary>A silhouette in front of the play: it slides against the camera's travel, at most a unit, so it never leaves the stone it covers.</summary>
    [DefaultExecutionOrder(200)]
    public class Foreground : MonoBehaviour
    {
        public Vector2 anchor;
        void LateUpdate()
        {
            var cam = Camera.main; if (!cam) return;
            transform.position = new Vector3(anchor.x + Mathf.Clamp((anchor.x - cam.transform.position.x) * 0.12f, -1f, 1f), anchor.y, 0f);
        }
    }

    /// <summary>Dust and spores floating in the air around the camera: they belong to the world, drift up and sway, and wrap around the view.</summary>
    [DefaultExecutionOrder(200)]
    public class Motes : MonoBehaviour
    {
        struct Mote { public SpriteRenderer sr; public Vector2 at; public float phase, rise, size; }
        Mote[] _m = new Mote[0];
        float _t;

        public void Make(List<Sprite> sprites, int seed)
        {
            if (sprites.Count == 0) return;
            var rng = new System.Random(seed);
            _m = new Mote[46];
            var cam = Camera.main; Vector2 c = cam ? (Vector2)cam.transform.position : Vector2.zero;
            for (int i = 0; i < _m.Length; i++)
            {
                var go = new GameObject("mote"); go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sharedMaterial = CombatWorld.I.spriteMaterial; sr.sortingOrder = 6;
                sr.sprite = sprites[rng.Next(sprites.Count)];
                _m[i] = new Mote { sr = sr, at = c + new Vector2((float)rng.NextDouble() * 30f - 15f, (float)rng.NextDouble() * 18f - 9f), phase = (float)rng.NextDouble() * 6.28f,
                                   rise = 0.12f + (float)rng.NextDouble() * 0.25f, size = 0.6f + (float)rng.NextDouble() * 0.7f };
            }
        }

        void LateUpdate()
        {
            var cam = Camera.main; if (!cam) return;
            float dt = Time.unscaledDeltaTime; _t += dt;
            float s = cam.orthographicSize + 1f, hw = s * cam.aspect + 1f;
            Vector2 c = cam.transform.position;
            for (int i = 0; i < _m.Length; i++)
            {
                ref var m = ref _m[i];
                m.at += new Vector2(Mathf.Sin(_t * 0.7f + m.phase) * 0.12f, m.rise) * dt;
                if (m.at.x < c.x - hw) m.at.x += 2f * hw; else if (m.at.x > c.x + hw) m.at.x -= 2f * hw;
                if (m.at.y < c.y - s) m.at.y += 2f * s; else if (m.at.y > c.y + s) m.at.y -= 2f * s;
                m.sr.transform.position = m.at;
                float a = 0.55f + 0.45f * Mathf.Sin(_t * 1.3f + m.phase * 2f);
                m.sr.color = new Color(1f, 1f, 1f, a);
                m.sr.transform.localScale = Vector3.one * m.size;
            }
        }
    }
}
