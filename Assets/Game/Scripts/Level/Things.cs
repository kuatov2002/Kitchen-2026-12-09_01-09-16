using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Furniture of a biome: something to use (B), to break, or to walk into. Its id is stable for a seed, so what was
    /// used stays used after a reload. A thing that can be used and is in reach gets a cream outline: no button prompts.</summary>
    public abstract class Thing
    {
        protected readonly Level level;
        public readonly Level.Room room;
        public readonly int id;
        public Vector2 pos;                 // middle of the bottom edge
        public float reach = 1.3f;
        public string teach = "";           // the first one of a save opens for whoever stops beside it
        public bool gone;
        protected GameObject go; protected SpriteRenderer sr; protected SpriteFx fx;
        protected float t;
        protected bool focus;

        protected Player Tim => Combat.Player;
        protected RunSave Run => level ? level.Run : Game.Run;
        protected bool Done { get => level ? Run.done.Contains(id) : _done; set { if (!value) return; _done = true; if (level) level.MarkUsed(id); } }
        bool _done;

        protected Thing(Level level, Level.Room room, int id, Vector2 pos) { this.level = level; this.room = room; this.id = id; this.pos = pos; }

        protected void Look(string sprite, int order = 4, float scale = 1f)
        {
            if (!go)
            {
                go = new GameObject(GetType().Name);
                var parent = Place.I ? Place.I.transform : null;
                go.transform.SetParent(parent, false);
                var c = new GameObject("sprite"); c.transform.SetParent(go.transform, false);
                sr = c.AddComponent<SpriteRenderer>(); sr.sharedMaterial = CombatWorld.I.spriteMaterial;
                fx = new SpriteFx(sr) { outlineWidth = 9f };
            }
            sr.sprite = Content.Rim(sprite); sr.sortingOrder = order; if (sr.sprite) fx.outlineWidth = 0.06f * sr.sprite.pixelsPerUnit;
            fx.baseScale = scale;
            go.transform.position = pos;
        }

        public virtual bool Usable => false;
        public virtual void Use(Player p) { }
        public virtual bool Struck(Rect hb, AttackData a, int dir) => false;

        public virtual void SetFocus(bool on)
        {
            focus = on;
            if (fx == null) return;
            fx.outline = on ? 1f : 0f;
            if (on) { fx.Squash(1.08f, 0.94f); fx.Cream(); Sfx.I?.Play("ui_move", 0.35f, 1.3f, 0f); }
        }

        public virtual void Tick(float dt) { t += dt; if (fx != null) { if (go.activeSelf) go.transform.position = pos; fx.Tick(); } }

        public void Remove() { gone = true; if (go) Object.Destroy(go); }

        SpriteRenderer _bubble, _inBubble; float _seen;
        /// <summary>What can be had here, without a word: a bubble with a picture over whoever or whatever offers it, while Tim is near.</summary>
        protected void Beckon(bool on, Sprite pic, float height, float dt)
        {
            if (!_bubble)
            {
                if (!on) return;
                _bubble = LevelDecor.Put(level.transform, "fire_bubble", pos, 30); if (!_bubble) return;
                _inBubble = new GameObject("offer").AddComponent<SpriteRenderer>(); _inBubble.transform.SetParent(_bubble.transform, false); _inBubble.transform.localPosition = new Vector3(0f, 0.98f, 0f); _inBubble.sharedMaterial = _bubble.sharedMaterial; _inBubble.sortingOrder = 31;
            }
            _seen = Mathf.MoveTowards(_seen, on && pic && !Modal.Any ? 1f : 0f, dt * 5f); _bubble.color = _inBubble.color = new Color(1f, 1f, 1f, _seen); if (_seen <= 0f) return;
            if (pic && _inBubble.sprite != pic) { _inBubble.sprite = pic; _inBubble.transform.localScale = Vector3.one * (0.95f / Mathf.Max(0.1f, pic.bounds.size.y)); _inBubble.transform.localPosition = new Vector3(0f, 0.98f + (pic.pivot.y / pic.rect.height - 0.5f) * 0.95f, 0f); }
            _bubble.transform.position = pos + new Vector2(0f, height + 0.06f * Mathf.Sin(t * 2.5f));
        }

        public static Thing Make(char c, Level l, Level.Room r, int id, Vector2 at, System.Random rng)
        {
            bool used = l.Run.done.Contains(id);
            switch (c)
            {
                case 'H' or 'O' or 'R' or 'B' or 'L' or 'W' or 'M' or 'G' or (>= '0' and <= '9'): return Tavern.Make(c, l, r, id, at);
                case 'p': return used ? null : new Morsel(l, r, id, at, 1);
                case 'P': return used ? null : new Morsel(l, r, id, at, 5);
                case 'j': return used ? null : new Jar(l, r, id, at);
                case 'C': return new Campfire(l, r, id, at);
                case 'T': return new Chest(l, r, id, at, r.node.type == RoomType.Timed ? Chest.Kind.Timed : r.node.type == RoomType.Secret ? Chest.Kind.Secret : Chest.Kind.Plain);
                case 'K': return new Chest(l, r, id, at, Chest.Kind.Cursed);
                case 'U': return used ? null : new GadgetStand(l, r, id, at, rng);
                case 'N': return new Merchant(l, r, id, at);
                case 'V': return new VipNote(l, r, id, at);
                case 'X': return new WayOut(l, r, id, at, 0);
                case 'Y': return l.Biome.next.Length > 1 ? new WayOut(l, r, id, at, 1) : null;
                case 'h': return l.Biome.Skin == "king" ? new Boiler(l, r, id, at) : new Oven(l, r, id, at);
                case '(': return new Bud(l, r, id, at);
                case '\'': return new Dew(l, r, id, at + new Vector2(0f, 1f));
                case '|': return new Tray(l, r, id, at);
                case '&': return new Tile(l, r, id, at);
                case 'Z': return Game.Meta.keys.Contains("plunger") ? new WayOut(l, r, id, at, 0, "pantry") : null;
                case 'F': return Game.Meta.keys.Contains("fridge") && l.Run.nextBiome is "pantry" or "garden" ? new FridgeDoor(l, r, id, at) : null;
                case 'v': return used ? null : new Icicle(l, r, id, at + new Vector2(0f, 1f));
                case 'c': return new MineCart(l, r, id, at);
                case 'a': return new AlarmBell(l, r, id, at);
                case 'b': return used ? null : new FlourSack(l, r, id, at, l.Biome.breakable);
                case 'J': Patch.Put(Patch.Kind.Jam, at, 3f, 1e6f); return null;      // jam spilled long ago: it holds everyone for good
                default: return null;
            }
        }
    }

    /// <summary>A loose portion or a bundle: jumps to whoever comes near.</summary>
    public class Morsel : Thing
    {
        readonly int _n;
        public Morsel(Level l, Level.Room r, int id, Vector2 at, int n) : base(l, r, id, at) { _n = n; Look(n > 1 ? "bundle" : "provision", 6, n > 1 ? 1f : 0.75f); fx.offset = new Vector2(0f, n > 1 ? 0f : 0.25f); }
        public override void Tick(float dt)
        {
            base.Tick(dt);
            fx.hold = new Vector2(1f + 0.05f * Mathf.Sin(t * 4f), 1f - 0.05f * Mathf.Sin(t * 4f));
            if (Vector2.Distance(Tim.Center, pos + new Vector2(0f, 0.4f)) > 1.35f) return;
            Done = true; Remove();
            for (int i = 0; i < _n; i++) Provision.Spawn(pos + new Vector2(0f, 0.4f));
            if (_n > 1) { Sfx.I?.Play("pop", 0.6f); Fx.I?.Spawn("vfx_pop-cloud", pos + new Vector2(0f, 0.4f), 0, 0.6f, 1, Fx.CloudOrder); }
        }
    }

    /// <summary>A jar of jam: one blow (Tim's or a beast's) and the floor is sticky for everyone.</summary>
    public class Jar : Thing
    {
        public Jar(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { Look("jam_jar" + (id % 3), 7); }
        Rect Box => new(pos.x - 0.4f, pos.y, 0.8f, 0.95f); float _clink;
        public override bool Struck(Rect hb, AttackData a, int dir) { if (!hb.Overlaps(Box)) return false; Break(); return true; }
        public override void Tick(float dt)
        {
            base.Tick(dt);
            if (dt <= 0f) return;
            foreach (var e in Combat.Enemies) if (!e.asleep && e.stateName == "attack" && Box.Overlaps(e.Hurtbox)) { Break(); return; }
            _clink -= dt; if (!Box.Overlaps(Tim.Hurtbox)) return;
            if (Tim.state == Player.State.Roll) { Break(); return; }
            if (_clink <= 0f && Mathf.Abs(Tim.body.vel.x) > 1f) { _clink = 0.6f; fx.Squash(0.86f, 1.12f); Sfx.I?.Play("glaze_hit", 0.35f, 1.4f, x: pos.x); }      // it wobbles and clinks: glass, not a gift
        }
        void Break()
        {
            if (gone) return;
            Done = true; Remove();
            var under = Arena.I.SurfaceBelow(pos.x, pos.y + 0.1f);
            Patch.Put(Patch.Kind.Jam, under != null ? new Vector2(pos.x, under.Top) : pos, 2.6f, 14f);
            Fx.I?.Spawn("vfx_jam-splash", pos + new Vector2(0f, 0.4f), 0, 1f, 1, 24);
            Sfx.I?.Play("jar_break", 0.8f, x: pos.x); Fx.I?.Shake(0.1f, Vector2.down);
            if (id % 4 == 0) Provision.Spawn(pos + new Vector2(0f, 0.5f)); else if (id % 4 == 1) Coins.Drop(pos + new Vector2(0f, 0.5f), 2);
        }
    }

    /// <summary>The wall of a hidden room: crumbles after three blows, or one plop.</summary>
    public class CrackedWall : Thing
    {
        Solid _solid; readonly Rect _hole; int _hp = 3, _swing = -1; float _draught;
        public CrackedWall(Level l, Level.Room r, int id, Rect hole) : base(l, r, id, new Vector2(hole.center.x, hole.yMin))
        {
            _hole = hole;
            if (Done) { gone = true; return; }
            _solid = Arena.I.Add(hole, false, false, "cracked");
            string look = hole.width > hole.height ? "cracked_floor" : "cracked_wall", own = l.Biome.Skin + "_" + look;
            Look(Content.Spr(own) ? own : look, 2);
            var b = sr.sprite ? sr.sprite.bounds.size : Vector3.one;
            sr.transform.parent.localScale = new Vector3(hole.width / b.x, hole.height / b.y, 1f);
        }
        public override bool Struck(Rect hb, AttackData a, int dir)
        {
            var box = new Rect(_hole.x - 0.35f, _hole.y - 0.35f, _hole.width + 0.7f, _hole.height + 0.7f);
            if (!hb.Overlaps(box)) return false;
            if (a != Tim.plop && Tim.state == Player.State.Attack) { if (_swing == Tim.LastAttackStartFrame) return true; _swing = Tim.LastAttackStartFrame; }   // a swing lasts several frames, the wall feels it once
            _hp -= Mathf.Max(1, a.power + (a.power >= 1 ? 1 : 0));
            fx.Squash(0.94f, 1.05f);
            Fx.I?.Spawn("vfx_dirt", new Vector2(dir > 0 ? _hole.xMin : _hole.xMax, _hole.center.y), 0, 0.9f, dir, 24);
            Sfx.I?.Play("wall_crack", 0.8f, 1f + 0.1f * _hp, x: pos.x); Fx.I?.Shake(0.15f, new Vector2(dir, 0f)); TimeManager.I?.HitStop(3);
            if (_hp > 0) return true;
            Done = true;
            Arena.I.Remove(_solid);
            for (int i = 0; i < 4; i++) Fx.I?.Spawn("vfx_dirt", _hole.center + Random.insideUnitCircle, 0, 1.2f, i % 2 == 0 ? 1 : -1, 24);
            Fx.I?.Spawn("vfx_pop-cloud", _hole.center, 0, 1.4f, 1, Fx.CloudOrder);
            Sfx.I?.Play("wall_fall", 1f, x: pos.x); Fx.I?.Shake(0.5f, Vector2.down);
            Telemetry.Log("secret", "found");
            Remove();
            return true;
        }
        public override void Tick(float dt)
        {
            base.Tick(dt);
            // a draught blows dust out of the cracks: something is behind
            if ((_draught -= dt) > 0f || level.Current != room) return;
            _draught = Random.Range(1.6f, 3f);
            float side = room.rect.center.x < _hole.center.x ? -1f : 1f;
            Fx.I?.Spawn("vfx_dust", new Vector2(_hole.center.x + side * (_hole.width * 0.5f + 0.1f), _hole.yMin + Random.Range(0.4f, 1.6f)), 0, 0.5f, (int)side, 18);
        }
    }

    /// <summary>"While it is hot": the door stands open while the pie on it still steams.</summary>
    public class TimedGate : Thing
    {
        int Plate => -1000 - id;      // the pie is eaten once, the gate shuts on its own
        readonly Rect _hole; Solid _solid; GameObject _gate; float _steam; readonly float _limit; bool _eaten;
        public TimedGate(Level l, Level.Room r, int id, Rect hole) : base(l, r, id, new Vector2(hole.center.x, hole.yMin))
        {
            _hole = hole; _limit = l.Biome.timedDoor;
            pos = new Vector2(hole.center.x + (room.rect.center.x > hole.center.x ? -1.6f : 1.6f), hole.yMax - 0.2f);
            Look("pie_hot", 3); _eaten = Run.done.Contains(Plate); if (_eaten) sr.sprite = Content.Spr("pie_plate") ?? sr.sprite;
            if (Done) Shut(true);
        }
        void Shut(bool quiet)
        {
            _solid = Arena.I.Add(_hole, false, false, "gate");
            _gate = LevelDecor.Gate(level.transform, _hole, Side.Left, level.Biome);
            if (!_eaten) sr.sprite = Content.Spr("pie_cold");
            Done = true;
            if (!quiet && (Tim.Center - _hole.center).sqrMagnitude < 400f) Sfx.I?.Play("gate_close", 0.8f, 1.1f, x: pos.x);
        }
        public override void Tick(float dt)
        {
            base.Tick(dt);
            if (_solid != null) return;
            if (!_eaten && Tim.state != Player.State.Dead && (Tim.Center - pos - new Vector2(0f, 0.3f)).sqrMagnitude < 1.4f)
            {
                _eaten = true; level.MarkUsed(Plate); sr.sprite = Content.Spr("pie_plate") ?? sr.sprite; if (!Content.Spr("pie_plate")) sr.enabled = false;
                Tim.hp = Mathf.Min(Tim.MaxHp, Tim.hp + 12f); Tim.Bite(); Sfx.I?.Play("snack_done", 0.8f, 1.2f); Floaters.Show(Content.Spr("pie_hot"), Tim.Center + new Vector2(0f, 1.1f));
            }
            float left = 1f - level.Time / _limit;
            // it never shuts in Tim's face or behind his back
            if (left <= 0f && level.Current != room && Vector2.Distance(Tim.Center, _hole.center) > 3f) { Shut(false); return; }
            if ((_steam -= dt) > 0f) return;
            _steam = Mathf.Lerp(1.4f, 0.35f, left);
            Fx.I?.Spawn("vfx_steam", pos + new Vector2(Random.Range(-0.2f, 0.2f), 0.7f), 0, Mathf.Lerp(0.4f, 1f, left), 1, 8);
        }
    }

    public class Spikes : Thing
    {
        public readonly Rect area;
        float _cool;
        public Spikes(Level l, Level.Room r, int id, Vector2 at, int width) : base(l, r, id, new Vector2(at.x - 0.5f + width * 0.5f, at.y))
        {
            area = new Rect(at.x - 0.5f, at.y, width, 0.55f);
            for (int i = 0; i < width; i++) LevelDecor.Put(l.transform, "spikes", new Vector2(at.x + i, at.y), 3);
        }
        public override void Tick(float dt)
        {
            _cool -= dt;
            if (_cool > 0f || Tim.state == Player.State.Dead) return;
            var box = new Rect(area.x + 0.15f, area.y, area.width - 0.3f, area.height);
            if (!box.Overlaps(Tim.Hurtbox)) return;
            _cool = 0.5f;
            Tim.Pricked(8f * Stars.Trap);
            if (Tim.state != Player.State.Dead) level.BackToSafety();
        }
    }

    public class Campfire : Thing
    {
        float _spark, _warm, _turnT; int _dish; Sprite _food;
        void Tempt(float dt)
        {
            if ((_turnT -= dt) <= 0f) { _turnT = 1.1f; var all = Content.I.dishes.FindAll(d => Game.Meta.recipes.Contains(d.id)); if (all.Count > 0) _food = all[_dish++ % all.Count].icon; }
            Beckon(!Done && _warm > 0f, _food, 3.5f, dt);
        }
        public Campfire(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { teach = "campfire"; reach = 1.6f; Look("campfire_logs", 4); if (Content.Spr("camp_pot")) LevelDecor.Put(l.transform, "camp_pot", at, 3); Burn(); }
        Effect _flame;
        void Burn()
        {
            if (_flame != null && _flame.active) return;
            _flame = Fx.I?.Spawn("vfx_flame", pos + new Vector2(0f, 0.55f), 0, 1.5f, 1, 5);
            if (_flame != null) _flame.life = 1e6f;
        }
        public bool Used => Done;
        public override bool Usable => !Done;
        public override void Use(Player p) => Game.I.OpenCampfire(this);
        public void Finish() { Done = true; SetFocus(false); if (_flame != null && _flame.active) { _flame.go.transform.localScale = Vector3.one * 0.6f; } }
        public override void Tick(float dt)
        {
            base.Tick(dt);
            Burn(); Tempt(dt);
            if (_flame != null) { float near = Done ? 0f : Mathf.Clamp01(1f - Mathf.Abs(Tim.body.pos.x - pos.x) / 5f); _warm = Mathf.Lerp(_warm, near, 1f - Mathf.Exp(-5f * dt)); _flame.fx.baseScale = Done ? 0.75f : 1.5f + 0.7f * _warm; }
            if ((_spark -= dt) > 0f) return;
            _spark = 0.5f;
            Fx.I?.Spawn("vfx_steam", pos + new Vector2(Random.Range(-0.3f, 0.3f), 1.3f), 0, 0.5f, 1, 3);
        }
    }

    public class Chest : Thing
    {
        public enum Kind { Plain, Secret, Arena, Timed, Cursed }
        readonly Kind _kind;
        public bool fresh;                  // appears before the player's eyes
        public Chest(Level l, Level.Room r, int id, Vector2 at, Kind kind) : base(l, r, id, at)
        {
            _kind = kind; teach = kind == Kind.Cursed ? "" : "chest";
            Look(Name, 6);
            fx.Squash(1.4f, 0.5f);
        }
        string Name => (_kind == Kind.Cursed ? "chest_spoiled" : _kind is Kind.Arena or Kind.Timed ? "chest_gold" : "chest") + (Done ? "_open" : "");
        public override bool Usable => !Done;
        public override bool Struck(Rect hb, AttackData a, int dir)
        {
            if (Done || _kind == Kind.Cursed || !hb.Overlaps(new Rect(pos.x - 0.6f, pos.y, 1.2f, 1f))) return false;
            Use(Tim); return true;
        }
        public override void Use(Player p)
        {
            if (Done) return;
            if (_kind == Kind.Cursed) { Game.I.AskCursed(this); return; }
            Open();
        }
        public void Open()
        {
            Done = true; SetFocus(false);
            sr.sprite = Content.Rim(Name);
            fx.Squash(0.7f, 1.5f);
            Sfx.I?.Play("chest_open", 0.9f); Fx.I?.Shake(0.12f, Vector2.up);
            Fx.I?.Spawn("vfx_pop-cloud", pos + new Vector2(0f, 0.8f), 0, 0.8f, 1, Fx.CloudOrder);
            Loot.Chest(level, _kind, pos + new Vector2(0f, 0.9f));
            Telemetry.Log("chest", _kind.ToString());
            level.SaveRun();
        }
        public override void Tick(float dt)
        {
            base.Tick(dt);
            if (_kind == Kind.Cursed && !Done && (int)(t * 2f) != (int)((t - dt) * 2f)) Fx.I?.Spawn("vfx_bubbles", pos + new Vector2(0f, 0.8f), 0, 0.5f, 1, 7);
            if (!Done && !focus) fx.hold = new Vector2(1f + 0.02f * Mathf.Sin(t * 3f), 1f - 0.02f * Mathf.Sin(t * 3f));
        }
    }

    /// <summary>A gadget on a crate. An empty slot takes it on touch; with both slots full it asks.</summary>
    public class GadgetStand : Thing
    {
        public string gadget; bool _left;
        public GadgetStand(Level l, Level.Room r, int id, Vector2 at, System.Random rng) : base(l, r, id, at)
        {
            gadget = Loot.Gadget(rng);
            reach = 1.1f;
            if (gadget == "") { gone = true; return; }
            LevelDecor.Put(l.transform, "crate", at, 3);
            pos = at + new Vector2(0f, 0.95f);
            Look("gadget_" + gadget, 8);
        }
        public GadgetStand(Level l, Level.Room r, Drop d) : base(l, r, d.id, new Vector2(d.x, d.y)) { gadget = d.what; Look("gadget_" + gadget, 8); _left = true; }

        /// <summary>Puts a gadget down here and remembers it: it lies there after a reload too.</summary>
        public static void PutDown(Level l, Vector2 at, string gadget)
        {
            var under = Arena.I.SurfaceBelow(at.x, at.y + 0.3f);
            if (under != null) at.y = under.Top;
            var d = new Drop { room = l.Current.node.id, id = 95000 + l.Run.drops.Count + l.Run.done.Count, what = gadget, x = at.x, y = at.y };
            while (l.Run.done.Contains(d.id) || l.Run.drops.Exists(o => o.id == d.id)) d.id++;
            l.Run.drops.Add(d);
            l.things.Add(new GadgetStand(l, l.Current, d));
        }
        int Pocket => Run.utensils[0] == "" ? 0 : Run.utensils[1] == "" ? 1 : -1;
        public override bool Usable => !Done;
        public override void Use(Player p) { if (Pocket >= 0) Take(Pocket); else Game.I.AskGadget(this); }
        public override void Tick(float dt)
        {
            base.Tick(dt);
            fx.offset = new Vector2(0f, 0.12f + 0.08f * Mathf.Sin(t * 3f));
            int slot = Run.utensils[0] == "" ? 0 : Run.utensils[1] == "" ? 1 : -1;
            if (_left && (slot >= 0 || Mathf.Abs(Tim.body.pos.x - pos.x) > 2f)) _left = false;      // only what he has just swapped out lies there until he walks off
            if (Done || _left || Tour.Active) return;      // a fly-through takes nothing
            if (slot < 0 || Mathf.Abs(Tim.body.pos.x - pos.x) > 0.9f || Mathf.Abs(Tim.body.pos.y - pos.y) > 1.6f) return;
            Take(slot);
        }
        public void Take(int slot)
        {
            string old = Run.utensils[slot];
            Run.utensils[slot] = gadget; Utensils.Ready[slot] = -1f;
            Sfx.I?.Play("gadget_get", 0.9f); Tim.fx.Squash(1.15f, 0.9f);
            Floaters.Show(Content.Spr("gadget_" + gadget), Tim.Center + new Vector2(0f, 1.4f), size: 1.4f);
            Telemetry.Log("gadget", gadget, old);
            Done = true; SetFocus(false); Remove(); Run.drops.RemoveAll(d => d.id == id);
            if (old != "") PutDown(level, pos, old);
            level.SaveRun();
            if (!Combat.Threat) Game.I.TellGadget(gadget);
        }
    }

    /// <summary>One of the courier's lifts: stands by the way in, the campfires and the way out once the frog lives in the tavern.</summary>
    public class LiftStop : Thing
    {
        public LiftStop(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { teach = "stop"; Look("lift_stop", 3); }
        public override void Tick(float dt) { base.Tick(dt); Beckon(Mathf.Abs(Tim.body.pos.x - pos.x) < 3f && Mathf.Abs(Tim.body.pos.y - pos.y) < 2f, Content.Spr("icon_exit"), 2.5f, dt); }
        public override bool Usable => true;
        public override void Use(Player p) => Game.I.OpenStops(this);
        public void fxPop() { fx.Squash(1.2f, 0.85f); Fx.I?.Spawn("vfx_pop-cloud", pos + new Vector2(0f, 1f), 0f, 1f, 1, Fx.CloudOrder); }
    }

    /// <summary>A dumbwaiter at the far end of a branch: in it goes, and out it comes back on the way, a room ahead of where the branch began.</summary>
    public class ShortCut : Thing
    {
        public readonly Vector2 to;
        public ShortCut(Level l, Level.Room r, int id, Vector2 at, Vector2 to) : base(l, r, id, at) { this.to = to; Look("lift_stop", 3); }
        public override void Tick(float dt) { base.Tick(dt); Beckon(Mathf.Abs(Tim.body.pos.x - pos.x) < 3f && Mathf.Abs(Tim.body.pos.y - pos.y) < 2f, Content.Spr("icon_exit"), 2.5f, dt); }
        public override bool Usable => !Combat.Threat;
        public override void Use(Player p) => Game.I.RideTo(to);
    }

    /// <summary>A wall of fire across a doorway (wiki design/level-generation, keys): the goblin's mitts part it, without them it bites.</summary>
    public class FireWall : Thing
    {
        readonly Rect _hole; Solid _solid; readonly Effect[] _flames = new Effect[3]; float _bite;
        public FireWall(Level l, Level.Room r, int id, Rect hole) : base(l, r, id, new Vector2(hole.center.x, hole.yMin))
        {
            _hole = hole; teach = ""; if (Done) { gone = true; return; }
            _solid = Arena.I.Add(hole, false, false, "fire"); Look("white", 1); sr.enabled = false; Burn();
        }
        void Burn() { for (int i = 0; i < _flames.Length; i++) if (_flames[i] == null || !_flames[i].active) { _flames[i] = Fx.I?.Spawn("vfx_flame", new Vector2(_hole.center.x, _hole.yMin + 0.5f + i), 0f, 1.7f, i % 2 == 0 ? 1 : -1, 24); if (_flames[i] != null) _flames[i].life = 1e6f; } }
        public override void Tick(float dt)
        {
            base.Tick(dt); Burn(); _bite -= dt;
            if (!new Rect(_hole.x - 0.25f, _hole.y - 0.45f, _hole.width + 0.5f, _hole.height + 0.7f).Overlaps(Tim.Hurtbox) || dt <= 0f) return;
            if (Game.Meta.keys.Contains("mitts"))
            {
                Done = true; Arena.I.Remove(_solid); foreach (var f in _flames) if (f != null) { f.life = f.t + 0.4f; f.fadeFrom = f.t; f.velocity = new Vector2(0f, 3f); }
                Sfx.I?.Play("fire_breath", 0.8f, 1.2f, x: pos.x); Floaters.Show(Content.Spr("key_mitts"), Tim.Center + new Vector2(0f, 1.2f)); Fx.I?.Shake(0.3f, Vector2.up); Telemetry.Log("key", "mitts"); Remove(); return;
            }
            if (_bite > 0f) return;
            _bite = 1f; Tim.TakeHit(new HitInfo { team = Team.Enemy, damage = 6f, point = _hole.center, dir = Tim.body.pos.x >= _hole.center.x ? 1 : -1, knockDistance = 1f, knockTime = 0.2f, hitstopFrames = 5, blockable = false, source = "fire" });
        }
    }

    /// <summary>A tin lid across a doorway: the vampire's opener cuts it round in a moment (B).</summary>
    public class CanDoor : Thing
    {
        readonly Rect _hole; readonly Solid _solid; float _cut; bool _cutting;
        public CanDoor(Level l, Level.Room r, int id, Rect hole) : base(l, r, id, new Vector2(hole.center.x, hole.yMin))
        {
            _hole = hole; reach = 1.9f; Look(Done ? "can_door_open" : "can_door", 5); if (!Done) _solid = Arena.I.Add(hole, false, false, "tin");
        }
        public override bool Usable => !Done && !_cutting && Game.Meta.keys.Contains("opener");
        public override void Use(Player p) { _cutting = true; SetFocus(false); Sfx.I?.Play("cleaver_swing", 0.7f, 0.6f, x: pos.x); }
        public override bool Struck(Rect hb, AttackData a, int dir) { if (Done || !hb.Overlaps(_hole)) return false; fx.Squash(0.95f, 1.04f); Sfx.I?.Play("armor_clank", 0.6f, 0.7f, x: pos.x); return true; }
        public override void Tick(float dt)
        {
            base.Tick(dt); if (!_cutting || Done || dt <= 0f) return; _cut += dt;
            float a = _cut / 0.8f * Mathf.PI * 2f; if ((int)(_cut * 20f) != (int)((_cut - dt) * 20f)) { Fx.I?.Spawn("vfx_impact", _hole.center + new Vector2(Mathf.Sin(a) * 0.8f, Mathf.Cos(a) * 1.3f), a * Mathf.Rad2Deg, 0.5f, 1, 45); Sfx.I?.Play("cleaver_hit", 0.25f, 1.6f, x: pos.x); }
            if (_cut < 0.8f) return;
            Done = true; Arena.I.Remove(_solid); sr.sprite = Content.Spr("can_door_open") ?? sr.sprite; fx.Squash(1.2f, 0.85f); Sfx.I?.Play("jar_break", 0.8f, 0.7f, x: pos.x); Sfx.I?.Play("gate_close", 0.8f, 1.2f, x: pos.x); Fx.I?.Shake(0.3f, Vector2.right); Telemetry.Log("key", "opener");
        }
    }

    /// <summary>A white tile for the plunger: a special move in the air within six units of it pulls Tim there.</summary>
    public class Tile : Thing
    {
        public static readonly List<Tile> All = new();
        public Tile(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at + new Vector2(0f, 0.5f)) { Look("plunger_tile", 2); All.RemoveAll(x => x.gone || x.level != l); All.Add(this); }
        public override void Tick(float dt) { base.Tick(dt); if (Game.Meta.keys.Contains("plunger") && (Tim.Center - pos).sqrMagnitude < 36f && Mathf.Repeat(t, 1.6f) < dt) fx.Glint(0.15f); }
        public void Nudge() => fx.Squash(0.8f, 1.2f);
        /// <summary>The tile he means: the nearest one ahead or above, with nothing solid between.</summary>
        public static Tile For(Player p)
        {
            Tile best = null; float bd = 36f;
            foreach (var x in All) { if (x.gone || x.level != Level.I) continue; var d = x.pos - p.Center; if (d.sqrMagnitude > bd || d.sqrMagnitude < 1.5f || d.x * p.facing < -0.8f && d.y < 1.5f || !Arena.I.Clear(p.Center, x.pos)) continue; bd = d.sqrMagnitude; best = x; }
            return best;
        }
    }

    /// <summary>The white door in the field kitchen after a second-tier boss: straight to the fire in the middle of the ice pantry.</summary>
    public class FridgeDoor : Thing
    {
        bool _left;
        public FridgeDoor(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { reach = 1.2f; Look("fridge_door", 2); }
        public override bool Usable => !_left;
        public override void Use(Player p) { _left = true; Sfx.I?.Play("oven_shut", 0.8f, 1.3f, x: pos.x); Sfx.I?.Play("frost_breath", 0.7f, x: pos.x); Telemetry.Log("key", "fridge"); Run.nextBiome = "pantry"; Run.shortcut = true; Game.I.LeaveBiome("pantry"); }
    }

    public class Merchant : Thing
    {
        public Merchant(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { teach = "merchant"; reach = 1.8f; Look("merchant", 6); }
        public override bool Usable => true;
        public override void Use(Player p) => Game.I.OpenShop(this);
        public override void Tick(float dt) { base.Tick(dt); Beckon(Mathf.Abs(Tim.body.pos.x - pos.x) < 4f && Mathf.Abs(Tim.body.pos.y - pos.y) < 2.5f, Content.Spr("spice"), 2.3f, dt); fx.facing = Tim.body.pos.x < pos.x ? -1 : 1; fx.hold = new Vector2(1f + 0.025f * Mathf.Sin(t * 2.6f), 1f - 0.025f * Mathf.Sin(t * 2.6f)); }
    }

    /// <summary>A guest's order pinned to a board: a trial for this biome, a gift at the end.</summary>
    public class VipNote : Thing
    {
        public VipNote(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { teach = "vip"; Look(Done ? "vip_board_empty" : "vip_board", 4); }
        public override bool Usable => !Done;
        public override void Use(Player p) => Game.I.AskVip(this);
        public void Taken() { Done = true; SetFocus(false); sr.sprite = Content.Spr("vip_board_empty"); }
    }

    /// <summary>The way out: walking into the arch leaves the biome. The sign above shows the beast and the delicacies ahead.</summary>
    public class WayOut : Thing
    {
        readonly int _which; readonly string _to; bool _left, _hidden; readonly SpriteRenderer _sign;
        public override bool Usable => !_left && !_hidden;
        public WayOut(Level l, Level.Room r, int id, Vector2 at, int which, string to = null) : base(l, r, id, at)
        {
            _which = which; _to = to; teach = "exit"; reach = 1.1f; Look("exit_arch", 2);
            string next = to ?? (l.Biome.id == "kitchen" ? l.Run.nextBiome : l.Biome.next.Length > which ? l.Biome.next[which] : "home");
            _sign = LevelDecor.Put(l.transform, Content.Spr("sign_" + next) ? "sign_" + next : "sign_boss", at + new Vector2(0f, 3.4f), 3);
        }
        /// <summary>On a boss's arena there is no way out until the boss is gone.</summary>
        void Hide(bool on) { _hidden = on; go.SetActive(!on); if (_sign) _sign.gameObject.SetActive(!on); }
        public override void Tick(float dt)
        {
            base.Tick(dt);
            bool shut = level.Biome.boss != "" && !Run.bosses.Contains(level.Biome.boss);
            if (shut == _hidden) return;
            Hide(shut);
            if (shut) return;
            fx.Squash(1.3f, 0.6f); Fx.I?.Spawn("vfx_pop-cloud", pos + new Vector2(0f, 1.4f), 0f, 2f, 1, Fx.CloudOrder); Sfx.I?.Play("gate_close", 0.7f, 1.3f, x: pos.x);
        }
        public override void Use(Player p)
        {
            if (_left || Tim.state == Player.State.Dead) return;
            if (Combat.Threat) { Sfx.I?.Play("ui_refuse", 0.6f, 1f, 0f); return; }       // not with a fight behind his back
            if (Game.I.Busy) return;      // a fade is under way: the arch must not be spent on a press that goes nowhere
            _left = true;
            Game.I.LeaveBiome(_to ?? (level.Biome.next.Length > _which ? level.Biome.next[_which] : "home"));
        }
    }
}
