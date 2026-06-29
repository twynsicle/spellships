using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Spellships.EditorTools
{
    /// <summary>
    /// Builds the death-effect VFX from code so it is reproducible and tweakable in one place: a white
    /// foam material (over the shared <c>SoftParticle</c> sprite) and a one-shot <c>SinkFoam</c> burst that
    /// blooms outward on the water where a wreck goes down. Assign the prefab to <c>DeathEffect.foamPrefab</c>
    /// on the Ship and Enemy prefabs. Re-runnable from the menu. Mirrors <see cref="VfxSetup"/>.
    /// </summary>
    public static class DeathVfxSetup
    {
        private const string TexPath = "Assets/Textures/SoftParticle.asset";
        private const string FoamMatPath = "Assets/Materials/SinkFoam.mat";
        private const string FoamPrefabPath = "Assets/Prefabs/SinkFoam.prefab";

        [MenuItem("Spellships/Setup/Build Death VFX")]
        public static void Build()
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
            if (tex == null)
            {
                Debug.LogError($"[DeathVfxSetup] Missing {TexPath}; run 'Spellships/Setup/Build Impact VFX' first to create the soft sprite.");
                return;
            }

            Material foamMat = CreateParticleMaterial(FoamMatPath, tex, new Color(0.95f, 0.98f, 1f, 1f));
            BuildSinkFoam(foamMat);
            AssetDatabase.SaveAssets();
            Debug.Log("[DeathVfxSetup] Built SinkFoam material + prefab.");
        }

        private static Material CreateParticleMaterial(string path, Texture2D tex, Color baseColor)
        {
            // Modify in place (never delete) so re-running keeps the GUID stable — the prefab references
            // this material directly and would go magenta on a GUID change.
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
            m.SetColor("_UnlitColor", baseColor);
            m.SetFloat("_SurfaceType", 1f); // transparent, alpha-blended
            m.SetFloat("_BlendMode", 0f);
            m.SetFloat("_ZWrite", 0f);
            HDMaterial.ValidateMaterial(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void BuildSinkFoam(Material mat)
        {
            var go = new GameObject("SinkFoam");
            var ps = go.AddComponent<ParticleSystem>();

            // Surface froth, deliberately unlike the cannon smoke: smoke is grey, rises, and billows;
            // this stays flat on the water, spreads outward, is small and pale-blue, and is gone in ~1s.
            var main = ps.main;
            main.duration = 1.0f;
            main.loop = false;
            main.playOnAwake = true; // spawned and left to play itself out, then destroyed by lifetime
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.3f);  // gentle outward creep, not a jet
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.09f); // fine froth specks, a fraction of the hull
            main.startColor = new Color(0.86f, 0.93f, 1f, 0.85f);         // pale blue-white froth
            main.gravityModifier = 0.08f;                                  // keeps it pinned to the surface
            main.maxParticles = 200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy; // self-cleans once the burst finishes

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 140) });

            // A flat disc lying on the water (normal up): particles fly out radially across the surface
            // rather than up into a column. A little scatter keeps the ring from reading as a clean circle.
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.5f;
            shape.radiusThickness = 1f;
            shape.arc = 360f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            shape.randomDirectionAmount = 0.25f;

            FadeAlpha(ps);
            Grow(ps, 0.7f, 1.25f);

            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            PrefabUtility.SaveAsPrefabAsset(go, FoamPrefabPath);
            Object.DestroyImmediate(go);
        }

        private static void FadeAlpha(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.7f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);
        }

        private static void Grow(ParticleSystem ps, float from, float to)
        {
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, from), new Keyframe(1f, to)));
        }
    }
}
