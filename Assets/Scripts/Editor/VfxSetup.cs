using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spellships.EditorTools
{
    /// <summary>
    /// Builds the impact-VFX assets from code so they're reproducible and tweakable in one place:
    /// a soft round particle sprite (so particles read as droplets/specks, not hard squares), the
    /// water-spurt and wood-splinter particle materials, and their ParticleSystem prefabs. Assign
    /// the resulting prefabs to the <c>ImpactVfxPool</c> on WorldRoot. Re-runnable from the menu.
    /// </summary>
    public static class VfxSetup
    {
        private const string TexPath = "Assets/Textures/SoftParticle.asset";
        private const string WaterMatPath = "Assets/Materials/WaterSplash.mat";
        private const string WoodMatPath = "Assets/Materials/WoodHit.mat";
        private const string WaterPrefabPath = "Assets/Prefabs/WaterSplash.prefab";
        private const string WoodPrefabPath = "Assets/Prefabs/WoodHit.prefab";

        [MenuItem("Spellships/Setup/Build Impact VFX")]
        public static void Build()
        {
            Texture2D tex = CreateSoftParticle();
            Material waterMat = CreateParticleMaterial(WaterMatPath, tex, new Color(0.82f, 0.9f, 1f, 1f));
            Material woodMat = CreateParticleMaterial(WoodMatPath, tex, new Color(0.45f, 0.29f, 0.15f, 1f));
            BuildWaterSpurt(waterMat);
            BuildWoodHit(woodMat);
            AssetDatabase.SaveAssets();
            Debug.Log("[VfxSetup] Built SoftParticle texture, WaterSplash/WoodHit materials + prefabs.");
        }

        private static Texture2D CreateSoftParticle()
        {
            // Reuse the existing sprite so re-running keeps its GUID stable (its content is fixed).
            var reuse = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
            if (reuse != null)
            {
                return reuse;
            }

            if (!AssetDatabase.IsValidFolder("Assets/Textures"))
            {
                AssetDatabase.CreateFolder("Assets", "Textures");
            }

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) - r, dy = (y + 0.5f) - r;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / r);
                    float a = 1f - d;
                    a *= a; // soft falloff toward the edge
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            AssetDatabase.CreateAsset(tex, TexPath);
            return tex;
        }

        private static Material CreateParticleMaterial(string path, Texture2D tex, Color baseColor)
        {
            // Modify in place (never delete) so re-running keeps the material GUID stable — the
            // wakes reference these materials directly and would go magenta on a GUID change.
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            }
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", baseColor);
            m.SetFloat("_Surface", 1f);   // transparent
            m.SetFloat("_Blend", 0f);     // alpha
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void BuildWaterSpurt(Material mat)
        {
            var go = new GameObject("WaterSplash");
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.duration = 1.6f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 10f);     // tall column, reads against foam
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.5f);
            main.startColor = new Color(0.78f, 0.9f, 1f, 1f);              // blue-white, distinct from white crests
            main.gravityModifier = 2.5f;
            main.maxParticles = 120;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 45) }); // dense burst

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 22f;
            shape.radius = 0.15f;
            shape.rotation = new Vector3(-90f, 0f, 0f); // aim the spurt up

            FadeAlpha(ps);
            Shrink(ps, 1f, 0.4f);

            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            SavePrefab(go, WaterPrefabPath);
        }

        private static void BuildWoodHit(Material mat)
        {
            var go = new GameObject("WoodHit");
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.duration = 0.5f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);   // sharp
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5f);        // shorter throw
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);     // ~70% smaller
            main.startColor = new Color(0.5f, 0.32f, 0.16f, 1f);
            main.gravityModifier = 0.3f;                                       // slight drop
            main.maxParticles = 80;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 45) });    // dense burst

            // Narrow cone along local +Z. ImpactVfxPool orients the system down the cannonball's
            // path, so most splinters carry on the way the shot was travelling — a sharp spray,
            // not a slow falling cloud.
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 32f;
            shape.radius = 0.05f;

            FadeAlpha(ps);

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch; // splinter streaks
            rend.velocityScale = 0.04f;
            rend.lengthScale = 2f;
            rend.sharedMaterial = mat;
            SavePrefab(go, WoodPrefabPath);
        }

        private static void FadeAlpha(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);
        }

        private static void Shrink(ParticleSystem ps, float from, float to)
        {
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, from), new Keyframe(1f, to)));
        }

        private static void SavePrefab(GameObject go, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }
    }
}
