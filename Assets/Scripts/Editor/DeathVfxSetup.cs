using Spellships.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Spellships.EditorTools
{
    /// <summary>
    /// Builds the death-effect VFX from code so it is reproducible and tweakable in one place: a soft
    /// dark shadow material, a small bubble particle, and the <c>SinkSurfaceFx</c> prefab that pairs the
    /// foam <see cref="WaterDecal"/> (reusing the wake decal material) with that shadow and the bubbles.
    /// Assign the prefab to <c>DeathEffect.surfaceFxPrefab</c> on the Ship and Enemy prefabs.
    /// Re-runnable and GUID-stable (assets modified in place). Mirrors <see cref="VfxSetup"/>.
    /// </summary>
    public static class DeathVfxSetup
    {
        private const string TexPath = "Assets/Textures/SoftParticle.asset";
        private const string ShadowMatPath = "Assets/Materials/SinkShadow.mat";
        private const string BubbleMatPath = "Assets/Materials/SinkBubbles.mat";
        private const string SurfaceFxPrefabPath = "Assets/Prefabs/SinkSurfaceFx.prefab";
        private const string WakeDecalMatPath = "Assets/Art/Water/WakeDecal/WaterWakeDecal.mat";

        [MenuItem("Spellships/Setup/Build Death VFX")]
        public static void Build()
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
            if (tex == null)
            {
                Debug.LogError($"[DeathVfxSetup] Missing {TexPath}; run 'Spellships/Setup/Build Impact VFX' first to create the soft sprite.");
                return;
            }

            Material wakeMat = AssetDatabase.LoadAssetAtPath<Material>(WakeDecalMatPath);
            if (wakeMat == null)
            {
                Debug.LogError($"[DeathVfxSetup] Missing wake decal material at {WakeDecalMatPath}; cannot wire the foam decal.");
                return;
            }

            Material shadowMat = CreateUnlitTransparent(ShadowMatPath, tex, new Color(0.02f, 0.05f, 0.08f, 0.55f));
            Material bubbleMat = CreateUnlitTransparent(BubbleMatPath, tex, new Color(0.86f, 0.93f, 1f, 1f));
            BuildSurfaceFxPrefab(wakeMat, shadowMat, bubbleMat);
            AssetDatabase.SaveAssets();
            Debug.Log("[DeathVfxSetup] Built SinkShadow/SinkBubbles materials + SinkSurfaceFx prefab.");
        }

        private static Material CreateUnlitTransparent(string path, Texture2D tex, Color color)
        {
            // Modify in place (never delete) so re-running keeps the GUID stable — the prefab references
            // these materials directly and would go magenta on a GUID change.
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var unlit = Shader.Find("HDRP/Unlit");
            if (m == null)
            {
                m = new Material(unlit);
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.shader = unlit;
            }
            m.SetTexture("_UnlitColorMap", tex);
            m.SetColor("_UnlitColor", color);
            m.SetFloat("_SurfaceType", 1f); // transparent, alpha-blended
            m.SetFloat("_BlendMode", 0f);
            m.SetFloat("_ZWrite", 0f);
            HDMaterial.ValidateMaterial(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void BuildSurfaceFxPrefab(Material wakeMat, Material shadowMat, Material bubbleMat)
        {
            var go = new GameObject("SinkSurfaceFx");
            BuildBubbles(go.AddComponent<ParticleSystem>(), bubbleMat);

            var fx = go.AddComponent<SinkSurfaceFx>();
            var so = new SerializedObject(fx);
            so.FindProperty("foamMaterial").objectReferenceValue = wakeMat;
            so.FindProperty("shadowMaterial").objectReferenceValue = shadowMat;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(go, SurfaceFxPrefabPath);
            Object.DestroyImmediate(go);
        }

        private static void BuildBubbles(ParticleSystem ps, Material mat)
        {
            // A few small bubbles welling up where the hull went under — a light accent over the foam
            // decal and shadow, not the main event.
            var main = ps.main;
            main.duration = 1.2f;
            main.loop = false;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
            main.startColor = new Color(0.86f, 0.93f, 1f, 0.9f);
            main.gravityModifier = -0.04f;                                 // gently buoyant
            main.maxParticles = 24;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.None;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 16f;
            shape.radius = 0.4f;
            shape.rotation = new Vector3(-90f, 0f, 0f); // well up

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);

            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
        }
    }
}
