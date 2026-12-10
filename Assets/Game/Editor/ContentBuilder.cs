using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Kitchen.EditorTools
{
    /// <summary>The content of the whole game as data: dishes, gadgets, beasts, biomes, upgrades. One table per kind, rebuilt from code.</summary>
    public static class ContentBuilder
    {
        const string Dir = "Assets/Game/Data", Rooms = Dir + "/Rooms", Strings = Dir + "/Strings";

        static T Asset<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a) return a;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            a = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(a, path); return a;
        }

        static TextAsset Text(string path)
        {
            var t = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            if (!t) Debug.LogError("[Content] no " + path);
            return t;
        }

        public static Content Build(DataBuilder.Set set)
        {
            var c = Asset<Content>(Dir + "/Content.asset");
            StaticImporter.Import(c);
            Content.I = c;
            Sprite Pic(string n) => c.sprites.Find(s => s.name == n);

            // ---------------------------------------------------------------- dishes: id, cuisine, slot, numbers, in the pool from the start
            c.dishes.Clear();
            void Dish(string id, Cuisine k, DishSlot s, float a, float b = 0f, float n = 0f, bool starter = true)
            {
                var d = Asset<DishData>($"{Dir}/Dishes/{id}.asset");
                d.id = id; d.cuisine = k; d.slot = s; d.a = a; d.b = b; d.c = n; d.starter = starter; d.fusion = d.signature = false; d.icon = Pic("dish_" + id);
                if (!d.icon) Debug.LogError("[Content] no picture for dish " + id);
                EditorUtility.SetDirty(d); c.dishes.Add(d);
            }
            Dish("pepper_steak", Cuisine.Spicy, DishSlot.Strike, 7f, 3f);
            Dish("hot_roll", Cuisine.Spicy, DishSlot.Roll, 7f, 2.5f);
            Dish("adjika", Cuisine.Spicy, DishSlot.Special, 7f, 3.2f);
            Dish("fiery_wings", Cuisine.Spicy, DishSlot.Passive, 25f, starter: false);
            Dish("sauerkraut", Cuisine.Ferment, DishSlot.Strike, 12f);
            Dish("kvass", Cuisine.Ferment, DishSlot.Special, 12f);
            Dish("pickled_utensil", Cuisine.Ferment, DishSlot.Utensil, 12f);
            Dish("kombucha", Cuisine.Ferment, DishSlot.Snack, 12f, starter: false);

            // ---------------------------------------------------------------- gadgets
            c.utensils.Clear();
            void Gadget(string id, float cool, float dmg, float time, bool starter = true)
            {
                var u = Asset<UtensilData>($"{Dir}/Utensils/{id}.asset");
                u.id = id; u.cooldown = cool; u.damage = dmg; u.time = time; u.starter = starter; u.icon = Pic("gadget_" + id);
                EditorUtility.SetDirty(u); c.utensils.Add(u);
            }
            Gadget("mousetrap", 8f, 12f, 2f);
            Gadget("pressure_cooker", 12f, 42f, 1f);
            Gadget("toaster", 16f, 7f, 8f, starter: false);

            // ---------------------------------------------------------------- beasts
            set.slime.likes = "s"; set.slime.frequency = 1.2f;
            set.toad.likes = "t"; set.toad.frequency = 0.7f;
            set.mole.likes = "m"; set.mole.frequency = 0.8f; set.mole.minDepth = 0.3f;
            var spit = DataBuilder.Atk("Attacks/honey-spit", true, a =>
            {
                a.anim = "honey-slime_windup"; a.windup = 0.7f; a.warnSfx = "warn_slime"; a.blockable = true;
                a.damage = 10; a.knockDistance = 0.5f; a.knockTime = 0.15f; a.hitstopFrames = 5;
            });
            var honey = DataBuilder.En("Enemies/honey-slime", true, e =>
            {
                e.id = "honey-slime"; e.hp = 40; e.weight = Weight.Light; e.moveSpeed = 2.3f; e.noticeRange = 9f; e.attackRange = 2.4f; e.bodySize = new Vector2(1.3f, 0.85f);
                e.attack = set.slimePlop; e.attack2 = spit; e.provision = 1; e.likes = "y"; e.minDepth = 0.45f; e.frequency = 0.7f;
            });
            c.enemies = new List<EnemyData> { set.slime, set.toad, set.mole, honey };
            foreach (var e in c.enemies) EditorUtility.SetDirty(e);

            // ---------------------------------------------------------------- places
            c.biomes.Clear();
            c.biomes.Add(new BiomeData
            {
                id = "cellar", tier = 1, rooms = Text(Rooms + "/cellar.txt"), goods = new[] { "truffle", "mushroom_honey" }, timedDoor = 150f, dark = new Color(0.13f, 0.075f, 0.15f),
                firstGraph = "start intro/toad combat campfire:*secret intro/climb combat/utensil combat:treasure climb campfire/lift combat:arena shop combat exit",
                graphs = new[]
                {
                    // the order board and the hot door stand early: there must be a biome left to carry out an order in, and time to reach the pie
                    "start combat event campfire:*secret combat:timed climb combat/utensil combat:treasure climb combat:arena campfire/lift combat exit",
                    "start combat:timed climb event combat campfire:*secret combat/utensil combat:arena shop climb combat:treasure campfire/lift combat exit",
                    "start climb combat campfire:*secret event combat:treasure combat/utensil climb combat:?cursed campfire/lift combat:arena combat exit",
                    "start combat event combat:timed campfire:*secret climb combat:cursed combat/utensil shop combat campfire/lift combat:treasure exit",
                },
                beasts = new List<EnemyData>(c.enemies)
            });
            c.biomes.Add(new BiomeData { id = "kitchen", skin = "cellar", backdrop = new[] { "kitchen", "cellar" }, rooms = Text(Rooms + "/kitchen.txt"), graphs = new[] { "fieldkitchen" }, dark = new Color(0.13f, 0.075f, 0.15f) });
            c.biomes.Add(new BiomeData { id = "tavern", rooms = Text(Rooms + "/tavern.txt"), graphs = new[] { "fieldkitchen" }, dark = new Color(0.12f, 0.07f, 0.1f) });

            // ---------------------------------------------------------------- what the storeroom sells
            c.upgrades.Clear();
            void Up(string id, int provision, int max = 1, string icon = "", string kind = "", string gives = "", string needs = "", string guest = "mimic", (string id, int n)[] goods = null) =>
                c.upgrades.Add(new UpgradeData
                {
                    id = id, provision = provision, max = max, icon = icon, kind = kind, gives = gives, needs = needs, guest = guest,
                    goods = (goods ?? new (string id, int n)[0]).Select(g => new Count { id = g.id, n = g.n }).ToList()
                });
            (string, int)[] G(string id, int n) => new[] { (id, n) };
            Up("thick_soup", 15, 3, "icon_second");
            Up("basket", 30, 1, "basket", goods: G("truffle", 1));
            Up("mimic_belly", 20, 2, "portrait_mimic", goods: G("mushroom_honey", 1));
            Up("purse", 15, 2, "coin");
            Up("spice_shelf", 20, 1, "spice", goods: G("mushroom_honey", 1));
            Up("r_kombucha", 20, kind: "recipe", gives: "kombucha", goods: G("mushroom_honey", 1));
            Up("r_fiery_wings", 25, kind: "recipe", gives: "fiery_wings", goods: G("truffle", 1));
            Up("u_toaster", 35, kind: "utensil", gives: "toaster", goods: G("truffle", 1));

            c.guests = new List<string> { "mimic" };
            c.strings = new[] { Text(Strings + "/ui.csv"), Text(Strings + "/content.csv") };
            c.lines = Text(Strings + "/lines.csv");
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            return c;
        }
    }
}
