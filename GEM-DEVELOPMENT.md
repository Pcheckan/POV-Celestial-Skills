# Gem development checklist

Use this checklist for the next requested gem. Do not register an entry until it has a working cosmetic.

## Identify the visual

- **Identity:** Record the displayed gem name, internal ID, PoV version, and whether the gem is socketed, granted by equipment, or linked.
- **Activation:** Identify what starts and stops the effect. Distinguish a working gem from a damage pulse, a pooled rig, and a HUD status. Check which signals the public API actually provides.
- **Ownership:** Confirm how to match the local player’s effect without modifying a remote player’s effect, a shared prefab, or an unrelated spell. If the match is ambiguous, leave the original alone.
- **Components:** Record the runtime root or prefab, particle systems, renderers, materials, shaders, and lights. Note whether the root is pooled and whether any other skill shares it.

## Implement one module

| Callback | Responsibility |
| --- | --- |
| `Scan(Player)` | Discover or refresh the live effect on the Unity main thread. The host throttles this to about 10 Hz, so do not rely on it alone for an effect shorter than a scan interval. |
| `Animate(Player)` | Update visuals already discovered by the module. Avoid repeating discovery, per-frame allocations, or expensive probes where possible. |
| `Reset(string)` | Restore modified stock settings, hide owned visuals, and clear world references. Make repeated calls safe. |
| `Dispose()` | Release the module’s own Unity resources. Never destroy a PoV-owned object, shared material, or prefab. |
| `DrawSettings()` / `SaveSettings()` | Render and persist only this gem’s settings. Use a stable config section and preserve existing keys when refactoring. |

Implement [IGemCosmetic](src/IGemCosmetic.cs) and add one registration to [GemCatalog](src/GemCatalog.cs). The [Answering Heat module](src/AnsweringHeat/AnsweringHeatCosmetic.cs) demonstrates the call sequence. Reuse [VisualVisibility](src/Shared/VisualVisibility.cs) for reversible suppression and [VisualDiagnostics](src/Shared/VisualDiagnostics.cs) for hierarchy logs where appropriate.

Put each new gem's module and gem-specific helpers in its own folder under [src](src/). Keep the host, panel, and registration at the root, and put code used by multiple gems in [Shared](src/Shared/). The build includes all C# files under that tree.

### Shared helpers

| Helper | How to use it |
| --- | --- |
| [CelestialAtlas](src/Shared/CelestialAtlas.cs) | `Create()` generates a new texture with soft glow, four-point star, and dust tiles. A module can supply a pixel sampler for the optional `Tile.Custom` slot without changing the standard tiles. Use `Tile` and `TileWidth` for UVs, or `GlowTileCenter` to sample the glow's center. Tint with vertex colors. Create the texture once per module, reuse it across live effects, and destroy it during module disposal. The generator is shared, not the texture instance. |
| [VisualVisibility](src/Shared/VisualVisibility.cs) | Construct it once for a confirmed locally owned **visual instance**, never a shared prefab. It clears current particles, disables emission, and hides renderers and lights without disabling the object or its scripts. Keep the handle and call `Restore()` when releasing or returning the instance to its pool. Restoration re-enables what the helper changed; it cannot bring back particles already cleared. |
| [VisualDiagnostics](src/Shared/VisualDiagnostics.cs) | Call `Describe(root)` on a candidate visual to get its hierarchy, particles, renderers, materials, shaders, and lights. Log it behind the diagnostics setting on discovery or mismatch, not every frame. It observes the hierarchy but does not establish ownership or change state. |
| [TerrainAura](src/Shared/TerrainAura.cs) | Projects a generated texture onto nearby ground using a reusable mesh. Supply the texture factory, grid resolution, and texture rotation speed; call `Prepare()` before rendering and `Hide()` as soon as the source effect stops. The caller supplies the live radius and decides when it is safe to show. Answering Heat and Cyclone use different textures and activation rules. |

