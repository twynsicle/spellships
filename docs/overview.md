# Gameplay Overview

Spellships is a MOBA-like game where players are **ocean-going ships**. Weapons
auto-target the nearest enemy (Vampire-Survivors style), so the player only
manages **positioning** and (later) upgrades.

This doc is the entry point for the gameplay foundation. Keep it terse and in
sync with the code (see the sync rule in `CLAUDE.md`).

Beside it: [tooling.md](tooling.md) covers driving the Editor (compile, tests, menu items,
builds, which scene to work in), and [gotchas/](gotchas/) holds the trap logs by kind of work
([unity-runtime](gotchas/unity-runtime.md), [netcode](gotchas/netcode.md),
[rendering](gotchas/rendering.md), [editor-tooling](gotchas/editor-tooling.md)).

## Aesthetic (gritty northern fjord)

The look is a **gritty northern fantasy fjord** — cold, weathered, and dramatic:
dark steel-blue water, dark rock with snow only on the flats, a **low golden winter
sun** breaking through brooding storm cloud, and **deep shadow masses** for strong
silhouettes (it succeeds the earlier flat, washed-out "snowy winter" pass; the
art-direction target is in the design brief). It's assembled from edit-time,
data-driven systems on top of the baked world:

- **Mood / sky / post** live in **`Assets/Settings/SnowMood.asset`**, a HDRP
  `VolumeProfile` applied through a **`Sky and Fog Volume`** (a global `Volume`,
  priority 10) instantiated from **`Assets/Prefabs/SkyAndFogVolume.prefab`**. The
  volume prefab is present in **both** the **Game** scene and the **Sandbox**
  look-dev scene, so the same atmosphere is iterated in Sandbox. The profile holds:
  an **HDRI sky** (`HDRISky`, cubemap `Assets/Art/Sky/FjordSkySide.png` — an
  AI-generated dramatic low-sun fjord skybox, clean distant horizon over open water;
  intensity mode Exposure, exposure ~13), **`Exposure` Fixed ~12**, an
  **`IndirectLightingController`** that **cuts indirect/ambient diffuse to ~0.4** —
  the key drama lever: the bright overcast sky was flooding the shadows with fill, so
  dialling ambient down is what makes shadow masses go genuinely dark — volumetric
  **`Fog`** pulled well back (meanFreePath ~2800, max height ~30, cool steel-blue
  tint) so the distance reads as cold depth rather than a white wash, and a
  high-contrast cold grade — `ColorAdjustments` contrast ≈ 26 / saturation ≈ −16,
  `ShadowsMidtonesHighlights` cool-indigo shadows + warm-gold highlights, a subtle
  `Vignette` (~0.32), `MotionBlur` tamed to ~0.12 (the HDRP default profile's 0.5 was
  smearing everything in motion and hurting readability), and Neutral `Tonemapping`.
  The **sun** is a low directional light (~18° pitch) coming from the **side, across
  the ±Z lane** (azimuth ~270°) so both teams get symmetric light and neither end
  hoards the shadow cover; warm (~4300 K), eased to ~78 000 lux so sunlit snow reads
  off-white rather than blown, soft shadows on. **Mirror the sun in BOTH `Sandbox`
  and `Game`** — it's a per-scene light, not part of the shared profile.
  **Note:** the HDRP **Default Settings Volume Profile is *not* the mood source** and
  must not be relied on for the sky — it was corrupted by fragile sub-asset
  serialization (its override list silently emptied on a reimport), so the mood is
  intentionally carried on the scene `Volume` / `SnowMood.asset` instead. When
  authoring `SnowMood`'s components in script, each must be attached with
  `AssetDatabase.AddObjectToAsset(component, profile)` or `SaveAssets` writes
  `components: []` to disk and the profile loses everything on the next restart.
- **Terrain albedo** is data-driven from `MapLayout`'s **Winter ground** fields and
  baked by `TerrainBaker` (see World & terrain): dirty off-white snow on the flats,
  dark earth on the banks, near-black rock on steep faces and the waterline, heavily
  broken up by noise so snow reads as a selective dusting, not a blanket. (The flats
  stay snow-dominated because the playable terrain is a flat plateau — true
  rock-dominant cliffs are a later geometry pass, not a palette change.)
- **Water** is the HDRP Water System surface, retuned **dark charcoal steel-blue**
  (heavy, deep, slightly choppier) so it sits below the snow/sky in value and ships +
  magic read against it (`BuildWater` in `TerrainBaker`).
- **Decoration** is snow pines + snow-capped rocks (`DecorationScatter`), and
  **shore mist** is a band of low fog banks (`MistScatter`) — both below.

These three bakes (`Bake Terrain`, `Scatter Decoration`, `Scatter Shore Mist`) are
edit-time and **must be re-run in BOTH `Sandbox` and `Game`** after changing
`MapLayout`, or the scenes diverge. Look-and-feel iteration happens in the
**`Sandbox`** scene (see CLAUDE.md).

## Current foundation (vertical slice)

- A player **ship** with **tank/boat steering** (WASD: **hold** W/S to
  throttle, A/D to turn), Rigidbody physics. The hull steering is **decoupled** from
  the camera: a third-person **turret camera** (`ShipAimCamera` on the Main Camera)
  orbits the ship by **mouse**, and the center crosshair aims the special abilities —
  so you point with the mouse and drive with the keyboard, like operating a turret.
  (The old Cinemachine chase cam is disabled; `CinemachineBrain` is off and the
  `FollowCamera` vcam deactivated.)
- A large **water-and-land map** oriented bottom-to-top: snowy land cut by **water
  channels** (the "lane graph") with **rocky/earthy shores** on the banks. The **friendly
  outpost** floats at the bottom lane mouth (-Z, ~−150), the **enemy outpost** at the
  top (+Z, ~150). Both spawn AD units on a timer — friendly ADs are **green**, enemy
  ADs **red** (`Team` enum, replicated per unit). **One outpost per team** is an
  assumed invariant: `OutpostSpawner` enforces its `maxAliveEnemies` cap by counting
  live units *per team* from `CombatantRegistry`, so two same-team outposts share one cap.
- The server spawns the whole roster on Game load (`SeatPlanner` → `ShipSpawnService`):
  one ship per seat at that team's `PlayerSpawnPoint` marker, empty seats filled with inert
  AI. A seat's index within its team is its dense spawn slot (never the raw NGO client id).
- A ship **weapon** that auto-targets the nearest **opposing-team** combatant in
  range and fires projectiles on a cooldown; projectiles pass through allies. On the
  player ship this is a **broadside of four turreted cannons** (`CannonMount`) that
  each track a target within their 130° beam arc and fire independently — so the ship
  must turn a flank to bear, and can't shoot dead ahead or astern.
- **Four special abilities** on keys **1-4** (HUD slots 1-4; slot 0 is the
  auto-attack): (1) arcing **artillery** — four staggered shells lobbed to the
  crosshair with AoE on impact, from the rear double gun (barrel elevates while firing,
  with a stern-dip recoil kick); only fires when the crosshair is on the water, and
  clamps to `AbilityController.maxAimRange`; (2) **speed boost** — double speed for 5s; (3)
  **shield** — halve incoming damage for 10s; (4) **pulse** — a ring of short-range
  projectiles. Each is data-driven by an `AbilityConfig`, server-authoritative, and
  damages any opposing-team combatant (ships, units, outposts — PvP-ready).
