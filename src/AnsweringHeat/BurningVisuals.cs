using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using UnityEngine;

namespace PoVCelestialSkills
{
    internal sealed class BurningVisuals
    {
        private static readonly FieldInfo Instances = typeof(StatusEffect).GetField("m_startEffectInstances",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private readonly ManualLogSource log;
        private readonly Dictionary<GameObject, VisualVisibility> suppressed = new Dictionary<GameObject, VisualVisibility>();
        private readonly List<GameObject> expired = new List<GameObject>();
        private bool warned;

        internal BurningVisuals(ManualLogSource log)
        {
            this.log = log;
        }

        internal bool Observe(Player player, bool hide)
        {
            if (!hide)
            {
                Restore();
                return false;
            }

            if (Instances == null || Instances.FieldType != typeof(GameObject[]))
            {
                if (!warned)
                    log.LogWarning("Could not locate live Burning visuals; leaving character flames unchanged.");
                warned = true;
                return false;
            }

            // PoV also uses the Burning status when it swaps the flame prefab to spirit fire.
            // Read only that status's spawned effects; don't hide other equipment, spells, or statuses.
            var statuses = player.GetSEMan();
            var burning = statuses == null ? null : statuses.GetStatusEffect(SEMan.s_statusEffectBurning);
            var instances = burning ? Instances.GetValue(burning) as GameObject[] : null;
            foreach (var pair in suppressed)
            {
                if (!pair.Key || instances == null || System.Array.IndexOf(instances, pair.Key) < 0)
                {
                    pair.Value.Restore();
                    expired.Add(pair.Key);
                }
            }

            foreach (var instance in expired)
                suppressed.Remove(instance);
            expired.Clear();

            if (instances == null)
                return false;

            bool hasFlames = false;
            foreach (var instance in instances)
            {
                if (!instance)
                    continue;

                hasFlames |= instance.activeInHierarchy;
                if (!suppressed.ContainsKey(instance))
                    suppressed.Add(instance, new VisualVisibility(instance));
            }
            return hasFlames;
        }

        internal void Restore()
        {
            foreach (var visuals in suppressed.Values)
                visuals.Restore();
            suppressed.Clear();
        }
    }
}
