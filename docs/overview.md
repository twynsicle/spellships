# Gameplay Overview

Spellships is a MOBA-like game where players are **ocean-going ships**. Weapons
auto-target the nearest enemy (Vampire-Survivors style), so the player only
manages **positioning** and (later) upgrades.

This doc is the entry point for the gameplay foundation. Keep it terse and in
sync with the code (see the sync rule in `CLAUDE.md`).

## Current foundation (vertical slice)

- A player **ship** with **tank/boat steering** (WASD: **hold** W/S to
  throttle, A/D to turn), Rigidbody physics, viewed by a traditional 3rd-person
  **Cinemachine** chase camera (sits behind/above the ship's heading and looks
  forward — `CinemachineFollow` LockToTargetWithWorldUp + `CinemachineHardLookAt`).
- A flat **map** oriented bottom-to-top: the **friendly outpost** sits at the
  bottom (-Z), the **enemy outpost** at the top (+Z). Both spawn AD units on a
  timer — friendly ADs are **green**, enemy ADs **red** (`Team` enum, replicated
  per unit). **One outpost per team** is an assumed invariant: `OutpostSpawner`
  enforces its `maxAliveEnemies` cap by counting live units *per team* from
  `TargetRegistry`, so two outposts on the same team would share one cap.
- Players spawn next to the friendly outpost (`PlayerSpawnPoint` marker +
  `ShipSpawnPlacer`), fanned out by a compact server-assigned spawn slot so
  placement stays dense across reconnects (raw NGO client ids don't).
- A ship **weapon** that auto-targets the nearest **opposing-team** unit in
  range and fires projectiles on a cooldown; projectiles pass through allies.
- AD units spawn in a ring that clears the base and is biased toward the map
  centre (never inside the outpost or on the player spawn), and their colliders
  are **triggers** so ships plow through units instead of wedging on them.
- A bottom-left **speed HUD** (uGUI) showing current/max speed and the
  throttle controls.

## Networking model

Built on **Netcode for GameObjects** from day one, but with no lobby:

- **Auto-host on Play** — `GameBootstrap` calls `StartHost()` when the scene
  loads, so a single player "just works" (host = server + local client).
- **Ship movement is owner-authoritative**: the owning client drives its
  Rigidbody locally and replicates via an owner-authoritative
  `ClientNetworkTransform` (zero input lag, no reconciliation).
- **Everything else is server-authoritative**: enemy spawning, weapon
  targeting/firing, projectile damage, and death all run only on the server.
- Migration seam: to make movement server-authoritative later, send input via a
  ServerRpc, simulate on the server, and swap the ship's `ClientNetworkTransform`
  back to a stock server-authoritative `NetworkTransform`. (`ShipMovementController`
  carries a `TODO(server-auth)` marker.)
- `GameBootstrap` has a `TODO(mppm)` seam for Multiplayer Play Mode tag-based
  client/host role selection.

## How to run

- **Solo**: press **Play** — you host automatically and your ship spawns. Drive
  toward an outpost to bring enemies into weapon range.
- **Multiplayer**: use the **Multiplayer Play Mode** package to add virtual
  players (the MPPM auto-join branch is still a TODO in `GameBootstrap`).
- `Attack` is bound in the input asset but intentionally **unused** — firing is
  automatic.

## Scripts (`Assets/Scripts/`)

| Script | Role |
| --- | --- |
| `Networking/GameBootstrap` | Auto-starts Host on Play (no lobby). |
| `Networking/ClientNetworkTransform` | Owner-authoritative `NetworkTransform` for the ship. |
| `Ship/ShipInput` | Pure Move-vector → throttle/turn mapping + input reader. |
| `Ship/ShipMovementController` | Owner-side Rigidbody tank steering; exposes speed for the HUD. |
| `Ship/PlayerSpawnPoint` | Scene marker for where player ships start. |
| `Ship/ShipSpawnPlacer` | Moves the owner's ship to the spawn point on spawn, fanned out by its server-assigned slot. |
| `Ship/SpawnSlotAllocator` | Server-side pool of compact, reusable spawn slots (NGO client ids aren't dense). |
| `CameraRig/LocalCameraRig` | Points the scene's Cinemachine camera at the local ship. |
| `Combat/Team` | Friendly/Enemy enum used by targeting and unit colors. |
| `Combat/Health` | Networked health; server-only damage + despawn. |
| `Combat/HealthMath` | Pure clamp/death helper (unit tested). |
| `Combat/NearestTargetFinder` | Pure nearest-in-range search with optional filter (unit tested). |
| `Combat/TargetRegistry` | Server-side list of live AD units for weapons to scan. |
| `Combat/WeaponController` | Server-only auto-target (opposing team) + fire on cooldown. |
| `Combat/Projectile` | Server-spawned projectile; damages first opposing unit hit. |
| `Enemies/Enemy` | AD unit: registers with `TargetRegistry`, replicated `Team`, green/red tint. |
| `Enemies/SpawnTimer` | Pure interval timer (unit tested). |
| `Enemies/OutpostSpawner` | Server-only timed AD spawning for its team, capped at a max. |
| `UI/SpeedHud` | Bottom-left speed readout for the local ship. |
| `Input/InputSystem_Actions` | Generated input wrapper (lives here so it shares the `Spellships` assembly). |
| `Core/RequireReference` | Helper: fail loud + disable a component when a required serialized reference is unassigned. |

## Config assets (`Assets/Configs/`)

All tuning lives in ScriptableObjects, editable in the Inspector:

- `ShipConfig` — forces, turn torque, max speed, damping, health.
- `WeaponConfig` — range, cooldown, damage, projectile prefab/speed/lifetime.
- `OutpostConfig` — enemy prefab, spawn interval, max alive, min/max spawn radius.

## Prefabs (`Assets/Prefabs/`)

`Ship` (player), `Enemy` (AD unit), `Projectile`, `Outpost`. Ship/Enemy/Projectile
are registered network prefabs; the two outposts are placed in the scene
(`Outpost_Friendly` bottom, `Outpost_Enemy` top) with their `OutpostSpawner.team`
set per instance. The scene is `Assets/Scenes/SampleScene.unity`.

## Tests

EditMode tests cover the pure logic (`NearestTargetFinder`, `SpawnTimer`,
`ShipInput`, `HealthMath`). Run with `/unity-test` (Editor closed) or the
in-Editor test runner.

## Not done yet (needs a human / future work)

- Game-feel tuning of movement and camera (numbers in the config assets).
- MPPM auto client/host role selection.
- Ship/enemy behaviour beyond the basics (enemy movement, upgrades, UI, win/loss).
