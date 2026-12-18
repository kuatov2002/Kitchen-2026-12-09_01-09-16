using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

namespace Kitchen
{
    /// <summary>A bot that plays whole runs on the stand build (-playtestBot cfg.json) and counts: the balance bot (a profile of
    /// hands, a way of picking dishes, series of runs with the meta piling up) and the crawler (immortal, every room, every
    /// boss, a save and a reload in the middle of each biome). It walks between rooms by being carried to the next door
    /// (the time a walk would take is added from the distance), fights with the Pilot's hands, takes what lies in the rooms,
    /// cooks at the fires and shops. One line of JSON per run goes to runs.jsonl; Tools/polish/bots.py sums them up.</summary>
    public class RunBot : MonoBehaviour
    {
        [Serializable]
        public class Cfg
        {
            public string profile = "reader";
            public string picks = "random";     // random | greedy | forced
            public string[] force = new string[0];   // dishes, "gadget:<id>", "weapon:<id>[/<aspect>]" handed over at the start of each run
            public int runs = 1;
            public bool crawler;                // immortal, every room, every boss, a reload in each biome
            public bool deathFrames;            // keep the 3 seconds before each death (pictures for the reviewer)
            public bool firsts;                 // the first time of each thing (hurt, gadget, wind-up, fire, dish, death): 3 s around it, for the reviewer
            public bool film;                   // up to 10 frames of every place a run passes (title, tavern, each biome, each boss): strips for the critic
            public float runMinutes = 70f;      // a run that takes longer is cut ("timeout")
            public string weapon = "";          // "" the tavern's choice, "random" a random owned one
            public bool newGame = true;         // from the title: a new game (the prologue, the first teaching run)
        }

        Cfg _c;
        Pilot _pilot;
        System.Random _rng;
        string _out;
        StreamWriter _runs;
        readonly List<string> _errors = new();

        // per run
        float _travel, _runStart;
        readonly Dictionary<string, float> _takenBy = new();
        readonly List<string> _bossLog = new(), _picks = new(), _biomes = new(), _stuck = new(), _notes = new();
        string _lastBlow = "", _where = "";
        int _assists, _lethal, _kills;
        float _provIn, _provSpent;

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string N(float v) => v.ToString("0.#", Inv);
        static string Q(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "'").Replace("\n", " ").Replace("\r", " ").Replace("\t", " ") + "\"";
        Player Tim => Combat.Player;

        void Start()
        {
            _c = JsonUtility.FromJson<Cfg>(File.ReadAllText(PlaytestHost.Cfg.bot));
            _out = PlaytestHost.Cfg.outDir;
            _rng = new System.Random(PlaytestHost.Cfg.seed);
            _runs = new StreamWriter(Path.Combine(_out, "runs.jsonl"), true) { AutoFlush = true };
            Application.logMessageReceived += (msg, stack, type) => { if (type is LogType.Error or LogType.Exception or LogType.Assert && _errors.Count < 50) _errors.Add(msg + " | " + (stack ?? "").Split('\n')[0]); };
            Player.Hurt += OnHurt;
            Enemy.Damaged += (e, d) => { if (e.dead || e.hp <= 0f) _kills++; };
            if (_c.deathFrames || _c.film || _c.firsts) { PlaytestHost.GrabEvery = 15; PlaytestHost.Grabbed = Grab; }
            StartCoroutine(Main());
        }

