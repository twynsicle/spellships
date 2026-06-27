using System.Collections.Generic;
using Spellships.Configs;
using UnityEditor;
using UnityEngine;

namespace Spellships.Editor
{
    /// <summary>
    /// Authors the session wiring that's safe to script: the <see cref="SessionConfig"/> asset and
    /// the build-settings scene list for the Lobby → Game → Results loop. Scene *composition*
    /// (creating Bootstrap/Lobby/Results, moving the NetworkManager into Bootstrap, renaming
    /// SampleScene → Game) is interactive Editor work. Re-runnable (find-or-create), like the other
    /// Spellships/Setup commands.
    /// </summary>
    public static class SessionSetup
    {
        private const string SessionConfigPath = "Assets/Configs/SessionConfig.asset";

        // Bootstrap must be index 0 (the only scene that auto-hosts); the rest are loaded by name.
        private static readonly string[] OrderedScenePaths =
        {
            "Assets/Scenes/Bootstrap.unity",
            "Assets/Scenes/Lobby.unity",
            "Assets/Scenes/Game.unity",
            "Assets/Scenes/Results.unity",
        };

        [MenuItem("Spellships/Setup/Build Session")]
        public static void BuildSession()
        {
            MakeSessionConfig();
            RegisterScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[session] Build Session complete.");
        }

        private static void MakeSessionConfig()
        {
            SessionConfig config = AssetDatabase.LoadAssetAtPath<SessionConfig>(SessionConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<SessionConfig>();
                AssetDatabase.CreateAsset(config, SessionConfigPath);
            }
        }

        // Put the loop's scenes first, in order, then keep any others already configured. Only
        // registers scenes that exist on disk, so this is safe to run before all four are authored.
        private static void RegisterScenes()
        {
            List<EditorBuildSettingsScene> ordered = new List<EditorBuildSettingsScene>();
            foreach (string path in OrderedScenePaths)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                {
                    ordered.Add(new EditorBuildSettingsScene(path, true));
                }
                else
                {
                    Debug.LogWarning(
                        $"[session] Scene not found, skipping: {path}. Create it in the Editor, then re-run Build Session.");
                }
            }

            foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
            {
                if (System.Array.IndexOf(OrderedScenePaths, existing.path) < 0)
                {
                    ordered.Add(existing);
                }
            }

            EditorBuildSettings.scenes = ordered.ToArray();
        }
    }
}
