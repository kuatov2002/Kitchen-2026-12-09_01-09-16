using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>The Crab foreman (wiki entities/crab-foreman): rams behind its claw, slams it down, whistles for crayfish, brings the roof down,
    /// and in the end floods the arena and jumps from ledge to ledge.</summary>
    public class Crab : Boss
    {
        public AttackData slam, roof, leap;
        public EnemyData helper;
        protected override float[] PhaseAt => new[] { 2f / 3f, 1f / 3f };
        // behind the claw: nothing from the front gets through while it rams
        protected override bool Guarded => _ram && stateName is "ram-windup" or "ram" && Tim && (Tim.body.pos.x - body.pos.x) * facing > 0f;
        readonly List<DangerShape> _marks = new(); readonly List<float> _rocks = new();
        readonly Enemy[] _crew = new Enemy[2];
        bool _ram, _hit; int _last = -1, _turn, _rams; float _whistleAt, _to, _top, _t, _dur; Solid _ledge; Water _flood; float _wetT;

        protected override float Side => 3f;
        protected override void OnInit() { base.OnInit(); _last = -1; _turn = 0; _rams = 0; _whistleAt = -99f; _flood = null; _crew[0] = _crew[1] = null; }
        protected override void Live(float dt) { body.vel.x = 0f; }
        protected override Vector4 OutlinePart(string state) => state switch { "ram-windup" or "slam-windup" or "leap-windup" => Part(0.6f, 0.1f, 1f, 0.75f), "roof-windup" => Part(0f, 0.66f, 1f, 1f), "whistle" => Part(0.35f, 0.45f, 0.85f, 1f), _ => base.OutlinePart(state) };      // the claw, the claws raised, the whistle
        protected override void PhaseBegan(int phase) { _turn = phase == 2 ? 1 : 0; _cooldown = 0.2f; if (phase == 3) Flood(); }      // the second phase opens with the roof: its own attack first
        float FloorY => Level.I.Current.inner.yMin + 1f;
        Solid FloorSolid => Arena.I.SurfaceBelow(Field.center.x, FloorY + 0.1f, true);

        protected override void Choose(float dt)
        {
            FaceTim(); float adx = Mathf.Abs(TimDx);
            Wade(dt);
            if (_cooldown > 0f) { Approach(adx); return; }
            _turn++;
            if (Phase == 3) { if (_turn % 3 == 0 && adx < 5f && Mathf.Abs(TimDy) < 2f) StartSlam(); else StartLeap(); return; }
            if (Phase == 2)
            {
                if (GameTime.Now - _whistleAt > 14f && Crew() < 2) { _whistleAt = GameTime.Now; Wind("whistle", data.id + "_whistle", 1f); Sfx.I?.Play("crab_whistle", 0.9f, x: body.pos.x); return; }
                if (_turn % 2 == 0) { StartRoof(); return; }
            }
            int pick = adx < 5f ? 1 : 0; if (pick == _last) pick = 1 - pick; if (_rams >= 2) pick = 1; _last = pick;
            if (pick == 1 && adx < 6.5f) { _rams = 0; StartSlam(); }
            else if (_rams >= 2) { _turn--; WalkTo(Tim.body.pos.x, data.moveSpeed); Play(data.id + "_walk", false); }      // two rams in a row are enough: he walks up for the claw
            else { _rams++; StartRam(); }
        }

        void Approach(float adx) { bool go = adx > 4.5f && Phase < 3 && WalkTo(Tim.body.pos.x, data.moveSpeed); if (!go) body.vel.x = 0f; Play(data.id + (go ? "_walk" : "_idle"), false); }
        int Crew() { int n = 0; foreach (var e in _crew) if (e && !e.dead && e.gameObject.activeSelf) n++; return n; }

        protected override void Act(float dt)
        {
            Wade(dt);
            if (stateName != "ram") body.vel.x = 0f;
            float k = stateT / Mathf.Max(0.01f, LastPlanned);
            switch (stateName)
            {
                case "ram-windup": Pulse(k); if (stateT >= LastPlanned - 0.0005f) { EndWindup(); fx.outline = 0f; SetState("ram"); Play(data.id + "_ram"); Sfx.I?.Play("crab_ram", 1f, x: body.pos.x); } break;
                case "ram": Ram(); break;
                case "slam-windup": Pulse(k); if (stateT >= LastPlanned - 0.0005f) { EndWindup(); fx.outline = 0f; SetState("slam"); Play(data.id + "_claw-slam"); Slam(); } break;
                case "slam": if (stateT > 0.35f) Open(data.id + "_stuck", 1.3f); break;
                case "whistle": if (stateT >= LastPlanned - 0.0005f) { EndWindup(); fx.outline = 0f; Call(); Open(data.id + "_idle", 0.5f); } break;
                case "roof-windup": foreach (var m in _marks) Telegraphs.I.Pulse(m, k); if (stateT >= LastPlanned - 0.0005f) Roof(); break;
                case "leap-windup": Pulse(k); if (stateT >= LastPlanned - 0.0005f) Leap(); break;
                case "leap": Leaping(dt); break;
            }
        }

        // ------------------------------------------------------------------ the ram
        void StartRam()
        {
            _ram = true; _hit = false; FaceTim(); Wind("ram-windup", data.id + "_guard", Windup(data.attack));
            float end = facing > 0 ? Field.xMax : Field.xMin, a = body.pos.x + facing * 1.5f; Mark(Mathf.Min(a, end), Mathf.Max(a, end), body.pos.y, null);
        }

        void Ram()
        {
            Pulse(1f); body.vel.x = facing * 15f;
            if ((int)(stateT * 12f) != (int)((stateT - GameTime.Delta) * 12f)) Fx.I?.Spawn("vfx_dust", body.pos - new Vector2(facing * 1.5f, 0f), 0f, 1.1f, -facing, 18);
            if (!_hit && HitTim(new Rect(body.pos.x - 1.7f, body.pos.y, 3.4f, 2.2f), data.attack) != HitResult.Ignored) _hit = true;
            float half = Side + 0.1f; bool wall = body.wallDir == facing || (facing > 0 ? body.pos.x + half >= Field.xMax : body.pos.x - half <= Field.xMin);
            if (!wall && stateT < 2.5f) return;
            _ram = false; body.vel.x = 0f; Fx.I?.Shake(0.8f, new Vector2(facing, 0f)); Sfx.I?.Play("body_thud_heavy", 1f, 0.7f, x: body.pos.x); Fx.I?.Spawn("vfx_dirt", body.pos + new Vector2(facing * 1.6f, 1.5f), 0f, 1.6f, -facing, 24);
            if (Stars.On("strict")) { FaceTim(); StartSlam(); return; }
            Open(data.id + "_dazed", 1.8f);
        }

        // ------------------------------------------------------------------ the claw from above (the approved animation)
        void StartSlam()
        {
            _ram = _hit = false; FaceTim(); Wind("slam-windup", data.id + "_claw-up", Windup(slam));
            _to = body.pos.x + facing * 3.2f; Mark(_to - 1.7f, _to + 1.7f, body.pos.y, body.ground); column = Telegraphs.I?.Column(_to, 2.6f, body.pos.y, body.pos.y + 4f);
        }
        void Slam()
        {
            ClearMarks(); Fx.I?.Shake(0.7f, Vector2.down); Sfx.I?.Play("claw_slam", 1f, 0.7f, x: _to); TimeManager.I?.HitStop(3);
            for (int s = -1; s <= 1; s += 2) Fx.I?.Spawn("vfx_dust", new Vector2(_to + s * 1.3f, body.pos.y), 0f, 1.6f, s, 18);
            HitTim(new Rect(_to - 1.45f, body.pos.y, 2.9f, 2.6f), slam);
        }

        // ------------------------------------------------------------------ the whistle: can be cut short
        void Call()
        {
            for (int i = 0; i < 2 && Crew() < 2; i++)
            {
                int slot = _crew[0] && !_crew[0].dead && _crew[0].gameObject.activeSelf ? 1 : 0;
                var e = EnemyPool.I.Take(helper); if (!e) return;
                e.zone = Field; e.beyond = 2.5f; e.elite = false; e.spawnId = -1; e.facing = slot == 0 ? 1 : -1;
                e.Init(new Vector2(slot == 0 ? Field.xMin + 1.5f : Field.xMax - 1.5f, FloorY)); e.Alert(); _crew[slot] = e;
                Fx.I?.Spawn("vfx_dust", e.body.pos, 0f, 1.5f, 1, 18); Sfx.I?.Play("spawn", 0.6f, x: e.body.pos.x);
            }
        }
        public override HitResult TakeHit(in HitInfo h)
        {
            bool whistling = stateName == "whistle";
            var r = base.TakeHit(h);
            if (whistling && r == HitResult.Hit && h.power >= 1 && stateName == "whistle") { Interrupt(); Sfx.I?.Play("toad_deflate", 0.9f, 1.6f, x: body.pos.x); Open(data.id + "_dazed", 1.6f); }
            return r;
        }

        // ------------------------------------------------------------------ the roof
        void StartRoof()
        {
            Wind("roof-windup", data.id + "_claw-up", Windup(roof)); _rocks.Clear();
            // six stones across the arena; the gaps between them are as wide as Tim's step, one of them right beside him
            float w = Field.width / 6f, shift = Random.Range(-0.4f, 0.4f) * w * 0.5f;
            for (int i = 0; i < 6; i++)
            {
                float x = Mathf.Clamp(Field.xMin + w * (i + 0.5f) + shift, Field.xMin + 0.9f, Field.xMax - 0.9f); _rocks.Add(x);
                var s = Arena.I.SurfaceBelow(x, FloorY + 5f); float top = s != null ? s.Top : FloorY;
                _marks.Add(Telegraphs.I.Stripe(x - 1.1f, x + 1.1f, top, s)); _marks.Add(Telegraphs.I.Column(x, 1.8f, top, Field.yMax));
            }
        }
        void Roof()
        {
            EndWindup(); fx.outline = 0f; ClearMarks(); Play(data.id + "_claw-slam"); Fx.I?.Shake(1f, Vector2.down); Sfx.I?.Play("wall_fall", 1f, 0.8f); SetState("roof");
            bool hit = false;
            foreach (float x in _rocks)
            {
                var s = Arena.I.SurfaceBelow(x, FloorY + 5f); float top = s != null ? s.Top : FloorY;
                for (int i = 0; i < 3; i++) Fx.I?.Spawn("vfx_dirt", new Vector2(x + (i - 1) * 0.6f, top + 0.2f), 0f, 1.4f, i == 0 ? -1 : 1, 24);
                var e = Fx.I?.Spawn("vfx_rock", new Vector2(x, top + 0.5f), 0f, 1.3f, 1, 23); if (e != null) { e.life = 0.6f; e.fadeFrom = 0.4f; }
                if (!hit && HitTim(new Rect(x - 0.9f, top, 1.8f, 6f), roof) != HitResult.Ignored) hit = true;
            }
            Open(data.id + "_stuck", 1.4f);
        }

        // ------------------------------------------------------------------ the flood
        void Flood()
        {
            var i = Field; _flood = new Water(Level.I, Level.I.Current, 96050, new Rect(i.xMin, FloorY - 0.05f, i.width, 1.9f), 0f); Level.I.things.Add(_flood);
            Sfx.I?.Play("splash", 1f, 0.6f); Fx.I?.Shake(0.6f, Vector2.up);
        }
        /// <summary>Muddy water up to the waist: four points a second to whoever stays in it.</summary>
        void Wade(float dt)
        {
            if (_flood == null || !Tim || Water.At(Tim.body.pos + new Vector2(0f, 0.5f)) != _flood) { _wetT = 0f; Bite(0f); return; }
            _wetT += dt; Bite((_wetT - 0.35f) / 0.65f); if (_wetT < 1f) return;
            _wetT = 0f; Tim.TakeHit(new HitInfo { team = Team.Enemy, damage = 4f, point = Tim.body.pos, dir = -Tim.facing, knockDistance = 0.1f, knockTime = 0.05f, hitstopFrames = 3, blockable = false, source = "flood" });
        }

        DangerShape _surface;
        /// <summary>The top of the water glows before it bites: it is the water that hurts, not the Crab.</summary>
        void Bite(float k)
        {
            if (k <= 0f) { if (_surface != null) Telegraphs.I?.Release(_surface); _surface = null; return; }
            if (_surface == null) _surface = Telegraphs.I?.Stripe(Tim.body.pos.x - 1.6f, Tim.body.pos.x + 1.6f, FloorY + 1.5f, null);
            if (_surface != null) { Telegraphs.I.Place(_surface, new Rect(Tim.body.pos.x - 1.6f, FloorY + 1.45f, 3.2f, 0.22f), 27); Telegraphs.I.Pulse(_surface, k); }
        }

        void StartLeap()
        {
            _hit = false; FaceTim(); Wind("leap-windup", data.id + "_crouch", Windup(leap));
            _to = Mathf.Clamp(Tim.body.pos.x, Field.xMin + 2f, Field.xMax - 2f); _ledge = Tim.body.grounded && Tim.body.ground != null ? Tim.body.ground : Arena.I.SurfaceBelow(_to, Tim.body.pos.y + 0.1f);
            if (_ledge != null && _ledge.oneWay) _to = Mathf.Clamp(_to, _ledge.rect.xMin, _ledge.rect.xMax);
            _top = _ledge != null ? _ledge.Top : FloorY; Mark(_to - 1.9f, _to + 1.9f, _top, _ledge); column = Telegraphs.I?.Column(_to, 3f, _top, _top + 4f);
        }
        void Leap()
        {
            EndWindup(); fx.outline = 0f; SetState("leap"); Play(data.id + "_leap"); _t = 0f; _dur = 0.62f; const float g = 46f; float dy = _top - body.pos.y;
            body.vel = new Vector2((_to - body.pos.x) / _dur, (dy + 0.5f * g * _dur * _dur) / _dur + g / 120f); body.grounded = false; body.ignore = body.ground; body.ignoreTimer = 0.3f; Sfx.I?.Play("toad_hop", 1f, 0.6f, x: body.pos.x);
        }
        void Leaping(float dt)
        {
            _t += dt; Pulse(_t / _dur); body.vel.y -= (46f - 30f) * dt; body.vel.x = _t < _dur && dt > 0f ? (_to - body.pos.x) / Mathf.Max(dt, _dur - _t + dt) : 0f;
            if (body.vel.y < 0f && !_hit && body.pos.y < _top + 1f && HitTim(new Rect(_to - 1.6f, _top, 3.2f, 1.8f), leap) != HitResult.Ignored) _hit = true;
            if (!body.grounded || _t < 0.2f) return;
            body.vel = Vector2.zero; Fx.I?.Shake(0.7f, Vector2.down); Sfx.I?.Play("claw_slam", 0.9f, 0.6f, x: body.pos.x); fx.Squash(1.2f, 0.8f); Fx.I?.Spawn("vfx_drops", body.pos, 0f, 2.4f, 1, 26);
            Open(data.id + "_dazed", 1.3f);
        }

        protected override void ClearMarks() { base.ClearMarks(); foreach (var m in _marks) if (m != null) Telegraphs.I?.Release(m); _marks.Clear(); }
        protected override void OnInterrupted() { base.OnInterrupted(); _ram = false; }
        protected override void OnDespawn()
        {
            base.OnDespawn();
            Bite(0f); if (_flood != null) { _flood.Drain(); _flood = null; }
            foreach (var e in _crew) if (e && !e.dead && e.gameObject.activeSelf) e.Scald(9999f);      // without the foreman the crew gives up
        }
    }
}
