using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Draws the stone of a biome as one mesh with world-aligned texture coordinates, so the masonry runs through rooms
    /// without seams. Far from the open air the stone fades into the dark: the eye stays in the room.</summary>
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
            float Light(int cx, int cy)   // at a grid corner: the mean of its four cells
            {
                float s = 0f;
                for (int dy = -1; dy <= 0; dy++) for (int dx = -1; dx <= 0; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    float d = x < 0 || y < 0 || x >= w || y >= h ? Far + 1 : dist[y * w + x];
                    s += Mathf.Clamp01(1f - (d - 1.2f) / 3.6f);
                }
                return s * 0.25f;
            }
            var fill = new Quads();
            var top = new Quads(); var side = new Quads(); var under = new Quads();
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!Stone(x, y) || dist[y * w + x] > 5) continue;
                float X = x + origin.x, Y = y + origin.y;
                Color L(int cx, int cy) => Color.Lerp(biome.dark, Color.white, Light(cx, cy));
                fill.Add(X, Y, X + 1, Y + 1, X / TexUnits, Y / TexUnits, (X + 1) / TexUnits, (Y + 1) / TexUnits, L(x, y), L(x, y + 1), L(x + 1, y + 1), L(x + 1, y));
                // edges: strips laid over the stone, hanging a little into the air
                if (!Stone(x, y + 1)) top.Add(X, Y + 1 - 0.64f + Trim * 0.5f, X + 1, Y + 1 + Trim * 0.5f, X / TexUnits, 0f, (X + 1) / TexUnits, 1f);
                if (!Stone(x, y - 1)) under.Add(X, Y - Trim, X + 1, Y + 0.5f, X / TexUnits, 0f, (X + 1) / TexUnits, 1f);
                if (!Stone(x + 1, y)) side.AddTurned(X + 1 - 0.36f, Y, X + 1 + Trim * 0.4f, Y + 1, Y / TexUnits, (Y + 1) / TexUnits, false);
                if (!Stone(x - 1, y)) side.AddTurned(X - Trim * 0.4f, Y, X + 0.36f, Y + 1, Y / TexUnits, (Y + 1) / TexUnits, true);
            }
            fill.Make(root, "stone", Mat(shader, biome.Skin + "_fill", biome.dark), -2);
            side.Make(root, "stone_side", Mat(shader, biome.Skin + "_side", Color.clear), -1);
            under.Make(root, "stone_under", Mat(shader, biome.Skin + "_under", Color.clear), -1);
            top.Make(root, "stone_top", Mat(shader, biome.Skin + "_top", Color.clear), 1);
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
