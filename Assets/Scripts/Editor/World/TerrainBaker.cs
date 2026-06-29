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
        private const string ColliderMeshAssetPath = "Assets/Generated/WorldTerrainCollider.mesh";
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

            Mesh mesh = BuildVisualMesh(map);
            SaveMesh(mesh, MeshAssetPath);

            // Ships never leave the playable channels (soft push-back keeps them in) and the perimeter
            // mountains need no collision, so the collider is a separate lean mesh over just the play
            // area at full resolution rather than the heavy graded visual mesh (incl. the mountain ring).
            Mesh collider = BuildColliderMesh(map);
            SaveMesh(collider, ColliderMeshAssetPath);

            Texture2D shoreAlbedo = BakeShoreTexture(map);
            Material shore = LoadOrCreateShoreMaterial(shoreAlbedo);

            GameObject terrain = FindOrCreate("WorldTerrain");
            terrain.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Ensure<MeshFilter>(terrain).sharedMesh = mesh;
            // Assign as a one-element array (not .sharedMaterial, which only overwrites
            // slot 0) so a prior two-submesh bake's second slot can't linger as a dangling
            // material reference on the now single-submesh mesh.
            Ensure<MeshRenderer>(terrain).sharedMaterials = new[] { shore };
            Ensure<MeshCollider>(terrain).sharedMesh = collider;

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

        // Visual mesh over the full bake extent (play area + mountain margin), graded so the play area
        // keeps fine resolution for crisp shores while the distant mountain margin uses a coarser grid.
        private static Mesh BuildVisualMesh(MapLayout map)
        {
            float margin = Mathf.Max(0f, map.bakeMargin);
            float fine = Mathf.Max(0.01f, map.gridResolution);
            float coarse = Mathf.Max(fine, map.marginGridResolution);
            float[] xs = GradedAxis(map.worldCenter.x, map.worldSize.x * 0.5f, margin, fine, coarse);
            float[] zs = GradedAxis(map.worldCenter.y, map.worldSize.y * 0.5f, margin, fine, coarse);
            return BuildGridMesh(map, xs, zs, "WorldTerrain", visual: true);
        }

        // Collision mesh over just the playable rectangle at full resolution (no margin), so physics
        // carries only what ships/projectiles reach — not the ~100k-vert mountain ring.
        private static Mesh BuildColliderMesh(MapLayout map)
        {
            float fine = Mathf.Max(0.01f, map.gridResolution);
            float[] xs = GradedAxis(map.worldCenter.x, map.worldSize.x * 0.5f, 0f, fine, fine);
            float[] zs = GradedAxis(map.worldCenter.y, map.worldSize.y * 0.5f, 0f, fine, fine);
            return BuildGridMesh(map, xs, zs, "WorldTerrainCollider", visual: false);
        }

        // Sorted sample coordinates along one axis: fine spacing across the playable span
        // [center +/- halfPlay], then coarse spacing out through the margin to +/- (halfPlay + margin).
        // The fine block is identical regardless of margin, so the collider's play-area vertices line
        // up exactly with the visual mesh's there.
        private static float[] GradedAxis(float center, float halfPlay, float margin, float fine, float coarse)
        {
            var coords = new List<float>();
            int nFine = Mathf.Max(1, Mathf.RoundToInt(2f * halfPlay / fine));
            float fineStep = 2f * halfPlay / nFine;
            for (int i = 0; i <= nFine; i++)
            {
                coords.Add(center - halfPlay + i * fineStep);
            }

            if (margin > 0f)
            {
                int nCoarse = Mathf.Max(1, Mathf.RoundToInt(margin / coarse));
                float coarseStep = margin / nCoarse;
                for (int i = 1; i <= nCoarse; i++)
                {
                    coords.Add(center + halfPlay + i * coarseStep);
                    coords.Add(center - halfPlay - i * coarseStep);
                }
            }

            coords.Sort();
            return coords.ToArray();
        }

        // Builds a structured (but not necessarily uniform) grid mesh from explicit X/Z sample lines.
        // The shore reads as a sand->grass gradient baked into vertex colours and into the planar-UV
        // albedo texture, so it stays a single submesh with no height-based triangle split. The collider
        // mesh (visual: false) carries only positions/triangles — its colours, UVs, and normals are never
        // read by physics, so skip them to keep the saved collider asset lean.
        private static Mesh BuildGridMesh(MapLayout map, float[] xs, float[] zs, string name, bool visual)
        {
            var field = new ChannelField(map);
            int nx = xs.Length, nz = zs.Length;
            float originX = xs[0], originZ = zs[0];
            float spanX = Mathf.Max(1e-4f, xs[nx - 1] - xs[0]);
            float spanZ = Mathf.Max(1e-4f, zs[nz - 1] - zs[0]);

            float band = Mathf.Max(0.0001f, map.shoreBlend);
            float bandLo = map.waterY + map.sandHeight - band;
            float bandHi = map.waterY + map.sandHeight + band;

            var vertices = new Vector3[nx * nz];
            var colors = visual ? new Color[nx * nz] : null;
            var uvs = visual ? new Vector2[nx * nz] : null;
            for (int j = 0; j < nz; j++)
            {
                for (int i = 0; i < nx; i++)
                {
                    float x = xs[i];
                    float z = zs[j];
                    float y = field.HeightAt(new Vector2(x, z));
                    int v = j * nx + i;
                    vertices[v] = new Vector3(x, y, z);

                    if (!visual)
                    {
                        continue;
                    }

                    float t = Mathf.Clamp01((y - bandLo) / (bandHi - bandLo));
                    float grassWeight = t * t * (3f - 2f * t);
                    colors[v] = Color.Lerp(map.sandColor, map.grassColor, grassWeight).linear;

                    // Planar world-XZ UVs (over the full bake extent) so the baked shore-albedo texture
                    // lines up 1:1 with the relief. HDRP/Lit reads the texture, not vertex colour.
                    uvs[v] = new Vector2((x - originX) / spanX, (z - originZ) / spanZ);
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

            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            if (visual)
            {
                mesh.SetColors(colors);
                mesh.SetUVs(0, uvs);
                mesh.RecalculateNormals();
            }

            return mesh;
        }

        private static void SaveMesh(Mesh mesh, string path)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Generated"))
            {
                AssetDatabase.CreateFolder("Assets", "Generated");
            }

            // The Bake() caller re-points the MeshFilter/MeshCollider at the new mesh, so
            // replacing the asset outright (rather than mutating it) is safe.
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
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

            // Cover the same play-area-plus-mountain-margin extent as the mesh; with the margin the
            // baked area is much larger, so lift the resolution to keep the shoreline crisp.
            float margin = Mathf.Max(0f, map.bakeMargin);
            float sizeX = map.worldSize.x + 2f * margin;
            float sizeZ = map.worldSize.y + 2f * margin;

            int texW = margin > 0f ? 2048 : 1024;
            int texH = Mathf.Max(1, Mathf.RoundToInt(texW * sizeZ / sizeX));
            float originX = map.worldCenter.x - sizeX * 0.5f;
            float originZ = map.worldCenter.y - sizeZ * 0.5f;

            // Slope thresholds as cosines of the surface normal's Y (1 = flat, smaller = steeper).
            float cosSnow = Mathf.Cos(map.snowSlopeMin * Mathf.Deg2Rad);
            float cosRock = Mathf.Cos(map.snowSlopeMax * Mathf.Deg2Rad);
            float cosBare = Mathf.Cos(Mathf.Max(map.snowSlopeMax + 12f, 50f) * Mathf.Deg2Rad);
            float freq = Mathf.Max(0.0001f, map.snowNoiseFrequency);
            // Finite-difference span for the slope read. A touch under the grid spacing keeps bank
            // slopes crisp rather than averaging them away.
            const float slopeEps = 1.25f;

            var tex = new Texture2D(texW, texH, TextureFormat.RGBA32, true);
            var px = new Color[texW * texH];
            for (int j = 0; j < texH; j++)
            {
                for (int i = 0; i < texW; i++)
                {
                    float x = originX + (i + 0.5f) / texW * sizeX;
                    float z = originZ + (j + 0.5f) / texH * sizeZ;
                    float y = field.HeightAt(new Vector2(x, z));

                    // Snow blankets flat ground and thins on slopes (read from the height-field
                    // gradient) and near the waterline. A noise field perturbs the cutoff so earth
                    // and rock peek through in irregular patches instead of along a clean contour.
                    Vector3 n = NormalAt(field, x, z, slopeEps);
                    float snowBySlope = Smooth(Mathf.InverseLerp(cosRock, cosSnow, n.y));
                    float aboveWater = Mathf.Clamp01((y - map.waterY) / Mathf.Max(0.001f, map.snowShoreHeight));
                    float snowRaw = snowBySlope * aboveWater;
                    // Two-octave noise carves bare ground where it dips, scaled by patchiness, so the
                    // snow reads as a blanket with earth showing through — even on flats — rather than
                    // a solid sheet.
                    float noise = 0.6f * Mathf.PerlinNoise(x * freq + 123.4f, z * freq + 77.7f)
                                + 0.4f * Mathf.PerlinNoise(x * freq * 2.3f + 11.1f, z * freq * 2.3f + 47.7f);
                    float carved = snowRaw - map.snowPatchiness * (1f - noise) * 1.4f;
                    float snowMask = Smooth(Mathf.InverseLerp(0.02f, 0.45f, carved));

                    // Under the snow: muted earth (a brown<->mossy-green mix) on gentle banks, dark
                    // rock on the steepest faces, and rockier still along the wet waterline.
                    float greenMix = Mathf.PerlinNoise(x * freq * 0.6f + 5.1f, z * freq * 0.6f + 9.3f);
                    Color earthTone = Color.Lerp(map.dirtColor, map.grassColor, greenMix * 0.5f);
                    float rockiness = Smooth(Mathf.InverseLerp(cosSnow, cosBare, n.y));
                    Color earth = Color.Lerp(earthTone, map.rockColor, rockiness);
                    earth = Color.Lerp(earth, map.rockColor, (1f - aboveWater) * 0.6f);

                    Color ground = Color.Lerp(earth, map.snowColor, snowMask);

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
            surface.largeChaos = 0.66f;
            surface.largeBand0Multiplier = 0.85f;

            // Carry the fine ripples much further out and roughen the surface so the calm channel
            // isn't a glassy mirror of the flat overcast sky — that mirror read as dead-flat water.
            surface.ripplesWindSpeed = 11f;
            surface.ripplesFadeStart = 150f;
            surface.ripplesFadeDistance = 800f;
            surface.startSmoothness = 0.88f;
            surface.endSmoothness = 0.72f;
            surface.smoothnessFadeDistance = 700f;

            // Dark charcoal steel-blue water; a short-but-not-inky absorption keeps the channel reading
            // icy and deep (heavy, not black), and caustics off removes floor light patterns that look
            // shallow. Kept dark on purpose so the cold water sits below the snow/sky in value and the
            // ships and bright magic read against it.
            surface.scatteringColor = new Color(0.12f, 0.24f, 0.32f);
            surface.absorptionDistance = 2.2f;
            surface.caustics = false;
        }

        // Smoothstep on a 0..1 value.
        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        // Surface normal of the height field at (x,z) via central differences; n.y near 1 is flat.
        private static Vector3 NormalAt(ChannelField field, float x, float z, float eps)
        {
            float hL = field.HeightAt(new Vector2(x - eps, z));
            float hR = field.HeightAt(new Vector2(x + eps, z));
            float hD = field.HeightAt(new Vector2(x, z - eps));
            float hU = field.HeightAt(new Vector2(x, z + eps));
            return new Vector3(hL - hR, 2f * eps, hD - hU).normalized;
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