- **Team identity is unified** on a `Combatant` component (ship/unit/outpost/turret), the
  single source for targeting, damage resolution, and the minimap. A turret is its own
  `CombatantKind` (distinct from the outpost `Structure`) so creeps can skip it.
- A **UI Toolkit HUD** (`Hud.uxml`/`Hud.uss`, driven by `HudController`): a bottom-right
  **minimap** — a baked top-down **terrain** backdrop overlaid with blips, where **player ships
  are little boats in their own colour that face their heading** (the local ship adds a
  **camera-angle cone**), rotated so the local player's base is always at the bottom; and
  creeps/towers/outposts are **paler dots** — five **ability icons** with radial cooldown /
  active-effect sweeps, a static **XP bar** above the ability slots (presentation-only, not yet
  wired), a bottom-left **speed** value + bar, a center **crosshair** for aiming
  abilities, a centred **respawn countdown** radial shown while the local ship is dead, and the local
  player's own **health bar** (XP-bar styled, always visible with a number, segments + ghost) above the
  ability plaque.
  The HUD is dressed with **skeuomorphic metal/wood frames** (`Assets/UI/Frames/`, all 9-sliced —
  note `-unity-slice-scale` needs a `px` unit): the ability bar is a wood plaque
  (`AbilityFrame.png`, `.ability-bar-frame`) pulled down to overlap the XP bar so the two read as
  one piece; the minimap is an ornate frame (`MinimapFrame.png`, `.minimap-frame`); each ability
  slot, the XP bar, and the speed bar share a thin pewter border (`SlotFrame.png`, the `.bar-frame`
  / `.ability-slot` classes). The minimap backdrop is baked by `MinimapBaker` (`Spellships/Bake Minimap`)
  and must be re-baked after terrain colour changes so it stays in the snow palette. Iterate on the
  HUD in **`HudSandbox.unity`** (a ship + the HUD with dummy data via `HudPreviewPopulator`), not the
  lobby→game flow.
