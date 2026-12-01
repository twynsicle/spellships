# HDRP rendering, lighting and look-and-feel — traps

Before lighting, sky, fog, water, material, post-processing, HUD or capture work, and before
judging any render, read the sections below that cover the task. **When a trap recurs, add it
here** (terse: the trap + how to avoid it). The mood itself is described in
[overview.md](../overview.md#aesthetic-gritty-northern-fjord). Look-and-feel work happens in the
`Sandbox` scene and HUD work in `HudSandbox` ([tooling.md](../tooling.md#scenes-which-one-to-work-in)).

## Diagnosing

- **Isolate pipeline-vs-scene rendering bugs with a throwaway scene.** When a rendering feature
  (sky, fog, reflections, post) misbehaves, the fastest diagnostic is a brand-new empty scene with
  the minimal setup (camera + light + the one feature). If it renders correctly there, the bug is
  in your scene or assets, not the pipeline: stop before you delete the Library or regenerate the
  HDRP global settings, which are slow, disruptive and usually irrelevant.
- **"No sky, no fog, flat water" is usually one bug: sky intensity.** The visual sky, water
  reflections and volumetric fog all depend on the sky being bright enough for the camera
  exposure. An LDR HDRI sky too dim for the scene's Fixed Exposure renders black, so water has
  nothing bright to reflect and fog has no light to scatter. Check `HDRISky` intensity against
  the scene `Exposure` component first. Here the scene exposure is Fixed 12 and the HDRI sky
  needs about exposure 13 to read.
- **`VolumeManager.instance.stack` is not the per-camera stack.** Reading it returns HDRP defaults
  rather than what a camera rendered (it reports `skyType=0` while the camera renders an HDRI).
  Trust rendered pixels: render the real camera to a `RenderTexture`, read it back, inspect that.
- **Multiple volume profiles silently override each other.** The effective state is composed from
  the HDRP Default Settings Volume Profile, quality and custom default profiles, and every scene
  `Volume` by priority. When a setting "won't take", enumerate every profile in the stack and its
  priority before assuming the code is wrong.
- **The editor Scene view is not the game.** It has its own sky and effect toggles and can show a
  different sky than the game camera. Render the actual game camera and inspect that.
- **Isolate a light's contribution by differencing two renders, one with it disabled.** Ambient
  and key lighting otherwise dominate the frame and a look change reads as "no difference". The
  delta turns a look argument into numbers.
- **Measure a lighting or ambient change per region, not by whole-frame mean.** Sample lit ground,
  shadow and water rectangles separately: a fill that lifts shadows barely moves surfaces that
  are already lit, and the frame mean hides both.
- **A dim isolated-asset review rig makes a neutral material look tinted.** A dim rig cannot
  separate albedo from fill. Judge hue from lit in-game views only.
- **Under ACES an emission multiplier is a hue dial, not a brightness dial.** Once the brightest
  channel is well past 1 the tonemapper drags the other two up and the surface converges on
  white. To make an emitter look brighter, make it bigger.

## Volume profiles

- **`profile.Add<T>()` alone does not persist.** It puts the component in the in-memory
  `components` list (so it renders this session and even survives a `ForceUpdate` reimport,
  misleadingly), but without `AssetDatabase.AddObjectToAsset(component, profile)` per component
  nothing is written into the `.asset`: `SaveAssets` serializes `components: []` and the profile
  loads **empty on the next Editor restart**. Verify the saved YAML (count the `--- !u` objects
  and check `components:` is populated), not the loaded asset.
- **A profile's `components:` list can break on an unusual reimport** (one triggered by deleting
  or regenerating the HDRP global settings), orphaning sub-objects that remain in the file while
  the profile references a stale subset: overrides silently stop applying. Repair by re-linking:
  `AssetDatabase.LoadAllAssetsAtPath(path)`, collect every `VolumeComponent`, assign to
  `profile.components`, `SaveAssets`.
- **The mood lives on a scene Volume, not the global default profile.** It is authored in
  `Assets/Settings/SnowMood.asset` on `Assets/Prefabs/SkyAndFogVolume.prefab` (global, priority
  10), instanced in both `Sandbox` and `Game`. The Default Settings Volume Profile has been
  corrupted once and is not relied on for sky.

## The mood's levers

- **"Washed out, no drama" is ambient fill, not the grade.** A bright overcast HDRI floods
  shadows with indirect light, so contrast and saturation tweaks do not read. Cut
  `IndirectLightingController.indirectDiffuseLightingMultiplier` (about 0.4 in `SnowMood`) before
  touching the grade.
- **"Blurry in motion" is the default profile's `MotionBlur` at intensity 0.5.** `SnowMood`
  overrides it down.
- **The sun comes from the side (azimuth about 270°, across the ±Z lane), never down-lane**, so
  neither team's end hoards shadow cover. It is a per-scene directional light: set it in both
  `Sandbox` and `Game`.
- **Bake assets are shared; scene state is not.** `Bake Terrain` writes shared assets that update
  both scenes at once, but `WorldWater` properties and the sun live on per-scene objects.
- **Palette alone cannot make flat ground read as rock.** Rock-dominant cliffs need geometry.

## Water (HDRP Water System)

- **HDRP simulation foam is wave-driven.** A calm river produces none, and `simulationFoamMask`
  only restricts foam; it cannot create it. Shoreline foam is a static band baked into the shore
  albedo (`TerrainBaker.BakeShoreTexture`), wider than the swell so the moving waterline stays
  inside it.
- **Decal foam is dwell-based: it thins the faster the source moves.** The wake counters it by
  over-driving `maxFoam` and ramping with speed. A carving deformation flickered at every
  amplitude and is off.
- **Every `WaterDecal` takes space in the water-decal atlas.** Watch the budget with many creeps.
- **HDRP/Lit cannot read vertex colour.** The shore blend is a baked albedo texture on planar
  UVs.
- **CPU water queries freeze while the Editor is paused.** Measure swell or bob while running.

## Captures and the HUD

- **A UI Toolkit screen-overlay panel cannot be captured from script under HDRP.** It is
  composited outside the camera, so `Camera.Render` never includes it, and cloning
  `PanelSettings` onto a `targetTexture` reads back blank in both Edit and Play mode. Verify the
  HUD with a real Game view screenshot from `HudSandbox`, where `HudPreviewPopulator` fills it at
  edit time.
- **An offscreen camera render is representative for the 3D scene and sky**, but check exposure
  first: a too-bright or too-dark exposure hides the very thing under test.
- **A capture right after a camera move exaggerates motion blur.** Capture twice; the second
  frame has settled.
- **`Sandbox`'s own camera is a high overlook.** A low chase-style temporary camera (about y 11,
  looking down the lane) shows the gameplay-representative mood, sky included.
- **A capture read straight back from an HDR target lands about two stops dark, and looks
  plausibly moody.** Blit to an sRGB target before `ReadPixels`, and cross-check one capture
  against a Game view frame.
- **A capture `save_path` may resolve inside `Assets/`** ([tooling.md](../tooling.md)), where
  Unity imports the PNG and writes a `.meta`. Save captures to `Captures/` at the repo root
  (gitignored) by absolute path.

## Light and geometry

- **A point light's `range` is a cutoff, not a size dial; `intensity` is the size dial.** Falloff
  is inverse-square and range only windows it to zero. Lit radius grows as √intensity while the
  near-field peak grows linearly. Range is not scaled by the transform.
- **`Renderer.isVisible` is not "a player can see it".** It is true when any camera culled the
  renderer in, including a shadow pass and the Scene view. Test the frustum of each camera that
  matters.
- **Two coplanar surfaces z-fight, and the loser is view-dependent**, so it can look correct from
  the one view used to judge it. Keep overlapping surfaces a few millimetres apart.
- **Two shadow-casting directional lights raise an HDRP error.** An additive scene load briefly
  coexists two suns; the `Lobby` and `Results` placeholder suns do not cast shadows for that
  reason.
