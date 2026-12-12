using UnityEditor;
public static class BuildPlaytest
{
    // Release (non-development) Windows build for the agent playtest stand (Tools/playtest): run with -batchmode -playtest ...
    // Response and smoothness are judged in what the player gets, so the stand plays the release code.
    public static string Run()
    {
        if (System.IO.Directory.Exists("Builds/Playtest")) System.IO.Directory.Delete("Builds/Playtest", true);
        var o = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Game.unity" },
            locationPathName = "Builds/Playtest/Kitchen.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        var s = BuildPipeline.BuildPlayer(o).summary;
        return $"{s.result} errors={s.totalErrors} warnings={s.totalWarnings} time={s.totalTime.TotalSeconds:0}s";
    }
}
