using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>A provision portion (warm gold with a glow): jumps out of the pop cloud, bounces once and flies to Tim.</summary>
    public class Provision
    {
        static readonly Stack<Provision> Free = new();
        static readonly List<Provision> Active = new();
        public static Sprite sprite, glowSprite;
        public static Material material;
        public static Transform root;
        public static int Created;
        public static int Collected;
        public static event System.Action OnCollected;

        GameObject _go;
        SpriteRenderer _sr, _glow;
        Vector2 _pos, _vel;
        float _t;
        bool _homing;
        int _bounces;

        public static void Prewarm(int n) { for (int i = 0; i < n; i++) Free.Push(Create()); }

        static Provision Create()
        {
            var p = new Provision();
            p._go = new GameObject("provision");
            if (root) p._go.transform.SetParent(root, false);
            var g = new GameObject("glow");
            g.transform.SetParent(p._go.transform, false);
            p._glow = g.AddComponent<SpriteRenderer>();
            p._glow.sprite = glowSprite; p._glow.sortingOrder = 34; p._glow.sharedMaterial = material;
            g.transform.localScale = Vector3.one * 2.2f;
            p._sr = p._go.AddComponent<SpriteRenderer>();
            p._sr.sprite = sprite; p._sr.sortingOrder = 35; p._sr.sharedMaterial = material;
            p._go.SetActive(false);
            Created++;
            return p;
        }

        public static void Spawn(Vector2 at)
        {
            var p = Free.Count > 0 ? Free.Pop() : Create();
            p._pos = at; p._t = 0f; p._homing = false; p._bounces = 0;
            p._vel = new Vector2(Random.Range(-1.5f, 1.5f), Random.Range(7f, 8.5f));
            p._go.SetActive(true);
            p._go.transform.position = at;
            Active.Add(p);
        }

        public static void TickAll(float dt)
        {
            var tim = Combat.Player;
            var f = FeelSettings.I;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var p = Active[i];
                p._t += dt;
                if (!p._homing)
                {
                    p._vel.y -= 26f * dt;
                    p._pos += p._vel * dt;
                    var floor = Arena.I.SurfaceBelow(p._pos.x, p._pos.y + 0.3f);
                    float fy = floor != null ? floor.Top + 0.2f : 0.2f;
                    if (p._pos.y < fy && p._vel.y < 0f)
                    {
                        p._pos.y = fy; p._vel.y *= -0.45f; p._vel.x *= 0.6f; p._bounces++;
                        if (p._bounces == 1) Sfx.I?.Play("provision_bounce", 0.35f);
                    }
                    if (p._t >= f.provisionHomingDelay && tim) p._homing = true;
                }
                else if (tim)
                {
                    var target = tim.Center + new Vector2(0, 0.3f);
                    var d = target - p._pos;
                    float speed = f.provisionSpeed * Mathf.Clamp01((p._t - f.provisionHomingDelay) * 3f + 0.3f);
                    p._vel = Vector2.Lerp(p._vel, d.normalized * speed, 1f - Mathf.Exp(-10f * dt));
                    p._pos += p._vel * dt;
                    if (d.sqrMagnitude < 0.25f)
                    {
                        Collect(p, i);
                        continue;
                    }
                }
                float pulse = 1f + 0.08f * Mathf.Sin(p._t * 14f);
                p._go.transform.position = p._pos;
                p._go.transform.localScale = new Vector3(0.75f * pulse, 0.75f / pulse, 1f);
            }
        }

        static void Collect(Provision p, int index)
        {
            Active.RemoveAt(index);
            p._go.SetActive(false);
            Free.Push(p);
            Collected++;
            Sfx.I?.Play("pickup", 0.45f);
            Combat.Player?.fx.Squash(1.12f, 0.92f);
            Combat.Player?.AddPortion();
            OnCollected?.Invoke();
            if (CombatLog.Enabled) CombatLog.Add("provision", "pickup");
        }

        public static int ActiveCount => Active.Count;

        public static void ClearAll()
        {
            for (int i = Active.Count - 1; i >= 0; i--) { Active[i]._go.SetActive(false); Free.Push(Active[i]); }
            Active.Clear();
        }

        public static void ResetStatics()
        {
            Free.Clear(); Active.Clear(); Created = 0; Collected = 0;
        }
    }
}
