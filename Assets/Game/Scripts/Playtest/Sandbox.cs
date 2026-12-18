using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Kitchen
{
    /// <summary>The synergy theorist's arena (stand only): any build, any beasts or boss, a bot in the fight, numbers back.
    /// Commands come through PlaytestHost.Dev: "sandbox", "exp {json}", "exp-done", "exp-result", "catalog".</summary>
    public class Sandbox : MonoBehaviour
    {
        [System.Serializable]
        public class Exp
        {
            public string weapon = "pan", aspect = "";
            public string[] dishes = new string[0];      // "id" or "id:rarity" (rarity 0..2)
            public string[] utensils = new string[0];
            public string[] enemies = new string[0];     // "id" or "id@elite"
            public string boss = "";                     // a boss biome: crab, basilisk, mammoth, sundew, throne
            public string profile = "reader";
            public float seconds = 30f;
            public int seed = 1;
            public float hp = 0f;                         // 0: full
            public string room = "";                      // the arena's file (absolute path from the stand)
        }

        public static Sandbox I { get; private set; }
        /// <summary>A flat arena with two shelves; it exists only here, never in a run.</summary>
        const string ArenaText = @"== arena FieldKitchen oneway
##################################################
#................................................#
#................................................#
#................................................#
#................................................#
#................................................#
#................................................#
#................................................#
#................................................#
#................................................#
#......------........................------......#
#................................................#
#................................................#
#................................................#
#....@...........................................#
##################################################
##################################################";
        public static bool Human;                         // a person in the release build (-sandbox spicy): no bot, a menu on the map button
        public static string HumanCuisine = "";
        public static bool Mortal;                        // false: a lethal blow is counted, then the soup refills
        public Exp exp;
        Pilot _pilot;
        float _start, _clearAt = -1f, _diedAt = -1f;
        int _deaths, _hits, _snacks0, _spawned;
        float _dealt, _direct, _taken;
        readonly Dictionary<string, float> _takenBy = new(), _status = new(), _dealtTo = new();
        readonly List<(string id, float t)> _kills = new();
        readonly HashSet<Enemy> _alive = new();
        readonly List<float> _phases = new(); int _phase = 1;      // when a boss's phases began
        readonly Dictionary<string, int> _attacks = new();          // a boss's attacks by their warning: how often each was thrown
        float _lastWind = -1f;

        static float Num(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        float T => GameTime.Now - _start;

        /// <summary>"sandbox [weapon] [aspect]" or an experiment: a fresh arena (or the boss's own) with the build on Tim.</summary>
        public static string Arena(Exp e)
        {
            Modal.CloseAll(); Tour.Active = false; PlaytestHost.Driver = null;
            Game.Meta = Game.Fresh(); Game.Meta.runs = 6; Game.Meta.SetFlag("boss:crab");
            foreach (var t in new[] { "campfire", "chest", "guest", "merchant" }) Game.Meta.SetFlag("used:" + t);
            string biome = string.IsNullOrEmpty(e.boss) ? "sandbox" : e.boss;
            if (biome == "sandbox")
            {
                // like the feel testing ground: a place that exists only on the stand
                if (Content.Biome("sandbox") == null) Content.I.biomes.Add(new BiomeData { id = "sandbox", tier = 0, skin = "cellar", backdrop = new[] { "cellar" }, graphs = new[] { "fieldkitchen" }, dark = Content.Biome("cellar").dark });
                Content.Override("sandbox", string.IsNullOrEmpty(e.room) || !System.IO.File.Exists(e.room) ? ArenaText : System.IO.File.ReadAllText(e.room));
            }
            Game.Run = new RunSave { seed = e.seed, biome = biome, weapon = e.weapon, aspect = e.aspect ?? "", place = "biome", hp = 100f, maxHp = 100f };
            Game.Run.route.Add(biome);
            foreach (var d in e.dishes ?? new string[0])
            {
                var p = d.Split(':');
                if (Content.Dish(p[0]) == null) return "no dish " + p[0];
                Cookbook.Take(Game.Run, new RunDish { id = p[0], rarity = p.Length > 1 ? int.Parse(p[1]) : 0 }, Content.I.dishes);
            }
            var u = e.utensils ?? new string[0];
            for (int i = 0; i < u.Length && i < Game.Run.utensils.Length; i++) { if (Content.Utensil(u[i]) == null) return "no utensil " + u[i]; Game.Run.utensils[i] = u[i]; }
            if (!Content.I.weapons.Any(w => w.id == e.weapon)) return "no weapon " + e.weapon;
            Game.I.EnterPlace(false); Game.I.fader.FadeIn(0.01f);
            var tim = Combat.Player; tim.hp = e.hp > 0f ? e.hp : tim.MaxHp; tim.snacks = tim.SnackMax;
            if (!I) I = new GameObject("Sandbox").AddComponent<Sandbox>();
            I.Begin(e);
            return "ok " + biome;
        }

        void Begin(Exp e)
        {
            exp = e; _start = GameTime.Now; _clearAt = _diedAt = -1f; _deaths = _hits = _spawned = 0; _dealt = _direct = _taken = 0f;
            _takenBy.Clear(); _status.Clear(); _kills.Clear(); _alive.Clear(); _dealtTo.Clear(); _phases.Clear(); _phase = 1; _attacks.Clear(); _lastWind = -1f;
            _snacks0 = Combat.Player.snacks;
            var tim = Combat.Player; var room = Level.I.Current ?? Level.I.rooms[0];
            int k = 0;
            foreach (var s in e.enemies ?? new string[0])
            {
                var p = s.Split('@'); var data = Content.Enemy(p[0]); if (data == null) continue;
                var en = EnemyPool.I.Take(data); en.zone = room.inner; en.elite = p.Length > 1;
                float x = tim.body.pos.x + 5f + 1.8f * k++;
                if (x > room.inner.xMax - 1f) x = tim.body.pos.x + 3f + (k % 4);
                en.Init(new Vector2(x, tim.body.pos.y + (data.flies ? 2.5f : 0.2f)));
                _spawned++;
            }
            _pilot = string.IsNullOrEmpty(e.profile) || e.profile == "none" || PlaytestHost.Pad == null ? null : new Pilot(PlaytestHost.Pad, Pilot.Profile.Of(e.profile), e.seed);
            PlaytestHost.Driver = _pilot == null ? null : _ => _pilot.Tick();
        }

        void OnEnable() { Enemy.Damaged += OnDamage; Player.Hurt += OnHurt; }
        void OnDisable() { Enemy.Damaged -= OnDamage; Player.Hurt -= OnHurt; if (PlaytestHost.Driver != null) PlaytestHost.Driver = null; }

        void OnDamage(Enemy e, float d) { if (exp == null) return; _dealt += d; if (Enemy.Direct) _direct += d; Add(_dealtTo, e.data.id, d); }

        void OnHurt(HitInfo h, float d)
        {
            if (exp == null) return;
            _taken += d; _hits++;
            Add(_takenBy, Source(h), d);
            var tim = Combat.Player;
            if (tim.hp <= 0f) { _deaths++; if (_diedAt < 0f) _diedAt = T; if (!Mortal) tim.hp = tim.MaxHp; }
        }

        public static string Source(HitInfo h)
        {
            string who = h.source switch { Enemy en => en.data.id + (en.elite ? "@elite" : ""), string s => s, null => "?", var o => o.GetType().Name };
            return who + (h.attack ? "/" + h.attack.name : "");
        }

        static void Add(Dictionary<string, float> d, string k, float v) { d.TryGetValue(k, out float o); d[k] = o + v; }

        void Update()
        {
            if (Human && Game.I && Game.I.Where == "biome" && !Modal.Any && Combat.Player && Combat.Player.input.mapView.WasPressedThisFrame()) Menu();
            if (exp == null) return;
            foreach (var e in Combat.Enemies)
            {
                if (e.dead) continue;
                _alive.Add(e);
                var s = e.status; float dt = GameTime.Delta;
                if (s.Burning) Add(_status, "burn", dt);
                if (s.Wet) Add(_status, "wet", dt);
                if (s.Sticky) Add(_status, "caramel", dt);
                if (s.Frozen) Add(_status, "frozen", dt);
                if (s.Chilled) Add(_status, "chill", dt);
                if (s.Ferment > 0) Add(_status, "ferment", dt);
                if (s.Blind) Add(_status, "blind", dt);
                if (e.Stunned) Add(_status, "stunned", dt);
            }
            foreach (var e in _alive.ToArray()) if (e.dead || !Combat.Enemies.Contains(e)) { _alive.Remove(e); _kills.Add((e.data.id, T)); }
            foreach (var b in Combat.Enemies.OfType<Boss>()) if (b.Phase != _phase) { _phase = b.Phase; _phases.Add(T); }
            foreach (var e in Combat.Enemies) if (e.IsBoss && e.InWindup && e.LastWindupStart > _lastWind) { _lastWind = e.LastWindupStart; string a = string.IsNullOrEmpty(e.LastWarning) ? e.stateName : e.LastWarning; _attacks.TryGetValue(a, out int n); _attacks[a] = n + 1; }
            if (_clearAt < 0f && Combat.Enemies.OfType<King>().Any(k => k.Waiting)) _clearAt = T;      // the King does not pop: he sits and waits for the plate
            if (_clearAt < 0f && T > 0.5f && Combat.Enemies.Count(e => !e.dead) == 0 && (_spawned > 0 || !string.IsNullOrEmpty(exp.boss))) _clearAt = T;
        }

        public bool Done => exp == null || _clearAt >= 0f || T >= exp.seconds || Mortal && _diedAt >= 0f;

        public string Result()
        {
            var inv = CultureInfo.InvariantCulture; string N(float v) => v.ToString("0.##", inv);
            string Map(Dictionary<string, float> d) => "{" + string.Join(",", d.OrderByDescending(kv => kv.Value).Select(kv => $"\"{kv.Key}\":{N(kv.Value)}")) + "}";
            float dur = _clearAt >= 0f ? _clearAt : Mathf.Min(T, exp.seconds);
            var tim = Combat.Player;
            var sb = new StringBuilder("{");
            sb.Append($"\"seconds\":{N(dur)},\"cleared\":{(_clearAt >= 0f ? "true" : "false")},\"dealt\":{N(_dealt)},\"dealt_direct\":{N(_direct)},\"dealt_other\":{N(_dealt - _direct)},\"dps\":{N(_dealt / Mathf.Max(0.1f, dur))},");
            sb.Append($"\"kills\":[{string.Join(",", _kills.Select(k => $"{{\"id\":\"{k.id}\",\"t\":{N(k.t)}}}"))}],\"dealt_to\":{Map(_dealtTo)},");
            sb.Append($"\"taken\":{N(_taken)},\"hits_taken\":{_hits},\"taken_by\":{Map(_takenBy)},\"lethal_blows\":{_deaths},\"first_lethal_at\":{N(_diedAt)},");
            sb.Append($"\"boss_phases_at\":[{string.Join(",", _phases.Select(N))}],\"boss_windups\":{{{string.Join(",", _attacks.Select(kv => $"\"{kv.Key}\":{kv.Value}"))}}},");
            sb.Append($"\"status_seconds\":{Map(_status)},\"rolls\":{_pilot?.rolls ?? 0},\"threats_ignored\":{_pilot?.misses ?? 0},\"snacks_used\":{Mathf.Max(0, _snacks0 - tim.snacks)},\"hp_end\":{N(tim.hp)}");
            sb.Append("}");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ a person's way in (the release build: Kitchen.exe -sandbox spicy)
        public static void StartHuman(string cuisine)
        {
            Human = true; HumanCuisine = cuisine;
            Arena(new Exp { profile = "none", seconds = 1e7f, seed = 1 });
            Menu();
        }

        static readonly (string label, string[] who)[] Packs =
        {
            ("слизни ×3", new[] { "truffle-slime", "truffle-slime", "truffle-slime" }), ("жабы ×2", new[] { "spore-toad", "spore-toad" }),
            ("кроты ×2", new[] { "moss-mole", "moss-mole" }), ("толпа ×6", new[] { "truffle-slime", "truffle-slime", "honey-slime", "moss-mole", "spore-toad", "truffle-slime" }),
            ("элитная жаба", new[] { "spore-toad@elite" }), ("болотные жабы ×2", new[] { "bog-toad", "bog-toad" }), ("крабы-раки ×2", new[] { "crayfish", "crayfish" }),
        };

        static void Menu() => Modal.Open<ListScreen>(s =>
        {
            s.title = "Песочница"; s.width = 1240f;
            var run = Game.Run; var tim = Combat.Player;
            bool Mine(DishData d) => HumanCuisine == "" || d.cuisine.ToString().ToLowerInvariant() == HumanCuisine || d.fusion && d.second.ToString().ToLowerInvariant() == HumanCuisine;
            foreach (var d in Content.I.dishes.Where(Mine))
            {
                var dish = d;
                s.Add(() => dish.Name + (run.Dish(dish.id) != null ? " — взято" : ""), () =>
                {
                    if (run.Dish(dish.id) != null) run.dishes.RemoveAll(x => x.id == dish.id);
                    else Cookbook.Take(run, new RunDish { id = dish.id }, Content.I.dishes);
                    s.Refresh();
                }, note: () => Cookbook.Describe(dish) + ". " + Loc.T("slot." + dish.slot), icon: () => "dish_" + dish.id);
            }
            foreach (var u in new[] { "mousetrap", "pressure_cooker", "toaster", "whisk" })
            {
                var id = u; if (Content.Utensil(id) == null) continue;
                s.Add(() => Content.Utensil(id).Name + (run.utensils.Contains(id) ? " — взято" : ""), () =>
                {
                    int k = System.Array.IndexOf(run.utensils, id);
                    if (k >= 0) run.utensils[k] = ""; else run.utensils[run.utensils[0] == "" ? 0 : 1] = id;
                    s.Refresh();
                }, note: () => Content.Utensil(id).Desc, icon: () => "gadget_" + id);
            }
            foreach (var (label, who) in Packs)
            {
                var list = who;
                s.Add(() => "Позвать: " + label, () =>
                {
                    s.Close();
                    var room = Level.I.Current ?? Level.I.rooms[0]; int k = 0;
                    foreach (var w in list)
                    {
                        var p = w.Split('@'); var en = EnemyPool.I.Take(Content.Enemy(p[0])); en.zone = room.inner; en.elite = p.Length > 1; en.spawnId = -1;
                        float x = tim.body.pos.x + (k % 2 == 0 ? 5f : -5f) + 0.9f * k; k++;
                        en.Init(new Vector2(Mathf.Clamp(x, room.inner.xMin + 1f, room.inner.xMax - 1f), tim.body.pos.y + 0.2f));
                    }
                });
            }
            s.Add(() => "Суп и корзинки заново", () => { tim.hp = tim.MaxHp; tim.snacks = tim.SnackMax; s.Close(); });
        });

        /// <summary>Everything the theorist can hand out, with the game's own words for it.</summary>
        public static string Catalog()
        {
            var c = Content.I; string E(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "'").Replace("\n", " ");
            var sb = new StringBuilder("{\"dishes\":[");
            sb.Append(string.Join(",", c.dishes.Select(d => $"{{\"id\":\"{d.id}\",\"name\":\"{E(d.Name)}\",\"cuisine\":\"{d.cuisine}\",\"slot\":\"{d.slot}\",\"fusion\":{(d.fusion ? "\"" + d.second + "\"" : "false")},\"signature\":{(d.signature ? "\"" + d.key + "\"" : "false")},\"text\":\"{E(Cookbook.Describe(d))}\"}}")));
            sb.Append("],\"utensils\":[").Append(string.Join(",", c.utensils.Select(u => $"{{\"id\":\"{u.id}\",\"name\":\"{E(u.Name)}\",\"text\":\"{E(u.Desc)}\"}}")));
            sb.Append("],\"weapons\":[").Append(string.Join(",", c.weapons.Select(w => $"{{\"id\":\"{w.id}\",\"aspects\":[{string.Join(",", (w.aspects ?? new WeaponAspect[0]).Select(a => $"{{\"id\":\"{a.id}\",\"name\":\"{E(a.Name(w.id))}\",\"text\":\"{E(a.Desc(w.id))}\"}}"))}]}}")));
            sb.Append("],\"enemies\":[").Append(string.Join(",", c.enemies.Select(e => $"\"{e.id}\"")));
            sb.Append("],\"bosses\":[").Append(string.Join(",", c.biomes.Where(b => b.graphs.Contains("boss")).Select(b => $"\"{b.id}\""))).Append("]}");
            return sb.ToString();
        }
    }
}