        // ------------------------------------------------------------------ the frames before a death
        readonly Queue<(float t, byte[] jpg)> _ring = new();
        readonly Dictionary<string, int> _filmed = new(); float _filmT;
        void Grab(int f, Texture2D tex)
        {
            if (_c.deathFrames || _c.firsts) { _ring.Enqueue((GameTime.Now, tex.EncodeToJPG(70))); while (_ring.Count > 12) _ring.Dequeue(); }
            if (_firstLeft > 0 && --_firstLeft == 0) Dump(_firstName);
            if (!_c.film || GameTime.RealNow - _filmT < 2.5f || Game.I == null || Game.I.Busy) return;
            string place = Game.I.Where == "biome" && Game.Run != null ? (Level.I && Level.I.Biome.boss != "" ? "boss_" : "") + Game.Run.biome : Game.I.Where;
            string key = $"{Game.Meta?.runs ?? 0:00}_{place}";
            _filmed.TryGetValue(key, out int n); if (n >= 10) return;
            _filmed[key] = n + 1; _filmT = GameTime.RealNow;
            string d = Path.Combine(_out, "film", key); Directory.CreateDirectory(d);
            File.WriteAllBytes(Path.Combine(d, (n * 2.5f).ToString("0.0", Inv) + ".jpg"), tex.EncodeToJPG(75));
        }
        int _deathNo;
        void KeepDeath()
        {
            if (!_c.deathFrames) return;
            string d = Path.Combine(_out, "deaths", $"{Game.Meta?.runs ?? 0:00}_{_deathNo++:00}_{_lastBlow.Replace('/', '-').Replace('@', '-')}");
            Directory.CreateDirectory(d);
            float t0 = _ring.Count > 0 ? _ring.Peek().t : 0f;
            foreach (var (t, jpg) in _ring) File.WriteAllBytes(Path.Combine(d, (t - t0).ToString("0.00", Inv) + ".jpg"), jpg);
        }

        int _prov = -1;
        void Update()
        {
            WatchFirsts();
            var r = Game.Run;
            if (r == null) { _prov = -1; return; }
            if (_prov >= 0 && r.provision > _prov) _provIn += r.provision - _prov;
            _prov = r.provision;
        }

        // ------------------------------------------------------------------ the first time of each thing
        readonly HashSet<string> _firsts = new(); string _firstName = ""; int _firstLeft;
        void First(string name)
        {
            if (!_c.firsts || _firsts.Contains(name) || _firstLeft > 0) return;
            _firsts.Add(name); _firstName = name; _firstLeft = 6;      // six more frames after it: 1.5 s
        }
        void Dump(string name)
        {
            string d = Path.Combine(_out, "firsts", name); Directory.CreateDirectory(d);
            float t0 = _ring.Count > 0 ? _ring.Peek().t : 0f;
            foreach (var (t, jpg) in _ring) File.WriteAllBytes(Path.Combine(d, (t - t0).ToString("0.00", Inv) + ".jpg"), jpg);
        }
        void WatchFirsts()
        {
            if (!_c.firsts || Game.Run == null || !Tim) return;
            if (Game.Run.utensils.Any(u => u != "")) First("gadget");
            if (Modal.Top is CampfireScreen) First("campfire");
            if (Game.Run.dishes.Count > 0) First("dish");
            if (Tim.CounterReady) First("answer");
            if (Combat.Enemies.Any(e => !e.dead && e.InWindup && Mathf.Abs(e.body.pos.x - Tim.body.pos.x) < 4f && Mathf.Abs(e.body.pos.y - Tim.body.pos.y) < 2f)) First("windup");
            if (Tim.state == Player.State.Dead) First("death");
            if (!Tim.Grounded && Combat.Enemies.Any(e => !e.dead && Mathf.Abs(e.body.pos.x - Tim.body.pos.x) < 1.6f && Tim.body.pos.y - e.body.pos.y > 1.6f)) First("plop");
        }

        void OnHurt(HitInfo h, float d)
        {
            First("hurt");
            string src = Sandbox.Source(h);
            _takenBy.TryGetValue(src, out float o); _takenBy[src] = o + d;
            if (Tim.hp <= 0f)
            {
                _lastBlow = src; _lethal++;
                if (_c.crawler) Tim.hp = Tim.MaxHp;      // immortal: counted, the soup refills
                else KeepDeath();
            }
        }

        // ------------------------------------------------------------------ hands
        void Drive(bool on)
        {
            if (on && _pilot == null) { _pilot = new Pilot(PlaytestHost.Pad, Pilot.Profile.Of(_c.profile), _rng.Next()); }
            if (!on && _pilot != null) _pilot.Release();
            PlaytestHost.Driver = on ? _ => _pilot.Tick() : null;
        }

        IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
        IEnumerator Seconds(float s) { float end = GameTime.RealNow + s; while (GameTime.RealNow < end) yield return null; }

