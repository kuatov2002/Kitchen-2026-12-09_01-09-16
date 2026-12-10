using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Anglerfish (wiki entities/miner-anglerfish): lies under the floor with a light that looks like a portion sticking out. Whoever
    /// comes for it gets the jaws from below. Afterwards it crawls after Tim on its fins and snaps again.</summary>
    public class Angler : Beast
    {
        bool _hidden, _hit; float _snapX, _fakeX; SpriteRenderer _lure, _fake;
        public override bool Targetable => !dead && (!_hidden || stateName == "attack");
        public override bool Solid => !dead && !_hidden;
        protected override string RunAnim => data.id + "_crawl";
        protected override void OnInit()
        {
            base.OnInit(); _hidden = true; spriteRenderer.enabled = false;
            _lure = Lure(_lure); _fake = Lure(_fake); _fake.enabled = elite; _fakeX = body.pos.x + (Random.value < 0.5f ? -4f : 4f); _fakeX = Mathf.Clamp(_fakeX, zone.xMin + 1f, zone.xMax - 1f);
        }
        SpriteRenderer Lure(SpriteRenderer r)
        {
            if (!r) { var go = new GameObject("lure"); go.transform.SetParent(transform.parent, false); r = go.AddComponent<SpriteRenderer>(); r.sharedMaterial = spriteRenderer.sharedMaterial; r.sortingOrder = 16; r.sprite = Content.Spr("angler_lure"); }
            r.enabled = true; return r;
        }
        void Lures(bool on) { if (_lure) _lure.enabled = on; if (_fake) _fake.enabled = on && elite; }

        protected override void Live(float dt)
        {
            body.vel.x = 0f; spriteRenderer.enabled = false;
            // sways and blinks: a portion never does
            float b = Mathf.Sin(stateT * 2.4f); bool lit = Mathf.Repeat(stateT, 1.9f) > 0.12f;
            _lure.transform.position = body.pos + new Vector2(b * 0.12f, 0.45f + 0.05f * Mathf.Sin(stateT * 3.1f)); _lure.enabled = lit;
            if (elite) { _fake.transform.position = new Vector2(_fakeX - b * 0.12f, body.pos.y + 0.45f); _fake.enabled = lit; }
            if (!TimAlive || Mathf.Abs(TimDy) > 1.3f) return;
            float near = Mathf.Abs(TimDx), other = elite ? Mathf.Abs(Tim.body.pos.x - _fakeX) : 99f;
            if (Mathf.Min(near, other) > 1.8f || !Combat.CanStartWindup(this, WindupTime)) return;
            if (other < near) { (body.pos.x, _fakeX) = (_fakeX, body.pos.x); }      // garnished: it was under the other one all along
            Snap();
        }
        protected override void Notice() { }      // it never shows that it has noticed
        public override void Alert() { }

        void Snap()
        {
            _hit = false; _snapX = body.pos.x; Wind("windup", data.id + "_windup", WindupTime);
            spriteRenderer.enabled = !_hidden;
            Mark(_snapX - 1.3f, _snapX + 1.3f, body.pos.y, body.ground); column = Telegraphs.I?.Column(_snapX, 2f, body.pos.y, body.pos.y + 2.2f);
        }

        protected override void Chase(float dt)
        {
            FaceTim();
            if (ChangeLevel()) return;
            if (_cooldown <= 0f && body.grounded && Mathf.Abs(TimDx) < data.attackRange && Mathf.Abs(TimDy) < 1.4f && Combat.CanStartWindup(this, WindupTime)) { body.pos.x = Mathf.MoveTowards(body.pos.x, Tim.body.pos.x, 0.4f); Snap(); return; }
            WalkTo(Tim.body.pos.x, data.moveSpeed); Play(RunAnim, false);
        }

        protected override void Act(float dt)
        {
            body.vel.x = 0f;
            if (stateName == "windup")
            {
                float k = stateT / WindupTime; Pulse(k);
                if (_hidden) { _lure.enabled = true; _lure.transform.position = body.pos + new Vector2(Mathf.Sin(stateT * 60f) * 0.06f, 0.45f + 0.4f * k); if ((int)(stateT / 0.12f) != (int)((stateT - dt) / 0.12f)) Fx.I?.Spawn("vfx_dirt", body.pos + new Vector2(Random.Range(-0.9f, 0.9f), 0f), 0f, 0.6f, 1, 17); }
                else fx.hold = new Vector2(1.1f, 1f - 0.2f * k);
                if (stateT < WindupTime - 0.0005f) return;
                EndWindup(); fx.outline = 0f; fx.hold = Vector2.one; Lures(false); _hidden = false; spriteRenderer.enabled = true;
                SetState("attack"); Play(data.id + "_snap"); fx.Squash(0.75f, 1.4f); Fx.I?.Shake(0.3f, Vector2.up); Sfx.I?.Play("angler_snap", 1f, x: body.pos.x);
                for (int s = -1; s <= 1; s += 2) Fx.I?.Spawn("vfx_dirt", body.pos + new Vector2(s * 0.8f, 0f), 0f, 1.2f, s, 17);
                return;
            }
            if (!_hit && stateT < 0.14f && HitTim(new Rect(_snapX - 1.05f, body.pos.y, 2.1f, 1.9f), data.attack) != HitResult.Ignored) _hit = true;
            if (stateT >= 0.25f) Punish(data.id + "_open");
        }
        protected override void OnDespawn() { base.OnDespawn(); Lures(false); }
        protected override void OnInterrupted() { base.OnInterrupted(); Lures(false); _hidden = false; spriteRenderer.enabled = true; }
    }
}
