using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Spellships.Editor
{
    /// <summary>
    /// Headless build entry point, invoked from the command line via:
    ///   Unity.exe -batchmode -quit -projectPath . -executeMethod Spellships.Editor.BuildScript.Build
    /// (see Tools/build.ps1). Builds a StandaloneWindows64 player from the scenes enabled in
    /// Build Settings, writing to Build/. Exits non-zero on failure so CI/scripts can detect it.
    /// </summary>
    public static class BuildScript
    {
        private const string OutputDir = "Build";
        private const string OutputName = "Spellships.exe";

        public static void Build()
        {
            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled)
                .Select(s => s.path)
                .ToArray();

            if (scenes.Length == 0)
            {
                Fail("No enabled scenes in Build Settings — add at least one scene to build.");
                return;
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = $"{OutputDir}/{OutputName}",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"Build succeeded: {summary.totalSize} bytes at {options.locationPathName}");
                EditorApplication.Exit(0);
            }
            else
            {
                Fail($"Build failed with result '{summary.result}' ({summary.totalErrors} errors).");
            }
        }

        private static void Fail(string message)
        {
            Debug.LogError(message);
            // -quit on the command line would exit 0; force a non-zero code so scripts/CI catch it.
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
            else
            {
                throw new Exception(message);
            }
        }
    }
}
