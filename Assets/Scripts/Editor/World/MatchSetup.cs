using Spellships.Combat;
using Spellships.Configs;
using Spellships.Match;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Spellships.Editor
{
    /// <summary>
    /// Authors the match wiring: the <see cref="MatchConfig"/> asset, a scene-placed "Match"
    /// NetworkObject carrying <see cref="MatchController"/>, and the Outpost prefab's
    /// despawn-on-death flag cleared so a destroyed base survives for the rematch. Re-runnable
    /// (find-or-create), like the other Spellships/Setup commands. Run after "Build World".
    /// </summary>
    public static class MatchSetup
    {
        private const string MatchConfigPath = "Assets/Configs/MatchConfig.asset";
        private const string OutpostPrefabPath = "Assets/Prefabs/Outpost.prefab";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";

        [MenuItem("Spellships/Setup/Build Match")]
        public static void BuildMatch()
        {
            if (!EnsureSampleSceneOpen())
            {
                return;
            }

            MatchConfig config = MakeMatchConfig();
            BuildMatchObject(config);
            ClearOutpostDespawnOnDeath();

            AssetDatabase.SaveAssets();
            Debug.Log("[match] Build Match complete.");
        }

        // The Match object is placed into the active scene, so make sure that's the playable
        // scene — running this from a stray scene silently wires the match into the wrong place.
        private static bool EnsureSampleSceneOpen()
        {
            if (SceneManager.GetActiveScene().path == ScenePath)
            {
                return true;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return false;
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            return true;
        }

        private static MatchConfig MakeMatchConfig()
        {
            MatchConfig config = AssetDatabase.LoadAssetAtPath<MatchConfig>(MatchConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<MatchConfig>();
                config.restartDelay = 6f;
                AssetDatabase.CreateAsset(config, MatchConfigPath);
            }

            return config;
        }

        private static void BuildMatchObject(MatchConfig config)
        {
            GameObject go = GameObject.Find("Match");
            if (go == null)
            {
                go = new GameObject("Match");
                Undo.RegisterCreatedObjectUndo(go, "Create Match");
            }

            if (go.GetComponent<NetworkObject>() == null)
            {
                go.AddComponent<NetworkObject>();
            }

            MatchController controller = go.GetComponent<MatchController>();
            if (controller == null)
            {
                controller = go.AddComponent<MatchController>();
            }

            var so = new SerializedObject(controller);
            so.FindProperty("config").objectReferenceValue = config;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(go.scene);
            EditorSceneManager.SaveOpenScenes();
        }

        // Bases must survive reaching zero health so the match can revive them on rematch; clear
        // the flag on the Outpost prefab's Health.
        private static void ClearOutpostDespawnOnDeath()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(OutpostPrefabPath);
            try
            {
                Health health = root.GetComponent<Health>();
                if (health == null)
                {
                    Debug.LogError("[match] Outpost prefab has no Health component.");
                    return;
                }

                var so = new SerializedObject(health);
                so.FindProperty("despawnOnDeath").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, OutpostPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
