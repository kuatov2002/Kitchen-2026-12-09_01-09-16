using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Draws the stone of a biome as one mesh with world-aligned texture coordinates, so the masonry runs through rooms
    /// without seams, with one ink contour along every edge.</summary>
    public static class LevelMesh
    {
        const float TexUnits = 5.12f;      // one repeat of a 1024 px texture at 200 px per unit
        const float Trim = 0.14f;          // how far the mossy edge hangs over into the air

        public static void Build(Transform root, char[] grid, int w, int h, Vector2Int origin, BiomeData biome, Shader shader)
        {
            bool Stone(int x, int y) => x < 0 || y < 0 || x >= w || y >= h || RoomTemplate.IsSolid(grid[y * w + x]);
            // distance of every stone cell to the open air (chessboard), only as far as it matters
            const int Far = 7;
            var dist = new int[w * h];
            var q = new Queue<int>();
            for (int i = 0; i < dist.Length; i++) { if (RoomTemplate.IsSolid(grid[i])) dist[i] = Far + 1; else q.Enqueue(i); }
            while (q.Count > 0)
            {
                int i = q.Dequeue(), x = i % w, y = i / w, d = dist[i] + 1;
                if (d > Far) continue;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int n = ny * w + nx;
                    if (dist[n] > d) { dist[n] = d; q.Enqueue(n); }
                }
            }
            // a skin with a drawn tileset: the fill everywhere, the rim of stones from the tiles (dual grid: a tile on every corner between four cells)
            if (Content.Tex(biome.Skin + "_tiles") is { } tiles && !LevelLook.Variant.Contains('o'))
            {
                var whole = new Quads(); var sets = new List<Quads> { new Quads() }; var mats = new List<Material> { Mat(shader, biome.Skin + "_tiles", Color.clear) };
                if (Content.Tex(biome.Skin + "_tiles1")) { sets.Add(new Quads()); mats.Add(Mat(shader, biome.Skin + "_tiles1", Color.clear)); }
                float fu = U("_fill"); const float In = 0.5f / 800f; var deep = new Color(0.8f, 0.78f, 0.84f);      // the cut through the stone a step darker than the near backdrop: play and backdrop part; In: half a texel in from a tile border, no bleeding
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                    if (Stone(x, y)) { float X = x + origin.x, Y = y + origin.y; whole.Add(X, Y, X + 1, Y + 1, X / fu, Y / fu, (X + 1) / fu, (Y + 1) / fu, deep, deep, deep, deep); }
                for (int cy = 0; cy <= h; cy++)
                for (int cx = 0; cx <= w; cx++)
                {
                    int i = (Stone(cx - 1, cy) ? 8 : 0) + (Stone(cx, cy) ? 4 : 0) + (Stone(cx - 1, cy - 1) ? 2 : 0) + (Stone(cx, cy - 1) ? 1 : 0);
                    if (i == 0 || i == 15) continue;
                    float X = cx + origin.x, Y = cy + origin.y, u0 = (i % 4) * 0.25f + In, v1 = 1f - (i / 4) * 0.25f - In;
                    sets[(int)((uint)((cx + origin.x) * 73856093 ^ (cy + origin.y) * 19349663) % (uint)sets.Count)].Add(X - 0.5f, Y - 0.5f, X + 0.5f, Y + 0.5f, u0, v1 - 0.25f + 2f * In, u0 + 0.25f - 2f * In, v1);
                }
                whole.Make(root, "stone", Mat(shader, biome.Skin + "_fill", biome.dark), -2);
                for (int k = 0; k < sets.Count; k++) sets[k].Make(root, "stone_rim" + k, mats[k], 0);
                return;
            }
            // a skin drawn with its own outline (the new art direction) brings its corners, and the strips are as tall as they are drawn
            bool drawn = Content.Spr(biome.Skin + "_corner_t") is { } ct && ct.name == biome.Skin + "_corner_t";
            float U(string n) { var t = Content.Tex(biome.Skin + n); return t ? t.width / 200f : TexUnits; }
            float H(string n, float old) { var t = Content.Tex(biome.Skin + n); return drawn && t ? t.height / 200f : old; }
            float fillU = U("_fill"), topU = U("_top"), sideU = U("_side"), underU = U("_under");
            float topH = H("_top", 0.64f), sideH = H("_side", 0.5f), underH = H("_under", 0.64f);
            float topUp = drawn ? Mathf.Min(topH * 0.22f, 0.18f) : Trim * 0.5f;     // how far the top strip stands over the walking line: its outline and rim, no more
            // one even tone, a step darker than the trims and the footholds: any shading toward the dark reads as a vignette
            var stone = drawn ? Color.white : new Color(0.78f, 0.76f, 0.8f);
            var fill = new Quads();
            var top = new Quads(); var side = new Quads(); var under = new Quads();
            // the masonry shows along the play field; deep in the rock it sinks into the dark of the back wall (the field reads as a band, as in the refs)
            var depth = new int[w * h]; for (int i = 0; i < depth.Length; i++) depth[i] = 9;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (!Stone(x, y)) depth[y * w + x] = 0;
            for (int pass = 1; pass <= 3; pass++)
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                    if (depth[y * w + x] == 9 && ((x > 0 && depth[y * w + x - 1] == pass - 1) || (x < w - 1 && depth[y * w + x + 1] == pass - 1) || (y > 0 && depth[(y - 1) * w + x] == pass - 1) || (y < h - 1 && depth[(y + 1) * w + x] == pass - 1))) depth[y * w + x] = pass;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!Stone(x, y)) continue;
                float X = x + origin.x, Y = y + origin.y;
                int d = depth[y * w + x]; var c = d <= 2 ? stone : d == 3 ? stone * 0.62f : stone * 0.4f; c.a = 1f;
                fill.Add(X, Y, X + 1, Y + 1, X / fillU, Y / fillU, (X + 1) / fillU, (Y + 1) / fillU, c, c, c, c);
                // edges: strips laid over the stone, hanging a little into the air
                if (drawn)
                {
                    // the drawn strips: the outline is on their air side, everything else lies over the stone
                    if (!Stone(x, y + 1)) top.Add(X, Y + 1 + topUp - topH, X + 1, Y + 1 + topUp, X / topU, 0f, (X + 1) / topU, 1f);
                    if (!Stone(x, y - 1)) under.Add(X, Y - underH * 0.12f, X + 1, Y - underH * 0.12f + underH, X / underU, 0f, (X + 1) / underU, 1f);
                    if (!Stone(x + 1, y)) side.AddTurned(X + 1 + sideH * 0.12f - sideH, Y, X + 1 + sideH * 0.12f, Y + 1, Y / sideU, (Y + 1) / sideU, false);
                    if (!Stone(x - 1, y)) side.AddTurned(X - sideH * 0.12f, Y, X - sideH * 0.12f + sideH, Y + 1, Y / sideU, (Y + 1) / sideU, true);
                    continue;
                }
                if (!Stone(x, y + 1)) top.Add(X, Y + 1 - 0.64f + Trim * 0.5f, X + 1, Y + 1 + Trim * 0.5f, X / TexUnits, 0f, (X + 1) / TexUnits, 1f);
                if (!Stone(x, y - 1)) under.Add(X, Y, X + 1, Y + 0.48f, X / TexUnits, 0.24f, (X + 1) / TexUnits, 1f);      // without the moss that hangs below: it spoils the contour
                if (!Stone(x + 1, y)) side.AddTurned(X + 1 - 0.36f, Y, X + 1 + Trim * 0.4f, Y + 1, Y / TexUnits, (Y + 1) / TexUnits, false);
                if (!Stone(x - 1, y)) side.AddTurned(X - Trim * 0.4f, Y, X + 0.36f, Y + 1, Y / TexUnits, (Y + 1) / TexUnits, true);
            }
            if (drawn)
            {
                fill.Make(root, "stone", Mat(shader, biome.Skin + "_fill", biome.dark), -2);
                side.Make(root, "stone_side", Mat(shader, biome.Skin + "_side", Color.clear), -1);
                under.Make(root, "stone_under", Mat(shader, biome.Skin + "_under", Color.clear), -1);
                top.Make(root, "stone_top", Mat(shader, biome.Skin + "_top", Color.clear), 0);
                Corners(root, Stone, w, h, origin, biome.Skin);
                return;
            }
            // the ink line of the play layer: one contour along every edge, over the trims and their joints
            const float Ink = 0.035f;
            var ink = new Quads(); var col = new Color(0.16f, 0.1f, 0.09f).linear;
            void Line(float x0, float y0, float x1, float y1) => ink.Add(x0 - Ink, y0 - Ink, x1 + Ink, y1 + Ink, 0f, 0f, 1f, 1f, col, col, col, col);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!Stone(x, y) || dist[y * w + x] > 1) continue;
                float X = x + origin.x, Y = y + origin.y, up = Trim * 0.5f, hang = 0.03f;
                if (!Stone(x, y + 1)) Line(X - (Stone(x - 1, y) ? 0f : hang), Y + 1 + up, X + 1 + (Stone(x + 1, y) ? 0f : hang), Y + 1 + up);
                if (!Stone(x, y - 1)) Line(X - (Stone(x - 1, y) ? 0f : hang), Y - hang, X + 1 + (Stone(x + 1, y) ? 0f : hang), Y - hang);
                if (!Stone(x + 1, y)) Line(X + 1 + hang, Y - (Stone(x, y - 1) ? 0f : hang), X + 1 + hang, Y + 1 + (Stone(x, y + 1) ? 0f : up));
                if (!Stone(x - 1, y)) Line(X - hang, Y - (Stone(x, y - 1) ? 0f : hang), X - hang, Y + 1 + (Stone(x, y + 1) ? 0f : up));
            }
            var inkMat = new Material(shader) { name = "ink" };
            fill.Make(root, "stone", Mat(shader, biome.Skin + "_fill", biome.dark), -2);
            side.Make(root, "stone_side", Mat(shader, biome.Skin + "_side", Color.clear), -1);
            under.Make(root, "stone_under", Mat(shader, biome.Skin + "_under", Color.clear), -1);
            top.Make(root, "stone_top", Mat(shader, biome.Skin + "_top", Color.clear), 0);
            ink.Make(root, "stone_ink", inkMat, 1);
        }

        /// <summary>The drawn outer corners lie over the meeting strips: "&lt;skin&gt;_corner_t" is the top left one, "&lt;skin&gt;_corner_b" the bottom left;
        /// the right ones are the same pictures turned over. A corner picture is drawn so that the corner of the stone is a quarter in from its sides.</summary>
        static void Corners(Transform root, System.Func<int, int, bool> stone, int w, int h, Vector2Int origin, string skin)
        {
            var parent = new GameObject("stone_corners").transform; parent.SetParent(root, false);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!stone(x, y)) continue;
                bool up = !stone(x, y + 1), down = !stone(x, y - 1), left = !stone(x - 1, y), right = !stone(x + 1, y);
                float X = x + origin.x, Y = y + origin.y;
                string Pick(string name) { var alt = Content.Spr(skin + name + "1"); return alt && alt.name == skin + name + "1" && ((x * 7 + y * 13) & 1) == 1 ? name + "1" : name; }      // two drawings of every corner, by the cell
                void Put(string name, float cx, float cy, bool flip, bool top)
                {
                    name = Pick(name);
                    var s = Content.Spr(skin + name); if (!s) return;
                    var sz = s.bounds.size;
                    var at = new Vector2(cx + (flip ? -1f : 1f) * sz.x * 0.25f, cy + (top ? -1f : 1f) * sz.y * 0.25f);      // centre pivot: the corner sits a quarter in
                    LevelDecor.Put(parent, skin + name, at, 1, 1f, flip);
                }
                if (up && left) Put("_corner_t", X, Y + 1, false, true);
                if (up && right) Put("_corner_t", X + 1, Y + 1, true, true);
                if (down && left) Put("_corner_b", X, Y, false, false);
                if (down && right) Put("_corner_b", X + 1, Y, true, false);
                // inside corners: a floor running into a wall, a vault running into a wall; the picture's middle is the corner (drawn with the wall on the right)
                void In(string name, float cx, float cy, bool flip) { name = Pick(name); if (Content.Spr(skin + name) is { } s && s.name == skin + name) LevelDecor.Put(parent, s.name, new Vector2(cx, cy), 1, 1f, flip); }
                if (up && stone(x + 1, y + 1)) In("_corner_in_t", X + 1, Y + 1, false);
                if (up && stone(x - 1, y + 1)) In("_corner_in_t", X, Y + 1, true);
                if (down && stone(x + 1, y - 1)) In("_corner_in_b", X + 1, Y, false);
                if (down && stone(x - 1, y - 1)) In("_corner_in_b", X, Y, true);
            }
        }

        static Material Mat(Shader shader, string tex, Color fallback)
        {
            var t = Content.Tex(tex);
            if (!t) { if (fallback == Color.clear) return null; }
            var m = new Material(shader) { name = tex };
            if (t) m.mainTexture = t; else m.color = fallback;
            return m;
        }

        class Quads
        {
            readonly List<Vector3> _v = new(); readonly List<Vector2> _uv = new(); readonly List<Color> _c = new(); readonly List<int> _t = new();

            public void Add(float x0, float y0, float x1, float y1, float u0, float v0, float u1, float v1) => Add(x0, y0, x1, y1, u0, v0, u1, v1, Color.white, Color.white, Color.white, Color.white);

            public void Add(float x0, float y0, float x1, float y1, float u0, float v0, float u1, float v1, Color a, Color b, Color c, Color d)
            {
                int i = _v.Count;
                _v.Add(new Vector3(x0, y0)); _v.Add(new Vector3(x0, y1)); _v.Add(new Vector3(x1, y1)); _v.Add(new Vector3(x1, y0));
                _uv.Add(new Vector2(u0, v0)); _uv.Add(new Vector2(u0, v1)); _uv.Add(new Vector2(u1, v1)); _uv.Add(new Vector2(u1, v0));
                _c.Add(a); _c.Add(b); _c.Add(c); _c.Add(d);
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2); _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
            }

            /// <summary>A wall strip: the texture lies on its side, its upper edge toward the air.</summary>
            public void AddTurned(float x0, float y0, float x1, float y1, float u0, float u1, bool airLeft)
            {
                int i = _v.Count;
                _v.Add(new Vector3(x0, y0)); _v.Add(new Vector3(x0, y1)); _v.Add(new Vector3(x1, y1)); _v.Add(new Vector3(x1, y0));
                float l = airLeft ? 1f : 0f, r = airLeft ? 0f : 1f;
                _uv.Add(new Vector2(u0, l)); _uv.Add(new Vector2(u1, l)); _uv.Add(new Vector2(u1, r)); _uv.Add(new Vector2(u0, r));
                for (int k = 0; k < 4; k++) _c.Add(Color.white);
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2); _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
            }

            public void Make(Transform root, string name, Material mat, int order)
            {
                if (mat == null || _v.Count == 0) return;
                var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.SetVertices(_v); m.SetUVs(0, _uv); m.SetColors(_c); m.SetTriangles(_t, 0); m.RecalculateBounds();
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root, false);
                go.GetComponent<MeshFilter>().sharedMesh = m;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat; r.sortingOrder = order;
            }
        }
    }
}
