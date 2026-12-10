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
            Dish("kharcho", Cuisine.Spicy, DishSlot.Snack, 7f, 20f, 6f, starter: false);
            Dish("mustard", Cuisine.Spicy, DishSlot.Utensil, 7f, 3f, starter: false);
            Dish("brine", Cuisine.Ferment, DishSlot.Roll, 12f);
            Dish("starter", Cuisine.Ferment, DishSlot.Passive, 33f);
            Dish("caramel_apple", Cuisine.Sweet, DishSlot.Strike, 3f);
            Dish("taffy", Cuisine.Sweet, DishSlot.Roll, 3f);
            Dish("lollipop", Cuisine.Sweet, DishSlot.Special, 10f, 4f);
            Dish("cotton_candy", Cuisine.Sweet, DishSlot.Utensil, 3f);
            Dish("donut", Cuisine.Sweet, DishSlot.Snack, 10f, 15f);
            Dish("meringue", Cuisine.Sweet, DishSlot.Passive, 3f, starter: false);
            // two cuisines in one pot: takes the place of a card when both are cooked
            void Fusion(string id, Cuisine k, Cuisine second, float a) { Dish(id, k, DishSlot.Passive, a); var d = c.dishes[^1]; d.fusion = true; d.second = second; }
            Fusion("kimchi_bomb", Cuisine.Spicy, Cuisine.Ferment, 8f);
            Fusion("caramel_kvass", Cuisine.Sweet, Cuisine.Ferment, 4f);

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
            Gadget("flour_bag", 12f, 0f, 3f);
            Gadget("gong", 14f, 8f, 1.2f);
            Gadget("whisk", 7f, 6f, 0.95f, starter: false);
            Content.I.utensils[^1].blow = DataBuilder.Atk("Attacks/whisk", true, a => { a.damage = 6; a.hitstopFrames = 1; a.knockDistance = 0.12f; a.knockTime = 0.08f; a.stun = 0.18f; a.shake = 0.08f; a.rumbleHigh = 0.15f; a.hitSfx = "body_thud"; });

            // ---------------------------------------------------------------- weapons
            c.weapons.Clear();
            var pan = Asset<WeaponData>(Dir + "/Weapons/pan.asset");
            pan.id = "pan"; pan.prefix = "tim_"; pan.combo = new[] { set.pan1, set.pan2, set.pan3 }; pan.counter = set.counter; pan.toss = set.toss; pan.plop = set.plop; pan.special = "bong"; EditorUtility.SetDirty(pan); c.weapons.Add(pan);
            AttackData Cut(string n, string anim, float dmg, int freeze, float knock, System.Action<AttackData> more = null) => DataBuilder.Atk("Attacks/" + n, true, a =>
            {
                a.anim = anim; a.activeMs = 80; a.comboFromMs = 150; a.damage = dmg; a.hitstopFrames = freeze; a.knockDistance = knock; a.knockTime = 0.12f; a.stun = 0.26f; a.cuts = 1;
                a.hitboxOffset = new Vector2(0.95f, 0.95f); a.hitboxSize = new Vector2(1.7f, 1.7f); a.lungeDistance = 0.2f; a.lungeMs = 70; a.magnetRange = 1.8f;
                a.shake = 0.14f; a.rumbleLow = 0.08f; a.rumbleHigh = 0.3f; a.rumbleTime = 0.06f; a.swingSfx = "cleaver_swing"; a.hitSfx = "cleaver_hit"; a.bodySfx = "body_thud"; a.missSfx = "miss";
                more?.Invoke(a);
            });
            void Heavy(AttackData a) { a.stunsHeavy = true; a.bowls = true; a.lungeMs = 120; a.shake = 0.42f; a.rumbleLow = 0.45f; a.rumbleHigh = 0.8f; a.rumbleTime = 0.14f; a.swingSfx = "swing_heavy"; a.hitSfx = "cleaver_heavy"; a.bodySfx = "body_thud_heavy"; a.activeMs = 100; }
            var cl = Asset<WeaponData>(Dir + "/Weapons/cleaver.asset");
            cl.id = "cleaver"; cl.prefix = "tim_cleaver_"; cl.special = "throw";
            cl.combo = new[]
            {
                Cut("cleaver-1", "tim_cleaver_attack-1", 6f, 2, 0.2f), Cut("cleaver-2", "tim_cleaver_attack-2", 6f, 2, 0.2f), Cut("cleaver-3", "tim_cleaver_attack-3", 7f, 3, 0.25f), Cut("cleaver-4", "tim_cleaver_attack-4", 7f, 3, 0.25f),
                Cut("cleaver-5", "tim_cleaver_attack-5", 16f, 6, 1.1f, a => { Heavy(a); a.power = 1; a.stun = 0.7f; a.knockTime = 0.22f; a.comboFromMs = 9999; a.lungeDistance = 0.35f; a.hitboxSize = new Vector2(2f, 1.9f); }),
            };
            cl.counter = Cut("cleaver-counter", "tim_cleaver_attack-4", 24f, 7, 1.2f, a => { Heavy(a); a.power = 3; a.stun = 1f; a.knockTime = 0.24f; a.comboFromMs = 260; a.lungeDistance = 0.5f; a.magnetRange = 3f; a.hitboxOffset = new Vector2(1.05f, 0.9f); a.hitboxSize = new Vector2(2.1f, 1.9f); });
            cl.toss = Cut("cleaver-toss", "tim_cleaver_attack-2", 8f, 4, 0.12f, a => { a.power = 1; a.launch = 11.5f; a.stun = 0.75f; a.knockTime = 0.2f; a.hitboxOffset = new Vector2(0.9f, 1.2f); a.hitboxSize = new Vector2(1.8f, 2.4f); });
            cl.plop = Cut("cleaver-plop", "tim_cleaver_plop-land", 15f, 8, 0.9f, a => { Heavy(a); a.power = 2; a.stun = 1f; a.activeMs = 60; a.knockTime = 0.22f; a.hitboxOffset = new Vector2(0f, 0.45f); a.hitboxSize = new Vector2(3f, 1.1f); a.shake = 0.6f; a.bowls = false; });
            cl.throwing = Cut("cleaver-throw", "tim_cleaver_throw", 10f, 2, 0.4f, a => { a.stun = 0.3f; a.knockTime = 0.14f; });
            EditorUtility.SetDirty(cl); c.weapons.Add(cl);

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
            var cellar = new List<EnemyData> { set.slime, set.toad, set.mole, honey };
            // ---- the bakeries: fast small things, a ram, a threat from above and one slow anchor
            AttackData Blow(string n, string warn, float windup, float punish, float dmg, float knock, bool block = true) => DataBuilder.Atk("Attacks/" + n, true, a => { a.warnSfx = warn; a.windup = windup; a.punishWindow = punish; a.damage = dmg; a.knockDistance = knock; a.knockTime = 0.2f; a.hitstopFrames = 6; a.blockable = block; });
            EnemyData Beast(string id, string likes, float hp, Weight w, float speed, float notice, float range, Vector2 size, AttackData atk, System.Action<EnemyData> more = null) => DataBuilder.En("Enemies/" + id, true, e => { e.id = id; e.likes = likes; e.hp = hp; e.weight = w; e.moveSpeed = speed; e.noticeRange = notice; e.attackRange = range; e.bodySize = size; e.attack = atk; e.provision = 1; more?.Invoke(e); });
            var mouse = Beast("ash-mouse", "r", 16f, Weight.Light, 6f, 8f, 3.4f, new Vector2(0.75f, 0.55f), Blow("mouse-bite", "warn_mouse", 0.5f, 0.5f, 7f, 0.4f), e => { e.pack = 3; e.provision = 0; e.frequency = 1.1f; });
            var sal = Beast("oven-salamander", "d", 58f, Weight.Light, 3.2f, 9f, 8f, new Vector2(1.7f, 0.7f), Blow("salamander-dash", "warn_salamander", 0.7f, 0.9f, 14f, 1f));
            var hen = Beast("fire-hen", "f", 36f, Weight.Light, 6.5f, 8f, 4f, new Vector2(1f, 1f), Blow("hen-dive", "warn_hen", 0.7f, 1.2f, 13f, 0.7f), e => { e.flies = true; e.minDepth = 0.25f; e.attack2 = Blow("hen-egg", "warn_hen", 0.8f, 0f, 8f, 0.4f); });
            var dough = Beast("dough-toad", "o", 110f, Weight.Heavy, 3f, 7f, 5f, new Vector2(1.5f, 1.25f), Blow("dough-slap", "warn_dough", 0.8f, 1.2f, 18f, 0.9f), e => { e.minDepth = 0.45f; e.frequency = 0.6f; });
            var bakery = new List<EnemyData> { mouse, sal, hen, dough };
            var basilisk = Beast("oven-basilisk", "z", 900f, Weight.Heavy, 2.2f, 12f, 6f, new Vector2(3.4f, 3f), Blow("basilisk-spit", "warn_spit", 0.8f, 1f, 14f, 0.7f), e => e.provision = 12);
            Blow("basilisk-tail", "warn_tail", 0.8f, 1.4f, 18f, 1.4f, false); Blow("basilisk-heat", "warn_heat", 1.2f, 3f, 16f, 0.4f, false); Blow("basilisk-gaze", "warn_gaze", 1f, 1.6f, 20f, 0.8f, false);
            c.enemies = cellar.Concat(bakery).Append(basilisk).ToList();
            foreach (var e in c.enemies) EditorUtility.SetDirty(e);

            // ---------------------------------------------------------------- places
            c.biomes.Clear();
            c.biomes.Add(new BiomeData
            {
                id = "cellar", tier = 1, rooms = Text(Rooms + "/cellar.txt"), goods = new[] { "truffle", "mushroom_honey" }, next = new[] { "bakery" }, timedDoor = 150f, dark = new Color(0.13f, 0.075f, 0.15f),
                firstGraph = "start intro/toad combat campfire:*secret intro/climb combat/utensil combat:treasure climb campfire/lift combat:arena shop combat exit",
                graphs = new[]
                {
                    // the order board and the hot door stand early: there must be a biome left to carry out an order in, and time to reach the pie
                    "start combat event campfire:*secret combat:timed climb combat/utensil combat:treasure climb combat:arena campfire/lift combat exit",
                    "start combat:timed climb event combat campfire:*secret combat/utensil combat:arena shop climb combat:treasure campfire/lift combat exit",
                    "start climb combat campfire:*secret event combat:treasure combat/utensil climb combat:?cursed campfire/lift combat:arena combat exit",
                    "start combat event combat:timed campfire:*secret climb combat:cursed combat/utensil shop combat campfire/lift combat:treasure exit",
                },
                beasts = cellar
            });
            c.biomes.Add(new BiomeData
            {
                id = "bakery", tier = 2, rooms = Text(Rooms + "/bakery.txt"), goods = new[] { "fire_egg", "salamander_pepper" }, next = new[] { "basilisk" }, timedDoor = 160f, dark = new Color(0.16f, 0.085f, 0.06f), beasts = bakery,
                // the mice, then the belts come first by themselves: each shows its own thing before they mix
                graphs = new[]
                {
                    "start intro/mice combat:*secret campfire event combat:timed climb combat/utensil combat:treasure climb combat:arena campfire/lift combat exit",
                    "start intro/belt combat campfire:*secret event combat climb combat:cursed shop combat:treasure climb combat campfire/lift combat:arena exit",
                    "start intro/mice climb combat campfire:*secret combat:timed event combat/utensil climb combat:arena combat:?cursed campfire/lift combat:treasure exit",
                    "start intro/belt combat:treasure campfire:*secret climb event combat combat:arena combat/utensil climb shop campfire/lift combat exit",
                },
            });
            c.biomes.Add(new BiomeData { id = "basilisk", tier = 2, boss = "basilisk", skin = "bakery", backdrop = new[] { "bakery" }, rooms = Text(Rooms + "/basilisk.txt"), graphs = new[] { "boss" }, goods = new[] { "fire_egg", "salamander_pepper" }, dark = new Color(0.16f, 0.085f, 0.06f), beasts = new List<EnemyData> { basilisk } });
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

            Up("u_whisk", 30, kind: "utensil", gives: "whisk", goods: G("fire_egg", 1));
            Up("r_meringue", 25, kind: "recipe", gives: "meringue", goods: G("fire_egg", 1));
            Up("r_kharcho", 25, kind: "recipe", gives: "kharcho", goods: G("salamander_pepper", 1), guest: "goblin");
            Up("r_mustard", 20, kind: "recipe", gives: "mustard", goods: G("fire_egg", 1), guest: "goblin");
            Up("helmet", 30, 1, "portrait_goblin", goods: G("salamander_pepper", 1), guest: "goblin");
            Up("whetstone", 25, 3, "portrait_skeleton", goods: G("salamander_pepper", 1), guest: "skeleton");
            Up("scale_pot", 40, 1, "trophy_basilisk", goods: G("trophy_basilisk", 1));

            c.guests = new List<string> { "mimic", "skeleton", "goblin" };
            c.strings = new[] { Text(Strings + "/ui.csv"), Text(Strings + "/content.csv") };
            c.lines = Text(Strings + "/lines.csv");
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            return c;
        }
    }
}
