using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Kitchen
{
    /// <summary>Tim's backpack: a bundle on his back that grows with the provision he carries.</summary>
    public class Backpack : MonoBehaviour
    {
        public Player tim; public SpriteRenderer sr;
        float _size;
        void LateUpdate()
        {
            bool on = Game.Run != null && tim.state != Player.State.Dead && tim.state != Player.State.Roll;
            sr.enabled = on && Game.Run.provision > 0;
            if (!sr.enabled) return;
            float want = Mathf.Lerp(0.45f, 1.25f, 1f - Mathf.Exp(-Game.Run.provision / 22f));
            if (want > _size + 0.005f) _size = Mathf.Min(want, _size + GameTime.RealDelta * 1.2f); else _size = Mathf.Lerp(_size, want, 0.2f);
            float bob = tim.Grounded && Mathf.Abs(tim.body.vel.x) > 0.5f ? 0.05f * Mathf.Abs(Mathf.Sin(GameTime.Now * 14f)) : 0f;
            sr.sortingOrder = tim.spriteRenderer.sortingOrder - 1;
            transform.position = tim.body.pos + new Vector2(-tim.facing * (0.34f + 0.12f * _size), 0.82f - 0.1f * _size + bob);
            transform.localScale = new Vector3(tim.facing * _size, _size, 1f);
            sr.color = new Color(1f, 1f, 1f, tim.fx != null ? tim.fx.alpha : 1f);
        }
    }
}
