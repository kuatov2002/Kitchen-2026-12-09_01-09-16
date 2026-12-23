using UnityEngine;

namespace Kitchen
{
    /// <summary>A dish card: what it is called and says lives in the string table (dish.&lt;id&gt;.name / .desc), what it does in DishEffects.</summary>
    [CreateAssetMenu(menuName = "Kitchen/Dish")]
    public class DishData : ScriptableObject
    {
        public string id;
        public Cuisine cuisine;
        public DishSlot slot;
        public Sprite icon;
        [Tooltip("Numbers of the effect at rarity 1, level 1; the first one grows with rarity and level")] public float a, b, c;
        public bool starter;             // in the pool from the first run
        public string guest = "";         // who brings it to the tavern
        public bool fusion;              // needs dishes of both cuisines
        public Cuisine second;
        public bool signature;           // needs three dishes of the cuisine, the key one included
        public string key;               // the key dish of a signature
        public Flavor flavor;            // its taste: seasonings count them
        public bool seasoning;           // no slot, no cuisine: works once the run has enough of its flavor (need), offered at half of it
        public int need;
        public string sharpen = "";      // a sharpening: for this gadget ("toaster") or weapon style ("rolling_pin/marble"), offered while it is held
        public string Name => Loc.T($"dish.{id}.name");
    }
}
