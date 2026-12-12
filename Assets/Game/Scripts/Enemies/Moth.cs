using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Fur moth (wiki entities/fur-moth): a nuisance. Shakes frost down on Tim, or dives for his snack basket and carries it off; pop
    /// the moth and the basket comes back.</summary>
    public class Moth : Beast
    {
        float _x, _top, _bob, _fly; Solid _surf; bool _hit, _basket; int _shakes, _dir; SpriteRenderer _loot;
        protected override bool Falls => stunLeft > 0f;
        protected override string RunAnim => data.id + "_fly";
        public bool Carries => _basket;
        protected override void OnInit() { base.OnInit(); _basket = false; _shakes = 0; if (_loot) _loot.enabled = false; }
        protected override void Live(float dt) { body.vel = Vector2.zero; fx.hold = new Vector2(1f + 0.03f * Mathf.Sin(stateT * 9f), 1f); }
        protected override void Chase(float dt)
        {
            FaceTim(); _bob += dt;
            var to = new Vector2(Mathf.Clamp(Tim.body.pos.x, zone.xMin + 1f, zone.xMax - 1f) - body.pos.x, Mathf.Min(Tim.body.pos.y + 3f, zone.yMax - 1.4f) + 0.3f * Mathf.Sin(_bob * 4f) - body.pos.y);
            body.vel = Vector2.MoveTowards(body.vel, Vector2.ClampMagnitude(to * 2f, data.moveSpeed), 15f * dt);
            if (_cooldown > 0f || Mathf.Abs(to.x) > 1.5f || Mathf.Abs(to.y) > 1.2f || !Combat.CanStartWindup(this, WindupTime)) return;
            _hit = false;
            if (Tim.snacks > 0 && hp >= data.hp * 0.99f && Random.value < 0.5f)
            {
                // straight at the basket on his belt, from the side it is on
                _dir = facing; voiced = data.attack2; Wind("steal-windup", data.id + "_windup", Mathf.Max(EliteWindup, WindupTime)); _top = Tim.body.pos.y + 0.8f; _x = Tim.body.pos.x;
                stripe = Telegraphs.I?.Stripe(0f, 1f, _top, null); Line(); return;
            }
            Wind("windup", data.id + "_windup", WindupTime); Aim();
        }
        void Line() { float a = Mathf.Clamp(_x - 4f, zone.xMin, zone.xMax), b = Mathf.Clamp(_x + 4f, zone.xMin, zone.xMax); if (stripe != null) Telegraphs.I.Place(stripe, new Rect(a, _top - 0.11f, b - a, 0.22f), 26); }
        void Aim()
        {
            if (stripe != null && Committed) return;
            _x = Mathf.Clamp(Tim.body.pos.x, zone.xMin + 1f, zone.xMax - 1f); _surf = Tim.body.grounded && Tim.body.ground != null ? Tim.body.ground : Arena.I.SurfaceBelow(_x, Tim.body.pos.y + 0.1f); _top = _surf != null ? _surf.Top : Tim.body.pos.y;
            Mark(_x - 1.5f, _x + 1.5f, _top, _surf);
        }
        protected override void Act(float dt)
        {
            switch (stateName)
            {
                case "windup":
                    Aim(); Pulse(stateT / WindupTime); body.vel = new Vector2(Mathf.Clamp((_x - body.pos.x) * 6f, -5f, 5f), 0f);
                    if (stateT < WindupTime - 0.0005f) return;
                    EndWindup(); SetState("attack"); Play(data.id + "_shake"); body.vel = Vector2.zero; Sfx.I?.Play("moth_dust", 0.8f, x: body.pos.x);
                    for (int i = -1; i <= 1; i++) { var e = Fx.I?.Spawn("vfx_frost-dust", new Vector2(_x + i, body.pos.y), 0f, 1.1f, 1, 24); if (e != null) e.velocity = new Vector2(0f, -(body.pos.y - _top) / 0.45f); }
                    return;
                case "attack":
                    Pulse(1f);
                    if (!_hit && stateT > 0.2f && stateT < 0.5f && HitTim(new Rect(_x - 1.25f, _top, 2.5f, 1.8f), data.attack) is HitResult.Hit) _hit = true;
                    if (stateT < 0.55f) return;
                    if (elite && ++_shakes < 3 && TimAlive) { ClearMarks(); Wind("windup", data.id + "_windup", WindupTime); Aim(); return; }
                    _shakes = 0; Punish(data.id + "_cough"); return;
                case "steal-windup":
                    float w = Mathf.Max(EliteWindup, WindupTime); Pulse(stateT / w);
                    body.vel = new Vector2(Mathf.Clamp((_x - _dir * 3.6f - body.pos.x) * 7f, -9f, 9f), Mathf.Clamp((_top - body.pos.y) * 7f, -9f, 9f));
                    if (stateT < w - 0.0005f) return;
                    EndWindup(); SetState("steal"); Play(data.id + "_fly"); Sfx.I?.Play("hen_flap", 0.8f, 1.4f, x: body.pos.x); return;
                case "steal":
                    Pulse(1f); body.vel = new Vector2(_dir * 13f, 0f);
                    if (!_basket && Tim.snacks > 0 && !Tim.Invulnerable && Tim.state != Player.State.Bong && new Rect(body.pos.x - 0.5f, body.pos.y - 0.3f, 1f, 0.8f).Overlaps(Tim.Hurtbox)) { Tim.snacks--; _basket = true; Sfx.I?.Play("ui_refuse", 0.8f, 1.3f); Floaters.Show(Content.Spr("basket"), Tim.Center + new Vector2(0f, 1f)); ShowLoot(); }
                    if (stateT < 0.6f) return;
                    ClearMarks(); fx.outline = 0f; if (_basket) { SetState("flee"); _fly = 6f; } else Punish(data.id + "_cough"); return;
                case "flee":
                    _fly -= dt; body.vel = new Vector2((TimDx > 0f ? -1f : 1f) * 3.2f, Mathf.Sin(stateT * 3f) * 1.5f + (body.pos.y < _top + 3f ? 1.5f : 0f)); facing = body.vel.x > 0f ? 1 : -1; Play(RunAnim, false); ShowLoot();
                    if (_fly > 0f) return;
                    if (_loot) _loot.enabled = false; Fx.I?.Spawn("vfx_pop-cloud", Center, 0f, 0.6f, 1, Fx.CloudOrder); _basket = false; Die(new HitInfo { team = Team.Enemy, dir = 1f }); return;      // gone with the basket
            }
        }
        void ShowLoot() { if (!_loot) { var go = new GameObject("basket"); go.transform.SetParent(transform, false); _loot = go.AddComponent<SpriteRenderer>(); _loot.sprite = Content.Spr("basket"); _loot.sharedMaterial = spriteRenderer.sharedMaterial; _loot.sortingOrder = spriteRenderer.sortingOrder + 1; go.transform.localScale = Vector3.one * 0.7f; } _loot.enabled = true; _loot.transform.localPosition = new Vector3(0f, -0.45f, 0f); }
        public override HitResult TakeHit(in HitInfo h)
        {
            bool had = _basket; var r = base.TakeHit(h);
            if (had && r != HitResult.Ignored) { _basket = false; if (_loot) _loot.enabled = false; Tim.snacks++; Floaters.Show(Content.Spr("basket"), Center + new Vector2(0f, 0.6f)); Sfx.I?.Play("snack_done", 0.8f, 1.2f); }
            return r;
        }
        protected override void OnDespawn() { base.OnDespawn(); if (_loot) _loot.enabled = false; }
    }
}