Keep gem-specific ownership checks, placement, animation, and settings in the gem's folder. Move a helper to [Shared](src/Shared/) when multiple modules can use it without depending on each other's internals.

## Generate a Celestial effect

1. **Start with the skill's silhouette and timing.** Sketch the effect at gameplay camera distance. Keep the original cast, travel, impact or sustained footprint readable. Use live PoV event data for placement, duration, and scaled AoE rather than estimating from the gem's base stats. For Comet, the visual hook passes the target, side, delay, and scaled radius; the star, trail width, and crater all scale from that radius without changing gameplay.
2. **Use a shared visual language, not the same effect on every skill.** Build dark indigo and deep violet into the nebula, smoke, or ground layer. Reserve ice-white and pale lilac for bright cores and short flashes, and warm gold for occasional twinkles. Keep the softer layers translucent enough to read terrain and characters through them. Let the skill determine the shape: swirling ribbons and a sustained field for Answering Heat, a sharp falling star and radial burst for Comet.
3. **Build the layers procedurally.** Use Unity meshes, vertex colors, and small alpha textures with the locally verified `Sprites/Default` shader. [CelestialTexture](src/AnsweringHeat/CelestialTexture.cs) layers noise and scattered stars for the ground nebula; [CelestialSwirls](src/AnsweringHeat/CelestialSwirls.cs) builds camera-facing ribbons. [CelestialAtlas](src/Shared/CelestialAtlas.cs) generates glow, four-point twinkles, and soft dust tiles for Comet and Skeletons. Reuse these patterns before adding imported assets or a new shader.
4. **Give emission and cleanup their own motion.** A moving head can shed motes at fixed times along its path; those motes then drift and fade in world space rather than staying glued to the projectile. An impact should expand outward from contact: a quick flash, a radial spray, then low billowing dust and a fade. Use independent, deterministic variation in speed, height, and lifetime to avoid unintended patterns such as spiral spokes. Anchor sustained effects and impact footprints to the surface; [TerrainAura](src/Shared/TerrainAura.cs) resamples as the player moves, while [CometCrater](src/Comet/CometCrater.cs) projects once at impact.
5. **Reuse resources and check the result in game.** Share a material and texture within the effect, pool instances, and cap concurrent effects and geometry. Keep mesh and particle buffers out of the frame-by-frame allocation path. Avoid lights, physics objects, and scene-wide searches unless the effect needs them. Check legibility by day and night, at normal camera distance, on uneven terrain where applicable, and at more than one AoE size. Keep Original available and fall back to it if the hook, ownership, or rendering resources cannot be verified.

### Body-hugging nebula: the skeletons recipe

The goal was to frame the gold bones with a close, foot-to-skull cloud of violet, blue, and gold. Three approaches missed it: broad textured cards looked flat and separated the colors; recolored poison sprites made the effect read as individual orbiting puffs; and a translucent 3D shell had the right footprint but looked like a smooth casing.

- **Keep the footprint, remove the surface.** Sample points at varied heights, angles, and depths inside a tapered volume fitted to the live body bounds. Give the shoulders more width than the head or feet, and fade both ends. The volume guides placement only; never render its boundary.
- **Layer haze, dust, and stars.** Overlap low-opacity soft glows for the haze, scatter smaller motes through the same volume, and reserve the four-point sprite for a few twinkles. Blend violet, blue, and gold across all layers rather than assigning each color its own patch. Let points drift independently instead of making the cloud rotate as a unit.
- **Keep the model readable and the effect cheap.** Preserve the original silhouette and equipment. Batch the sprites into one mesh per summon, reuse its buffers and the shared atlas generator, and cap active instances. Check the result while the model moves and from multiple angles: the haze should not resolve into flat cards, orbiting puffs, or a solid outline.

See [SkeletonSkin](src/Skeletons/SkeletonSkin.cs) for the approved implementation. Start there for another body-wrap effect, but tune the volume profile to that model rather than copying the skeleton's proportions.

