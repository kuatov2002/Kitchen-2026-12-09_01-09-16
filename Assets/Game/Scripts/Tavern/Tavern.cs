using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Who lives in the tavern and when each one comes (wiki entities/guests).</summary>
    public static class Guests
    {
        static readonly (string id, Func<MetaSave, bool> when)[] Who =
        {
            ("mimic", m => m.runs >= 1),
            ("skeleton", m => m.runs >= 2),
            ("goblin", m => m.runs >= 3 && m.Flag("been:bakery")),
            ("frog", m => m.runs >= 3),
            ("troll", m => m.runs >= 4),
            ("ghost", m => m.runs >= 6 && m.cooked.Count >= 5),
            ("fisherman", m => m.Flag("boss:crab")),
            ("vampire", m => m.wins >= 3),
            ("yeti", m => m.Flag("boss:mammoth")),
            ("king", m => m.Flag("cured")),
        };

        /// <summary>The recipe of Mother's soup is whole: ten victories over the King and the last scene of every guest behind.</summary>
        public static bool SoupKnown(MetaSave m) => m.kingFed >= 10 && Content.I.guests.Where(g => g != "king").All(g => m.Guest(g) != null && Talk.Lines.Where(l => l.who == g && l.id.Contains(".scene.")).All(l => m.said.Contains(l.id)));

        public static IEnumerable<string> Present(MetaSave m) => m.guests.Select(g => g.id);

        /// <summary>The three later cuisines come with the runs, not with a guest (yet): cheese from the 4th, coffee from the 6th, bakery from the 8th.</summary>
        public static readonly (Cuisine c, int runs)[] Later = { (Cuisine.Cheese, 4), (Cuisine.Coffee, 6), (Cuisine.Bakery, 8) };
        static void LaterCuisines(MetaSave m)
        {
            foreach (var (c, runs) in Later)
                if (m.runs >= runs) foreach (var d in Content.I.dishes) if (d.cuisine == c && !d.fusion && !d.signature && !m.recipes.Contains(d.id)) m.recipes.Add(d.id);
        }

        /// <summary>After a run: one newcomer at most, so each arrival is an event.</summary>
        public static void Arrivals(MetaSave m)
        {
            LaterCuisines(m);
            foreach (var (id, when) in Who)
                if (m.Guest(id) == null && Content.I.guests.Contains(id) && when(m)) { m.guests.Add(new GuestSave { id = id, arrivedRun = m.runs }); Brings(id, m); Telemetry.Log("guest", id); return; }
        }

        /// <summary>Nobody comes empty-handed: the sharpener has a cleaver, the courier and the critic a whole cuisine each.</summary>
        public static void Brings(string id, MetaSave m)
        {
            void Learn(Cuisine c) { foreach (var d in Content.I.dishes) if (d.cuisine == c && d.guest == id && !m.recipes.Contains(d.id)) m.recipes.Add(d.id); }
            if (id == "skeleton" && !m.weapons.Contains("cleaver")) m.weapons.Add("cleaver");
            if (id == "frog") Learn(Cuisine.Sea);
            if (id == "troll") Learn(Cuisine.Ice);
            foreach (Cuisine c in Enum.GetValues(typeof(Cuisine))) if (id is "fisherman" or "vampire" or "yeti") Learn(c);
        }

        /// <summary>A save begun in an earlier version of the game gets what has been added since: starting dishes and gadgets, and the dishes of guests already here.</summary>
        public static MetaSave CatchUp(MetaSave m)
        {
            foreach (var d in Content.I.dishes) if (d.starter && !m.recipes.Contains(d.id)) m.recipes.Add(d.id);
            foreach (var u in Content.I.utensils) if (u.starter && !m.utensils.Contains(u.id)) m.utensils.Add(u.id);
            foreach (var g in m.guests) Brings(g.id, m);
            LaterCuisines(m);
            return m;
        }

        /// <summary>The librarian's pages: a species popped ten times is a filled page, and filled pages give back torn-out recipes.</summary>
        public static int Pages(MetaSave m) => m.bestiary.Count(b => b.n >= PageKills && Content.Enemy(b.id));
        public const int PageKills = 10;
        public static readonly (int pages, string dish)[] Torn = { (3, "iceberg"), (5, "blue_cheese"), (7, "dragon_chili"), (9, "oysters"), (11, "king_barrel"), (13, "syrup"), (15, "leviathan"), (17, "jubilee_cake"), (19, "permafrost"), (21, "cheese_wheel"), (23, "night_shift"), (25, "giant_karavai") };
        public static string Restore(MetaSave m)
        {
            if (m.Guest("ghost") == null) return null;
            int n = Pages(m);
            foreach (var (pages, dish) in Torn) if (n >= pages && Content.Dish(dish) && !m.recipes.Contains(dish)) { m.recipes.Add(dish); return dish; }
            return null;
        }

        public static Cuisine CuisineOf(string guest) => guest switch { "mimic" => Cuisine.Ferment, "skeleton" or "vampire" => Cuisine.Sweet, "troll" or "yeti" => Cuisine.Ice, "ghost" or "goblin" => Cuisine.Spicy, _ => Cuisine.Sea };
    }

    /// <summary>The tavern's own furniture. The room itself is a text room like any other.</summary>
    public static class Tavern
    {
        static MetaSave M => Game.Meta;

        public static Thing Make(char c, Level l, Level.Room r, int id, Vector2 at)
        {
            if (c >= '0' && c <= '9')
            {
                int i = c == '0' ? 9 : c - '1';      // 0: the tenth seat
                var g = i < Content.I.guests.Count ? M?.Guest(Content.I.guests[i]) : null;
                return g == null ? null : new Guest(l, r, id, at, g.id);
            }
            return c switch { 'G' => M.Guest("troll") != null ? new StarBoard(l, r, id, at) : null, 'W' => M.weapons.Count > 1 ? new WeaponRack(l, r, id, at) : null, 'M' => M.weapons.Count > 1 ? new Dummy(l, r, id, at) : null, 'H' => new Hatch(l, r, id, at), 'O' => new Stove(l, r, id, at), 'R' => l.Biome.id == "tavern" ? new Storeroom(l, r, id, at) : new Larder(l, r, id, at), 'B' => new Book(l, r, id, at), 'L' => l.Biome.id == "tavern" ? new SpitLift(l, r, id, at) : new HomeLift(l, r, id, at), _ => null };
        }


        /// <summary>The lift spits Tim out: a new pose every time, and everyone looks.</summary>
        public static void Arrive(Level l)
        {
            var tim = Combat.Player;
            Supper = false;
            bool back = M.runs > 0 && M.lastEnd != "" && !M.Flag("arrived:" + M.runs);
            if (!back) return;
            M.flags.RemoveAll(f => f.StartsWith("arrived:")); M.SetFlag("arrived:" + M.runs);
            tim.Spat(M.runs, M.lastEnd == "win");
            Sfx.I?.Play("lift_spit", 0.9f);
            foreach (var t in l.things) if (t is Guest g) g.Startle();
            // the first night the King slept: the Mimic does not wait to be asked
            if (M.lastEnd == "win" && M.kingFed == 1 && !M.Flag("king:told") && Talk.Next("mimic", M) is { } news) { M.SetFlag("king:told"); Game.I.After(2.2f, () => { if (!Modal.Any && Game.I.Where == "tavern") Say("mimic", news); }); }
            SaveSystem.Save(M);
        }

        public static string GiftFor(string guest, string goods, MetaSave m)
        {
            // the first delicacy of a biome buys a dish of the guest's cuisine, the second a gadget or one more basket in turn
            bool first = Content.I.biomes.Any(b => b.goods.Length > 0 && b.goods[0] == goods);
            var dishes = m.recipes.Where(r => Content.Dish(r) && !Content.Dish(r).fusion && !Content.Dish(r).signature && Content.Dish(r).slot != DishSlot.Utensil && Content.Dish(r).cuisine == Guests.CuisineOf(guest)).ToList();      // a run begins with empty pockets: nothing for a gadget to season
            if (first && dishes.Count > 0) return "dish:" + dishes[m.runs % dishes.Count];
            if ((m.Guest(guest)?.second ?? 0) % 2 == 0 && m.utensils.Count > 0) return "gadget:" + m.utensils[m.runs % m.utensils.Count];
            return "snack";
        }

        public static string GiftText(string gift) => gift.StartsWith("dish:") ? Loc.T("gift.dish", Content.Dish(gift.Substring(5)).Name) : gift.StartsWith("gadget:") ? Loc.T("gift.gadget", Content.Utensil(gift.Substring(7)).Name) : Loc.T("gift.snack");
        public static string GiftIcon(string gift) => gift.StartsWith("dish:") ? "dish_" + gift.Substring(5) : gift.StartsWith("gadget:") ? "gadget_" + gift.Substring(7) : "basket";

        public static void Say(string who, Talk.Line line, Action then = null) => Modal.Open<TalkScreen>(s => { s.who = who; s.line = line; s.done = then; });

        // ------------------------------------------------------------------ dinner
        public static void Dinner()
        {
            if (M.gift != "") { Modal.Open<AskScreen>(s => { s.icon = GiftIcon(M.gift); s.text = Loc.T("dinner.done", GiftText(M.gift)); s.answers.Add((Loc.T("ask.ok"), null)); }); return; }
            Modal.Open<ListScreen>(s =>
            {
                s.title = Loc.T("dinner.title"); s.width = 1000f;
                var food = M.goods.Where(g => Loc.Has("goods." + g.id) && Content.I.biomes.Any(b => b.goods.Contains(g.id))).ToList();
                foreach (var g in food)
                {
                    var goods = g;
                    string[] dish = Loc.T("goods." + goods.id + ".dish").Split(new[] { ": " }, 2, StringSplitOptions.None);
                    s.Add(() => dish[0], () => { s.Close(false); Serve(goods.id); }, note: () => Loc.T("goods." + goods.id) + ": " + dish[^1], icon: () => "goods_" + goods.id, price: () => new List<(string, int, bool)> { ("goods_" + goods.id, goods.n, true) });
                }
                if (food.Count == 0) s.Add(() => Loc.T("dinner.none"), () => s.Close(), dim: () => true);
            });
        }

        static void Serve(string goods)
        {
            var who = Guests.Present(M).ToList();
            if (who.Count == 1) { Feed(who[0], goods); return; }
            Modal.Open<ListScreen>(s =>
            {
                s.title = Loc.T("dinner.whom"); s.width = 1000f;
                foreach (var g in who.OrderByDescending(w => Talk.Next(w, M, true) != null).Take(4))
                {
                    string id = g;
                    s.Add(() => Loc.T("guest." + id), () => { s.Close(false); Feed(id, goods); }, note: () => Loc.T("dinner.gift", GiftText(GiftFor(id, goods, M))), icon: () => "portrait_" + id);
                }
            });
        }

        /// <summary>A guest is eating: nothing else can be used until the scene is over.</summary>
        public static bool Supper;

        static void Feed(string guest, string goods)
        {
            SaveSystem.Add(M.goods, goods, -1);
            var g = M.Guest(guest);
            string gift = GiftFor(guest, goods, M);
            g.fed++; if (!gift.StartsWith("dish:")) g.second++;
            Supper = true; M.gift = gift; M.giftFrom = guest;
            Telemetry.Log("dinner", guest, goods + ">" + gift);
            foreach (var t in Level.I.things) if (t is Guest x && x.who == guest) { x.Eat("goods_" + goods); LevelCamera.I.closeUp = x.Body; }   // supper is watched, wherever the stove is
            Sfx.I?.Play("sizzle", 0.9f, 1f, 0f);
            var scene = Talk.Next(guest, M, true);
            void Present() { Supper = false; LevelCamera.I.closeUp = null; g.scene += scene != null ? 1 : 0;
                string key = guest switch { "goblin" => "mitts", "fisherman" => "plunger", "vampire" => "opener", "yeti" => "fridge", _ => "" }; bool got = key != "" && Content.I.biomes.Any(b => Content.Rooms(b.id).Any(r => r.type == RoomType.Key) && b.graphs.Any(x => x.Contains(":key"))) && g.scene >= 3 && !M.keys.Contains(key); if (got) M.keys.Add(key);
                SaveSystem.Save(M);
                if (got) { Modal.Open<AskScreen>(k => { k.icon = "key_" + key; k.head = Loc.T("guest." + guest); k.text = Loc.T("key." + key); k.answers.Add((Loc.T("ask.ok"), null)); }); return; }
                Modal.Open<AskScreen>(s => { s.icon = GiftIcon(gift); s.head = Loc.T("guest." + guest); s.text = Loc.T("dinner.thanks", GiftText(gift)) + (gift.StartsWith("dish:") ? " " + Cookbook.Describe(Content.Dish(gift.Substring(5))) + "." : ""); s.answers.Add((Loc.T("ask.ok"), null)); }); }
            Game.I.After(1.3f, () => { if (scene != null) Say(guest, scene, Present); else Present(); });
        }

        // ------------------------------------------------------------------ the storeroom
        static bool CanPay(UpgradeData u) => M.provision >= Price(u) && u.goods.All(g => SaveSystem.Get(M.goods, g.id) >= g.n);
        static int Price(UpgradeData u) => u.provision * (1 + M.Upgrade(u.id));

        public static bool Offered(UpgradeData u) => M.Guest(u.guest) != null && (u.kind != "aspect" || M.weapons.Contains(u.gives.Split('/')[0])) && (u.needs == "" || M.Upgrade(u.needs) > 0 || M.Flag(u.needs));
        public static bool AnyAffordable() => Content.I.upgrades.Any(u => Offered(u) && M.Upgrade(u.id) < u.max && CanPay(u));

        public static void OpenStoreroom() => Modal.Open<ListScreen>(s =>
        {
            s.title = Loc.T("store.title"); s.width = 1240f;
            // the larder has a dozen kinds of delicacies: shown is the provision and what this row asks for
            s.stock = () => { var l = new List<(string, string)> { ("provision", M.provision.ToString()) }; if (s.Selected?.price != null) foreach (var (icon, _, _) in s.Selected.price()) if (icon.StartsWith("goods_")) l.Add((icon, SaveSystem.Get(M.goods, icon.Substring(6)).ToString())); return l; };
            foreach (var u in Content.I.upgrades.Where(Offered).OrderBy(u => M.Upgrade(u.id) >= u.max))
            {
                var up = u;
                bool Full() => M.Upgrade(up.id) >= up.max;
                s.Add(() => UpName(up) + (up.max > 1 ? " " + M.Upgrade(up.id) + "/" + up.max : ""), () =>
                {
                    if (Full() || !CanPay(up)) { Sfx.I?.Play("ui_refuse", 0.7f, 1f, 0f); return; }
                    M.provision -= Price(up); foreach (var g in up.goods) SaveSystem.Add(M.goods, g.id, -g.n);
                    SaveSystem.Add(M.upgrades, up.id, 1);
                    if (up.kind == "recipe" && !M.recipes.Contains(up.gives)) M.recipes.Add(up.gives);
                    if (up.kind == "utensil" && !M.utensils.Contains(up.gives)) M.utensils.Add(up.gives);
                    if (up.kind is "weapon" or "aspect" && !M.weapons.Contains(up.gives)) M.weapons.Add(up.gives);
                    Sfx.I?.Play("upgrade", 0.9f, 1f, 0f); Telemetry.Log("upgrade", up.id, M.Upgrade(up.id).ToString());
                    SaveSystem.Save(M);
                }, note: () => Full() ? Loc.T("store.have") + " " + UpDesc(up) : UpDesc(up), icon: () => UpIcon(up), price: () => Full() ? new List<(string, int, bool)>() : new List<(string, int, bool)> { ("provision", Price(up), M.provision >= Price(up)) }.Concat(up.goods.Select(g => ("goods_" + g.id, g.n, SaveSystem.Get(M.goods, g.id) >= g.n))).ToList(), dim: Full);
            }
        });

        static string UpName(UpgradeData u) => u.kind switch { "aspect" => Aspect(u).Name(u.gives.Split('/')[0]), "recipe" => Loc.T("store.recipe", Content.Dish(u.gives).Name), "utensil" => Loc.T("store.utensil", Content.Utensil(u.gives).Name), _ => Loc.T($"up.{u.id}.name") };
        static WeaponAspect Aspect(UpgradeData u) { var p = u.gives.Split('/'); return Array.Find(Content.Weapon(p[0]).aspects, a => a.id == p[1]); }
        static string UpDesc(UpgradeData u) => u.kind switch { "aspect" => Aspect(u).Desc(u.gives.Split('/')[0]), "recipe" => Cookbook.Describe(Content.Dish(u.gives)), "utensil" => Content.Utensil(u.gives).Desc, _ => Loc.T($"up.{u.id}.desc") };
        static string UpIcon(UpgradeData u) => u.kind switch { "aspect" => "weapon_" + u.gives.Split('/')[0], "recipe" => "dish_" + u.gives, "utensil" => "gadget_" + u.gives, _ => u.icon };

        // ------------------------------------------------------------------ the weapon rack
        public static void OpenRack() => Modal.Open<ListScreen>(s =>
        {
            s.title = Loc.T("rack.title"); s.width = 1100f;
            foreach (var w in Content.I.weapons)
            {
                var weapon = w; bool own = M.weapons.Contains(w.id);
                s.Add(() => own ? weapon.Name : Loc.T("rack.unknown"), () =>
                {
                    if (!own) { Sfx.I?.Play("ui_refuse", 0.7f, 1f, 0f); return; }
                    M.weapon = weapon.id; M.aspect = ""; Combat.Player.Equip(weapon); SaveSystem.Save(M); Telemetry.Log("weapon", weapon.id);
                    Sfx.I?.Play("gadget_get", 0.9f); s.Close(); Combat.Player.fx.Squash(1.15f, 0.88f);
                }, note: () => own ? weapon.Desc : Loc.T("rack.how"), icon: () => own ? weapon.Icon : "icon_lock", price: () => new List<(string, int, bool)>(), dim: () => own && M.weapon == weapon.id && M.aspect == "");
                foreach (var a in w.aspects)
                {
                    var style = a; if (!M.weapons.Contains(w.id + "/" + a.id)) continue;
                    s.Add(() => "   " + style.Name(weapon.id), () => { M.weapon = weapon.id; M.aspect = style.id; Combat.Player.Equip(weapon, style.id); SaveSystem.Save(M); Telemetry.Log("weapon", weapon.id, style.id); Sfx.I?.Play("gadget_get", 0.9f); s.Close(); }, note: () => style.Desc(weapon.id), icon: () => weapon.Icon, price: () => new List<(string, int, bool)>(), dim: () => M.weapon == weapon.id && M.aspect == style.id);
                }
            }
        });

        // ------------------------------------------------------------------ the recipe book
        public static void OpenBook()
        {
            if (M.Guest("ghost") == null) { OpenRecipes(); return; }
            string back = Guests.Restore(M); if (back != null) SaveSystem.Save(M);
            Modal.Open<ListScreen>(s =>
            {
                s.title = Loc.T("book.title"); s.width = 1000f;
                s.Add(() => Loc.T("book.recipes", M.recipes.Count, Content.I.dishes.Count), OpenRecipes, icon: () => "recipe_book");
                s.Add(() => Loc.T("book.beasts", Guests.Pages(M), Content.I.enemies.Count(e => !e.likes.Contains('z') && !e.id.EndsWith("-small"))), OpenBestiary, icon: () => "icon_swords", note: () => { var next = Guests.Torn.FirstOrDefault(t => !M.recipes.Contains(t.dish)); return next.dish == null ? "" : Loc.T("book.next", next.pages); });
            });
            if (back != null) Modal.Open<AskScreen>(a => { a.icon = "dish_" + back; a.head = Loc.T("guest.ghost"); a.text = Loc.T("book.restored", Content.Dish(back).Name); a.answers.Add((Loc.T("ask.ok"), null)); });
        }

        static void OpenBestiary() => Modal.Open<ListScreen>(s =>
        {
            s.title = Loc.T("book.beasts.title"); s.width = 1240f;
            foreach (var b in Content.I.biomes.Where(b => b.beasts.Count > 0)) foreach (var e in b.beasts)
            {
                var beast = e; var home = b; int n = SaveSystem.Get(M.bestiary, e.id);
                s.Add(() => n > 0 ? Loc.T("beast." + beast.id) + (n < Guests.PageKills ? $"  {n}/{Guests.PageKills}" : "") : Loc.T("book.unknown"), null, _ => { }, note: () => n == 0 ? Loc.T("book.beast.how") : n < Guests.PageKills ? Loc.T("biome." + home.Skin) : Loc.T("beast." + beast.id + ".desc"), icon: () => n > 0 ? "goods_" + (home.goods.Length > 0 ? home.goods[0] : "truffle") : "icon_lock", price: () => new List<(string, int, bool)>(), dim: () => n < Guests.PageKills);
            }
        });

        public static void OpenRecipes() => Modal.Open<ListScreen>(s =>
        {
            s.title = Loc.T("book.title"); s.width = 1240f; s.why = Loc.T("book.cook");
            foreach (var d in Content.I.dishes.OrderBy(d => d.cuisine).ThenBy(d => !M.recipes.Contains(d.id)))
            {
                var dish = d; bool known = M.recipes.Contains(d.id), cooked = M.cooked.Contains(d.id);
                s.Add(() => known ? dish.Name : Loc.T("book.unknown"), null, _ => { }, note: () => known ? Loc.T("slot." + dish.slot) + ". " + Cookbook.Describe(dish) + (cooked ? "" : ". " + Loc.T("book.new")) : Loc.T("slot." + dish.slot) + ". " + Loc.T("book.how"),
                    icon: () => known ? "dish_" + dish.id : "icon_lock", price: () => new List<(string, int, bool)>(), dim: () => !cooked);
            }
        });
    }

    // ---------------------------------------------------------------------- things
    public class Guest : Thing
    {
        public readonly string who;
        float _blink = 2f, _eat, _startle; SpriteRenderer _note, _food;
        public Guest(Level l, Level.Room r, int id, Vector2 at, string who) : base(l, r, id, at)
        {
            this.who = who; reach = 1.2f; teach = "guest";      // the book and the stove stand two steps away
            Look("guest_" + who, 8);
            _note = LevelDecor.Put(l.transform, "bubble_new", at + new Vector2(0.5f, sr.sprite ? sr.sprite.bounds.size.y + 0.35f : 2f), 30);
            _food = LevelDecor.Put(l.transform, "provision", at, 9); if (_food) _food.enabled = false;
        }
        Talk.Line Next => Talk.Next(who, Game.Meta);
        public override bool Usable => true;
        public override void Use(Player p)
        {
            var l = Next;
            if (l != null) { Tavern.Say(who, l, () => SaveSystem.Save(Game.Meta)); return; }
            // everything has been said: the guest answers with a gesture
            Startle(); Sfx.I?.Play("voice_" + who, 0.6f, 0.8f);
        }
        public Transform Body => go.transform;
        public void Startle() { _startle = 0.5f; fx.Squash(0.8f, 1.3f); }
        public void Eat(string food) { _eat = 1.2f; if (_food) { _food.sprite = Content.Spr(food); _food.enabled = true; } }
        public override void Tick(float dt)
        {
            base.Tick(dt);
            float real = GameTime.RealDelta;
            if (_note) { _note.enabled = Next != null; _note.transform.position = pos + new Vector2(0.5f, (sr.sprite ? sr.sprite.bounds.size.y : 1.5f) + 0.35f + 0.08f * Mathf.Sin(GameTime.RealNow * 3f)); }
            if (!focus) fx.facing = Tim.body.pos.x < pos.x ? -1 : 1;
            _blink -= real; if (_blink <= 0f) { _blink = UnityEngine.Random.Range(2f, 5f); fx.Squash(1.06f, 0.95f); }
            fx.hold = new Vector2(1f + 0.015f * Mathf.Sin(GameTime.RealNow * 2f), 1f - 0.02f * Mathf.Sin(GameTime.RealNow * 2f));
            if (_startle > 0f) { _startle -= real; fx.offset = new Vector2(0f, Mathf.Sin(_startle / 0.5f * Mathf.PI) * 0.35f); } else fx.offset = Vector2.zero;
            if (_eat <= 0f) return;
            _eat -= real;
            float k = 1f - _eat / 1.2f;
            if (_food) { _food.transform.position = pos + new Vector2(fx.facing * 1.2f * (1f - k), 1.4f - 0.6f * k + Mathf.Sin(k * Mathf.PI) * 0.8f); _food.enabled = k < 0.6f; }
            if (k > 0.6f && (int)(_eat * 10f) % 2 == 0) fx.Squash(1.15f, 0.85f);
            if (_eat <= 0f) Sfx.I?.Play("snack_done", 0.8f, 0.8f);
        }
    }

    public class Hatch : Thing
    {
        public Hatch(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { teach = "hatch"; reach = 1.2f; Look("hatch", 4); LevelDecor.Put(l.transform, "lantern_way", at + new Vector2(0f, 3.2f), 3); }
        // the way out of the tavern calls from across the room
        public override void Tick(float dt) { base.Tick(dt); Beckon(!focus && !Tavern.Supper && Mathf.Abs(Tim.body.pos.x - pos.x) < 20f, Content.Spr("icon_swords"), 1.9f, dt); }
        public override bool Usable => true;
        public override void Use(Player p)
        {
            // it asks whenever the stove could still do something tonight, and the very first time
            bool supper = Game.Meta.gift == "" && Game.Meta.goods.Any(g => Content.I.biomes.Any(b => b.goods.Contains(g.id)));
            if (Game.Meta.Flag("down") && !supper) { Game.I.StartRun(); return; }
            Modal.Open<AskScreen>(s => { s.icon = "hatch"; s.text = Loc.T("ask.down"); s.answers.Add((Loc.T("ask.down.yes"), () => { Game.Meta.SetFlag("down"); Game.I.StartRun(); })); s.answers.Add((Loc.T("ask.down.no"), null)); s.safe = 1; });
        }
    }

    public class Stove : Thing
    {
        float _s;
        public Stove(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { reach = 1.4f; Look("stove", 4); }
        public override bool Usable => true;
        public override void Use(Player p) => Tavern.Dinner();
        public override void Tick(float dt) { base.Tick(dt); if ((_s -= dt) <= 0f) { _s = Game.Meta.gift == "" && SaveSystem.Total(Game.Meta.goods) > 0 ? 0.35f : 1.2f; Fx.I?.Spawn("vfx_steam", pos + new Vector2(0.1f, 1.7f), 0, 0.8f, 1, 5); } }
    }

    public class Storeroom : Thing
    {
        public Storeroom(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { reach = 1.6f; Look("storeroom", 4); }
        public override bool Usable => true;
        public override void Use(Player p) => Tavern.OpenStoreroom();
        public override void Tick(float dt) { base.Tick(dt); if (!focus) fx.hold = Vector2.one * (Tavern.AnyAffordable() ? 1f + 0.025f * Mathf.Max(0f, Mathf.Sin(t * 5f)) : 1f); }
    }

    /// <summary>The weapons that are open, on their pegs. The one in Tim's hands is missing from it.</summary>
    public class WeaponRack : Thing
    {
        readonly List<(string id, SpriteRenderer pic)> _pegs = new();
        public WeaponRack(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at)
        {
            teach = "rack"; reach = 1.5f; Look("weapon_rack", 4);
            int i = 0;
            foreach (var w in Game.Meta.weapons.Where(x => !x.Contains('/'))) { var p = LevelDecor.Put(l.transform, "weapon_" + w, at + new Vector2(i % 2 == 0 ? -0.5f : 0.5f, 1.75f - 0.55f * (i / 2)), 5); if (p) _pegs.Add((w, p)); i++; }
        }
        public override bool Usable => true;
        public override void Use(Player p) => Tavern.OpenRack();
        public override void Tick(float dt) { base.Tick(dt); foreach (var (w, pic) in _pegs) pic.enabled = Game.Meta.weapon != w; }
    }

    /// <summary>The critic's board: which Michelin stars are on tonight. A star won with stays golden.</summary>
    public class StarBoard : Thing
    {
        readonly SpriteRenderer[] _plates = new SpriteRenderer[12]; int _shown = -1;
        public StarBoard(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { teach = "stars"; reach = 1.4f; Look("star_board", 4); }
        public override bool Usable => true;
        public override void Use(Player p) => Modal.Open<ListScreen>(s =>
        {
            s.title = Loc.T("stars.title"); s.width = 1240f; var m = Game.Meta;
            foreach (var star in Stars.All)
            {
                string id = star; void Flip() { if (!m.stars.Remove(id)) m.stars.Add(id); SaveSystem.Save(m); Sfx.I?.Play(m.stars.Contains(id) ? "coin_pay" : "ui_click", 0.8f); }
                s.Add(() => Loc.T("star." + id + ".name") + ": " + Loc.T(m.stars.Contains(id) ? "set.on" : "set.off"), Flip, _ => Flip(), note: () => Loc.T("star." + id + ".desc") + (SaveSystem.Get(m.starWins, id) > 0 ? " " + Loc.T("stars.won", SaveSystem.Get(m.starWins, id)) : ""), icon: () => SaveSystem.Get(m.starWins, id) > 0 ? "star_gold" : "star_plain");
            }
            s.onBack = () => SaveSystem.Save(m);
        });
        /// <summary>Plates over the hatch: one per star that is on, golden once won with. The decorations come with the first three, six and ten such wins.</summary>
        public override void Tick(float dt)
        {
            base.Tick(dt); var m = Game.Meta; if (m.stars.Count == _shown) return;
            _shown = m.stars.Count; var hatch = level.things.Find(t => t is Hatch); if (hatch == null) return;
            for (int i = 0; i < _plates.Length; i++)
            {
                if (_plates[i]) _plates[i].enabled = i < _shown;
                if (i >= _shown) continue;
                if (!_plates[i]) _plates[i] = LevelDecor.Put(level.transform, "star_plain", hatch.pos + new Vector2((i % 6 - 2.5f) * 0.55f, 3.4f + i / 6 * 0.55f), 4, 0.5f);
                if (_plates[i]) _plates[i].sprite = Content.Spr(SaveSystem.Get(m.starWins, m.stars[i]) > 0 ? "star_gold" : "star_plain");
            }
        }
    }

    /// <summary>A sack on a post with a pot for a head: every blow rocks it, nothing hurts it.</summary>
    public class Dummy : Thing
    {
        float _rock, _v; int _swing = -2;
        public Dummy(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { Look("dummy", 8); }
        public override bool Struck(Rect hb, AttackData a, int dir)
        {
            if (!hb.Overlaps(new Rect(pos.x - 0.45f, pos.y, 0.9f, 1.7f))) return false;
            bool flying = Tim.state != Player.State.Attack && Tim.state != Player.State.PlopLand;
            if (flying ? _v * dir > 40f : _swing == Tim.LastAttackStartFrame) return true;
            _swing = Tim.LastAttackStartFrame; _v = dir * (a.stunsHeavy ? 420f : 220f); fx.Flash(2); fx.Squash(0.9f, 1.08f);
            TimeManager.I?.HitStop(a.hitstopFrames); Fx.I?.Shake(a.shake, new Vector2(dir, -0.2f)); Fx.I?.Rumble(a.rumbleLow, a.rumbleHigh, a.rumbleTime);
            Fx.I?.Spawn("vfx_impact", new Vector2(pos.x - dir * 0.2f, pos.y + 1f), dir > 0 ? 0f : 180f, a.stunsHeavy ? 1.1f : 0.8f, 1, 45);
            Sfx.I?.Play(a.hitSfx, 0.9f, x: pos.x); Sfx.I?.Play(a.bodySfx, 0.7f, x: pos.x);
            return true;
        }
        public override void Tick(float dt)
        {
            base.Tick(dt);
            if (dt <= 0f) return;
            _v += (-_rock * 160f - _v * 5f) * dt; _rock += _v * dt;       // a spring with a little give
            go.transform.rotation = Quaternion.Euler(0f, 0f, -Mathf.Clamp(_rock, -32f, 32f));
        }
    }

    public class Book : Thing
    {
        public Book(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { Look("recipe_book", 4); }
        public override bool Usable => true;
        public override void Use(Player p) => Tavern.OpenBook();
    }

    /// <summary>The field kitchen's hamper: fills the snack baskets once.</summary>
    public class Larder : Thing
    {
        public Larder(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { teach = "larder"; Look(Done ? "larder_empty" : "larder", 4); }
        public override bool Usable => !Done;
        public override void Use(Player p)
        {
            Done = true; SetFocus(false); sr.sprite = Content.Spr("larder_empty");
            p.snacks = Mathf.Max(p.snacks, Run.snackMax); p.hp = Mathf.Min(p.MaxHp, p.hp + p.MaxHp * 0.25f); p.Bite();
            Sfx.I?.Play("snack_done", 0.9f, 1.1f); Floaters.Show(Content.Spr("basket"), p.Center + new Vector2(0f, 1.1f));
            level.SaveRun();
        }
    }

    /// <summary>The kitchen lift in the tavern only brings up. Asked to go down it rattles, and the picture over it is the hatch.</summary>
    public class SpitLift : Thing
    {
        public SpitLift(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { Look("lift", 3); reach = 1.2f; }
        public override bool Usable => true;
        public override void Use(Player p) { fx.Squash(1.08f, 0.94f); Sfx.I?.Play("gate_close", 0.6f, 0.8f, x: pos.x); Floaters.Show(Content.Spr("hatch"), pos + new Vector2(0f, 3.4f), size: 1.3f); }
    }

    public class HomeLift : Thing
    {
        public HomeLift(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { teach = "lift"; Look("lift", 3); }
        public override bool Usable => true;
        public override void Use(Player p) => Game.I.OpenLift();
    }

    // ---------------------------------------------------------------------- title and prologue
    public class TitleScreen : Modal
    {
        int _sel; readonly List<(UnityEngine.UI.Text t, string key, Action act)> _rows = new(); RectTransform _list;
        protected override void Build()
        {
            var bg = Ui.Img(root, Content.Spr("title_screen"), Vector2.zero, new Vector2(1920f, 1080f), null, false);
            var r = bg.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            if (!bg.sprite) bg.color = new Color(0.16f, 0.09f, 0.18f);
            Ui.Text(root, Loc.T("title.name"), new Vector2(-480f, 330f), new Vector2(820f, 240f), 92, Ui.Gold, TextAnchor.MiddleLeft, true);
            _list = Ui.Box(root, "list", new Vector2(-480f, 40f), Vector2.zero);
            if (SaveSystem.HasGame) Add("title.continue", () => Game.I.Continue());
            Add("title.new", () =>
            {
                if (!SaveSystem.HasGame) { Game.I.NewGame(); return; }
                Open<AskScreen>(s => { s.icon = "icon_tavern"; s.text = Loc.T("ask.new"); s.answers.Add((Loc.T("ask.stay"), null)); s.answers.Add((Loc.T("ask.new.yes"), () => Game.I.NewGame())); s.safe = 0; });
            });
            Add("title.settings", () => Settings.Open());
            Add("title.controls", () => Open<ControlsScreen>());
            Add("title.keys", () => Open<ControlsScreen>(c => c.keys = true));
            Add("title.quit", Application.Quit);
            Paint();
        }
        void Add(string key, Action a) => _rows.Add((Ui.Text(_list, Loc.T(key), new Vector2(0f, -_rows.Count * 78f), new Vector2(820f, 70f), 44, Ui.Cream, TextAnchor.MiddleLeft, true), key, a));
        void Paint() { for (int i = 0; i < _rows.Count; i++) { _rows[i].t.color = i == _sel ? Ui.Gold : Ui.Cream; _rows[i].t.rectTransform.anchoredPosition = new Vector2(i == _sel ? 26f : 0f, -i * 78f); } }
        protected override void OnInput()
        {
            var s = Step();
            if (s.y != 0) { int to = Fresh ? (_sel - s.y + _rows.Count) % _rows.Count : Mathf.Clamp(_sel - s.y, 0, _rows.Count - 1); if (to != _sel) { _sel = to; Tick(); Paint(); } }
            if (Yes || Inp.pause.WasPressedThisFrame()) { Click(); _rows[_sel].act(); }
        }
    }

    /// <summary>The story without a word: still pictures, each turned with any button. The cake burns, the King opens his mouth, the hatch opens.</summary>
    public class PrologueScreen : Modal
    {
        public string set = "prologue_"; public Action done; int _i; UnityEngine.UI.Image _pic; float _t;
        static readonly string[] Cue = { "fire_breath", "curse", "lift_spit", "toad_lick" };
        protected override void Build()
        {
            var b = Ui.Fill(root, "bg").gameObject.AddComponent<UnityEngine.UI.Image>(); b.color = new Color(0.06f, 0.03f, 0.07f);
            _pic = Ui.Img(root, null, Vector2.zero, new Vector2(1920f, 1080f)); Show();
        }
        void Show() { var s = Content.Spr(set + (_i + 1)); if (!s) { End(); return; } _pic.sprite = s; _t = 0f; Sfx.I?.Play(Cue[_i % Cue.Length], 0.7f, 1f, 0f); }
        protected override void OnFrame() { _t += GameTime.RealDelta; _pic.color = new Color(1f, 1f, 1f, Mathf.Clamp01(_t / 0.35f)); _pic.rectTransform.localScale = Vector3.one * (1f + 0.02f * Mathf.Clamp01(_t / 5f)); if (_t > 6f) Turn(); }
        void Turn() { _i++; Show(); }
        bool _over;
        void End() { if (_over) return; _over = true; done?.Invoke(); }
        protected override void OnInput() { if (Inp.pause.WasPressedThisFrame()) { End(); return; } if (_t > 0.3f && (Yes || No || Inp.attack.WasPressedThisFrame())) Turn(); }
    }
}
