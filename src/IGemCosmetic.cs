using System;

namespace PoVCelestialSkills
{
    internal interface IGemCosmetic : IDisposable
    {
        string Name { get; }
        // Scan is throttled; Animate runs each rendered frame with a living local player.
        void Scan(Player player);
        void Animate(Player player);
        // Restore original visuals and clear world references. Safe to call more than once.
        void Reset(string reason);
        void DrawSettings();
        void SaveSettings();
    }
}
