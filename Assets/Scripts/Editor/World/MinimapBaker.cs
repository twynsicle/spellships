using System.Collections.Generic;
using System.IO;
using Spellships.Combat;
using Spellships.UI;
using Spellships.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Spellships.Editor
{
    /// <summary>
    /// Bakes a top-down image of the static world terrain for the HUD minimap backdrop, framed to
    /// match the HUD's <c>mapHalfExtent</c>/<c>mapCenter</c> so it registers 1:1 with the blips drawn
    /// over it. Like the terrain itself it's an edit-time artifact: the world is static, so a single
    /// baked PNG beats a live second camera rendering every frame. Re-run after re-baking the terrain.
    ///
    /// Renders only the static scene (terrain, water, decoration) — scene combatants (the outposts)
    /// are hidden during the bake since they're represented by minimap blips, not the backdrop.
    /// </summary>
    public static class MinimapBaker
    {
        private const string MapAssetPath = "Assets/Configs/MapLayout.asset";
        private const string TexturePath = "Assets/UI/MinimapTerrain.png";
        private const int Resolution = 256;

        [MenuItem("Spellships/Bake Minimap")]
        public static void Bake()
        {
            Vector2 halfExtent = new Vector2(150f, 180f);
            Vector2 center = Vector2.zero;

            GameObject hud = GameObject.Find("HUD");
            HudController hudController = hud != null ? hud.GetComponent<HudController>() : null;
            if (hudController != null)
            {
                var hudSo = new SerializedObject(hudController);
                halfExtent = hudSo.FindProperty("mapHalfExtent").vector2Value;
                center = hudSo.FindProperty("mapCenter").vector2Value;
            }
            else
            {
                Debug.LogWarning("MinimapBaker: HUD/HudController not found; framing with defaults " +
                    "and skipping auto-assign. Bake with the world scene open.");
            }

            MapLayout map = AssetDatabase.LoadAssetAtPath<MapLayout>(MapAssetPath);
            float waterY = map != null ? map.waterY : 0f;

            Texture2D baked = RenderTopDown(center, halfExtent, waterY);
            WritePng(baked);
            Object.DestroyImmediate(baked);

            Texture2D asset = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            if (hudController != null && asset != null)
            {
                var hudSo = new SerializedObject(hudController);
                hudSo.FindProperty("minimapTerrain").objectReferenceValue = asset;
                hudSo.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(hudController.gameObject.scene);
                EditorSceneManager.SaveOpenScenes();
            }

            Debug.Log($"[minimap] Baked {TexturePath} (half-extents {halfExtent}). " +
                "Re-run after re-baking the terrain.");
        }

        // Renders the static scene straight down into a texture covering [center ± halfExtent],
        // shaped to the map's X:Z aspect so it lines up with MinimapProjection and the HUD panel.
        private static Texture2D RenderTopDown(Vector2 center, Vector2 halfExtent, float waterY)
        {
            const float height = 200f;
            int texHeight = Resolution;
            int texWidth = Mathf.Max(1, Mathf.RoundToInt(Resolution * halfExtent.x / Mathf.Max(0.0001f, halfExtent.y)));

            var camGo = new GameObject("~MinimapBakeCamera");
            var cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<HDAdditionalCameraData>();
            cam.orthographic = true;
            // orthographicSize is the half-height in world units; an explicit aspect matched to the
            // (non-square) texture makes the half-width = size * aspect = halfExtent.x, so the image
            // edges line up with MinimapProjection's [center ± halfExtent] box.
            cam.orthographicSize = halfExtent.y;
            cam.aspect = (float)texWidth / texHeight;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.18f, 0.28f, 1f); // off-map = the panel's water tone
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = height + 100f;
            // Straight down: forward = -Y, up = +Z, right = +X — so +Z renders to the top of the image
            // and +X to the right, matching how the HUD places blips.
            camGo.transform.SetPositionAndRotation(
                new Vector3(center.x, waterY + height, center.y), Quaternion.Euler(90f, 0f, 0f));

            List<GameObject> hidden = HideSceneCombatants();
            var rt = new RenderTexture(texWidth, texHeight, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            rt.Create();
            var prev = RenderTexture.active;
            try
            {
                var request = new HDRenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, request))
                {
                    RenderPipeline.SubmitRenderRequest(cam, request);
                }
                else
                {
                    cam.targetTexture = rt;
                    cam.Render();
                }

                RenderTexture.active = rt;
                var tex = new Texture2D(texWidth, texHeight, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0f, 0f, texWidth, texHeight), 0, 0);
                tex.Apply();
                return tex;
            }
            finally
            {
                RenderTexture.active = prev;
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(camGo);
                RestoreSceneCombatants(hidden);
            }
        }

        private static void WritePng(Texture2D tex)
        {
            File.WriteAllBytes(Path.GetFullPath(TexturePath), tex.EncodeToPNG());
            AssetDatabase.ImportAsset(TexturePath);

            // Colour texture for a UI background: sRGB, clamped, no mips, crisp on the small panel.
            if (AssetImporter.GetAtPath(TexturePath) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
        }

        // Combatants are shown as blips, not in the backdrop; hide the scene-placed ones (outposts)
        // so the baked image is pure terrain. Returns the objects to re-enable afterward.
        private static List<GameObject> HideSceneCombatants()
        {
            var hidden = new List<GameObject>();
            foreach (Combatant combatant in Object.FindObjectsByType<Combatant>(FindObjectsInactive.Exclude))
            {
                if (combatant.gameObject.activeSelf)
                {
                    combatant.gameObject.SetActive(false);
                    hidden.Add(combatant.gameObject);
                }
            }

            return hidden;
        }

        private static void RestoreSceneCombatants(List<GameObject> hidden)
        {
            foreach (GameObject go in hidden)
            {
                if (go != null)
                {
                    go.SetActive(true);
                }
            }
        }
    }
}
