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

        /// <summary>What goes into the build: "demo", "ea" or "full" (Assets/Game/Data/stage.txt). The demo knows nothing of what comes later.</summary>
        static string Stage => File.ReadAllText(Dir + "/stage.txt").Trim();
        static bool Early => Stage switch { "demo" => false, "ea" or "full" => true, _ => throw new System.Exception("stage.txt: demo, ea or full") };
        static bool Full => Stage == "full";

        /// <summary>The graphs stand in the room files as the full game has them: before the second biome is there the fork is one arch, without keys their rooms hold a plain chest.</summary>
        static string Plan(string graph, string biome) { if (!Early) graph = graph.Replace("exit/fork", "exit").Replace(" fork", ""); return Full || Early && biome == "bakery" ? graph : graph.Replace(":key", ":treasure").Replace(" key", ""); }
        static string[] Graphs(string biome) => LevelGenerator.Graphs(File.ReadAllText(Rooms + "/" + biome + ".txt")).graphs.Select(g => Plan(g, biome)).ToArray();

        /// <summary>Pictures of what this stage does not have stay out of the build.</summary>
        static void Strip(Content c)
        {
            bool Known(string full) { string id = full.Replace("_rim", ""); return c.dishes.Any(d => id == "dish_" + d.id) || c.utensils.Any(u => id == "gadget_" + u.id || id == "gadget_" + u.id + "_shut") || c.weapons.Any(w => id == "weapon_" + w.id)
                || c.guests.Any(g => id == "guest_" + g || id == "portrait_" + g) || id is "portrait_tim" or "weapon_rack" || c.biomes.Any(b => b.goods.Any(g => id == "goods_" + g) || id == "trophy_" + b.boss); }
            string[] mine = { "dish_", "gadget_", "weapon_", "guest_", "portrait_", "goods_", "trophy_" }, skins = { "mine", "pantry", "garden", "king" };
            c.sprites.RemoveAll(s => mine.Any(s.name.StartsWith) && !Known(s.name) || skins.Any(k => s.name.StartsWith(k + "_") && c.biomes.All(b => b.id != k)) || s.name.StartsWith("cure_") && c.biomes.All(b => b.id != "throne"));
            c.textures.RemoveAll(t => skins.Any(k => t.name.StartsWith(k + "_") && c.biomes.All(b => b.id != k)));
        }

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
                d.id = id; d.cuisine = k; d.slot = s; d.a = a; d.b = b; d.c = n; d.starter = starter; d.fusion = d.signature = d.seasoning = false; d.guest = d.key = d.sharpen = ""; d.need = 0; d.flavor = Flavor.None; d.icon = Pic("dish_" + id);
                if (!d.icon) Debug.LogError("[Content] no picture for dish " + id);
                EditorUtility.SetDirty(d); c.dishes.Add(d);
            }
            Dish("pepper_steak", Cuisine.Spicy, DishSlot.Strike, 2f, 8f);
            Dish("hot_roll", Cuisine.Spicy, DishSlot.Roll, 1f);
            Dish("adjika", Cuisine.Spicy, DishSlot.Special, 2f, 3.5f);
            Dish("fiery_wings", Cuisine.Spicy, DishSlot.Passive, 4f, starter: false);
            Dish("sauerkraut", Cuisine.Ferment, DishSlot.Strike, 12f);
            Dish("kvass", Cuisine.Ferment, DishSlot.Special, 12f);
            Dish("pickled_utensil", Cuisine.Ferment, DishSlot.Utensil, 8f, 4f);
            Dish("kombucha", Cuisine.Ferment, DishSlot.Snack, 12f, starter: false);
            Dish("kharcho", Cuisine.Spicy, DishSlot.Snack, 3f, 1.8f, starter: false);
            Dish("mustard", Cuisine.Spicy, DishSlot.Utensil, 14f, 4f, starter: false);
            Dish("brine", Cuisine.Ferment, DishSlot.Roll, 12f);
            Dish("starter", Cuisine.Ferment, DishSlot.Passive, 33f);
            Dish("caramel_apple", Cuisine.Sweet, DishSlot.Strike, 3f);
            Dish("taffy", Cuisine.Sweet, DishSlot.Roll, 3f);
            Dish("lollipop", Cuisine.Sweet, DishSlot.Passive, 15f, 10f);
            Dish("cotton_candy", Cuisine.Sweet, DishSlot.Utensil, 3f);
            Dish("donut", Cuisine.Sweet, DishSlot.Snack, 10f, 40f, 12f);
            Dish("meringue", Cuisine.Sweet, DishSlot.Passive, 3f, starter: false);
            // two cuisines in one pot: takes the place of a card when both are cooked
            void Fusion(string id, Cuisine k, Cuisine second, float a) { Dish(id, k, DishSlot.Passive, a); var d = c.dishes[^1]; d.fusion = true; d.second = second; }
            Fusion("kimchi_bomb", Cuisine.Spicy, Cuisine.Ferment, 8f);
            Fusion("glazed_chili", Cuisine.Spicy, Cuisine.Sweet, 14f);
            if (Early)
            {
                void From(string guest, string id, Cuisine k, DishSlot s, float a, float b = 0f, float n = 0f) { Dish(id, k, s, a, b, n, false); c.dishes[^1].guest = guest; }
                From("frog", "fish_slap", Cuisine.Sea, DishSlot.Strike, 4f); From("frog", "broth_wave", Cuisine.Sea, DishSlot.Special, 10f, 4.5f); From("frog", "slippery_roll", Cuisine.Sea, DishSlot.Roll, 3f);
                From("frog", "octopus", Cuisine.Sea, DishSlot.Utensil, 2.5f); From("frog", "sushi", Cuisine.Sea, DishSlot.Snack, 10f);
                Dish("seaweed", Cuisine.Sea, DishSlot.Passive, 2f, starter: false); Dish("fish_oil", Cuisine.Sea, DishSlot.Passive, 2f, 1.8f, starter: false); Dish("oysters", Cuisine.Sea, DishSlot.Passive, 2f, starter: false);
                From("troll", "frost_strike", Cuisine.Ice, DishSlot.Strike, 22f); From("troll", "compote", Cuisine.Ice, DishSlot.Special, 45f); From("troll", "popsicle", Cuisine.Ice, DishSlot.Roll, 45f);
                From("troll", "frozen_veg", Cuisine.Ice, DishSlot.Utensil, 50f); From("troll", "ice_cream", Cuisine.Ice, DishSlot.Snack, 8f);
                Dish("crushed_ice", Cuisine.Ice, DishSlot.Passive, 1f, 1.5f, starter: false); Dish("aspic", Cuisine.Ice, DishSlot.Passive, 1f, starter: false); Dish("iceberg", Cuisine.Ice, DishSlot.Passive, 60f, starter: false);
                Dish("tikka", Cuisine.Spicy, DishSlot.Passive, 6f, starter: false); Dish("wasabi", Cuisine.Spicy, DishSlot.Roll, 3f, starter: false);
                Dish("blue_cheese", Cuisine.Ferment, DishSlot.Passive, 2f, 0.5f, starter: false); Dish("stinky_tofu", Cuisine.Ferment, DishSlot.Strike, 40f, starter: false);
                Dish("honey_cake", Cuisine.Sweet, DishSlot.Special, 4f, starter: false); Dish("syrup", Cuisine.Sweet, DishSlot.Passive, 2f, 0.85f, starter: false);
                Fusion("fire_ukha", Cuisine.Spicy, Cuisine.Sea, 20f); Fusion("pepper_ice_cream", Cuisine.Spicy, Cuisine.Ice, 3f); Fusion("stroganina", Cuisine.Sea, Cuisine.Ice, 1f); c.dishes.Find(x => x.id == "fire_ukha").b = 1f;
                // the crown of a cuisine: three of its dishes, the key one among them
                void Signature(string id, Cuisine k, string key, float a) { Dish(id, k, DishSlot.Passive, a, starter: false); var d = c.dishes[^1]; d.signature = true; d.key = key; }
                if (Full)
                {
                    Dish("shashlik", Cuisine.Spicy, DishSlot.Strike, 20f, 3.5f, starter: false); Dish("chili_oil", Cuisine.Spicy, DishSlot.Passive, 3f, starter: false); Dish("flambe", Cuisine.Spicy, DishSlot.Utensil, 3f, starter: false);
                    Dish("caviar", Cuisine.Sea, DishSlot.Passive, 50f, starter: false); From("fisherman", "fishing_net", Cuisine.Sea, DishSlot.Special, 7f); From("fisherman", "sea_breeze", Cuisine.Sea, DishSlot.Roll, 6f); Dish("fried_squid", Cuisine.Sea, DishSlot.Strike, 2f, starter: false);
                    From("vampire", "jelly", Cuisine.Sweet, DishSlot.Roll, 15f); From("vampire", "gingerbread", Cuisine.Sweet, DishSlot.Strike, 30f, 12f); From("vampire", "marshmallow", Cuisine.Sweet, DishSlot.Passive, 40f); Dish("jam_tart", Cuisine.Sweet, DishSlot.Utensil, 4f, starter: false);
                    Dish("aging_barrel", Cuisine.Ferment, DishSlot.Passive, 5f, starter: false); Dish("miso", Cuisine.Ferment, DishSlot.Passive, 2f, starter: false); Dish("kefir", Cuisine.Ferment, DishSlot.Snack, 10f, starter: false); Dish("natto", Cuisine.Ferment, DishSlot.Strike, 11f, starter: false);
                    From("yeti", "snow_cone", Cuisine.Ice, DishSlot.Roll, 35f); From("yeti", "frappe", Cuisine.Ice, DishSlot.Snack, 26f); From("yeti", "icicle_candy", Cuisine.Ice, DishSlot.Strike, 30f, 6f); Dish("eskimo", Cuisine.Ice, DishSlot.Passive, 25f, starter: false);
                    Fusion("salted_caramel", Cuisine.Sea, Cuisine.Sweet, 2f); Dish("chili_challenge", Cuisine.Spicy, DishSlot.Passive, 100f, starter: false);
                    // fusions of the later cuisines: each opens a mechanic of its own
                    Fusion("nachos", Cuisine.Spicy, Cuisine.Cheese, 1f); Fusion("fire_espresso", Cuisine.Spicy, Cuisine.Coffee, 1f); Fusion("fish_pie", Cuisine.Sea, Cuisine.Bakery, 1f);
                    Fusion("honey_cheese_plate", Cuisine.Cheese, Cuisine.Sweet, 1f); Fusion("adjarian_khachapuri", Cuisine.Cheese, Cuisine.Bakery, 1f); Fusion("latte", Cuisine.Cheese, Cuisine.Coffee, 1f);
                    Fusion("tiramisu", Cuisine.Coffee, Cuisine.Sweet, 60f); c.dishes[^1].b = 3f; Fusion("ice_latte", Cuisine.Ice, Cuisine.Coffee, 1f); Fusion("okroshka", Cuisine.Ferment, Cuisine.Bakery, 1f);
                    // the three later cuisines: they come with the runs (Guests.Later), not with a guest
                    Dish("mozzarella", Cuisine.Cheese, DishSlot.Strike, 4f, starter: false); Dish("fondue", Cuisine.Cheese, DishSlot.Special, 3.5f, starter: false); Dish("khachapuri_boat", Cuisine.Cheese, DishSlot.Roll, 4f, starter: false);
                    Dish("cheese_sticks", Cuisine.Cheese, DishSlot.Strike, 100f, starter: false); Dish("four_cheese", Cuisine.Cheese, DishSlot.Passive, 50f, starter: false); Dish("suluguni", Cuisine.Cheese, DishSlot.Passive, 4f, starter: false);
                    Dish("raclette", Cuisine.Cheese, DishSlot.Utensil, 8f, starter: false); Dish("syrnik", Cuisine.Cheese, DishSlot.Snack, 2f, starter: false); Dish("cheese_casserole", Cuisine.Cheese, DishSlot.Passive, 15f, starter: false);
                    Dish("mousetrap_cheese", Cuisine.Cheese, DishSlot.Passive, 40f, 20f, starter: false);
                    Dish("espresso", Cuisine.Coffee, DishSlot.Strike, 15f, starter: false); Dish("cappuccino", Cuisine.Coffee, DishSlot.Passive, 2f, 1f, starter: false); Dish("ristretto", Cuisine.Coffee, DishSlot.Roll, 1f, 2f, starter: false);
                    Dish("raf", Cuisine.Coffee, DishSlot.Utensil, 8f, starter: false); Dish("turka", Cuisine.Coffee, DishSlot.Special, 20f, starter: false); Dish("coffee_to_go", Cuisine.Coffee, DishSlot.Snack, 2f, starter: false);
                    Dish("americano", Cuisine.Coffee, DishSlot.Passive, 2f, starter: false); Dish("choco_beans", Cuisine.Coffee, DishSlot.Strike, 50f, starter: false); Dish("cold_brew", Cuisine.Coffee, DishSlot.Passive, 50f, 2f, starter: false);
                    Dish("fifth_cup", Cuisine.Coffee, DishSlot.Passive, 8f, 25f, starter: false);
                    Dish("meat_pie", Cuisine.Bakery, DishSlot.Strike, 30f, starter: false); Dish("kolobok", Cuisine.Bakery, DishSlot.Utensil, 10f, 3f, starter: false); Dish("bagel", Cuisine.Bakery, DishSlot.Roll, 1f, starter: false);
                    Dish("karavai", Cuisine.Bakery, DishSlot.Special, 50f, starter: false); Dish("baguette", Cuisine.Bakery, DishSlot.Strike, 2f, starter: false); Dish("kolobok_buns", Cuisine.Bakery, DishSlot.Passive, 3f, starter: false);
                    Dish("puff_pastry", Cuisine.Bakery, DishSlot.Passive, 3f, starter: false); Dish("kulebyaka", Cuisine.Bakery, DishSlot.Snack, 100f, 4f, starter: false); Dish("rusks", Cuisine.Bakery, DishSlot.Passive, 1.2f, starter: false);
                    Dish("burnt", Cuisine.Bakery, DishSlot.Passive, 2f, 3f, starter: false);
                    Signature("leviathan", Cuisine.Sea, "fish_slap", 22f); Signature("jubilee_cake", Cuisine.Sweet, "caramel_apple", 15f); Signature("permafrost", Cuisine.Ice, "frost_strike", 20f);
                    Signature("cheese_wheel", Cuisine.Cheese, "cheese_sticks", 2f); Signature("night_shift", Cuisine.Coffee, "turka", 3f); Signature("giant_karavai", Cuisine.Bakery, "karavai", 4f);
                }
                Signature("dragon_chili", Cuisine.Spicy, "pepper_steak", 20f); c.dishes[^1].b = 4f; Signature("king_barrel", Cuisine.Ferment, "sauerkraut", 14f);
                if (Full)
                {
                    // seasonings: no slot, no cuisine; offered at half their flavor, working at the whole of it
                    void Season(string id, Flavor f, int need) { Dish(id, Cuisine.Spicy, DishSlot.Passive, need); var d = c.dishes[^1]; d.seasoning = true; d.flavor = f; d.need = need; }
                    Season("season_hot", Flavor.Hot, 5); Season("season_salt", Flavor.Salty, 4); Season("season_sour", Flavor.Sour, 3); Season("season_bitter", Flavor.Bitter, 3);
                    Season("season_sweet", Flavor.Sweet, 4); Season("season_umami", Flavor.Umami, 4); Season("season_balance", Flavor.None, 2);
                    // sharpenings: two for every gadget and weapon style that was only numbers
                    void Sharpen(string id, string what) { Dish(id, Cuisine.Spicy, DishSlot.Passive, 1f); c.dishes[^1].sharpen = what; }
                    foreach (var (id, what) in new[] { ("sh_toast_lift", "toaster"), ("sh_toast_burn", "toaster"), ("sh_whisk_foam", "whisk"), ("sh_whisk_drag", "whisk"), ("sh_pop_caramel", "popcorn"), ("sh_pop_follow", "popcorn"),
                        ("sh_grind_spit", "meat_grinder"), ("sh_grind_cutlet", "meat_grinder"), ("sh_iron_hot", "pan/iron"), ("sh_iron_weight", "pan/iron"), ("sh_marble_bowl", "rolling_pin/marble"), ("sh_marble_cold", "rolling_pin/marble"),
                        ("sh_bread_dough", "pizza_peel/bread"), ("sh_bread_crust", "pizza_peel/bread"), ("sh_chili_smoke", "pepper_mill/chili"), ("sh_chili_flare", "pepper_mill/chili"), ("sh_black_pull", "pepper_mill/black"), ("sh_black_stun", "pepper_mill/black"),
                        ("sh_dumpling_flat", "rolling_pin/dumpling"), ("sh_dumpling_throw", "rolling_pin/dumpling"), ("sh_glass_double", "rolling_pin/cut_glass"), ("sh_glass_cuts", "rolling_pin/cut_glass") }) Sharpen(id, what);
                }
                // every dish has one taste (the seasonings count them)
                foreach (var id in "pepper_steak hot_roll adjika fiery_wings kharcho chili_oil tikka flambe chili_challenge".Split(' ')) { var d = c.dishes.Find(x => x.id == id); if (d) d.flavor = Flavor.Hot; }
                foreach (var id in "fish_slap slippery_roll sushi seaweed fish_oil oysters caviar sea_breeze pickled_utensil brine aging_barrel icicle_candy mozzarella khachapuri_boat cheese_sticks suluguni mousetrap_cheese bagel karavai baguette rusks".Split(' ')) { var d = c.dishes.Find(x => x.id == id); if (d) d.flavor = Flavor.Salty; }
                foreach (var id in "caramel_apple taffy lollipop cotton_candy donut meringue honey_cake syrup jelly gingerbread marshmallow compote popsicle ice_cream crushed_ice snow_cone eskimo syrnik cappuccino raf choco_beans kolobok kolobok_buns puff_pastry".Split(' ')) { var d = c.dishes.Find(x => x.id == id); if (d) d.flavor = Flavor.Sweet; }
                foreach (var id in "jam_tart sauerkraut kvass kombucha starter blue_cheese kefir cheese_casserole".Split(' ')) { var d = c.dishes.Find(x => x.id == id); if (d) d.flavor = Flavor.Sour; }
                foreach (var id in "mustard wasabi iceberg frappe espresso ristretto turka coffee_to_go americano cold_brew fifth_cup".Split(' ')) { var d = c.dishes.Find(x => x.id == id); if (d) d.flavor = Flavor.Bitter; }
                foreach (var id in "shashlik broth_wave octopus fishing_net fried_squid stinky_tofu miso natto frost_strike frozen_veg aspic fondue four_cheese raclette meat_pie kulebyaka burnt".Split(' ')) { var d = c.dishes.Find(x => x.id == id); if (d) d.flavor = Flavor.Umami; }

            }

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
            Content.I.utensils.Find(u => u.id == "whisk").blow = DataBuilder.Atk("Attacks/whisk", true, a => { a.damage = 6; a.hitstopFrames = 1; a.knockDistance = 0.12f; a.knockTime = 0.08f; a.stun = 0.18f; a.shake = 0.08f; a.rumbleHigh = 0.15f; a.hitSfx = "body_thud"; });

            if (Early)
            {
                Gadget("mixer", 14f, 4f, 2.4f, starter: false); Gadget("freezer_box", 16f, 30f, 3f, starter: false); Gadget("skewers", 12f, 12f, 8f, starter: false);
                Gadget("mustard_jar", 10f, 14f, 3.5f, starter: false); Gadget("kitchen_timer", 18f, 0f, 4f, starter: false); Gadget("grater", 13f, 10f, 3f, starter: false);
            }

            if (Full)
            {
                Gadget("jam_bomb", 11f, 16f, 6f, starter: false); Gadget("popcorn", 15f, 5f, 4.5f, starter: false); Gadget("dough_ball", 10f, 18f, 3f, starter: false); Gadget("cheese", 14f, 0f, 4.5f, starter: false);
                Gadget("fan", 14f, 0f, 3f, starter: false); Gadget("tureen", 24f, 2f, 5f, starter: false); Gadget("meat_grinder", 13f, 5f, 3.2f, starter: false); Gadget("tray_wall", 13f, 8f, 5f, starter: false);
            }

            // ---------------------------------------------------------------- weapons
            c.weapons.Clear();
            WeaponAspect Style(string id, float tempo, float dmg, string rule = "", float knock = 1f, float stun = 1f, float reach = 1f) => new() { id = id, tempo = tempo, damage = dmg, rule = rule, knock = knock, stun = stun, reach = reach };
            var pan = Asset<WeaponData>(Dir + "/Weapons/pan.asset");
            pan.id = "pan"; pan.prefix = "tim_"; pan.combo = new[] { set.pan1, set.pan2, set.pan3 }; pan.counter = set.counter; pan.toss = set.toss; pan.plop = set.plop; pan.special = "bong"; pan.aspects = Early ? new[] { Style("iron", 0.85f, 1.15f, stun: 1.5f), Style("nonstick", 1.15f, 0.92f, "slide") } : new WeaponAspect[0]; EditorUtility.SetDirty(pan); c.weapons.Add(pan);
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
                Cut("cleaver-1", "tim_cleaver_attack-1", 7f, 2, 0.2f), Cut("cleaver-2", "tim_cleaver_attack-2", 7f, 2, 0.2f), Cut("cleaver-3", "tim_cleaver_attack-3", 8f, 3, 0.25f), Cut("cleaver-4", "tim_cleaver_attack-4", 8f, 3, 0.25f),
                Cut("cleaver-5", "tim_cleaver_attack-5", 19f, 6, 1.1f, a => { Heavy(a); a.power = 1; a.stun = 0.7f; a.knockTime = 0.22f; a.comboFromMs = 9999; a.lungeDistance = 0.35f; a.hitboxSize = new Vector2(2f, 1.9f); }),
            };
            cl.counter = Cut("cleaver-counter", "tim_cleaver_attack-4", 24f, 7, 1.2f, a => { Heavy(a); a.power = 3; a.stun = 1f; a.knockTime = 0.24f; a.comboFromMs = 260; a.lungeDistance = 0.5f; a.magnetRange = 3f; a.hitboxOffset = new Vector2(1.05f, 0.9f); a.hitboxSize = new Vector2(2.1f, 1.9f); });
            cl.toss = Cut("cleaver-toss", "tim_cleaver_attack-2", 8f, 4, 0.12f, a => { a.power = 1; a.launch = 11.5f; a.stun = 0.75f; a.knockTime = 0.2f; a.hitboxOffset = new Vector2(0.9f, 1.2f); a.hitboxSize = new Vector2(1.8f, 2.4f); });
            cl.plop = Cut("cleaver-plop", "tim_cleaver_plop-land", 15f, 8, 0.9f, a => { Heavy(a); a.power = 2; a.stun = 1f; a.activeMs = 60; a.knockTime = 0.22f; a.hitboxOffset = new Vector2(0f, 0.45f); a.hitboxSize = new Vector2(3f, 1.1f); a.shake = 0.6f; a.bowls = false; });
            cl.throwing = Cut("cleaver-throw", "tim_cleaver_throw", 10f, 2, 0.4f, a => { a.stun = 0.3f; a.knockTime = 0.14f; });
            cl.aspects = Early ? new[] { Style("butcher", 0.85f, 1.2f, "crit"), Style("fillet", 1f, 0.9f, "long") } : new WeaponAspect[0];
            EditorUtility.SetDirty(cl); c.weapons.Add(cl);
            if (Early)
            {
                // the siphon: caps from afar, weaker than any blade and safer than all of them
                AttackData Cap(string n, string anim, float dmg, float speed, System.Action<AttackData> more = null) => Cut(n, anim, dmg, 2, 0.35f, a => { a.shot = speed; a.cuts = 0; a.comboFromMs = 200; a.lungeDistance = 0f; a.magnetRange = 0f; a.shake = 0.08f; a.rumbleHigh = 0.2f; a.swingSfx = "cap_pop"; a.hitSfx = "cap_hit"; more?.Invoke(a); });
                var si = Asset<WeaponData>(Dir + "/Weapons/siphon.asset"); si.id = "siphon"; si.prefix = "tim_siphon_"; si.special = "jet";
                si.combo = new[] { Cap("siphon-1", "tim_siphon_attack-1", 5f, 17f), Cap("siphon-2", "tim_siphon_attack-2", 5f, 17f), Cap("siphon-3", "tim_siphon_attack-3", 11f, 15f, a => { Heavy(a); a.bowls = false; a.lungeDistance = 0f; a.power = 1; a.stun = 0.7f; a.knockDistance = 1f; a.comboFromMs = 9999; a.swingSfx = "cap_pop"; a.hitSfx = "cap_hit"; a.shake = 0.25f; }) };
                si.counter = Cap("siphon-counter", "tim_siphon_attack-2", 20f, 20f, a => { Heavy(a); a.bowls = false; a.lungeDistance = 0f; a.power = 3; a.stun = 1f; a.knockDistance = 1.3f; a.comboFromMs = 260; a.swingSfx = "cap_pop"; a.hitSfx = "cap_hit"; });
                si.toss = Cut("siphon-toss", "tim_siphon_attack-4", 7f, 4, 0.12f, a => { a.cuts = 0; a.power = 1; a.launch = 11.5f; a.stun = 0.75f; a.knockTime = 0.2f; a.hitboxOffset = new Vector2(0.8f, 1.2f); a.hitboxSize = new Vector2(1.6f, 2.4f); a.swingSfx = "swing"; a.hitSfx = "glaze_hit"; });
                si.plop = Cut("siphon-plop", "tim_siphon_plop-land", 13f, 8, 0.9f, a => { Heavy(a); a.cuts = 0; a.power = 2; a.stun = 1f; a.activeMs = 60; a.knockTime = 0.22f; a.hitboxOffset = new Vector2(0f, 0.45f); a.hitboxSize = new Vector2(3f, 1.1f); a.shake = 0.6f; a.bowls = false; a.wets = 4f; a.hitSfx = "splash"; });
                si.throwing = Cut("siphon-jet", "tim_siphon_throw", 8f, 4, 3.2f, a => { a.cuts = 0; a.power = 2; a.stun = 0.5f; a.stunsHeavy = true; a.knockTime = 0.3f; a.wets = 5f; });
                si.aspects = new[] { Style("cola", 1f, 1f, "cola"), Style("tonic", 1f, 0.85f, "tonic") };
                EditorUtility.SetDirty(si); c.weapons.Add(si);
                // the rolling pin: three slow blows, the last one rolls the beast out like dough
                AttackData Roll(string n, string anim, float dmg, float knock, System.Action<AttackData> more = null) => Cut(n, anim, dmg, 6, knock, a => { Heavy(a); a.cuts = 0; a.power = 1; a.stun = 0.45f; a.knockTime = 0.2f; a.comboFromMs = 340; a.lungeDistance = 0.4f; a.hitboxOffset = new Vector2(1.1f, 0.95f); a.hitboxSize = new Vector2(2.1f, 1.9f); a.bowls = false; a.stunsHeavy = false; a.hitSfx = "pin_hit"; more?.Invoke(a); });
                var pn = Asset<WeaponData>(Dir + "/Weapons/rolling_pin.asset"); pn.id = "rolling_pin"; pn.prefix = "tim_pin_"; pn.special = "roll";
                pn.combo = new[] { Roll("pin-1", "tim_pin_attack-1", 16f, 0.7f), Roll("pin-2", "tim_pin_attack-2", 16f, 0.9f), Roll("pin-3", "tim_pin_attack-3", 30f, 0.2f, a => { a.hitstopFrames = 9; a.stunsHeavy = true; a.stun = 2f; a.flatten = 2f; a.comboFromMs = 9999; a.shake = 0.6f; }) };
                pn.counter = Roll("pin-counter", "tim_pin_attack-4", 34f, 0.4f, a => { a.hitstopFrames = 8; a.power = 3; a.stunsHeavy = true; a.stun = 1.4f; a.flatten = 1.4f; a.magnetRange = 3f; a.comboFromMs = 300; });
                pn.toss = Roll("pin-toss", "tim_pin_attack-4", 11f, 0.12f, a => { a.launch = 12f; a.stun = 0.8f; a.hitboxOffset = new Vector2(0.9f, 1.2f); a.hitboxSize = new Vector2(1.9f, 2.4f); });
                pn.plop = Roll("pin-plop", "tim_pin_plop-land", 22f, 1f, a => { a.hitstopFrames = 9; a.power = 2; a.stunsHeavy = true; a.stun = 1.1f; a.activeMs = 60; a.hitboxOffset = new Vector2(0f, 0.45f); a.hitboxSize = new Vector2(3.4f, 1.1f); a.shake = 0.7f; });
                pn.throwing = Roll("pin-roll", "tim_pin_throw", 14f, 0.8f, a => { a.hitstopFrames = 4; a.power = 2; a.stunsHeavy = true; a.stun = 1.6f; a.flatten = 1.6f; });
                pn.aspects = new[] { Style("marble", 0.88f, 1.2f, knock: 1.4f), Style("dumpling", 1.25f, 0.85f, reach: 0.7f) };
                EditorUtility.SetDirty(pn); c.weapons.Add(pn);
            }

            if (Full)
            {
                // third styles, and the two last weapons
                void Third(string id, WeaponAspect s) { var w = c.weapons.Find(x => x.id == id); w.aspects = w.aspects.Append(s).ToArray(); EditorUtility.SetDirty(w); }
                Third("pan", Style("pancake", 1f, 1f, "boomerang")); Third("cleaver", Style("cheese", 1f, 0.95f, "notches")); Third("siphon", Style("cider", 1f, 0.95f, "cider")); Third("rolling_pin", Style("cut_glass", 1f, 1f, "wave"));
                pan.throwing = Cut("pan-throw", "tim_cleaver_throw", 12f, 3, 0.6f, a => { a.cuts = 0; a.stun = 0.4f; a.hitSfx = "pan_bong"; a.knockTime = 0.16f; });
                var pm = Asset<WeaponData>(Dir + "/Weapons/pepper_mill.asset"); pm.id = "pepper_mill"; pm.prefix = "tim_mill_"; pm.special = "sneeze";
                AttackData Lid(string n, string anim, float dmg, System.Action<AttackData> more = null) => Cut(n, anim, dmg, 3, 0.35f, a => { a.cuts = 0; a.hitboxOffset = new Vector2(0.8f, 0.95f); a.hitboxSize = new Vector2(1.4f, 1.6f); a.swingSfx = "swing"; a.hitSfx = "cap_hit"; more?.Invoke(a); });
                pm.combo = new[] { Lid("mill-1", "tim_mill_attack-1", 9f), Lid("mill-2", "tim_mill_attack-2", 9f), Lid("mill-3", "tim_mill_attack-3", 16f, a => { Heavy(a); a.hitstopFrames = 6; a.bowls = false; a.power = 1; a.stun = 0.7f; a.knockDistance = 1f; a.comboFromMs = 9999; }) };
                pm.counter = Lid("mill-counter", "tim_mill_attack-2", 24f, a => { Heavy(a); a.hitstopFrames = 7; a.bowls = false; a.power = 3; a.stun = 1f; a.knockDistance = 1.2f; a.comboFromMs = 260; a.lungeDistance = 0.5f; a.magnetRange = 3f; });
                pm.toss = Lid("mill-toss", "tim_mill_attack-3", 8f, a => { a.power = 1; a.launch = 11.5f; a.stun = 0.75f; a.knockTime = 0.2f; a.hitboxOffset = new Vector2(0.9f, 1.2f); a.hitboxSize = new Vector2(1.7f, 2.4f); });
                pm.plop = Lid("mill-plop", "tim_mill_plop-land", 15f, a => { Heavy(a); a.hitstopFrames = 8; a.power = 2; a.stun = 1f; a.activeMs = 60; a.knockTime = 0.22f; a.knockDistance = 0.9f; a.hitboxOffset = new Vector2(0f, 0.45f); a.hitboxSize = new Vector2(3f, 1.1f); a.shake = 0.6f; a.bowls = false; });
                pm.throwing = Lid("mill-sneeze", "tim_mill_throw", 4f, a => { a.power = 2; a.stunsHeavy = true; a.stun = 1f; }); pm.stream = Lid("mill-stream", "tim_mill_spray", 4f, a => { a.stun = 0.18f; a.knockDistance = 0.12f; a.shake = 0.03f; });
                pm.aspects = new[] { Style("chili", 1f, 1f, "chili"), Style("black", 1f, 1f, "black"), Style("white", 1f, 0.95f, "white", reach: 1.47f) }; EditorUtility.SetDirty(pm); c.weapons.Add(pm);
                var pp = Asset<WeaponData>(Dir + "/Weapons/pizza_peel.asset"); pp.id = "pizza_peel"; pp.prefix = "tim_peel_"; pp.special = "oven";
                AttackData Peel(string n, string anim, float dmg, float knock, System.Action<AttackData> more = null) => Cut(n, anim, dmg, 4, knock, a => { a.cuts = 0; a.comboFromMs = 240; a.stun = 0.35f; a.knockTime = 0.16f; a.lungeDistance = 0.25f; a.hitboxOffset = new Vector2(1.35f, 0.95f); a.hitboxSize = new Vector2(2.6f, 1.7f); a.magnetRange = 2.6f; a.swingSfx = "swing"; a.hitSfx = "peel_hit"; more?.Invoke(a); });
                pp.combo = new[] { Peel("peel-1", "tim_peel_attack-1", 13f, 0.5f), Peel("peel-2", "tim_peel_attack-2", 11f, 0.15f, a => { a.power = 1; a.launch = 10.5f; a.stun = 0.7f; a.hitboxOffset = new Vector2(1.2f, 1.2f); a.hitboxSize = new Vector2(2.2f, 2.3f); }), Peel("peel-3", "tim_peel_attack-3", 24f, 1.7f, a => { Heavy(a); a.hitstopFrames = 7; a.bowls = true; a.power = 1; a.stun = 0.7f; a.knockTime = 0.24f; a.comboFromMs = 9999; a.swingSfx = "swing_heavy"; a.hitSfx = "peel_hit"; }) };
                pp.counter = Peel("peel-counter", "tim_peel_attack-3", 28f, 1.6f, a => { Heavy(a); a.hitstopFrames = 8; a.power = 3; a.stun = 1f; a.knockTime = 0.24f; a.comboFromMs = 280; a.lungeDistance = 0.5f; a.magnetRange = 3.2f; a.hitSfx = "peel_hit"; });
                pp.toss = Peel("peel-toss", "tim_peel_attack-2", 11f, 0.12f, a => { a.power = 1; a.launch = 12f; a.stun = 0.8f; a.knockTime = 0.2f; a.hitboxOffset = new Vector2(1.1f, 1.3f); a.hitboxSize = new Vector2(2.2f, 2.6f); });
                pp.plop = Peel("peel-plop", "tim_peel_plop-land", 17f, 0.9f, a => { Heavy(a); a.hitstopFrames = 8; a.power = 2; a.stun = 1f; a.activeMs = 60; a.knockTime = 0.22f; a.hitboxOffset = new Vector2(0f, 0.45f); a.hitboxSize = new Vector2(3.4f, 1.1f); a.shake = 0.6f; a.bowls = false; });
                pp.throwing = Peel("peel-oven", "tim_peel_throw", 22f, 1f);
                pp.aspects = new[] { Style("master", 1f, 1f, "spin"), Style("bread", 0.84f, 1.1f, stun: 2f, reach: 1.25f), Style("baker", 1f, 0.95f, "baker") }; EditorUtility.SetDirty(pp); c.weapons.Add(pp);
            }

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
                e.attack = set.slimePlop; e.attack2 = spit; e.provision = 1; e.likes = "y"; e.minDepth = 0.12f; e.frequency = 0.7f; e.most = 2;
            });
            set.toad.attack2 = DataBuilder.Atk("Attacks/toad-flop", true, a => { a.warnSfx = "warn_flop"; a.windup = 0.7f; a.punishWindow = 1f; a.damage = 12; a.knockDistance = 0.7f; a.knockTime = 0.2f; a.hitstopFrames = 6; a.blockable = true; });
            var cellar = new List<EnemyData> { set.slime, set.toad, set.mole, honey };
            // ---- the bakeries: fast small things, a ram, a threat from above and one slow anchor
            AttackData Blow(string n, string warn, float windup, float punish, float dmg, float knock, bool block = true) => DataBuilder.Atk("Attacks/" + n, true, a => { a.warnSfx = warn; a.windup = windup; a.punishWindow = punish; a.damage = dmg; a.knockDistance = knock; a.knockTime = 0.2f; a.hitstopFrames = 6; a.blockable = block; });
            EnemyData Beast(string id, string likes, float hp, Weight w, float speed, float notice, float range, Vector2 size, AttackData atk, System.Action<EnemyData> more = null) => DataBuilder.En("Enemies/" + id, true, e => { e.id = id; e.likes = likes; e.hp = hp; e.weight = w; e.moveSpeed = speed; e.noticeRange = notice; e.attackRange = range; e.bodySize = size; e.attack = atk; e.provision = 1; more?.Invoke(e); });
            var mouse = Beast("ash-mouse", "r", 16f, Weight.Light, 6f, 8f, 3.4f, new Vector2(0.75f, 0.55f), Blow("mouse-bite", "warn_mouse", 0.5f, 0.5f, 7f, 0.4f), e => { e.pack = 3; e.provision = 0; e.frequency = 1.1f; });
            var sal = Beast("oven-salamander", "d", 58f, Weight.Light, 3.2f, 9f, 8f, new Vector2(1.7f, 0.7f), Blow("salamander-dash", "warn_salamander", 0.7f, 0.9f, 14f, 1f));
            var hen = Beast("fire-hen", "f", 36f, Weight.Light, 6.5f, 8f, 4f, new Vector2(1f, 1f), Blow("hen-dive", "warn_hen", 0.7f, 1.2f, 13f, 0.7f), e => { e.flies = true; e.minDepth = 0.25f; e.attack2 = Blow("hen-egg", "warn_hen", 0.8f, 0f, 8f, 0.4f); });
            var dough = Beast("dough-toad", "o", 110f, Weight.Heavy, 3f, 7f, 5f, new Vector2(1.5f, 1.25f), Blow("dough-slap", "warn_dough", 0.8f, 1.2f, 18f, 0.9f), e => { e.minDepth = 0.45f; e.frequency = 0.6f; });
            var bakery = new List<EnemyData> { mouse, sal, hen, dough };
            var basilisk = Beast("oven-basilisk", "z", 4000f, Weight.Heavy, 2.2f, 15f, 6f, new Vector2(3.4f, 3f), Blow("basilisk-spit", "warn_spit", 0.8f, 1f, 14f, 0.7f), e => e.provision = 12);
            Blow("basilisk-tail", "warn_tail", 0.8f, 1.4f, 18f, 1.4f); Blow("basilisk-heat", "warn_heat", 1.2f, 3f, 16f, 0.4f, false); Blow("basilisk-gaze", "warn_gaze", 1f, 1.6f, 20f, 0.8f, false);
            c.enemies = cellar.Concat(bakery).Append(basilisk).ToList();
            var mine = new List<EnemyData>(); var pantry = new List<EnemyData>(); EnemyData crab = null, mammoth = null;
            if (Early)
            {
                var puff = Beast("puffball-mouse", "p", 14f, Weight.Light, 5.6f, 8f, 3.4f, new Vector2(0.75f, 0.6f), Blow("puffball-bite", "warn_mouse", 0.5f, 0.5f, 6f, 0.4f), e => { e.pack = 2; e.provision = 0; e.minDepth = 0.66f; e.frequency = 0.8f; e.needs = "boss:"; e.attack2 = Blow("puffball-puff", "warn_puff", 0.6f, 0f, 8f, 0.5f, false); });
                cellar.Add(puff);
                // ---- the flooded mine: a shield, a thread across the screen, an ambush and slow bubbles
                var cray = Beast("crayfish", "k", 80f, Weight.Heavy, 1.9f, 8f, 2.6f, new Vector2(1.2f, 1.15f), Blow("crayfish-pound", "warn_crayfish", 0.7f, 1.1f, 15f, 0.9f));
                var eel = Beast("eel", "g", 34f, Weight.Light, 4.4f, 10f, 7f, new Vector2(1.2f, 0.5f), Blow("eel-zap", "warn_eel", 0.6f, 1.1f, 12f, 0.5f), e => { e.flies = true; e.minDepth = 0.12f; });
                var angler = Beast("angler", "n", 95f, Weight.Heavy, 1.7f, 6f, 2.2f, new Vector2(1.4f, 1.2f), Blow("angler-snap", "warn_angler", 0.6f, 1.3f, 18f, 0.8f, false), e => { e.minDepth = 0.45f; e.frequency = 0.7f; });
                var bog = Beast("bog-toad", "q", 105f, Weight.Heavy, 2.6f, 10f, 9f, new Vector2(1.5f, 1.2f), Blow("bog-bubbles", "warn_bog", 0.8f, 1.2f, 6f, 0.1f, false), e => { e.minDepth = 0.45f; e.frequency = 0.6f; });
                mine.AddRange(new[] { cray, eel, angler, bog });
                // ---- the ice pantry: hops, ricochets, stolen food, slippery floor and snowballs
                AttackData Cold(AttackData a, float chill) { a.chill = chill; EditorUtility.SetDirty(a); return a; }
                var rabbit = Beast("rabbit", "x", 48f, Weight.Light, 3.2f, 9f, 7f, new Vector2(1f, 0.85f), Blow("rabbit-hops", "warn_rabbit", 0.6f, 0.9f, 11f, 0.7f));
                var shrimp = Beast("shrimp", "i", 30f, Weight.Light, 2.8f, 10f, 9f, new Vector2(0.8f, 0.85f), Blow("shrimp-ricochet", "warn_shrimp", 0.7f, 1f, 10f, 0.5f));
                var moth = Beast("moth", "w", 38f, Weight.Light, 4f, 9f, 5f, new Vector2(0.95f, 0.8f), Cold(Blow("moth-frost", "warn_moth", 0.7f, 1f, 6f, 0.2f, false), 2.5f), e => { e.flies = true; e.minDepth = 0.3f; e.attack2 = Blow("moth-basket", "warn_moth_dive", 0.8f, 0f, 0f, 0.2f); });
                var frost = Beast("frost-slime", "u", 54f, Weight.Light, 2.4f, 8f, 3.2f, new Vector2(1.3f, 0.85f), Blow("frost-plop", "warn_frost", 0.6f, 0.7f, 12f, 0.7f), e => e.attack2 = Blow("frost-slide", "warn_slide", 0.6f, 0.7f, 11f, 0.8f));
                var snow = Beast("snow-mole", "y", 46f, Weight.Light, 3.4f, 9f, 8f, set.mole.bodySize, Blow("snow-burst", "warn_mole", 0.6f, 1.1f, 14f, 0.6f, false), e => { e.minDepth = 0.35f; e.attack2 = Cold(Blow("snow-ball", "warn_snowball", 0.8f, 0f, 9f, 0.4f), 2f); e.frequency = 0.8f; });
                pantry.AddRange(new[] { rabbit, shrimp, moth, frost, snow });
                crab = Beast("crab-foreman", "z", 5300f, Weight.Heavy, 2f, 15f, 5f, new Vector2(4.2f, 3.8f), Blow("crab-ram", "warn_ram", 0.9f, 1.8f, 18f, 1.6f, false), e => e.provision = 12);
                Blow("crab-slam", "warn_slam", 0.8f, 1.3f, 20f, 1f, false); Blow("crab-roof", "warn_roof", 0.9f, 1.4f, 15f, 0.4f, false); Blow("crab-leap", "warn_leap", 0.8f, 1.3f, 18f, 0.9f, false);
                mammoth = Beast("icicle-mammoth", "z", 6600f, Weight.Heavy, 2.2f, 15f, 6f, new Vector2(3.9f, 3.6f), Blow("mammoth-ram", "warn_slide_big", 0.9f, 2.2f, 19f, 1.6f, false), e => e.provision = 14);
                Cold(Blow("mammoth-icicle", "warn_trunk", 0.8f, 1.1f, 13f, 0.5f), 1.5f); Cold(Blow("mammoth-roar", "warn_roar", 1f, 1.4f, 15f, 0.4f, false), 1.5f); Blow("mammoth-stomp", "warn_stomp", 0.8f, 1.3f, 14f, 0.7f, false); Cold(Blow("mammoth-sulk", "warn_sulk", 0.8f, 2f, 12f, 0.8f, false), 2f);
                c.enemies = cellar.Concat(bakery).Append(basilisk).Concat(mine).Append(crab).Concat(pantry).Append(mammoth).ToList();
            }
            var garden = new List<EnemyData>(); var royal = new List<EnemyData>(); EnemyData sundew = null, king = null;
            if (Full)
            {
                // ---- the garden: a trap that is alive, a sting from the corner, a web from above
                var trap = Beast("flytrap", "f", 85f, Weight.Heavy, 0f, 7f, 2f, new Vector2(1.1f, 1.5f), Blow("flytrap-snap", "warn_flytrap", 0.6f, 1.4f, 14f, 0.2f, false));
                var wasp = Beast("pepper-wasp", "w", 30f, Weight.Light, 5f, 10f, 6f, new Vector2(0.9f, 0.8f), Blow("wasp-dive", "warn_wasp", 0.6f, 1.2f, 11f, 0.6f), e => { e.flies = true; e.pack = 2; });
                var spider = Beast("pumpkin-spider", "g", 62f, Weight.Light, 3f, 9f, 9f, new Vector2(1.2f, 0.85f), Blow("spider-drop", "warn_spider", 0.6f, 1.1f, 13f, 0.6f), e => { e.flies = true; e.minDepth = 0.3f; e.attack2 = Blow("spider-web", "warn_web", 0.7f, 0.5f, 5f, 0.1f); });
                var nectar = Beast("nectar-toad", "t", 100f, Weight.Heavy, 2.8f, 8f, 5f, set.toad.bodySize, Blow("nectar-cloud", "warn_toad", 0.8f, 1f, 0f, 0f, false), e => { e.minDepth = 0.3f; e.frequency = 0.6f; });
                var thorn = Beast("thorn-mole", "m", 48f, Weight.Light, 3.4f, 9f, 8f, set.mole.bodySize, Blow("thorn-burst", "warn_mole", 0.6f, 1.1f, 14f, 0.6f, false), e => { e.minDepth = 0.35f; e.frequency = 0.8f; });
                Blow("thorn-fan", "warn_mole", 0.5f, 0f, 8f, 0.4f);
                garden.AddRange(new[] { trap, wasp, spider, nectar, thorn });
                // ---- the King's own game: everything the other floors have, fed for years
                var fats = Beast("fat-slime", "s", 130f, Weight.Heavy, 1.9f, 9f, 7f, new Vector2(1.8f, 1.05f), Blow("fat-slime-boom", "warn_fat", 0.8f, 1.2f, 18f, 1.1f, false), e => { e.provision = 2; e.scale = 1.15f; });
                var fatt = Beast("fat-toad", "t", 190f, Weight.Heavy, 2.2f, 8f, 5f, set.toad.bodySize * 1.25f, Blow("fat-toad-burp", "warn_burp", 0.8f, 1.3f, 18f, 0.8f, false), e => { e.provision = 2; e.scale = 1.2f; e.minDepth = 0.35f; e.frequency = 0.6f; });
                var fath = Beast("fat-hen", "f", 110f, Weight.Heavy, 2.4f, 10f, 9f, new Vector2(1.4f, 1.25f), Blow("fat-hen-roll", "warn_hen", 0.8f, 1.3f, 17f, 1.2f), e => { e.provision = 2; e.scale = 1.2f; });
                var tin = Beast("tin-mouse", "r", 26f, Weight.Light, 5.8f, 8f, 3.4f, new Vector2(0.8f, 0.7f), Blow("tin-mouse-bite", "warn_mouse", 0.5f, 0.5f, 9f, 0.5f), e => { e.pack = 2; e.frequency = 1.1f; });
                var soup = Beast("soup-slime", "u", 48f, Weight.Light, 2.6f, 8f, 2.6f, set.slime.bodySize, Blow("soup-plop", "warn_slime", 0.6f, 0.7f, 13f, 0.7f));
                var half = Beast("soup-slime-small", "", 22f, Weight.Light, 3.2f, 8f, 2.2f, set.slime.bodySize * 0.7f, soup.attack, e => { e.frequency = 0f; e.provision = 1; });
                royal.AddRange(new[] { fats, fatt, fath, tin, soup });
                sundew = Beast("sundew-matriarch", "z", 7400f, Weight.Heavy, 0f, 15f, 8f, new Vector2(2.2f, 5f), Blow("sundew-drip", "warn_drip", 0.8f, 1f, 17f, 0.4f), e => e.provision = 16);
                Blow("sundew-whip", "warn_whip", 0.8f, 1.2f, 21f, 1.2f, false); Blow("sundew-vines", "warn_vines", 0.9f, 1.1f, 20f, 0.8f, false); Blow("sundew-lunge", "warn_lunge", 0.9f, 2f, 19f, 0.2f, false);
                king = Beast("glutton-king", "z", 6800f, Weight.Heavy, 0f, 30f, 10f, new Vector2(4.4f, 4.6f), Blow("king-tray", "warn_tray", 0.8f, 1.5f, 15f, 0.8f), e => e.provision = 20);
                Blow("king-ladle", "warn_ladle", 0.9f, 1.3f, 20f, 1.2f, false); Blow("king-inhale", "warn_inhale", 0.9f, 1.2f, 18f, 0.2f, false);
                c.enemies = c.enemies.Concat(garden).Append(sundew).Concat(royal).Append(half).Append(king).ToList();
            }
            // heavy ones hold a room together, a room full of them is a wall
            foreach (var e in c.enemies) { if (e.weight == Weight.Heavy) e.most = e.frequency < 0.7f ? 1 : 2; else if (e.flies) e.most = 3; EditorUtility.SetDirty(e); }

            // ---------------------------------------------------------------- places
            c.biomes.Clear();
            c.biomes.Add(new BiomeData
            {
                id = "cellar", tier = 1, rooms = Text(Rooms + "/cellar.txt"), goods = new[] { "truffle", "mushroom_honey" }, next = Early ? new[] { "mine", "bakery" } : new[] { "bakery" }, timedDoor = 150f, dark = new Color(0.13f, 0.075f, 0.15f),
                firstGraph = LevelGenerator.Graphs(File.ReadAllText(Rooms + "/cellar.txt")).first,
                graphs = Graphs("cellar"),
                beasts = cellar
            });
            c.biomes.Add(new BiomeData
            {
                id = "bakery", tier = 2, rooms = Text(Rooms + "/bakery.txt"), goods = new[] { "fire_egg", "salamander_pepper" }, next = new[] { "basilisk" }, timedDoor = 160f, dark = new Color(0.16f, 0.085f, 0.06f), beasts = bakery,
                // the mice, then the belts come first by themselves: each shows its own thing before they mix
                graphs = Graphs("bakery"),
            });
            c.biomes.Add(new BiomeData { id = "basilisk", tier = 2, boss = "basilisk", skin = "bakery", backdrop = new[] { "bakery" }, rooms = Text(Rooms + "/basilisk.txt"), graphs = new[] { "boss" }, goods = new[] { "fire_egg", "salamander_pepper" }, dark = new Color(0.16f, 0.085f, 0.06f), beasts = new List<EnemyData> { basilisk }, next = Full ? new[] { "pantry", "garden" } : Early ? new[] { "pantry" } : new string[0] });
            if (Early)
            {
                Color wet = new(0.07f, 0.12f, 0.15f), ice = new(0.11f, 0.11f, 0.19f);
                c.biomes.Add(new BiomeData
                {
                    id = "mine", tier = 2, density = 1.7f, rooms = Text(Rooms + "/mine.txt"), goods = new[] { "lantern_caviar", "crayfish_necks" }, next = new[] { "crab" }, timedDoor = 165f, dark = wet, beasts = mine, breakable = "ore_barrel",
                    graphs = Graphs("mine"),
                });
                c.biomes.Add(new BiomeData { id = "crab", tier = 2, boss = "crab", skin = "mine", backdrop = new[] { "mine" }, rooms = Text(Rooms + "/crab.txt"), graphs = new[] { "boss" }, goods = new[] { "lantern_caviar", "crayfish_necks" }, next = Full ? new[] { "pantry", "garden" } : new[] { "pantry" }, dark = wet, beasts = new List<EnemyData> { crab }, breakable = "ore_barrel" });
                c.biomes.Add(new BiomeData
                {
                    id = "pantry", tier = 3, rooms = Text(Rooms + "/pantry.txt"), goods = new[] { "ice_shrimp", "eternal_salt" }, next = new[] { "mammoth" }, timedDoor = 170f, dark = ice, beasts = pantry, breakable = "snowdrift", cold = true,
                    graphs = Graphs("pantry"),
                });
                c.biomes.Add(new BiomeData { id = "mammoth", tier = 3, boss = "mammoth", skin = "pantry", backdrop = new[] { "pantry" }, rooms = Text(Rooms + "/mammoth.txt"), graphs = new[] { "boss" }, goods = new[] { "ice_shrimp", "eternal_salt" }, dark = ice, beasts = new List<EnemyData> { mammoth }, breakable = "snowdrift", cold = true, next = Full ? new[] { "king" } : new string[0] });
            }
            if (Full)
            {
                Color leaf = new(0.07f, 0.11f, 0.08f), steel = new(0.08f, 0.1f, 0.125f);
                c.biomes.Add(new BiomeData
                {
                    id = "garden", tier = 3, density = 1.15f, rooms = Text(Rooms + "/garden.txt"), goods = new[] { "pepper_honey", "sundew_nectar" }, next = new[] { "sundew" }, timedDoor = 170f, dark = leaf, beasts = garden, breakable = "seed_pot",
                    graphs = Graphs("garden"),
                });
                c.biomes.Add(new BiomeData { id = "sundew", tier = 3, boss = "sundew", skin = "garden", backdrop = new[] { "garden" }, rooms = Text(Rooms + "/sundew.txt"), graphs = new[] { "boss" }, goods = new[] { "pepper_honey", "sundew_nectar" }, dark = leaf, beasts = new List<EnemyData> { sundew }, breakable = "seed_pot", next = new[] { "king" } });
                c.biomes.Add(new BiomeData
                {
                    id = "king", tier = 4, rooms = Text(Rooms + "/king.txt"), goods = new[] { "royal_spice" }, next = new[] { "throne" }, timedDoor = 175f, dark = steel, beasts = royal, breakable = "plate_stack",
                    garnished = cellar.Concat(bakery).Concat(mine).Concat(pantry).Concat(garden).Where(e => !e.flies && e.pack <= 1 && e.id != "puffball-mouse").ToList(),
                    graphs = Graphs("king"),
                });
                c.biomes.Add(new BiomeData { id = "throne", tier = 4, boss = "king", skin = "king", backdrop = new[] { "king" }, rooms = Text(Rooms + "/throne.txt"), graphs = new[] { "boss" }, goods = new[] { "royal_spice" }, dark = steel, beasts = new List<EnemyData> { king }, breakable = "plate_stack" });
            }
            c.biomes.Add(new BiomeData { id = "kitchen", skin = "cellar", backdrop = new[] { "kitchen", "cellar" }, rooms = Text(Rooms + "/kitchen.txt"), graphs = new[] { "fieldkitchen" }, dark = new Color(0.13f, 0.075f, 0.15f) });
            c.biomes.Add(new BiomeData { id = "tavern", skin = "bakery", rooms = Text(Rooms + "/tavern.txt"), graphs = new[] { "fieldkitchen" }, dark = new Color(0.12f, 0.07f, 0.1f) });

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

            if (Early)
            {
                // weapons and their styles hang on the sharpener's wall
                Up("w_siphon", 45, kind: "weapon", gives: "siphon", goods: G("lantern_caviar", 1), guest: "skeleton");
                Up("w_rolling_pin", 60, kind: "weapon", gives: "rolling_pin", goods: G("fire_egg", 1), guest: "skeleton");
                foreach (var (w, style, price, what) in new[] { ("pan", "iron", 30, "crayfish_necks"), ("pan", "nonstick", 30, "fire_egg"), ("cleaver", "butcher", 35, "salamander_pepper"), ("cleaver", "fillet", 35, "crayfish_necks"), ("siphon", "cola", 40, "ice_shrimp"), ("siphon", "tonic", 40, "eternal_salt"), ("rolling_pin", "marble", 45, "eternal_salt"), ("rolling_pin", "dumpling", 45, "ice_shrimp") })
                    Up($"a_{w}_{style}", price, kind: "aspect", gives: $"{w}/{style}", goods: G(what, 1), guest: "skeleton");
                Up("r_seaweed", 25, kind: "recipe", gives: "seaweed", goods: G("crayfish_necks", 1), guest: "frog"); Up("r_fish_oil", 25, kind: "recipe", gives: "fish_oil", goods: G("lantern_caviar", 1), guest: "frog");
                Up("r_crushed_ice", 30, kind: "recipe", gives: "crushed_ice", goods: G("ice_shrimp", 1), guest: "troll"); Up("r_aspic", 30, kind: "recipe", gives: "aspic", goods: G("eternal_salt", 1), guest: "troll");
                Up("r_tikka", 30, kind: "recipe", gives: "tikka", goods: G("salamander_pepper", 1), guest: "goblin"); Up("r_wasabi", 30, kind: "recipe", gives: "wasabi", goods: G("crayfish_necks", 1), guest: "goblin");
                Up("r_stinky_tofu", 30, kind: "recipe", gives: "stinky_tofu", goods: G("mushroom_honey", 2)); Up("r_honey_cake", 30, kind: "recipe", gives: "honey_cake", goods: G("mushroom_honey", 2), guest: "skeleton");
                Up("frog_bag", 30, 1, "portrait_frog", goods: G("crayfish_necks", 1), guest: "frog");
                Up("u_mustard_jar", 30, kind: "utensil", gives: "mustard_jar", goods: G("salamander_pepper", 1), guest: "frog"); Up("u_skewers", 30, kind: "utensil", gives: "skewers", goods: G("crayfish_necks", 1), guest: "frog"); Up("u_mixer", 35, kind: "utensil", gives: "mixer", goods: G("lantern_caviar", 1), guest: "frog");
                Up("u_kitchen_timer", 35, kind: "utensil", gives: "kitchen_timer", goods: G("fire_egg", 1), guest: "frog"); Up("u_freezer_box", 40, kind: "utensil", gives: "freezer_box", goods: G("ice_shrimp", 1), guest: "frog"); Up("u_grater", 40, kind: "utensil", gives: "grater", goods: G("eternal_salt", 1), guest: "frog");
                Up("till", 50, 1, "trophy_crab", goods: G("trophy_crab", 1)); Up("tusk", 60, 1, "trophy_mammoth", goods: G("trophy_mammoth", 1));
            }

            if (Full)
            {
                Up("w_pepper_mill", 70, kind: "weapon", gives: "pepper_mill", goods: G("pepper_honey", 1), guest: "skeleton"); Up("w_pizza_peel", 70, kind: "weapon", gives: "pizza_peel", goods: G("sundew_nectar", 1), guest: "skeleton");
                foreach (var (w, style, price, what) in new[] { ("pan", "pancake", 50, "royal_spice"), ("cleaver", "cheese", 50, "pepper_honey"), ("siphon", "cider", 50, "sundew_nectar"), ("rolling_pin", "cut_glass", 55, "royal_spice"), ("pepper_mill", "chili", 50, "salamander_pepper"), ("pepper_mill", "black", 50, "pepper_honey"), ("pepper_mill", "white", 55, "royal_spice"), ("pizza_peel", "master", 50, "sundew_nectar"), ("pizza_peel", "bread", 50, "fire_egg"), ("pizza_peel", "baker", 55, "royal_spice") })
                    Up($"a_{w}_{style}", price, kind: "aspect", gives: $"{w}/{style}", goods: G(what, 1), guest: "skeleton");
                foreach (var (dish, price, what, guest) in new[] { ("shashlik", 35, "pepper_honey", "goblin"), ("chili_oil", 35, "pepper_honey", "goblin"), ("flambe", 35, "royal_spice", "goblin"), ("caviar", 40, "lantern_caviar", "fisherman"), ("jam_tart", 35, "sundew_nectar", "vampire"), ("miso", 40, "eternal_salt", "mimic"), ("kefir", 35, "royal_spice", "mimic"), ("natto", 35, "truffle", "mimic"), ("eskimo", 40, "ice_shrimp", "yeti"), ("chili_challenge", 40, "salamander_pepper", "goblin"), ("fried_squid", 40, "lantern_caviar", "fisherman"), ("aging_barrel", 35, "mushroom_honey", "mimic") })
                    Up("r_" + dish, price, kind: "recipe", gives: dish, goods: G(what, 1), guest: guest);
                foreach (var (u, price, what) in new[] { ("jam_bomb", 40, "sundew_nectar"), ("popcorn", 40, "pepper_honey"), ("dough_ball", 40, "fire_egg"), ("cheese", 35, "mushroom_honey"), ("fan", 40, "eternal_salt"), ("tureen", 55, "royal_spice"), ("meat_grinder", 45, "crayfish_necks"), ("tray_wall", 45, "royal_spice") })
                    Up("u_" + u, price, kind: "utensil", gives: u, goods: G(what, 1), guest: "frog");
                Up("beet_jam", 45, 2, "basket", goods: G("sundew_nectar", 1), guest: "vampire");
                Up("dew_jar", 60, 1, "trophy_sundew", goods: G("trophy_sundew", 1), guest: "vampire"); Up("crown_hook", 80, 1, "trophy_king", goods: G("trophy_king", 1));
            }

            c.guests = Full ? new List<string> { "mimic", "skeleton", "goblin", "frog", "troll", "ghost", "fisherman", "vampire", "yeti", "king" } : Early ? new List<string> { "mimic", "skeleton", "goblin", "frog", "troll", "ghost" } : new List<string> { "mimic", "skeleton", "goblin" };
            c.strings = new[] { Text(Strings + "/ui.csv"), Text(Strings + "/content.csv") };
            c.lines = Text(Strings + "/lines.csv");
            Strip(c);
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            return c;
        }
    }
}
