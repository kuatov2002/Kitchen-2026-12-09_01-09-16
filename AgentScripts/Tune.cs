using UnityEditor;
using Kitchen;
public static class Tune
{
    static T L<T>(string p) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>("Assets/Game/Data/" + p + ".asset");
    // Round-1 tuning written into the data assets (values also live in the wiki).
    public static string Round1()
    {
        var f = L<FeelSettings>("FeelSettings");
        f.jumpRiseTime = 0.30f; f.fallGravityMult = 1.9f; f.shakeGain = 0.16f;
        EditorUtility.SetDirty(f);
        var mole = L<EnemyData>("Enemies/moss-mole"); mole.moveSpeed = 5.0f; EditorUtility.SetDirty(mole);
        var p3 = L<AttackData>("Attacks/pan-3"); p3.lungeDistance = 0.5f; EditorUtility.SetDirty(p3);
        AssetDatabase.SaveAssets();
        Kitchen.EditorTools.SfxSynth.WriteAll();
        return Kitchen.EditorTools.SceneBuilder.Build(false);
    }
}
