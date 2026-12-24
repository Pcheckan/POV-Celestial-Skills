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

Implement [IGemCosmetic](src/IGemCosmetic.cs) and add one registration to [GemCatalog](src/GemCatalog.cs). The [Answering Heat module](src/AnsweringHeatCosmetic.cs) demonstrates the call sequence. Reuse [VisualVisibility](src/VisualVisibility.cs) for reversible suppression and [VisualDiagnostics](src/VisualDiagnostics.cs) for hierarchy logs where appropriate.

## Build and verify

From the workspace in PowerShell:

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe" .\PoVSpellCosmetics.csproj /nologo /verbosity:minimal
```

1. Build cleanly. The project uses the local Valheim managed assemblies, BepInEx, and Jötunn. The baseline environment was Valheim 1.0.32, Unity 6000.0.85f2, BepInEx 5.4.23.6, and PoV 7.6.6.
2. For an authorized install, close Valheim first to release the DLL lock. Copy only the built plugin to the intended r2modman profile and verify the installed file matches the build. Start modded and check the profile’s BepInEx log for the expected plugin version. A successful load is not a visual test.
3. In-world, check stock mode, replacement mode, hidden mode, switching and settings persistence. Verify activation, deactivation, reuse of pooled visuals, death, and world exit. For terrain-following effects, check a jump, a depression, uneven terrain, and a built floor.
4. Confirm the original effect returns on release, unrelated effects stay untouched, and combat behavior is unchanged. Record what passed, what you only verified through logs, and what still requires a visual check.
