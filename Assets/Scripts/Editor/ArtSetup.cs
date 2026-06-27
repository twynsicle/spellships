using System.IO;
using Spellships.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Spellships.Editor
{
    /// <summary>
    /// Swaps the placeholder primitive meshes on the gameplay prefabs for the Quaternius
    /// low-poly models. Each prefab keeps its collider / Rigidbody / network + gameplay
    /// components on the root; the art is parented as a uniformly scaled <c>Visual</c>
    /// child so the model is never squashed by the root's gameplay scale. The root's old
    /// non-uniform scale is folded into the collider so physics/targeting are preserved
    /// (ship, creep) or refit to the larger structure (outpost, turret).
    ///
    /// Re-runnable: it rebuilds the Visual child and re-applies the root each run, so the
    /// per-model scale/yaw/offset table below is the one place to tune placement.
    /// </summary>
    public static class ArtSetup
    {
        private struct ArtSwap
        {
            public string prefabPath;
            public string modelPath;
            public float scale;
            public float yaw;
            public Vector3 offset;
            public Vector3 boxSize;
            public Vector3 boxCenter;
            public float capRadius;
            public float capHeight;
            public Vector3 capCenter;
            public string materialPath;
            public string[] accentMaterials;
            public bool doubleSidedSail;
        }

        private const string PirateAtlasMaterial = "Assets/Art/Quaternius/PirateKit/Atlas_Pirate.mat";
        private const string PirateAtlasTexture = "Assets/Art/Quaternius/PirateKit/Atlas_Pirate.png";
        private const string EnemySailMaterial = "Assets/Art/Quaternius/Ships/EnemySail_DoubleSided.mat";

        [MenuItem("Spellships/Setup/Apply Quaternius Art")]
        public static void Apply()
        {
            EnsureAtlasMaterial();

            var swaps = new[]
            {
                new ArtSwap
                {
                    prefabPath = "Assets/Prefabs/Ship.prefab",
                    modelPath = "Assets/Art/Quaternius/PirateKit/FBX/Ship_Large.fbx",
                    scale = 0.20f, yaw = 270f, offset = new Vector3(0f, -0.25f, 0f),
                    boxSize = new Vector3(1f, 0.5f, 2f), boxCenter = Vector3.zero,
                    materialPath = PirateAtlasMaterial,
                },
                new ArtSwap
                {
                    prefabPath = "Assets/Prefabs/Enemy.prefab",
                    modelPath = "Assets/Art/Quaternius/Ships/FBX/BoatWSail.fbx",
                    scale = 1.5f, yaw = 0f, offset = new Vector3(0f, -0.15f, 0f),
                    boxSize = new Vector3(1f, 1f, 1f), boxCenter = Vector3.zero,
                    accentMaterials = new[] { "Sail" },
                    doubleSidedSail = true,
                },
                new ArtSwap
                {
                    prefabPath = "Assets/Prefabs/Outpost.prefab",
                    modelPath = "Assets/Art/Quaternius/FantasyRTS/FBX/Port_SecondAge_Level3.fbx",
                    scale = 1.8f, yaw = 0f, offset = new Vector3(0f, -0.3f, 0f),
                    boxSize = new Vector3(4.5f, 3f, 5f), boxCenter = new Vector3(0f, 1.2f, 0.5f),
                    accentMaterials = new[] { "Main" },
                },
                new ArtSwap
                {
                    prefabPath = "Assets/Prefabs/Turret.prefab",
                    modelPath = "Assets/Art/Quaternius/FantasyRTS/FBX/WatchTower_FirstAge_Level3.fbx",
                    scale = 2.5f, yaw = 0f, offset = Vector3.zero,
                    capRadius = 0.8f, capHeight = 4f, capCenter = new Vector3(0f, 2f, 0f),
                    accentMaterials = new[] { "Main" },
                },
            };

            foreach (var s in swaps)
            {
                ApplySwap(s);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[art] Apply Quaternius Art complete.");
        }

        private static void ApplySwap(ArtSwap s)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(s.modelPath);
            if (model == null)
            {
                Debug.LogError($"[art] model not found: {s.modelPath}");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(s.prefabPath);
            try
            {
                root.transform.localScale = Vector3.one;

                RemoveIfPresent<MeshFilter>(root);
                RemoveIfPresent<MeshRenderer>(root);

                BoxCollider box = root.GetComponent<BoxCollider>();
                if (box != null)
                {
                    box.size = s.boxSize;
                    box.center = s.boxCenter;
                }

                CapsuleCollider capsule = root.GetComponent<CapsuleCollider>();
                if (capsule != null)
                {
                    capsule.radius = s.capRadius;
                    capsule.height = s.capHeight;
                    capsule.center = s.capCenter;
                }

                Transform existing = root.transform.Find("Visual");
                if (existing != null)
                {
                    Object.DestroyImmediate(existing.gameObject);
                }

                var visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);

                // Quaternius FBX bake their size (cm geometry) and up-axis into the import
                // transform, so compose with it rather than overwrite: s.scale is then a fraction
                // of the imported size, and s.yaw spins the already-uprighted model about vertical.
                Vector3 importScale = visual.transform.localScale;
                Quaternion importRotation = visual.transform.localRotation;
                visual.transform.localPosition = s.offset;
                visual.transform.localRotation = Quaternion.Euler(0f, s.yaw, 0f) * importRotation;
                visual.transform.localScale = importScale * s.scale;

                if (!string.IsNullOrEmpty(s.materialPath))
                {
                    Material material = AssetDatabase.LoadAssetAtPath<Material>(s.materialPath);
                    if (material != null)
                    {
                        foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>())
                        {
                            renderer.sharedMaterial = material;
                        }
                    }
                }

                if (s.doubleSidedSail)
                {
                    MakeSailsDoubleSided(visual);
                }

                ConfigureTeamColor(root, s.accentMaterials);

                PrefabUtility.SaveAsPrefabAsset(root, s.prefabPath);
                Debug.Log($"[art] {s.prefabPath} <- {Path.GetFileName(s.modelPath)}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // The PirateKit FBX share one palette atlas, but Unity imports their "Atlas" material
        // without binding the texture, so the hulls come in white. Bind it once on a shared
        // material the swaps assign to the pirate models' renderers. Modified in place (never
        // deleted) so the material GUID stays stable and prefab references survive a re-run.
        private static void EnsureAtlasMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(PirateAtlasMaterial);
            if (material == null)
            {
                material = new Material(HdrpLit);
                AssetDatabase.CreateAsset(material, PirateAtlasMaterial);
            }
            else
            {
                material.shader = HdrpLit;
            }

            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(PirateAtlasTexture);
            if (texture != null)
            {
                material.SetTexture("_BaseColorMap", texture);
            }
            else
            {
                Debug.LogError($"[art] pirate atlas texture missing: {PirateAtlasTexture}");
            }

            // Sails and flags are single-quad geometry; render both faces so they aren't
            // see-through from behind. (The closed hull is unaffected — its backfaces never show.)
            MakeDoubleSided(material);
            EditorUtility.SetDirty(material);
        }

        // The boat's sail is a single-quad mesh with one-sided normals, so it vanishes when
        // viewed from behind. Its material is embedded in the FBX (not editable in place), so
        // mirror it into a project material with double-sided culling and bind that to the sail
        // slot. Re-runnable: the created asset is reused on later runs. Named so it still contains
        // "Sail", so TeamColorAccent (which matches the slot by that substring) keeps tinting it.
        private static void MakeSailsDoubleSided(GameObject visual)
        {
            Material doubleSided = AssetDatabase.LoadAssetAtPath<Material>(EnemySailMaterial);
            // An existing sail material from a prior (URP) run must be re-pointed at HDRP/Lit,
            // preserving its look, so it doesn't render magenta.
            if (doubleSided != null)
            {
                UpgradeSailToHdrp(doubleSided);
            }
            bool matched = false;

            foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>())
            {
                Material[] mats = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].name.Contains("Sail"))
                    {
                        continue;
                    }

                    doubleSided ??= CreateDoubleSidedSail(mats[i]);
                    mats[i] = doubleSided;
                    changed = true;
                    matched = true;
                }

                if (changed)
                {
                    renderer.sharedMaterials = mats;
                }
            }

            if (!matched)
            {
                Debug.LogWarning($"[art] no 'Sail' material on {visual.name}; sail stays single-sided.");
            }
        }

        private static Material CreateDoubleSidedSail(Material source)
        {
            var mat = new Material(HdrpLit);
            // Carry over the look (stripes / colour) from the embedded sail material, mapping
            // whatever source property layout it has (URP _BaseMap / legacy _MainTex) onto HDRP's.
            mat.SetTexture("_BaseColorMap", ReadBaseTexture(source));
            mat.SetColor("_BaseColor", ReadBaseColor(source));
            MakeDoubleSided(mat);
            AssetDatabase.CreateAsset(mat, EnemySailMaterial);
            return mat;
        }

        // Re-point an existing sail material at HDRP/Lit while keeping its current texture/colour,
        // so a material authored on the old URP pipeline survives the migration GUID-stable.
        private static void UpgradeSailToHdrp(Material mat)
        {
            Texture baseTex = ReadBaseTexture(mat);
            Color baseColor = ReadBaseColor(mat);
            mat.shader = HdrpLit;
            if (baseTex != null)
            {
                mat.SetTexture("_BaseColorMap", baseTex);
            }
            mat.SetColor("_BaseColor", baseColor);
            MakeDoubleSided(mat);
            EditorUtility.SetDirty(mat);
        }

        private static Shader HdrpLit => Shader.Find("HDRP/Lit");

        // HDRP expresses two-sided rendering through cull props + keywords rather than URP's single
        // _Cull float; HDMaterial.ValidateMaterial regenerates the keywords/passes from the props.
        private static void MakeDoubleSided(Material mat)
        {
            mat.SetFloat("_DoubleSidedEnable", 1f);
            mat.SetFloat("_DoubleSidedNormalMode", 1f);
            mat.SetFloat("_CullMode", 0f);
            mat.SetFloat("_CullModeForward", 0f);
            mat.doubleSidedGI = true;
            HDMaterial.ValidateMaterial(mat);
        }

        private static Texture ReadBaseTexture(Material m)
        {
            if (m.HasProperty("_BaseColorMap") && m.GetTexture("_BaseColorMap") != null) return m.GetTexture("_BaseColorMap");
            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) return m.GetTexture("_BaseMap");
            if (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null) return m.GetTexture("_MainTex");
            return null;
        }

        private static Color ReadBaseColor(Material m)
        {
            if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
            if (m.HasProperty("_Color")) return m.GetColor("_Color");
            return Color.white;
        }

        // Attaches the shared TeamColorAccent (tinting only the model's accent slots by team) and
        // drops the legacy per-unit Enemy tint component the creep used to carry.
        private static void ConfigureTeamColor(GameObject root, string[] accentMaterials)
        {
            foreach (MonoBehaviour behaviour in root.GetComponents<MonoBehaviour>())
            {
                if (behaviour != null && behaviour.GetType().Name == "Enemy")
                {
                    Object.DestroyImmediate(behaviour, true);
                }
            }

            if (accentMaterials == null || accentMaterials.Length == 0)
            {
                return;
            }

            TeamColorAccent accent = root.GetComponent<TeamColorAccent>();
            if (accent == null)
            {
                accent = root.AddComponent<TeamColorAccent>();
            }

            var so = new SerializedObject(accent);
            SerializedProperty array = so.FindProperty("accentMaterials");
            array.arraySize = accentMaterials.Length;
            for (int i = 0; i < accentMaterials.Length; i++)
            {
                array.GetArrayElementAtIndex(i).stringValue = accentMaterials[i];
            }

            // Re-stamp the team colours from the shared palette so existing prefabs pick up changes.
            so.FindProperty("friendlyTint").colorValue = TeamPalette.Friendly;
            so.FindProperty("enemyTint").colorValue = TeamPalette.Enemy;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void RemoveIfPresent<T>(GameObject go) where T : Component
        {
            T component = go.GetComponent<T>();
            if (component != null)
            {
                Object.DestroyImmediate(component, true);
            }
        }
    }
}
