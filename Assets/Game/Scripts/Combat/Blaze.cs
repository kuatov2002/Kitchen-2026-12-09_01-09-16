using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Fire on the floor that hurts Tim: the salamander's trail, an oven's breath, where a hen came down. It lies under a danger
    /// stripe for as long as it burns. No block helps against a burning floor: jump, roll or step aside.</summary>
    public class Blaze
    {
        static readonly List<Blaze> Active = new();
        static readonly Stack<Blaze> Free = new();

        public float x0, x1, top, height, life, damage; public bool beastsToo, cold;
        float _t; DangerShape _stripe; Solid _on;
        readonly List<Effect> _flames = new();
        readonly HashSet<int> _lit = new();

        public static Blaze Put(float x0, float x1, float top, float life, float damage, Solid on = null, float height = 0.75f, bool beastsToo = false, bool cold = false)
        {
            var b = Free.Count > 0 ? Free.Pop() : new Blaze();
            Telegraphs.Clip(ref x0, ref x1, on);
            b.x0 = x0; b.x1 = x1; b.top = top; b.life = life; b.damage = damage; b.height = height; b.beastsToo = beastsToo; b.cold = cold; b._t = 0f; b._on = on;
            b._stripe = Telegraphs.I?.Stripe(x0, x1, top, on);
            b.Flames();
            Active.Add(b);
            return b;
        }

        /// <summary>The trail grows behind whoever lays it.</summary>
        public void Grow(float a, float b)
        {
            Telegraphs.Clip(ref a, ref b, _on);
            x0 = Mathf.Min(x0, a); x1 = Mathf.Max(x1, b);
            if (_stripe != null) Telegraphs.I.Place(_stripe, new Rect(x0, top - 0.03f, x1 - x0, Telegraphs.I.stripeHeight), 26);
            Flames();
        }

        void Flames()
        {
            float big = height > 1f ? 2f : 1.25f, edge = Mathf.Min(0.45f * big, (x1 - x0) * 0.5f);
            for (float x = x0 + edge; x <= x1 - edge + 0.01f; x += 1f)
            {
                if (!_lit.Add(Mathf.FloorToInt(x))) continue;
                var f = Fx.I?.Spawn(cold ? "vfx_frost-floor" : "vfx_fire-floor", new Vector2(x, top), 0f, big, _lit.Count % 2 == 0 ? 1 : -1, 22);
                if (f != null) { f.life = 60f; _flames.Add(f); }
            }
        }

        public static void TickAll(float dt)
        {
            if (dt <= 0f) return;
            var tim = Combat.Player;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                if (i >= Active.Count) continue;
                var b = Active[i];
                b._t += dt;
                if (b._t >= b.life) { b.Drop(); Active.RemoveAt(i); Free.Push(b); continue; }
                // the hurting part is a little narrower than the stripe, as everywhere
                var r = new Rect(b.x0 + 0.2f, b.top, Mathf.Max(0.1f, b.x1 - b.x0 - 0.4f), b.height);
                if (tim && r.Overlaps(tim.Hurtbox) && (!b.cold || !tim.Invulnerable))
                {
                    var r0 = tim.TakeHit(new HitInfo { team = Team.Enemy, damage = b.damage, point = tim.body.pos, dir = -tim.facing, knockDistance = 0.4f, knockTime = 0.15f, hitstopFrames = 5, blockable = false, source = b.cold ? "frost" : "fire" });
                    if (b.cold && r0 != HitResult.Ignored) tim.Chill(2f);
                }
                if (!b.beastsToo) continue;
                foreach (var e in Combat.Enemies) if (!e.dead && !e.IsBoss && e.data.id != "oven-salamander" && r.Overlaps(e.Hurtbox)) { if (b.cold) e.status.Chill(Status.FrostMax); else e.status.Burn(8f, 1.5f); }
            }
        }

        void Drop()
        {
            if (_stripe != null) Telegraphs.I?.Release(_stripe);
            _stripe = null; _lit.Clear();
            foreach (var f in _flames) if (f.active) { f.life = f.t + 0.25f; f.fadeFrom = f.t; }
            _flames.Clear();
        }

        public static void ClearAll() { foreach (var b in Active) { b._stripe = null; b._flames.Clear(); b._lit.Clear(); Free.Push(b); } Active.Clear(); }
        public static int Count => Active.Count;
        public static IReadOnlyList<Blaze> All => Active;      // bots see the fire on the floor as a person does
        public static void ResetStatics() { Active.Clear(); Free.Clear(); }
    }
}
