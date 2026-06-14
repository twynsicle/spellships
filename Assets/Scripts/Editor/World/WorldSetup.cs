using System;
using System.Collections.Generic;
using Spellships.Combat;
using Spellships.Configs;
using Spellships.Enemies;
using Spellships.Ship;
using Spellships.UI;
using Spellships.World;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Spellships.Editor
{
    /// <summary>
    /// One-shot editor utility that authors the data and wiring for the land/water
    /// world: the config assets, the <see cref="MapLayout"/>, the turret prefab, the
    /// weapon/route/push-back components on the ship and creep prefabs, and the scene
    /// objects (WorldRoot, repositioned outposts, player spawn, minimap extent). Kept as
    /// a re-runnable menu command so the setup is reproducible and reviewable rather than
    /// a pile of one-off calls. Run "Spellships/Setup/Build World", then
    /// "Spellships/Bake Terrain From MapLayout".
    /// </summary>
    public static class WorldSetup
    {
        [MenuItem("Spellships/Setup/Build World")]
        public static void BuildWorld()
        {
            GameObject projectile = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Projectile.prefab");

            UnitConfig unitConfig = MakeAsset<UnitConfig>("Assets/Configs/UnitConfig.asset", a =>
            {
                a.moveSpeed = 4f;
            });
            PushbackConfig pushbackConfig = MakeAsset<PushbackConfig>("Assets/Configs/PushbackConfig.asset", a =>
            {
                a.startDistance = 0.6f;
                a.forceGain = 45f;
                a.maxForce = 80f;
            });
            WeaponConfig creepWeapon = MakeAsset<WeaponConfig>("Assets/Configs/CreepWeapon.asset", a =>
            {
                a.range = 10f;
                a.fireCooldown = 1.2f;
                a.damage = 6f;
                a.targetTurrets = false; // creeps ignore towers (don't target or damage them)
                a.projectilePrefab = projectile;
                a.projectileSpeed = 16f;
                a.projectileLifetime = 3f;
            });
            WeaponConfig turretWeapon = MakeAsset<WeaponConfig>("Assets/Configs/TurretWeapon.asset", a =>
            {
                a.range = 22f;
                a.fireCooldown = 1.5f;
                a.damage = 14f;
                a.projectilePrefab = projectile;
                a.projectileSpeed = 22f;
                a.projectileLifetime = 3.5f;
            });

            MapLayout map = CreateMap();
            GameObject turretPrefab = BuildTurretPrefab(turretWeapon);

            AddComponentsToPrefab("Assets/Prefabs/Enemy.prefab", go =>
            {
                SetRef(GetOrAdd<WeaponController>(go), "config", creepWeapon);
                SetRef(GetOrAdd<RouteFollower>(go), "config", unitConfig);
            });
            AddComponentsToPrefab("Assets/Prefabs/Ship.prefab", go =>
            {
                SetRef(GetOrAdd<ChannelPushback>(go), "config", pushbackConfig);
            });
            RegisterNetworkPrefab(turretPrefab);

            BuildScene(map, turretPrefab);

            AssetDatabase.SaveAssets();
            Debug.Log($"[wf] BuildWorld complete: lanes={map.lanes.Length}, turrets={map.turrets.Length}.");
        }

        private static MapLayout CreateMap()
        {
            const string path = "Assets/Configs/MapLayout.asset";
            MapLayout map = AssetDatabase.LoadAssetAtPath<MapLayout>(path);
            bool created = map == null;
            if (created)
            {
                map = ScriptableObject.CreateInstance<MapLayout>();
            }

            map.worldSize = new Vector2(300f, 360f);
            map.worldCenter = Vector2.zero;
            map.gridResolution = 2f;
            map.waterY = 0f;
            map.waterChannelDepth = 1f;
            map.landHeight = 4f;
            map.bankWidth = 14f;
            map.hillHeight = 2f;
            map.hillFrequency = 0.03f;
            map.hillRampStart = 14f;
            map.hillRampWidth = 25f;
            map.hillOffset = new Vector2(1000.37f, 1000.37f);
            map.sandHeight = 1.5f;
            map.shoreBlend = 1.2f;
            map.grassColor = new Color(0.30f, 0.55f, 0.25f);
            map.sandColor = new Color(0.85f, 0.78f, 0.45f);
            map.friendlyBase = new Vector2(0f, -150f);
            map.enemyBase = new Vector2(0f, 150f);
            map.decorationSpacing = 14f;
            map.decorationShoreMargin = 3f;
            map.decorationClearance = 12f;
            map.decorationSeed = 12345;

            map.lanes = new[]
            {
                MakeLane("Mid", 16f, new[] { XZ(0, -150), XZ(0, -75), XZ(0, 0), XZ(0, 75), XZ(0, 150) }),
                MakeLane("West", 14f, new[] { XZ(0, -150), XZ(-60, -110), XZ(-90, -40), XZ(-90, 40), XZ(-60, 110), XZ(0, 150) }),
                MakeLane("East", 14f, new[] { XZ(0, -150), XZ(60, -110), XZ(90, -40), XZ(90, 40), XZ(60, 110), XZ(0, 150) }),
            };

            var turrets = new List<TurretSite>();
            AddSites(turrets, new float[,] { { -22, -118 }, { 22, -118 }, { -50, -72 }, { 50, -72 }, { -112, -58 }, { 112, -58 }, { -22, -55 }, { 22, -55 } });
            AddSites(turrets, new float[,] { { -22, 118 }, { 22, 118 }, { -50, 72 }, { 50, 72 }, { -112, 58 }, { 112, 58 }, { -22, 55 }, { 22, 55 } });
            map.turrets = turrets.ToArray();

            if (created)
            {
                AssetDatabase.CreateAsset(map, path);
            }
            else
            {
                EditorUtility.SetDirty(map);
            }

            return map;
        }

        private static GameObject BuildTurretPrefab(WeaponConfig turretWeapon)
        {
            const string path = "Assets/Prefabs/Turret.prefab";

            // The turret prefab now owns its model + tuned collider (see ArtSetup); only build the
            // primitive fallback when it's missing, so re-running Build World never clobbers the art.
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }

            GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            temp.name = "Turret";
            temp.transform.localScale = new Vector3(2f, 1.5f, 2f);

            Material material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Outpost.mat");
            if (material != null)
            {
                temp.GetComponent<MeshRenderer>().sharedMaterial = material;
            }

            temp.AddComponent<NetworkObject>();
            temp.AddComponent<NetworkTransform>();
            SetFloat(temp.AddComponent<Health>(), "maxHealth", 200f);
            SetEnum(temp.AddComponent<Combatant>(), "kind", (int)CombatantKind.Turret);
            SetRef(temp.AddComponent<WeaponController>(), "config", turretWeapon);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, path);
            UnityEngine.Object.DestroyImmediate(temp);
            return prefab;
        }

        private static void BuildScene(MapLayout map, GameObject turretPrefab)
        {
            GameObject root = GameObject.Find("WorldRoot");
            if (root == null)
            {
                root = new GameObject("WorldRoot");
            }

            SetRef(GetOrAdd<ChannelFieldAuthority>(root), "map", map);
            TurretPlacer placer = GetOrAdd<TurretPlacer>(root);
            SetRef(placer, "map", map);
            SetRef(placer, "turretPrefab", turretPrefab);

            // Outposts float at each lane mouth on the water; creeps spawn just inboard,
            // so a creep reaching the far base sits in weapon range of the enemy outpost.
            PlaceOutpost("Outpost_Friendly", new Vector3(0f, map.waterY + 0.5f, -150f), map);
            PlaceOutpost("Outpost_Enemy", new Vector3(0f, map.waterY + 0.5f, 150f), map);

            GameObject spawn = GameObject.Find("PlayerSpawn");
            if (spawn != null)
            {
                spawn.transform.SetPositionAndRotation(new Vector3(0f, map.waterY + 0.3f, -140f), Quaternion.identity);
            }

            GameObject hud = GameObject.Find("HUD");
            HudController hudController = hud != null ? hud.GetComponent<HudController>() : null;
            if (hudController != null)
            {
                // Half the world size (300x360) so the minimap frame matches the map's shape.
                SetVector2(hudController, "mapHalfExtent", new Vector2(150f, 180f));
                SetVector2(hudController, "mapCenter", Vector2.zero);
            }

            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorSceneManager.SaveOpenScenes();
        }

        private static void PlaceOutpost(string name, Vector3 position, MapLayout map)
        {
            GameObject go = GameObject.Find(name);
            if (go == null)
            {
                Debug.LogError($"[wf] scene object '{name}' not found.");
                return;
            }

            go.transform.position = position;
            OutpostSpawner spawner = go.GetComponent<OutpostSpawner>();
            if (spawner != null)
            {
                SetRef(spawner, "map", map);
            }
        }

        private static void RegisterNetworkPrefab(GameObject prefab)
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/DefaultNetworkPrefabs.asset");
            if (list == null)
            {
                Debug.LogError("[wf] DefaultNetworkPrefabs.asset not found; turret will not spawn.");
                return;
            }

            var so = new SerializedObject(list);
            SerializedProperty array = so.FindProperty("List") ?? so.FindProperty("m_List");
            if (array == null)
            {
                Debug.LogError("[wf] could not find the network prefab list property.");
                return;
            }

            for (int i = 0; i < array.arraySize; i++)
            {
                if (array.GetArrayElementAtIndex(i).FindPropertyRelative("Prefab").objectReferenceValue == prefab)
                {
                    return; // already registered
                }
            }

            array.InsertArrayElementAtIndex(array.arraySize);
            SerializedProperty element = array.GetArrayElementAtIndex(array.arraySize - 1);
            SerializedProperty over = element.FindPropertyRelative("Override");
            if (over != null)
            {
                over.enumValueIndex = 0;
            }
            element.FindPropertyRelative("Prefab").objectReferenceValue = prefab;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(list);
        }

        private static T MakeAsset<T>(string path, Action<T> init) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            bool created = asset == null;
            if (created)
            {
                asset = ScriptableObject.CreateInstance<T>();
            }

            init(asset);

            if (created)
            {
                AssetDatabase.CreateAsset(asset, path);
            }
            else
            {
                EditorUtility.SetDirty(asset);
            }

            return asset;
        }

        private static void AddComponentsToPrefab(string path, Action<GameObject> edit)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            edit(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void AddSites(List<TurretSite> list, float[,] points)
        {
            for (int i = 0; i < points.GetLength(0); i++)
            {
                var position = new Vector2(points[i, 0], points[i, 1]);
                list.Add(new TurretSite { position = position, team = position.y < 0f ? Team.Friendly : Team.Enemy });
            }
        }

        private static Vector2 XZ(float x, float z)
        {
            return new Vector2(x, z);
        }

        private static Lane MakeLane(string name, float width, Vector2[] waypoints)
        {
            return new Lane { name = name, width = width, waypoints = waypoints };
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T component = go.GetComponent<T>();
            return component != null ? component : go.AddComponent<T>();
        }

        private static void SetRef(Component component, string property, UnityEngine.Object value)
        {
            var so = new SerializedObject(component);
            so.FindProperty(property).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetEnum(Component component, string property, int valueIndex)
        {
            var so = new SerializedObject(component);
            so.FindProperty(property).enumValueIndex = valueIndex;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(Component component, string property, float value)
        {
            var so = new SerializedObject(component);
            so.FindProperty(property).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetVector2(Component component, string property, Vector2 value)
        {
            var so = new SerializedObject(component);
            so.FindProperty(property).vector2Value = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
