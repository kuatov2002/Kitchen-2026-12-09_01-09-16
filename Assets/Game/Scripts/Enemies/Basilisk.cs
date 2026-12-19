using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>The Oven Basilisk (wiki entities/oven-basilisk): a lizard with a bread oven for a shell. Spits fire and sweeps with its tail;
    /// shuts itself in the oven and heats the whole floor, so one hides behind a cart; then looks, and the look has to be rolled through.</summary>
    public class Basilisk : Boss
    {
        public AttackData tail, breath, gaze;
        protected override float[] PhaseAt => new[] { 2f / 3f, 1f / 3f };
        protected override bool Guarded => stateName is "hiding" or "heat" or "breath";
        readonly Cart[] _carts = new Cart[2];
        readonly List<DangerShape> _marks = new();
        readonly float[] _aim = new float[3]; readonly float[] _tops = new float[3]; readonly Solid[] _on = new Solid[3];
        int _last = -1, _same, _breaths, _sweepDir, _sweeps, _turn; float _beam; bool _hit;

        /// <summary>The head sticks out far before the trunk, and it is the first thing one hits.</summary>
        public override Rect Hurtbox { get { var r = body.Rect; if (Guarded) return r; float d = InPunish ? 1.8f : 1.2f; if (facing > 0) r.xMax += d; else r.xMin -= d; return r; } }

        protected override void OnInit() { base.OnInit(); _last = -1; _breaths = 0; _turn = 0; _carts[0] = _carts[1] = null; }
        protected override void Live(float dt) { body.vel.x = 0f; }
        protected override Vector4 OutlinePart(string state) => state switch { "tail-windup" => Part(0f, 0f, 0.45f, 0.6f), "spit-windup" or "gaze-windup" => Part(0.6f, 0.35f, 1f, 1f), _ => base.OutlinePart(state) };      // the tail, the throat and the eyes
        protected override void PhaseBegan(int phase) { _turn = 0; _cooldown = 0.2f; if (phase == 2) Carts(); }

        float FloorY => body.pos.y;
        Solid Floor => Arena.I.SurfaceBelow(body.pos.x, body.pos.y + 0.1f, true);

        // ------------------------------------------------------------------ what next
        protected override void Choose(float dt)
        {
            FaceTim();
            float adx = Mathf.Abs(TimDx);
            if (_cooldown > 0f) { Approach(adx); return; }
            if (Phase == 2 && _turn % 3 == 0) { _turn++; Hide(); return; }
            if (Phase == 3 && _turn % 2 == 0) { if (!ToSide()) return; _turn++; StartGaze(); return; }
            bool close = adx < 5.2f && TimDy < 2.2f;
            int pick = close ? 1 : 0;
            if (pick == _last && ++_same >= 2) pick = 1 - pick;      // never the same thing three times running
            if (pick == 1 && !close) { Approach(adx); if (stateT < 2.2f) return; pick = 0; }
            if (pick != _last) _same = 0;
            _last = pick; _turn++;
            if (pick == 0) StartSpit(); else StartTail();
        }

        void Approach(float adx)
        {
            bool walks = adx > 4.2f && WalkTo(Tim.body.pos.x, data.moveSpeed);
            if (!walks) body.vel.x = 0f;
            Play(data.id + (walks ? "_walk" : "_idle"), false);
        }

        protected override void Act(float dt)
        {
            body.vel.x = 0f;
            switch (stateName)
            {
                case "spit-windup": SpitWindup(); break;
                case "tail-windup": TailWindup(); break;
                case "attack": Tail(); break;
                case "to-side": Walking(); break;
                case "hiding": if (stateT > 0.4f && (stateT > 3f || !System.Array.Exists(_carts, c => c != null && c.Rolling))) Heat(); break;      // the cover is there before the fire
                case "heat": Heating(); break;
                case "breath": Breathing(); break;
                case "gaze-windup": GazeWindup(); break;
                case "gaze": Gaze(dt); break;
            }
        }

        // ------------------------------------------------------------------ three gobs of fire
        void StartSpit()
        {
            float w = Windup(data.attack);
            Wind("spit-windup", data.id + "_spit-windup", w);
            for (int i = 0; i < 3; i++) _marks.Add(null);
            Aim();
        }

        void Aim()
        {
            if (_marks.Count == 0 || _marks[0] != null && Committed) return;
            for (int i = 0; i < 3; i++)
            {
                float x = Mathf.Clamp(Tim.body.pos.x + (i == 0 ? 0f : i == 1 ? 3f : -3f), Field.xMin + 0.8f, Field.xMax - 0.8f);
                var s = i == 0 && Tim.body.grounded && Tim.body.ground != null ? Tim.body.ground : Arena.I.SurfaceBelow(x, Tim.body.pos.y + 0.1f) ?? Floor;
                _aim[i] = x; _on[i] = s; _tops[i] = s != null ? s.Top : FloorY;
                float a = x - 0.85f, b = x + 0.85f; Telegraphs.Clip(ref a, ref b, s);
                if (_marks[i] == null) _marks[i] = Telegraphs.I.Stripe(a, b, _tops[i], s);
                else Telegraphs.I.Place(_marks[i], new Rect(a, _tops[i] - 0.03f, b - a, Telegraphs.I.stripeHeight), 26);
            }
        }

        void SpitWindup()
        {
            float k = stateT / LastPlanned;
            FaceTim(); Aim(); foreach (var m in _marks) if (m != null) Telegraphs.I.Pulse(m, k);
            if (stateT < LastPlanned - 0.0005f) return;
            EndWindup(); fx.outline = 0f;
            const float g = 20f;
            var from = body.pos + new Vector2(facing * 2.6f, 2.2f);
            for (int i = 0; i < 3; i++)
            {
                float peak = Mathf.Max(from.y, _tops[i]) + 1.8f, up = Mathf.Sqrt(2f * g * (peak - from.y)), fly = up / g + Mathf.Sqrt(2f * (peak - _tops[i] - 0.1f) / g);
                var on = _on[i];
                var p = Projectile.Lob(from, new Vector2((_aim[i] - from.x) / fly, up), g, data.attack, this);
                p.Dress(Content.Spr("fire_gob"), 1.3f, at => { Blaze.Put(at.x - 0.8f, at.x + 0.8f, at.y, 0.9f, 8f, on); Fx.I?.Shake(0.15f, Vector2.down); Sfx.I?.Play("fire_land", 0.7f, x: at.x); }); p.Mark(new Vector2(_aim[i], _tops[i]));
            }
            Sfx.I?.Play("basilisk_spit", 0.9f, x: body.pos.x);
            ClearMarks(); fx.Squash(0.92f, 1.08f); if (Stars.On("strict")) { StartTail(); return; }      // the strict critic: spit and tail in one go
            SetState("punish"); Open(data.id + "_spit", 1f);
        }

        // ------------------------------------------------------------------ the tail along the floor
        void StartTail()
        {
            Wind("tail-windup", data.id + "_tail-windup", Windup(tail)); _hit = false; FaceTim();
            float a = body.pos.x + facing * 0.5f, b = body.pos.x + facing * 6f;
            Mark(Mathf.Min(a, b), Mathf.Max(a, b), FloorY, Floor);
        }

        void TailWindup()
        {
            Pulse(stateT / LastPlanned);
            if (stateT < LastPlanned - 0.0005f) return;
            EndWindup(); fx.outline = 0f; SetState("attack"); Play(data.id + "_tail");
            Sfx.I?.Play("basilisk_tail", 1f, x: body.pos.x);
        }

        void Tail()
        {
            Pulse(1f);
            // the tip runs out along the stripe in a tenth of a second and stays low: a jump clears it
            float reach = 5.7f * Mathf.Clamp01(stateT / 0.1f), a = body.pos.x, b = a + facing * reach;
            if (!_hit && stateT < 0.22f && HitTim(new Rect(Mathf.Min(a, b), body.pos.y, Mathf.Abs(b - a), 0.7f), tail) != HitResult.Ignored) _hit = true;
            if (stateT < 0.4f) return;
            Open(data.id + "_spent", 1.4f);
        }

        // ------------------------------------------------------------------ shut in the oven
        void Carts()
        {
            for (int i = 0; i < 2; i++)
            {
                if (_carts[i] != null && _carts[i].Stands) continue;
                int s = i == 0 ? -1 : 1; float edge = s < 0 ? Field.xMin - 1f : Field.xMax + 1f;
                _carts[i] = new Cart(Level.I, Level.I.Current, 96000 + i, edge, Field.center.x + s * Field.width * 0.27f, FloorY);
                Level.I.things.Add(_carts[i]);
            }
        }

        void Hide() { Carts(); SetState("hiding"); Play(data.id + "_hide"); _breaths = 0; Sfx.I?.Play("oven_shut", 0.9f, x: body.pos.x); fx.Squash(1.08f, 0.9f); }

        /// <summary>Stretches of floor the heat reaches: everything but the lee of the carts.</summary>
        IEnumerable<(float a, float b)> Hot()
        {
            float lo = Field.xMin, hi = Field.xMax, me = body.pos.x;
            foreach (int d in new[] { -1, 1 })
            {
                float end = d < 0 ? lo : hi; Cart cover = null;
                foreach (var c in _carts) if (c != null && c.Stands && (c.pos.x - me) * d > 1f && (cover == null || (c.pos.x - me) * d < (cover.pos.x - me) * d)) cover = c;
                if (cover == null) { yield return (Mathf.Min(me, end), Mathf.Max(me, end)); continue; }
                float near = cover.pos.x - d * 0.95f, far = cover.pos.x + d * 3.6f;
                yield return (Mathf.Min(me, near), Mathf.Max(me, near));
                if ((end - far) * d > 0.6f) yield return (Mathf.Min(far, end), Mathf.Max(far, end));
            }
        }

        /// <summary>The side shelves are a refuge for one breath: from the second on they are as hot as the floor.</summary>
        IEnumerable<Solid> Grates() { if (_breaths > 0) foreach (var s in Arena.I.solids) if (s.oneWay && !s.homeOnly && s.name is "shelf" or "plank" && Field.Contains(s.rect.center)) yield return s; }

        void Heat()
        {
            Wind("heat", data.id + "_closed", Windup(breath)); fx.outlineRect = Part(0.2f, 0.45f, 0.75f, 1f);      // the oven on his back, not the whole beast
            foreach (var (a, b) in Hot()) _marks.Add(Telegraphs.I.Stripe(a, b, FloorY, null));
            foreach (var s in Grates()) _marks.Add(Telegraphs.I.Stripe(s.rect.xMin, s.rect.xMax, s.Top, s));
        }

        void Heating()
        {
            float k = stateT / LastPlanned;
            foreach (var m in _marks) Telegraphs.I.Pulse(m, k);
            fx.hold = new Vector2(1f + 0.03f * Mathf.Sin(stateT * 40f) * k, 1f + 0.04f * k);
            if ((int)(stateT * 8f) != (int)((stateT - GameTime.Delta) * 8f)) Fx.I?.Spawn("vfx_steam", body.pos + new Vector2(-facing * 1.2f, 4.6f), 0f, 1.2f, 1, Fx.CloudOrder);
            if (stateT < LastPlanned - 0.0005f) return;
            EndWindup(); fx.outline = 0f; fx.hold = Vector2.one;
            var hot = new List<(float a, float b)>(Hot());
            ClearMarks();
            foreach (var (a, b) in hot) Blaze.Put(a, b, FloorY, 0.6f, breath.damage, null, 1.1f, true);
            foreach (var s in Grates()) Blaze.Put(s.rect.xMin, s.rect.xMax, s.Top, 0.6f, breath.damage, s, 1.1f, true);
            foreach (var c in _carts) if (c != null && c.Stands) c.Scorch();
            SetState("breath"); Play(data.id + "_breath"); fx.Squash(1.12f, 0.92f);
            Sfx.I?.Play("basilisk_breath", 1f, x: body.pos.x); Fx.I?.Shake(0.5f, Vector2.right); Fx.I?.Rumble(0.4f, 0.6f, 0.4f);
        }

        void Breathing()
        {
            if (stateT < 1.1f) return;
            if (++_breaths < 2) { Heat(); return; }
            // out of breath: the longest opening of the fight
            Open(data.id + "_peek", 3f); Sfx.I?.Play("basilisk_pant", 0.8f, x: body.pos.x);
        }

        // ------------------------------------------------------------------ the look
        bool ToSide()
        {
            // from a wall, so the look crosses the whole arena
            _sweepDir = body.pos.x < Field.center.x ? 1 : -1;
            if (Mathf.Abs(body.pos.x - (_sweepDir > 0 ? Field.xMin : Field.xMax)) < 4.5f) return true;
            SetState("to-side"); Play(data.id + "_walk");
            return false;
        }

        void Walking()
        {
            facing = -_sweepDir;
            body.vel.x = facing * data.moveSpeed * 1.7f;
            if (stateT < 4f && body.wallDir == 0 && Mathf.Abs(body.pos.x - (_sweepDir > 0 ? Field.xMin : Field.xMax)) > 4.2f) return;
            facing = _sweepDir; _turn++; StartGaze();
        }

        void StartGaze()
        {
            facing = _sweepDir; _sweeps = hp < MaxHp * 0.16f ? 2 : 1;
            Wind("gaze-windup", data.id + "_gaze-windup", Windup(gaze));
            _marks.Add(Telegraphs.I.Stripe(body.pos.x - 2.8f, body.pos.x + 2.8f, FloorY, Floor));      // the shell is red-hot while he looks: nobody sits it out under his belly
            PlaceBeam(body.pos.x + facing * 0.4f);      // from under his own belly: nobody sits the look out there
        }

        void PlaceBeam(float x)
        {
            _beam = x; float y = FloorY, h = Field.yMax - y;
            if (column == null) column = Telegraphs.I?.Column(x, 1.1f, y, y + h);
            else Telegraphs.I.Place(column, new Rect(x - 0.55f, y, 1.1f, h), 27);
        }

        void GazeWindup()
        {
            Pulse(stateT / LastPlanned); foreach (var m in _marks) if (m != null) Telegraphs.I.Pulse(m, stateT / LastPlanned);
            if (stateT < LastPlanned - 0.0005f) return;
            foreach (var m in _marks) if (m != null) Telegraphs.I.Release(m); _marks.Clear(); Blaze.Put(body.pos.x - 2.8f, body.pos.x + 2.8f, FloorY, 2.4f, 10f, Floor);
            EndWindup(); _hit = false; SetState("gaze"); Play(data.id + "_gaze"); Sfx.I?.Play("basilisk_gaze", 1f, x: body.pos.x);
        }

        void Gaze(float dt)
        {
            fx.outline = 1f;
            PlaceBeam(_beam + _sweepDir * 8.5f * dt); Pulse(0.7f);
            if (!_hit && HitTim(new Rect(_beam - 0.4f, FloorY, 0.8f, Field.height), gaze) != HitResult.Ignored && !Tim.Invulnerable) _hit = true;
            bool end = _sweepDir > 0 ? _beam > Field.xMax - 0.5f : _beam < Field.xMin + 0.5f;
            if (!end) return;
            if (--_sweeps > 0) { _sweepDir = -_sweepDir; _hit = false; Sfx.I?.Play("basilisk_gaze", 0.9f, 1.15f, x: body.pos.x); return; }
            Open(data.id + "_spent", 1.3f);
        }

        // ------------------------------------------------------------------ tidy
        protected override void ClearMarks()
        {
            base.ClearMarks();
            foreach (var m in _marks) if (m != null) Telegraphs.I?.Release(m);
            _marks.Clear();
        }
    }
}
