using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>A mouse in a saucepan (wiki world/glutton-king-kitchen): the first blow knocks the pan off, the second pops the mouse. A plop does both.</summary>
    public class TinMouse : Mouse
    {
        SpriteRenderer _pan; bool _on;
        protected override void OnInit()
        {
            base.OnInit(); _on = true;
            if (!_pan) { var go = new GameObject("pan"); go.transform.SetParent(transform, false); _pan = go.AddComponent<SpriteRenderer>(); _pan.sprite = Content.Spr("mouse_pot"); _pan.sharedMaterial = spriteRenderer.sharedMaterial; _pan.sortingOrder = spriteRenderer.sortingOrder + 1; }
            _pan.enabled = true;
        }
        void LateUpdate() { if (_pan && _pan.enabled) { _pan.transform.position = (Vector3)(body.pos + fx.offset + new Vector2(facing * 0.22f, 0.5f)); _pan.transform.localScale = new Vector3(facing, 1f, 1f); } }
        public override HitResult TakeHit(in HitInfo h)
        {
            if (!_on || h.power >= 2 || dead) { Off(); return base.TakeHit(h); }
            Off(); Sfx.I?.Play("armor_clank", 1f, 1.4f, x: body.pos.x); fx.Squash(0.8f, 1.2f); StartKnock(h.dir, 0.6f, 0.14f); hitstunLeft = 0.35f; Interrupt(); Play(data.id + "_hurt");
            return HitResult.Hit;
        }
        public override void Scald(float dmg) { if (_on) { Off(); return; } base.Scald(dmg); }
        void Off() { if (!_on) return; _on = false; if (_pan) _pan.enabled = false; var e = Fx.I?.Spawn("vfx_pop-cloud", body.pos + new Vector2(0f, 0.6f), 0f, 0.4f, 1, Fx.CloudOrder); if (e != null) e.velocity = new Vector2(-facing * 2f, 4f); }
        protected override void OnDespawn() { base.OnDespawn(); if (_pan) _pan.enabled = false; }
    }
}
