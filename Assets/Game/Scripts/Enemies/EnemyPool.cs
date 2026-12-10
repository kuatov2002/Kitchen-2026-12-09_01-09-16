using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Kitchen
{
    /// <summary>Enemies of every species, pooled.</summary>
    public class EnemyPool : MonoBehaviour
    {
        public static EnemyPool I { get; private set; }
        public List<Enemy> templates = new();
        readonly Dictionary<string, List<Enemy>> _free = new();
        void Awake() { I = this; foreach (var t in templates) t.gameObject.SetActive(false); }
        void OnDestroy() { if (I == this) I = null; }

        public Enemy Take(EnemyData data)
        {
            if (!_free.TryGetValue(data.id, out var l)) _free[data.id] = l = new List<Enemy>();
            foreach (var e in l) if (!e.gameObject.activeSelf) { e.gameObject.SetActive(true); return e; }
            var t = templates.Find(x => x.data == data);
            if (!t) { Debug.LogError("[EnemyPool] no template for " + data.id); return null; }
            var c = Instantiate(t, transform);
            c.name = data.id + l.Count;
            c.gameObject.SetActive(true);
            l.Add(c);
            return c;
        }

        public void ClearAll() { for (int i = Combat.Ticking.Count - 1; i >= 0; i--) Combat.Ticking[i].ForceRemove(); Combat.Enemies.Clear(); Combat.Ticking.Clear(); }
    }
}
