# PoVSpellCosmetics

A standalone BepInEx 5 plugin for Valheim that replaces the local player's Answering Heat and Comet visuals. It does not change the self-ignite from Eternal Pyre, enemy ignites, combat stats, or network state.

## Build

From the project directory in Windows PowerShell:

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe" .\PoVSpellCosmetics.csproj /nologo /verbosity:minimal
```

The project defaults to the standard Steam Valheim path and the r2modman Valheim profile named `PoV`. Override them with `/p:ValheimDir="..."` and `/p:BepInExDir="..."`. If Jötunn is in a different plugin subfolder, also pass `/p:JotunnDll="...\Jotunn.dll"`. The panel uses Jötunn (already a dependency of PoV) to block gameplay input while open. The build does not copy dependency DLLs.

## Install and verify

1. Copy only [PoVSpellCosmetics.dll](./bin/Release/PoVSpellCosmetics.dll) into the PoV profile's `BepInEx/plugins` folder and launch that profile with **Start modded**. An already-running session will need a restart to load the DLL.
2. Trigger **Answering Heat** with incoming fire damage, or use your existing **Eternal Pyre** setup to keep the ring fed. The F9 panel shows whether the local ring was detected. Look for `Answering Heat visual active` and the hierarchy dump in the profile's `BepInEx/LogOutput.log`.
3. With **Celestial** selected, stop feeding the aura. The field should persist while Answering Heat is active, but damage still requires incoming fire or ignite. Unsocket or deactivate the gem, die, or leave the world to check that the field disappears. Original still follows the original pulses.
4. Press **F9** in-game to open or close **Spell Cosmetics**. Switch Answering Heat between **Original**, **Celestial**, and **Hidden**. Use **Ground opacity** in Celestial mode to adjust the nebula live; 0% hides the ground without affecting the character swirls. Hidden clears the ring and local Burning-status particles and disables their emission. It also hides the ring light. Burning and damage still work normally. Since the character's Burning visual is shared, this includes flames from other sources of Burning on the local player. The selection and opacity are saved to `BepInEx/config/povspellcosmetics.cfg`, where you can also change `[Interface] Hotkey`. Restart to apply manual file edits.

## Implementation notes

- Built against the local Valheim **1.0.32** / Unity **6000.0.85f2**, BepInEx **5.4.23.6**, and PoV **7.6.6** install. The game log confirms detection of the live original ring. The new Celestial rendering and its behavior on uneven terrain still need an in-game pass.
- [PoV's public API](https://valheiman.com/api) does not expose whether an existing built-in aura is active. Celestial reads the working Answering Heat node and its radius using the same read-only methods as PoV's pulse handler. This compatibility adapter is verified against PoV 7.6.6 and falls back to pulse-only Celestial if those methods are unavailable. It does not patch PoV or edit combat state.
- In the inspected version, PoV drives a persistent `PT_RetortGround` root just above the owning player, with outer and inner flame particle copies, embers, and a `Lamp` point light. PoV sources the particles and shared materials from existing game effects (campfire, brazier, or Burning status fallback), fades the effect, clears its particles, and pools the root. The diagnostic dump records which renderers, shaders, and materials the running game actually selected.
- The plugin finds the scene through PoV's visual driver and matches an active root to the local player's position after PoV's visual update. It skips ambiguous matches. PoV uses the same visual rig for its boss-sigil retort, so the selected mode also applies to that ring when it appears on the local player. A PoV update that changes the driver or root name or placement can prevent detection.
- Celestial uses a terrain-sampled nebula mesh with height-aware probes for hollows and slopes. When the local character is burning and Answering Heat is active, purple and gold ribbons replace the Burning flames, independently of ground opacity. The field does not need a PoV pulse when the active-gem lookup is available. Unity resources are reused between activations and destroyed on plugin disable.
- Answering Heat and **Comet** are registered. Comet's F9 options are **Original** and **Celestial**. Celestial replaces your next Comet cast's falling and impact visuals with a violet trail, a bright star, and a short burst of stardust. It hooks PoV 7.6.6's local visual coroutine, not its combat coroutine; an unknown hook or caster leaves the stock visual in place.
- To add a gem, use [AnsweringHeatCosmetic](./src/AnsweringHeatCosmetic.cs) as a working example, implement [IGemCosmetic](./src/IGemCosmetic.cs), and add one entry to [GemCatalog](./src/GemCatalog.cs). The plugin schedules scans and rendering and resets modules on player change, death, and world exit. The F9 panel lists registered gems and delegates settings to the selected module.
- Keep gem-specific PoV lookups, settings, and visual ownership inside the module. `Scan` detects effects about ten times per second; `Animate` updates live visuals each frame. `Reset` should restore any original Unity components the module modified, and `Dispose` should free only resources it owns. Finding a new gem's activation and visuals is still separate work; no placeholder gems are registered.
