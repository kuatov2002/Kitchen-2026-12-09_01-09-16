using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>One biome: its rooms (text), concept graphs, beasts and look. Sprites are found by name: "&lt;id&gt;_fill", "&lt;id&gt;_top"…</summary>
    [Serializable]
    public class BiomeData
    {
        public string id;
        public int tier = 1;
        public TextAsset rooms;
        [TextArea] public string[] graphs;             // concept graphs (LevelGenerator.Graph)
        [TextArea] public string firstGraph;           // the very first run teaches: a fixed order of rooms
        public List<EnemyData> beasts = new();
        public List<EnemyData> garnished = new();      // beasts of other floors that live here only as elites
        public string[] goods = Array.Empty<string>(); // its delicacies
        public string[] next = Array.Empty<string>();  // biomes behind its ways out
        public string boss = "";
        public string skin = "";                       // whose stone, shelves and far arches it wears (its own by default)
        public string breakable = "flour_sack";         // what stands about to be broken: flour, an ore barrel, a snowdrift
        public bool cold;                                 // its ovens are freezers
        public string[] backdrop = Array.Empty<string>(); // name prefixes of the things against the back wall
        public string Skin => id == "kitchen" && Game.Run != null && Content.Biome(Game.Run.biome) is { id: not "kitchen" } b ? b.Skin : skin != "" ? skin : id;
        public float density = 1f;                      // beasts per unit of the way, against the others (the mine has few places a room)
        public float timedDoor = 150f;                 // "while it is hot": seconds from the start of the biome
        public Color dark = new(0.16f, 0.09f, 0.18f);  // what fills the world behind everything
    }

    /// <summary>A permanent improvement of the tavern. Costs provision and the delicacies of particular biomes.</summary>
    [Serializable]
    public class UpgradeData
    {
        public string id;
        public int provision;
        public List<Count> goods = new();
        public int max = 1;
        public string guest = "mimic";                 // who offers it
        public string needs = "";                      // another upgrade or flag first
        public string kind = "";                       // "", "recipe", "utensil", "weapon"
        public string gives = "";                      // the dish, gadget or weapon it opens
        public string icon = "";
    }

    /// <summary>Everything the game is made of, in one asset.</summary>
    [CreateAssetMenu(menuName = "Kitchen/Content")]
    public class Content : ScriptableObject
    {
        public static Content I;
        public List<DishData> dishes = new();
        public List<UtensilData> utensils = new();
        public List<WeaponData> weapons = new();
        public List<EnemyData> enemies = new();
        public List<BiomeData> biomes = new();
        public List<UpgradeData> upgrades = new();
        public List<string> guests = new();
        public TextAsset[] strings;
        public TextAsset lines;
        public List<Sprite> sprites = new();
        public List<Texture2D> textures = new();       // repeating textures of the level mesh
        public Font font;

        Dictionary<string, Sprite> _sprites;
        Dictionary<string, Texture2D> _textures;
        Dictionary<string, List<RoomTemplate>> _rooms;

        /// <summary>The skin of the place that stands now: its own picture "&lt;skin&gt;_&lt;name&gt;" wins over the common "&lt;name&gt;" (a cellar crate, a cellar gate).</summary>
        public static string Skin = "";

        public static Sprite Spr(string name)
        {
            if (!I || string.IsNullOrEmpty(name)) return null;
            if (I._sprites == null || I._sprites.Count == 0) { I._sprites = new(); foreach (var s in I.sprites) if (s) I._sprites[s.name] = s; }
            if (Skin != "" && I._sprites.TryGetValue(Skin + "_" + name, out var own)) return own;
            return I._sprites.TryGetValue(name, out var r) ? r : name.StartsWith("goods_trophy_") ? Spr(name.Substring(6)) : null;
        }

        /// <summary>All pictures of a family in order: "&lt;prefix&gt;0", "&lt;prefix&gt;1"… until one is missing.</summary>
        public static List<Sprite> Family(string prefix)
        {
            var l = new List<Sprite>();
            for (int i = 0; Spr(prefix + i) is { } s && s.name == prefix + i; i++) l.Add(s);
            return l;
        }

        /// <summary>The picture with a margin for an outline, where it has one.</summary>
        public static Sprite Rim(string name) { var s = Spr(name + "_rim"); return s ? s : Spr(name); }

        public static Texture2D Tex(string name)
        {
            if (!I) return null;
            if (I._textures == null || I._textures.Count == 0) { I._textures = new(); foreach (var s in I.textures) if (s) I._textures[s.name] = s; }
            return I._textures.TryGetValue(name, out var r) ? r : null;
        }

        public static DishData Dish(string id) => I.dishes.Find(d => d.id == id);
        public static UtensilData Utensil(string id) => I.utensils.Find(d => d.id == id);
        public static WeaponData Weapon(string id) => I.weapons.Find(d => d.id == id) ?? (I.weapons.Count > 0 ? I.weapons[0] : null);
        public static EnemyData Enemy(string id) => I.enemies.Find(d => d.id == id);
        public static BiomeData Biome(string id) => I.biomes.Find(d => d.id == id);
        public static UpgradeData Upgrade(string id) => I.upgrades.Find(d => d.id == id);

        /// <summary>Rooms of a biome, mirrored copies included (a tag "oneway" keeps a room as drawn).</summary>
        public static List<RoomTemplate> Rooms(string biome)
        {
            I._rooms ??= new();
            if (I._rooms.TryGetValue(biome, out var l)) return l;
            l = new List<RoomTemplate>();
            foreach (var t in RoomTemplate.Parse(biome, Biome(biome).rooms.text)) { l.Add(t); if (!t.tags.Contains("oneway")) l.Add(t.Mirrored()); }
            return I._rooms[biome] = l;
        }

        /// <summary>Other rooms and graphs for a biome, without a new build (the stand reads them from a file).</summary>
        public static void Override(string biome, string text)
        {
            var b = Biome(biome); b.rooms = new TextAsset(text); I._rooms?.Remove(biome); var (first, graphs) = LevelGenerator.Graphs(text); b.firstGraph = first; if (graphs.Length > 0) b.graphs = graphs;
        }

        void OnEnable() { _sprites = null; _textures = null; _rooms = null; }
    }
}
