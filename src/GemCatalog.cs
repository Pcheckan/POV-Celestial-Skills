using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace PoVCelestialSkills
{
    internal static class GemCatalog
    {
        internal static List<IGemCosmetic> Create(ConfigFile config, ConfigEntry<bool> diagnostics,
            ManualLogSource log, Transform owner, Assembly povAssembly)
        {
            return new List<IGemCosmetic>
            {
                new AnsweringHeatCosmetic(config, diagnostics, log, owner, povAssembly),
                new CometCosmetic(config, diagnostics, log, owner, povAssembly),
                new SkeletonCosmetic(config, diagnostics, log, owner),
                new CycloneCosmetic(config, diagnostics, log, owner),
                new HydrosphereCosmetic(config, diagnostics, log, owner, povAssembly),
                new EikthyrsSparkCosmetic(config, diagnostics, log, owner, povAssembly)
            };
        }
    }
}
