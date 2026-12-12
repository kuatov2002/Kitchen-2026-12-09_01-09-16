using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>The King's belt (wiki world/glutton-king-kitchen): carries plates of food. A blow sends the nearest one flying.</summary>
    public class PlateBelt : Thing
    {
        readonly Rect _r; readonly float _v; readonly SpriteRenderer[] _plates; readonly float[] _gone; int _swing = -2;
        public PlateBelt(Level l, Rect r, float v) : base(l, null, -1, new Vector2(r.center.x, r.yMax))
        {
            _r = r; _v = v; var b = LevelDecor.Stretch(l.transform, "king_belt", new Rect(r.x - 0.06f, r.yMax + 0.04f - 0.7f, r.width + 0.12f, 0.7f), 2); if (b) b.drawMode = SpriteDrawMode.Tiled;
            int n = Mathf.Max(1, Mathf.RoundToInt(r.width / 3f)); _plates = new SpriteRenderer[n]; _gone = new float[n]; for (int i = 0; i < n; i++) _plates[i] = LevelDecor.Put(l.transform, "plate", pos, 3);
        }
        Vector2 At(int i) => new(_r.xMin + Mathf.Repeat(i * _r.width / _plates.Length + t * _v, _r.width), _r.yMax);
        public override void Tick(float dt)
        {
            t += dt;
            for (int i = 0; i < _plates.Length; i++)
            {
                if (!_plates[i]) continue; _gone[i] -= dt; var p = At(i); float edge = Mathf.Min(p.x - _r.xMin, _r.xMax - p.x);
                _plates[i].transform.position = p; _plates[i].transform.localScale = Vector3.one * (_gone[i] > 0f ? 0f : Mathf.Clamp01(edge / 0.5f));
            }
        }
        public override bool Struck(Rect hb, AttackData a, int dir)
        {
            if (_swing == Tim.LastAttackStartFrame) return false;
            for (int i = 0; i < _plates.Length; i++)
            {
                if (_gone[i] > 0f || !hb.Overlaps(new Rect(At(i).x - 0.45f, _r.yMax, 0.9f, 0.5f))) continue;
                _swing = Tim.LastAttackStartFrame; _gone[i] = 5f; Projectile.Shoot(At(i) + new Vector2(0f, 0.35f), new Vector2(dir * 17f, 0.6f), 18f, Content.Spr("plate"), 1f);
                Sfx.I?.Play("glaze_hit", 0.9f, 0.8f, x: At(i).x); return true;
            }
            return false;
        }
    }

    /// <summary>A cauldron on the boil by the clock: quiet, then the lid rattles, then a pillar of steam that burns and throws up.</summary>
    public class Boiler : Thing
    {
        const float Rest = 4f, Warn = 1f, Steam = 2f, High = 4.5f; DangerShape _stripe, _column; bool _warned, _blew; float _puff, _bite;
        public Boiler(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { Look("boiler", 4); Arena.I.Add(new Rect(at.x - 1f, at.y, 2f, 1.5f), true, false, "boiler"); t = id % 5 * 1.3f; }
        Rect Pillar => new(pos.x - 0.85f, pos.y + 1.4f, 1.7f, High);
        void Drop() { if (_stripe != null) Telegraphs.I?.Release(_stripe); if (_column != null) Telegraphs.I?.Release(_column); _stripe = _column = null; _warned = _blew = false; fx.offset = Vector2.zero; }
        public bool Blowing => _blew;
        public override void Tick(float dt)
        {
            base.Tick(dt); bool near = room == level.Current && Mathf.Abs(Tim.body.pos.x - pos.x) < 16f && Mathf.Abs(Tim.body.pos.y - pos.y) < 10f;
            float warn = Warn * GameSettings.TelegraphMult, c = Mathf.Repeat(t, Rest + warn + Steam);
            if (c < Rest || !near) { if (_warned) Drop(); return; }
            if (!_warned) { _warned = true; Sfx.I?.Play("warn_boiler", 0.7f, x: pos.x); _stripe = Telegraphs.I?.Stripe(pos.x - 0.9f, pos.x + 0.9f, pos.y + 1.5f, null); _column = Telegraphs.I?.Column(pos.x, 1.7f, pos.y + 1.5f, pos.y + 1.5f + High); }
            float k = Mathf.Clamp01((c - Rest) / warn); if (_stripe != null) Telegraphs.I.Pulse(_stripe, k); if (_column != null) Telegraphs.I.Pulse(_column, k);
            fx.offset = new Vector2(Mathf.Sin(t * 60f) * 0.04f, 0f); if (c < Rest + warn || dt <= 0f) return;
            if (!_blew) { _blew = true; Sfx.I?.Play("steam_blast", 0.9f, x: pos.x); Fx.I?.Shake(0.2f, Vector2.up); }
            if ((_puff -= dt) <= 0f) { _puff = 0.08f; var e = Fx.I?.Spawn("vfx_steam", pos + new Vector2(Random.Range(-0.5f, 0.5f), 1.7f), 0f, 1.6f, 1, Fx.CloudOrder); if (e != null) { e.velocity = new Vector2(0f, 9f); e.life = 0.45f; e.fadeFrom = 0.25f; } }
            _bite -= dt;
            if (Pillar.Overlaps(Tim.Hurtbox) && Tim.body.pos.y > pos.y + 1.2f && _bite <= 0f) { _bite = 0.8f; if (Tim.TakeHit(new HitInfo { team = Team.Enemy, damage = 12f * Stars.Trap, point = Tim.Center, dir = -Tim.facing, knockDistance = 0.4f, knockTime = 0.1f, hitstopFrames = 4, blockable = false, source = "fire" }) != HitResult.Ignored) Tim.Bounce(19f); }
            foreach (var e in Combat.Enemies.ToArray()) if (!e.dead && !e.IsBoss && Pillar.Overlaps(e.Hurtbox) && e.body.pos.y > pos.y + 1.2f && !e.InPunish && e.body.vel.y < 6f) { e.Scald(4f); e.body.vel.y = 12f; e.body.grounded = false; }
        }
    }

    /// <summary>A roast on a spit, turning: one may run along it, and whoever stands is carried off the way it turns. It changes its mind every six seconds.</summary>
    public class Roast : Thing
    {
        readonly Rect _r; readonly Solid _solid; readonly SpriteRenderer _look; float _ember;
        public Roast(Level l, Rect r) : base(l, null, -1, new Vector2(r.center.x, r.yMax))
        {
            _r = r; _solid = Arena.I.Add(r, true, false, "spit"); _look = LevelDecor.Stretch(l.transform, "roast_spit", new Rect(r.x - 0.3f, r.yMax - 0.85f, r.width + 0.6f, 1.1f), 3); t = Mathf.Abs(r.x * 1.7f) % 6f;
        }
        public override void Tick(float dt)
        {
            t += dt; float c = Mathf.Repeat(t, 12f); _solid.belt = (c < 6f ? 1f : -1f) * 2.4f * Mathf.Clamp01(Mathf.Min(Mathf.Repeat(c, 6f), 6f - Mathf.Repeat(c, 6f)) / 0.6f);
            if (_look) _look.transform.localScale = new Vector3(_look.transform.localScale.x, Mathf.Abs(_look.transform.localScale.y) * (Mathf.Sin(t * 5f) > 0f ? 1f : -1f), 1f);
            if ((_ember -= dt) <= 0f) { _ember = 0.5f; Fx.I?.Spawn("vfx_steam", new Vector2(Random.Range(_r.xMin, _r.xMax), _r.yMax - 0.6f), 0f, 0.5f, 1, 4); }
        }
    }

    /// <summary>A tray on chains: goes up and down between the shelves.</summary>
    public class Tray : Thing
    {
        const float Travel = 4f; readonly Solid _solid; readonly SpriteRenderer _look; readonly Vector2 _at;
        public Tray(Level l, Level.Room r, int id, Vector2 at) : base(l, r, id, at) { _at = at; _solid = Arena.I.Add(new Rect(at.x - 1.2f, at.y - 0.2f, 2.4f, 0.2f), true, false, "tray"); _look = LevelDecor.Put(l.transform, "king_tray", at, 3); t = id % 4 * 1.6f; }
        public override void Tick(float dt)
        {
            t += dt; if (dt <= 0f) return;
            float y = _at.y + Travel * (0.5f - 0.5f * Mathf.Cos(t * 1.1f)), d = y - _solid.Top; bool on = Tim.body.ground == _solid;
            _solid.rect.y += d; if (on) Tim.body.pos.y += d; foreach (var e in Combat.Enemies) if (e.body.ground == _solid) e.body.pos.y += d;
            if (_look) _look.transform.position = new Vector2(_at.x, y + 0.05f);
        }
    }
}
