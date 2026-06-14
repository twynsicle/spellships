using System.Collections.Generic;
using System.IO;
using Spellships.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Spellships.Editor
{
    /// <summary>
    /// Scatters static decoration props (palms, trees, rocks, shoreline clutter) across the
    /// land so the plateaus read as a lived-in coast instead of a bare slab. Like
    /// <see cref="TerrainBaker"/> this is an edit-time, deterministic, re-runnable bake: it
    /// reads the same authored <see cref="MapLayout"/>, seats every prop on the current relief
    /// surface, and parents the lot under one <c>WorldDecor</c> object (rebuilt each run). The
    /// props are plain static scene geometry — no colliders (ships are kept off land by
    /// push-back, so decoration never needs to block anything) and no NetworkObject (identical
    /// on every peer because it's authored once into the saved scene, exactly like the terrain).
    ///
    /// Props are chosen by signed distance from the water: a tropical/pirate set (palms, rocks,
    /// barrels, bones — bound to the shared pirate atlas) hugs the shores, and a temperate set
    /// (leafy/pine trees, rocks — flat-colour FBX materials) fills the deep inland. The bands
    /// overlap so the transition blends rather than rings.
    ///
    /// ORDER MATTERS: run "Build World" -> "Bake Terrain From MapLayout" -> "Scatter Decoration".
    /// Props bake their Y from the relief at scatter time, so re-scatter after any terrain
    /// re-bake; the fixed seed reproduces the same XZ layout on the new surface.
    /// </summary>
    public static class DecorationScatter
    {
        private const string MapAssetPath = "Assets/Configs/MapLayout.asset";
        private const string PirateAtlasMaterial = "Assets/Art/Quaternius/PirateKit/Atlas_Pirate.mat";
        private const string PirateAtlasTexture = "Assets/Art/Quaternius/PirateKit/Atlas_Pirate.png";

        // Per-instance size wobble so a forest of one model doesn't look stamped.
        private const float HeightJitter = 0.18f;

        /// <summary>
        /// One scatterable prop. <see cref="MinDist"/>/<see cref="MaxDist"/> are the signed-distance
        /// band (metres inland from the water edge) the prop is eligible in; <see cref="TargetHeight"/>
        /// is the world height we fit the model to (the FBX import scale is normalised away, so this
        /// is the one intuitive size knob). <see cref="MaterialPath"/> set => bind that shared
        /// material to the model's renderers (pirate-atlas FBX import white otherwise); empty => keep
        /// the FBX's embedded flat-colour materials.
        /// </summary>
        private readonly struct Prop
        {
            public readonly string ModelPath;
            public readonly float Weight;
            public readonly float MinDist;
            public readonly float MaxDist;
            public readonly float TargetHeight;
            public readonly float SeatOffsetY;
            public readonly string MaterialPath;

            public Prop(string modelPath, float weight, float minDist, float maxDist,
                float targetHeight, float seatOffsetY, string materialPath)
            {
                ModelPath = modelPath;
                Weight = weight;
                MinDist = minDist;
                MaxDist = maxDist;
                TargetHeight = targetHeight;
                SeatOffsetY = seatOffsetY;
                MaterialPath = materialPath;
            }
        }

        private const string Pirate = "Assets/Art/Quaternius/PirateKit/FBX/";
        private const string Fantasy = "Assets/Art/Quaternius/FantasyRTS/FBX/";

        // First-pass, to-taste table (see ArtSetup for the same "art paths in code" precedent).
        // Tune target heights / weights / bands by eyeballing scene captures.
        private static readonly Prop[] Props =
        {
            // Near-shore tropical (pirate atlas), lining the channel banks.
            new Prop(Pirate + "Environment_PalmTree_1.fbx", 3f, 3f, 18f, 6.0f, 0f, PirateAtlasMaterial),
            new Prop(Pirate + "Environment_PalmTree_2.fbx", 3f, 3f, 18f, 6.5f, 0f, PirateAtlasMaterial),
            new Prop(Pirate + "Environment_PalmTree_3.fbx", 3f, 3f, 18f, 5.5f, 0f, PirateAtlasMaterial),
            new Prop(Pirate + "Environment_Rock_1.fbx", 2f, 3f, 18f, 1.6f, -0.15f, PirateAtlasMaterial),
            new Prop(Pirate + "Environment_Rock_2.fbx", 2f, 3f, 18f, 1.3f, -0.15f, PirateAtlasMaterial),
            new Prop(Pirate + "Environment_Rock_3.fbx", 1.5f, 3f, 18f, 1.1f, -0.15f, PirateAtlasMaterial),
            new Prop(Pirate + "Environment_Rock_5.fbx", 1.5f, 3f, 18f, 1.8f, -0.2f, PirateAtlasMaterial),

            // Shoreline clutter (band along the lower bank), for a lived-in coast. Weighted high
            // enough to actually compete with the palms/rocks sharing this band.
            new Prop(Pirate + "Prop_Barrel.fbx", 2.5f, 3f, 12f, 1.0f, -0.05f, PirateAtlasMaterial),
            new Prop(Pirate + "Prop_Chest_Closed.fbx", 1.5f, 3f, 12f, 0.7f, -0.05f, PirateAtlasMaterial),
            new Prop(Pirate + "Prop_Anchor.fbx", 1.5f, 3f, 12f, 1.2f, -0.05f, PirateAtlasMaterial),
            new Prop(Pirate + "Environment_LargeBones.fbx", 1.2f, 3f, 12f, 1.4f, -0.1f, PirateAtlasMaterial),
            new Prop(Pirate + "Environment_Skulls.fbx", 1.2f, 3f, 12f, 0.6f, -0.1f, PirateAtlasMaterial),
            new Prop(Pirate + "Environment_Dock.fbx", 1.0f, 3f, 7f, 0.6f, -0.1f, PirateAtlasMaterial),
            new Prop(Fantasy + "Barrel.fbx", 1.8f, 3f, 12f, 1.0f, -0.05f, null),
            new Prop(Fantasy + "Crate_Stack1.fbx", 1.5f, 3f, 12f, 1.0f, -0.05f, null),

            // Inland temperate (flat-colour FBX), filling the broad land between/outside the lanes.
            new Prop(Fantasy + "Resource_Tree1.fbx", 3f, 13f, 9999f, 5.0f, 0f, null),
            new Prop(Fantasy + "Resource_Tree2.fbx", 3f, 13f, 9999f, 5.5f, 0f, null),
            new Prop(Fantasy + "Resource_PineTree.fbx", 2.5f, 13f, 9999f, 6.0f, 0f, null),
            new Prop(Fantasy + "Resource_Tree_Group.fbx", 1.5f, 13f, 9999f, 6.0f, 0f, null),
            new Prop(Fantasy + "Rock.fbx", 1.5f, 13f, 9999f, 1.5f, -0.15f, null),
            new Prop(Fantasy + "Rock_Group.fbx", 1f, 13f, 9999f, 2.0f, -0.15f, null),
            new Prop(Fantasy + "Resource_Rock_1.fbx", 1.2f, 13f, 9999f, 1.2f, -0.15f, null),
            new Prop(Fantasy + "Resource_Rock_2.fbx", 1.2f, 13f, 9999f, 1.0f, -0.15f, null),
            new Prop(Fantasy + "Resource_Rock_3.fbx", 1f, 13f, 9999f, 1.4f, -0.15f, null),
        };

        [MenuItem("Spellships/Scatter Decoration")]
        public static void Scatter()
        {
            MapLayout map = AssetDatabase.LoadAssetAtPath<MapLayout>(MapAssetPath);
            if (map == null)
            {
                Debug.LogError($"DecorationScatter: no MapLayout at {MapAssetPath}.");
                return;
            }

            var field = new ChannelField(map);
            var rng = new System.Random(map.decorationSeed);
            var materialCache = new Dictionary<string, Material>();

            List<Vector2> avoid = BuildAvoidList(map);
            float clearanceSqr = map.decorationClearance * map.decorationClearance;

            GameObject decorRoot = RebuildDecorRoot();

            float spacing = Mathf.Max(2f, map.decorationSpacing);
            float originX = map.worldCenter.x - map.worldSize.x * 0.5f;
            float originZ = map.worldCenter.y - map.worldSize.y * 0.5f;
            int nx = Mathf.Max(1, Mathf.FloorToInt(map.worldSize.x / spacing));
            int nz = Mathf.Max(1, Mathf.FloorToInt(map.worldSize.y / spacing));

            int placed = 0;
            for (int j = 0; j < nz; j++)
            {
                for (int i = 0; i < nx; i++)
                {
                    // Jitter within the cell (two rng draws every cell — keeps the stream
                    // deterministic regardless of which cells get rejected below).
                    float x = originX + (i + (float)rng.NextDouble()) * spacing;
                    float z = originZ + (j + (float)rng.NextDouble()) * spacing;
                    var xz = new Vector2(x, z);

                    float d = field.Sample(xz, out _);
                    if (d < map.decorationShoreMargin)
                    {
                        continue;
                    }

                    if (TooClose(xz, avoid, clearanceSqr))
                    {
                        continue;
                    }

                    int prop = PickProp(rng, d);
                    if (prop < 0)
                    {
                        continue;
                    }

                    if (Place(Props[prop], xz, field.HeightAt(xz), rng, decorRoot.transform, materialCache))
                    {
                        placed++;
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(decorRoot.scene);
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            Debug.Log($"DecorationScatter: placed {placed} props from '{map.name}' (seed {map.decorationSeed}).");
        }

        private static List<Vector2> BuildAvoidList(MapLayout map)
        {
            var avoid = new List<Vector2> { map.friendlyBase, map.enemyBase };

            // Player ships spawn just inboard of the friendly base (see WorldSetup); keep that water-
            // adjacent staging area clear too.
            avoid.Add(new Vector2(0f, -140f));

            if (map.turrets != null)
            {
                for (int i = 0; i < map.turrets.Length; i++)
                {
                    avoid.Add(map.turrets[i].position);
                }
            }

            return avoid;
        }

        private static bool TooClose(Vector2 xz, List<Vector2> avoid, float clearanceSqr)
        {
            for (int i = 0; i < avoid.Count; i++)
            {
                if ((xz - avoid[i]).sqrMagnitude < clearanceSqr)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Weighted pick among props whose band contains <paramref name="d"/>; -1 if none.</summary>
        private static int PickProp(System.Random rng, float d)
        {
            float total = 0f;
            for (int i = 0; i < Props.Length; i++)
            {
                if (d >= Props[i].MinDist && d < Props[i].MaxDist)
                {
                    total += Props[i].Weight;
                }
            }

            if (total <= 0f)
            {
                return -1;
            }

            float roll = (float)rng.NextDouble() * total;
            for (int i = 0; i < Props.Length; i++)
            {
                if (d < Props[i].MinDist || d >= Props[i].MaxDist)
                {
                    continue;
                }

                roll -= Props[i].Weight;
                if (roll <= 0f)
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool Place(Prop prop, Vector2 xz, float terrainY, System.Random rng,
            Transform parent, Dictionary<string, Material> materialCache)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(prop.ModelPath);
            if (model == null)
            {
                Debug.LogWarning($"DecorationScatter: model not found, skipping: {prop.ModelPath}");
                return false;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.name = Path.GetFileNameWithoutExtension(prop.ModelPath);
            go.transform.SetParent(parent, false);

            // Compose with the FBX import transform (Quaternius bake their size + up-axis into it):
            // yaw spins the uprighted model about vertical without disturbing its height.
            Vector3 importScale = go.transform.localScale;
            Quaternion importRotation = go.transform.localRotation;
            float yaw = (float)rng.NextDouble() * 360f;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * importRotation;
            go.transform.localPosition = Vector3.zero;

            if (!TryGetRendererBounds(go, out Bounds baseBounds))
            {
                Object.DestroyImmediate(go);
                Debug.LogWarning($"DecorationScatter: no renderers, skipping: {prop.ModelPath}");
                return false;
            }

            // Fit to a world height (import scale normalised out), with a little per-instance wobble.
            float wobble = Mathf.Lerp(1f - HeightJitter, 1f + HeightJitter, (float)rng.NextDouble());
            float fit = prop.TargetHeight * wobble / Mathf.Max(1e-3f, baseBounds.size.y);
            go.transform.localScale = importScale * fit;

            // Seat on the relief: drop the model so its lowest point rests at the terrain surface,
            // regardless of where the FBX pivot sits. Parent is identity at the origin, so
            // localPosition is world position.
            go.transform.localPosition = new Vector3(xz.x, 0f, xz.y);
            TryGetRendererBounds(go, out Bounds seated);
            float deltaY = terrainY + prop.SeatOffsetY - seated.min.y;
            go.transform.localPosition = new Vector3(xz.x, deltaY, xz.y);

            if (!string.IsNullOrEmpty(prop.MaterialPath))
            {
                Material material = ResolveMaterial(prop.MaterialPath, materialCache);
                if (material != null)
                {
                    foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>())
                    {
                        // Fill every slot: the whole model lives on the one atlas, and some pirate
                        // FBX split into multiple submeshes (slot 0 alone would leave parts white).
                        var slots = renderer.sharedMaterials;
                        for (int k = 0; k < slots.Length; k++)
                        {
                            slots[k] = material;
                        }

                        renderer.sharedMaterials = slots;
                    }
                }
            }

            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            return true;
        }

        private static bool TryGetRendererBounds(GameObject go, out Bounds bounds)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                bounds = default;
                return false;
            }

            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return true;
        }

        private static Material ResolveMaterial(string path, Dictionary<string, Material> cache)
        {
            if (cache.TryGetValue(path, out Material cached))
            {
                return cached;
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null && path == PirateAtlasMaterial)
            {
                material = CreatePirateAtlasMaterial();
            }

            if (material == null)
            {
                Debug.LogWarning($"DecorationScatter: material not found, keeping embedded: {path}");
            }

            cache[path] = material;
            return material;
        }

        // The pirate FBX share one palette atlas but import their "Atlas" material with the texture
        // unbound (renders white). Mirror ArtSetup: bind it once on a shared material the props reuse.
        private static Material CreatePirateAtlasMaterial()
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(PirateAtlasTexture);
            if (texture != null)
            {
                material.SetTexture("_BaseMap", texture);
            }
            else
            {
                Debug.LogError($"DecorationScatter: pirate atlas texture missing: {PirateAtlasTexture}");
            }

            AssetDatabase.CreateAsset(material, PirateAtlasMaterial);
            return material;
        }

        private static GameObject RebuildDecorRoot()
        {
            GameObject root = GameObject.Find("WorldDecor");
            if (root == null)
            {
                root = new GameObject("WorldDecor");
                Undo.RegisterCreatedObjectUndo(root, "Create WorldDecor");
            }
            else
            {
                // Clear last run's props so re-scattering replaces rather than stacks.
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
                }
            }

            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            return root;
        }
    }
}
