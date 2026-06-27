using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Spellships.World
{
    /// <summary>
    /// Single point of access to the water surface height/normal for gameplay (ship bob, wake and
    /// foam pinning, splash VFX). Wraps HDRP's synchronous CPU query
    /// <see cref="WaterSurface.ProjectPointOnWaterSurface"/>, which requires <c>Script Interactions</c>
    /// enabled on the surface (TerrainBaker sets this). When no usable surface is present it returns a
    /// flat <see cref="FallbackLevel"/> so scenes without water — or a misconfigured one — degrade to a
    /// still sheet instead of throwing.
    ///
    /// Replaces the old procedural <c>WaterWaves</c>: the HDRP simulation is now the single source of
    /// the surface, so the bob rides the water the player actually sees.
    /// </summary>
    public static class WaterProbe
    {
        private static WaterSurface surface;
        private static WaterSearchParameters search;
        private static WaterSearchResult result;

        /// <summary>Flat water height used when no surface can be queried. The map keeps water at y=0.</summary>
        public static float FallbackLevel;

        // Static state survives "Enter Play Mode" with domain reload off, so a destroyed surface
        // reference (or a stale fallback) would leak into the next session; clear it on each entry.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            surface = null;
            FallbackLevel = 0f;
        }

        /// <summary>The active water surface, re-resolved if the cached one was destroyed.</summary>
        public static WaterSurface Surface
        {
            // WaterSurface is a UnityEngine.Object, so this == null correctly reports a destroyed
            // surface (e.g. after a scene unload) and we re-find one.
            get
            {
                if (surface == null)
                {
                    surface = Object.FindFirstObjectByType<WaterSurface>();
                }
                return surface;
            }
            set => surface = value;
        }

        /// <summary>Water surface height at a world position, or <see cref="FallbackLevel"/> if unavailable.</summary>
        public static float SampleHeight(Vector3 positionWS)
        {
            WaterSurface s = Surface;
            if (s == null || !s.scriptInteractions)
            {
                return FallbackLevel;
            }

            // Seed the iterative solver from the query point itself; it converges in a few steps
            // because the horizontal displacement near a point is small.
            search.startPositionWS = positionWS;
            search.targetPositionWS = positionWS;
            search.error = 0.01f;
            search.maxIterations = 8;

            if (s.ProjectPointOnWaterSurface(search, out result))
            {
                return result.projectedPositionWS.y;
            }
            return FallbackLevel;
        }

        /// <summary>
        /// Vertical displacement of the surface from its flat rest level at a world position — i.e.
        /// how far the wave has lifted/dropped the water there. This is what a bobbing hull wants
        /// (it oscillates around zero), independent of where the map's water plane sits.
        /// </summary>
        public static float SampleDisplacement(Vector3 positionWS)
        {
            WaterSurface s = Surface;
            float rest = s != null ? s.transform.position.y : FallbackLevel;
            return SampleHeight(positionWS) - rest;
        }

        /// <summary>
        /// Unit surface normal at a world position, from a finite-difference of the height field
        /// (HDRP's query returns position, not normal). Cheap enough for a handful of probes; the
        /// epsilon trades responsiveness for smoothness.
        /// </summary>
        public static Vector3 SampleNormal(Vector3 positionWS, float epsilon = 0.5f)
        {
            float hL = SampleHeight(positionWS + new Vector3(-epsilon, 0f, 0f));
            float hR = SampleHeight(positionWS + new Vector3(epsilon, 0f, 0f));
            float hD = SampleHeight(positionWS + new Vector3(0f, 0f, -epsilon));
            float hU = SampleHeight(positionWS + new Vector3(0f, 0f, epsilon));
            return new Vector3(hL - hR, 2f * epsilon, hD - hU).normalized;
        }
    }
}
