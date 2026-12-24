using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PoVCelestialSkills
{
    internal sealed class BlackHoleVisual : IDisposable
    {
        private const int Segments = 64;
        private const int Strands = 6;
        private const int Paths = Strands * 3;
        private const int OrbitalMotes = 30;
        private const int Motes = OrbitalMotes + 26;
        private const int Sparks = Paths * (Segments + 1) * 2;
        private const float Tau = 2f * Mathf.PI;
        private static readonly Color Gold = new Color(0.96f, 0.48f, 0.12f);
        private static readonly Color Copper = new Color(0.59f, 0.16f, 0.07f);
        private static readonly Color Lilac = new Color(0.47f, 0.37f, 0.92f);
        private static readonly Color Indigo = new Color(0.20f, 0.11f, 0.49f);
        private readonly GameObject root;
        private readonly Mesh mesh;
        private readonly Vector3[] vertices = new Vector3[Sparks + Motes * 4];
        private readonly Color32[] colors = new Color32[Sparks + Motes * 4];
        private readonly float phase;
        private Vector3 eye;

        internal BlackHoleVisual(Transform owner, Material material, Material horizonMaterial, Mesh horizonMesh, int id)
        {
            phase = Mathf.Repeat(id * 0.618034f, 1f);
            root = new GameObject("Hydrosphere Celestial Black Hole");
            root.SetActive(false);
            root.transform.SetParent(owner, false);
            var horizon = new GameObject("Opaque Event Horizon");
            horizon.transform.SetParent(root.transform, false);
            horizon.AddComponent<MeshFilter>().sharedMesh = horizonMesh;
            var solid = horizon.AddComponent<MeshRenderer>();
            solid.sharedMaterial = horizonMaterial;
            solid.shadowCastingMode = ShadowCastingMode.Off;
            solid.receiveShadows = false;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mesh = new Mesh { name = "Black Hole — Horizon, Accretion and Stardust" };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            var uv = new Vector2[vertices.Length];
            var indices = new int[(Motes + Paths * Segments) * 6];
            int t = 0;
            for (int path = 0; path < Paths; path++)
            {
                int start = path * (Segments + 1) * 2;
                for (int i = 0; i <= Segments; i++)
                {
                    int v = start + i * 2;
                    float u = ((int)CelestialAtlas.Tile.Custom + Mathf.Lerp(0.012f, 0.988f, (float)i / Segments)) *
                        CelestialAtlas.TileWidth;
                    uv[v] = new Vector2(u, 0f);
                    uv[v + 1] = new Vector2(u, 1f);
                    if (i < Segments)
                        AddQuad(indices, ref t, v, v + 1, v + 3, v + 2);
                }
            }
            for (int i = 0; i < Motes; i++)
            {
                int v = Sparks + i * 4;
                AddQuad(indices, ref t, v, v + 1, v + 2, v + 3);
                SetSpriteUvs(uv, v, i % 7 == 0 ? CelestialAtlas.Tile.Star : CelestialAtlas.Tile.Glow);
            }
            mesh.uv = uv;
            mesh.triangles = indices;
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
        }

        internal void Render(Vector3 position, float sphereRadius, Transform camera, float time)
        {
            root.transform.position = position;
            root.transform.rotation = camera.rotation * Quaternion.Euler(0f, 0f, -3f);
            float radius = sphereRadius * 0.65f;
            root.transform.localScale = Vector3.one * radius;
            float clock = time + phase * 9f;
            var toLocal = Quaternion.Inverse(root.transform.rotation);
            eye = toLocal * (camera.position - position) / radius;
            Vector3 diskRight = toLocal * camera.right;
            Vector3 diskDepth = toLocal * Vector3.Cross(camera.right, Vector3.up).normalized;

            // Lensing is approximated by layered curved streams, not by refracting the game camera.
            for (int strand = 0; strand < Strands; strand++)
            {
                Arc(strand, strand, 1f, clock);
                Arc(Strands + strand, strand, -1f, clock);
                Disk(Strands * 2 + strand, strand, clock, diskRight, diskDepth);
            }
            for (int i = 0; i < Motes; i++)
                Mote(i, clock, diskRight, diskDepth);

            mesh.vertices = vertices;
            mesh.colors32 = colors;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 8f);
            if (!root.activeSelf)
                root.SetActive(true);
        }

        internal static Mesh CreateHorizon()
        {
            const int latitudes = 20;
            var points = new Vector3[(latitudes + 1) * Segments];
            var indices = new int[latitudes * Segments * 6];
            int t = 0;
            for (int row = 0; row <= latitudes; row++)
            {
                float latitude = Mathf.PI * ((float)row / latitudes - 0.5f);
                float ring = Mathf.Cos(latitude);
                for (int col = 0; col < Segments; col++)
                {
                    float longitude = col * Tau / Segments;
                    int v = row * Segments + col;
                    points[v] = new Vector3(ring * Mathf.Cos(longitude), Mathf.Sin(latitude), ring * Mathf.Sin(longitude));
                    if (row < latitudes)
                    {
                        int next = row * Segments + (col + 1) % Segments;
                        AddQuad(indices, ref t, v, v + Segments, next + Segments, next);
                    }
                }
            }
            var sphere = new Mesh { name = "Hydrosphere Horizon Sphere" };
            sphere.vertices = points;
            sphere.normals = points;
            sphere.triangles = indices;
            return sphere;
        }

        internal static Color AccretionGrain(float x, float y)
        {
            float edge = Mathf.Clamp01((1f - Mathf.Abs(y)) * 3f);
            float warp = (Mathf.PerlinNoise(x * 3.7f + 11f, y * 2f + 17f) - 0.5f) * 0.23f;
            float streaks = 0.5f + 0.5f * Mathf.Sin((y + warp) * 37f);
            float grain = Mathf.PerlinNoise(x * 11f + 31f, y * 5.5f + 19f);
            float alpha = edge * Mathf.Lerp(0.27f, 0.92f, streaks * streaks) * Mathf.Lerp(0.55f, 1f, grain);
            return new Color(1f, 1f, 1f, alpha);
        }

        private void Arc(int path, int strand, float side, float clock)
        {
            float layer = (float)strand / (Strands - 1);
            for (int i = 0; i <= Segments; i++)
            {
                float t = (float)i / Segments;
                float angle = t * Mathf.PI;
                float sin = Mathf.Sin(angle);
                float cos = Mathf.Cos(angle);
                float radius = 1.025f + layer * layer * (side > 0f ? 0.29f : 0.14f);
                float wing = Mathf.Pow(Mathf.Abs(cos), 7f) * (0.47f + layer * 0.55f);
                float x = cos * (radius + wing);
                float y = side * sin * radius;
                float pulse = Flow(t, strand, clock * (side > 0f ? 1f : -0.72f));
                Color color = StreamColor(x, pulse, layer);
                float ends = Mathf.SmoothStep(0f, 1f, sin * 5f);
                color.a = ends * (side > 0f ? 0.80f : 0.43f) * (0.44f + pulse * 0.56f) * (1f - layer * 0.42f);
                float width = 0.032f + layer * 0.027f;
                Pair(path, i, new Vector3(x, y, 0f), new Vector3(cos * width, side * sin * width, 0f), color);
            }
        }

        private void Disk(int path, int strand, float clock, Vector3 right, Vector3 depth)
        {
            float layer = (float)strand / (Strands - 1);
            for (int i = 0; i <= Segments; i++)
            {
                float t = (float)i / Segments;
                float angle = t * Tau;
                Vector3 radial = right * Mathf.Cos(angle) + depth * Mathf.Sin(angle);
                float radius = 1.13f + 1.88f * layer * layer;
                float pulse = Flow(t, strand, clock * 1.38f);
                Color color = StreamColor(radial.x, pulse, layer);
                color.a = Mathf.Lerp(0.89f, 0.43f, layer) * Mathf.Lerp(0.63f, 1f, pulse);
                Pair(path, i, radial * radius, radial * (0.10f + layer * 0.24f), color);
            }
        }

        private void Mote(int i, float clock, Vector3 right, Vector3 depth)
        {
            float variation = Mathf.Repeat(i * 0.7548777f + phase, 1f);
            float age = Mathf.Repeat(clock * (0.18f + variation * 0.11f) + i * 0.618034f, 1f);
            bool infall = i >= OrbitalMotes;
            float angle = i * 2.399963f + clock * (1.15f + variation) + age * age * 5.4f;
            float radius = Mathf.Lerp(3.12f, infall ? 0.28f : 1.07f, age) * Mathf.Lerp(0.88f, 1.07f, variation);
            Vector3 radial = right * Mathf.Cos(angle) + depth * Mathf.Sin(angle);
            if (infall)
            {
                float inclination = Mathf.Sin(i * 3.1f + age * 1.5f) * 0.62f;
                radial = (radial + Vector3.up * inclination).normalized;
            }
            Vector3 point = radial * radius;
            float visibility = Mathf.SmoothStep(0f, 1f, age * 9f) *
                Mathf.SmoothStep(0f, 1f, (radius - 0.99f) / 0.28f);
            float flicker = 0.5f + 0.5f * Mathf.Sin(clock * (6f + variation * 3f) + i * 2.1f);
            Color color = StreamColor(radial.x, flicker, variation);
            color.a = visibility * (0.42f + 0.56f * flicker * flicker) * HorizonVisibility(point);
            float size = Mathf.Lerp(infall ? 0.028f : 0.016f, 0.048f, variation);
            Quad(Sparks + i * 4, point.x, point.y, size * (i % 7 == 0 ? 1f : 1.6f), size, color, point.z);
        }

        private static float Flow(float t, int strand, float clock)
        {
            return 0.53f + 0.28f * Mathf.Sin(t * 25f - clock * 4.2f + strand * 1.7f) +
                0.18f * Mathf.Sin(t * 51f + clock * 2.5f + strand);
        }

        private static Color StreamColor(float x, float pulse, float layer)
        {
            Color cool = Color.Lerp(Indigo, Lilac, pulse);
            Color warm = Color.Lerp(Copper, Gold, pulse);
            Color hue = Color.Lerp(cool, warm, Mathf.SmoothStep(0f, 1f, (x + 0.85f) / 1.48f));
            return Color.Lerp(hue, Indigo, layer * 0.41f);
        }

        private void Pair(int path, int i, Vector3 point, Vector3 width, Color color)
        {
            int v = (path * (Segments + 1) + i) * 2;
            vertices[v] = point - width;
            vertices[v + 1] = point + width;
            float alpha = color.a;
            color.a = alpha * HorizonVisibility(vertices[v]);
            colors[v] = color;
            color.a = alpha * HorizonVisibility(vertices[v + 1]);
            colors[v + 1] = color;
        }

        private float HorizonVisibility(Vector3 point)
        {
            // The sprite shader does not write depth. Hide this effect's own light
            // when the segment from the eye to it crosses the unit horizon sphere.
            Vector3 ray = point - eye;
            float lengthSquared = ray.sqrMagnitude;
            if (lengthSquared < 0.0001f)
                return 1f;
            float nearest = Mathf.Clamp01(-Vector3.Dot(eye, ray) / lengthSquared);
            float clearanceSquared = (eye + ray * nearest).sqrMagnitude;
            return Mathf.SmoothStep(0f, 1f, (clearanceSquared - 0.99f) / 0.055f);
        }

        private void Quad(int v, float x, float y, float w, float h, Color32 color, float z = 0f)
        {
            vertices[v] = new Vector3(x - w, y - h, z);
            vertices[v + 1] = new Vector3(x - w, y + h, z);
            vertices[v + 2] = new Vector3(x + w, y + h, z);
            vertices[v + 3] = new Vector3(x + w, y - h, z);
            colors[v] = colors[v + 1] = colors[v + 2] = colors[v + 3] = color;
        }

        private static void SetSpriteUvs(Vector2[] uv, int v, CelestialAtlas.Tile tile)
        {
            float left = (int)tile * CelestialAtlas.TileWidth;
            float right = left + CelestialAtlas.TileWidth;
            uv[v] = new Vector2(left, 0f);
            uv[v + 1] = new Vector2(left, 1f);
            uv[v + 2] = new Vector2(right, 1f);
            uv[v + 3] = new Vector2(right, 0f);
        }

        private static void AddQuad(int[] triangles, ref int t, int a, int b, int c, int d)
        {
            triangles[t++] = a;
            triangles[t++] = b;
            triangles[t++] = c;
            triangles[t++] = a;
            triangles[t++] = c;
            triangles[t++] = d;
        }

        public void Dispose()
        {
            root.SetActive(false);
            Object.Destroy(root);
            Object.Destroy(mesh);
        }
    }
}
