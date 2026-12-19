using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Kitchen
{
    /// <summary>The whole game between fights: title, tavern, runs through the biomes, saves. Places are built at run time from text rooms.</summary>
    [DefaultExecutionOrder(-400)]
    public class Game : MonoBehaviour
    {
        public static Game I { get; private set; }
        public static MetaSave Meta;
        public static RunSave Run;              // null outside a run

        public Content content;
        public Player tim;
        public ScreenFader fader;
        public Canvas canvas;
        public Hud hud;
        public Level Level { get; private set; }
        public bool Busy { get; private set; }  // a change of place is under way
        public string Where { get; private set; } = "title";
        bool _dying;

        void Awake()
        {
            I = this; Content.I = content; Run = null; Meta = null;
            Modal.ResetStatics(); Tavern.Supper = false;
            Ui.Root = canvas.transform;
            Loc.Load(content.strings);
            Talk.Load(content.lines);
            if (!BotHooks.Active) GameSettings.Load();
        }

        void Start()
        {
            tim.input ??= new GameInput();
            Hints.Ensure();
            if (BotHooks.SuppressAutoStart) return;
            var args = Environment.GetCommandLineArgs(); int sb = Array.IndexOf(args, "-sandbox");
            if (sb >= 0) { Sandbox.StartHuman(sb + 1 < args.Length ? args[sb + 1] : ""); return; }      // the theorist's arena, for a person
            Title();
        }

        void OnDestroy() { if (I == this) { I = null; Run = null; Meta = null; } }

        // ------------------------------------------------------------------ title
        public void Title()
        {
            Where = "title"; Run = null;
            Clean();
            hud.Show(false); tim.gameObject.SetActive(false);
            Modal.CloseAll();
            Modal.Open<TitleScreen>();
            fader.FadeIn(0.4f);
            Sfx.I?.Ambient("ambient_tavern", 0.4f);
        }

        public static MetaSave Fresh()
        {
            var m = new MetaSave();
            foreach (var d in Content.I.dishes) if (d.starter) m.recipes.Add(d.id);
            foreach (var u in Content.I.utensils) if (u.starter) m.utensils.Add(u.id);
            m.weapons.Add("pan");
            return m;
        }

        public void NewGame()
        {
            SaveSystem.DropAll();
            Meta = Fresh(); SaveSystem.Save(Meta);
            Modal.CloseAll();
            StartCoroutine(Go(() => Modal.Open<PrologueScreen>(p => p.done = () => StartRun())));
        }

        public void Continue()
        {
            Meta = SaveSystem.LoadMeta() is { } old ? Guests.CatchUp(old) : Fresh();
            var run = SaveSystem.LoadRun();
            Modal.CloseAll();
            if (run != null && run.hp > 0f) { Run = run; StartCoroutine(Go(() => EnterPlace(false))); }
            else if (run != null) { Run = run; Meta.deaths++; EndRun("death:"); }        // quit between the last blow and the lift: the night still ends in the tavern
            else ToTavern();
        }

        // ------------------------------------------------------------------ runs
        public void StartRun()
        {
            var m = Meta;
            m.runs++;
            Run = new RunSave { seed = SeedOverride != 0 ? SeedOverride + m.runs : UnityEngine.Random.Range(1, 1 << 28), weapon = m.weapon, aspect = m.aspect };
            Run.route.Add(Run.biome);
            Run.snackMax = Run.snacks = FeelSettings.I.snackCharges + m.Upgrade("basket") - (Stars.On("less_snack") ? 1 : 0);
            Run.coins = 15 * m.Upgrade("purse");
            Run.spice = m.Upgrade("spice_shelf");
            Run.maxHp = Run.hp = FeelSettings.I.maxHp + 10f * m.Upgrade("thick_soup");
            if (m.Upgrade("frog_bag") > 0) Run.utensils[0] = m.utensils[(m.runs * 7) % m.utensils.Count];      // the courier packs something for the road
            Gift(m.gift, m.giftFrom); m.gift = ""; m.giftFrom = "";
            SaveSystem.Save(m);
            Telemetry.Log("run_start", Run.weapon, string.Join(",", m.stars));
            StartCoroutine(Go(() => EnterPlace(false)));
        }
        public static int SeedOverride;

        void Gift(string gift, string from)
        {
            if (string.IsNullOrEmpty(gift)) return;
            if (gift == "snack") { Run.snacks++; Run.snackMax++; }
            else if (gift.StartsWith("dish:")) Cookbook.Take(Run, new RunDish { id = gift.Substring(5) }, Content.I.dishes);
            else if (gift.StartsWith("gadget:")) Run.utensils[0] = gift.Substring(7);
            Telemetry.Log("gift", gift, from);
        }

        internal void EnterPlace(bool save)
        {
            Clean(); Stars.Apply();
            string id = Run.place == "kitchen" ? "kitchen" : Run.biome;
            tim.Equip(Content.Weapon(Run.weapon), Run.aspect);
            Where = Run.place; bool opening = Run.route.Count == 1 && Run.time <= 0f && Run.place == "biome";
            Meta.SetFlag("been:" + Run.biome);
            Build(id, Run, Meta.runs == 1 && Run.place == "biome" && Run.route.Count == 1);
            if (opening && Meta.Upgrade("dew_jar") > 0) tim.Sugar(20f, 600f);
            hud.Show(true);
            Sfx.I?.Ambient("ambient_" + (Run.place == "kitchen" ? "kitchen" : Content.Biome(Run.biome).Skin), 0.5f);
            if (save) SaveSystem.Save(Run);
        }

        void Build(string biome, RunSave run, bool first)
        {
            tim.gameObject.SetActive(true); Combat.Player = tim;
            Level = new GameObject("Level_" + biome).AddComponent<Level>();
            LevelCamera.I.still = false; LevelCamera.I.closeUp = null;
            LevelCamera.I.wantSize = biome == "tavern" ? 5.4f : LevelCamera.Size;
            Level.Build(run, Content.Biome(biome), first);
            Level.Begin();
        }

        /// <summary>Out through an arch: to the field kitchen between the biomes; from the kitchen on to the next one, or home.</summary>
        public void LeaveBiome(string next)
        {
            if (Busy) return;
            if (Run == null) { if (next == "run") StartRun(); return; }
            Provision.CollectAll();
            if (Run.place == "kitchen") next = Run.nextBiome;
            if (Run.place == "biome" && next == "home" && Content.Biome(Run.biome).boss != "") { EndRun("win"); return; }      // past the last boss the lift is right there
            if (Run.place == "biome")
            {
                Telemetry.Log("biome_done", Run.biome, Mathf.RoundToInt(Run.biomeTime).ToString());
                Run.place = "kitchen"; Run.nextBiome = next;
            }
            else if (next == "home") { EndRun("win"); return; }
            else { Run.place = "biome"; Run.biome = next; Run.route.Add(next); }
            Run.room = 0; Run.x = Run.y = 0f; Run.done.Clear(); Run.seen.Clear(); Run.drops.Clear(); Run.biomeTime = 0f; Run.shop = ""; Run.vip = Run.vip != "" ? "" : Run.vip;
            StartCoroutine(Go(() => EnterPlace(true)));
        }

        /// <summary>The King waits with his mouth open. An ordinary dish puts him to sleep for a night; his mother's soup, once the guests have told the
        /// whole recipe, makes him a man again.</summary>
        public string BestDish => Run?.dishes.OrderByDescending(d => d.rarity * 3 + d.level).Select(d => "dish_" + d.id).FirstOrDefault() ?? "provision";

        /// <summary>The Glutton King has a voice of his own only here, before and after the plate.</summary>
        void KingSays(string id, Action then = null) => Modal.Open<TalkScreen>(s => { s.who = "glutton"; s.line = new Talk.Line { id = "glutton." + id, who = "glutton", text = Loc.T("glutton." + id) }; s.done = then; });
        bool _served;
        public void KingWaits() { _served = false; StartCoroutine(Later(1.3f, () => { if (Run != null && !_dying && !_served && !Modal.Any) KingSays(Meta.kingFed == 0 ? "wait" : "wait2"); })); }

        public void ServeKing(King king, KingsPlate plate)
        {
            string best = BestDish;
            if (!Guests.SoupKnown(Meta)) { Serve(best, false); return; }
            Modal.Open<AskScreen>(s =>
            {
                s.icon = "mothers_soup"; s.text = Loc.T("king.choice");
                s.answers.Add((Loc.T("king.soup"), () => Serve("mothers_soup", true))); s.answers.Add((Loc.T("king.dish"), () => Serve(best, false))); s.safe = 1;
            });
            void Serve(string what, bool cure)
            {
                _served = true; plate.Serve(what); Meta.kingFed++; Sfx.I?.Play("king_eats", 1f, x: king.body.pos.x); Telemetry.Log("king_fed", what);
                StartCoroutine(Later(1.6f, () =>
                {
                    king.Sleep(); if (!cure) { SaveSystem.Save(Meta); StartCoroutine(Later(0.9f, () => { if (Run != null) KingSays(Meta.kingFed == 1 ? "fed" : "fed2"); })); return; }
                    Meta.SetFlag("cured"); SaveSystem.Save(Meta);
                    StartCoroutine(Later(1.2f, () => { PrologueScreen p = null; p = Modal.Open<PrologueScreen>(s => { s.set = "cure_"; s.done = () => { p.Close(false); EndRun("win"); }; }); }));
                }));
            }
        }

        /// <summary>The last blow: written down at once, so neither the menu nor closing the game takes it back.</summary>
        public void Fallen() { if (Run == null) return; Run.hp = 0f; SaveSystem.Save(Run); }

        public void OnTimDied()
        {
            if (_dying) return;
            _dying = true;
            if (Run == null) { ToTavern(); return; }
            Meta.deaths++;
            EndRun("death:" + Killer());
        }

        string Killer() => tim.LastHurtBy switch { Enemy e => e.data.id, Projectile p when p.thrower => p.thrower.data.id, string s => s, _ => "" };

        /// <summary>What comes home: everything after a win, half of the backpack after a death, and whatever the lift already took.</summary>
        public void EndRun(string how)
        {
            Provision.CollectAll();
            var r = Run; var m = Meta;
            bool win = how == "win";
            float keep = win ? 1f : how == "left" ? 0.5f : 0.5f + 0.15f * m.Upgrade("mimic_belly");
            int home = Mathf.RoundToInt(r.provision * keep) + r.sentHome;
            m.provision += home; m.lastHome = home; m.lastKills = r.kills; m.lastEnd = how; m.lastBiome = r.biome;
            foreach (var g in r.goods) SaveSystem.Add(m.goods, g.id, g.n);
            if (win) { m.wins++; foreach (var s in m.stars) SaveSystem.Add(m.starWins, s, 1); }
            Enemy.HpMult = Enemy.PaceMult = 1f;
            m.playTime += r.time;
            Telemetry.Log("run_end", how, $"{home};{r.kills};{Mathf.RoundToInt(r.time)}");
            SaveSystem.DropRun();
            GameSettings.Save();                     // "No burning" counts deaths across sessions
            Run = null;
            Guests.Arrivals(m);
            SaveSystem.Save(m);
            ToTavern();
        }

        public void ToTavern() => StartCoroutine(Go(() =>
        {
            Clean();
            Where = "tavern"; Run = null;
            hud.Show(false); tim.Equip(Content.Weapon(Meta.weapon), Meta.aspect);
            Build("tavern", new RunSave { biome = "tavern", seed = 7 }, false);
            Sfx.I?.Ambient("ambient_tavern", 0.5f);
            Tavern.Arrive(Level);
        }));

        /// <summary>Fade out, change the place, fade in. Input does nothing in between.</summary>
        IEnumerator Go(Action change)
        {
            while (Busy) yield return null;
            Busy = true;
            fader.FadeOut(0.28f);
            for (float t = 0f; t < 0.32f; t += GameTime.RealDelta) yield return null;
            Modal.CloseAll();
            change();
            _dying = false;
            yield return null;
            fader.FadeIn(0.35f);
            Busy = false;
        }

        void Clean()
        {
            Tavern.Supper = false;
            if (Level) { Level.gameObject.SetActive(false); Destroy(Level.gameObject); Level = null; }
            EnemyPool.I?.ClearAll();
            Telegraphs.I?.ClearAll(); Provision.ClearAll(); Projectile.ClearAll(); Patch.ClearAll(); Utensils.Reset(); Boomerang.ClearAll(); Blaze.ClearAll(); Bubble.ClearAll(); Puff.ClearAll(); DishEffects.Reset();
            Fx.I?.ClearAll();
            TimeManager.I?.ClearAll();
            Arena.I?.Clear();
            Stage.I = null;
        }

        public void SaveAndQuit()
        {
            Provision.CollectAll();
            if (Run != null && Level && tim.state != Player.State.Dead) Level.SaveRun();
            if (Meta != null) SaveSystem.Save(Meta);
            StartCoroutine(Go(Title));
        }

        // ------------------------------------------------------------------ pickups
        public void Got(Provision.Kind kind, string what, bool quiet = false)
        {
            if (Run == null) return;
            if (quiet) { if (kind == Provision.Kind.Coin) Run.coins++; else if (kind == Provision.Kind.Spice) Run.spice++; else SaveSystem.Add(Run.goods, what, 1); return; }
            switch (kind)
            {
                case Provision.Kind.Coin: Run.coins++; break;
                case Provision.Kind.Spice: Run.spice++; Floaters.Show(Content.Spr("spice"), tim.Center + new Vector2(0f, 1.1f)); Sfx.I?.Play("goods_get", 0.8f, 1.2f); break;
                case Provision.Kind.Goods:
                    SaveSystem.Add(Run.goods, what, 1); Floaters.Show(Content.Spr("goods_" + what), tim.Center + new Vector2(0f, 1.1f)); Sfx.I?.Play("goods_get", 0.9f);
                    Vip.Found(); Telemetry.Log("goods", what); break;
            }
        }

        public void OnKill(Enemy e) { SaveSystem.Add(Meta.bestiary, e.data.id.Replace("-small", ""), 1); }

        // ------------------------------------------------------------------ the campfire
        public void OpenCampfire(Campfire fire)
        {
            int cards = Stars.On("fussy") ? 2 : 3;
            // every fire shows its own cards, the same after a reload; spice brings ones that were not on the table yet
            var seen = new HashSet<string>(Run.offer.StartsWith(fire.id + ":") ? Run.offer.Substring(Run.offer.IndexOf(':') + 1).Split(',') : Array.Empty<string>());
            List<RunDish> Roll()
            {
                var o = Cookbook.Offer(Run, Content.I.dishes, Meta.recipes, new System.Random(Run.seed + fire.id * 101 + Run.rerolls * 7919), cards, seen);
                if (Run.fires == 0 && Meta.Upgrade("scale_pot") > 0) foreach (var d in o) d.rarity = Mathf.Max(d.rarity, 1);
                return o;
            }
            var offer = Roll();
            Telemetry.Log("offer", string.Join(",", offer.Select(o => o.id + ":" + o.rarity)));
            LevelCamera.I.closeUp = tim.transform;
            tim.facing = fire.pos.x >= tim.body.pos.x ? 1 : -1;
            Modal.Open<CampfireScreen>(s =>
            {
                s.offer = offer; s.roll = Roll; s.free = Run.fires == 0;
                s.spice = () => { if (Run.spice <= 0) return false; foreach (var o in s.offer) seen.Add(o.id); Run.offer = fire.id + ":" + string.Join(",", seen); Run.spice--; Run.rerolls++; Telemetry.Log("reroll"); return true; };
                s.take = d => { if (d != null) Cook(d); else Sizzle(null); Finish(fire); };
                s.rest = () => { Rest(); Finish(fire); }; s.full = tim.hp > tim.MaxHp - 1f && tim.snacks >= Run.snackMax;
                s.left = () => { LevelCamera.I.closeUp = null; Level.SaveRun(); };
            });
        }

        void Finish(Campfire fire)
        {
            Run.fires++; fire.Finish();
            StartCoroutine(Later(0.9f, () => { if (LevelCamera.I) LevelCamera.I.closeUp = null; }));
            Level.SaveRun();
        }

        public void After(float s, Action a) => StartCoroutine(Later(s, a));
        IEnumerator Later(float s, Action a) { for (float t = 0f; t < s; t += GameTime.RealDelta) yield return null; a(); }

        void Cook(RunDish d)
        {
            Cookbook.Take(Run, d, Content.I.dishes);
            if (Content.Dish(d.id)?.slot == DishSlot.Snack && tim.snacks < Run.snackMax) tim.snacks++;      // cooked for the basket: one goes in at once
            if (!Meta.cooked.Contains(d.id)) { Meta.cooked.Add(d.id); SaveSystem.Save(Meta); }
            Sizzle(Content.Dish(d.id));
        }

        /// <summary>The short tasty accent: the dish hops up with steam, Tim eats it standing.</summary>
        void Sizzle(DishData d)
        {
            Sfx.I?.Play("sizzle", 0.9f, 1f, 0f);
            tim.fx.Squash(1.2f, 0.85f);
            if (d) Floaters.Show(d.icon, tim.Center + new Vector2(0f, 1.6f), size: 1.7f);
            for (int i = -1; i <= 1; i++) Fx.I?.Spawn("vfx_steam", tim.Center + new Vector2(i * 0.4f, 0.8f), 0, 1f, 1, Fx.CloudOrder);
            tim.Bite();
        }

        void Rest()
        {
            tim.hp = Mathf.Min(tim.MaxHp, tim.hp + tim.MaxHp * 0.35f);
            if (tim.snacks < Run.snackMax) { tim.snacks++; Floaters.Show(Content.Spr("basket"), tim.Center + new Vector2(0f, 1.1f)); }
            Sfx.I?.Play("snack_done", 0.9f, 0.9f);
            for (int i = -1; i <= 1; i++) Fx.I?.Spawn("vfx_steam", tim.Center + new Vector2(i * 0.4f, 0.5f), 0, 0.9f, 1, Fx.CloudOrder);
            Telemetry.Log("rest");
        }

        /// <summary>A dish that costs nothing (behind the hot door, from a guest): always of the given rarity.</summary>
        public void OpenGift(int rarity)
        {
            var offer = Cookbook.Offer(Run, Content.I.dishes, Meta.recipes, new System.Random(Run.seed + 555 + Run.fires), 3);
            foreach (var o in offer) o.rarity = Mathf.Max(o.rarity, rarity);
            if (offer.Count == 0) { Run.spice += 2; return; }
            Modal.Open<CampfireScreen>(s => { s.offer = offer; s.gift = true; s.take = d => { Cook(d); Level.SaveRun(); }; });
        }

        // ------------------------------------------------------------------ questions
        public void AskCursed(Chest c) => Modal.Open<AskScreen>(s =>
        {
            s.icon = "chest_spoiled"; s.text = Loc.T("ask.cursed");
            s.answers.Add((Loc.T("ask.no"), null)); s.answers.Add((Loc.T("ask.cursed.yes"), c.Open)); s.safe = 0;      // a hasty A leaves it shut
        });

        /// <summary>The first time a gadget lands in the pocket: what it is and what it does.</summary>
        public void TellGadget(string id)
        {
            if (Meta.Flag("gadget:" + id)) return;
            Meta.SetFlag("gadget:" + id); var u = Content.Utensil(id);
            Modal.Open<AskScreen>(s => { s.icon = "gadget_" + id; s.head = u.Name; s.text = u.Desc; s.answers.Add((Loc.T("ask.ok"), null)); });
        }

        public void AskGadget(GadgetStand g) => Modal.Open<AskScreen>(s =>
        {
            var u = Content.Utensil(g.gadget);
            s.icon = "gadget_" + g.gadget; s.head = u.Name; s.text = u.Desc;
            for (int i = 0; i < 2; i++) { int slot = i; s.answers.Add((Loc.T("ask.instead", Utensils.In(i).Name), () => { Meta.SetFlag("gadget:" + g.gadget); g.Take(slot); })); }
            s.answers.Add((Loc.T("ask.leave"), null)); s.safe = 2;
        });

        public void AskVip(VipNote n)
        {
            string from = Guests.Present(Meta).OrderBy(_ => UnityEngine.Random.value).FirstOrDefault() ?? "mimic";
            string kind = Vip.Kinds[Mathf.Abs(Run.seed + n.id) % Vip.Kinds.Length];
            Modal.Open<AskScreen>(s =>
            {
                s.icon = "portrait_" + from; s.head = Loc.T("guest." + from); s.text = Loc.T("vip." + kind + "." + from, Vip.Need(kind));
                s.answers.Add((Loc.T("ask.vip.yes"), () => { Vip.Accept(kind, from); n.Taken(); })); s.answers.Add((Loc.T("ask.no"), null)); s.safe = 1;
            });
        }

        public void VipReward(string kind)
        {
            Sfx.I?.Play("wave_clear", 0.9f, 1.1f);
            string g = Loot.Gadget(new System.Random(Run.seed + Run.kills));
            if (kind != "elites" && g != "") GadgetStand.PutDown(Level, tim.body.pos + new Vector2(tim.facing * 1.6f, 0f), g);
            else StartCoroutine(Later(0.8f, () => { if (Run != null && !Modal.Any) OpenGift(1); }));
            Run.coins += 10;
        }

        // ------------------------------------------------------------------ the spice merchant
        public void OpenShop(Merchant who)
        {
            if (Run.shop == "")
            {
                var rng = new System.Random(Run.seed + 77 + Run.route.Count * 13);
                var dish = Cookbook.Offer(Run, Content.I.dishes, Meta.recipes, rng, 1).FirstOrDefault();
                Run.shop = $"spice:12|snack:18|{(Loot.Gadget(rng) is { Length: > 0 } g ? $"gadget.{g}:25" : "food:15")}" + (dish != null ? $"|dish.{dish.id}.{dish.rarity}:{22 + 10 * dish.rarity}" : "");
            }
            float k = (Stars.On("empty_purse") ? 1.5f : 1f) * (Meta.Upgrade("crown_hook") > 0 && !Run.route.Contains("bakery") && !Run.route.Contains("mine") ? 0.75f : 1f);
            Modal.Open<ListScreen>(s =>
            {
                s.title = Loc.T("shop.title");
                s.stock = () => new List<(string, string)> { ("coin", Run.coins.ToString()) };
                void Fill()
                {
                    s.rows.Clear();
                    foreach (var item in Run.shop.Split('|'))
                    {
                        var p = item.Split(':'); var id = p[0].Split('.'); int price = Mathf.RoundToInt(int.Parse(p[1]) * k);
                        bool sold = p.Length > 2;
                        string name = id[0] switch { "spice" => Loc.T("shop.spice"), "snack" => Loc.T("shop.snack"), "food" => Loc.T("shop.food"), "gadget" => Content.Utensil(id[1]).Name, _ => Content.Dish(id[1]).Name };
                        string note = id[0] switch { "spice" => Loc.T("shop.spice.note"), "snack" => Loc.T("shop.snack.note"), "food" => Loc.T("shop.food.note"), "gadget" => Content.Utensil(id[1]).Desc, _ => Cookbook.Describe(Content.Dish(id[1]), int.Parse(id[2])) + ". " + Loc.T("slot." + Content.Dish(id[1]).slot) + (Cookbook.InSlot(Run, Content.Dish(id[1]).slot, Content.I.dishes) is { } was ? ", " + Loc.T("card.replaces", was.Name) : "") };
                        string icon = id[0] switch { "spice" => "spice", "snack" => "basket", "food" => "bundle", "gadget" => "gadget_" + id[1], _ => "dish_" + id[1] };
                        s.Add(() => sold ? Loc.T("shop.sold") : name, sold ? (Action)null : () =>
                        {
                            if (Run.coins < price || id[0] == "snack" && tim.snacks >= Run.snackMax) { Sfx.I?.Play("ui_refuse", 0.7f, 1f, 0f); s.Say(Loc.T(Run.coins < price ? "shop.poor" : "shop.fullsnack")); return; }
                            Run.coins -= price; Telemetry.Log("buy", p[0], price.ToString());
                            Run.shop = string.Join("|", Run.shop.Split('|').Select((x, i) => i == Array.IndexOf(Run.shop.Split('|'), item) ? x + ":sold" : x));
                            Sfx.I?.Play("coin_pay", 0.8f, 1f, 0f);
                            switch (id[0])
                            {
                                case "spice": Run.spice++; break;
                                case "snack": tim.snacks++; break;
                                case "food": Run.provision += 8; break;
                                case "dish": Cook(new RunDish { id = id[1], rarity = int.Parse(id[2]) }); break;
                                case "gadget": int slot = Run.utensils[0] == "" ? 0 : Run.utensils[1] == "" ? 1 : -1; if (slot >= 0) { Run.utensils[slot] = id[1]; Utensils.Ready[slot] = -1f; } else GadgetStand.PutDown(Level, who.pos + new Vector2(-1.8f, 0f), id[1]); break;
                            }
                            Level.SaveRun();
                            Fill(); s.Rebuild();
                        }, note: () => sold ? "" : note, icon: () => sold ? "" : icon, price: sold ? null : () => new List<(string, int, bool)> { ("coin", price, Run.coins >= price) }, dim: () => sold);
                    }
                }
                Fill();
            });
        }

        // ------------------------------------------------------------------ the courier's lifts
        /// <summary>Between the stops Tim has already seen: no walking back through empty rooms.</summary>
        public void OpenStops(LiftStop from) => Modal.Open<ListScreen>(s =>
        {
            s.title = Loc.T("stops.title"); s.width = 900f;
            int fire = 0;
            foreach (var t in Level.things.OfType<LiftStop>())
            {
                var stop = t; var type = t.room.node.type; if (type == RoomType.Campfire) fire++;
                if (stop == from || !Run.seen.Contains(t.room.node.id)) continue;
                int n = fire; s.Add(() => type == RoomType.Start ? Loc.T("stops.start") : type == RoomType.Exit ? Loc.T("stops.exit") : Loc.T("stops.fire", n), () => { s.Close(false); StartCoroutine(Ride(stop)); }, icon: () => type == RoomType.Campfire ? "icon_fire" : "icon_exit");
            }
            if (s.rows.Count == 0) s.Add(() => Loc.T("stops.none"), () => s.Close(), dim: () => true);
        });
        public void RideTo(Vector2 at) => StartCoroutine(Ride(at, null));
        IEnumerator Ride(LiftStop to) => Ride(to.pos, to);
        IEnumerator Ride(Vector2 at, LiftStop to)
        {
            Busy = true; Sfx.I?.Play("lift", 0.9f); fader.FadeOut(0.25f);
            for (float t = 0f; t < 0.3f; t += GameTime.RealDelta) yield return null;
            tim.Relocate(at + new Vector2(0f, 0.05f)); yield return null; LevelCamera.I.Cut();
            fader.FadeIn(0.3f); Busy = false; to?.fxPop();
        }

        // ------------------------------------------------------------------ the field kitchen
        /// <summary>The lift home: provision sent now is safe from death and gone for this run.</summary>
        public void OpenLift()
        {
            float k = Stars.On("stingy_lift") ? 0.6f : 1f;
            Modal.Open<ListScreen>(s =>
            {
                s.title = Loc.T("lift.title"); s.width = 900f;
                s.stock = () => new List<(string, string)> { ("provision", Run.provision.ToString()), ("icon_tavern", Run.sentHome.ToString()) };
                foreach (int n in new[] { 5, 10, 9999 })
                {
                    int amount = n;
                    s.Add(() => Loc.T(amount > 999 ? "lift.all" : "lift.some", amount), () =>
                    {
                        int x = Mathf.Min(amount, Run.provision);
                        if (x <= 0) { Sfx.I?.Play("ui_refuse", 0.7f, 1f, 0f); return; }
                        Run.provision -= x; Run.sentHome += Mathf.RoundToInt(x * k); Telemetry.Log("lift", x.ToString());
                        Sfx.I?.Play("lift", 0.8f, 1f, 0f); Level.SaveRun();
                    }, note: () => Loc.T("lift.note"), dim: () => Run.provision <= 0);
                }
            });
        }

        // ------------------------------------------------------------------ pause and map
        void Update()
        {
            if (!tim || tim.input == null || Busy || Modal.Any || Where == "title" || !tim.gameObject.activeSelf || tim.state == Player.State.Dead || Tavern.Supper) return;
            if (tim.input.pause.WasPressedThisFrame()) Pause();
            else if (tim.input.mapView.WasPressedThisFrame() && Where == "biome" && !Sandbox.Human) Modal.Open<MapScreen>();
        }

        void Pause() => Modal.Open<ListScreen>(s =>
        {
            s.title = Loc.T("pause.title"); s.width = 900f;
            s.Add(() => Loc.T("pause.resume"), () => s.Close());
            if (Run != null) s.Add(() => Loc.T("pause.run"), () => Modal.Open<RunScreen>());
            if (Where == "biome") s.Add(() => Loc.T("pause.map"), () => Modal.Open<MapScreen>());
            s.Add(() => Loc.T("pause.controls"), () => Modal.Open<ControlsScreen>());
            s.Add(() => Loc.T("pause.keys"), () => Modal.Open<ControlsScreen>(c => c.keys = true));
            s.Add(() => Loc.T("pause.settings"), () => Settings.Open());
            if (Run != null) s.Add(() => Loc.T("pause.home"), () => Modal.Open<AskScreen>(a =>
            {
                a.icon = "icon_tavern"; a.text = Loc.T("ask.home");
                a.answers.Add((Loc.T("ask.home.yes"), () => { Modal.CloseAll(); EndRun("left"); })); a.answers.Add((Loc.T("ask.stay"), null)); a.safe = 1;
            }));
            s.Add(() => Loc.T(Run != null ? "pause.quit" : "pause.quit.tavern"), () => { s.Close(); SaveAndQuit(); });
        });

        void OnApplicationQuit()
        {
            if (Run != null && Level && tim && tim.state != Player.State.Dead) { Provision.CollectAll(); Level.SaveRun(); }
            if (Meta != null) SaveSystem.Save(Meta);
        }
    }
}
