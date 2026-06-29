using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Spellships.Combat
{
    /// <summary>
    /// The water-surface half of a sinking death, pinned at the waterline where the ship went down
    /// (the hull itself is a separate <see cref="SinkingHusk"/>). Two surface effects, plus optional
    /// bubble particles carried on the same object:
    ///
    /// <list type="bullet">
    /// <item>a <b>foam bloom</b> as an HDRP <see cref="WaterDecal"/> — the only thing that draws foam
    /// onto the water surface (ordinary decal projectors don't touch it), reusing the wake decal
    /// material — that blooms outward and fades;</item>
    /// <item>a soft dark <b>shadow</b> quad just above the surface that holds then fades, reading as the
    /// hull receding into the depths (HDRP's water hides submerged geometry, so the shadow is drawn
    /// explicitly rather than relying on seeing the sunk hull through the water).</item>
    /// </list>
    ///
    /// Cosmetic, client-local, self-timed: <see cref="DeathEffect"/> spawns it and it removes itself.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SinkSurfaceFx : MonoBehaviour
    {
        [Header("Foam (WaterDecal)")]
        [Tooltip("HDRP WaterDecal material for the foam bloom (the wake decal material). Leave empty to skip foam.")]
        [SerializeField] private Material foamMaterial;

        [Tooltip("Seconds the foam bloom takes to rise and fade.")]
        [SerializeField] private float foamDuration = 1.6f;

        [Tooltip("Foam decal footprint at the start, in metres (X across, Y along).")]
        [SerializeField] private Vector2 foamStartSize = new Vector2(4f, 4f);

        [Tooltip("Foam decal footprint at the end — larger, so the foam spreads as it fades.")]
        [SerializeField] private Vector2 foamEndSize = new Vector2(9f, 9f);

        [Tooltip("Peak foam strength (the WaterDecal foam dimmers; >1 over-drives).")]
        [SerializeField] private float foamStrength = 1f;

        [Header("Shadow")]
        [Tooltip("Soft dark unlit-transparent material for the shadow patch. Leave empty to skip the shadow.")]
        [SerializeField] private Material shadowMaterial;

        [Tooltip("Seconds the shadow lingers before it has fully faded (match the wreck's sink time).")]
        [SerializeField] private float shadowDuration = 3.5f;

        [Tooltip("Shadow diameter at the start, in metres.")]
        [SerializeField] private float shadowStartDiameter = 5f;

        [Tooltip("Shadow diameter at the end — smaller, as the hull recedes into the depths.")]
        [SerializeField] private float shadowEndDiameter = 3f;

        [Tooltip("How far above the water the shadow quad sits, to avoid z-fighting the surface.")]
        [SerializeField] private float shadowLift = 0.05f;

        [Tooltip("Shadow tint and peak opacity (alpha).")]
        [SerializeField] private Color shadowColor = new Color(0.02f, 0.05f, 0.08f, 0.55f);

        private static readonly int UnlitColor = Shader.PropertyToID("_UnlitColor");

        private WaterDecal foamDecal;
        private Transform foamTransform;
        private Transform shadowTransform;
        private Material shadowInstance;
        private float elapsed;
        private float lifetime;

        private void Awake()
        {
            lifetime = Mathf.Max(foamDuration, shadowDuration);
            CreateFoam();
            CreateShadow();
        }

        private void CreateFoam()
        {
            if (foamMaterial == null)
            {
                return;
            }

            // The decal lives on its own un-parented object (like the wake) so this object's transform
            // can't distort its footprint; it projects straight down onto the water at the death point.
            var go = new GameObject("SinkFoamDecal");
            foamTransform = go.transform;
            foamTransform.position = transform.position;
            foamDecal = go.AddComponent<WaterDecal>();
            foamDecal.material = foamMaterial;
            foamDecal.regionSize = foamStartSize;
            foamDecal.amplitude = 0f;
        }

        private void CreateShadow()
        {
            if (shadowMaterial == null)
            {
                return;
            }

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                Destroy(collider);
            }
            go.name = "SinkShadow";
            shadowTransform = go.transform;
            shadowTransform.SetParent(transform, worldPositionStays: false);
            shadowTransform.localRotation = Quaternion.Euler(90f, 0f, 0f); // lay the quad flat, facing up
            shadowTransform.localPosition = new Vector3(0f, shadowLift, 0f);
            shadowTransform.localScale = Vector3.one * shadowStartDiameter;

            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            // Instance the material so fading this shadow's alpha never touches another wreck's shadow.
            shadowInstance = new Material(shadowMaterial);
            renderer.sharedMaterial = shadowInstance;
        }

        private void OnDestroy()
        {
            if (foamTransform != null)
            {
                Destroy(foamTransform.gameObject);
            }
            if (shadowInstance != null)
            {
                Destroy(shadowInstance);
            }
        }

        private void Update()
        {
            elapsed += Time.deltaTime;

            if (foamDecal != null)
            {
                float p = Mathf.Clamp01(elapsed / foamDuration);
                foamDecal.regionSize = Vector2.Lerp(foamStartSize, foamEndSize, p);
                // Half-sine bump: foam swells in then fades back to nothing over the bloom.
                float bump = Mathf.Sin(p * Mathf.PI) * foamStrength;
                foamDecal.surfaceFoamDimmer = bump;
                foamDecal.deepFoamDimmer = bump;
                if (p >= 1f)
                {
                    Destroy(foamTransform.gameObject);
                    foamDecal = null;
                    foamTransform = null;
                }
            }

            if (shadowTransform != null)
            {
                float p = Mathf.Clamp01(elapsed / shadowDuration);
                shadowTransform.localScale = Vector3.one * Mathf.Lerp(shadowStartDiameter, shadowEndDiameter, p);
                Color c = shadowColor;
                c.a = shadowColor.a * (1f - Mathf.SmoothStep(0f, 1f, p));
                shadowInstance.SetColor(UnlitColor, c);
            }

            if (elapsed >= lifetime)
            {
                Destroy(gameObject);
            }
        }
    }
}
