# Gameplay Overview

Spellships is a MOBA-like game where players are **ocean-going ships**. Weapons
auto-target the nearest enemy (Vampire-Survivors style), so the player only
manages **positioning** and (later) upgrades.

This doc is the entry point for the gameplay foundation. Keep it terse and in
sync with the code (see the sync rule in `CLAUDE.md`).

## Current foundation (vertical slice)

- A player **ship** with **tank/boat steering** (WASD: **hold** W/S to
  throttle, A/D to turn), Rigidbody physics. The hull steering is **decoupled** from
  the camera: a third-person **turret camera** (`ShipAimCamera` on the Main Camera)
  orbits the ship by **mouse**, and the center crosshair aims the special abilities —
  so you point with the mouse and drive with the keyboard, like operating a turret.
  (The old Cinemachine chase cam is disabled; `CinemachineBrain` is off and the
  `FollowCamera` vcam deactivated.)
- A large **water-and-land map** oriented bottom-to-top: grass land cut by **water
  channels** (the "lane graph") with **sandy shores** on the banks. The **friendly
  outpost** floats at the bottom lane mouth (-Z, ~−150), the **enemy outpost** at the
  top (+Z, ~150). Both spawn AD units on a timer — friendly ADs are **green**, enemy
  ADs **red** (`Team` enum, replicated per unit). **One outpost per team** is an
  assumed invariant: `OutpostSpawner` enforces its `maxAliveEnemies` cap by counting
  live units *per team* from `CombatantRegistry`, so two same-team outposts share one cap.
- Players spawn next to the friendly outpost (`PlayerSpawnPoint` marker +
  `ShipSpawnPlacer`), fanned out by a compact server-assigned spawn slot so
  placement stays dense across reconnects (raw NGO client ids don't).
- A ship **weapon** that auto-targets the nearest **opposing-team** combatant in
  range and fires projectiles on a cooldown; projectiles pass through allies.
- **Four special abilities** on keys **1-4** (HUD slots 1-4; slot 0 is the
  auto-attack): (1) arcing **artillery** — three staggered shells lobbed to the
  crosshair with AoE on impact (only fires when the crosshair is on the water, and
  clamps to `AbilityController.maxAimRange`); (2) **speed boost** — double speed for 5s; (3)
  **shield** — halve incoming damage for 10s; (4) **pulse** — a ring of short-range
  projectiles. Each is data-driven by an `AbilityConfig`, server-authoritative, and
  damages any opposing-team combatant (ships, units, outposts — PvP-ready).
- **Team identity is unified** on a `Combatant` component (ship/unit/outpost), the
  single source for targeting, damage resolution, and the minimap.
- A **UI Toolkit HUD** (`Hud.uxml`/`Hud.uss`, driven by `HudController`): a
  bottom-right **blip minimap**, five **ability icons** with radial cooldown /
  active-effect sweeps, a bottom-left **speed** value + bar, and a center
  **crosshair** for aiming abilities. (Replaces the old uGUI speed readout.)
- AD units (**creeps**) are assigned a **lane** round-robin at spawn and march its
  centerline toward the enemy base (friendly forward, enemy in reverse), halting to
  fire only when an enemy **ship** is in range; on reaching the far base their weapon
  engages the enemy outpost. Their colliders are **triggers** so ships plow through
  them instead of wedging.

## World & terrain

- The world is **derived from one authored asset**, `MapLayout`
  (`Assets/Configs/MapLayout.asset`): lanes (channel centerlines + width), relief
  params (water level, channel depth, land height, bank width), shore colours, base
  positions, and turret sites. One source drives the terrain, shores, ship push-back,
  creep routes, and turret spawns — so reshaping the map (e.g. widening a channel) is
  a data edit, not geometry work.
- The **terrain is baked edit-time** from `MapLayout` via
  `Spellships/Bake Terrain From MapLayout` (`TerrainBaker`): a relief mesh
  (`Assets/Generated/WorldTerrain.mesh`) of grass plateaus, sloped sandy banks, and
  sunken channels. The shore is a sand→grass gradient baked into vertex colours and
  drawn by the `Spellships/TerrainShore` shader (`MapLayout.shoreBlend` tunes the band
  width), alongside a flat `WorldWater` plane. It's plain static scene geometry (no
  NetworkObject), and the bake saves the scene; re-bake after editing the map.
  (`Spellships/Setup/Build World` re-creates the data + wiring.)
- **Land is impassible via soft push-back, not walls**: `ChannelField` is an
  allocation-free signed-distance field over the lane segments; `ChannelPushback` on
  the ship (owner-only, `FixedUpdate`) reads it and nudges a beached ship back toward
  the channel, growing with intrusion — ships graze shores but never wedge.
- **Turrets** are per-team lane defences: a stationary `Structure` combatant with a
  `WeaponController`, **server-spawned** from `MapLayout.turrets` by `TurretPlacer`
  (friendly guard the south half, enemy the north), destructible like any combatant.

