using UnityEngine;

namespace Kitchen
{
    /// <summary>A conveyor belt: a one-way platform that carries whoever stands on it. Lumps of dough ride along and show which way it goes.</summary>
    public class Belt : Thing
    {
        readonly Rect _r; readonly float _v; readonly SpriteRenderer[] _dough;
        public Belt(Level l, Rect r, float v) : base(l, null, -1, new Vector2(r.center.x, r.yMax))
        {
            _r = r; _v = v;
            var b = LevelDecor.Stretch(l.transform, "conveyor", new Rect(r.x - 0.06f, r.yMax + 0.04f - 0.7f, r.width + 0.12f, 0.7f), 2);
            if (b) b.drawMode = SpriteDrawMode.Tiled;      // rollers repeat, they do not stretch
            _dough = new SpriteRenderer[Mathf.Max(1, Mathf.RoundToInt(r.width / 4f))];
            for (int i = 0; i < _dough.Length; i++) { _dough[i] = LevelDecor.Put(l.transform, "dough_lump", pos, 3, 0.8f); t = i; }
            t = (Mathf.Abs(r.x * 7.3f + r.y) % 5f);
        }
        public override void Tick(float dt)
        {
            t += dt;
            float step = _r.width / _dough.Length;
            for (int i = 0; i < _dough.Length; i++)
            {
                if (!_dough[i]) continue;
                float k = Mathf.Repeat(i * step + t * _v, _r.width), edge = Mathf.Min(k, _r.width - k);
                _dough[i].transform.position = new Vector2(_r.xMin + k, _r.yMax - 0.03f);
                _dough[i].transform.localScale = Vector3.one * 0.8f * Mathf.Clamp01(edge / 0.6f);      // comes out of the roller and goes back into it
            }
        }
    }

    /// <summary>A bread oven that breathes fire along the floor by the clock: glows, breathes, rests. The stripe shows how far it reaches.
    /// Beasts burn in it as well as Tim.</summary>
    public class Oven : Thing
    {
        readonly bool _cold;
        const float Rest = 2.6f, Warn = 0.9f, Fire = 0.75f, Damage = 12f;
        readonly int _dir; readonly float _reach; readonly Solid _on; DangerShape _stripe; Blaze _blaze; SpriteRenderer _glow; bool _warned; float _silent;

        public Oven(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at)
        {
            // it faces the longer stretch of open floor
            float Open(int d) { float s = 0.5f; while (s < 5.2f && !Arena.I.Blocked(at + new Vector2(d * (s + 0.5f), 0.5f)) && Arena.I.SurfaceBelow(at.x + d * s, at.y + 0.1f) is { } u && u.Top > at.y - 0.3f) s += 0.5f; return s; }
            float right = Open(1), left = Open(-1);
            _dir = right >= left ? 1 : -1; _reach = Mathf.Max(right, left);
            _cold = l.Biome.cold; Look(_cold ? "freezer" : "oven", 3); fx.facing = _dir;
            _glow = LevelDecor.Put(l.transform, "oven_glow", at, 4); if (_glow) _glow.enabled = false;
            _on = Arena.I.SurfaceBelow(at.x, at.y + 0.1f);
            t = (id % 5) * 0.8f;      // neighbours do not breathe together
        }

        float X0 => pos.x + _dir * 0.9f; float X1 => pos.x + _dir * _reach;
        public int Dir => _dir;
        public bool Burning => _blaze != null;
        /// <summary>The fire alarm has gone off: the ovens hold their breath.</summary>
        public void Hush(float time) { _silent = time; t = 0f; Drop(); }
        void Drop() { if (_stripe != null) Telegraphs.I?.Release(_stripe); _stripe = null; _blaze = null; _warned = false; fx.hold = Vector2.one; fx.outline = 0f; }

