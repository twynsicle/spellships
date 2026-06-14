# Third-party art (Quaternius)

Vendor art source for the prototype. Each Quaternius pack lives in its own
subfolder, **unmodified** as extracted from the download, so it can be
re-downloaded or updated cleanly. Game prefabs under `Assets/Prefabs/` reference
these meshes by GUID — don't move/rename files inside a pack without re-importing.

Download the **FBX** build of each pack (FBX imports into Unity 6 with no extra
packages; glTF needs glTFast, Blend needs Blender installed, OBJ drops animation).
Keep each pack's `Textures/` folder next to its FBX so Unity binds materials on import.

## Packs

| Folder | Pack | Source |
| --- | --- | --- |
| `PirateKit/` | Pirate Kit (71 models) | https://quaternius.com/packs/piratekit.html |
| `Ships/` | Ships (6 ships) | https://quaternius.com/packs/ships.html |
| `FantasyRTS/` | Ultimate Fantasy RTS (128 models) | https://quaternius.com/packs/ultimatefantasyrts.html |
| `SteampunkTurrets/` | Steampunk Turret Pack (37, untextured) — optional | https://quaternius.com/packs/turretpack.html |

More individual Quaternius models: https://poly.pizza/u/Quaternius (download as GLB).

## License

All Quaternius packs are **CC0 1.0** (public domain) — free for personal and
commercial use, no attribution required. Recorded here for provenance only.
