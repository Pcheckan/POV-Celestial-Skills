using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PoVCelestialSkills
{
    internal sealed class SkeletonSkin : IDisposable
    {
        private const int Haze = 34;
        private const int FineDust = 68;
        private const int Twinkles = 7;
        private const int QuadCount = Haze + FineDust + Twinkles;
        private static readonly Color[] Palette =
        {
            new Color(0.69f, 0.37f, 0.94f), new Color(0.41f, 0.65f, 1f),
            new Color(1f, 0.76f, 0.42f)
        };

        private struct BodySlots
        {
            internal SkinnedMeshRenderer Renderer;
            internal Material[] Original;
            internal Material[] Applied;
        }

        private readonly List<BodySlots> body = new List<BodySlots>();
        private GameObject cloud;
        private Mesh mesh;
        private Vector3[] vertices;
        private Color32[] colors;
        private float phase;

        internal Character Character { get; private set; }
        internal bool HasBody { get { return body.Count != 0; } }
        internal bool Active { get { return Character && !Character.IsDead(); } }

        internal SkeletonSkin(Character character)
        {
            Character = character;
        }

        internal void Apply(SkinnedMeshRenderer renderer, Func<Material, Material> replace)
        {
            var original = renderer.sharedMaterials;
            Material[] applied = null;
            for (int i = 0; i < original.Length; i++)
            {
                var material = replace(original[i]);
                if (!material)
                    continue;
                if (applied == null)
                    applied = (Material[])original.Clone();
                applied[i] = material;
            }
            if (applied == null)
                return;

            body.Add(new BodySlots { Renderer = renderer, Original = original, Applied = applied });
            renderer.sharedMaterials = applied;
        }

        internal void AddCloud(Transform owner, Material material)
        {
            phase = Mathf.Repeat(Character.GetInstanceID() * 0.618034f, 1f);
            cloud = new GameObject("Summoned Skeleton Nebula");
            cloud.SetActive(false);
            cloud.transform.SetParent(owner, false);
            var filter = cloud.AddComponent<MeshFilter>();
            var renderer = cloud.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

            vertices = new Vector3[QuadCount * 4];
            colors = new Color32[vertices.Length];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[QuadCount * 6];
            int t = 0;
            for (int i = 0; i < QuadCount; i++)
            {
                int v = i * 4;
                AddQuad(triangles, ref t, v, v + 1, v + 2, v + 3);
                float left = (i < Haze + FineDust ? (int)CelestialAtlas.Tile.Glow : (int)CelestialAtlas.Tile.Star) * CelestialAtlas.TileWidth;
                float right = left + CelestialAtlas.TileWidth;
                uv[v] = new Vector2(left, 0f);
                uv[v + 1] = new Vector2(left, 1f);
                uv[v + 2] = new Vector2(right, 1f);
                uv[v + 3] = new Vector2(right, 0f);
            }

            mesh = new Mesh { name = "Skeleton Nebula Dust and Stars" };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 8f);
            filter.sharedMesh = mesh;
        }

        private static void AddQuad(int[] triangles, ref int index, int a, int b, int c, int d)
        {
            triangles[index++] = a;
            triangles[index++] = b;
            triangles[index++] = c;
            triangles[index++] = a;
            triangles[index++] = c;
            triangles[index++] = d;
        }

        internal void Render(Transform camera, float time)
        {
            if (!cloud)
                return;
            SkinnedMeshRenderer visible = null;
            foreach (var slot in body)
            {
                if (slot.Renderer && slot.Renderer.enabled && slot.Renderer.gameObject.activeInHierarchy)
                {
                    visible = slot.Renderer;
                    break;
                }
            }
            if (!visible || !camera)
            {
                cloud.SetActive(false);
                return;
            }

            var bounds = visible.bounds;
            float size = Mathf.Clamp(bounds.size.y, 0.8f, 3f);
            cloud.transform.position = bounds.center;
            var axisX = Character.transform.right;
            var axisZ = Character.transform.forward;
            // Fill the footprint at varied depths rather than tracing its outer edge with a surface.
            for (int i = 0; i < QuadCount; i++)
            {
                float seed = Mathf.Repeat(i * 0.7548777f + phase, 1f);
                float orbit = Mathf.Repeat(i * 0.5698403f, 1f);
                float drift = time * (0.14f + orbit * 0.12f) + i * 2.1f;
                float height = Mathf.Clamp01(seed + Mathf.Sin(drift) * 0.037f);
                float angle = orbit * 2f * Mathf.PI + Mathf.Sin(drift * 0.87f) * 0.21f;
                Vector3 radial = axisX * Mathf.Cos(angle) + axisZ * Mathf.Sin(angle);
                float depth = Mathf.Repeat(i * 0.4384472f + phase * 0.61f, 1f);
                Vector3 point = EnvelopePoint(height, radial, axisZ, size, depth);
                float pulse = Twinkle(time * (2.7f + seed * 2.1f) + i * 2.1f);
                Color tint = DustColor(height, orbit, time);
                if (i < Haze)
                {
                    // Soft centers overlap at low alpha; no individually defined smoke puffs.
                    tint.a = EndFade(height) * (0.035f + 0.10f * pulse);
                    Quad(i, point, camera.right * (size * (0.10f + seed * 0.045f)),
                        camera.up * (size * (0.11f + depth * 0.065f)), tint);
                    continue;
                }
                bool sparkle = i >= Haze + FineDust;
                float spread = size * (sparkle ? 0.022f + 0.024f * pulse : 0.008f + seed * 0.012f);
                Color color = Color.Lerp(tint, Color.white, sparkle ? 0.46f : 0.23f);
                color.a = EndFade(height) * (sparkle ? 0.10f + 0.88f * pulse : 0.50f + pulse * 0.43f);
                Quad(i, point, camera.right * spread, camera.up * spread, color);
            }

            mesh.vertices = vertices;
            mesh.colors32 = colors;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 8f);
            cloud.SetActive(true);
        }

        private static Vector3 EnvelopePoint(float height, Vector3 radial, Vector3 axisZ, float size, float depth)
        {
            float shoulders = 1f - Mathf.Abs(height - 0.70f) * 4.2f;
            float taper = Mathf.SmoothStep(0f, 1f, height * 7f) *
                Mathf.SmoothStep(0f, 1f, (1f - height) * 6f);
            float radius = taper * (0.15f + 0.10f * Mathf.Clamp01(shoulders)) * Mathf.Sqrt(depth);
            // Give the chest more width than depth without losing the wrap from the side.
            Vector3 oval = radial - axisZ * (Vector3.Dot(radial, axisZ) * 0.31f);
            return size * (oval * radius + Vector3.up * (height * 1.14f - 0.52f));
        }

        private static float EndFade(float height)
        {
            return Mathf.SmoothStep(0f, 1f, height * 7f) * Mathf.SmoothStep(0f, 1f, (1f - height) * 6f);
        }

        private Color DustColor(float height, float orbit, float time)
        {
            float hue = Mathf.Repeat(height * 0.74f + orbit * 0.58f + phase + time * 0.10f, 1f) * Palette.Length;
            int start = (int)hue;
            return Color.Lerp(Palette[start], Palette[(start + 1) % Palette.Length], hue - start);
        }

        private static float Twinkle(float phase)
        {
            float glow = 0.5f + 0.5f * Mathf.Sin(phase);
            return glow * glow * glow;
        }

        private void Quad(int i, Vector3 center, Vector3 right, Vector3 up, Color32 color)
        {
            int v = i * 4;
            vertices[v] = center - right - up;
            vertices[v + 1] = center - right + up;
            vertices[v + 2] = center + right + up;
            vertices[v + 3] = center + right - up;
            colors[v] = colors[v + 1] = colors[v + 2] = colors[v + 3] = color;
        }

        public void Dispose()
        {
            foreach (var slot in body)
            {
                if (!slot.Renderer)
                    continue;
                var materials = slot.Renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < materials.Length && i < slot.Applied.Length; i++)
                {
                    if (materials[i] != slot.Applied[i] || slot.Applied[i] == slot.Original[i])
                        continue;
                    materials[i] = slot.Original[i];
                    changed = true;
                }
                if (changed)
                    slot.Renderer.sharedMaterials = materials;
            }
            body.Clear();
            if (cloud)
                cloud.SetActive(false);
            Object.Destroy(cloud);
            Object.Destroy(mesh);
        }
    }
}
