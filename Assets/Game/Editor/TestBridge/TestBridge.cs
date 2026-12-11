using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace Kitchen.EditorTools
{
    /// <summary>Runs PlayMode tests through the Test Framework API and writes the results to Temp/kitchen_tests.txt
    /// (survives the play-mode domain reload). Used from the command line where the editor is unfocused.</summary>
    [InitializeOnLoad]
    public static class TestBridge
    {
        public const string ResultPath = "Temp/kitchen_tests.txt";

        static TestBridge()
        {
            ScriptableObject.CreateInstance<TestRunnerApi>().RegisterCallbacks(new Callbacks());
        }

        public static string RunPlayMode(string filter = null)
        {
            if (File.Exists(ResultPath)) File.Delete(ResultPath);
            File.WriteAllText(ResultPath + ".running", filter ?? "all");
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            var f = new Filter { testMode = TestMode.PlayMode };
            if (!string.IsNullOrEmpty(filter)) f.testNames = filter.Split(',');
            api.Execute(new ExecutionSettings(f) { runSynchronously = false });
            return "started";
        }

        class Callbacks : IErrorCallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }
            static bool _held;      // files edited meanwhile must not recompile under the run
            public void TestStarted(ITestAdaptor test) { if (!_held) { _held = true; AssetDatabase.DisallowAutoRefresh(); } }
            static void Free() { if (_held) { _held = false; AssetDatabase.AllowAutoRefresh(); } }
            public void OnError(string message) { Free(); File.WriteAllText(ResultPath, "RESULT broken off: " + message); File.Delete(ResultPath + ".running"); }
            public void TestFinished(ITestResultAdaptor result) { }

            public void RunFinished(ITestResultAdaptor result)
            {
                Free(); if (!File.Exists(ResultPath + ".running")) return;
                var sb = new StringBuilder();
                sb.AppendLine($"RESULT {result.TestStatus} passed={result.PassCount} failed={result.FailCount} skipped={result.SkipCount}");
                Walk(result, sb);
                File.WriteAllText(ResultPath, sb.ToString());
                File.Delete(ResultPath + ".running");
            }

            static void Walk(ITestResultAdaptor r, StringBuilder sb)
            {
                if (!r.HasChildren)
                {
                    sb.AppendLine($"{r.TestStatus}\t{r.Duration:0.00}s\t{r.FullName}\t{r.Message?.Replace("\n", " ")} @ {r.StackTrace?.Replace("\n", " | ")}");
                    return;
                }
                foreach (var c in r.Children) Walk(c, sb);
            }
        }
    }
}
