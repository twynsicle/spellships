using System;
using System.Collections.Generic;
using UnityEngine;

namespace Spellships.Combat
{
    /// <summary>
    /// Pure helper for picking the closest candidate within range. Kept free of
    /// MonoBehaviour/NetworkBehaviour state so it can be unit tested without a
    /// running scene or network.
    /// </summary>
    public static class NearestTargetFinder
    {
        /// <summary>
        /// Returns the candidate closest to <paramref name="from"/> whose distance
        /// is within <paramref name="maxRange"/>, or <c>null</c> if none qualify.
        /// On ties the earliest candidate in the list wins.
        /// </summary>
        /// <param name="positionOf">Maps a candidate to its world position.</param>
        /// <param name="filter">Optional predicate; candidates it rejects are skipped.</param>
        public static T FindNearest<T>(
            Vector3 from,
            IReadOnlyList<T> candidates,
            float maxRange,
            Func<T, Vector3> positionOf,
            Func<T, bool> filter = null) where T : class
        {
            if (candidates == null || positionOf == null)
            {
                return null;
            }

            float maxRangeSqr = maxRange * maxRange;
            float bestSqr = float.PositiveInfinity;
            T nearest = null;

            for (int i = 0; i < candidates.Count; i++)
            {
                T candidate = candidates[i];
                if (candidate == null || (filter != null && !filter(candidate)))
                {
                    continue;
                }

                float sqrDistance = (positionOf(candidate) - from).sqrMagnitude;
                if (sqrDistance > maxRangeSqr)
                {
                    continue;
                }

                if (sqrDistance < bestSqr)
                {
                    bestSqr = sqrDistance;
                    nearest = candidate;
                }
            }

            return nearest;
        }
    }
}
