using System.Collections.Generic;
using Spellships.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Spellships.Editor
{
    /// <summary>
    /// Scatters a band of cold, low ground mist around the shores as a handful of broad
    /// <see cref="LocalVolumetricFog"/> banks, parented under one <c>ShoreMist</c> object
    /// (rebuilt each run). Like <see cref="TerrainBaker"/> and <see cref="DecorationScatter"/>
    /// it's an edit-time, deterministic, re-runnable bake driven by the authored
    /// <see cref="MapLayout"/>.
    ///
    /// Each bank is centred on a land point (well inland of the water) and made wide and low:
    /// its soft horizontal edges spill out to the surrounding shores, and because it is kept
    /// shallow and seated near the waterline, the mist only shows where the terrain dips low —
    /// hugging the banks and the water's edge, fading out over the higher plateau interiors. A
    /// few large land-centred banks read as natural drifting mist far better than many small
    /// puffs, and need far fewer volumes (HDRP caps simultaneous local fog volumes at 64).
    ///
    /// The banks render only while volumetric fog is enabled on the scene's Sky and Fog volume
    /// (see SnowMoodVolume). Kept shallow on purpose: a tall low-lying fog viewed along the
    /// channel at a grazing angle accumulates into a wall that hides the water.
    /// </summary>
    public static class MistScatter
    {
        private const string MapAssetPath = "Assets/Configs/MapLayout.asset";
        private const int Seed = 2024;
        private const int MaxBanks = 18;

        // Coarse grid (m) the land is scanned on for bank centres.
        private const float Spacing = 30f;

        // Bank centres sit solidly inland (signed distance from water, m) so the bank is land-
        // centred and only its wide edges reach the shore.
        private const float CenterNear = 10f;
        private const float CenterFar = 80f;

        // Bank geometry/feel. Wide and shallow, seated low near the waterline, denser than a
        // faint haze; broad soft fades let the edges spill onto the water and dissolve naturally.
        private const float BankHeight = 2.5f;
        private const float BankSeatY = 0.8f;
        private static readonly Color MistColor = new Color(0.86f, 0.90f, 0.96f);

        [MenuItem("Spellships/Scatter Shore Mist")]
        public static void Scatter()
        {
            MapLayout map = AssetDatabase.LoadAssetAtPath<MapLayout>(MapAssetPath);
            if (map == null)
            {
                Debug.LogError($"MistScatter: no MapLayout at {MapAssetPath}.");
                return;
            }

            var field = new ChannelField(map);
            var rng = new System.Random(Seed);

            GameObject root = GameObject.Find("ShoreMist");
            if (root == null)
            {
                root = new GameObject("ShoreMist");
                Undo.RegisterCreatedObjectUndo(root, "Create ShoreMist");
            }
            else
            {
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
                }
            }

            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            float originX = map.worldCenter.x - map.worldSize.x * 0.5f;
            float originZ = map.worldCenter.y - map.worldSize.y * 0.5f;
            int nx = Mathf.FloorToInt(map.worldSize.x / Spacing);
            int nz = Mathf.FloorToInt(map.worldSize.y / Spacing);

            var sites = new List<Vector2>();
            for (int j = 0; j < nz; j++)
            {
                for (int i = 0; i < nx; i++)
                {
                    float x = originX + (i + 0.5f) * Spacing;
                    float z = originZ + (j + 0.5f) * Spacing;
                    float d = field.Sample(new Vector2(x, z), out _);

                    // Land-centred, broken into broad patches by a low-frequency noise field.
                    bool land = d >= CenterNear && d < CenterFar &&
                                Mathf.PerlinNoise(x * 0.022f + 13f, z * 0.022f + 7f) > 0.42f;
                    if (land)
                    {
                        sites.Add(new Vector2(x, z));
                    }
                }
            }

            // Shuffle then cap, so dropping the overflow leaves an even spread, not one end.
            for (int k = sites.Count - 1; k > 0; k--)
            {
                int s = rng.Next(k + 1);
                (sites[k], sites[s]) = (sites[s], sites[k]);
            }

            int count = Mathf.Min(MaxBanks, sites.Count);
            for (int n = 0; n < count; n++)
            {
                float wx = sites[n].x + (float)(rng.NextDouble() - 0.5) * Spacing;
                float wz = sites[n].y + (float)(rng.NextDouble() - 0.5) * Spacing;

                var bank = new GameObject("MistBank");
                bank.transform.SetParent(root.transform, false);
                bank.transform.position = new Vector3(wx, map.waterY + BankSeatY, wz);

                var fog = bank.AddComponent<LocalVolumetricFog>();
                var p = fog.parameters;
                float width = 46f + (float)rng.NextDouble() * 26f; // ~46-72 m, edges reach the water
                p.albedo = MistColor;
                p.meanFreePath = 11f + (float)rng.NextDouble() * 4f; // denser than a faint haze
                p.size = new Vector3(width, BankHeight, width);
                p.positiveFade = new Vector3(0.65f, 0.85f, 0.65f);
                p.negativeFade = new Vector3(0.65f, 0.3f, 0.65f);
                fog.parameters = p;
            }

            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorSceneManager.SaveOpenScenes();
            Debug.Log($"MistScatter: placed {count} mist banks from '{map.name}' (seed {Seed}).");
        }
    }
}
