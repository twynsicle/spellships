using System.Collections.Generic;
using System.IO;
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
        private const string ShoreTexturePath = "Assets/Generated/TerrainShoreAlbedo.png";

        // Baked shore-foam band (see BakeShoreTexture): metres of fade above/below the waterline.
        // Kept soft — a subtle surf tint, not a hard white line.
        private const float FoamRise = 0.45f;
        private const float FoamSink = 0.35f;
        private const float FoamStrength = 0.4f;
        private static readonly Color FoamColor = new Color(0.9f, 0.93f, 0.95f);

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

            Texture2D shoreAlbedo = BakeShoreTexture(map);
            Material shore = LoadOrCreateShoreMaterial(shoreAlbedo);

            GameObject terrain = FindOrCreate("WorldTerrain");
            terrain.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Ensure<MeshFilter>(terrain).sharedMesh = mesh;
            // Assign as a one-element array (not .sharedMaterial, which only overwrites
            // slot 0) so a prior two-submesh bake's second slot can't linger as a dangling
            // material reference on the now single-submesh mesh.
            Ensure<MeshRenderer>(terrain).sharedMaterials = new[] { shore };
            Ensure<MeshCollider>(terrain).sharedMesh = mesh;

            BuildWater(map);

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
            var uvs = new Vector2[nx * nz];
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
                    colors[v] = Color.Lerp(map.sandColor, map.grassColor, grassWeight).linear;

                    // Planar world-XZ UVs so the baked shore-albedo texture (same gradient, baked
                    // top-down) lines up 1:1 with the relief. Vertex colours are kept for any tool
                    // that still wants them, but HDRP/Lit reads the texture, not vertex colour.
                    uvs[v] = new Vector2((x - originX) / map.worldSize.x, (z - originZ) / map.worldSize.y);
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
            mesh.SetUVs(0, uvs);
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

        // Stock HDRP/Lit driven by the baked shore-albedo texture. Modified in place so the
        // material GUID stays stable (the mesh renderer and any prefabs keep referencing it).
        private static Material LoadOrCreateShoreMaterial(Texture2D shoreAlbedo)
        {
            Shader shader = Shader.Find("HDRP/Lit");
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

            // White tint so the baked albedo shows as authored; matte, slightly rough ground.
            material.SetColor("_BaseColor", Color.white);
            if (shoreAlbedo != null)
            {
                material.SetTexture("_BaseColorMap", shoreAlbedo);
            }
            material.SetFloat("_Smoothness", 0.12f);
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        // Bakes the sand->grass shoreline as a top-down albedo texture covering the world bounds,
        // using the same height-band blend the mesh would have shown in vertex colour. Sampled by
        // the terrain's planar UVs, this reproduces the shore gradient on HDRP/Lit (which can't read
        // vertex colour) without hand-authoring a Shader Graph.
        private static Texture2D BakeShoreTexture(MapLayout map)
        {
            var field = new ChannelField(map);

            int texW = 1024;
            int texH = Mathf.Max(1, Mathf.RoundToInt(texW * map.worldSize.y / map.worldSize.x));
            float originX = map.worldCenter.x - map.worldSize.x * 0.5f;
            float originZ = map.worldCenter.y - map.worldSize.y * 0.5f;

            float band = Mathf.Max(0.0001f, map.shoreBlend);
            float bandLo = map.waterY + map.sandHeight - band;
            float bandHi = map.waterY + map.sandHeight + band;

            var tex = new Texture2D(texW, texH, TextureFormat.RGBA32, true);
            var px = new Color[texW * texH];
            for (int j = 0; j < texH; j++)
            {
                for (int i = 0; i < texW; i++)
                {
                    float x = originX + (i + 0.5f) / texW * map.worldSize.x;
                    float z = originZ + (j + 0.5f) / texH * map.worldSize.y;
                    float y = field.HeightAt(new Vector2(x, z));
                    float t = Mathf.Clamp01((y - bandLo) / (bandHi - bandLo));
                    float grassWeight = t * t * (3f - 2f * t);
                    Color ground = Color.Lerp(map.sandColor, map.grassColor, grassWeight);

                    // A foam line baked into the shore: HDRP's simulation foam is wave-driven, so a
                    // calm river produces none at the bank. A static band hugging the waterline reads
                    // as lapping shore foam from the play camera. The band (~0.5 m above to ~0.4 m
                    // below the waterline) is wider than the gentle swell, so the moving waterline
                    // stays inside it. Foam slightly underwater shows through the shallow bank water.
                    float toWater = y - map.waterY;
                    float foam = toWater >= 0f
                        ? 1f - Mathf.Clamp01(toWater / FoamRise)
                        : 1f - Mathf.Clamp01(-toWater / FoamSink);
                    foam = Mathf.Clamp01(foam);
                    foam = foam * foam * (3f - 2f * foam) * FoamStrength;
                    px[j * texW + i] = Color.Lerp(ground, FoamColor, foam);
                }
            }
            tex.SetPixels(px);
            tex.Apply();

            if (!AssetDatabase.IsValidFolder("Assets/Generated"))
            {
                AssetDatabase.CreateFolder("Assets", "Generated");
            }
            File.WriteAllBytes(Path.GetFullPath(ShoreTexturePath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(ShoreTexturePath);

            if (AssetImporter.GetAtPath(ShoreTexturePath) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(ShoreTexturePath);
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

            // This is a wide river, not open ocean: keep the swell gentle so heavy ships ride it
            // rather than getting tossed. HDRP's ocean defaults (windSpeed 30, chaos 0.8) produce
            // metre-scale waves that hulls visibly clip through, so dial the largest band right down.
            surface.largeWindSpeed = 16f;
            surface.largeChaos = 0.5f;
            surface.largeBand0Multiplier = 0.7f;

            // Dense, deep read: a short absorption distance hides the sea floor (and its shadows)
            // so the channel doesn't look shallow, and caustics off removes the floor light patterns
            // that reinforce shallowness.
            surface.absorptionDistance = 1.0f;
            surface.caustics = false;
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
