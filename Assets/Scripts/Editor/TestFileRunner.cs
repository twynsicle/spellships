using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace Spellships.Editor
{
    /// <summary>
    /// Runs a whole test mode inside the open Editor and writes a plain-text summary to a
    /// results file, for callers outside the Editor that cannot hold a connection across the
    /// domain reloads a run causes.
    ///
    /// The file is the protocol: a lone "started" line means the run is in flight, a "passed="
    /// line means it finished, and no file means the run never started (a compile failure).
    ///
    /// Callbacks are registered from InitializeOnLoad because TestRunnerApi callbacks do not
    /// survive a domain reload, and a PlayMode run reloads the domain twice: registered only
    /// inside the menu handler, RunFinished would be dropped and the file would never appear.
    /// </summary>
    [InitializeOnLoad]
    public static class TestFileRunner
    {
        public const string EditModeResultPath = "Tools/results/editmode-editor.txt";
        public const string PlayModeResultPath = "Tools/results/playmode-editor.txt";

        // Records that the current run was started here and which file to write, so a run from
        // the Test Runner window leaves the results file alone. SessionState survives the domain
        // reloads a run causes; a static would not.
        private const string ArmedKey = "Spellships.TestFileRunner.armedPath";

        private const int SlowestReported = 10;

        private static readonly TestRunnerApi Api;

        static TestFileRunner()
        {
            Api = ScriptableObject.CreateInstance<TestRunnerApi>();
            Api.RegisterCallbacks(new FileWriter());
        }

        [MenuItem("Spellships/Run EditMode Tests (write results file)")]
        public static void RunEditMode() => Run(TestMode.EditMode, EditModeResultPath);

        [MenuItem("Spellships/Run PlayMode Tests (write results file)")]
        public static void RunPlayMode() => Run(TestMode.PlayMode, PlayModeResultPath);

        private static void Run(TestMode mode, string resultPath)
        {
            // A PlayMode run switches scenes, and a dirty open scene would raise the
            // save-confirmation modal there.
            EditorSceneGuard.Run(nameof(TestFileRunner), () =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(resultPath));
                if (File.Exists(resultPath))
                {
                    File.Delete(resultPath);
                }

                SessionState.SetString(ArmedKey, resultPath);
                Api.Execute(new ExecutionSettings(new Filter { testMode = mode }));
                Debug.Log($"[TestFileRunner] {mode} run started; results will land in {resultPath}");
            });
        }

        private sealed class FileWriter : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun)
            {
                string path = SessionState.GetString(ArmedKey, string.Empty);
                if (string.IsNullOrEmpty(path))
                {
                    return;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, "started\n");
            }

            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result) { }

            public void RunFinished(ITestResultAdaptor result)
            {
                string path = SessionState.GetString(ArmedKey, string.Empty);
                if (string.IsNullOrEmpty(path))
                {
                    return;
                }

                SessionState.SetString(ArmedKey, string.Empty);

                // The verdict is the first line: pollers read it to know the run is done.
                var summary = new StringBuilder();
                summary.AppendLine($"passed={result.PassCount} failed={result.FailCount} skipped={result.SkipCount}");
                AppendFailures(result, summary);
                AppendTimings(result, summary);
                File.WriteAllText(path, summary.ToString());
                Debug.Log($"[TestFileRunner] finished: passed={result.PassCount} failed={result.FailCount}");
            }

            // Test-body time only; the wall clock also includes the refresh and domain reload.
            private static void AppendTimings(ITestResultAdaptor result, StringBuilder summary)
            {
                var leaves = new List<ITestResultAdaptor>();
                CollectLeaves(result, leaves);
                leaves.Sort((a, b) => b.Duration.CompareTo(a.Duration));
                summary.AppendLine($"duration={result.Duration:0.0}s");
                for (int i = 0; i < leaves.Count && i < SlowestReported; i++)
                {
                    summary.AppendLine($"slow: {leaves[i].Duration:0.00}s {leaves[i].FullName}");
                }
            }

            private static void CollectLeaves(ITestResultAdaptor result, List<ITestResultAdaptor> leaves)
            {
                if (!result.HasChildren)
                {
                    leaves.Add(result);
                    return;
                }

                foreach (ITestResultAdaptor child in result.Children)
                {
                    CollectLeaves(child, leaves);
                }
            }

            private static void AppendFailures(ITestResultAdaptor result, StringBuilder summary)
            {
                if (!result.HasChildren)
                {
                    if (result.TestStatus == TestStatus.Failed)
                    {
                        summary.AppendLine($"FAIL: {result.FullName} :: {result.Message}");
                    }

                    return;
                }

                foreach (ITestResultAdaptor child in result.Children)
                {
                    AppendFailures(child, summary);
                }
            }
        }
    }
}