## Networking model

Built on **Netcode for GameObjects** from day one, but with no lobby:

- **Auto-host on Play** — `GameBootstrap` calls `StartHost()` when the scene
  loads, so a single player "just works" (host = server + local client).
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
- `GameBootstrap` has a `TODO(mppm)` seam for Multiplayer Play Mode tag-based
  client/host role selection.

## How to run

- **Solo**: press **Play** — you host automatically and your ship spawns. Steer the
  hull with **WASD** and aim the camera/crosshair with the **mouse** (the cursor is
  locked for turret-style aiming; press **Esc** to release it in the Editor). Drive
  toward an outpost to bring enemies into weapon range.
- **Multiplayer**: use the **Multiplayer Play Mode** package to add virtual
  players (the MPPM auto-join branch is still a TODO in `GameBootstrap`).
- `Attack` is bound in the input asset but intentionally **unused** — auto-attack
  firing is automatic. **Special abilities** are on keys **1-4**; aim the arcing
  artillery with the center crosshair (it lands where you're looking).

## Scripts (`Assets/Scripts/`)

| Script | Role |
| --- | --- |
| `Networking/GameBootstrap` | Auto-starts Host on Play (no lobby). |
| `Networking/ClientNetworkTransform` | Owner-authoritative `NetworkTransform` for the ship. |
| `Ship/ShipInput` | Pure Move-vector → throttle/turn mapping + input reader. |
| `Ship/ShipMovementController` | Owner-side Rigidbody tank steering; applies the speed-boost multiplier; exposes speed for the HUD. |
| `Ship/ChannelPushback` | Owner-only soft force keeping the ship in the water channels. |
| `Ship/PushbackMath` | Pure push-back force curve (unit tested). |
| `Ship/AbilityController` | Server-auth special abilities (keys 1-4) + slot-0 mirror; replicated per-slot timers; data-driven executors. |
| `Ship/PlayerSpawnPoint` | Scene marker for where player ships start. |
| `Ship/ShipSpawnPlacer` | Moves the owner's ship to the spawn point on spawn, fanned out by its server-assigned slot. |
| `Ship/SpawnSlotAllocator` | Server-side pool of compact, reusable spawn slots (NGO client ids aren't dense). |
| `CameraRig/ShipAimCamera` | Mouse-aimed third-person turret camera; orbits the ship independent of its heading, crosshair drives ability aim. |
| `CameraRig/LocalCameraRig` | Owner-side hook that hands the local ship to the scene's `ShipAimCamera`. |
| `Combat/Team` | Friendly/Enemy enum used by targeting and unit colors. |
| `Combat/Combatant` | Single team identity (ship/unit/structure) for anything damageable; registers with `CombatantRegistry`. |
| `Combat/CombatantRegistry` | List of live combatants on every peer — server scans it for targeting, clients for the minimap. |
| `Combat/DamageResolver` | Shared server hit/AoE resolution: damages any opposing-team `Combatant`. |
| `Combat/Health` | Networked health; server-only damage (+ shield multiplier) + despawn. |
| `Combat/HealthMath` | Pure clamp/death helper (unit tested). |
| `Combat/ShieldMath` | Pure damage-mitigation helper (unit tested). |
| `Combat/AbilityTimers` | Pure Ready/Active/Cooling slot timer; blittable for replication (unit tested). |
| `Combat/ArcMath` | Pure artillery launch-velocity / arc math (unit tested). |
| `Combat/AimResolver` | Pure screen-center → ground-plane aim point (unit tested). |
| `Combat/NearestTargetFinder` | Pure nearest-in-range search with optional filter (unit tested). |
| `Combat/WeaponController` | Server-only auto-target (opposing team) + fire on cooldown; team from `Combatant`. |
| `Combat/Projectile` | Server-spawned straight projectile; damages first opposing combatant hit. |
| `Combat/ArtilleryProjectile` | Server-spawned arcing shell; AoE blast on impact. |
| `Enemies/Enemy` | AD unit presentation: green/red tint from its `Combatant` team. |
| `Enemies/RouteFollower` | Server-only: marches a creep along its assigned lane; halts to fire only for enemy ships. |
| `Enemies/RouteFollowMath` | Pure waypoint-advance / lane-direction math (unit tested). |
| `Enemies/SpawnTimer` | Pure interval timer (unit tested). |
| `Enemies/OutpostSpawner` | Server-only timed AD spawning for its team, capped per team; round-robins spawns across lanes (`LaneCursor`). |
| `UI/HudController` | Drives the UI Toolkit HUD: minimap blips, ability cooldown sweeps, speed bar, crosshair. |
| `UI/RadialCooldown` | Custom `VisualElement` drawing a radial cooldown/effect sweep via `Painter2D`. |
| `UI/MinimapProjection` | Pure world-XZ → normalized minimap projection (unit tested). |
| `Input/InputSystem_Actions` | Generated input wrapper (lives here so it shares the `Spellships` assembly). |
| `World/MapLayout` | Authored source of truth: lanes, relief params, bases, turret sites. |
| `World/ChannelField` / `ChannelFieldMath` | Channel signed-distance field + pure relief/geometry math (unit tested). |
| `World/ChannelFieldAuthority` | Scene holder that builds the `ChannelField` and exposes it to ships. |
| `World/TurretPlacer` | Server-spawns turrets from `MapLayout` on server start. |
| `Editor/World/TerrainBaker` | Edit-time bake: relief mesh with a vertex-colour shore + water plane; saves the scene (menu item). |
| `Shaders/TerrainShore` | URP lit shader drawing the terrain's baked sand→grass vertex-colour gradient. |
| `Editor/World/WorldSetup` | One-shot menu setup of the world's configs/prefabs/scene wiring. |
| `Core/RequireReference` | Helper: fail loud + disable a component when a required serialized reference is unassigned. |

## Config assets (`Assets/Configs/`)

All tuning lives in ScriptableObjects, editable in the Inspector:

- `ShipConfig` — forces, turn torque, max speed, damping, health, and the ship's
  `abilities[]` loadout (slots 1-4).
- `WeaponConfig` — range, cooldown, damage, projectile prefab/speed/lifetime. Assets:
  the ship's `WeaponConfig`, plus `CreepWeapon` (AD units) and `TurretWeapon` (turrets).
- `OutpostConfig` — enemy prefab, spawn interval, max alive, min/max spawn radius.
- `UnitConfig` — creep move speed + the enemy-ship range that makes it halt to fire.
- `PushbackConfig` — soft push-back start distance, force gain, and max force.
- `MapLayout` — the world's lanes (centerlines + width), relief params (water level,
  channel depth, land height, bank width), shore colours, base positions, turret sites.
- `AbilityConfig` — one per special ability: type, cooldown, active duration, and the
  per-type tuning (artillery shots/arc/AoE, speed/damage multipliers, pulse count,
  projectile prefab/speed/lifetime). Four assets: `Ability_Artillery`,
  `Ability_SpeedBoost`, `Ability_Shield`, `Ability_Pulse`.

## Prefabs (`Assets/Prefabs/`)

`Ship` (player), `Enemy` (AD unit), `Turret`, `Projectile`, `ArtilleryProjectile`,
`Outpost`. Ship/Enemy/Turret/Projectile/ArtilleryProjectile are registered network
prefabs. **Every combatant carries a `Combatant` + `Health`**: the Ship (kind `Ship`,
+ `AbilityController` + `ChannelPushback`), the Enemy (kind `Unit`, + `WeaponController`
+ `RouteFollower`), the Turret (kind `Structure`, + `WeaponController`), and the Outpost
(kind `Structure`). The two outposts are placed in the scene (`Outpost_Friendly` bottom,
`Outpost_Enemy` top), repositioned to the lane mouths and given the `MapLayout` so they
spawn onto lanes; a `WorldRoot` object carries `ChannelFieldAuthority` + `TurretPlacer`.
The HUD lives on a `UIDocument` GameObject (with `HudController` + a `PanelSettings`)
sourcing `Assets/UI/Hud.uxml`. The scene is `Assets/Scenes/SampleScene.unity`.

## Tests

EditMode tests cover the pure logic (`NearestTargetFinder`, `SpawnTimer`,
`ShipInput`, `HealthMath`, `ShieldMath`, `AbilityTimers`, `ArcMath`, `AimResolver`,
`MinimapProjection`, `ChannelFieldMath`, `RouteFollowMath`, `PushbackMath`,
`LaneAssignment`). Run with `/unity-test` (Editor closed) or the in-Editor test runner.

## Not done yet (needs a human / future work)

- Game-feel tuning of movement and the turret camera — `ShipAimCamera` (on the Main
  Camera) exposes `distance`, `pivotHeight`, the pitch range, mouse `sensitivity`,
  and `invertVertical`; the defaults are a first pass and will want tuning to taste.
- Ability balance, VFX/SFX, and real HUD icon art (placeholders for now).
- Promote ability hotkeys from raw `Keyboard` reads to dedicated input actions.
- Cross-team **player** assignment (the ability damage path is PvP-ready, but all
  players currently spawn Friendly, so ships don't yet damage each other).
- MPPM auto client/host role selection.
- Game-feel tuning of the new world: push-back force curve (`PushbackConfig`), creep
  speed / lane pacing (`UnitConfig`), turret range/damage balance, base ergonomics
  (spawn harbour, ship fan direction), and exact lane shapes/scale (`MapLayout`).
- Turret **team tinting** (turrets share one neutral material today; team shows on the
  minimap) and softer **vertex-blended shorelines** (the grass/sand seam is
  per-triangle currently).
- Upgrades and a win/loss condition.
