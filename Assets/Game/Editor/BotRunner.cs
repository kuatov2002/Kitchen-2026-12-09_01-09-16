using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Kitchen.EditorTools
{
    /// <summary>Runs a bot scenario in Play Mode and, if asked, records it with Unity Recorder:
    /// MP4 with sound, 60 fps, 1920x1080 (the 1280x720 review copy is made from it with ffmpeg).</summary>
    [InitializeOnLoad]
    public static class BotRunner
    {
        static RecorderController _rc;

        static BotRunner()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Poll;
        }

        public static string Run(string scenario, bool record, int seed = 1234, float maxSeconds = 30f)
        {
            if (EditorApplication.isPlaying) return "already playing";
            Directory.CreateDirectory("Temp");
            if (File.Exists(BotDirector.DonePath)) File.Delete(BotDirector.DonePath);
            if (File.Exists(BotDirector.RecStartPath)) File.Delete(BotDirector.RecStartPath);
            var cfg = new BotConfig { scenario = scenario, record = record, seed = seed, maxSeconds = maxSeconds };
            File.WriteAllText(BotDirector.ConfigPath, JsonUtility.ToJson(cfg));
            if (EditorSceneManager.GetActiveScene().path != SceneBuilder.ScenePath) EditorSceneManager.OpenScene(SceneBuilder.ScenePath);
            EditorApplication.isPlaying = true;
            return "started " + scenario;
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (s == PlayModeStateChange.EnteredPlayMode && File.Exists(BotDirector.ConfigPath))
            {
                var cfg = JsonUtility.FromJson<BotConfig>(File.ReadAllText(BotDirector.ConfigPath));
                if (cfg.record) StartRecording(cfg);
            }
            if (s == PlayModeStateChange.ExitingPlayMode) StopRecording();
            if (s == PlayModeStateChange.EnteredEditMode && File.Exists(BotDirector.DonePath))
            {
                if (File.Exists(BotDirector.ConfigPath)) File.Delete(BotDirector.ConfigPath);
                File.Delete(BotDirector.DonePath);
            }
        }

        static void Poll()
        {
            if (!EditorApplication.isPlaying || !File.Exists(BotDirector.DonePath) || !File.Exists(BotDirector.ConfigPath)) return;
            StopRecording();
            EditorApplication.isPlaying = false;
        }

        static void StartRecording(BotConfig cfg)
        {
            var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = cfg.scenario;
            movie.Enabled = true;
            movie.EncoderSettings = new CoreEncoderSettings
            {
                Codec = CoreEncoderSettings.OutputCodec.MP4,
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
            };
            movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1920, OutputHeight = 1080 };
            movie.AudioInputSettings.PreserveAudio = true;
            string dir = Path.GetFullPath(Path.Combine(cfg.outDir, cfg.scenario));
            Directory.CreateDirectory(dir);
            movie.OutputFile = Path.Combine(dir, cfg.scenario + "_1080").Replace('\\', '/');
            settings.AddRecorderSettings(movie);
            settings.SetRecordModeToManual();
            settings.FrameRate = 60f;
            settings.FrameRatePlayback = FrameRatePlayback.Constant;
            settings.CapFrameRate = true;
            _rc = new RecorderController(settings);
            _rc.PrepareRecording();
            _rc.StartRecording();
            File.WriteAllText(BotDirector.RecStartPath, Time.frameCount.ToString());
        }

        static void StopRecording()
        {
            if (_rc == null) return;
            if (_rc.IsRecording()) _rc.StopRecording();
            _rc = null;
        }

        public static string Status()
        {
            return $"playing={EditorApplication.isPlaying} config={File.Exists(BotDirector.ConfigPath)} done={File.Exists(BotDirector.DonePath)} recording={_rc != null && _rc.IsRecording()}";
        }
    }
}
