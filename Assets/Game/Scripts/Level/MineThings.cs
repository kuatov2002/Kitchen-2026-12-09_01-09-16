using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>A pit of water whose level follows the clock: six seconds low, two on the way up, six high, two on the way down. Never hurts.
    /// Tim swims in it: slower, lighter, and a jump works anywhere, so the high shelves are reached on high water.</summary>
    public class Water : Thing
    {
        public const float Low = 6f, Move = 2f, High = 6f;
        public readonly Rect pit;                 // the cells it may fill
        public readonly float current;            // a chute carries whoever swims in it
        public float Level0 { get; private set; }
        readonly bool _still; readonly SpriteRenderer _body, _top; float _splash; bool _in;
        static readonly List<Water> All = new();
        public float shock;                       // seconds it stays electric (an eel touched it)

        public Water(Level l, Level.Room r, int id, Rect pit, float current) : base(l, r, id, new Vector2(pit.center.x, pit.yMin))
        {
            this.pit = pit; this.current = current; _still = pit.height < 3.5f || current != 0f;      // a shallow pool and a chute keep their level
            _body = LevelDecor.Put(l.transform, "water_body", pos, 25); _top = LevelDecor.Put(l.transform, "water_top", pos, 25);
            foreach (var s in new[] { _body, _top }) if (s) { s.drawMode = SpriteDrawMode.Tiled; s.color = new Color(1f, 1f, 1f, 0.62f); }
            t = id % 3 * 2f;
            All.Add(this); Level0 = Want; Draw();
        }

        float Want
        {
            get
            {
                if (_still) return pit.yMax - 0.35f;
                float c = Mathf.Repeat(t, Low + Move + High + Move), k = c < Low ? 0f : c < Low + Move ? (c - Low) / Move : c < Low + Move + High ? 1f : 1f - (c - Low - Move - High) / Move;
                return Mathf.Lerp(pit.yMin + 1f, pit.yMax - 0.35f, Mathf.SmoothStep(0f, 1f, k));
            }
        }

        void Draw()
        {
            float h = Mathf.Max(0.1f, Level0 - pit.yMin);
            if (_body) { _body.size = new Vector2(pit.width, h); _body.transform.position = new Vector2(pit.center.x, pit.yMin + h * 0.5f); if (shock > 0f) _body.color = new Color(1f, 0.97f, 0.75f, 0.8f); else _body.color = new Color(1f, 1f, 1f, 0.62f); }
            if (_top) { _top.size = new Vector2(pit.width, _top.sprite.bounds.size.y); _top.transform.position = new Vector2(pit.center.x, Level0); }
        }

        /// <summary>The water this point is under, or null.</summary>
        public static Water At(Vector2 p) { foreach (var w in All) if (p.x > w.pit.xMin && p.x < w.pit.xMax && p.y < w.Level0 && p.y > w.pit.yMin - 0.3f) return w; return null; }
        public static void Forget() => All.Clear();
        /// <summary>The water runs off for good.</summary>
        public void Drain() { All.Remove(this); if (_body) Object.Destroy(_body.gameObject); if (_top) Object.Destroy(_top.gameObject); gone = true; }

        public override void Tick(float dt)
        {
            base.Tick(dt);
            if (dt <= 0f) return;
            shock -= dt;
            Level0 = Want; Draw();
            bool inside = At(Tim.body.pos + new Vector2(0f, 0.3f)) == this;
            if (inside != _in)
            {
                _in = inside;
                Fx.I?.Spawn("vfx_drops", new Vector2(Tim.body.pos.x, Level0), 0f, 1.2f, 1, 26); Sfx.I?.Play("splash", 0.6f, inside ? 1f : 1.2f, x: Tim.body.pos.x);
            }
            // a chute shows where it flows: drops run along the surface
            if (current != 0f && (_splash -= dt) <= 0f && level.Current == room) { _splash = 0.35f; var e = Fx.I?.Spawn("vfx_drops", new Vector2(Random.Range(pit.xMin, pit.xMax), Level0 + 0.05f), 0f, 0.5f, 1, 26); if (e != null) e.velocity = new Vector2(current, 0f); }
        }
    }

    /// <summary>A mine cart on rails: a blow sends it rolling to the wall, through every beast on the way.</summary>
    public class MineCart : Thing
    {
        Solid _solid; float _v; int _swing = -2; readonly HashSet<Enemy> _hit = new();
        public MineCart(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { Look("mine_cart", 9); _solid = Arena.I.Add(Box, true, false, "cart"); }
        Rect Box => new(pos.x - 0.85f, pos.y, 1.7f, 1.2f);
        public bool Rolling => Mathf.Abs(_v) > 0.1f;
        public override bool Struck(Rect hb, AttackData a, int dir)
        {
            if (!hb.Overlaps(Box) || _swing == Tim.LastAttackStartFrame) return false;
            _swing = Tim.LastAttackStartFrame; _v = dir * (a.power >= 1 ? 15f : 11f); _hit.Clear();
            fx.Squash(0.9f, 1.08f); Sfx.I?.Play("cart_roll", 0.8f, 1.2f, x: pos.x); Sfx.I?.Play("armor_clank", 0.6f, x: pos.x); TimeManager.I?.HitStop(3); Fx.I?.Shake(0.15f, new Vector2(dir, 0f));
            return true;
        }
        public override void Tick(float dt)
        {
            base.Tick(dt);
            if (!Rolling || dt <= 0f) { fx.offset = Vector2.zero; return; }
            float to = pos.x + _v * dt, nose = to + Mathf.Sign(_v) * 0.9f; var under = Arena.I.SurfaceBelow(to + Mathf.Sign(_v) * 0.5f, pos.y + 0.1f);
            if (Arena.I.Blocked(new Vector2(nose, pos.y + 0.5f)) || under == null || under.Top < pos.y - 0.2f || nose < room.inner.xMin || nose > room.inner.xMax)
            {
                _v = 0f; fx.Squash(0.8f, 1.15f); Sfx.I?.Play("body_thud_heavy", 0.8f, x: pos.x); Fx.I?.Shake(0.25f, Vector2.right); Fx.I?.Spawn("vfx_dust", pos, 0f, 1.2f, 1, 18); return;
            }
            pos.x = to; fx.offset = new Vector2(0f, 0.04f * Mathf.Abs(Mathf.Sin(t * 35f)));
            Arena.I.Remove(_solid); _solid = Arena.I.Add(Box, true, false, "cart");
            for (int i = Combat.Enemies.Count - 1; i >= 0; i--)
            {
                if (i >= Combat.Enemies.Count) continue;
                var e = Combat.Enemies[i];
                if (e.dead || !e.Targetable || _hit.Contains(e) || !Box.Overlaps(e.Hurtbox)) continue;
                _hit.Add(e);
                e.TakeHit(new HitInfo { team = Team.Player, damage = 25f, point = e.Center, dir = Mathf.Sign(_v), knockDistance = 1.6f, knockTime = 0.25f, stun = 0.8f, stunsHeavy = true, power = 2, hitstopFrames = 5, bowls = true, source = "cart" });
                Fx.I?.Spawn("vfx_impact", e.Center, 0f, 1f, 1, 45); TimeManager.I?.HitStop(4);
            }
        }
    }

    /// <summary>A rotten board: holds whoever steps on it for 0.8 s, falls, and is there again four seconds later.</summary>
    public class RottenBoard : Thing
    {
        readonly Rect _r; Solid _solid; readonly SpriteRenderer _look; float _left = -1f, _gone = -1f;
        public RottenBoard(Level l, Level.Room room, int id, Rect r) : base(l, room, id, new Vector2(r.center.x, r.yMax))
        {
            _r = r; _look = LevelDecor.Stretch(l.transform, "rotten_board", new Rect(r.x, r.yMax + 0.05f - 0.45f, r.width, 0.45f), 2);
            _solid = Arena.I.Add(r, true, false, "rotten");
        }
        public override void Tick(float dt)
        {
            t += dt;
            if (dt <= 0f) return;
            if (_gone > 0f)
            {
                _gone -= dt;
                if (_look) { _look.transform.position += new Vector3(0f, -9f * dt * Mathf.Clamp01(4f - _gone), 0f); var c = _look.color; c.a = Mathf.Clamp01((_gone - 3.4f) / 0.5f); _look.color = c; }
                if (_gone > 0f) return;
                _solid = Arena.I.Add(_r, true, false, "rotten");
                if (_look) { _look.transform.position = new Vector2(_r.center.x, _r.yMax + 0.05f - 0.225f); _look.color = Color.white; }
                Fx.I?.Spawn("vfx_dust", pos, 0f, 0.8f, 1, 18);
                return;
            }
            if (_left < 0f) { if (Tim.body.ground == _solid) { _left = 0.8f; Sfx.I?.Play("wall_crack", 0.5f, 1.3f, x: pos.x); } return; }
            _left -= dt;
            if (_look) _look.transform.position = new Vector2(_r.center.x + Mathf.Sin(t * 80f) * 0.04f, _r.yMax + 0.05f - 0.225f);
            if ((int)(_left * 6f) != (int)((_left + dt) * 6f)) Fx.I?.Spawn("vfx_dust", pos + new Vector2(Random.Range(-0.5f, 0.5f) * _r.width, -0.3f), 0f, 0.5f, 1, 17);
            if (_left > 0f) return;
            _left = -1f; _gone = 4f; Arena.I.Remove(_solid); _solid = null;
            Sfx.I?.Play("wall_fall", 0.5f, 1.5f, x: pos.x);
        }
    }

    /// <summary>An icicle on the ceiling: shivers as Tim passes under it and falls 0.7 s later. Beasts get it on the head too.</summary>
    public class Icicle : Thing
    {
        float _warn = -1f, _v, _floor; bool _falls; DangerShape _stripe, _column; Solid _on;
        public Icicle(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { Look("icicle", 7); }
        void Clear() { if (_stripe != null) Telegraphs.I?.Release(_stripe); if (_column != null) Telegraphs.I?.Release(_column); _stripe = _column = null; }
        public override void Tick(float dt)
        {
            base.Tick(dt);
            if (dt <= 0f || gone) return;
            if (_warn < 0f)
            {
                if (Mathf.Abs(Tim.body.pos.x - pos.x) > 1.1f || Tim.body.pos.y > pos.y || pos.y - Tim.body.pos.y > 13f || level.Current != room) return;
                _warn = 0f; _on = Arena.I.SurfaceBelow(pos.x, pos.y - 0.6f); _floor = _on != null ? _on.Top : pos.y - 6f;
                _stripe = Telegraphs.I?.Stripe(pos.x - 0.7f, pos.x + 0.7f, _floor, _on); _column = Telegraphs.I?.Column(pos.x, 1f, _floor, pos.y);
                Sfx.I?.Play("warn_icicle", 0.7f, x: pos.x);
                return;
            }
            if (!_falls)
            {
                _warn += dt; float w = 0.7f * GameSettings.TelegraphMult;
                fx.offset = new Vector2(Mathf.Sin(t * 70f) * 0.05f, 0f);
                if (_stripe != null) Telegraphs.I.Pulse(_stripe, _warn / w); if (_column != null) Telegraphs.I.Pulse(_column, _warn / w);
                if (_warn >= w) { _falls = true; fx.offset = Vector2.zero; }
                return;
            }
            _v += 60f * dt; pos.y -= _v * dt;
            var tip = new Rect(pos.x - 0.35f, pos.y - 1.2f, 0.7f, 1.2f);
            if (tip.Overlaps(Tim.Hurtbox)) Tim.TakeHit(new HitInfo { team = Team.Enemy, damage = 10f * Stars.Trap, point = tip.center, dir = Tim.body.pos.x >= pos.x ? 1 : -1, knockDistance = 0.5f, knockTime = 0.15f, hitstopFrames = 5, blockable = true, source = "icicle" });
            for (int i = Combat.Enemies.Count - 1; i >= 0; i--) if (i < Combat.Enemies.Count && Combat.Enemies[i] is { dead: false } e && e.Targetable && tip.Overlaps(e.Hurtbox)) { e.TakeHit(new HitInfo { team = Team.Player, damage = 20f, point = tip.center, dir = 1f, knockDistance = 0.3f, knockTime = 0.1f, stun = 0.8f, stunsHeavy = true, power = 2, hitstopFrames = 4, source = "icicle" }); pos.y = _floor; }
            if (pos.y - 1.2f > _floor) return;
            Clear(); Done = true;
            Fx.I?.Spawn("vfx_ice", new Vector2(pos.x, _floor + 0.3f), 0f, 1.1f, 1, 24); Sfx.I?.Play("shatter", 0.7f, x: pos.x); Fx.I?.Shake(0.15f, Vector2.down);
            Remove();
        }
    }
}
