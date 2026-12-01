# Netcode (Netcode for GameObjects) — rules and traps

Read this before writing any networked code, and before writing single-player code the netcode
will later have to wrap. The authority model and the session flow are in
[overview.md](../overview.md#networking-model). **Confirm NGO specifics against the docs via
`context7`** or the package source rather than guessing: its API moves faster than training data.
**When a trap recurs, add it here** (terse: the trap + how to avoid it).

## Rules

- **Server-authoritative by default.** Match state, health, spawning, scoring and AI live on the
  host; clients send requests, never facts. Never trust a client-reported hit, value or ownership
  claim: validate on the server.
- **Spawn networked objects through the server** (`NetworkObject.Spawn()` on the host). A prefab
  `Instantiate`d on a client exists for nobody else.
- **Validate serialized refs in `OnNetworkSpawn`, not just `Awake`**: network spawn ordering
  differs from plain scene load. Check once, `Debug.LogError`, and disable the component
  (`RequireReference.Missing(this, config)`).
- **Decide authority explicitly for anything physical** (full server simulation, or
  owner-authoritative with reconciliation) and prove it in isolation first. Don't let each
  system invent its own ad-hoc sync.

## Traps

- **NGO client IDs are monotonic and never reused** across disconnect/reconnect. Don't treat
  `clientId` as a dense 0..N index (for spawn-slot math, say). Derive a compact per-player slot
  from a server-built plan: see `SeatPlanner` (a seat's index within its team is its dense spawn
  slot) and `ShipSpawnService`.
- **On the host, `IsOwner` is true for server-spawned non-player objects too.** The host is the
  server, so anything spawned with `Spawn()` (inert AI ships included) reports `IsOwner == true`
  there. `IsOwner` alone cannot single out the local player's own ship. Gate "is this mine to
  drive, show or follow" on `IsOwner && !IsAi` (through the ship's `ShipAgent`), as
  `ShipMovementController` and `HudController.FindLocalShip` do; otherwise the camera or HUD
  locks onto an AI ship.
- **Several in-scene `NetworkObject` instances of one prefab get a duplicate
  `GlobalObjectIdHash`**, which makes `StartHost()` throw during scene-object registration: the
  host never starts and the player never spawns. Reopen the scene so `OnValidate` recomputes
  unique hashes from stable scene IDs, then save.
- **Pressing Play on `Bootstrap` and landing on "No cameras rendering" means the host failed to
  start**, usually because it could not bind UDP 7777. Bootstrap has no camera, so a failed host
  strands you there. A Play session that crashed leaks the socket until its `Unity.exe` exits,
  and Multiplayer Play Mode virtual players linger as separate `Unity.exe` processes.
  `GameBootstrap.StartAsHost` logs the bind failure and falls back to joining as a client. Find
  the holder with `Get-NetUDPEndpoint -LocalPort 7777` and
  `Get-CimInstance Win32_Process -Filter "Name='Unity.exe'"`, then **ask the user** before
  ending any process: one of them may be an Editor with unsaved work. It is environmental, not a
  gameplay bug.
- **The host's own client also runs every client RPC and client-side `OnValueChanged`.**
  Anything a joining machine alone should act on checks `IsServer` first.
- **A late joiner receives the value last replicated, not a replay of events.** State a joiner
  needs must live in a `NetworkVariable` or be sent to it on connect; an RPC fired before it
  joined never arrives.
- **An RPC and a `NetworkVariable` set on the same frame can arrive in either order.** Code that
  reads one inside the handler of the other must tolerate the old value.
- **A recompile during Play tears the session down** and looks like a wave of gameplay
  exceptions ([unity-runtime.md](unity-runtime.md)).
