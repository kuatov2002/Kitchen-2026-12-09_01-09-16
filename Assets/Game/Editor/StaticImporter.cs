using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Kitchen.EditorTools
{
    /// <summary>Still art by name. Tools/art/sprites.csv says how big each picture is in the world; a drawn one in Art/Generated wins over
    /// the plain stand-in. The scale comes from the picture's width, so any resolution lands at the right size.</summary>
    public static class StaticImporter
    {
        const string Table = "Tools/art/sprites.csv", Generated = "Assets/Game/Art/Generated", Auto = "Assets/Game/Art/Placeholders/auto";

        public static void Import(Content content)
        {
            content.sprites.Clear(); content.textures.Clear();
            foreach (var line in File.ReadAllLines(Table))
            {
                if (line.Trim().Length == 0 || line[0] == '#') continue;
                var p = line.Split(new[] { ';' }, 8);
                string name = p[0], path = File.Exists($"{Generated}/{name}.png") ? $"{Generated}/{name}.png" : $"{Auto}/{name}.png";
                if (!File.Exists(path)) { Debug.LogError("[Static] no picture for " + name); continue; }
                float w = float.Parse(p[2], CultureInfo.InvariantCulture);
                if (p[1] == "tex") { content.textures.Add(Texture(path)); continue; }
                var border = Vector4.zero;
                if (p[6] != "") { var b = p[6].Split(','); border = new Vector4(float.Parse(b[0]), float.Parse(b[1]), float.Parse(b[2]), float.Parse(b[3])); }
                var pivot = p[5] == "b" ? new Vector2(0.5f, 0f) : p[5] == "t" ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0.5f);
                bool ui = p[1] is "ui" or "dish" or "portrait" or "screen";
                content.sprites.Add(Sprite(path, w, ui ? 100f * w : 200f * w, pivot, border, p[1] is "far" || name.EndsWith("_rope") || name.EndsWith("_post")));
            }
            content.sprites.RemoveAll(s => !s);
            EditorUtility.SetDirty(content);
        }

        static Vector2Int Size(string path)
        {
            using var f = File.OpenRead(path);
            var b = new byte[24]; f.Read(b, 0, 24);
            return new Vector2Int((b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19], (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23]);
        }

        static TextureImporter Importer(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter i) return i;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return (TextureImporter)AssetImporter.GetAtPath(path);
        }

        static Sprite Sprite(string path, float w, float designPx, Vector2 pivot, Vector4 border, bool repeat)
        {
            var imp = Importer(path);
            var size = Size(path);
            float ppu = size.x / w;
            border *= size.x / designPx;       // the table gives borders at the design size
            string stamp = $"{ppu:0.###}|{pivot}|{border}|{repeat}|{size}";
            if (imp.userData != stamp)
            {
                imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = ppu; imp.mipmapEnabled = true; imp.alphaIsTransparency = true;
                imp.textureCompression = TextureImporterCompression.CompressedHQ; imp.maxTextureSize = 4096;
                imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp; imp.filterMode = FilterMode.Trilinear;
                imp.spriteBorder = border;
                var ts = new TextureImporterSettings(); imp.ReadTextureSettings(ts);
                ts.spriteMeshType = SpriteMeshType.FullRect; ts.spriteGenerateFallbackPhysicsShape = false;
                ts.spriteAlignment = (int)SpriteAlignment.Custom; ts.spritePivot = pivot;
                imp.SetTextureSettings(ts);
                imp.userData = stamp;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static Texture2D Texture(string path)
        {
            var imp = Importer(path);
            if (imp.userData != "tex" || imp.textureType != TextureImporterType.Default)
            {
                imp.textureType = TextureImporterType.Default; imp.wrapMode = TextureWrapMode.Repeat; imp.mipmapEnabled = true; imp.alphaIsTransparency = true;
                imp.filterMode = FilterMode.Trilinear; imp.npotScale = TextureImporterNPOTScale.None; imp.textureCompression = TextureImporterCompression.CompressedHQ; imp.userData = "tex";
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
