using UnityEngine;

namespace Kitchen
{
    /// <summary>One of Tim's weapons (wiki design/weapons): its string, its answer, toss and plop, its special move and its own locomotion.</summary>
    [CreateAssetMenu(menuName = "Kitchen/Weapon")]
    public class WeaponData : ScriptableObject
    {
        public string id = "pan";
        [Tooltip("Tim's sheets for this weapon: prefix + the pan's name without tim_")] public string prefix = "tim_";
        public AttackData[] combo = new AttackData[3];
        public AttackData counter, toss, plop;
        public string special = "bong";          // "bong": the raised pan, "throw": the weapon flies out and comes back
        public AttackData throwing;
        public string Name => Loc.T($"weapon.{id}.name");
        public string Desc => Loc.T($"weapon.{id}.desc");
        public string Icon => "weapon_" + id;
    }
}
