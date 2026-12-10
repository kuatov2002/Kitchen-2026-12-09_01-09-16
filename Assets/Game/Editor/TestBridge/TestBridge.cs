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

        class Callbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }

            public void RunFinished(ITestResultAdaptor result)
            {
                if (!File.Exists(ResultPath + ".running")) return;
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
