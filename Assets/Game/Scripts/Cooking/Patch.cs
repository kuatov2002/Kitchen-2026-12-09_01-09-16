using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Something spilled or burning on the floor, or a cloud in the air: fire behind a roll, a fermenting cloud, caramel,
    /// broken jam. Tim's own work on enemies; jam and honey stick to everyone, Tim included (slower, never hurt).</summary>
    public class Patch
    {
        public enum Kind { Fire, Ferment, Caramel, Jam, Honey, Flour, Frost, Oil, Dough, Ice, Bagel }

        static readonly Stack<Patch> Free = new();
        public static readonly List<Patch> Active = new();
        public static Material material;
        public static Transform root;

        public Kind kind;
        public Vector2 pos;                 // middle of the bottom edge
        public float width, height, life, power;
        float _t, _tick;
        Effect _fx;
        GameObject _go; SpriteRenderer _sr;

        Rect Area => new(pos.x - width * 0.5f, pos.y - 0.1f, width, height);

        static readonly string[] Puddle = { null, null, "puddle_caramel", "puddle_jam", "puddle_honey", null, "puddle_frost", "puddle_oil", "puddle_dough", "puddle_ice", "puddle_dough" };

        public static Patch Put(Kind kind, Vector2 at, float width, float life, float power = 1f, float height = -1f)
        {
            // a fresh puddle on top of an old one only renews it: the floor never fills with layers
            foreach (var o in Active) if (o.kind == kind && Mathf.Abs(o.pos.x - at.x) < width * 0.35f && Mathf.Abs(o.pos.y - at.y) < 0.6f) { o._t = 0f; o.life = Mathf.Max(o.life, life); o.power = Mathf.Max(o.power, power); return o; }
            var p = Free.Count > 0 ? Free.Pop() : new Patch();
            if (kind == Kind.Fire && Water.At(at + new Vector2(0f, 0.3f)) != null) { Fx.I?.Spawn("vfx_steam", at + new Vector2(0f, 0.4f), 0f, 0.8f, 1, Fx.CloudOrder); life = 0.05f; }      // fire does not burn under water
            if (kind == Kind.Fire) { life *= DishEffects.FireTime; width *= Mathf.Sqrt(DishEffects.FireTime); }
            p.kind = kind; p.pos = at; p.width = width; p.life = life; p.power = power; p._t = 0f; p._tick = 0f;
            p.height = height > 0f ? height : kind is Kind.Ferment or Kind.Flour ? 1.8f : kind == Kind.Fire ? 0.9f : 0.35f;
            string sprite = Puddle[(int)kind];
            if (sprite != null)
            {
                if (!p._go)
                {
                    p._go = new GameObject("patch");
                    if (root) p._go.transform.SetParent(root, false);
                    p._sr = p._go.AddComponent<SpriteRenderer>(); p._sr.sharedMaterial = material; p._sr.sortingOrder = 5;
                }
                p._sr.sprite = Content.Spr(sprite);
                p._go.SetActive(true);
                p._go.transform.position = at + new Vector2(0f, 0.04f);
                float sw = p._sr.sprite ? p._sr.sprite.bounds.size.x : 1f;
                p._go.transform.localScale = new Vector3(width / sw, 1f, 1f);
            }
            else
            {
                string anim = kind == Kind.Fire ? "vfx_fire-floor" : kind == Kind.Ferment ? "vfx_ferment-cloud" : "vfx_flour-cloud";
                p._fx = Fx.I?.Spawn(anim, at + (kind == Kind.Fire ? Vector2.zero : new Vector2(0f, 0.2f)), 0, width / (kind == Kind.Fire ? 1.1f : 2.2f), Random.value < 0.5f ? 1 : -1, kind == Kind.Fire ? 22 : kind == Kind.Ferment ? 3 : 24);      // a fermenting cloud lies behind everyone: what warns must stay in sight
                if (p._fx != null) { if (kind is Kind.Ferment or Kind.Flour) p._fx.fx.tint = new Color(1f, 1f, 1f, kind == Kind.Flour ? 0.5f : 0.6f); p._fx.life = life + 0.3f; p._fx.fadeFrom = life - 0.2f; }
            }
            Active.Add(p);
            return p;
        }

        /// <summary>A fermented body goes off: the cloud hurts and infects whoever stands near. A chain never hits its own source.</summary>
        public static void Burst(Enemy source, Vector2 at, float power)
        {
            var under = Arena.I.SurfaceBelow(at.x, at.y + 0.2f);
            float wide = DishEffects.Has("starter") ? 1.33f : 1f; int infect = wide > 1f ? 2 : 1;
            Put(Kind.Ferment, new Vector2(at.x, under != null && at.y - under.Top < 2.5f ? under.Top : at.y - 0.8f), 3.4f * wide, 1.4f, power * 0.5f);
            Fx.I?.Shake(0.25f, Vector2.up);
            Sfx.I?.Play("ferment_pop", 0.95f, x: at.x);
            if (CombatLog.Enabled) CombatLog.Add("dish", "ferment_burst");
            float dmg = 10f * power * DishEffects.BurstMult;      // blue cheese doubles the damage, never the infection: a chain must not grow
            if (source && !source.dead) source.Scald(dmg);
            for (int i = Combat.Enemies.Count - 1; i >= 0; i--)
            {
                if (i >= Combat.Enemies.Count) continue;
                var e = Combat.Enemies[i];
                if (e == source || e.dead || !e.Targetable || (e.Center - at).sqrMagnitude > 2.3f * 2.3f * wide * wide) continue;
                e.TakeHit(new HitInfo { team = Team.Player, damage = dmg, point = e.Center, dir = e.Center.x >= at.x ? 1 : -1, knockDistance = 0.5f, knockTime = 0.15f, stun = 0.25f, power = 1, hitstopFrames = 2, source = "ferment" });
                if (!e.dead) { _ = e.status.CloudReady; e.status.AddFerment(infect, power * (wide > 1f ? Cookbook.Power("starter") : 1f)); }      // the cloud itself waits its half a second
            }
            DishEffects.Popped(at);
            if (DishEffects.Has("miso") && Combat.Player && (Combat.Player.Center - at).sqrMagnitude < 100f) Combat.Player.hp = Mathf.Min(Combat.Player.MaxHp, Combat.Player.hp + 2f * Cookbook.Power("miso"));
            if (DishEffects.Has("kimchi_bomb") && source && !source.dead) source.status.AddHeat(2);      // kimchi: the burst lights the one it came from; its flare swells the neighbours back (DishEffects.Flared)
        }

        public static void TickAll(float dt)
        {
            if (dt <= 0f) return;
            var tim = Combat.Player;
            if (tim) tim.Footing = 1f;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                if (i >= Active.Count) continue;
                var p = Active[i];
                p._t += dt; p._tick -= dt;
                if (p._sr && p._go.activeSelf) { var c = p._sr.color; c.a = Mathf.Clamp01((p.life - p._t) / 0.4f) * Mathf.Clamp01(p._t / 0.08f + 0.3f); p._sr.color = c; }
                if (p._t >= p.life) { Active.RemoveAt(i); p.Drop(); continue; }
                var area = p.Area;
                if (tim && tim.Grounded && (p.kind is Kind.Jam or Kind.Honey or Kind.Dough) && area.Overlaps(tim.Hurtbox)) tim.Footing = Mathf.Min(tim.Footing, p.kind == Kind.Jam ? 0.6f : 0.5f);
                if (p._tick > 0f) continue;
                p._tick = 0.25f;
                if (p.kind == Kind.Ferment && tim && area.Overlaps(tim.Hurtbox)) DishEffects.Sting(tim);
                for (int k = Combat.Enemies.Count - 1; k >= 0; k--)
                {
                    if (k >= Combat.Enemies.Count) continue;
                    var e = Combat.Enemies[k];
                    if (e.dead || !e.Targetable || !area.Overlaps(e.Hurtbox)) continue;
                    switch (p.kind)
                    {
                        case Kind.Fire: e.status.Burn(p.power, 2.5f); break;
                        case Kind.Ferment: if (e.status.CloudReady) e.status.AddFerment(1, Mathf.Max(0.5f, p.power)); break;       // every half a second: who stays in the cloud bursts
                        case Kind.Caramel: e.status.Caramelize(1f); break;
                        case Kind.Jam: e.status.Caramelize(1f, 0.6f); break;      // jam is caramel too: the sweet dishes take it
                        case Kind.Honey: if (e.data.id != "honey-slime") e.status.Slow(0.4f, 0.5f); break;
                        case Kind.Dough: if (e.data.id != "dough-toad") e.status.Slow(0.4f, 0.5f); break;
                        case Kind.Flour: e.status.Blinded(0.5f); break;
                        case Kind.Frost: e.status.Chill(p.power); break;
                        case Kind.Oil: e.status.Wetten(1f); break;
                        case Kind.Bagel: if (!e.IsBoss && !e.Stunned) { e.StunFor(p.power); p.life = 0f; Sfx.I?.Play("slime_land", 0.7f, 0.8f, x: e.body.pos.x); } break;      // the ring snaps shut on the first one and is gone
                    }
                }
            }
        }

        void Drop()
        {
            if (_fx != null && _fx.active) Fx.I?.Release(_fx);
            _fx = null;
            if (_go) _go.SetActive(false);
            Free.Push(this);
        }

        public static void ClearAll() { foreach (var p in Active) p.Drop(); Active.Clear(); if (Combat.Player) Combat.Player.Footing = 1f; }
        public static void ResetStatics() { Free.Clear(); Active.Clear(); }
    }
}
