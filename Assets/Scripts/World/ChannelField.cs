using UnityEngine;

namespace Spellships.World
{
    /// <summary>
    /// Immutable distance/height service built once from a <see cref="MapLayout"/>. It
    /// flattens every lane into one segment array so <see cref="Sample"/> is a single
    /// allocation-free loop, cheap enough to call from a ship's FixedUpdate every tick.
    /// </summary>
    public sealed class ChannelField
    {
        private readonly ChannelSegment[] segments;
        private readonly MapLayout map;

        public ChannelField(MapLayout map)
        {
            this.map = map;
            segments = BuildSegments(map);
        }

        private static ChannelSegment[] BuildSegments(MapLayout map)
        {
            int count = 0;
            if (map != null && map.lanes != null)
            {
                for (int i = 0; i < map.lanes.Length; i++)
                {
                    Lane lane = map.lanes[i];
                    if (lane != null && lane.waypoints != null && lane.waypoints.Length >= 2)
                    {
                        count += lane.waypoints.Length - 1;
                    }
                }
            }

            var segments = new ChannelSegment[count];
            int next = 0;
            if (map != null && map.lanes != null)
            {
                for (int i = 0; i < map.lanes.Length; i++)
                {
                    Lane lane = map.lanes[i];
                    if (lane == null || lane.waypoints == null || lane.waypoints.Length < 2)
                    {
                        continue;
                    }

                    float halfWidth = lane.width * 0.5f;
                    for (int j = 0; j < lane.waypoints.Length - 1; j++)
                    {
                        segments[next++] = new ChannelSegment(lane.waypoints[j], lane.waypoints[j + 1], halfWidth);
                    }
                }
            }

            return segments;
        }

        /// <summary>Signed distance to the nearest channel and the push-back direction; see
        /// <see cref="ChannelFieldMath.SignedDistance"/>.</summary>
        public float Sample(Vector2 xz, out Vector2 towardCenter)
        {
            return ChannelFieldMath.SignedDistance(xz, segments, out towardCenter);
        }

        /// <summary>Relief height of the terrain at a world XZ position.</summary>
        public float HeightAt(Vector2 xz)
        {
            float signed = ChannelFieldMath.SignedDistance(xz, segments, out _);
            float baseHeight = ChannelFieldMath.Height(signed, map.waterY, map.waterChannelDepth, map.landHeight, map.bankWidth);
            float hills = ChannelFieldMath.HillElevation(
                xz.x, xz.y, signed,
                map.hillHeight, map.hillFrequency, map.hillRampStart, map.hillRampWidth,
                map.hillOffset.x, map.hillOffset.y);
            float rim = ChannelFieldMath.RimElevation(
                xz.x, xz.y, map.worldCenter.x, map.worldCenter.y,
                map.worldSize.x * 0.5f, map.worldSize.y * 0.5f,
                map.rimStart, map.rimRamp, map.rimHeight, map.rimFrequency, map.rimJitter,
                map.hillOffset.x, map.hillOffset.y);
            return baseHeight + hills + rim;
        }
    }
}
