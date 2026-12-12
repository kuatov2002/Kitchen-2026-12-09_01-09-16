using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Kitchen
{
    /// <summary>The feel testing ground: one long room with a running track, ledges, gaps, boards, low ceilings and an arena, where the basics
    /// are tried one at a time. Only the playtest stand gets here: the room comes from a file the stand names (Tools/playtest/polygon.txt),
    /// the game's own data has no such place. Lines "// label x y text" and "// tick x y h" of that file are drawn on the back wall.</summary>
    public static class Polygon
    {
        static string _file;

        public static string Enter(string file, string weapon = null, string aspect = null)
        {
            _file = file ?? _file; string text = File.ReadAllText(_file);
            if (Content.Biome("polygon") == null) Content.I.biomes.Add(new BiomeData { id = "polygon", tier = 0, skin = "cellar", backdrop = new[] { "cellar" }, graphs = new[] { "start" }, dark = Content.Biome("cellar").dark });
            Content.Override("polygon", text);
            Modal.CloseAll();
            var m = Game.Meta = Game.Fresh(); m.runs = 6;
            foreach (var w in Content.I.weapons) if (!m.weapons.Contains(w.id)) m.weapons.Add(w.id);
            foreach (var t in new[] { "campfire", "chest", "guest", "merchant" }) m.SetFlag("used:" + t);
            var old = Game.Run;
            Game.Run = new RunSave { seed = 1, biome = "polygon", place = "biome", weapon = weapon ?? old?.weapon ?? "pan", aspect = aspect ?? (weapon == null ? old?.aspect : null) ?? "", snacks = 3, snackMax = 3 };
            if (old != null && old.biome == "polygon") Game.Run.utensils = old.utensils;
            Game.Run.route.Add("polygon");
            Game.I.EnterPlace(false); Game.I.fader.FadeIn(0.01f);
            Dress(text);
            // a dummy in the arena that is a beast to the blows (stops the swing's step, takes its sparks), but stands and never dies
            var d = EnemyPool.I.Take(Content.Enemy("truffle-slime")); d.zone = Level.I.Current.inner; d.spawnId = -1;
            d.Init(Level.I.rooms[0].rect.min + new Vector2(278.5f, 2.2f)); d.dummy = true; d.hp = 1e6f;
            return "ok";
        }

        static void Dress(string text)
        {
            var root = new GameObject("PolygonMarks").transform; root.SetParent(Level.I.transform, false);
            var o = Level.I.rooms[0].rect.min; var inv = CultureInfo.InvariantCulture;
            foreach (var line in text.Split('\n').Select(l => l.Trim()))
            {
                var p = line.Split(' ');
                if (p.Length < 5 || p[0] != "//" || (p[1] != "tick" && p[1] != "label")) continue;
                var at = o + new Vector2(float.Parse(p[2], inv), float.Parse(p[3], inv));
                if (p[1] == "tick")
                {
                    float h = float.Parse(p[4], inv);
                    var s = new GameObject("tick").AddComponent<SpriteRenderer>(); s.transform.SetParent(root, false);
                    s.sprite = CombatWorld.I.projectileSprite; s.sharedMaterial = CombatWorld.I.spriteMaterial; s.sortingOrder = 3; s.color = new Color(1f, 0.957f, 0.878f, 0.55f);
                    s.transform.position = at + new Vector2(0f, h * 0.5f); s.transform.localScale = new Vector3(0.06f / s.sprite.bounds.size.x, h / s.sprite.bounds.size.y, 1f);
                }
                else if (p[1] == "label")
                {
                    var t = new GameObject("label").AddComponent<TextMesh>(); t.transform.SetParent(root, false);
                    t.font = Ui.Font; t.GetComponent<MeshRenderer>().sharedMaterial = t.font.material; t.GetComponent<MeshRenderer>().sortingOrder = 3;
                    t.text = p[4]; t.fontSize = 64; t.characterSize = 0.11f; t.anchor = TextAnchor.MiddleCenter; t.color = new Color(1f, 0.957f, 0.878f, 0.7f);
                    t.transform.position = at;
                }
            }
        }

        /// <summary>The stand's bench commands on top of the organiser's own (PlaytestHost.Dev).</summary>
        public static string Dev(string[] p, Player tim)
        {
            var inv = CultureInfo.InvariantCulture;
            switch (p[0])
            {
                case "polygon": return Enter(p.Length > 1 ? p[1] : null, p.Length > 2 ? p[2] : null, p.Length > 3 ? p[3] : null);
                case "reset": return Enter(null);
                // off the testing ground into a real level of a biome, with the weapon and utensils in hand
                case "fights":
                {
                    Modal.CloseAll(); var old = Game.Run;
                    Game.Run = new RunSave { seed = int.Parse(p[2]), biome = Content.Biome(p[1]).id, place = "biome", weapon = old.weapon, aspect = old.aspect, utensils = old.utensils, snacks = 3, snackMax = 3 };
                    Game.Run.route.Add(p[1]); Game.I.EnterPlace(false); Game.I.fader.FadeIn(0.01f); return "ok";
                }
                case "tp": tim.Relocate(Level.I.rooms[0].rect.min + new Vector2(float.Parse(p[1], inv), float.Parse(p[2], inv) + 0.05f)); LevelCamera.I.Cut(); return "ok";
                case "clear": EnemyPool.I.ClearAll(); Telegraphs.I?.ClearAll(); Projectile.ClearAll(); Patch.ClearAll(); Blaze.ClearAll(); Bubble.ClearAll(); Puff.ClearAll(); Provision.ClearAll(); return "ok";
                case "snacks": tim.snacks = int.Parse(p[1]); return "ok";
                case "list": return "weapons " + string.Join(",", Content.I.weapons.Select(w => w.id + (w.aspects.Length > 0 ? "[" + string.Join("/", w.aspects.Select(a => a.id)) + "]" : "")))
                    + " | beasts " + string.Join(",", Content.I.enemies.Select(e => e.id + (e.flies ? "^" : "") + (e.weight == Weight.Heavy ? "!" : "")))
                    + " | gadgets " + string.Join(",", Content.I.utensils.Select(u => u.id));
            }
            return null;
        }
    }
}
