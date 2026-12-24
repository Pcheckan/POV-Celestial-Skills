# POV-Celestial-Skills agent guide

## Current baseline

This is a client-side BepInEx 5 plugin for Valheim and Path of Valheiman (PoV). **Answering Heat, Comet, and Summoned Skeletons are registered.** Do not add other gems, placeholders, or assets unless requested. Cosmetic changes must not modify damage, status effects, radius, duration, costs, network state, or the original PoV DLL.

- **Original** leaves PoV’s ring and character flames alone.
- **Celestial** shows the terrain-following nebula and replaces local Burning flames with purple and gold swirls while Answering Heat is active. The F9 ground opacity slider does not affect the swirls.
- Answering Heat only has **Original** and **Celestial**. Older Hidden presets migrate to Original, and the obsolete `Visible` key is removed. Keep reversible suppression for replacing stock visuals in Celestial mode.

Deploy test builds to r2modman **PoV-Test**, not the main profile. Verify built and installed versions before diagnosing a live session.

## What worked and what did not

| Area | Lesson |
| --- | --- |
| Ring discovery | PoV 7.6.6 creates pooled `PT_RetortGround` rigs in the scene of its `PT_RetortFx` driver. Searching the BepInEx manager’s scene and relying on LateUpdate order did not reliably find the rig. Scan PoV’s scene after LateUpdate and require an unambiguous local-player match. The boss-sigil retort shares this rig. |
| Active state | `Gems.Socketed` did not report Answering Heat in a working setup. A live rig alone also disappears between damage pulses. [AnsweringHeatState](src/AnsweringHeat/AnsweringHeatState.cs) reads PoV’s working aura graph and computed radius through a narrow, read-only adapter; if it breaks, Celestial falls back to the original pulse lifecycle. |
| Rendering | PoV’s additive flame shader cannot produce a dark nebula. The procedural mesh uses `Sprites/Default` for alpha blending, a shader verified present in the local build. Stock Unity shaders were not reliable for the planet experiment. Planets, realm islands, and Tinted mode were intentionally removed. |
| Terrain | Screen captures showed the nebula breaking up at jump height and clipping across the high side of a hollow. The mesh now stays at its sampled world height during jumps; heightmap-guided probes sample high or low ground outside the usual ray range. Recheck the same slope in-world when changing projection. |
| Suppression and cleanup | Renderer visibility alone left particle simulation running. Clear live particles and disable emission on matched instances, not templates; restore saved settings on mode changes, pooling, death, and world exit. Do not disable gameplay objects or stop the Burning status. |
| Comet | PoV 7.6.6 uses a visual-only factory, `DropLooks.CometFall`, separate from `DropSpells.CometFall` (damage and follow-up effects). [CometCosmetic](src/Comet/CometCosmetic.cs) hooks only the visual factory for the local caster; it uses the original visual target and delay and leaves remote or unidentified casts alone. |
| Summoned skeletons | PoV 7.6.6 records the summoning player's ID in `pt_minion_keeper`; local network ownership alone is not proof. Its archer and mage conversions swap equipment rather than body prefabs. [SkeletonCosmetic](src/Skeletons/SkeletonCosmetic.cs) matches the skeleton family and changes only known body material slots. Test the **Barrow Volley** and **Seidr of the Silent** jewel conversions and the base melee form, including switching back to Original with an active summon. |

## Adding future gems

1. Start with one requested gem and identify its real activation, local owner, visual instances, and cleanup behavior. Read the [public PoV API](https://valheiman.com/api) first; inspect and log the running effect before changing it.
2. Follow [AnsweringHeatCosmetic](src/AnsweringHeat/AnsweringHeatCosmetic.cs) as the reference implementation. Implement [IGemCosmetic](src/IGemCosmetic.cs) in a gem-specific module. Keep PoV detection, settings, visual resources, and state restoration within that module.
3. Register the module in [GemCatalog](src/GemCatalog.cs). The plugin handles scheduling and world lifecycle; F9 shows registered modules automatically. Do not add per-gem branches to the plugin or shared menu.
4. Prefer supported APIs. If a gem needs a private read-only lookup, isolate it, verify it against the installed PoV build, and define a safe fallback. Do not assume a socket list proves that a gem is active or that a visual is locally owned.
5. Use the [gem development checklist](GEM-DEVELOPMENT.md) to record discovery evidence, build, and run the smoke test.

## Before/after GIFs

Capture a matched GIF pair for every skill gem we work on. Record the **before** clip with unmodified PoV visuals (use Original mode if the gem already has a module), then record the **after** clip once the new build is loaded in the `PoV-Test` profile with the intended cosmetic selected.

1. Match the test setup: same character, weapon, gem rank and supports, location, camera angle and zoom, target or trigger, and graphics settings. Close menus and check that the gem is ready before recording.
2. Capture only the Valheim window, without audio. Start about one second before the action. For a manual cast like Comet, left-click once; for a triggered gem or aura, reproduce the same trigger in each clip. Include the wind-up, the main effect or impact, and the fade-out. For a persistent effect, show it active for a few seconds and include deactivation and cleanup.
3. Use the same resolution and frame rate for both GIFs. The Comet baseline used a 960-pixel-wide capture at about 12.5 fps, with roughly eight seconds total. Use a longer clip if needed to show the entire effect.
4. Open both GIFs and verify that the action and the full effect are visible at comparable framing and speed. Save them as `<Gem>-before.gif` and `<Gem>-after.gif` in a local output folder, link both in the handoff, and keep the captures out of Git unless requested.

Reference: [Comet before GIF](bin/CometCapture/Comet-before.gif) (local output, not tracked).
