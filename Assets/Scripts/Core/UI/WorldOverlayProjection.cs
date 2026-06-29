using UnityEngine;

namespace Spellships.UI
{
    /// <summary>
    /// Pure helpers for anchoring a screen-space overlay to a world point. The
    /// <c>Camera.WorldToScreenPoint</c> call and the panel mapping stay in the MonoBehaviour
    /// (they need a Camera and an IPanel); this owns the edge-case decisions — behind-camera and
    /// off-screen culling, plus the distance fade/scale falloff — so they stay unit testable.
    ///
    /// Inputs are the <c>WorldToScreenPoint</c> result: x,y in pixels from the bottom-left, and
    /// z = world distance in front of the camera (negative when the point is behind it).
    /// </summary>
    public static class WorldOverlayProjection
    {
        /// <summary>
        /// True when <paramref name="screenPoint"/> is in front of the camera and within the screen
        /// rectangle expanded by <paramref name="margin"/> pixels (so a bar whose anchor is just off
        /// the edge still shows rather than popping out abruptly).
        /// </summary>
        public static bool IsVisible(Vector3 screenPoint, float screenWidth, float screenHeight, float margin)
        {
            if (screenPoint.z <= 0f)
            {
                return false;
            }

            return screenPoint.x >= -margin && screenPoint.x <= screenWidth + margin
                && screenPoint.y >= -margin && screenPoint.y <= screenHeight + margin;
        }

        /// <summary>
        /// Opacity falloff with camera distance: 1 up to <paramref name="fadeStart"/>, easing
        /// linearly to 0 by <paramref name="fadeEnd"/>, so distant bars fade out to cut clutter.
        /// </summary>
        public static float DistanceAlpha(float distance, float fadeStart, float fadeEnd)
        {
            if (fadeEnd <= fadeStart)
            {
                return distance >= fadeEnd ? 0f : 1f;
            }

            return Mathf.Clamp01(1f - (distance - fadeStart) / (fadeEnd - fadeStart));
        }

        /// <summary>
        /// Bar scale with camera distance: <paramref name="nearScale"/> at/under
        /// <paramref name="fadeStart"/>, lerping to <paramref name="farScale"/> by
        /// <paramref name="fadeEnd"/>, so far bars shrink a little for a sense of depth.
        /// </summary>
        public static float DistanceScale(float distance, float fadeStart, float fadeEnd, float nearScale, float farScale)
        {
            if (fadeEnd <= fadeStart)
            {
                return nearScale;
            }

            float t = Mathf.Clamp01((distance - fadeStart) / (fadeEnd - fadeStart));
            return Mathf.Lerp(nearScale, farScale, t);
        }
    }
}
