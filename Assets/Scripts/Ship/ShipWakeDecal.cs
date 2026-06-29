using Spellships.UI;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Spellships.Ship
{
    /// <summary>
    /// Ship wake as an HDRP Water Decal: a foam + deformation patch projected straight down onto the
    /// water surface just behind the hull, its strength scaled by how fast the ship is actually
    /// moving (a parked ship leaves none). Reads its own world-position delta — like the old
    /// particle <c>ShipWake</c> it replaces — so it behaves identically on the owner and on remote
    /// peers that only see the replicated transform: no networking, no physics.
    ///
    /// The decal lives on its own world-space object (not parented), so the ship's transform scale
    /// never distorts the wake footprint and it always projects flat onto the sea.
    ///
    /// Only ships on screen draw a wake: HDRP caps the number of live water decals, and off-camera
    /// wakes nobody can see would burn through that budget and start dropping visible ones. Each
    /// off-screen ship simply parks its decal inactive until it comes back into view.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShipWakeDecal : MonoBehaviour
    {
        [Tooltip("A material built from HDRP's Water Decal (WaterDecalSubTarget) shader graph.")]
        [SerializeField] private Material wakeMaterial;

        [Tooltip("Speed (units/s) at which the wake reaches full strength.")]
        [SerializeField] private float speedForMax = 20f;

        [Tooltip("Below this speed the wake fades out entirely.")]
        [SerializeField] private float minSpeed = 0.4f;

        [Tooltip("Footprint of the wake decal on the water (X across, Y along the hull).")]
        [SerializeField] private Vector2 regionSize = new Vector2(7f, 16f);

        [Tooltip("How far behind the hull centre the wake patch sits. Small so the deformation carves under the hull, not just trailing.")]
        [SerializeField] private float sternOffset = 2f;

        [Tooltip("Peak surface deformation the wake carves at full speed. Default 0 (foam-only): the deformation flickered at every amplitude, so the wake reads as foam alone. Raise to re-introduce carving if the flicker can be solved.")]
        [SerializeField] private float maxAmplitude;

        [Tooltip("Peak foam strength at full speed (the WaterDecal foam dimmers; >1 over-drives the foam).")]
        [SerializeField] private float maxFoam = 10f;

        [Tooltip("A wake still draws while its ship is within this many pixels of the screen edge, so it doesn't pop out the instant the hull leaves view.")]
        [SerializeField] private float screenMargin = 200f;

        private WaterDecal decal;
        private Transform decalTransform;
        private Vector3 lastPos;
        private Camera mainCamera;

        private void Awake()
        {
            if (wakeMaterial == null)
            {
                // A wake with no decal material would silently do nothing every frame; fail loud once.
                Debug.LogError($"{nameof(ShipWakeDecal)} has no wake material assigned; disabling.", this);
                enabled = false;
                return;
            }

            var go = new GameObject("WakeDecal");
            decalTransform = go.transform;
            decal = go.AddComponent<WaterDecal>();
            decal.material = wakeMaterial;
            decal.regionSize = regionSize;
            lastPos = transform.position;
            go.SetActive(false);
        }

        private void OnDestroy()
        {
            // The decal isn't parented to the ship, so it must be torn down explicitly.
            if (decalTransform != null)
            {
                Destroy(decalTransform.gameObject);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            Vector3 pos = transform.position;
            float speed = (pos - lastPos).magnitude / dt;
            lastPos = pos;

            float strength = Mathf.Clamp01((speed - minSpeed) / Mathf.Max(0.01f, speedForMax - minSpeed));
            bool active = strength > 0.01f && IsOnScreen(pos);
            decal.gameObject.SetActive(active);
            if (!active)
            {
                return;
            }

            // Sit the patch behind the hull, aligned to its heading; the decal projects down onto
            // whatever the water surface is doing there, so no height handling is needed.
            decalTransform.SetPositionAndRotation(
                pos - transform.forward * sternOffset,
                Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            decal.amplitude = maxAmplitude * strength;
            decal.surfaceFoamDimmer = maxFoam * strength;
            decal.deepFoamDimmer = maxFoam * strength;
        }

        // True when the hull is on screen (plus a margin). Reuses the overlay projection helper that
        // already owns the behind-camera / off-screen edge cases. Before a camera exists (early boot)
        // we leave the wake on — nothing is rendering yet, so there's no decal budget to protect.
        private bool IsOnScreen(Vector3 worldPos)
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
                if (mainCamera == null)
                {
                    return true;
                }
            }

            Vector3 screenPoint = mainCamera.WorldToScreenPoint(worldPos);
            return WorldOverlayProjection.IsVisible(screenPoint, Screen.width, Screen.height, screenMargin);
        }
    }
}
