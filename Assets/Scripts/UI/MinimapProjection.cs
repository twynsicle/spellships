using UnityEngine;

namespace Spellships.UI
{
    /// <summary>
    /// Pure world-to-minimap projection. Maps a world XZ position into a normalized
    /// [0,1] minimap coordinate around a square map centered on
    /// <paramref name="mapCenter"/> with the given half-extent (world units from the
    /// center to an edge). Free of UI types so the mapping is unit testable.
    ///
    /// The returned Y runs 0 at -Z (south/bottom of the world) to 1 at +Z
    /// (north/top); the HUD flips it when placing blips, since UI Y grows downward.
    /// </summary>
    public static class MinimapProjection
    {
        /// <summary>
        /// Projects <paramref name="world"/> to a normalized minimap coordinate.
        /// Returns false (blip should hide) when the point falls outside the mapped
        /// square or the extent is non-positive.
        /// </summary>
        public static bool TryProject(Vector3 world, Vector2 mapCenter, float mapHalfExtent, out Vector2 normalized)
        {
            normalized = Vector2.zero;
            if (mapHalfExtent <= 0f)
            {
                return false;
            }

            float size = mapHalfExtent * 2f;
            float x = (world.x - mapCenter.x) / size + 0.5f;
            float y = (world.z - mapCenter.y) / size + 0.5f;
            normalized = new Vector2(x, y);

            return x >= 0f && x <= 1f && y >= 0f && y <= 1f;
        }
    }
}
