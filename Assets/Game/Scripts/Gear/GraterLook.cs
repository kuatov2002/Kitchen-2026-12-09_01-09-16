using UnityEngine;

namespace Kitchen
{
    /// <summary>The grater in front of Tim while it shields him.</summary>
    public class GraterLook : MonoBehaviour
    {
        static GraterLook _i; SpriteRenderer _sr; Player _p; float _until;
        public static void Show(Player p, float time)
        {
            if (!_i) { var go = new GameObject("grater"); _i = go.AddComponent<GraterLook>(); _i._sr = go.AddComponent<SpriteRenderer>(); _i._sr.sharedMaterial = CombatWorld.I.spriteMaterial; _i._sr.sortingOrder = 22; }
            _i._sr.sprite = Content.Spr("gadget_grater"); _i._p = p; _i._until = GameTime.Now + time; _i.gameObject.SetActive(true); _i.LateUpdate();
        }
        void LateUpdate()
        {
            if (!_p || GameTime.Now >= _until || _p.GraterUntil < GameTime.Now) { gameObject.SetActive(false); return; }
            transform.position = _p.body.pos + new Vector2(_p.facing * 0.65f, 0.45f); transform.localScale = new Vector3(_p.facing, 1f, 1f);
            var c = _sr.color; c.a = _until - GameTime.Now < 0.6f && (int)(GameTime.Now * 12f) % 2 == 0 ? 0.5f : 1f; _sr.color = c;
        }
    }
}