        public override void Tick(float dt)
        {
            base.Tick(dt);
            if ((_silent -= dt) > 0f) { if ((int)(t * 3f) != (int)((t - dt) * 3f)) Fx.I?.Spawn("vfx_steam", pos + new Vector2(_dir * 0.8f, 1.1f), 0f, 0.7f, 1, 5); return; }
            // far from Tim it keeps time but shows nothing: marks are for the screen he sees
            bool near = Mathf.Abs(Tim.body.pos.x - pos.x) < 16f && Mathf.Abs(Tim.body.pos.y - pos.y) < 10f && (room == level.Current || Mathf.Abs(Tim.body.pos.x - pos.x) < _reach + 2f && Mathf.Abs(Tim.body.pos.y - pos.y) < 3f);      // an oven next door keeps quiet
            float warn = Warn * GameSettings.TelegraphMult, c = Mathf.Repeat(t, Rest + warn + Fire);
            if (c < Rest || !near) { if (_warned) Drop(); return; }
            if (c < Rest + warn)
            {
                float k = (c - Rest) / warn;
                if (!_warned)
                {
                    _warned = true; Sfx.I?.Play(_cold ? "warn_freezer" : "warn_oven", 0.7f, x: pos.x);
                    _stripe = Telegraphs.I?.Stripe(Mathf.Min(X0, X1), Mathf.Max(X0, X1), _on != null ? _on.Top : pos.y, _on);
                    fx.outlineRect = new Vector4(-0.2f, 0.2f, 1.6f, 1.7f); fx.outlineWidth = 24f;
                }
                fx.outline = 1f; fx.hold = new Vector2(1f + 0.05f * k, 1f - 0.03f * k);
                if (_stripe != null) Telegraphs.I.Pulse(_stripe, k);
                return;
            }
            if (_blaze != null || !_warned) return;
            if (_stripe != null) { Telegraphs.I.Release(_stripe); _stripe = null; }
            _blaze = Blaze.Put(Mathf.Min(X0, X1), Mathf.Max(X0, X1), _on != null ? _on.Top : pos.y, Fire, (_cold ? 6f : Damage) * Stars.Trap, _on, 1.15f, true, _cold);
            fx.Squash(1.15f, 0.9f); fx.outline = 0f;
            Sfx.I?.Play(_cold ? "frost_breath" : "fire_breath", 0.7f, 0.8f, x: pos.x);
            for (int i = 0; i < 3; i++) { var f = Fx.I?.Spawn(_cold ? "vfx_ice" : "vfx_flame", pos + new Vector2(_dir * (1f + i * 0.7f), 0.6f), 0f, 1.1f, _dir, 23); if (f != null) { f.life = 0.4f; f.fadeFrom = 0.2f; f.velocity = new Vector2(_dir * 5f, 0f); } }
        }
    }

    /// <summary>A sack of flour: any blow opens it, and for a while nobody in the cloud sees anybody.</summary>
    public class FlourSack : Thing
    {
        readonly string _kind;
        public FlourSack(Level l, Level.Room r, int id, Vector2 at, string kind) : base(l, r, id, at) { _kind = kind; Look(kind, 7); }
        Rect Box => new(pos.x - 0.45f, pos.y, 0.9f, 1.1f);
        public override bool Struck(Rect hb, AttackData a, int dir) { if (!hb.Overlaps(Box)) return false; Break(); return true; }
        public override void Tick(float dt)
        {
            base.Tick(dt);
            if (dt <= 0f) return;
            foreach (var e in Combat.Enemies) if (!e.asleep && e.stateName == "attack" && Box.Overlaps(e.Hurtbox)) { Break(); return; }
        }
        void Break()
        {
            if (gone) return;
            Done = true; Remove();
            if (_kind == "flour_sack") Patch.Put(Patch.Kind.Flour, pos, 3.6f, 3f);
            Fx.I?.Spawn(_kind == "snowdrift" ? "vfx_ice" : "vfx_pop-cloud", pos + new Vector2(0f, 0.6f), 0f, 1.1f, 1, 24);
            Sfx.I?.Play(_kind == "flour_sack" ? "flour_poof" : _kind == "snowdrift" ? "snow_poof" : "wall_crack", 0.8f, x: pos.x); Fx.I?.Shake(0.1f, Vector2.down);
            if (id % 4 == 0) Provision.Spawn(pos + new Vector2(0f, 0.5f)); else if (id % 4 == 1) Coins.Drop(pos + new Vector2(0f, 0.5f), 2);
        }
    }

