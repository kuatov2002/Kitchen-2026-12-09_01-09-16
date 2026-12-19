using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>The Sundew matriarch (wiki entities/sundew-matriarch): rooted in the middle of her arena. Drips amber, sweeps the floor with a feeler,
    /// grows vines out of the edges, calls spiders, and in the end lunges to swallow Tim: one has to kick his way out.</summary>
    public class Sundew : Boss
    {
        public AttackData whip, vines, lunge; public EnemyData helper;
        protected override float[] PhaseAt => new[] { 2f / 3f, 1f / 3f };
        protected override bool Falls => true;
        readonly List<DangerShape> _marks = new(); readonly List<float> _aim = new(); readonly List<(Rect r, SpriteRenderer look, Solid solid, float left)> _grown = new(); readonly List<Rect> _ways = new();
        readonly Enemy[] _crew = new Enemy[2]; int _last = -1, _turn, _kicks; float _callAt, _to, _eat, _bite; bool _hit, _again;

        protected override void OnInit() { base.OnInit(); _last = -1; _turn = 0; _callAt = -99f; _eat = 0f; _crew[0] = _crew[1] = null; }
        protected override void Live(float dt) { body.vel.x = 0f; }
        protected override Vector4 OutlinePart(string state) => state switch { "whip-windup" or "vines-windup" => Part(0f, 0f, 1f, 0.28f), "drip-windup" => Part(0.2f, 0.62f, 1f, 1f), "lunge-windup" => Part(0f, 0.45f, 1f, 1f), _ => base.OutlinePart(state) };      // the feelers below, the head and the dew above
        protected override void PhaseBegan(int phase) { _turn = 0; _cooldown = 0.2f; }
        float FloorY => body.pos.y;
        Solid FloorSolid => Arena.I.SurfaceBelow(body.pos.x, FloorY + 0.1f, true);
        /// <summary>Her head sways over half the arena; the stalk and the head are all her.</summary>
        public override Rect Hurtbox { get { if (stateName is "bitten" || InPunish && _last == 3) return new Rect(Mathf.Min(body.pos.x, _to) - 0.8f, FloorY, Mathf.Abs(_to - body.pos.x) + 1.6f, 3f); var r = body.Rect; if (facing > 0) r.xMax += 2.4f; else r.xMin -= 2.4f; return r; } }

        protected override void Choose(float dt)
        {
            FaceTim(); body.vel.x = 0f; Play(IdleAnim, false); if (_cooldown > 0f) return; _turn++;
            if (Phase == 2 && GameTime.Now - _callAt > 16f && Crew() < 2) { _callAt = GameTime.Now; Call(); return; }
            int pick = Phase switch { 1 => _last == 0 ? 1 : 0, 2 => _turn % 2 == 0 ? 2 : _last == 0 ? 1 : 0, _ => _turn % 2 == 1 ? 3 : _last == 1 ? 2 : 1 };
            if (pick == 3 && Mathf.Abs(TimDx) < 2.4f) pick = 1;      // under her own leaves the head does not reach him: the feeler does
            _last = pick; _hit = false;
            switch (pick) { case 0: StartDrip(); break; case 1: StartWhip(facing); break; case 2: StartVines(); break; default: StartLunge(); break; }
        }

        int Crew() { int n = 0; foreach (var e in _crew) if (e && !e.dead && e.gameObject.activeSelf) n++; return n; }
        void Call()
        {
            Sfx.I?.Play("trap_snap", 1f, 0.7f, x: body.pos.x); Open(data.id + "_call", 0.6f);
            for (int i = 0; i < 2 && Crew() < 2; i++)
            {
                int slot = _crew[0] && !_crew[0].dead && _crew[0].gameObject.activeSelf ? 1 : 0; var e = EnemyPool.I.Take(helper); if (!e) return;
                e.zone = Field; e.beyond = 2.5f; e.elite = false; e.spawnId = -2; e.facing = 1; e.Init(new Vector2(slot == 0 ? Field.xMin + 3f : Field.xMax - 3f, FloorY + 0.1f)); e.Alert(); _crew[slot] = e; Fx.I?.Spawn("vfx_pop-cloud", e.Center, 0f, 0.8f, 1, Fx.CloudOrder);      // on their feet at once: under the roof at the edges they would wait for ever
            }
        }

        protected override void Act(float dt)
        {
            body.vel.x = 0f; Grown(dt); float k = stateT / Mathf.Max(0.01f, LastPlanned); bool ready = stateT >= LastPlanned - 0.0005f;
            switch (stateName)
            {
                case "drip-windup": foreach (var m in _marks) Telegraphs.I.Pulse(m, k); if (ready) Drip(); break;
                case "whip-windup": Pulse(k); if (ready) { EndWindup(); fx.outline = 0f; SetState("whip"); Play(data.id + "_whip"); Sfx.I?.Play("basilisk_tail", 1f, 1.2f, x: body.pos.x); } break;
                case "whip":
                    Pulse(1f); float x = body.pos.x + facing * (1.5f + stateT / 0.35f * Field.width * 0.5f);
                    if (!_hit && stateT < 0.36f && HitTim(new Rect(Mathf.Min(body.pos.x + facing * 1.2f, x), FloorY, Mathf.Abs(x - body.pos.x - facing * 1.2f), 0.65f), whip) != HitResult.Ignored) _hit = true;
                    if (stateT <= 0.4f) break;
                    if (Stars.On("strict") && !_again) { _again = true; _hit = false; ClearMarks(); StartWhip(-facing); break; }
                    _again = false; Open(data.id + "_spent", 1.2f); break;
                case "vines-windup": foreach (var m in _marks) Telegraphs.I.Pulse(m, k); if (ready) Grow(); break;
                case "lunge-windup": Pulse(k); if (!Committed) Aim(); if (ready) Lunge(); break;
                case "bitten": Digest(dt); break;
            }
        }
        protected override void Think(float dt) { if (stateName is "punish" or "react" or "chase") Grown(dt); base.Think(dt); }

        // ------------------------------------------------------------------ five drops of amber
        void StartDrip()
        {
            Wind("drip-windup", data.id + "_drip-windup", Windup(data.attack)); _aim.Clear();
            for (int i = 0; i < 5; i++) { float x = Mathf.Clamp(Tim.body.pos.x + (i - 2) * 2.9f + Random.Range(-0.3f, 0.3f), Field.xMin + 0.8f, Field.xMax - 0.8f); _aim.Add(x); var s = FloorSolid; _marks.Add(Telegraphs.I.Stripe(x - 0.8f, x + 0.8f, s != null ? s.Top : FloorY, s)); }
        }
        void Drip()
        {
            EndWindup(); fx.outline = 0f; const float g = 24f; var from = body.pos + new Vector2(facing * 1f, 4.6f);
            foreach (float x in _aim)
            {
                var s = FloorSolid; float top = s != null ? s.Top : FloorY, up = 6f, fly = up / g + Mathf.Sqrt(2f * Mathf.Max(0.1f, from.y + up * up / (2f * g) - top) / g);
                var p = Projectile.Lob(from, new Vector2((x - from.x) / fly, up), g, data.attack, this); p.Dress(Content.Spr("amber_drop"), 1.1f, at => { Patch.Put(Patch.Kind.Honey, new Vector2(at.x, top), 2f, 7f); Sfx.I?.Play("slime_land", 0.5f, 1.4f, x: at.x); }); p.Mark(new Vector2(x, top));
            }
            Sfx.I?.Play("web_spit", 1f, 0.7f, x: body.pos.x); ClearMarks();
            if (Phase == 2) { _last = 1; _hit = false; FaceTim(); StartWhip(facing); return; }      // in the second phase the feeler goes while the drops are still in the air
            Open(data.id + "_spent", 0.8f);
        }

        // ------------------------------------------------------------------ the feeler along the floor
        void StartWhip(int d) { facing = d; Wind("whip-windup", data.id + "_whip-windup", Windup(whip)); float a = body.pos.x + d * 1.2f, b = d > 0 ? Field.xMax : Field.xMin; Mark(Mathf.Min(a, b), Mathf.Max(a, b), FloorY, FloorSolid); }

        // ------------------------------------------------------------------ vines out of the edges: two from the roof, two from the walls, then one may stand on them
        void StartVines()
        {
            Wind("vines-windup", data.id + "_call", Windup(vines)); _ways.Clear(); float w = Field.width;
            float a = Mathf.Clamp(Tim.body.pos.x + Random.Range(-0.6f, 0.6f), Field.xMin + 1f, Field.xMax - 1f), b = a > Field.center.x ? a - w * 0.3f : a + w * 0.3f;
            foreach (float x in new[] { a, b }) { _ways.Add(new Rect(x - 0.6f, FloorY, 1.2f, Field.yMax - FloorY)); _marks.Add(Telegraphs.I.Column(x, 1.2f, FloorY, Field.yMax)); _marks.Add(Telegraphs.I.Stripe(x - 0.6f, x + 0.6f, FloorY, FloorSolid)); }
            foreach (int s in new[] { -1, 1 }) { float y = FloorY + (s < 0 ? 1.5f : 3.6f), x0 = s < 0 ? Field.xMin : body.pos.x + 2.6f, x1 = s < 0 ? body.pos.x - 2.6f : Field.xMax; _ways.Add(new Rect(x0, y - 0.35f, x1 - x0, 0.7f)); var m = Telegraphs.I.Stripe(x0, x1, y, null); Telegraphs.I.Place(m, new Rect(x0, y - 0.2f, x1 - x0, 0.4f), 26); _marks.Add(m); }
        }
        void Grow()
        {
            EndWindup(); fx.outline = 0f; ClearMarks(); Sfx.I?.Play("vines", 1f); Fx.I?.Shake(0.5f, Vector2.up); SetState("vines"); bool hit = false;
            foreach (var r in _ways)
            {
                if (!hit && HitTim(r, vines) != HitResult.Ignored) hit = true; bool flat = r.width > r.height;
                var look = LevelDecor.Put(Level.I.transform, "boss_vine", r.center, 8); if (look) { look.drawMode = SpriteDrawMode.Tiled; look.size = new Vector2(Mathf.Max(r.width, r.height), 0.9f); look.transform.position = r.center; if (!flat) look.transform.rotation = Quaternion.Euler(0f, 0f, 90f); }
                _grown.Add((r, look, flat ? Arena.I.Add(new Rect(r.x, r.yMax - 0.3f, r.width, 0.2f), true, false, "vine") : null, 4f));
            }
            Open(data.id + "_spent", 1.1f);
        }
        void Grown(float dt)
        {
            for (int i = _grown.Count - 1; i >= 0; i--)
            {
                var g = _grown[i]; g.left -= dt; if (g.look) g.look.color = new Color(1f, 1f, 1f, Mathf.Clamp01(g.left * 2f)); _grown[i] = g; if (g.left > 0f) continue;
                if (g.look) Object.Destroy(g.look.gameObject); if (g.solid != null) Arena.I.Remove(g.solid); _grown.RemoveAt(i);
            }
        }

        // ------------------------------------------------------------------ the lunge: miss and she is stuck, hit and he is lunch
        void StartLunge() { Wind("lunge-windup", data.id + "_lunge-windup", Windup(lunge)); Aim(); }
        void Aim() { FaceTim(); _to = Mathf.Clamp(body.pos.x + facing * Mathf.Clamp(Mathf.Abs(TimDx), 3.4f, 10f), Field.xMin + 1.5f, Field.xMax - 1.5f); Mark(_to - 1.5f, _to + 1.5f, FloorY, FloorSolid); if (column == null) column = Telegraphs.I?.Column(_to, 2.6f, FloorY, FloorY + 4f); else Telegraphs.I.Place(column, new Rect(_to - 1.3f, FloorY, 2.6f, 4f), 6); }
        void Lunge()
        {
            EndWindup(); fx.outline = 0f; ClearMarks(); Sfx.I?.Play("trap_snap", 1f, 0.6f, x: _to); Fx.I?.Shake(0.8f, Vector2.down); Fx.I?.Spawn("vfx_dust", new Vector2(_to, FloorY), 0f, 1.8f, facing, 18);
            if (HitTim(new Rect(_to - 1.3f, FloorY, 2.6f, 2.6f), lunge) == HitResult.Hit && Tim.state != Player.State.Dead) { SetState("bitten"); Play(data.id + "_eat"); _eat = 4f; _kicks = 6; _bite = 1f; Tim.ForceState(Player.State.Move); Sfx.I?.Play("gulp", 1f, 0.8f, x: _to); return; }
            Open(data.id + "_stuck", 2f); fx.hold = new Vector2(Mathf.Clamp(Mathf.Abs(_to - body.pos.x) / 4.5f, 0.8f, 2.2f), 1f);      // the neck stretches to where the mark was
        }
        void Digest(float dt)
        {
            _eat -= dt; _bite -= dt;
            if (Tim.state is Player.State.Attack or Player.State.Roll or Player.State.Throw) { _kicks--; fx.Squash(1.12f, 0.9f); Sfx.I?.Play("body_thud", 0.8f, 1f + 0.06f * (6 - _kicks), x: _to); Tim.ForceState(Player.State.Move); }
            if (_bite <= 0f && Tim.state != Player.State.Dead) { _bite = 1f; Tim.SetInvulnUntil(-99f); Tim.TakeHit(new HitInfo { team = Team.Enemy, damage = 5f, point = Tim.Center, dir = -facing, blockable = false, source = this, attack = lunge }); if (Tim.state != Player.State.Dead) Tim.ForceState(Player.State.Move); }
            if (_kicks > 0 && _eat > 0f && Tim.state != Player.State.Dead) { Tim.Held = true; Tim.Hidden = true; Tim.body.pos = new Vector2(_to, FloorY + 1.2f); Tim.body.vel = Vector2.zero; return; }
            Tim.Held = Tim.Hidden = false; if (Tim.state != Player.State.Dead) { Tim.body.vel = new Vector2(-facing * 7f, 11f); Tim.SetInvulnUntil(GameTime.Now + 0.8f); } Sfx.I?.Play("web_spit", 1f, 0.8f, x: _to); Open(data.id + "_dazed", 1.5f);
        }

        protected override void ClearMarks() { base.ClearMarks(); foreach (var m in _marks) if (m != null) Telegraphs.I?.Release(m); _marks.Clear(); }
        protected override void OnInterrupted() { base.OnInterrupted(); if (_eat > 0f && Tim) Tim.Held = Tim.Hidden = false; _eat = 0f; }
        protected override void OnDespawn() { base.OnDespawn(); for (int i = 0; i < _grown.Count; i++) { var g = _grown[i]; g.left = 0f; _grown[i] = g; } Grown(1f); foreach (var e in _crew) if (e && !e.dead && e.gameObject.activeSelf) e.Scald(9999f); }
    }
}
