using System.Collections.Generic;
using UnityEngine;

namespace PoVCelestialSkills
{
    // Suppress visuals without disabling effect objects or gameplay scripts.
    internal sealed class VisualVisibility
    {
        private readonly List<Renderer> renderers = new List<Renderer>();
        private readonly List<Light> lights = new List<Light>();
        private readonly List<ParticleSystem> emitters = new List<ParticleSystem>();

        internal VisualVisibility(GameObject root)
        {
            foreach (var system in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                var emission = system.emission;
                if (emission.enabled)
                {
                    emitters.Add(system);
                    emission.enabled = false;
                }
                // PoV may call Play again. With emission off, no new ring particles are emitted.
                system.Clear(false);
            }

            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.forceRenderingOff)
                    continue;

                renderers.Add(renderer);
                renderer.forceRenderingOff = true;
            }

            foreach (var light in root.GetComponentsInChildren<Light>(true))
            {
                if (!light.enabled)
                    continue;

                lights.Add(light);
                light.enabled = false;
            }
        }

        internal void Restore()
        {
            foreach (var system in emitters)
            {
                if (system)
                {
                    var emission = system.emission;
                    emission.enabled = true;
                }
            }

            foreach (var renderer in renderers)
            {
                if (renderer)
                    renderer.forceRenderingOff = false;
            }

            foreach (var light in lights)
            {
                if (light)
                    light.enabled = true;
            }
        }
    }
}