    /// <summary>The fire alarm: hit the bell and the mice run for their lives while the ovens of the room hold their breath.</summary>
    public class AlarmBell : Thing
    {
        float _ring, _cool; int _swing = -2;
        public AlarmBell(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { Look("alarm_bell", 3); }
        public override bool Struck(Rect hb, AttackData a, int dir)
        {
            if (!hb.Overlaps(new Rect(pos.x - 0.5f, pos.y - 0.6f, 1f, 1.2f)) || _swing == Tim.LastAttackStartFrame) return false;
            _swing = Tim.LastAttackStartFrame; fx.Squash(0.8f, 1.2f);
            if (_cool > 0f) { Sfx.I?.Play("armor_clank", 0.6f, 1.3f, x: pos.x); return true; }
            _ring = 1.6f; _cool = 14f;
            Sfx.I?.Play("alarm", 1f, x: pos.x); Fx.I?.Shake(0.2f, Vector2.right);
            foreach (var e in Combat.Enemies) if (e is Mouse m && room.rect.Contains(m.Center)) m.Scare(4f, true);
            foreach (var th in level.things) if (th is Oven o && th.room == room) o.Hush(8f);
            if (CombatLog.Enabled) CombatLog.Add("room", "alarm");
            return true;
        }
        public override void Tick(float dt)
        {
            base.Tick(dt);
            _cool -= dt;
            if (_ring <= 0f) { float c = Mathf.Repeat(t, 4f); fx.offset = new Vector2(c < 0.5f && _cool <= 0f ? Mathf.Sin(c * 25f) * 0.05f : 0f, 0f); if (c < dt && _cool <= 0f) fx.Glint(0.12f); return; }      // now and then it stirs by itself: hit me
            _ring -= dt; fx.offset = new Vector2(Mathf.Sin(_ring * 70f) * 0.08f, 0f);
        }
    }

    /// <summary>A baker's cart on the Basilisk's arena: fire along the floor does not reach behind it. Two breaths and it burns down.</summary>
    public class Cart : Thing
    {
        Solid _solid; int _left = 2; float _toX; readonly int _side; bool _there;
        public bool Rolling => !gone && !_there;
        public bool Stands => !gone && _there && _left > 0;
        public Rect Box => new(pos.x - 0.95f, pos.y, 1.9f, 1.6f);
        public Cart(Level l, Level.Room r, int id, float fromX, float toX, float y) : base(l, r, id, new Vector2(fromX, y)) { _toX = toX; _side = toX < fromX ? -1 : 1; Look("cart", 9); Sfx.I?.Play("cart_roll", 0.8f, x: fromX); }
        /// <summary>The breath has passed over it.</summary>
        public void Scorch()
        {
            _left--; fx.Squash(0.95f, 1.05f); fx.Flash(2);
            for (int i = -1; i <= 1; i++) Fx.I?.Spawn("vfx_steam", pos + new Vector2(i * 0.6f, 1.4f), 0f, 0.9f, 1, Fx.CloudOrder);
            if (_left > 0) { fx.tint = new Color(0.72f, 0.6f, 0.56f); return; }
            Arena.I.Remove(_solid); _solid = null;
            sr.sprite = Content.Spr("cart_burnt"); fx.tint = Color.white; t = 0f; Sfx.I?.Play("wall_fall", 0.7f, 1.2f, x: pos.x);
        }
        public override void Tick(float dt)
        {
            base.Tick(dt);
            if (!_there)
            {
                pos.x = Mathf.MoveTowards(pos.x, _toX, 7f * dt); fx.offset = new Vector2(0f, 0.03f * Mathf.Abs(Mathf.Sin(t * 30f)));
                if (Mathf.Abs(pos.x - _toX) > 0.01f) return;
                _there = true; fx.offset = Vector2.zero; fx.Squash(1.1f, 0.9f);
                _solid = Arena.I.Add(Box, true, false, "cart");      // one can stand on it and jump up through it; what matters is the fire
                return;
            }
            if (_left <= 0 && t > 1.2f) { Fx.I?.Spawn("vfx_pop-cloud", pos + new Vector2(0f, 0.5f), 0f, 1.2f, 1, Fx.CloudOrder); Remove(); }
        }
    }
}