        IEnumerator Settle()
        {
            for (int i = 0; i < 600 && (Game.I.Busy || Modal.Any); i++) { if (Modal.Any) Answer(); yield return null; }
            yield return Frames(5);
        }

        // ------------------------------------------------------------------ the game from the title to the last run
        IEnumerator Main()
        {
            yield return Frames(30);
            while (!Game.I || Game.I.Where != "title") yield return null;
            if (_c.newGame) Game.I.NewGame(); else Game.I.Continue();
            for (int run = 0; run < _c.runs; run++)
            {
                // to the hatch: the prologue, or a night in the tavern
                for (int i = 0; i < 60 * 60 && Game.Run == null; i++)
                {
                    if (Modal.Any) Answer();
                    else if (!Game.I.Busy && Game.I.Where == "tavern") yield return Tavern();
                    yield return null;
                }
                if (Game.Run == null) { Note("never got down"); break; }
                yield return Run();
            }
            Drive(false);
            _runs.Close();
            File.WriteAllText(Path.Combine(_out, "done.txt"), "ok");
            PlaytestHost.Quit();
        }

        IEnumerator Tavern()
        {
            yield return Settle();
            var l = Game.I.Level;
            if (!l) yield break;
            foreach (var t in l.things.ToArray())
            {
                if (t is Hatch || !t.Usable || t.gone) continue;
                string kind = t.GetType().Name;
                if (kind is "Book" or "StarBoard" or "WeaponRack" or "Dummy" or "SpitLift" or "HomeLift") continue;
                Tim.Relocate(t.pos + new Vector2(-1f, 0.1f));
                yield return Frames(3);
                for (int k = 0; k < 4; k++) { t.Use(Tim); yield return Settle(); if (kind != "Guest") break; }
            }
            var m = Game.Meta;
            if (_c.weapon == "random" && m.weapons.Count > 0)
            {
                var w = m.weapons[_rng.Next(m.weapons.Count)].Split('/');
                m.weapon = w[0]; m.aspect = w.Length > 1 ? w[1] : "";
            }
            else if (_c.weapon != "" && _c.weapon != "random") { var w = _c.weapon.Split('/'); m.weapon = w[0]; m.aspect = w.Length > 1 ? w[1] : ""; }
            var hatch = l.things.FirstOrDefault(t => t is Hatch);
            if (hatch == null) { Game.I.StartRun(); yield break; }
            Tim.Relocate(hatch.pos + new Vector2(-1f, 0.1f));
            yield return Frames(3);
            hatch.Use(Tim);
            for (int i = 0; i < 300 && Game.Run == null; i++) { if (Modal.Any) Answer(yes: true); yield return null; }
        }

        // ------------------------------------------------------------------ one run
        IEnumerator Run()
        {
            _travel = 0f; _runStart = GameTime.Now; _takenBy.Clear(); _bossLog.Clear(); _picks.Clear(); _biomes.Clear(); _stuck.Clear(); _notes.Clear(); _errors.Clear();
            _lastBlow = ""; _assists = _lethal = _kills = 0; _provIn = _provSpent = 0f;
            int runNo = Game.Meta.runs;
            yield return Settle();
            Force();
            string end = "";
            float limit = _c.runMinutes * 60f; string last = ""; int same = 0;
            while (Game.Run != null && end == "")
            {
                if (GameTime.Now - _runStart > limit) { end = "timeout"; break; }
                var r = Game.Run;
                string where = r.place == "kitchen" ? "kitchen" : r.biome;
                _where = where;
                same = where == last ? same + 1 : 0; last = where;
                if (same >= 3) { end = "stuck:" + where; break; }
                if (r.place == "kitchen") yield return Kitchen();
                else yield return Biome();
                for (int k = 0; k < 900 && Game.Run != null && Tim.state == Player.State.Dead; k++) yield return null;
                if (Game.Run == null) break;
                if (Game.Run.place == "kitchen" && where == "kitchen" || Game.Run.place != "kitchen" && Game.Run.biome == where && where != "kitchen")
                { if (!Game.I.Busy) { end = "stuck:" + where; break; } }
                yield return Settle();
            }
            Drive(false);
            for (int i = 0; i < 600 && Game.Run != null && end == ""; i++) yield return null;
            var m = Game.Meta;
            if (end == "") end = m.lastEnd;
            Write(runNo, end);
            if (Game.Run != null) { Game.I.EndRun("left"); }
            yield return Settle();
        }

