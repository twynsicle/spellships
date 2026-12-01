using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Spellships.Editor
{
    /// <summary>
    /// Player builds of the enabled scenes to <c>Build/</c>: the headless entry point
    /// Tools/build.ps1 invokes via <c>-executeMethod Spellships.Editor.BuildScript.Build</c>,
    /// which exits the Editor it ran in on failure, and a development build from the open Editor
    /// (Spellships/Build Player), which never exits it.
    /// </summary>
    public static class BuildScript
    {
        private const string OutputDirectory = "Build";
        private const string OutputPath = OutputDirectory + "/Spellships.exe";

        public static void Build()
        {
            // -quit exits 0 on its own once this returns; a failure has to force a non-zero
            // code or scripts and CI read the run as a success.
            if (!BuildPlayer(BuildOptions.None))
            {
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// A development build from the open Editor, which stays open. The Editor is frozen
        /// while it builds, for minutes.
        /// </summary>
        [MenuItem("Spellships/Build Player")]
        public static void BuildDevelopmentPlayer() => BuildPlayer(BuildOptions.Development);

        // True when the build succeeded; a failure is logged as an error.
        private static bool BuildPlayer(BuildOptions buildOptions)
        {
            string[] scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray();

            if (scenes.Length == 0)
            {
                Debug.LogError("BuildScript: no scenes enabled in Build Settings. Add at least one scene before building.");
                return false;
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputPath,
                target = BuildTarget.StandaloneWindows64,
                options = buildOptions
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"BuildScript: build succeeded -> {OutputPath} ({summary.totalSize} bytes)");
                return true;
            }

            Debug.LogError($"BuildScript: build failed ({summary.result}) with {summary.totalErrors} error(s).");
            return false;
        }
    }
}
