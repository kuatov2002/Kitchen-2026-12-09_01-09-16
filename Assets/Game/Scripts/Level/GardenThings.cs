using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>A vine to stand on (wiki world/carnivorous-garden): hangs loose and swings under the weight; a jump off its edge goes further.</summary>
    public class Vine : Thing
    {
        readonly Rect _r; Solid _solid; readonly SpriteRenderer _look; readonly Transform _ropes; float _x, _v;
        public Vine(Level l, Rect r) : base(l, null, -1, new Vector2(r.center.x, r.yMax))
        {
            _r = r; _look = LevelDecor.Stretch(l.transform, "garden_vine", new Rect(r.x - 0.1f, r.yMax + 0.06f - 0.5f, r.width + 0.2f, 0.5f), 2);
            _ropes = new GameObject("ropes").transform; _ropes.SetParent(l.transform, false);
            float top = r.yMax; while (top < r.yMax + 14f && !Arena.I.Blocked(new Vector2(r.center.x, top + 0.5f))) top += 0.5f;
            foreach (float x in new[] { r.xMin + 0.3f, r.xMax - 0.3f }) { var s = LevelDecor.Stretch(_ropes, "garden_rope", new Rect(x - 0.08f, r.yMax, 0.16f, top - r.yMax + 0.5f), 1); if (s) s.drawMode = SpriteDrawMode.Tiled; }
            _solid = Arena.I.Add(r, true, false, "vine");
        }
        public override void Tick(float dt)
        {
            t += dt; if (dt <= 0f) return;
            bool on = Tim.body.ground == _solid; float lean = on ? Mathf.Clamp((Tim.body.pos.x - (_r.center.x + _x)) / (_r.width * 0.5f), -1f, 1f) : 0f;
            _v += (lean * 5f - _x * 5f - _v * 0.9f) * dt; float was = _x; _x = Mathf.Clamp(_x + _v * dt, -1.3f, 1.3f);
            if (Mathf.Abs(_x - was) < 1e-4f) return;
            float d = _x - was; _solid.rect.x = _r.x + _x;      // moves less than a cell: the columns it is filed under still hold
            foreach (var e in Combat.Enemies) if (e.body.ground == _solid) e.body.pos.x += d;
            if (on) Tim.body.pos.x += d;
            if (_look) _look.transform.position += new Vector3(d, 0f, 0f); _ropes.position = new Vector3(_x, 0f, 0f);
        }
    }

    /// <summary>A round white bud: throws up whoever comes down on it, Tim and beast alike.</summary>
    public class Bud : Thing
    {
        float _rest;
        public Bud(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { Look("garden_bud", 6); }
        public override void Tick(float dt)
        {
            base.Tick(dt); _rest -= dt; if (dt <= 0f || _rest > 0f) return;
            var top = new Rect(pos.x - 0.75f, pos.y + 0.3f, 1.5f, 0.7f);
            if (Tim.state != Player.State.Dead && Tim.body.vel.y < -1.5f && top.Contains(Tim.body.pos)) { Tim.Bounce(27f); Pop(); return; }
            foreach (var e in Combat.Enemies) if (!e.dead && !e.IsBoss && e.Targetable && e.body.vel.y < -1.5f && top.Contains(e.body.pos)) { e.StunFor(0.6f); e.body.vel.y = 18f; e.body.grounded = false; Pop(); return; }
        }
        void Pop() { _rest = 0.25f; fx.Squash(1.5f, 0.5f); Sfx.I?.Play("bud", 0.8f, x: pos.x); Fx.I?.Spawn("vfx_dust", pos + new Vector2(0f, 0.8f), 0f, 0.9f, 1, 18); }
    }

    /// <summary>Bog: up to the knee one wades, after two seconds on one spot it pulls in to the waist. A jump gets out.</summary>
    public class Bog : Thing
    {
        public readonly Rect pit; readonly SpriteRenderer _body, _top; float _deep, _bub;
        public Bog(Level l, Level.Room r, int id, Rect pit) : base(l, r, id, new Vector2(pit.center.x, pit.yMin))
        {
            this.pit = pit; _body = LevelDecor.Put(l.transform, "bog_body", pos, 25); _top = LevelDecor.Put(l.transform, "bog_top", pos, 25);
            float h = pit.height - 0.35f;
            if (_body) { _body.drawMode = SpriteDrawMode.Tiled; _body.size = new Vector2(pit.width, h); _body.transform.position = new Vector2(pit.center.x, pit.yMin + h * 0.5f); _body.color = new Color(1f, 1f, 1f, 0.75f); }
            if (_top) { _top.drawMode = SpriteDrawMode.Tiled; _top.size = new Vector2(pit.width, _top.sprite.bounds.size.y); _top.transform.position = new Vector2(pit.center.x, pit.yMin + h); }
        }
        public override void Tick(float dt)
        {
            base.Tick(dt); if (dt <= 0f) return;
            bool inside = Tim.Grounded && pit.Contains(Tim.body.pos + new Vector2(0f, 0.1f));
            if (!inside) { _deep = 0f; return; }
            _deep = Mathf.Abs(Tim.body.vel.x) > 1f ? Mathf.Max(0f, _deep - dt) : _deep + dt;
            Tim.Mired = _deep > 2f ? 0.25f : 0.5f; Tim.fx.offset = new Vector2(0f, -0.55f * Mathf.Clamp01((_deep - 1.4f) / 0.8f));
            if ((_bub -= dt) <= 0f) { _bub = 0.4f; Fx.I?.Spawn("vfx_bubbles", Tim.body.pos + new Vector2(Random.Range(-0.5f, 0.5f), 0.3f), 0f, 0.5f, 1, 26); }
        }
    }

    /// <summary>A drop of amber dew on a stalk under the ceiling: whoever touches it is glued for a moment. A blow brings it down as a sticky puddle.</summary>
    public class Dew : Thing
    {
        float _grow;
        public Dew(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { Look("dew_drop", 7); }
        Rect Box => new(pos.x - 0.45f, pos.y - 1.5f, 0.9f, 1f);
        public override bool Struck(Rect hb, AttackData a, int dir)
        {
            if (_grow > 0f || !hb.Overlaps(Box)) return false;
            var s = Arena.I.SurfaceBelow(pos.x, pos.y - 1f); Patch.Put(Patch.Kind.Honey, new Vector2(pos.x, s != null ? s.Top : pos.y - 4f), 2.6f, 7f); Off(); return true;
        }
        void Off() { _grow = 6f; fx.alpha = 0f; Sfx.I?.Play("slime_land", 0.6f, 1.5f, x: pos.x); Fx.I?.Spawn("vfx_drops", new Vector2(pos.x, pos.y - 1f), 0f, 0.9f, 1, 24); }
        public override void Tick(float dt)
        {
            base.Tick(dt); fx.hold = new Vector2(1f, 1f + 0.03f * Mathf.Sin(t * 2f)); if (dt <= 0f) return;
            if (_grow > 0f) { _grow -= dt; fx.alpha = Mathf.Clamp01(1.2f - _grow); return; }
            if (Tim.state != Player.State.Dead && !Tim.Invulnerable && Box.Overlaps(Tim.Hurtbox)) { Tim.Glue(0.8f); Off(); return; }
            foreach (var e in Combat.Enemies) if (!e.dead && !e.IsBoss && Box.Overlaps(e.Hurtbox)) { e.StunFor(0.8f); Off(); return; }
        }
    }
}