- **Overhead widgets — health bars + nameplates** (`WorldHealthBarsController`, a second component on
  the HUD `UIDocument`): a screen-space overlay that projects each live combatant's world point to the
  screen and pools an `OverheadWidget` (an `OverheadWidget` stacks a nameplate above a
  `HealthBarElement`, each shown/hidden independently), anchored over each entity's **visual centre**
  (the transform pivot can sit well off-centre). Every ship except the local player's **always** shows
  a **nameplate in the player's palette colour** (regardless of health) — real players from the roster,
  AI fill labelled `[AI] <colour>`; creeps/structures get no name. The **health bar** shows only when
  damaged for ships/creeps (hidden at full to cut clutter), but **outposts and turrets stay visible
  even at full** (important, low-clutter — `OverheadWidgetConfig.alwaysShowHealthOn*`); all hide once
  dead / before a client's health syncs. The bar is **tinted by allegiance** relative to the local
  player (muted pastel-blue allies / muted rose-purple enemies), with **fixed-HP tick segments** (a
  tougher entity shows more ticks — the absolute-HP read) and a **lagging "ghost" trail** for recent
  damage; outposts add a **numeric readout**. The **local player's own health** is *not* shown here — it's a fixed HUD
  bar (below) so it isn't stuck distractingly in screen-centre. Tuning is data-driven via
  `OverheadWidgetConfig`; reads the already-replicated `Health.Current`. (UI Toolkit screen-overlay panels
  can't be captured offscreen under HDRP, so verify with a real GameView shot. World→panel positioning
  needs a manual Y flip — `Screen.height - y` — since `ScreenToPanel` doesn't flip.)
- **The local player's own health** is a fixed HUD bar styled like the XP bar (shared `.bar-frame`),
  built by `HudController` from a `HealthBarElement` and driven each frame from the local ship's
  `Health`. **Always visible (even at full)** with a **numeric value**, plus the same segments + ghost
  trail. It sits above the ability plaque; the **XP bar moved to below** the abilities.
- AD units (**creeps**) spawn in **waves** from a **fixed point on each lane** — a burst of pulses
  (one unit per lane each, ~1s apart) then a pause before the next group — and march down their lane
  toward the enemy base (friendly forward, enemy in reverse) — each holding a **fixed sideways slot** so a
  wave fans into a band with the two teams riding opposite sides — **halting to fight whenever their weapon has
  a valid target** — an enemy creep, ship, or the enemy outpost — and resuming once none remain.
  They **ignore turrets entirely** (can't target or damage them, won't stop for them), so a tower
  never stalls a lane push; on reaching the far base their weapon engages the enemy outpost. Their
  colliders are **triggers** so ships plow through them instead of wedging.

## World & terrain

- The world is **derived from one authored asset**, `MapLayout`
  (`Assets/Configs/MapLayout.asset`): lanes (channel centerlines + width), relief
  params (water level, channel depth, land height, bank width), the **Winter ground**
  fields (`snowColor`, `rockColor`, `dirtColor`, `snowSlopeMin`/`snowSlopeMax`,
  `snowShoreHeight`, `snowNoiseFrequency`, `snowPatchiness`), base positions, and turret
  sites. One source drives the terrain, shores, ship push-back, creep routes, and turret
  spawns — so reshaping the map (e.g. widening a channel) is a data edit, not geometry work.
- The **terrain is baked edit-time** from `MapLayout` via
  `Spellships/Bake Terrain From MapLayout` (`TerrainBaker`): a relief mesh
  (`Assets/Generated/WorldTerrain.mesh`) of grass plateaus, sloped sandy banks, and
  sunken channels. Banks are **wide and gentle** (so beaches stay low and read naturally,
  not as walls), and the plateau carries **low rolling hills** — an additive,
  deterministic Perlin term (`ChannelFieldMath.HillElevation`) that fades in *inland* via
  an envelope, so the shore stays flat and only the interior undulates. An **enclosing
  snowy mountain ring** (`ChannelFieldMath.RimElevation`, `MapLayout` "Enclosing mountains"
  fields) rises in a baked `bakeMargin` *outside* the playable rectangle, hiding HDRP's
  infinite ocean so the map reads as a closed fjord/valley rather than an island in open
  water; it's 0 inside the play area, so gameplay relief is untouched. The **snowy ground
  albedo** is baked top-down into **`Assets/Generated/TerrainShoreAlbedo.png`** from the
  `MapLayout` Winter ground fields: **snow** (`snowColor`) blankets the flats, **earth**
  (a `dirtColor`↔mossy-green mix) shows on the banks, and **dark rock** (`rockColor`) on the
  steepest faces and along the waterline, with a soft baked **foam line** at the waterline —
  the snow/earth/rock split is driven by slope (`snowSlopeMin`/`snowSlopeMax`) + height above
  water (`snowShoreHeight`) and broken up by **two-octave noise** (`snowNoiseFrequency`,
  `snowPatchiness`) so earth peeks through in irregular patches rather than along a clean
  contour. It's sampled by the mesh's planar world-XZ UVs on a stock **HDRP/Lit** material
  (HDRP/Lit can't read vertex colour, so the blend is baked to a texture). The **authored
  winter values live in `Assets/Configs/MapLayout.asset` and are the source of truth** (current
  values are roughly `snowColor` ≈ (0.58,0.61,0.67) (dirty off-white), `rockColor` ≈ (0.17,0.17,0.19)
  (near-black), `snowPatchiness` ≈ 0.88, `snowSlopeMin` ≈ 12, `snowShoreHeight` ≈ 1.8 — read the
  asset, don't treat these as canonical).
  `WorldWater` is an **HDRP Water System** `WaterSurface` (see below). It's plain static scene
  geometry (no NetworkObject), and the bake saves the scene; re-bake after editing the map.
  (`Spellships/Setup/Build World` re-creates the data + wiring.)
- **Land decoration is scattered edit-time** by `Spellships/Scatter Decoration`
  (`DecorationScatter`): a deterministic, seeded jittered-grid scatter under a `WorldDecor`
  parent — **snow-laden pines** (`PineSnowA`/`PineSnowB`) are the dominant cover from the
  channel banks to the deep inland, with **snow-capped rocks** (`RockSnowA`) and a few bare
  grey-rock and frontier-camp accents, weighted by signed distance from the water. The snow
  props are **AI-generated GLB meshes under `Assets/Art/Snow/`** (each at
  `…/<name>_Assets/selected.glb`), so importing them needs the **`com.unity.cloud.gltfast`**
  package. Props are seated on the current relief surface and kept clear of water, bases,
  turrets, and the spawn. Static, collider-less, non-networked (like the terrain).
  **Run order: Build World → Bake Terrain → Scatter Decoration**, and re-scatter after any
  terrain re-bake (props bake their Y at scatter time; the fixed seed reproduces the layout
  on the new surface).
- **Shore mist is scattered edit-time** by `Spellships/Scatter Shore Mist` (`MistScatter`):
  **18 broad, low, land-centred `LocalVolumetricFog` banks** under a `ShoreMist` root, each
  seated near the waterline so its wide soft edges spill out over the banks and water while the
  plateau interiors stay clear. Cold pale fog; it only renders while volumetric `Fog` is enabled
  on the scene's Sky and Fog volume (`SnowMood`). A few large banks read better than many small
  puffs and stay under HDRP's 64-volume cap.
- **Land is impassible via soft push-back, not walls**: `ChannelField` is an
  allocation-free signed-distance field over the lane segments; `ChannelPushback` on
  the ship (owner-only, `FixedUpdate`) reads it and nudges a beached ship back toward
  the channel, growing with intrusion — ships graze shores but never wedge.
- **Turrets** are per-team lane defences: a stationary `Structure` combatant with a
  `WeaponController`, **server-spawned** from `MapLayout.turrets` by `TurretPlacer`
  (friendly guard the south half, enemy the north), destructible like any combatant.
- **Rendering is HDRP** (High Definition RP); the project moved off URP for the water.
  `WorldWater` is an **HDRP Water System** `WaterSurface` (an infinite ocean at
  `MapLayout.waterY`, so it fills every channel; banks rise above the waterline). It's tuned
  **cold steel-blue** (`scatteringColor` ≈ (0.24,0.42,0.50)) for a calm-but-not-glassy channel:
  the swell is slowed (`timeMultiplier` 0.6) and dialed down to a gentle wide-river amplitude
  (`largeWindSpeed` 16, `largeChaos` 0.6, `largeBand0Multiplier` 0.85, set in `TerrainBaker`)
  so heavy hulls ride it rather than getting tossed, while the fine ripples are carried far out
  and the surface roughened a touch so the calm channel isn't a glassy mirror of the overcast
  sky; **Script Interactions** are on so gameplay can read wave height, and **foam + deformation**
  are on so ship-wake decals show. Tuned for a denser, icy read — short `absorptionDistance`
  (2.5) and **caustics off** — so the sea floor doesn't show through and make the channel look
  shallow. The **sky / fog / exposure / colour grade** come from the scene's `Sky and Fog Volume`
  (`SnowMood.asset`, see [Aesthetic](#aesthetic-gritty-northern-fjord)), with a directional **sun**.
- **Water height for gameplay goes through `WaterProbe`** (`World/WaterProbe`), a thin wrapper
  over HDRP's synchronous CPU query (`WaterSurface.ProjectPointOnWaterSurface`) with a flat
  fallback. Ship bob, wake foam, and water-splash VFX all sample it — there's no separate
  procedural wave model anymore. Projectile splash/detonation thresholds stay on the **flat**
  `waterY` plane (waves don't change gameplay), only cosmetics ride the real surface.

## Networking model

Built on **Netcode for GameObjects** from day one:

- **Scene-based session loop** — the game spans four scenes: **Bootstrap** (the
  persistent `NetworkManager` + `SessionManager`; the only scene that auto-hosts),
  **Lobby**, **Game** (world/outposts/turrets/HUD/`Match`), and **Results**.
  `GameBootstrap` starts the host in Bootstrap, then hands off to `SessionManager`,
  which drives the **Lobby → Game → Results → Lobby** loop via NGO networked scene loads:
  each content scene loads **additively over the persistent Bootstrap scene**, and the
  previous content scene is then unloaded — taking its NetworkObjects with it (every match spawn
  uses `destroyWithScene`, so creeps, projectiles, and turrets clear on the way to Results, not just
  the static world geometry). Bootstrap (NetworkManager + Session) is never unloaded, so the
  persistent objects survive every transition (a `LoadSceneMode.Single` load tears them down
  intermittently, even when `DontDestroyOnLoad`) and each Game load is a genuinely fresh match
  (host = server + local client).
- **Lobby roster** — the persistent `SessionManager` holds a `NetworkList<PlayerSlot>` (one
  seat per real player: name, team, colour, ready). Players change their own seat through
  server RPCs, which the server validates: a **non-empty name** (`PlayerName`), **at most three
  per team** (`RosterMath.TeamHasRoom` — so a full team, or a stale persisted choice that would
  overfill one, is refused and the player keeps their auto-assigned seat), and **per-team colour
  uniqueness** (`ColorAssignment`) so no two teammates share a colour. The lobby greys a full
  team's Join button and any taken colour swatch to match. The host's Start loads the Game. The
  roster persists across the loop; the local player's choices also persist across app restarts
  (`LocalPlayerPrefs`).
- **Ship movement is owner-authoritative**: the owning client drives its
  Rigidbody locally and replicates via an owner-authoritative
  `ClientNetworkTransform` (zero input lag, no reconciliation).
- **Everything else is server-authoritative**: enemy spawning, weapon
  targeting/firing, projectile damage, death, and **abilities** all run only on the
  server. The owner sends a `RequestAbilityRpc(slot, aimPoint)`; the server
  validates the slot's cooldown/phase and executes. Per-slot ability timers are
  replicated (a `NetworkList<AbilityTimer>` keyed by absolute server time) so the
  owner's HUD draws cooldown and active-effect sweeps without trusting client time.
- **Terrain is non-networked static geometry** (deterministically baked, identical on
  every peer), so it carries no NetworkObject. **Creep movement is server-authoritative**
  (`RouteFollower` advances the transform on the server; the server-auth
  `NetworkTransform` replicates it), and **turrets are server-spawned** from the map asset.
- **Ability hotkeys** are read directly from the new Input System's `Keyboard`
  (`AbilityController`), so abilities work without regenerating the input asset;
  promoting them to dedicated input actions is a clean later step.
- Migration seam: to make movement server-authoritative later, send input via a
  ServerRpc, simulate on the server, and swap the ship's `ClientNetworkTransform`
  back to a stock server-authoritative `NetworkTransform`. (`ShipMovementController`
  carries a `TODO(server-auth)` marker.)
- `GameBootstrap` picks host vs client by `CurrentPlayer.IsMainEditor` (main editor / build = host,
  Multiplayer-Play-Mode virtual players = clients). If the host fails to start — almost always UDP 7777
  still held by a leftover editor/build or a stale virtual player — it logs a clear, actionable error
  and falls back to joining the existing host as a client, so a mis-rolled virtual player or a port
  clash recovers instead of stranding on the cameraless Bootstrap scene.

## How to run

- **Solo**: open **`Assets/Scenes/Bootstrap.unity`** and press **Play** — you host
  automatically and land in the **Lobby**, where you pick a name, a team (Blue/Red), and a
  unique colour, then press **Start Game**. Once in a match, steer the hull with **WASD** and
  aim the camera/crosshair with the **mouse** (the cursor is locked for turret-style aiming;
  press **Esc** to release it in the Editor). Drive toward an outpost to bring enemies into
  weapon range.
- **Multiplayer**: use the **Multiplayer Play Mode** package to add virtual
  players; they auto-join the main editor's host. (If a host ever fails to bind because a stale Unity
  instance still holds UDP 7777, the console says so and the instance falls back to client — close
  orphaned `Unity.exe` / virtual players to clear it.)
- `Attack` is bound in the input asset but intentionally **unused** — auto-attack
  firing is automatic. **Special abilities** are on keys **1-4**; aim the arcing
  artillery with the center crosshair (it lands where you're looking).
- **Look-dev**: open **`Assets/Scenes/Sandbox.unity`** and press **Play** to iterate on
  water, bob, and wakes without the netcode flow. It's a copy of `Game` with the match/netcode
  objects stripped, a static overlook camera, and two `SandboxMover`-driven ships (the player Ship
  with its decal wake and a creep with its particle wake) looping inside the river channel. Not in
  the build settings — Editor-only.

## Scripts (`Assets/Scripts/`)

| Script | Role |
| --- | --- |
| `Networking/GameBootstrap` | In Bootstrap: the main editor (and a build) starts Host then hands off to `SessionManager` to load the lobby; extra Multiplayer-Play-Mode instances start as clients and connect to it (`CurrentPlayer.IsMainEditor`). A failed host start (e.g. UDP 7777 already in use) logs a clear error and falls back to joining as a client rather than stranding on Bootstrap. |
| `Networking/SessionManager` | Persistent, server-authoritative session: owns the replicated `SessionPhase`, the `NetworkList<PlayerSlot>` lobby roster (seat-change RPCs with per-team colour uniqueness), and the `NetworkList<ScoreEntry>` match scoreboard (a row per ship — real or AI — plus per-team creeps/towers; `CreditKill`/`CreditShipDeath` per death, reset each Game load); drives the Lobby → Game → Results loop via NGO networked scene loads and survives them (`DontDestroyOnLoad`). `RespawnSeat` respawns a dead ship into its seat. Host `StartGameRpc` / `RequestReplayRpc` step the loop. |
| `Networking/PlayerSlot` | One replicated lobby seat (client id, name, team, colour index, ready, isAI); blittable + `IEquatable` for the roster NetworkList. |
| `Networking/ScoreEntry` | One replicated scoreboard row — players/creeps/towers destroyed plus deaths, for one actor: a ship (a real player by client id, or an AI fill by team + colour) or a whole team's creeps/towers; blittable + `IEquatable` for the scores NetworkList. |
| `Networking/ClientNetworkTransform` | Owner-authoritative `NetworkTransform` for the ship. |
| `Ship/ShipInput` | Pure Move-vector → throttle/turn mapping + input reader. |
| `Ship/ShipMovementController` | Owner-side Rigidbody tank steering; applies keel lateral-grip (`KeelMath`) so the hull tracks its heading instead of skidding; applies the speed-boost multiplier; exposes speed for the HUD. |
| `Ship/ChannelPushback` | Owner-only soft force keeping the ship in the water channels. |
| `Ship/PushbackMath` | Pure push-back force curve (unit tested). |
| `Ship/KeelMath` | Pure keel/lateral-grip velocity model — frame-rate-independently bleeds sideways skid so the hull tracks its heading (unit tested). |
| `Ship/BobOnWater` | Visual-only buoyancy on the ship's `Visual` child (on both the Ship and Enemy prefabs): heave + pitch/roll sampled from the HDRP water surface via `WaterProbe` at the ship's position so the bob rides the swell the player sees; never touches physics or replication. Tuned for heavy hulls on a gentle river (heave 0.5, tilt 0.3). Also owns the cosmetic artillery **recoil kick** (`AddRecoilKick`): an accumulating stern-dip pitch overlaid on the bob that eases back slowly (each shot adds a step), since the ship's Rigidbody is locked to the water plane and can't recoil through physics. |
| `Ship/ShipWakeDecal` | Ship wake as an HDRP **Water Decal** (foam-only) projected onto the surface, centred near the hull and trailing, strength scaled by speed; reads its own transform delta so it works on owner and remote peers; no networking. Only ships **on screen** (plus a pixel margin, via `WorldOverlayProjection.IsVisible`) draw a wake, so off-camera ships don't burn through HDRP's live-water-decal budget. On **both** the Ship and Enemy prefabs (the old particle `ShipWake` is retired). Footprint 7×16; `maxFoam` 10 on the player Ship but 4 on the lighter creep (a sparser wake, and easier on the decal budget) — both over-drive the foam dimmers — and `speedForMax` 20 (foam ramps with speed, countering the dwell-thinning). `maxAmplitude` defaults 0 — deformation carving is wired but off because it flickered at every amplitude. |
| `World/WaterProbe` | Single access point for water height/normal: wraps HDRP's synchronous CPU query `WaterSurface.ProjectPointOnWaterSurface` (`SampleHeight`/`SampleDisplacement`/finite-difference `SampleNormal`) with a flat fallback; domain-reload-safe statics. Read by `BobOnWater`, `ShipWake`, and `ImpactVfxPool` (fallback path unit tested). |
| `World/SandboxMover` | Look-dev only: drives a transform around a flat circular loop at constant speed so wake/bob/water feel can be evaluated in the `Sandbox` scene without the netcode match flow. Never spawned in the shipping game. |
| `Ship/AbilityController` | Server-auth special abilities (keys 1-4) + slot-0 mirror; replicated per-slot timers; data-driven executors. Artillery (slot 1) fires from the rear double gun: a big muzzle plume per shot and a per-shot recoil kick (`BobOnWater.AddRecoilKick`, `AbilityConfig.recoilImpulse`), both shown on every peer. |
| `Ship/ArtilleryGunElevation` | Cosmetically swings the rear artillery barrel to face the target and elevates it for the lob while its ability slot is Active — both the slot phase and the cast heading (`AbilityController.ArtilleryAimDirection`) are replicated, so every peer sees the gun aim where the shells actually fly. Solved as a single rest→aim rotation in the mount's frame, robust to the barrel's authored axes. |
| `Ship/PlayerSpawnPoint` | Per-team scene marker for where a team's ships start; looked up by team (`ForTeam`), fans ships out by spawn slot. |
| `Ship/ShipAgent` | Per-ship identity (replicated colour index + AI flag, staged before spawn); makes an AI ship inert (weapon / abilities / pushback off). |
| `Ship/ShipSpawnService` | Server-only: turns a `SeatPlanner` plan into spawned ships, placed server-side and owned by the seat's player (or server-owned for AI). |
| `CameraRig/ShipAimCamera` | Mouse-aimed third-person turret camera; orbits the ship independent of its heading, crosshair drives ability aim. |
| `CameraRig/LocalCameraRig` | Owner-side hook that hands the local ship to the scene's `ShipAimCamera`. |
| `Combat/Team` | Friendly/Enemy enum used by targeting and unit colors. |
| `Combat/Combatant` | Single team identity + `CombatantKind` (ship/unit/structure[outpost]/turret) for anything damageable; registers with `CombatantRegistry`. |
| `Combat/CombatantRegistry` | List of live combatants on every peer (server scans it for targeting, clients for the minimap); an instance **owned by `MatchController`** (reached via `MatchController.Combatants`), so its lifetime is the match's rather than static. |
| `Combat/DamageResolver` | Shared server hit/AoE resolution: damages any opposing-team `Combatant`. |
| `Combat/Health` | Networked health; server-only damage (+ shield multiplier). `TakeDamage`/`OnDied` carry the attacking `CombatantId` for kill attribution. Despawns on death unless `despawnOnDeath` is off — bases keep it off so a fallen base lingers as a husk through the end banner. Ships/creeps despawn but `DeathEffect` turns the despawn into a sinking wreck. |
| `Combat/HealthMath` | Pure clamp/death helper (unit tested). |
| `Combat/ShieldMath` | Pure damage-mitigation helper (unit tested). |
| `Combat/AbilityTimers` | Pure Ready/Active/Cooling slot timer; blittable for replication (unit tested). |
| `Combat/ArcMath` | Pure artillery launch-velocity / arc math (unit tested). |
| `Combat/AimResolver` | Pure screen-center → ground-plane aim point (unit tested). |
| `Combat/NearestTargetFinder` | Pure nearest-in-range search with optional filter (unit tested). |
| `Combat/CannonArcMath` | Pure broadside-cannon yaw geometry: side (port/starboard), beam centre, in-arc test, arc clamp, speed-capped yaw step (unit tested). `CannonMount` is the Transform actuator over it. |
| `Combat/WeaponController` | Auto-target (opposing team) + fire on cooldown; team from `Combatant`. `WeaponConfig.targetTurrets=false` makes a creep skip towers; exposes `HasTargetInRange` for the route-follower's halt test. Two modes: **single-muzzle** (creeps/turrets, the legacy path) and **broadside** when `mounts` is populated — each `CannonMount` is driven independently on its own cooldown, fired server-side once aimed (or after a ≤0.5s tracking cap), for ~2–4× the fire rate when a flank bears. |
| `Combat/CannonMount` | One broadside gun on the player ship: a visual actuator (no networking) that yaws its turret to track the nearest enemy inside a 130° beam arc — so a gun bears only on its flank, never over bow or stern — and exposes the barrel muzzle. Runs on every peer so remote turrets traverse; the server alone fires (via `WeaponController`). Port/starboard is inferred from the gun's position on the hull. |
| `Combat/Projectile` | Server-spawned straight projectile (small black cannonball); damages the first opposing combatant hit, but passes through turrets when fired by a creep. Optional per-instance bullet-drop (gravity + despawn at the water plane) lets the radial burst's pellets arc into the sea; the server tags what it hit (`ImpactKind`) so a water spurt plays on a sea landing and wood splinters on a hull hit. |
| `Combat/ArtilleryProjectile` | Server-spawned arcing shell; AoE blast on impact. Sails through scenery (incl. the seabed collider) and detonates on the water plane (a plume) or an enemy hull (splinters), tagged via `ImpactKind`. |
| `Combat/ImpactVfxPool` | Client-local pools of cosmetic effects: impact spurt/splinters keyed by `ImpactKind` (played off the replicated despawn, no RPC), plus a **muzzle flash** (`PlayMuzzle`: flash + smoke + sparks, scaled up for the artillery piece) played from each shot via a cheap per-shot RPC. A domain-reload-safe singleton on `WorldRoot`, pools sized past a full radial burst. Fed the `WaterSplash`, `WoodHit`, and `MuzzleFlash` ParticleSystem prefabs. |
| `Combat/TeamColorAccent` | Tints a combatant's team-accent material slots via a per-slot `MaterialPropertyBlock`; accent slots matched by material name (empty list = whole model). Ships wear their per-player palette colour (`ShipAgent.ColorIndex` → `TeamColors`); creeps/buildings wear the flat team tint (`TeamPalette`). On Ship/Enemy/Outpost/Turret. |
| `Combat/DeathEffect` | Turns a ship/creep's instant despawn into a sinking wreck. The server flags a replicated `dying` marker on `Health.OnDied` (the moment before despawn, so it rides the despawn out — the projectile-impact pattern); every peer then, in `OnNetworkDespawn`, detaches the `Visual` node so it outlives the network object, hands it to a `SinkingHusk`, and spawns the `SinkSurfaceFx` at the waterline. The marker tells a real death apart from a teardown despawn (match end / scene unload), which still blinks out. Cosmetic and client-local; capped so a wave of deaths can't flood the scene with wrecks. On Ship/Enemy. |
| `Combat/SinkingHusk` | Cosmetic wreck animator on a detached model node: drives it down and over via `SinkMath` until it is well under the water, then destroys it; disables the node's `BobOnWater` so it founders instead of bobbing. Never networked — each peer runs its own. |
| `Combat/SinkSurfaceFx` | The waterline half of a death (the hull is a separate `SinkingHusk`): an HDRP `WaterDecal` foam bloom (only WaterDecals draw onto the water; reuses the wake decal material), a soft dark shadow quad that holds then fades (HDRP water hides the submerged hull, so the shadow is drawn explicitly), and a few bubble particles. Self-timed, cosmetic, client-local. |
| `Combat/SinkPreview` | Sandbox-only helper (on `SandboxShip_Player`): a `Play Sink` context-menu action that clones the visual and runs a `SinkingHusk` + `SinkSurfaceFx`, for tuning the sink feel without the lobby→game netcode. |
| `Combat/TeamPalette` | Canonical team-identity colours (blue / red), sourced from `TeamColors` and shared by the non-ship accents and the minimap blips. Absolute colours; the HUD decides which team is "us" per the local player. |
| `Enemies/RouteFollower` | Server-only: marches a creep along its assigned lane, turning to face its travel direction (so enemy units, who walk it in reverse, lead with the bow); halts while its `WeaponController` has a target in range (stops for creeps/ships/outposts, never towers) and resumes when clear. Each unit tracks a **fixed lateral slot** off the centerline (assigned at spawn), travelling its own parallel sub-lane, so a wave fans into a band across the lane instead of funnelling single-file onto the centerline — seeking the bare waypoint would snap every unit onto the centre and collapse the spread. The slot's sign is the travel-perpendicular, so the two teams ride opposite sides and meet down the middle. A light bounded separation keeps units sharing a slot from stacking nose-to-tail; facing comes from the stable lane-segment direction (no weaving or flipping). |
| `Enemies/RouteFollowMath` | Pure waypoint-advance / lane-direction math (unit tested). |
| `Enemies/SpawnGroupTimer` | Pure wave-cadence timer: a burst of pulses spaced apart, then a longer gap before the next group (unit tested). |
| `Enemies/OutpostSpawner` | Server-only wave spawner for its team (`SpawnGroupTimer`): each pulse releases one unit on **every** lane, each given a random lateral slot (used for both its spawn position and its `RouteFollower` offset) so the wave starts already fanned across the lane; capped per team as a safety ceiling. |
| `UI/HudController` | Drives the UI Toolkit HUD: minimap (terrain backdrop + ship boat-markers in each ship's true colour with a local camera cone + paler unit/structure dots; rotated so the local player's base is at the bottom), ability cooldown sweeps, speed bar, crosshair, the local player's own **health bar** (a `HealthBarElement` in the HUD, always visible with a number, driven from the local ship's `Health`; uses `OverheadWidgetConfig`), and a centred **respawn countdown** radial while the local ship is dead (driven client-side from `MatchController.RespawnDelay`). Banner + minimap orientation key off the local player's team (`SessionManager` roster). |
| `UI/RadialCooldown` | Custom `VisualElement` drawing a radial cooldown/effect sweep via `Painter2D`. |
| `UI/WorldHealthBarsController` | Second component on the HUD `UIDocument`: pools an `OverheadWidget` per live combatant (except the local player), screen-projected from world points (anchored over each entity's visual centre), mirroring the minimap's pool/prune loop. Every ship except the local player's shows a nameplate (palette colour; AI labelled `[AI] <colour>`); the bar shows only when damaged (allegiance-tinted, tick segments, ghost trail), outposts add a number. Reads replicated `Health.Current`; tuned by `OverheadWidgetConfig`. |
| `UI/OverheadWidget` | Per-entity container that stacks a nameplate above a `HealthBarElement` at the entity's screen anchor; each child shows/hides independently (a full-health enemy still shows its name) via fixed offsets so toggling one never reflows the other. |
| `UI/HealthBarElement` | Custom `VisualElement` (`Painter2D`): one bar — empty track, lagging ghost trail, live fill, fixed-HP tick separators, border — plus an optional numeric readout centred over it; owns its ghost easing, repaints only on change. Reused by the overhead widgets and the HUD self-bar. |
| `Core/UI/HealthBarMath` | Pure health-bar maths: fill fraction, full-health/pre-spawn hide test, tick-segment count, downward-only ghost easing (unit tested, Core). |
| `Core/UI/WorldOverlayProjection` | Pure world-overlay helpers: behind-camera/off-screen cull and distance alpha/scale falloff over a `WorldToScreenPoint` result (unit tested, Core). |
| `UI/HudPreviewPopulator` | **Preview-only** (`[ExecuteAlways]`): fills the HUD with dummy ability slots / speed / minimap so the layout can be iterated in the `HudSandbox` scene without the netcode match flow. Not used in a real match (that's `HudController`). |
| `UI/MinimapProjection` | Pure world-XZ → normalized minimap projection over a per-axis rectangle, so the frame matches the map's shape (unit tested). |
| `UI/MinimapShipMarker` | `Painter2D` minimap marker: a boat that points the ship's heading, plus a camera-angle cone for the local ship. |
| `UI/LobbyController` | Drives the lobby screen: two team columns from the roster, name/team/colour pickers (taken colours and full teams grey out), host-only Start; all changes go through `SessionManager` RPCs. |
| `UI/LocalPlayerPrefs` | Persists the local player's name/team/colour across app restarts (PlayerPrefs); sent to the server on lobby entry. |
| `UI/ResultsController` | Drives the Results screen: a full-screen scoreboard with the two teams stacked as tables — ship rows (real players joined to the roster, AI fill named `[AI] {colour}`) ranked by enemy ships killed (ties: towers then creeps), then per-team creeps/towers and a totals row, with a Deaths column and the local player's row highlighted — from the replicated `Scores`/`Roster`, a winner title, and a host-only Replay → lobby (bottom-right). |
| `Input/InputSystem_Actions` | Generated input wrapper (lives here so it shares the `Spellships` assembly). |
| `World/MapLayout` | Authored source of truth: lanes, relief params, **Winter ground** colours/thresholds (snow/rock/earth), bases, turret sites, decoration params. |
| `World/ChannelField` / `ChannelFieldMath` | Channel signed-distance field + pure relief/geometry math, incl. `HillElevation` (additive inland Perlin hills) and `RimElevation` (the enclosing mountain ring baked outside the play area) (unit tested). |
| `World/ChannelFieldAuthority` | Scene holder that builds the `ChannelField` and exposes it to ships. |
| `World/TurretPlacer` | Server-spawns turrets from `MapLayout` on server start, into the Game scene (`destroyWithScene`) so they clear on the Results transition. |
| `Match/MatchController` | Server-authoritative match lifecycle and the session-scoped owner of `CombatantRegistry`. Scene NetworkObject with a static `Instance` (like `ChannelFieldAuthority`); replicates `MatchPhase` + the winning `Team`. Reports every combatant death to `SessionManager.CreditKill` (attributed via `CombatantId`); a dead ship's death is tallied (`CreditShipDeath`) and its seat respawned after `MatchConfig.respawnDelay`. When a base (outpost) falls the other team wins and, after `MatchConfig.restartDelay` (the end-banner duration), hands off to `SessionManager` to load Results — no in-place restart. Gates `OutpostSpawner` and respawns to `InProgress`. |
| `Match/MatchPhase` | WaitingForPlayers → InProgress → Ended enum, replicated to every peer for the HUD (Core). |
| `Match/MatchRules` | Pure win resolution — the team whose base still stands (unit tested, Core). |
| `Core/Session/SessionPhase` | Lobby → InGame → Results enum, replicated by `SessionManager` (Core). |
| `Core/Session/TeamColors` | Per-team ship colour palettes (3 each); `ColorFor(team, index)` (Core). |
| `Core/Session/ColorAssignment` | Pure per-team colour-uniqueness resolution (unit tested, Core). |
| `Core/Session/RosterMath` | Pure roster maths: AI-fill counts, default-team choice, and team-capacity check (unit tested, Core). |
| `Core/Session/PlayerName` | Pure display-name validation: trim, length cap, reject blank (unit tested, Core). |
| `Core/Session/SeatPlanner` | Pure match seating: roster → per-team seats, real players first then inert AI fill, colours unique (unit tested, Core). |
| `Core/Session/ScoreTally` | Pure scoring rules: which column a kill counts toward, the scoreboard-row actor (player / AI ship / creeps / towers), a per-row tally, and the results ranking (`CompareShipRank`: ships, then towers, then creeps) (unit tested, Core). |
| `Core/Combat/CombatantKind` | Ship/Unit/Structure/Turret enum (drives targeting, the unit cap, minimap, scoring) (Core). |
| `Core/Combat/CombatantId` | Blittable kill-attribution id — a real player (by client id), a team's creeps or towers (by team), or None; threaded through the damage chain (Core). |
| `Core/Combat/SinkMath` | Pure sinking-wreck motion curve: vertical plunge, list-roll, and bow-pitch over time (the wreck lists early then noses under with gathering speed), driving `SinkingHusk` (unit tested, Core). |
| `Editor/World/TerrainBaker` | Edit-time bake (`Spellships/Bake Terrain From MapLayout`): relief mesh (gentle banks + rolling hills) with planar UVs, the **snow/earth/rock shore-albedo texture** baked by slope + height + two-octave noise from `MapLayout`'s Winter ground fields (with a soft foam line at the waterline) on HDRP/Lit, and the `WorldWater` **HDRP `WaterSurface`** (cold steel-blue, gentle wide-river swell, icy/deep look via short absorption + caustics off, foam/deformation/script-interactions on); saves the scene. |
| `Editor/World/DecorationScatter` | Edit-time, seeded scatter (`Spellships/Scatter Decoration`) of snow props under `WorldDecor` — snow pines (`PineSnowA`/`PineSnowB`) + snow-capped rocks (`RockSnowA`) as GLBs under `Assets/Art/Snow/` (needs `com.unity.cloud.gltfast`), plus bare-rock/camp accents; seated on the relief, clear of water/bases/turrets. |
| `Editor/World/MistScatter` | Edit-time scatter (`Spellships/Scatter Shore Mist`) of 18 broad, low, land-centred `LocalVolumetricFog` banks under a `ShoreMist` root, seated near the waterline so cold pale mist hugs the shores; renders only while the scene's Sky and Fog volume (`SnowMood`) has volumetric fog on. |
| `Editor/World/MinimapBaker` | Edit-time bake of the top-down **terrain image** for the minimap backdrop (`Spellships/Bake Minimap`): frames to the HUD's map extent and auto-assigns the PNG to `HudController`. Re-run after re-baking terrain. |
| `Editor/World/WorldSetup` | One-shot menu setup of the world's configs/prefabs/scene wiring. |
| `Editor/World/MatchSetup` | Menu `Spellships/Setup/Build Match`: creates the `MatchConfig`, the scene `Match` NetworkObject (`MatchController`), and clears the Outpost prefab's `despawnOnDeath`. Run after Build World. |
| `Editor/SessionSetup` | Menu `Spellships/Setup/Build Session`: creates `SessionConfig` and registers the four loop scenes (Bootstrap/Lobby/Game/Results) in the build settings. |
| `Editor/ArtSetup` | Menu `Spellships/Setup/Apply Quaternius Art`: swaps the placeholder primitives on the combatant prefabs for the Quaternius models (each a uniformly scaled `Visual` child; folds the old root scale onto the collider; binds the pirate atlas). Re-runnable; the per-model scale/yaw/offset table is the place to tune placement. |
| `Editor/VfxSetup` | Menu `Spellships/Setup/Build Impact VFX`: builds the soft particle sprite, the water-spurt/wood-hit particle materials, and their ParticleSystem prefabs from code. Re-runnable and **GUID-stable** (modifies assets in place, never delete+recreate) so dependents like the wakes don't break to magenta. |
| `Editor/DeathVfxSetup` | Menu `Spellships/Setup/Build Death VFX`: builds the `SinkShadow`/`SinkBubbles` materials and the `SinkSurfaceFx` prefab (foam `WaterDecal` reusing the wake material + dark shadow quad + bubble particles) for `DeathEffect`. Re-runnable and GUID-stable. |
| `Editor/EditorSceneGuard` | Wraps an editor command that dirties scenes: `Run(caller, body)` refuses over unsaved work or an open prefab stage, then saves what the body dirtied, so no command leaves a scene that raises a save dialog on the next reload. |
| `Editor/TestFileRunner` | Menus `Spellships/Run EditMode Tests (write results file)` / `Run PlayMode Tests (write results file)`: run a whole test mode and write counts, failures, duration and the slowest tests to `Tools/results/`; `Tools/editor.py test --all` drives them. |
| `Editor/TimeScaleGuard` | Restores `Time.timeScale` to 1 when Play mode exits, so a run stopped mid-slow-motion or mid-pause does not leave the next session frozen. |
| `Editor/BuildScript` | `Build()` is the headless StandaloneWindows64 build `Tools/build.ps1` calls; menu `Spellships/Build Player` makes a development build to `Build/` from the open Editor. |
| `Core/RequireReference` | Helper: fail loud + disable a component when a required serialized reference is unassigned. |

## Config assets (`Assets/Configs/`)

All tuning lives in ScriptableObjects, editable in the Inspector:

- `ShipConfig` — forces, turn torque, max speed, damping, **keel handling**
  (`lateralGrip`, `forwardDrag`), health, and the ship's `abilities[]` loadout (slots 1-4).
- `WeaponConfig` — range, cooldown, damage, `targetTurrets` (off for `CreepWeapon` so creeps
  ignore towers), projectile prefab/speed/lifetime. Assets: the ship's `WeaponConfig`, plus
  `CreepWeapon` (AD units) and `TurretWeapon` (turrets).
- `OutpostConfig` — enemy prefab, wave cadence (group size, pulse interval, group gap), max alive
  (safety cap), and fallback ring radii (used only in scenes with no MapLayout).
- `UnitConfig` — creep move speed (when it halts to fight is now driven by its weapon's range).
- `PushbackConfig` — soft push-back start distance, force gain, and max force.
- `MatchConfig` — `restartDelay` (seconds the Victory/Defeat end banner shows before the server
  hands off to Results) and `respawnDelay` (seconds before a dead ship's seat respawns).
- `SessionConfig` — the session loop's scene names, the default player name, and
  players-per-team (3; empty seats fill with AI).
- `MapLayout` — the world's lanes (centerlines + width), relief params (water level,
  channel depth, land height, bank width, rolling-hill height/frequency/inland ramp/offset),
  the **Winter ground** colours/thresholds (`snowColor`, `rockColor`, `dirtColor`,
  `snowSlopeMin`/`snowSlopeMax`, `snowShoreHeight`, `snowNoiseFrequency`, `snowPatchiness` —
  the source of truth for the baked terrain albedo), base positions, turret sites, and
  decoration scatter params (spacing, shore margin, clearance, seed).
- `OverheadWidgetConfig` — the look of everything that floats above an entity (overhead widgets +
  the reused HUD self-bar): bar size, per-kind height above the entity, the muted allegiance-tinted
  palette (ally/enemy fill, deep-purple empty, ghost trail, ticks, border), `hpPerSegment`/`maxSegments`
  tick density, ghost hold/ease timing, nameplate font + gap, number font (and which kinds show a
  number), and the camera-distance fade/scale range. Size/font/gap edits apply live in play.
- `AbilityConfig` — one per special ability: type, cooldown, active duration, and the
  per-type tuning (artillery shots/arc/AoE + `recoilImpulse` for the stern-dip kick,
  speed/damage multipliers, pulse count + radial launch pitch, projectile prefab/speed/lifetime).
  Four assets: `Ability_Artillery` (now 4 shots, with an Active window so the barrel elevates
  while firing), `Ability_SpeedBoost`, `Ability_Shield`, `Ability_Pulse`.

## Prefabs (`Assets/Prefabs/`)

`Ship` (player), `Enemy` (AD unit), `Turret`, `Projectile`, `ArtilleryProjectile`,
`Outpost`. Ship/Enemy/Turret/Projectile/ArtilleryProjectile are registered network
prefabs. **Every combatant carries a `Combatant` + `Health`**: the Ship (kind `Ship`,
+ `AbilityController` + `ChannelPushback`), the Enemy (kind `Unit`, + `WeaponController`
+ `RouteFollower`), the Turret (kind `Turret`, + `WeaponController`), and the Outpost
(kind `Structure`, with `Health.despawnOnDeath` off so a destroyed base lingers as a husk
through the end banner). The Ship and Enemy also carry `DeathEffect`, which turns their death-despawn into a sinking
wreck (the `Visual` node detaches into a `SinkingHusk`, plus a waterline `SinkSurfaceFx`: foam decal + shadow + bubbles). The Ship's
`WeaponController` runs in **broadside mode**: its four
deck cannons each carry a `CannonMount` (turret + barrel muzzle), and the rear double gun
carries `ArtilleryGunElevation` and hosts the artillery muzzle. The two outposts are placed
in the scene (`Outpost_Friendly` bottom, `Outpost_Enemy` top), repositioned to the lane mouths
and given the `MapLayout` so they spawn onto lanes; a `WorldRoot` object carries
`ChannelFieldAuthority` + `TurretPlacer` + `ImpactVfxPool` (the local cosmetic-VFX pools, fed the
`WaterSplash`, `WoodHit`, and `MuzzleFlash` ParticleSystem prefabs), and a scene `Match`
NetworkObject carries `MatchController` (the match lifecycle + combatant registry). The ship's
`Visual` child carries `BobOnWater`; the ship root carries `ShipWakeDecal` (an HDRP water-decal
wake, on both the Ship and Enemy prefabs).
The HUD lives on a `UIDocument` GameObject (with `HudController` + `WorldHealthBarsController`
+ a `PanelSettings`) sourcing `Assets/UI/Hud.uxml`. These gameplay objects live in **`Assets/Scenes/Game.unity`**;
the persistent `NetworkManager` + `Session` (`SessionManager`) live in
**`Assets/Scenes/Bootstrap.unity`**, with the **Lobby** screen (a `UIDocument` + `LobbyController`,
`Assets/UI/Lobby.uxml`) and a still-placeholder **Results** scene alongside.

Most combatants' **visible mesh is a Quaternius low-poly model** (CC0, under
`Assets/Art/Quaternius/`) parented as a `Visual` child — the Enemy a small sailboat
(`BoatWSail`), the Turret a watchtower, the Outpost a harbour port. The **player Ship** instead
uses the **AncientWaves** 3-masted warship (`Assets/Art/AncientWaves/PlayerShip.fbx`), whose
hull, masts, sails, and five guns are separate sub-meshes — driving the broadside turrets, the
elevating artillery gun, and per-barrel muzzle anchors. Its art is split across per-part
materials (`Ship_Wood` / `Ship_Metal` / `Sail`), and `TeamColorAccent` tints the **`Sail`**
material so each player's colour rides the sails, not the whole hull. The gameplay collider /
Rigidbody / network components stay on the root, so art can be rescaled/reoriented without
touching physics. `Spellships/Setup/Apply Quaternius Art` (`ArtSetup`) is the re-runnable swap
for the Quaternius combatants; it also makes those **sails double-sided** so they aren't
see-through from behind. Projectiles stay
primitive spheres — small and **black**, like cannonballs (the visual shrinks while the collider
keeps its gameplay size).

## Tests

EditMode tests cover the pure logic (`NearestTargetFinder`, `SpawnGroupTimer`,
`ShipInput`, `HealthMath`, `ShieldMath`, `AbilityTimers`, `ArcMath`, `AimResolver`,
`MinimapProjection`, `ChannelFieldMath`, `RouteFollowMath`, `PushbackMath`, `KeelMath`,
`WaterProbe` (fallback path), `MatchRules`, `TeamColors`, `ColorAssignment`, `RosterMath`,
`CombatantId`, `PlayerName`, `ScoreTally`, `SeatPlanner`, `HealthBarMath`, `WorldOverlayProjection`,
`SinkMath`).
Run them with `/unity-test`: `python Tools/editor.py test <Fixture> …` against the open Editor,
or `Tools/run-tests.ps1` when it is closed ([tooling.md](tooling.md#tests)).

## Not done yet (needs a human / future work)

- **Art is a prototype placeholder-upgrade**: Quaternius low-poly models (CC0) replace the
  primitives but aren't final. FantasyRTS buildings use a flat-colour palette (clean, but their
  detailed per-building PNGs are a glTF-pipeline texture that does **not** map onto the FBX UVs —
  baked detail would need a glTF re-import via glTFast; the `FantasyRTS/PNG/` folder is otherwise
  unused). Per-model seating offsets and scale in the `ArtSetup`/`DecorationScatter` tables are
  first-pass to-taste values. The **snowy-winter aesthetic** (mood/sky/post via `SnowMood.asset`,
  the snow-terrain albedo, snow pines/rocks, shore mist) is itself first-pass and wants an artist
  pass — colour grade, fog density, and the winter ground thresholds are all tuned-to-taste.
- Game-feel tuning of movement and the turret camera — `ShipAimCamera` (on the Main
  Camera) exposes `distance`, `pivotHeight`, the pitch range, mouse `sensitivity`,
  and `invertVertical`; the defaults are a first pass and will want tuning to taste.
- Ability balance and real HUD icon art (placeholders for now). Impact VFX (`ImpactVfxPool`:
  water spurt + brown wood splinters) are in and fully local; the ParticleSystem looks are
  first-pass — rebuild via `Spellships/Setup/Build Impact VFX` and tune the prefabs. No SFX yet.
- **Water** is now HDRP's built-in **Water System** (`WorldWater` `WaterSurface`), not a custom
  shader. Appearance (colour/scattering/foam), the gentle-river swell/bob, and the foam-only wake
  are tuned-to-taste first-pass values — iterate in the `Sandbox` scene. **Shoreline foam** is a
  soft static surf band baked into the shore albedo at the waterline (`TerrainBaker`, `Foam*` consts):
  HDRP's *simulation* foam is wave-driven, so a calm river produces none and `simulationFoamMask`
  can only restrict it, not create it — a baked line is the reliable stylized fix (a dynamic on-water
  version would need a custom water-decal shader graph + depth mask). Outstanding water work: the
  wake is **foam-only** (deformation carving flickered at every amplitude, so it's off — revisit if
  the flicker can be solved); **both ships now spawn a water decal** so watch the HDRP water-decal
  atlas budget with many creeps; and the channels render as a **flat ocean** rather than **flowing
  rivers** (a current/flow map from the lane polylines is a later upgrade).
- **URP→HDRP migration is complete**: the URP package is removed and post-processing
  (exposure/colour grade/tonemapping) runs as HDRP volume overrides on the scene's Sky and Fog
  volume (`SnowMood.asset`). Remaining HDRP polish: Lobby/Results scene lighting (their placeholder
  suns are intensity-1 and no longer cast shadows) and folding the snowy mood into them too.
- Promote ability hotkeys from raw `Keyboard` reads to dedicated input actions.
- **Lobby → Game → Results loop is functional end-to-end** (lobby pick + host Start →
  roster-driven spawn with inert AI fill → kills attributed to the player, creep, or tower that
  dealt them → dead ships respawn after a delay, with a centred respawn-countdown radial on the HUD →
  base falls → a full-screen Results scoreboard (player + AI ship rows ranked by ships killed, per-team
  creeps/towers, kills and deaths) → host Replay → lobby; MPPM-testable). Remaining is polish: lobby
  **visual design**, real **AI behaviour** (fill ships are inert respawning targets for now), handling
  **>6 players** (spectators), and the per-ship colour reads muddy on the single-atlas hull (a dedicated
  accent surface would be cleaner).
- Game-feel tuning of the new world: push-back force curve (`PushbackConfig`), creep
  speed / lane pacing (`UnitConfig`), turret range/damage balance, base ergonomics
  (spawn harbour, ship fan direction), and exact lane shapes/scale (`MapLayout`).
- Creep anti-stacking is **fixed lateral lane slots** + a light bounded **separation** (`RouteFollower`) —
  a wave fans across its lane and the two teams keep to opposite sides, but units don't truly path around
  arbitrary obstacles; a NavMesh/steering pass is a later upgrade.
- Upgrades and a win/loss condition.
