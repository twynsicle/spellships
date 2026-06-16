using UnityEngine;

namespace Spellships.UI
{
    /// <summary>
    /// Pure world-to-minimap projection. Maps a world XZ position into a normalized
    /// [0,1] minimap coordinate around a rectangle centered on <paramref name="mapCenter"/>
    /// with per-axis half-extents (world units from the center to an edge, X and Z). Per-axis
    /// extents let the minimap match the map's shape rather than forcing a square. Free of UI
    /// types so the mapping is unit testable.
    ///
    /// The returned Y runs 0 at -Z (south/bottom of the world) to 1 at +Z
    /// (north/top); the HUD flips it when placing blips, since UI Y grows downward.
    /// </summary>
    public static class MinimapProjection
    {
        /// <summary>
        /// Projects <paramref name="world"/> to a normalized minimap coordinate.
        /// Returns false (blip should hide) when the point falls outside the mapped
        /// rectangle or either half-extent is non-positive.
        /// </summary>
        public static bool TryProject(Vector3 world, Vector2 mapCenter, Vector2 mapHalfExtent, out Vector2 normalized)
        {
            normalized = Vector2.zero;
            if (mapHalfExtent.x <= 0f || mapHalfExtent.y <= 0f)
            {
                return false;
            }

            float x = (world.x - mapCenter.x) / (mapHalfExtent.x * 2f) + 0.5f;
            float y = (world.z - mapCenter.y) / (mapHalfExtent.y * 2f) + 0.5f;
            normalized = new Vector2(x, y);

            return x >= 0f && x <= 1f && y >= 0f && y <= 1f;
        }
    }
}
