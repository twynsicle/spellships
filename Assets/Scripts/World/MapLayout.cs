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

        [Tooltip("Base height of the grass plateaus above the water surface (before rolling hills).")]
        public float landHeight = 4f;

        [Tooltip("Horizontal run of the sloped sandy bank between water and plateau. Wider = gentler, lower beaches.")]
        public float bankWidth = 14f;

        [Tooltip("Peak height of the rolling hills added on top of the plateau. 0 = a dead-flat plateau. " +
                 "Keep modest: terrain height also seats turrets, so tall hills can leave them perched.")]
        public float hillHeight = 2f;

        [Tooltip("Spatial frequency of the hills (1/wavelength in metres). Lower = broad rolling hills; " +
                 "higher = small, busy bumps that fight the low-poly look.")]
        public float hillFrequency = 0.03f;

        [Tooltip("Metres inland (signed distance from water) before hills begin. Keep >= Bank Width so the " +
                 "beach slope stays clean and hills roll only on the plateau.")]
        public float hillRampStart = 14f;

        [Tooltip("Metres over which the hills fade from flat (at the shore) to full height inland.")]
        public float hillRampWidth = 25f;

        [Tooltip("Large fractional offset into the noise field so the map clears Perlin's mirror-symmetry " +
                 "about the world origin (otherwise a ridge appears down x=0/z=0).")]
        public Vector2 hillOffset = new Vector2(1000.37f, 1000.37f);

        [Header("Shore / colours")]
        public Color grassColor = new Color(0.30f, 0.55f, 0.25f);

        [Tooltip("The yellow shore colour painted on the bank slopes and channel bed.")]
        public Color sandColor = new Color(0.85f, 0.78f, 0.45f);

        [Tooltip("Height above the water surface at which sand gives way to grass.")]
        public float sandHeight = 1.5f;

        [Tooltip("Vertical half-width (m) of the sand->grass blend band, centred on Sand Height. " +
                 "0 = a hard line; larger = a softer, wider beach. Re-bake to apply.")]
        public float shoreBlend = 1.2f;

        [Header("Winter ground")]
        [Tooltip("Off-white snow that blankets flat ground. Kept slightly blue so it reads cold; " +
                 "the volume grade tints its shadows toward purple.")]
        public Color snowColor = new Color(0.84f, 0.86f, 0.90f);

        [Tooltip("Dark grey rock that shows on steep faces and along the waterline.")]
        public Color rockColor = new Color(0.30f, 0.31f, 0.345f);

        [Tooltip("Desaturated earth (muted green-brown) that peeks through the snow on the banks.")]
        public Color dirtColor = new Color(0.32f, 0.31f, 0.24f);

        [Tooltip("Slope in degrees below which flat ground reads as full snow.")]
        public float snowSlopeMin = 18f;

        [Tooltip("Slope in degrees above which snow gives way entirely to rock/earth.")]
        public float snowSlopeMax = 34f;

        [Tooltip("Height above the water (m) below which banks read as bare rocky/earthy shore with little snow.")]
        public float snowShoreHeight = 0.8f;

        [Tooltip("World frequency (1/m) of the snow-patch break-up noise. Higher = smaller, busier patches.")]
        public float snowNoiseFrequency = 0.12f;

        [Range(0f, 1f)]
        [Tooltip("How strongly the noise lets earth/rock peek through the snow. 0 = even blanket, 1 = very patchy.")]
        public float snowPatchiness = 0.45f;

        [Header("Enclosing mountains (perimeter)")]
        [Tooltip("Metres of extra terrain baked beyond World Size on every side. The playable area is " +
                 "unchanged; this margin is where the enclosing mountains rise to hide the open-water horizon. " +
                 "Larger = a wider, deeper mountain backdrop (and a heavier baked mesh). 0 = no margin/ring.")]
        public float bakeMargin = 200f;

        [Tooltip("Metres between terrain vertices in the mountain margin (outside the play area). Coarser than " +
                 "Grid Resolution to keep the enclosing ring cheap — the distant mountains don't need fine detail.")]
        public float marginGridResolution = 8f;

        [Tooltip("Metres outside the playable rectangle before the mountains begin rising, so the flat shelf " +
                 "between the play area and the slopes stays thin.")]
        public float rimStart = 8f;

        [Tooltip("Metres over which the mountains ramp from the shelf up to full height.")]
        public float rimRamp = 150f;

        [Tooltip("Peak height (m) of the enclosing mountains above the water — tall enough to occlude the " +
                 "horizon ocean from the play camera. 0 disables the ring (back to open water to the skybox).")]
        public float rimHeight = 58f;

        [Tooltip("World frequency (1/m) of the mountain ridge noise. Lower = broad massifs; higher = busier peaks.")]
        public float rimFrequency = 0.011f;

        [Range(0f, 1f)]
        [Tooltip("How deeply the ridge noise cuts the mountains' height (0 = a smooth even wall, 1 = deep " +
                 "valleys between peaks). A floor is kept so the ring always occludes the horizon.")]
        public float rimJitter = 0.5f;

        [Header("Lanes")]
        public Lane[] lanes;

        [Header("Bases")]
        public Vector2 friendlyBase = new Vector2(0f, -150f);
        public Vector2 enemyBase = new Vector2(0f, 150f);

        [Header("Turrets")]
        public TurretSite[] turrets;

        [Header("Decoration")]
        [Tooltip("Grid cell (m) for the jittered scatter of decoration props. Smaller = denser decoration.")]
        public float decorationSpacing = 14f;

        [Tooltip("Minimum signed distance (m) from the water a prop must sit, so nothing lands in the surf.")]
        public float decorationShoreMargin = 3f;

        [Tooltip("Props are kept this far (m) clear of bases, turret sites, and the player spawn.")]
        public float decorationClearance = 12f;

        [Tooltip("Seed for the deterministic scatter — same seed re-bakes the identical layout.")]
        public int decorationSeed = 12345;
    }
}
