using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>A bog toad's bubble: drifts after Tim, outlined like everything that hurts. Any blow or shot bursts it. Once it has caught him
    /// he hangs in it for a moment; a swing or a roll gets him out sooner.</summary>
    public class Bubble
    {
        public static readonly List<Bubble> Active = new(); static readonly Stack<Bubble> Free = new();
        public static Transform root; public static Material material;
        GameObject _go; SpriteFx _fx; Vector2 _pos, _vel; float _life, _t; AttackData _atk; Enemy _who; bool _holds;

        public static void Blow(Vector2 at, Vector2 vel, AttackData atk, Enemy who)
        {
            var b = Free.Count > 0 ? Free.Pop() : new Bubble();
            if (!b._go) { b._go = new GameObject("bubble"); if (root) b._go.transform.SetParent(root, false); var c = new GameObject("sprite"); c.transform.SetParent(b._go.transform, false); var sr = c.AddComponent<SpriteRenderer>(); sr.sprite = Content.Rim("bog_bubble"); sr.sharedMaterial = material; sr.sortingOrder = 36; b._fx = new SpriteFx(sr); }
            b._pos = at; b._vel = vel; b._atk = atk; b._who = who; b._life = 6f; b._t = Random.value * 5f; b._holds = false; b._fx.baseScale = 1f; b._fx.alpha = 1f; b._fx.outline = 1f; b._fx.outlineWidth = 0.075f * b._fx.renderer.sprite.pixelsPerUnit; b._go.SetActive(true);
            Active.Add(b);
        }

        void Pop() { Fx.I?.Spawn("vfx_drops", _pos, 0f, 1.1f, 1, 42); Sfx.I?.Play("pop", 0.6f, 1.3f, x: _pos.x); if (_holds && Combat.Player) Combat.Player.Held = false; _holds = false; _life = 0f; }

        /// <summary>The nearest free bubble to a point (bots read it as a person sees it).</summary>
        public static bool Nearest(Vector2 p, out Vector2 at, out Vector2 vel)
        {
            at = vel = default; float bd = 1e9f;
            foreach (var b in Active) if (b._life > 0f && !b._holds && (b._pos - p).sqrMagnitude < bd) { bd = (b._pos - p).sqrMagnitude; at = b._pos; vel = b._vel; }
            return bd < 1e9f;
        }

        public static bool Struck(Rect hb) { bool any = false; foreach (var b in Active) if (b._life > 0f && !b._holds && hb.Overlaps(new Rect(b._pos.x - 0.5f, b._pos.y - 0.5f, 1f, 1f))) { b.Pop(); any = true; } return any; }

        public static void TickAll(float dt)
        {
            if (dt <= 0f) return;
            var tim = Combat.Player;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                if (i >= Active.Count) continue;
                var b = Active[i]; b._life -= dt; b._t += dt;
                if (b._holds)
                {
                    b._pos = tim.Center; tim.body.vel = new Vector2(0f, 1.1f);
                    if (b._life <= 0f || tim.state is Player.State.Roll or Player.State.Attack or Player.State.Hurt or Player.State.Dead) b.Pop();
                }
                else if (b._life > 0f)
                {
                    var to = (tim.Center - b._pos).normalized * 2.2f;
                    b._vel = Vector2.MoveTowards(b._vel, to, 5f * dt); b._pos += b._vel * dt;
                    if (Arena.I.Blocked(b._pos) || b._who && !b._who.zone.Contains(b._pos)) b.Pop();      // it stays in its own room
                    else if (new Rect(b._pos.x - 0.35f, b._pos.y - 0.35f, 0.7f, 0.7f).Overlaps(tim.Hurtbox))
                    {
                        var r = tim.TakeHit(new HitInfo { team = Team.Enemy, damage = b._atk.damage, point = b._pos, dir = Mathf.Sign(b._vel.x), knockDistance = 0.05f, knockTime = 0.05f, hitstopFrames = 3, blockable = true, source = b._who, attack = b._atk });
                        if (r == HitResult.Hit && tim.state != Player.State.Dead) { b._holds = true; b._life = 1.2f; tim.Held = true; tim.ForceState(Player.State.Move); } else if (r != HitResult.Ignored) b.Pop();
                    }
                }
                if (b._life <= 0f) { if (b._holds) tim.Held = false; b._go.SetActive(false); Active.RemoveAt(i); Free.Push(b); continue; }
                b._go.transform.position = b._pos; b._fx.hold = new Vector2(1f + 0.06f * Mathf.Sin(b._t * 5f), 1f - 0.06f * Mathf.Sin(b._t * 5f)) * (b._holds ? 2.2f : 1f); b._fx.Tick();
            }
        }
        public static void ClearAll() { foreach (var b in Active) { b._go.SetActive(false); Free.Push(b); } Active.Clear(); if (Combat.Player) Combat.Player.Held = false; }
        public static void ResetStatics() { Active.Clear(); Free.Clear(); }
    }
}
