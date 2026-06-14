using System.Collections.Generic;
using NUnit.Framework;
using Spellships.World;
using UnityEngine;

namespace Spellships.Tests.EditMode
{
    // Exercises ChannelField's lane -> segment flattening (the private BuildSegments) through
    // its public surface: Sample reads only the built segments, so the signed distance it
    // returns reflects which lanes were turned into segments and with what half-width.
    public class ChannelFieldTests
    {
        private readonly List<MapLayout> created = new List<MapLayout>();

        [TearDown]
        public void DestroyCreated()
        {
            foreach (MapLayout map in created)
            {
                if (map != null)
                {
                    Object.DestroyImmediate(map);
                }
            }

            created.Clear();
        }

        private MapLayout MakeMap(Lane[] lanes)
        {
            MapLayout map = ScriptableObject.CreateInstance<MapLayout>();
            map.lanes = lanes;
            created.Add(map);
            return map;
        }

        private static Lane MakeLane(float width, params Vector2[] waypoints)
        {
            return new Lane { width = width, waypoints = waypoints };
        }

        [Test]
        public void Sample_NullLanes_ReturnsInfinity()
        {
            var field = new ChannelField(MakeMap(null));

            float distance = field.Sample(Vector2.zero, out Vector2 toward);

            Assert.AreEqual(float.PositiveInfinity, distance);
            Assert.AreEqual(Vector2.zero, toward);
        }

        [Test]
        public void Sample_SkipsNullLane()
        {
            Lane valid = MakeLane(10f, new Vector2(0f, -10f), new Vector2(0f, 10f));
            var field = new ChannelField(MakeMap(new Lane[] { null, valid }));

            // A null lane in the array must be skipped, not dereferenced; only the valid lane
            // contributes, so 2m off its centerline reads as 2 - half-width 5 = -3.
            float distance = field.Sample(new Vector2(2f, 0f), out _);

            Assert.AreEqual(-3f, distance, 1e-4f);
        }

        [Test]
        public void Sample_SkipsLaneWithFewerThanTwoWaypoints()
        {
            // A single-waypoint lane and a null-waypoints lane can't form a segment and are
            // dropped; placing the single waypoint right on the sample point proves it's ignored
            // (the result comes purely from the valid lane).
            Lane oneWaypoint = MakeLane(10f, new Vector2(2f, 0f));
            var nullWaypoints = new Lane { width = 10f, waypoints = null };
            Lane valid = MakeLane(10f, new Vector2(0f, -10f), new Vector2(0f, 10f));
            var field = new ChannelField(MakeMap(new Lane[] { oneWaypoint, nullWaypoints, valid }));

            float distance = field.Sample(new Vector2(2f, 0f), out _);

            Assert.AreEqual(-3f, distance, 1e-4f);
        }

        [Test]
        public void Sample_BuildsSegmentFromWaypoints_HalfWidthAndDirection()
        {
            Lane lane = MakeLane(10f, new Vector2(0f, -10f), new Vector2(0f, 10f));
            var field = new ChannelField(MakeMap(new Lane[] { lane }));

            // Inside the channel: 2m from the centerline, half-width 5 -> -3 (negative = in water).
            float inside = field.Sample(new Vector2(2f, 0f), out _);
            Assert.AreEqual(-3f, inside, 1e-4f);

            // Over the bank: 8m from the centerline -> +3, pushed back toward the -X centerline.
            float outside = field.Sample(new Vector2(8f, 0f), out Vector2 toward);
            Assert.AreEqual(3f, outside, 1e-4f);
            Assert.Less(toward.x, 0f);
            Assert.AreEqual(0f, toward.y, 1e-4f);
        }

        [Test]
        public void Sample_MultiSegmentLane_PicksNearestSegment()
        {
            // Three waypoints -> two segments from one lane (the inner flattening loop). The
            // point is nearest the vertical second segment: 3m off it, half-width 2 -> +1.
            Lane bent = MakeLane(4f, new Vector2(-10f, 0f), new Vector2(0f, 0f), new Vector2(0f, 10f));
            var field = new ChannelField(MakeMap(new Lane[] { bent }));

            float distance = field.Sample(new Vector2(3f, 5f), out _);

            Assert.AreEqual(1f, distance, 1e-4f);
        }

        [Test]
        public void Sample_MultipleLanes_NearestLaneWins()
        {
            // Two separate lanes (the outer concatenation loop) with different widths; the
            // nearer lane B decides the result: 6m off its centerline, half-width 4 -> +2.
            Lane laneA = MakeLane(4f, new Vector2(-50f, -10f), new Vector2(-50f, 10f));
            Lane laneB = MakeLane(8f, new Vector2(0f, -10f), new Vector2(0f, 10f));
            var field = new ChannelField(MakeMap(new Lane[] { laneA, laneB }));

            float distance = field.Sample(new Vector2(6f, 0f), out _);

            Assert.AreEqual(2f, distance, 1e-4f);
        }
    }
}