        void Force()
        {
            foreach (var f in _c.force ?? new string[0])
            {
                if (f.StartsWith("gadget:")) Game.Run.utensils[Game.Run.utensils[0] == "" ? 0 : 1] = f.Substring(7);
                else if (f.StartsWith("weapon:")) { var w = f.Substring(7).Split('/'); Game.Run.weapon = w[0]; Game.Run.aspect = w.Length > 1 ? w[1] : ""; Tim.Equip(Content.Weapon(w[0]), Game.Run.aspect); }
                else if (Content.Dish(f) != null) { Cookbook.Take(Game.Run, new RunDish { id = f }, Content.I.dishes); _picks.Add(f + "(forced)"); }
            }
        }

        IEnumerator Kitchen()
        {
            yield return Settle();
            var l = Game.I.Level;
            foreach (var t in l.things.ToArray())
                if (t.Usable && !t.gone && t is not WayOut && t is not LiftStop && t.GetType().Name is not ("HomeLift" or "SpitLift"))
                { Tim.Relocate(t.pos + new Vector2(-1f, 0.1f)); yield return Frames(3); t.Use(Tim); yield return Settle(); }
            yield return Leave(l);
        }

        IEnumerator Leave(Level l)
        {
            var outs = l.things.Where(t => t is WayOut && t.Usable).ToList();
            if (outs.Count == 0) { Note("no way out in " + _where); yield break; }
            var w = outs[_rng.Next(outs.Count)];
            Travel(w.pos);
            Tim.Relocate(w.pos + new Vector2(-0.6f, 0.1f));
            yield return Frames(3);
            for (int i = 0; i < 5 && w.Usable && !Game.I.Busy; i++) { foreach (var e in Combat.Enemies.ToArray()) if (!e.dead && !e.asleep && e.InReach) yield return Fight(null, 20f); w.Use(Tim); yield return Frames(10); }
            yield return Settle();
            while (Game.I.Busy) yield return null;
        }

        Vector2 _at;
        void Travel(Vector2 to) { _travel += Vector2.Distance(_at, to) / 4.7f; _at = to; }      // the run: 2.6 Tim heights a second

        IEnumerator Biome()
        {
            yield return Settle();
            var l = Level.I; var r = Game.Run; string biome = r.biome;
            float t0 = GameTime.Now, travel0 = _travel;
            _at = Tim.body.pos;
            var order = new List<Level.Room>();
            var byNode = l.rooms.ToDictionary(x => x.node);
            foreach (var main in l.rooms.Where(x => x.node.main).OrderBy(x => x.node.depth))
            {
                order.Add(main);
                void Branch(RoomNode p) { foreach (var k in l.rooms.Where(x => !x.node.main && x.node.parent == p)) { if (!k.node.hidden || _c.crawler || _rng.NextDouble() < 0.35) order.Add(k); Branch(k.node); } }
                Branch(main.node);
            }
            bool boss = l.Biome.boss != "";
            int reloadAt = _c.crawler && !boss ? order.Count / 2 : -1;
            for (int i = 0; i < order.Count; i++)
            {
                if (Game.Run == null || Game.I.Level != l) yield break;
                var room = order[i];
                if (Tim.state == Player.State.Dead) { while (Game.Run != null) yield return null; yield break; }
                if (!room.cleared || room.alive.Count > 0)
                {
                    var at = l.Entry(room.node);
                    Travel(at);
                    Tim.Relocate(at);
                    yield return Frames(2);
                    yield return Room(room, boss);
                    if (Game.Run == null) yield break;
                }
                yield return Loot(room);
                if (i == reloadAt) yield return Reload();
                if (Game.Run == null || Game.I.Level != l && i != reloadAt) yield break;
                if (Game.I.Level != l) { l = Level.I; order = order.Select(o => l.rooms.FirstOrDefault(x => x.node.id == o.node.id)).ToList(); }
            }
            _biomes.Add($"{{\"biome\":{Q(biome)},\"seconds\":{N(GameTime.Now - t0)},\"travel\":{N(_travel - travel0)},\"rooms\":{order.Count}}}");
            if (Game.Run != null && Level.I == l) yield return Leave(l);
        }

