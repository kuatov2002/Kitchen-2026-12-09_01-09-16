using UnityEngine;

namespace Kitchen
{
    /// <summary>A style inside a weapon (wiki design/weapons): numbers bent one way and one rule of its own.</summary>
    [System.Serializable]
    public class WeaponAspect
    {
        public string id;                        // "iron"
        public float tempo = 1f, damage = 1f, knock = 1f, stun = 1f, reach = 1f;
        public string rule = "";                 // "slide", "crit", "long", "cola", "tonic"…
        public string Name(string weapon) => Loc.T($"aspect.{weapon}.{id}.name");
        public string Desc(string weapon) => Loc.T($"aspect.{weapon}.{id}.desc");
    }

    /// <summary>One of Tim's weapons (wiki design/weapons): its string, its answer, toss and plop, its special move and its own locomotion.</summary>
    [CreateAssetMenu(menuName = "Kitchen/Weapon")]
    public class WeaponData : ScriptableObject
    {
        public string id = "pan";
        [Tooltip("Tim's sheets for this weapon: prefix + the pan's name without tim_")] public string prefix = "tim_";
        public AttackData[] combo = new AttackData[3];
        public AttackData counter, toss, plop;
        public string special = "bong";          // "bong": the raised pan, "throw": the weapon flies out and comes back
        public AttackData throwing;              // the special's own blow: the flying cleaver, the jet, the rolling pin
        public AttackData stream;                // what pours out while the button is held: the pepper mill's cone
        public WeaponAspect[] aspects = System.Array.Empty<WeaponAspect>();
        public string Name => Loc.T($"weapon.{id}.name");
        public string Desc => Loc.T($"weapon.{id}.desc");
        public string Icon => "weapon_" + id;
    }
}
