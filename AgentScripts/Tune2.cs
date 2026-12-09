using UnityEditor;
using Kitchen;
public static class Tune2
{
    static T L<T>(string p) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>("Assets/Game/Data/" + p + ".asset");
    public static string Round2()
    {
        var f = L<FeelSettings>("FeelSettings");
        f.hurtKnockDistance = 1.2f; f.hurtShake = 0.75f; f.plopDiveSpeed = 22f; f.killExtraHitstopFramesBusy = 2;
        EditorUtility.SetDirty(f);
        void A(string n, float shake, float lunge) { var a = L<AttackData>("Attacks/" + n); a.shake = shake; if (lunge > 0) a.lungeDistance = lunge; EditorUtility.SetDirty(a); }
        A("pan-1", 0.33f, 0.28f); A("pan-2", 0.36f, 0.32f); A("pan-3", 0.6f, 0.55f); A("plop", 0.45f, 0f);
        AssetDatabase.SaveAssets();
        Kitchen.EditorTools.SfxSynth.WriteAll();
        return Kitchen.EditorTools.SceneBuilder.Build(false);
    }
}