        IEnumerator Room(Level.Room room, bool boss)
        {
            float start = GameTime.Now;
            Boss b = null; int phase = 0; float phaseAt = start; var phases = new List<string>();
            float limit = boss ? 600f : room.node.type == RoomType.Arena ? 240f : 90f;
            while (Game.Run != null && GameTime.Now - start < limit)
            {
                var foes = room.alive.Where(e => e && !e.dead).ToList();
                if (foes.Count == 0 && room.ambush) { var hid = room.spawns.First(x => x.wave == 1); Travel(hid.pos); Tim.Relocate(hid.pos + new Vector2(hid.pos.x > room.inner.center.x ? -2f : 2f, 0.1f)); yield return Frames(50); continue; }      // walks on into the ambush
                if (foes.Count == 0 && (room.cleared || room.node.type != RoomType.Arena || GameTime.Now - start > 3f) && !Combat.Enemies.Any(e => !e.dead && !e.asleep && e.InReach)) break;
                if (!b) b = Combat.Enemies.OfType<Boss>().FirstOrDefault();
                // the King does not pop: he sits with his mouth open and waits for the plate
                if (b is King king && king.Waiting)
                {
                    var plate = Level.I.things.FirstOrDefault(t => t is KingsPlate && t.Usable && !t.gone);
                    if (plate != null) { Drive(false); Tim.Relocate(plate.pos + new Vector2(-1f, 0.1f)); yield return Frames(20); plate.Use(Tim); yield return Settle(); for (int i = 0; i < 900 && Game.Run != null; i++) { if (Modal.Any) Answer(yes: true); yield return null; } }
                    break;
                }
                // the crawler checks the way, not the fight: a boss still up after four minutes is helped down
                if (_c.crawler && b && !b.dead && GameTime.Now - start > 240f) { b.Scald(b.MaxHp * 0.02f); _assists++; }
                if (b && b.Phase != phase) { if (phase > 0) phases.Add(N(GameTime.Now - phaseAt)); phase = b.Phase; phaseAt = GameTime.Now; }
                var target = foes.OrderBy(e => Vector2.Distance(e.body.pos, Tim.body.pos)).FirstOrDefault() ?? Combat.Enemies.FirstOrDefault(e => !e.dead && e.InReach);
                yield return Fight(target, 8f);
                if (Tim.state == Player.State.Dead || Game.Run == null) break;
            }
            if (GameTime.Now - start >= limit && Tim.state != Player.State.Dead) _stuck.Add($"{_where}:{room.node.template.name} [{string.Join(" ", room.alive.Where(e => e && !e.dead).Select(e => e.data.id + (e.asleep ? "(asleep)" : "") + "@" + N(e.body.pos.x - Tim.body.pos.x) + "," + N(e.body.pos.y - Tim.body.pos.y)))}]");
            if (boss && b != null)
            {
                phases.Add(N(GameTime.Now - phaseAt));
                _bossLog.Add($"{{\"boss\":{Q(b.data.id)},\"seconds\":{N(GameTime.Now - start)},\"won\":{(b.dead ? "true" : "false")},\"phases\":[{string.Join(",", phases)}]}}");
            }
        }

        /// <summary>Fights until the target falls or the time is out; carries Tim to a target it cannot reach.</summary>
        IEnumerator Fight(Enemy target, float seconds)
        {
            Drive(true);
            if (target) _pilot.target = target;
            float end = GameTime.Now + seconds, best = 999f, since = GameTime.Now;
            float hp0 = target ? target.hp : 0f;
            while (GameTime.Now < end && Game.Run != null)
            {
                if (Modal.Any) { Answer(); yield return null; continue; }
                if (Tim.state == Player.State.Dead) yield break;
                if (target && (target.dead || !Combat.Enemies.Contains(target))) break;
                if (!target && !Combat.Enemies.Any(e => !e.dead && e.InReach)) break;
                if (target)
                {
                    float d = Vector2.Distance(target.body.pos, Tim.body.pos);
                    if (d < best - 0.3f || target.hp < hp0 - 0.1f) { best = d; hp0 = target.hp; since = GameTime.Now; }
                    else if (GameTime.Now - since > 5f)
                    {
                        // out of reach for the hands (a high shelf, a ledge it will not jump to): carried next to it
                        Tim.Relocate(target.body.pos + new Vector2(target.body.pos.x > Tim.body.pos.x ? -1.2f : 1.2f, 0.1f));
                        _assists++; since = GameTime.Now; best = 999f;
                    }
                }
                yield return null;
            }
            Drive(false);
        }

