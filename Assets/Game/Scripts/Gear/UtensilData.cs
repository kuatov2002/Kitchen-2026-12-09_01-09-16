using UnityEngine;

namespace Kitchen
{
    /// <summary>A kitchen gadget for one of Tim's two slots (wiki design/utensils): a trap, a turret or a grenade on a cooldown.</summary>
    [CreateAssetMenu(menuName = "Kitchen/Utensil")]
    public class UtensilData : ScriptableObject
    {
        public string id;
        public Sprite icon;
        public float cooldown = 10f;
        public float damage = 20f;
        public float time = 2f;
        public AttackData blow;          // for what flies and hits (the whisk)
        public bool starter;
        public string Name => Loc.T($"utensil.{id}.name");
        public string Desc => Loc.T($"utensil.{id}.desc");
    }
}
