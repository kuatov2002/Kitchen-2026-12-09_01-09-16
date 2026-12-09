using UnityEditor;
using UnityEngine;
using Kitchen;
public static class Tune4
{
    static T L<T>(string p) where T : Object => AssetDatabase.LoadAssetAtPath<T>("Assets/Game/Data/" + p + ".asset");
    public static string Round4()
    {
        var f = L<FeelSettings>("FeelSettings"); f.rollBuffer = 0.25f; f.hurtShake = 1.0f; EditorUtility.SetDirty(f);
        var plop = L<AttackData>("Attacks/plop"); plop.hitboxSize = new Vector2(4.2f, 1.2f); EditorUtility.SetDirty(plop);
        var p3 = L<AttackData>("Attacks/pan-3"); p3.comboFromMs = 470f; EditorUtility.SetDirty(p3);
        var toad = L<EnemyData>("Enemies/spore-toad"); toad.hp = 64f; EditorUtility.SetDirty(toad);
        AssetDatabase.SaveAssets();
        return Kitchen.EditorTools.SceneBuilder.Build(false);
    }
}