        IEnumerator Loot(Level.Room room)
        {
            var l = Level.I;
            foreach (var t in l.things.Where(t => t.room == room && t.Usable && !t.gone).ToArray())
            {
                if (t is WayOut || t is LiftStop || t is ShortCut || t is FridgeDoor || t is CanDoor) continue;
                if (Combat.Threat) yield return Fight(null, 15f);
                Travel(t.pos);
                Tim.Relocate(t.pos + new Vector2(-0.8f, 0.1f));
                yield return Frames(3);
                t.Use(Tim);
                yield return Settle();
            }
            yield return Frames(40);      // the portions fly to Tim
        }

        IEnumerator Reload()
        {
            var r = Game.Run; int done = r.done.Count; string biome = r.biome;
            Level.I.SaveRun();
            Game.I.Continue();
            yield return Frames(5);
            yield return Settle();
            while (Game.I.Busy) yield return null;
            if (Game.Run == null || Game.Run.biome != biome || Game.Run.done.Count < done) _notes.Add($"reload broke {biome}: done {done} -> {Game.Run?.done.Count}");
            else
            {
                int back = Level.I.rooms.Count(x => x.cleared && x.alive.Any(e => e && !e.dead));
                if (back > 0) _notes.Add($"reload {biome}: cleared rooms with beasts again: {string.Join(" ", Level.I.rooms.Where(x => x.cleared && x.alive.Any(e => e && !e.dead)).Select(x => x.node.template.name + ":" + string.Join("/", x.alive.Where(e => e && !e.dead).Select(e => e.data.id + "#" + e.spawnId))))}");
            }
        }

        // ------------------------------------------------------------------ menus: the bot's choices
        void Answer(bool yes = false)
        {
            var top = Modal.Top;
            switch (top)
            {
                case CampfireScreen c: if (_c.firsts && _cardsAt < 0f) _cardsAt = GameTime.RealNow; if (_c.firsts && GameTime.RealNow - _cardsAt < 2.5f) break; Campfire(c); break;      // the reviewer sees the cards a moment
                case AskScreen a:
                {
                    int pick = yes || a.answers.Count < 2 ? Mathf.Min(1, a.answers.Count - 1) : _rng.Next(2) == 0 ? a.safe : 1 - a.safe;
                    if (yes && a.answers.Count > 0 && a.safe == 1) pick = 0;
                    var act = a.answers.Count > 0 ? a.answers[Mathf.Clamp(pick, 0, a.answers.Count - 1)].act : null;
                    a.Close(false); act?.Invoke(); break;
                }
                case ListScreen ls: Shop(ls); break;
                case TalkScreen t: { var d = t.done; t.Close(false); d?.Invoke(); break; }
                case PrologueScreen p: { var d = p.done; p.Close(false); d?.Invoke(); break; }
                default: top.Close(false); break;
            }
        }

        float _cardsAt = -1f;
        void Shop(ListScreen s)
        {
            float before = Game.Run != null ? Game.Run.coins : Game.Meta.provision;
            for (int pass = 0; pass < 6; pass++)
            {
                bool bought = false;
                foreach (var row in s.rows.ToArray())
                {
                    if (row.press == null || row.dim != null && row.dim() || row.price == null || row.price().Count == 0 || row.price().Any(p => !p.ok)) continue;
                    float c0 = Game.Run != null ? Game.Run.coins : Game.Meta.provision;
                    row.press();
                    if (!Modal.Any || Modal.Top != s) return;
                    float c1 = Game.Run != null ? Game.Run.coins : Game.Meta.provision;
                    if (c1 < c0) { bought = true; if (Game.Run == null) _provSpent += c0 - c1; }
                }
                if (!bought) break;
            }
            if (Modal.Top == s) { s.Close(false); s.onBack?.Invoke(); }
        }

        void Campfire(CampfireScreen s)
        {
            var r = Game.Run; var offer = s.offer ?? new List<RunDish>();
            int price = s.free || s.gift ? 0 : Cookbook.DishPrice;
            RunDish pick = null;
            if (offer.Count > 0 && r.provision >= price)
            {
                var forced = offer.FirstOrDefault(o => (_c.force ?? new string[0]).Contains(o.id));
                pick = _c.picks switch
                {
                    "greedy" => offer.OrderByDescending(Value).First(),
                    "forced" => forced ?? offer[_rng.Next(offer.Count)],
                    _ => offer[_rng.Next(offer.Count)],
                };
            }
            if (pick != null)
            {
                r.provision -= price; _provSpent += price; _prov = r.provision;
                _picks.Add(pick.id + ":" + pick.rarity);
                s.Close(false); s.take?.Invoke(pick);
            }
            else if (!s.gift && !s.full) { s.Close(false); s.rest?.Invoke(); }
            else { s.Close(false); s.left?.Invoke(); }
        }

        /// <summary>Greedy: rarer first, a fusion or a signature over a plain dish, an empty slot over a replaced one.</summary>
        float Value(RunDish d)
        {
            var data = Content.Dish(d.id); if (!data) return 0f;
            float v = d.rarity * 3f + (data.signature ? 6f : data.fusion ? 4f : 0f);
            if (Cookbook.InSlot(Game.Run, data.slot, Content.I.dishes) != null) v -= 2f;
            return v + (float)_rng.NextDouble();
        }

        // ------------------------------------------------------------------ the record of a run
        void Note(string s) => _notes.Add(s);

        void Write(int runNo, string end)
        {
            var m = Game.Meta; var r = Game.Run;
            float played = GameTime.Now - _runStart;
            var sb = new StringBuilder("{");
            sb.Append($"\"run\":{runNo},\"seed\":{PlaytestHost.Cfg.seed},\"profile\":{Q(_c.profile)},\"picks\":{Q(_c.picks)},\"crawler\":{(_c.crawler ? "true" : "false")},");
            sb.Append($"\"end\":{Q(end)},\"win\":{(end == "win" ? "true" : "false")},\"where\":{Q(_where)},\"killed_by\":{Q(end.StartsWith("death") ? _lastBlow : "")},\"lethal_blows\":{_lethal},");
            sb.Append($"\"minutes\":{N((played + _travel) / 60f)},\"fight_minutes\":{N(played / 60f)},\"weapon\":{Q(m.weapon)},\"aspect\":{Q(m.aspect)},");
            sb.Append($"\"biomes\":[{string.Join(",", _biomes)}],\"bosses\":[{string.Join(",", _bossLog)}],");
            sb.Append($"\"dishes\":[{string.Join(",", _picks.Select(Q))}],");
            sb.Append($"\"taken_by\":{{{string.Join(",", _takenBy.OrderByDescending(kv => kv.Value).Select(kv => Q(kv.Key) + ":" + N(kv.Value)))}}},");
            sb.Append($"\"provision_in\":{N(_provIn)},\"provision_spent\":{N(_provSpent)},\"home\":{m.lastHome},\"stored\":{m.provision},");
            sb.Append($"\"meta\":{{\"runs\":{m.runs},\"wins\":{m.wins},\"recipes\":{m.recipes.Count},\"utensils\":{m.utensils.Count},\"weapons\":{m.weapons.Count},\"upgrades\":{m.upgrades.Sum(u => u.n)},\"guests\":{m.guests.Count},\"keys\":{m.keys.Count}}},");
            sb.Append($"\"assists\":{_assists},\"stuck\":[{string.Join(",", _stuck.Select(Q))}],\"errors\":[{string.Join(",", _errors.Select(Q))}],\"notes\":[{string.Join(",", _notes.Select(Q))}]");
            sb.Append("}");
            _runs.WriteLine(sb.ToString());
        }
    }
}
