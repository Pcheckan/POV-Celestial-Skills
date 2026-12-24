# PoVSpellCosmetics agent guide

## Current baseline

This is a client-side BepInEx 5 plugin for Valheim and Path of Valheiman (PoV). **Answering Heat is the only registered gem.** Do not add other gems, placeholders, or assets unless requested. Cosmetic changes must not modify damage, status effects, radius, duration, costs, network state, or the original PoV DLL.

- **Original** leaves PoV’s ring and character flames alone.
- **Celestial** shows the terrain-following nebula and replaces local Burning flames with purple and gold swirls while Answering Heat is active. The F9 ground opacity slider does not affect the swirls.
- **Hidden** clears existing particles, disables emission, suppresses renderers and lights, and restores their settings when released. Valheim’s local Burning visual is shared, so Hidden also hides flames from other sources of Burning on the local character. The status and damage remain active.

At handoff, the workspace build is **v0.8.0** and the installed r2modman PoV profile is **v0.7.5**. The harness compiled with zero warnings and errors, but has not been installed or run in-game. Verify versions again before diagnosing a live session. The README’s older references to a cyan tint describe the initial proof of concept, not a current menu option.

## What worked and what did not

| Area | Lesson |
| --- | --- |
| Ring discovery | PoV 7.6.6 creates pooled `PT_RetortGround` rigs in the scene of its `PT_RetortFx` driver. Searching the BepInEx manager’s scene and relying on LateUpdate order did not reliably find the rig. Scan PoV’s scene after LateUpdate and require an unambiguous local-player match. The boss-sigil retort shares this rig. |
| Active state | `Gems.Socketed` did not report Answering Heat in a working setup. A live rig alone also disappears between damage pulses. [AnsweringHeatState](src/AnsweringHeatState.cs) reads PoV’s working aura graph and computed radius through a narrow, read-only adapter; if it breaks, Celestial falls back to the original pulse lifecycle. |
| Rendering | PoV’s additive flame shader cannot produce a dark nebula. The procedural mesh uses `Sprites/Default` for alpha blending, a shader verified present in the local build. Stock Unity shaders were not reliable for the planet experiment. Planets, realm islands, and Tinted mode were intentionally removed. |
| Terrain | Screen captures showed the nebula breaking up at jump height and clipping across the high side of a hollow. The mesh now stays at its sampled world height during jumps; heightmap-guided probes sample high or low ground outside the usual ray range. Recheck the same slope in-world when changing projection. |
| Suppression and cleanup | Renderer visibility alone left particle simulation running. Clear live particles and disable emission on matched instances, not templates; restore saved settings on mode changes, pooling, death, and world exit. Do not disable gameplay objects or stop the Burning status. |

## Adding future gems

1. Start with one requested gem and identify its real activation, local owner, visual instances, and cleanup behavior. Read the [public PoV API](https://valheiman.com/api) first; inspect and log the running effect before changing it.
2. Follow [AnsweringHeatCosmetic](src/AnsweringHeatCosmetic.cs) as the reference implementation. Implement [IGemCosmetic](src/IGemCosmetic.cs) in a gem-specific module. Keep PoV detection, settings, visual resources, and state restoration within that module.
3. Register the module in [GemCatalog](src/GemCatalog.cs). The plugin handles scheduling and world lifecycle; F9 shows registered modules automatically. Do not add per-gem branches to the plugin or shared menu.
4. Prefer supported APIs. If a gem needs a private read-only lookup, isolate it, verify it against the installed PoV build, and define a safe fallback. Do not assume a socket list proves that a gem is active or that a visual is locally owned.
5. Use the [gem development checklist](GEM-DEVELOPMENT.md) to record discovery evidence, build, and run the smoke test.
