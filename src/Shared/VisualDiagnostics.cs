using System.Text;
using UnityEngine;

namespace PoVCelestialSkills
{
    internal static class VisualDiagnostics
    {
        internal static string Describe(GameObject root)
        {
            var details = new StringBuilder("Visual hierarchy (before tint):");
            AppendObject(details, root.transform, root.name);
            return details.ToString();
        }

        private static void AppendObject(StringBuilder details, Transform node, string path)
        {
            details.AppendFormat("\n  {0} [GameObject #{1}, active={2}]", path,
                node.gameObject.GetInstanceID(), node.gameObject.activeInHierarchy);

            foreach (var system in node.GetComponents<ParticleSystem>())
            {
                var main = system.main;
                details.AppendFormat("\n    ParticleSystem #{0}: playing={1}, count={2}, space={3}, startColor={4}",
                    system.GetInstanceID(), system.isPlaying, system.particleCount, main.simulationSpace, main.startColor.mode);
                if (main.startColor.mode == ParticleSystemGradientMode.Color)
                    details.AppendFormat(" {0}", main.startColor.color);
            }

            foreach (var renderer in node.GetComponents<Renderer>())
            {
                details.AppendFormat("\n    {0} #{1}: enabled={2}", renderer.GetType().Name,
                    renderer.GetInstanceID(), renderer.enabled);
                var particleRenderer = renderer as ParticleSystemRenderer;
                if (particleRenderer)
                    details.AppendFormat(", mode={0}", particleRenderer.renderMode);
                foreach (var material in renderer.sharedMaterials)
                {
                    if (!material)
                        continue;

                    details.AppendFormat("\n      Material {0} #{1}: shader={2}, renderQueue={3}",
                        material.name, material.GetInstanceID(), material.shader ? material.shader.name : "<none>",
                        material.renderQueue);
                }
            }

            foreach (var light in node.GetComponents<Light>())
                details.AppendFormat("\n    Light #{0}: {1}, color={2}, intensity={3}",
                    light.GetInstanceID(), light.type, light.color, light.intensity);

            for (int index = 0; index < node.childCount; index++)
            {
                var child = node.GetChild(index);
                AppendObject(details, child, path + "/" + child.name + "[" + index + "]");
            }
        }
    }
}
