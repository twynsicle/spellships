using System.Collections.Generic;
using Spellships.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Spellships.Editor
{
    /// <summary>
    /// Bakes the relief terrain (grass plateaus + sloped sandy banks) and the water
    /// surface from the authored <see cref="MapLayout"/>. The mesh is a derived
    /// artifact — the layout asset stays the single editable source, and re-running this
    /// menu item rebuilds everything, so widening a lane is a one-number change followed
    /// by a re-bake.
    ///
    /// Edit-time on purpose: the terrain is static and identical on every peer, so
    /// baking once into a mesh asset avoids per-client regeneration and any server/client
    /// divergence. It is plain scene geometry with no NetworkObject.
    /// </summary>
    public static class TerrainBaker
    {
        private const string MapAssetPath = "Assets/Configs/MapLayout.asset";
        private const string MeshAssetPath = "Assets/Generated/WorldTerrain.mesh";
        private const string ShoreMaterialPath = "Assets/Materials/TerrainShore.mat";
        private const string ShoreShaderName = "Spellships/TerrainShore";

        [MenuItem("Spellships/Bake Terrain From MapLayout")]
        public static void Bake()
        {
            MapLayout map = AssetDatabase.LoadAssetAtPath<MapLayout>(MapAssetPath);
            if (map == null)
            {
                Debug.LogError($"TerrainBaker: no MapLayout at {MapAssetPath}.");
                return;
            }

            Mesh mesh = BuildMesh(map);
            SaveMesh(mesh);

            Material shore = LoadOrCreateShoreMaterial();

            GameObject terrain = FindOrCreate("WorldTerrain");
            terrain.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Ensure<MeshFilter>(terrain).sharedMesh = mesh;
            // Assign as a one-element array (not .sharedMaterial, which only overwrites
            // slot 0) so a prior two-submesh bake's second slot can't linger as a dangling
            // material reference on the now single-submesh mesh.
            Ensure<MeshRenderer>(terrain).sharedMaterials = new[] { shore };
            Ensure<MeshCollider>(terrain).sharedMesh = mesh;

            BuildWater(map);
            DisableLegacyGround();

            // Persist the baked scene objects (WorldTerrain, WorldWater, the disabled
            // Ground) immediately. They exist only in the scene, not in the .mesh asset, so
            // an unsaved bake is silently lost on the next domain reload or editor restart —
            // leaving the mesh on disk but no geometry in the scene, i.e. invisible land.
            EditorSceneManager.MarkSceneDirty(terrain.scene);
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            Debug.Log($"TerrainBaker: baked {mesh.vertexCount} vertices from '{map.name}'.");
        }

        private static Mesh BuildMesh(MapLayout map)
        {
            var field = new ChannelField(map);

            int nx = Mathf.Max(2, Mathf.RoundToInt(map.worldSize.x / map.gridResolution) + 1);
            int nz = Mathf.Max(2, Mathf.RoundToInt(map.worldSize.y / map.gridResolution) + 1);
            float originX = map.worldCenter.x - map.worldSize.x * 0.5f;
            float originZ = map.worldCenter.y - map.worldSize.y * 0.5f;
            float dx = map.worldSize.x / (nx - 1);
            float dz = map.worldSize.y / (nz - 1);

            // The shore reads as a sand->grass gradient baked into vertex colours (drawn by
            // the TerrainShore shader), so the mesh is a single submesh with no height-based
            // triangle split: the blend band, not a triangle boundary, draws the coastline.
            float band = Mathf.Max(0.0001f, map.shoreBlend);
            float bandLo = map.waterY + map.sandHeight - band;
            float bandHi = map.waterY + map.sandHeight + band;

            var vertices = new Vector3[nx * nz];
            var colors = new Color[nx * nz];
            for (int j = 0; j < nz; j++)
            {
                for (int i = 0; i < nx; i++)
                {
                    float x = originX + i * dx;
                    float z = originZ + j * dz;
                    float y = field.HeightAt(new Vector2(x, z));
                    int v = j * nx + i;
                    vertices[v] = new Vector3(x, y, z);

                    float t = Mathf.Clamp01((y - bandLo) / (bandHi - bandLo));
                    float grassWeight = t * t * (3f - 2f * t);
                    // Linearise: the shader reads vertex colour as raw albedo, so the
                    // authored sRGB colours must match what a material tint would upload.
                    colors[v] = Color.Lerp(map.sandColor, map.grassColor, grassWeight).linear;
                }
            }

            var triangles = new List<int>((nx - 1) * (nz - 1) * 6);
            for (int j = 0; j < nz - 1; j++)
            {
                for (int i = 0; i < nx - 1; i++)
                {
                    int v00 = j * nx + i;
                    int v10 = j * nx + i + 1;
                    int v01 = (j + 1) * nx + i;
                    int v11 = (j + 1) * nx + i + 1;

                    triangles.Add(v00);
                    triangles.Add(v01);
                    triangles.Add(v11);
                    triangles.Add(v00);
                    triangles.Add(v11);
                    triangles.Add(v10);
                }
            }

            var mesh = new Mesh { name = "WorldTerrain", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void SaveMesh(Mesh mesh)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Generated"))
            {
                AssetDatabase.CreateFolder("Assets", "Generated");
            }

            // The Bake() caller re-points the MeshFilter/MeshCollider at the new mesh, so
            // replacing the asset outright (rather than mutating it) is safe.
            AssetDatabase.DeleteAsset(MeshAssetPath);
            AssetDatabase.CreateAsset(mesh, MeshAssetPath);
        }

        private static Material LoadOrCreateShoreMaterial()
        {
            Shader shader = Shader.Find(ShoreShaderName);
            if (shader == null)
            {
                Debug.LogError($"TerrainBaker: shader '{ShoreShaderName}' not found (compile error?).");
                return AssetDatabase.LoadAssetAtPath<Material>(ShoreMaterialPath);
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(ShoreMaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, ShoreMaterialPath);
            }
            else
            {
                material.shader = shader;
            }

            // White tint so the baked vertex colours show as authored.
            material.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(material);
            return material;
        }

        // The HDRP Water System renders the surface itself, so WorldWater is no longer a mesh
        // plane but a WaterSurface component sitting at the map's water level. An infinite ocean
        // fills every channel at once; the banks rise above waterY so water only shows where the
        // terrain dips below it. Script Interactions are on so gameplay can query wave height for
        // ship bob/buoyancy (see WaterProbe), and the swell is slowed so it adds feel without
        // throwing off aim.
        private static void BuildWater(MapLayout map)
        {
            GameObject water = GameObject.Find("WorldWater");
            if (water == null)
            {
                water = new GameObject("WorldWater");
                Undo.RegisterCreatedObjectUndo(water, "Create WorldWater");
            }
            water.SetActive(true);

            // Drop any legacy plane-mesh components left over from the custom-shader water.
            DestroyIfPresent<MeshCollider>(water);
            DestroyIfPresent<MeshRenderer>(water);
            DestroyIfPresent<MeshFilter>(water);

            water.transform.SetPositionAndRotation(
                new Vector3(map.worldCenter.x, map.waterY, map.worldCenter.y), Quaternion.identity);
            water.transform.localScale = Vector3.one;

            WaterSurface surface = Ensure<WaterSurface>(water);
            surface.surfaceType = WaterSurfaceType.OceanSeaLake;
            surface.geometryType = WaterGeometryType.Infinite;
            surface.scriptInteractions = true;
            surface.cpuEvaluateRipples = true;
            surface.timeMultiplier = 0.6f;
        }

        private static void DisableLegacyGround()
        {
            // The old flat ground plane sat at y=0 and would z-fight the new relief.
            GameObject ground = GameObject.Find("Ground");
            if (ground != null)
            {
                ground.SetActive(false);
            }
        }

        private static GameObject FindOrCreate(string name)
        {
            GameObject go = GameObject.Find(name);
            if (go == null)
            {
                go = new GameObject(name);
                Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            }

            return go;
        }

        private static T Ensure<T>(GameObject go) where T : Component
        {
            T component = go.GetComponent<T>();
            return component != null ? component : go.AddComponent<T>();
        }

        private static void DestroyIfPresent<T>(GameObject go) where T : Component
        {
            T component = go.GetComponent<T>();
            if (component != null)
            {
                Object.DestroyImmediate(component);
            }
        }
    }
}
