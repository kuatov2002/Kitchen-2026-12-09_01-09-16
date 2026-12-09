using UnityEditor;
using Kitchen;
public static class Tune6
{
    // Responsiveness pass 2: data values that live in assets (code defaults only apply to new assets)
    public static string Apply()
    {
        var f = AssetDatabase.LoadAssetAtPath<FeelSettings>("Assets/Game/Data/FeelSettings.asset");
        f.hurtDuration = 0.22f; EditorUtility.SetDirty(f);
        var p3 = AssetDatabase.LoadAssetAtPath<AttackData>("Assets/Game/Data/Attacks/pan-3.asset");
        p3.activeMs = 100f; EditorUtility.SetDirty(p3);
        AssetDatabase.SaveAssets();
        Kitchen.EditorTools.SfxSynth.WriteAll();
        return Kitchen.EditorTools.SceneBuilder.Build(false);
    }
}
