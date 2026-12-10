using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace Kitchen.EditorTools
{
    /// <summary>Builds sprites and FrameAnim data from game-ready sheets + JSON.
    /// Source of truth: wiki/_attachments/game-ready (approved) — copied into Assets/Game/Art/GameReady on change.
    /// Placeholders (same format) live in Assets/Game/Art/Placeholders; an approved animation with the same name
    /// replaces its placeholder with no code change. Watches the wiki folder and rebuilds when files change.</summary>
    [InitializeOnLoad]
    public static class GameReadyImporter
    {
        public const string WikiDir = "wiki/_attachments/game-ready";
        public const string CopyDir = "Assets/Game/Art/GameReady";
        public const string PlaceholderDir = "Assets/Game/Art/Placeholders";
        public const string AnimDir = "Assets/Game/Data/Anims";
        public const string LibraryPath = "Assets/Game/Data/AnimLibrary.asset";
        public const float BasePpu = 200f;   // Tim 360 px = 1.8 units
        const string HashKey = "Kitchen.GameReady.Hash";
        static double _nextCheck;

        static GameReadyImporter()
        {
            EditorApplication.update += Poll;
        }

        static void Poll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (EditorApplication.timeSinceStartup < _nextCheck) return;
            _nextCheck = EditorApplication.timeSinceStartup + 3.0;
            string h = SourceHash();
            if (h != SessionState.GetString(HashKey, "") && h != EditorPrefs.GetString(HashKey + "." + Application.dataPath, ""))
            {
                try { Rebuild(); }
                catch (Exception e) { Debug.LogException(e); }
            }
            else SessionState.SetString(HashKey, h);
        }

        /// <summary>Fingerprint of every source sheet/JSON (wiki + placeholders): names, sizes, write times.</summary>
        public static string SourceHash()
        {
            var sb = new StringBuilder();
            foreach (var dir in new[] { WikiDir, PlaceholderDir })
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Where(f => f.EndsWith(".json") || f.EndsWith(".png")).OrderBy(f => f))
                {
                    var fi = new FileInfo(f);
                    sb.Append(f.Replace('\\', '/')).Append(fi.Length).Append(fi.LastWriteTimeUtc.Ticks).Append('\n');
                }
            }
            using var md5 = MD5.Create();
            return BitConverter.ToString(md5.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())));
        }

        [Serializable]
        public class Pivot { public float x_px, y_px_from_top, x_norm, y_norm_from_bottom; }

        [Serializable]
        public class AnimJson
        {
            public string name;
            public int[] frame_ms;
            public int fps;
            public bool loop;
            public int[] cell_size;
            public string sheet;
            public Pivot pivot;
            public float world_scale = 1f;
        }

        public class Source { public string name, json, sheetAsset; public bool approved; public AnimJson data; public int hitFrame; }

        [MenuItem("Kitchen/Rebuild game-ready animations")]
        public static void RebuildMenu() => Rebuild();

        public static int Rebuild()
        {
            AssetDatabase.StartAssetEditing();
            var sources = new Dictionary<string, Source>();
            try
            {
                // 1) approved sheets from the wiki: copy when changed
                if (Directory.Exists(WikiDir))
                {
                    foreach (var json in Directory.GetFiles(WikiDir, "*__approved.json", SearchOption.AllDirectories))
                    {
                        var s = Read(json, true);
                        string rel = Path.GetDirectoryName(Path.GetRelativePath(WikiDir, json)).Replace('\\', '/');
                        string srcSheet = Path.Combine(Path.GetDirectoryName(json), s.data.sheet);
                        string dstDir = $"{CopyDir}/{rel}";
                        Directory.CreateDirectory(dstDir);
                        string dst = $"{dstDir}/{s.data.sheet}";
                        if (!File.Exists(dst) || !FilesEqual(srcSheet, dst)) File.Copy(srcSheet, dst, true);
                        string dstJson = $"{dstDir}/{Path.GetFileName(json)}";
                        if (!File.Exists(dstJson) || !FilesEqual(json, dstJson)) File.Copy(json, dstJson, true);
                        s.sheetAsset = dst;
                        sources[s.name] = s;
                    }
                }
                // 2) placeholders, unless an approved animation of the same name exists
                if (Directory.Exists(PlaceholderDir))
                {
                    foreach (var json in Directory.GetFiles(PlaceholderDir, "*__placeholder.json", SearchOption.AllDirectories))
                    {
                        var s = Read(json, false);
                        if (sources.ContainsKey(s.name)) continue;
                        s.sheetAsset = Path.Combine(Path.GetDirectoryName(json), s.data.sheet).Replace('\\', '/');
                        sources[s.name] = s;
                    }
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            Directory.CreateDirectory(AnimDir);
            var lib = AssetDatabase.LoadAssetAtPath<AnimLibrary>(LibraryPath);
            if (!lib) { lib = ScriptableObject.CreateInstance<AnimLibrary>(); AssetDatabase.CreateAsset(lib, LibraryPath); }
            lib.anims.Clear();
            foreach (var s in sources.Values.OrderBy(v => v.name))
            {
                var sprites = Slice(s);
                string path = $"{AnimDir}/{s.name}.asset";
                var fa = AssetDatabase.LoadAssetAtPath<FrameAnim>(path);
                if (!fa) { fa = ScriptableObject.CreateInstance<FrameAnim>(); AssetDatabase.CreateAsset(fa, path); }
                fa.animName = s.name;
                fa.frames = sprites;
                fa.frameMs = s.data.frame_ms;
                fa.loop = s.data.loop;
                fa.hitFrame = s.hitFrame;
                fa.pivotNorm = new Vector2(s.data.pivot.x_norm, s.data.pivot.y_norm_from_bottom);
                fa.worldScale = s.data.world_scale <= 0 ? 1f : s.data.world_scale;
                fa.tops = Tops(s, sprites.Length);
                fa.approved = s.approved;
                fa.sourcePath = s.json.Replace('\\', '/');
                EditorUtility.SetDirty(fa);
                lib.anims.Add(fa);
            }
            lib.Invalidate();
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            string h = SourceHash();
            SessionState.SetString(HashKey, h);
            EditorPrefs.SetString(HashKey + "." + Application.dataPath, h);
            Debug.Log($"[GameReady] built {sources.Count} animations ({sources.Values.Count(v => v.approved)} approved)");
            return sources.Count;
        }

        static Vector2[] Tops(Source s, int n)
        {
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(s.sheetAsset));
            var px = tex.GetPixels32();
            int cw = s.data.cell_size[0], ch = s.data.cell_size[1], w = tex.width, y0 = tex.height - ch;
            float k = (s.data.world_scale <= 0 ? 1f : s.data.world_scale) / BasePpu;
            var tops = new Vector2[n];
            for (int f = 0; f < n; f++)
                for (int y = ch - 1; y >= 0; y--)
                {
                    int sum = 0, count = 0;
                    for (int x = 0; x < cw; x++) if (px[(y0 + y) * w + f * cw + x].a > 128) { sum += x; count++; }
                    if (count < 4) continue;
                    tops[f] = new Vector2((float)sum / count - s.data.pivot.x_norm * cw, y - s.data.pivot.y_norm_from_bottom * ch) * k;
                    break;
                }
            UnityEngine.Object.DestroyImmediate(tex);
            return tops;
        }

        static bool FilesEqual(string a, string b)
        {
            var fa = new FileInfo(a); var fb = new FileInfo(b);
            if (fa.Length != fb.Length) return false;
            return File.ReadAllBytes(a).AsSpan().SequenceEqual(File.ReadAllBytes(b));
        }

        static Source Read(string json, bool approved)
        {
            string text = File.ReadAllText(json);
            var d = JsonUtility.FromJson<AnimJson>(text);
            int hit = -1;
            var m = System.Text.RegularExpressions.Regex.Match(text, "\"hit_frame\"\\s*:\\s*(-?\\d+|null)");
            if (m.Success && m.Groups[1].Value != "null") hit = int.Parse(m.Groups[1].Value);
            return new Source { name = d.name, json = json, approved = approved, data = d, hitFrame = hit };
        }

        /// <summary>Configures the sheet as Sprite (Multiple), one row, Grid by Cell Size, pivot from the JSON.</summary>
        static Sprite[] Slice(Source s)
        {
            var path = s.sheetAsset;
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            int cw = s.data.cell_size[0], ch = s.data.cell_size[1];
            float ppu = BasePpu / (s.data.world_scale <= 0 ? 1f : s.data.world_scale);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Multiple;
            imp.spritePixelsPerUnit = ppu;
            imp.mipmapEnabled = true;
            imp.filterMode = FilterMode.Bilinear;
            imp.alphaIsTransparency = true;
            imp.maxTextureSize = 16384;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            var ts = new TextureImporterSettings();
            imp.ReadTextureSettings(ts);
            ts.spriteMeshType = SpriteMeshType.FullRect;
            ts.spriteGenerateFallbackPhysicsShape = false;
            imp.SetTextureSettings(ts);

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dp = factory.GetSpriteEditorDataProviderFromObject(imp);
            dp.InitSpriteEditorDataProvider();
            var old = dp.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);
            var size = GetSize(path);
            int n = Mathf.Max(1, size.x / cw);
            var rects = new List<SpriteRect>();
            var pivot = new Vector2(s.data.pivot.x_norm, s.data.pivot.y_norm_from_bottom);
            for (int i = 0; i < n; i++)
            {
                string nm = $"{s.name}_{i}";
                rects.Add(new SpriteRect
                {
                    name = nm, rect = new Rect(i * cw, size.y - ch, cw, ch), alignment = SpriteAlignment.Custom, pivot = pivot,
                    spriteID = old.TryGetValue(nm, out var id) ? id : GUID.Generate()
                });
            }
            dp.SetSpriteRects(rects.ToArray());
            var ids = dp.GetDataProvider<ISpriteNameFileIdDataProvider>();
            ids?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)).ToList());
            dp.Apply();
            imp.SaveAndReimport();
            return AssetDatabase.LoadAllAssetRepresentationsAtPath(path).OfType<Sprite>()
                .OrderBy(sp => int.Parse(sp.name.Substring(sp.name.LastIndexOf('_') + 1))).ToArray();
        }

        static Vector2Int GetSize(string path)
        {
            // PNG header: width/height big-endian at bytes 16..23
            using var f = File.OpenRead(path);
            var b = new byte[24];
            f.Read(b, 0, 24);
            int w = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
            int h = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
            return new Vector2Int(w, h);
        }

        /// <summary>Static sprites (room, props, HUD): single sprite, PPU 200, pivot centre.</summary>
        public static Sprite ImportSingle(string path, float ppu = BasePpu, bool ui = false)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp.textureType != TextureImporterType.Sprite || imp.spriteImportMode != SpriteImportMode.Single || Math.Abs(imp.spritePixelsPerUnit - ppu) > 0.01f)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = ppu;
                imp.mipmapEnabled = !ui;
                imp.alphaIsTransparency = true;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.wrapMode = TextureWrapMode.Clamp;
                var ts = new TextureImporterSettings();
                imp.ReadTextureSettings(ts);
                ts.spriteMeshType = SpriteMeshType.FullRect;
                ts.spriteGenerateFallbackPhysicsShape = false;
                imp.SetTextureSettings(ts);
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