### Lessons from Cyclone, Hydrosphere, and Eikthyr's Spark

- **Cyclone: gate on the active animation, not on the gem being equipped.** [CycloneCosmetic](src/Cyclone/CycloneCosmetic.cs) reads PoV's published spin flag and resolved reach, then checks the actual animation loop every rendered frame. Hide the projected surface on release or interruption; do not wait for the next discovery scan or let it fade through the recovery animation. [CycloneTexture](src/Cyclone/CycloneTexture.cs) puts the purple-gold rim in the outer 10% of the radius, with faint broken wisps inside it.
- **Hydrosphere: use real geometry for depth, but verify shaders on a live cast.** A flat black disk with bright ribbons read as 2D and washed out in daylight. [BlackHoleVisual](src/Hydrosphere/BlackHoleVisual.cs) uses a 3D horizon sphere and disk, a custom streak tile for copper-gold and violet texture, and inward-moving dust. Both the stock opaque shader lookup and the player-material fallback failed in the installed build. The working version uses `Sprites/Default` and checks rays against the unit sphere to hide its own far-side ribbons and dust; it does not refract the scene or write opaque depth. [HydrosphereCosmetic](src/Hydrosphere/HydrosphereCosmetic.cs) follows PoV's existing local sphere, leaving movement, expiry, and gameplay alone.
- **Eikthyr's Spark: reuse the same effect along each link.** [ConstellationStrike](src/EikthyrsSpark/ConstellationStrike.cs) uses one batched mesh for faint nebula, stars, and a traveling pulse. Aim the opening constellation from the sky to the first target; rotate later ones between the actual chain endpoints and stagger the visuals in hop order without delaying hits. [EikthyrsSparkCosmetic](src/EikthyrsSpark/EikthyrsSparkCosmetic.cs) scopes replacement to the local `storm-proc` cast, distinguishes `SparkFall` from `ArcHit`, and restores the read cursor after inspecting each visual packet. Leave stock visuals in place if the hook cannot identify the event or the pool is full.
- **Separate display names from config section names.** BepInEx rejected the apostrophe in `Eikthyr's Spark` at startup. Keep the proper display name, but use a stable config key such as `Eikthyrs Spark`. Check the plugin's own registration message as well as BepInEx startup; the chainloader can report completion even if the plugin's initialization threw.

Session checkpoint: Cyclone, Hydrosphere, and the opening Eikthyr strike were accepted in-game. On the **v0.9.19** PoV-Test build, the log also confirmed Hydrosphere attached using geometric masking and that Eikthyr's opening strike and four chain jumps used the replacement path. The chain log confirms routing, not the appearance of every hop.

## Build and verify

From the workspace in PowerShell:

The [default config example](config/povspellcosmetics.cfg.example) documents the generated BepInEx config. Don't bundle a live config over users' existing preferences.

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe" .\POV-Celestial-Skills.csproj /nologo /verbosity:minimal
```

1. Build cleanly. The project uses the local Valheim managed assemblies, BepInEx, and Jötunn. The baseline environment was Valheim 1.0.32, Unity 6000.0.85f2, BepInEx 5.4.23.6, and PoV 7.6.6.
2. For an authorized install, close Valheim first to release the DLL lock. Copy only the built plugin to the intended r2modman profile and verify the installed file matches the build. Start modded and check the profile’s BepInEx log for the expected plugin version. A successful load is not a visual test.
3. In-world, check Original, Celestial, Hidden (if supported), switching and settings persistence. Verify activation, deactivation, reuse of pooled visuals, death, and world exit. For terrain-following effects, check a jump, a depression, uneven terrain, and a built floor.
4. Confirm the original effect returns on release, unrelated effects stay untouched, and combat behavior is unchanged. Record what passed, what you only verified through logs, and what still requires a visual check.
