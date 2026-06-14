using System;
using Spellships.Combat;
using UnityEngine;

namespace Spellships.World
{
    /// <summary>
    /// One channel ("lane") of the map: a polyline of world XZ points the water flows
    /// along, plus how wide that channel is. The same polyline is the carve mask for
    /// the water in the baked terrain, the centerline ships are pushed back toward, and
    /// the route creeps march. Ordered from the friendly base to the enemy base.
    /// </summary>
    [Serializable]
    public class Lane
    {
        [Tooltip("Label for readability in the inspector.")]
        public string name;

        [Tooltip("Channel centerline as world XZ points, ordered friendly base -> enemy base.")]
        public Vector2[] waypoints;

        [Tooltip("Channel width in world units. Sand banks rise outside this; widen it for more combat room.")]
        public float width = 14f;
    }

    /// <summary>A turret placement: where it sits (world XZ) and which side it defends.</summary>
    [Serializable]
    public class TurretSite
    {
        public Vector2 position;
        public Team team;
    }

    /// <summary>
    /// The single authored source of truth for the world. Lanes define the water; a
    /// few relief parameters turn distance-from-water into grass plateaus and sloped
    /// sandy banks; bases and turret sites place the structures. Everything else
    /// (terrain mesh, shores, ship push-back, creep routes, turret spawns) is derived
    /// from this asset, so reshaping the map means editing data here, not geometry.
    /// </summary>
    [CreateAssetMenu(fileName = "MapLayout", menuName = "Spellships/Map Layout")]
    public class MapLayout : ScriptableObject
    {
        [Header("World bounds & grid")]
        [Tooltip("XZ extent of the playable area, centered on World Center.")]
        public Vector2 worldSize = new Vector2(300f, 360f);

        public Vector2 worldCenter = Vector2.zero;

        [Tooltip("Metres between terrain mesh vertices. Smaller = smoother shores but more vertices.")]
        public float gridResolution = 2f;

        [Header("Relief")]
        [Tooltip("Height of the water surface. Kept at 0 so ability ground-aim (which assumes y=0) is unaffected.")]
        public float waterY = 0f;

        [Tooltip("How far below the water surface the channel floor sits.")]
        public float waterChannelDepth = 1f;

        [Tooltip("Height of the grass plateaus above the water surface.")]
        public float landHeight = 6f;

        [Tooltip("Horizontal run of the sloped sandy bank between water and plateau.")]
        public float bankWidth = 8f;

        [Header("Shore / colours")]
        public Color grassColor = new Color(0.30f, 0.55f, 0.25f);

        [Tooltip("The yellow shore colour painted on the bank slopes and channel bed.")]
        public Color sandColor = new Color(0.85f, 0.78f, 0.45f);

        [Tooltip("Height above the water surface at which sand gives way to grass.")]
        public float sandHeight = 1.5f;

        [Tooltip("Vertical half-width (m) of the sand->grass blend band, centred on Sand Height. " +
                 "0 = a hard line; larger = a softer, wider beach. Re-bake to apply.")]
        public float shoreBlend = 1.2f;

        [Header("Lanes")]
        public Lane[] lanes;

        [Header("Bases")]
        public Vector2 friendlyBase = new Vector2(0f, -150f);
        public Vector2 enemyBase = new Vector2(0f, 150f);

        [Header("Turrets")]
        public TurretSite[] turrets;
    }
}
