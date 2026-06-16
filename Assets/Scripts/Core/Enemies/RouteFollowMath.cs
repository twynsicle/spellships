using UnityEngine;

namespace Spellships.Enemies
{
    /// <summary>
    /// Pure waypoint-walking math for <see cref="RouteFollower"/>: stepping toward a
    /// target, and advancing an index along a route in either direction (friendly units
    /// walk the lane forward, enemy units walk it in reverse). No scene state, so it is
    /// unit tested directly.
    /// </summary>
    public static class RouteFollowMath
    {
        /// <summary>
        /// Moves from <paramref name="from"/> toward <paramref name="target"/> by at most
        /// <paramref name="maxStep"/>. If the target is within reach it snaps there and
        /// reports <paramref name="arrived"/> = true.
        /// </summary>
        public static Vector2 Advance(Vector2 from, Vector2 target, float maxStep, out bool arrived)
        {
            Vector2 delta = target - from;
            float distance = delta.magnitude;
            if (distance <= maxStep || distance < 1e-5f)
            {
                arrived = true;
                return target;
            }

            arrived = false;
            return from + delta * (maxStep / distance);
        }

        /// <summary>First waypoint to head toward depends on travel direction.</summary>
        public static int StartIndex(int direction, int count)
        {
            return direction >= 0 ? 0 : count - 1;
        }

        /// <summary>Next waypoint index in the travel direction, clamped at the route ends.</summary>
        public static int NextIndex(int index, int direction, int count)
        {
            int next = index + (direction >= 0 ? 1 : -1);
            if (next < 0)
            {
                return 0;
            }

            if (next > count - 1)
            {
                return count - 1;
            }

            return next;
        }

        /// <summary>True once the index has reached the far end for the travel direction.</summary>
        public static bool AtEnd(int index, int direction, int count)
        {
            return direction >= 0 ? index >= count - 1 : index <= 0;
        }
    }
}
