using System;
using System.Reflection;
using BepInEx.Logging;

namespace PoVCelestialSkills
{
    // The socket list is not the working aura graph. Use the same read-only lookup as
    // PoV's Answering Heat handler so granted/linked gems and deactivation agree with PoV.
    internal sealed class AnsweringHeatState
    {
        private readonly ManualLogSource log;
        private readonly MethodInfo find;
        private readonly MethodInfo radius;
        private readonly object[] gemId = { "effect-retort" };
        private readonly object[] radiusArgs = new object[1];
        private bool failed;

        internal AnsweringHeatState(Assembly assembly, ManualLogSource log)
        {
            this.log = log;
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            var auras = assembly.GetType("PassiveTree.Gems.GemAuras");
            if (auras != null)
            {
                find = auras.GetMethod("Find", flags, null, new[] { typeof(string) }, null);
                if (find != null && find.ReturnType.FullName == "PassiveTree.Gems.Node")
                    radius = auras.GetMethod("Radius", flags, null, new[] { find.ReturnType }, null);
            }

            failed = radius == null || radius.ReturnType != typeof(float);
            if (failed)
                log.LogWarning("PoV's active Answering Heat lookup is unavailable; using the original pulse lifecycle.");
        }

        internal bool Available { get { return !failed; } }

        internal float ActiveRadius()
        {
            if (failed)
                return 0f;

            try
            {
                var node = find.Invoke(null, gemId);
                if (node == null)
                    return 0f;

                radiusArgs[0] = node;
                float value = (float)radius.Invoke(null, radiusArgs);
                return value > 0f && !float.IsInfinity(value) ? value : 0f;
            }
            catch (Exception error)
            {
                failed = true;
                log.LogWarning("Could not read Answering Heat state; using the original pulse lifecycle. " + error);
                return 0f;
            }
            finally
            {
                radiusArgs[0] = null;
            }
        }
    }
}
