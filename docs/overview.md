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
- A flat **map** oriented bottom-to-top: the **friendly outpost** sits at the
  bottom (-Z), the **enemy outpost** at the top (+Z). Both spawn AD units on a
  timer — friendly ADs are **green**, enemy ADs **red** (`Team` enum, replicated
  per unit). **One outpost per team** is an assumed invariant: `OutpostSpawner`
  enforces its `maxAliveEnemies` cap by counting live units *per team* from
  `TargetRegistry`, so two outposts on the same team would share one cap.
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
- AD units spawn in a ring that clears the base and is biased toward the map
  centre (never inside the outpost or on the player spawn), and their colliders
  are **triggers** so ships plow through units instead of wedging on them.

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
| `Enemies/SpawnTimer` | Pure interval timer (unit tested). |
| `Enemies/OutpostSpawner` | Server-only timed AD spawning for its team, capped per team (counts `Unit` combatants). |
| `UI/HudController` | Drives the UI Toolkit HUD: minimap blips, ability cooldown sweeps, speed bar, crosshair. |
| `UI/RadialCooldown` | Custom `VisualElement` drawing a radial cooldown/effect sweep via `Painter2D`. |
| `UI/MinimapProjection` | Pure world-XZ → normalized minimap projection (unit tested). |
| `Input/InputSystem_Actions` | Generated input wrapper (lives here so it shares the `Spellships` assembly). |
| `Core/RequireReference` | Helper: fail loud + disable a component when a required serialized reference is unassigned. |

## Config assets (`Assets/Configs/`)

All tuning lives in ScriptableObjects, editable in the Inspector:

- `ShipConfig` — forces, turn torque, max speed, damping, health, and the ship's
  `abilities[]` loadout (slots 1-4).
- `WeaponConfig` — range, cooldown, damage, projectile prefab/speed/lifetime.
- `OutpostConfig` — enemy prefab, spawn interval, max alive, min/max spawn radius.
- `AbilityConfig` — one per special ability: type, cooldown, active duration, and the
  per-type tuning (artillery shots/arc/AoE, speed/damage multipliers, pulse count,
  projectile prefab/speed/lifetime). Four assets: `Ability_Artillery`,
  `Ability_SpeedBoost`, `Ability_Shield`, `Ability_Pulse`.

## Prefabs (`Assets/Prefabs/`)

`Ship` (player), `Enemy` (AD unit), `Projectile`, `ArtilleryProjectile`, `Outpost`.
Ship/Enemy/Projectile/ArtilleryProjectile are registered network prefabs. **Every
combatant carries a `Combatant` + `Health`**: the Ship (kind `Ship`, also has
`AbilityController`), the Enemy (kind `Unit`), and the Outpost (kind `Structure`).
The two outposts are placed in the scene (`Outpost_Friendly` bottom, `Outpost_Enemy`
top) with their `Combatant.initialTeam`/`OutpostSpawner.team` set per instance. The
HUD lives on a `UIDocument` GameObject (with `HudController` + a `PanelSettings`)
sourcing `Assets/UI/Hud.uxml`. The scene is `Assets/Scenes/SampleScene.unity`.

## Tests

EditMode tests cover the pure logic (`NearestTargetFinder`, `SpawnTimer`,
`ShipInput`, `HealthMath`, `ShieldMath`, `AbilityTimers`, `ArcMath`, `AimResolver`,
`MinimapProjection`). Run with `/unity-test` (Editor closed) or the in-Editor test
runner.

## Not done yet (needs a human / future work)

- Game-feel tuning of movement and the turret camera — `ShipAimCamera` (on the Main
  Camera) exposes `distance`, `pivotHeight`, the pitch range, mouse `sensitivity`,
  and `invertVertical`; the defaults are a first pass and will want tuning to taste.
- Ability balance, VFX/SFX, and real HUD icon art (placeholders for now).
- Promote ability hotkeys from raw `Keyboard` reads to dedicated input actions.
- Cross-team **player** assignment (the ability damage path is PvP-ready, but all
  players currently spawn Friendly, so ships don't yet damage each other).
- MPPM auto client/host role selection.
- Ship/enemy behaviour beyond the basics (enemy movement, upgrades, win/loss).
