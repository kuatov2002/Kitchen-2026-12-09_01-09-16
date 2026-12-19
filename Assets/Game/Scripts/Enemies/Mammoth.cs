using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>The Icicle mammoth (wiki entities/icicle-mammoth): an offended calf frozen into a block of ice. Rams, throws icicles, roars them
    /// down from the ceiling; then the block cracks, the arena turns to ice, and he comes out smaller and angrier.</summary>
    public class Mammoth : Boss
    {
        public AttackData icicle, roar, stomp, sulk;
        protected override float[] PhaseAt => new[] { 2f / 3f, 1f / 3f };
        readonly List<(DangerShape stripe, DangerShape column, float x, float at)> _rain = new();
        readonly List<DangerShape> _marks = new(); readonly List<Spear> _spears = new(); readonly float[] _aim = new float[4];
        int _turn, _last = -1, _wave; bool _hit; float _roarT; string Skin => Phase == 3 ? "_out" : "";

        /// <summary>An icicle that fell and stands in the floor for five seconds: a wall for the ram.</summary>
        class Spear { public float x, left; public SpriteRenderer look; }

        protected override void OnInit() { base.OnInit(); _turn = 0; _last = -1; }
        protected override void Live(float dt) { body.vel.x = 0f; }
        protected override Vector4 OutlinePart(string state) => state switch { "ram-windup" or "throw-windup" => Part(0.68f, 0.08f, 1f, 0.78f), "roar-windup" => Part(0.5f, 0.55f, 1f, 1f), "stomp-windup" or "sulk-windup" => Part(0f, 0f, 1f, 0.24f), _ => base.OutlinePart(state) };      // the trunk and the front, the head, the feet
        protected override void PhaseBegan(int phase)
        {
            _turn = 0; _cooldown = 0.2f;
            if (phase != 3) return;
            Level.I.IcedOver = Level.I.Current.rect; body.size = data.bodySize * 0.8f; Fx.I?.Shake(1f, Vector2.up); Sfx.I?.Play("shatter", 1f, 0.6f, x: body.pos.x);
            for (int i = 0; i < 6; i++) Fx.I?.Spawn("vfx_ice", Center + Random.insideUnitCircle * 2f, 0f, 1.6f, 1, 24);
            LevelDecor.Ice(Level.I.transform, new Rect(Field.xMin, FloorY - 1f, Field.width, 1f));
        }
        float FloorY => Level.I.Current.inner.yMin + 1f;
        Solid Floor => Arena.I.SurfaceBelow(Field.center.x, FloorY + 0.1f, true);
        void Pose(string n, bool restart = true) => Play(data.id + Skin + n, restart);

        protected override void GoOn() { SetState("chase"); Pose("_idle"); }

        protected override void Choose(float dt)
        {
            Spears(dt); FaceTim(); float adx = Mathf.Abs(TimDx);
            if (_cooldown > 0f) { bool go = adx > 6f && WalkTo(Tim.body.pos.x, data.moveSpeed * (Phase == 3 ? 1.6f : 1f)); if (!go) body.vel.x = 0f; Pose(go ? "_walk" : "_idle", false); return; }
            _turn++;
            int n = Phase == 1 ? 2 : 3, pick = _turn % n; if (pick == _last) pick = (pick + 1) % n; _last = pick;
            if (Phase == 3) { if (pick == 0) StartStomp(); else if (pick == 1) StartSulk(); else StartRam(); return; }
            if (pick == 0) StartRam(); else if (pick == 1) StartThrow(); else StartRoar();
        }

        protected override void Act(float dt)
        {
            Spears(dt); if (stateName != "ram") body.vel.x = 0f;
            float k = stateT / Mathf.Max(0.01f, LastPlanned); bool ready = stateT >= LastPlanned - 0.0005f;
            switch (stateName)
            {
                case "ram-windup": Pulse(k); if (ready) { EndWindup(); fx.outline = 0f; SetState("ram"); Pose("_ram"); Sfx.I?.Play("ice_slide", 1f, 0.6f, x: body.pos.x); } break;
                case "ram": Ram(); break;
                case "throw-windup": foreach (var m in _marks) Telegraphs.I.Pulse(m, k); if (ready) Throw(); break;
                case "roar-windup": foreach (var r in _rain) { Telegraphs.I.Pulse(r.stripe, k * 0.6f); } if (ready) { EndWindup(); fx.outline = 0f; SetState("roar"); Pose("_roar"); Sfx.I?.Play("boss_roar", 1f, 1.5f, x: body.pos.x); Fx.I?.Shake(0.6f, Vector2.up); _roarT = 0f; } break;
                case "roar": Raining(dt); break;
                case "stomp-windup": foreach (var m in _marks) Telegraphs.I.Pulse(m, k); if (ready) { EndWindup(); fx.outline = 0f; SetState("stomp"); _wave = 0; _roarT = 0f; Pose("_stomp"); } break;
                case "stomp": Stomping(dt); break;
                case "sulk-windup": Pulse(k); if (ready) { EndWindup(); fx.outline = 0f; SetState("sulk"); Pose("_sulk"); _hit = false; Sfx.I?.Play("mammoth_sob", 1f, x: body.pos.x); } break;
                case "sulk": Sulking(); break;
            }
        }

        // ------------------------------------------------------------------ the ram on the block of ice
        void StartRam() { _hit = false; FaceTim(); Wind("ram-windup", data.id + Skin + "_paw", Windup(data.attack)); float end = facing > 0 ? Field.xMax : Field.xMin, a = body.pos.x + facing; Mark(Mathf.Min(a, end), Mathf.Max(a, end), body.pos.y, null); }
        void Ram()
        {
            Pulse(1f); body.vel.x = facing * (Phase == 3 ? 17f : 14f);
            if (!_hit && HitTim(new Rect(body.pos.x - 1.8f, body.pos.y, 3.6f, 2f), data.attack) != HitResult.Ignored) _hit = true;
            foreach (var s in _spears)
                if (s.left > 0f && Mathf.Abs(s.x - body.pos.x - facing * 1.6f) < 0.8f) { Break(s); Daze(2f); return; }      // his own icicle in the way
            float half = body.size.x * 0.5f + 0.1f;
            if (body.wallDir != facing && (facing > 0 ? body.pos.x + half < Field.xMax : body.pos.x - half > Field.xMin) && stateT < 2.5f) return;
            Daze(1.6f);
        }
        void Daze(float t) { body.vel.x = 0f; Fx.I?.Shake(0.8f, new Vector2(facing, 0f)); Sfx.I?.Play("body_thud_heavy", 1f, 0.8f, x: body.pos.x); Fx.I?.Spawn("vfx_ice", body.pos + new Vector2(facing * 1.7f, 1.2f), 0f, 1.4f, 1, 24); Open(data.id + Skin + "_dazed", t); }

        // ------------------------------------------------------------------ four icicles in a fan
        void StartThrow()
        {
            FaceTim(); Wind("throw-windup", data.id + "_trunk-back", Windup(icicle));
            for (int i = 0; i < 4; i++)
            {
                float x = Mathf.Clamp(Tim.body.pos.x + (i - 1.5f) * 2.7f, Field.xMin + 0.7f, Field.xMax - 0.7f); _aim[i] = x; var s = Arena.I.SurfaceBelow(x, FloorY + 4.2f);
                _marks.Add(Telegraphs.I.Stripe(x - 0.6f, x + 0.6f, s != null ? s.Top : FloorY, s));
            }
        }
        void Throw()
        {
            EndWindup(); fx.outline = 0f; const float g = 22f; var from = body.pos + new Vector2(facing * 2f, 2.6f);
            foreach (float x in _aim)
            {
                var s = Arena.I.SurfaceBelow(x, FloorY + 4.2f); float top = s != null ? s.Top : FloorY, up = Mathf.Sqrt(2f * g * 1.5f), fly = up / g + Mathf.Sqrt(2f * Mathf.Max(0.1f, from.y + 1.5f - top) / g);
                Projectile.Lob(from, new Vector2((x - from.x) / fly, up), g, icicle, this).Dress(Content.Spr("icicle_small"), 1f, at => { Fx.I?.Spawn("vfx_ice", at, 0f, 0.8f, 1, 24); Sfx.I?.Play("shatter", 0.4f, 1.2f, x: at.x); });
            }
            Sfx.I?.Play("swing_heavy", 1f, 0.7f, x: body.pos.x); ClearMarks(); Open(data.id + "_throw", 1.1f);
        }

        /// <summary>Three icicles between the waves: for whoever sits the stomping out on a shelf, and for the strict critic's guests always.</summary>
        void Scatter()
        {
            for (int i = -1; i <= 1; i++)
            {
                float x = Mathf.Clamp(Tim.body.pos.x + i * 3.2f, Field.xMin + 0.7f, Field.xMax - 0.7f); var on = Arena.I.SurfaceBelow(x, FloorY + 3f); float top = on != null ? on.Top : FloorY; const float g = 22f; var from = body.pos + new Vector2(facing * 2f, 2.6f); float up = 12f, fly = up / g + Mathf.Sqrt(2f * Mathf.Max(0.1f, from.y + up * up / (2f * g) - top) / g);
                var p = Projectile.Lob(from, new Vector2((x - from.x) / fly, up), g, icicle, this); p.Dress(Content.Spr("icicle_small"), 1f, at => Fx.I?.Spawn("vfx_ice", at, 0f, 0.8f, 1, 24)); p.Mark(new Vector2(x, top));
            }
        }

        // ------------------------------------------------------------------ the roar: icicles fall in a wave from him to the walls, one gap in every row
        void StartRoar()
        {
            Wind("roar-windup", data.id + "_inhale", Windup(roar)); ClearRain(); int gap = Random.Range(2, 5), k = 0;
            for (float d = 1.3f; d < Field.width; d += 2.1f, k++)
            {
                if (k % 4 == gap % 4) continue;
                foreach (int s in new[] { -1, 1 })
                {
                    float x = body.pos.x + s * d; if (x < Field.xMin + 0.6f || x > Field.xMax - 0.6f) continue;
                    var on = Arena.I.SurfaceBelow(x, FloorY + 4.2f); _rain.Add((Telegraphs.I.Stripe(x - 0.7f, x + 0.7f, on != null ? on.Top : FloorY, on), null, x, 0.5f + d * 0.11f));
                }
            }
        }
        void Raining(float dt)
        {
            _roarT += dt;
            for (int i = _rain.Count - 1; i >= 0; i--)
            {
                var (stripe, column, x, at) = _rain[i]; var on = Arena.I.SurfaceBelow(x, FloorY + 4.2f); float top = on != null ? on.Top : FloorY;
                Telegraphs.I.Pulse(stripe, Mathf.Clamp01(0.6f + 0.4f * _roarT / at));
                if (column == null && _roarT > at - 0.45f) { column = Telegraphs.I.Column(x, 1f, top, Field.yMax); _rain[i] = (stripe, column, x, at); }
                if (column != null) Telegraphs.I.Pulse(column, 1f - (at - _roarT) / 0.45f);
                if (_roarT < at) continue;
                Telegraphs.I.Release(stripe); Telegraphs.I.Release(column); _rain.RemoveAt(i);
                HitTim(new Rect(x - 0.5f, top, 1f, 4f), roar); Fx.I?.Spawn("vfx_ice", new Vector2(x, top + 0.4f), 0f, 1f, 1, 24); Sfx.I?.Play("shatter", 0.5f, 0.9f, x: x); Fx.I?.Shake(0.12f, Vector2.down);
                if (i % 3 == 0 && on is { isFloor: true }) Plant(x, top);
            }
            if (_rain.Count == 0) Open(data.id + "_spent", 1.4f);
        }
        void Plant(float x, float top)
        {
            var s = _spears.Find(o => o.left <= 0f); if (s == null) { s = new Spear { look = LevelDecor.Put(Level.I.transform, "icicle_stuck", Vector2.zero, 9) }; _spears.Add(s); }
            s.x = x; s.left = 5f; if (s.look) { s.look.enabled = true; s.look.transform.position = new Vector2(x, top); }
        }
        void Break(Spear s) { s.left = 0f; if (s.look) s.look.enabled = false; Fx.I?.Spawn("vfx_ice", new Vector2(s.x, FloorY + 0.6f), 0f, 1.2f, 1, 24); Sfx.I?.Play("shatter", 0.8f, x: s.x); }
        void Spears(float dt) { foreach (var s in _spears) if (s.left > 0f && (s.left -= dt) <= 0f) { s.left = 0.001f; Break(s); } }

        // ------------------------------------------------------------------ out of the block: three waves along the ice
        void StartStomp() { Wind("stomp-windup", data.id + "_out_rear", Windup(stomp)); _marks.Add(Telegraphs.I.Stripe(Field.xMin, body.pos.x - 1.2f, FloorY, null)); _marks.Add(Telegraphs.I.Stripe(body.pos.x + 1.2f, Field.xMax, FloorY, null)); }
        void Stomping(float dt)
        {
            if ((Stars.On("strict") || Tim.body.pos.y > FloorY + 1.2f) && _wave is 1 or 2 && (int)(_roarT / 0.85f) != (int)((_roarT + dt) / 0.85f)) Scatter();
            float was = _roarT; _roarT += dt;
            if (_wave == 0 || (int)(_roarT / 0.85f) != (int)(was / 0.85f)) { if (_wave >= 3) { if (_roarT > 0.85f * 3f + 0.9f) { ClearMarks(); Open(data.id + "_out_spent", 1.3f); } return; } _wave++; _hit = false; Fx.I?.Shake(0.6f, Vector2.down); Sfx.I?.Play("body_thud_heavy", 1f, 0.7f, x: body.pos.x); fx.Squash(1.15f, 0.85f); }
            foreach (var m in _marks) if (m != null) Telegraphs.I.Pulse(m, 0.75f);
            // each wave runs to the walls at 17 units a second; a jump clears it
            for (int w = 0; w < _wave; w++)
            {
                float d = 1.2f + (_roarT - w * 0.85f) * 17f;
                foreach (int s in new[] { -1, 1 })
                {
                    float x = body.pos.x + s * d; if (x < Field.xMin || x > Field.xMax) continue;
                    if ((int)(d / 1.1f) != (int)((d - 17f * dt) / 1.1f)) Fx.I?.Spawn("vfx_ice", new Vector2(x, FloorY + 0.2f), 0f, 0.7f, s, 24);
                    if (!Tim.Invulnerable && HitTim(new Rect(x - 0.5f, FloorY, 1f, 0.7f), stomp) != HitResult.Ignored) _hit = true;
                }
            }
            if (_wave >= 3 && _roarT > 0.85f * 2f + 1.6f) { ClearMarks(); Open(data.id + "_out_spent", 1.3f); }
        }

        // ------------------------------------------------------------------ he sits down and cries
        void StartSulk() { Wind("sulk-windup", data.id + "_out_sniff", Windup(sulk)); Mark(body.pos.x - 4f, body.pos.x + 4f, body.pos.y, Floor); }
        void Sulking()
        {
            Pulse(0.75f);
            if ((int)(stateT * 10f) != (int)((stateT - GameTime.Delta) * 10f)) { var e = Fx.I?.Spawn("vfx_drops", Center + new Vector2(Random.Range(-3.4f, 3.4f), -0.5f), 0f, 0.8f, 1, 24); if (e != null) e.velocity = new Vector2(0f, -3f); }
            if (!_hit && HitTim(new Rect(body.pos.x - 3.7f, body.pos.y, 7.4f, 1.1f), sulk) != HitResult.Ignored) _hit = true;
            if (stateT > 1.5f) Open(data.id + "_out_wipe", 2f);
        }

        void ClearRain() { foreach (var r in _rain) { Telegraphs.I?.Release(r.stripe); Telegraphs.I?.Release(r.column); } _rain.Clear(); }
        protected override void ClearMarks() { base.ClearMarks(); foreach (var m in _marks) if (m != null) Telegraphs.I?.Release(m); _marks.Clear(); if (stateName != "roar") ClearRain(); }
        protected override void OnDespawn() { base.OnDespawn(); ClearRain(); foreach (var s in _spears) if (s.look) s.look.enabled = false; _spears.Clear(); }
    }
}
