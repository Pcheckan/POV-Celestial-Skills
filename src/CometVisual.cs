using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace PoVSpellCosmetics
{
    // One billboard batch and one ground mesh per cast. No lights, colliders, or global RNG.
    internal sealed class CometVisual : IDisposable
    {
        private const int WakeMotes = 48;
        private const int ImpactDust = 26;
        private const int ImpactSparks = 104;
        private const int TrailCharges = 5;
        private const int BurstSparks = 6;
        private const int MaxQuads = WakeMotes * 2 + ImpactDust * 2 + ImpactSparks +
            TrailCharges * (BurstSparks + 1) + 3;
        private enum Tile { Glow, Star, Dust }
        private const int AtlasColumns = 4;
        private const float TileWidth = 1f / AtlasColumns;
        internal static readonly Vector2 GlowTileCenter = new Vector2(TileWidth * 0.5f, 0.5f);
        private const float Afterglow = 1.85f;
        private static readonly Color Violet = new Color(0.34f, 0.15f, 0.73f);
        private static readonly Color Indigo = new Color(0.12f, 0.075f, 0.39f);
        private static readonly Color Lilac = new Color(0.66f, 0.54f, 0.89f);
        private static readonly Color Ice = new Color(0.85f, 0.94f, 1f);
        private static readonly Color Gold = new Color(1f, 0.78f, 0.43f);

        private readonly GameObject root;
        private readonly Mesh mesh;
        private readonly CometCrater crater;
        private readonly Vector3[] vertices = new Vector3[MaxQuads * 4];
        private readonly Color32[] colors = new Color32[MaxQuads * 4];
        private readonly Vector2[] uv = new Vector2[MaxQuads * 4];
        private int used;
        private float landing;
        private float fall;
        private float impactRadius;
        private float projectileScale;
        private Vector3 approach;
        private bool impacted;

        internal bool Playing { get; private set; }

        internal CometVisual(Transform owner, Material material)
        {
            root = new GameObject("Celestial Comet Visual");
            root.transform.SetParent(owner, false);
            root.SetActive(false);
            mesh = new Mesh { name = "Celestial Comet Quads", vertices = vertices };
            mesh.MarkDynamic();
            var indices = new int[MaxQuads * 6];
            for (int i = 0; i < MaxQuads; i++)
            {
                int v = i * 4;
                int t = i * 6;
                indices[t] = v;
                indices[t + 1] = v + 1;
                indices[t + 2] = v + 2;
                indices[t + 3] = v;
                indices[t + 4] = v + 2;
                indices[t + 5] = v + 3;
            }
            mesh.triangles = indices;
            mesh.bounds = new Bounds(Vector3.up * 13f, new Vector3(66f, 56f, 66f));
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            crater = new CometCrater(root.transform, material);
        }

        internal void Begin(Vector3 target, Vector3 side, float radius, float delay)
        {
            root.transform.position = target + Vector3.up * 0.24f;
            // Match the stock visual's descent window, side, and quadratic acceleration.
            approach = (Vector3.up + 0.9f * Vector3.ProjectOnPlane(side, Vector3.up).normalized).normalized;
            fall = Mathf.Min(1f, delay * 0.7f);
            landing = Time.time + delay;
            impactRadius = radius;
            // PoV supplies the already-scaled radius. Match its linear size multiplier for the head and tail.
            projectileScale = radius / 5f;
            float boundsWidth = 66f + radius * 4f;
            mesh.bounds = new Bounds(Vector3.up * 13f, new Vector3(boundsWidth, 56f + radius * 3f, boundsWidth));
            impacted = false;
            Playing = true;
        }

        internal void Render(Transform camera, float now)
        {
            float remaining = landing - now;
            if (remaining > fall)
                return;
            if (remaining <= -Afterglow)
            {
                Stop();
                return;
            }

            int previous = used;
            used = 0;
            Vector3 right = camera.right;
            Vector3 up = camera.up;
            Wake(right, up, remaining);
            TrailBursts(right, up, fall - remaining);
            if (remaining > 0f)
                Star(right, up, 1f - remaining / fall, now);
            else
            {
                if (!impacted)
                {
                    impacted = true;
                    crater.Project(impactRadius);
                }
                crater.Fade(-remaining / Afterglow);
                Impact(right, up, -remaining);
            }

            for (int i = used * 4; i < previous * 4; i++)
                vertices[i] = Vector3.zero;
            mesh.vertices = vertices;
            mesh.colors32 = colors;
            mesh.uv = uv;
            if (!root.activeSelf)
                root.SetActive(true);
        }

        private void TrailBursts(Vector3 right, Vector3 up, float flightElapsed)
        {
            Vector3 side = Vector3.Cross(approach, Vector3.forward).normalized;
            for (int i = 0; i < TrailCharges; i++)
            {
                float progress = 0.17f + 0.19f * i;
                float age = flightElapsed - progress * fall;
                if (age < 0f)
                    break;

                // A spark peels off the path, then pops at that point in world space. Later
                // sparks have slightly longer fuses, so the pops read in order even on short casts.
                float fuse = 0.17f + i * 0.028f;
                float burstAge = age - fuse;
                const float burstLife = 0.29f;
                if (burstAge >= burstLife)
                    continue;

                Vector3 source = FlightPoint(progress);
                float drift = Mathf.Min(age, fuse) * projectileScale;
                Vector3 center = source + side * ((i % 2 == 0 ? 1f : -1f) * 1.8f * drift)
                    - approach * Mathf.Min(source.magnitude * 0.35f, drift * 2.2f);
                if (burstAge < 0f)
                {
                    float glint = projectileScale * (0.23f + 0.16f * age / fuse);
                    Quad(center, right * glint, up * glint, Gold, Tile.Star);
                    continue;
                }

                float phase = burstAge / burstLife;
                float fade = 1f - phase;
                float flash = projectileScale * (0.62f + phase * 0.35f);
                Quad(center, right * flash, up * flash, Fade(Ice, fade * fade), Tile.Star);
                for (int spark = 0; spark < BurstSparks; spark++)
                {
                    int seed = i * BurstSparks + spark;
                    float azimuth = (spark + Noise(seed, 17)) * (2f * Mathf.PI / BurstSparks);
                    float rise = Mathf.Lerp(-0.38f, 0.64f, Noise(seed, 18));
                    var direction = new Vector3(Mathf.Cos(azimuth), rise, Mathf.Sin(azimuth));
                    float travel = projectileScale * (1f - fade * fade) * Mathf.Lerp(0.55f, 1.55f, Noise(seed, 19));
                    float size = projectileScale * Mathf.Lerp(0.11f, 0.23f, Noise(seed, 20)) * (1f - phase * 0.38f);
                    Quad(center + direction * travel, right * size, up * size,
                        Fade(spark % 3 == 0 ? Gold : spark % 3 == 1 ? Ice : Lilac, fade), Tile.Star);
                }
            }
        }

        private void Wake(Vector3 right, Vector3 up, float remaining)
        {
            Vector3 crosswind = Vector3.Cross(approach, Vector3.forward).normalized;
            Vector3 driftUp = Vector3.Cross(approach, crosswind);
            Vector3 streak = (right * Vector3.Dot(approach, right) + up * Vector3.Dot(approach, up)).normalized;
            if (streak.sqrMagnitude < 0.1f)
                streak = up;
            Vector3 streakWidth = right * Vector3.Dot(streak, up) - up * Vector3.Dot(streak, right);
            float flightElapsed = fall - remaining;

            // Fixed emission times along the flight, independent of rendered frames. Once shed, a mote
            // starts at that world position and coasts with drag, rather than moving with the star.
            for (int i = 0; i < WakeMotes; i++)
            {
                float emissionProgress = (i + 0.35f) / WakeMotes;
                float age = flightElapsed - emissionProgress * fall;
                if (age < 0f)
                    break;

                float variation = Variation(i + 11);
                bool mist = i % 3 == 0;
                float lifetime = (mist ? 0.58f : 0.34f) + variation * 0.31f;
                if (age >= lifetime)
                    continue;

                float phase = age / lifetime;
                float fade = 1f - phase;
                float angle = i * 2.399963f;
                Vector3 outward = crosswind * Mathf.Cos(angle) + driftUp * Mathf.Sin(angle);
                Vector3 origin = FlightPoint(emissionProgress);
                float inheritedSpeed = (0.63f + 0.74f * emissionProgress) * (8f + 7f * variation);
                float coast = Mathf.Min(origin.magnitude * 0.82f,
                    inheritedSpeed * (1f - Mathf.Exp(-age * 5f)) / 5f);
                Vector3 point = origin - approach * coast +
                    outward * (projectileScale * (0.16f + 1.38f * age) * (0.55f + variation));
                if (mist)
                {
                    float width = projectileScale * (0.44f + 0.64f * phase);
                    float length = projectileScale * (1.42f - 0.53f * phase);
                    Quad(point, streakWidth * width, streak * length,
                        Fade(i % 2 == 0 ? Indigo : Violet, 0.72f * fade), Tile.Glow);
                    continue;
                }

                float twinkle = 0.79f + 0.21f * Mathf.Cos(age * 32f + angle);
                float size = projectileScale * (0.19f + variation * 0.17f) * (0.65f + 0.35f * fade);
                Color color = i % 4 == 0 ? Gold : i % 2 == 0 ? Ice : Lilac;
                Quad(point, streakWidth * (size * 0.34f), streak * (size * (1f + 2.4f * fade)),
                    Fade(color, 0.9f * fade), Tile.Glow);
                Quad(point, right * size, up * size, Fade(color, fade * twinkle), Tile.Star);
            }
        }

        private void Star(Vector3 right, Vector3 up, float progress, float now)
        {
            Vector3 head = FlightPoint(progress);
            float pulse = 0.95f + 0.08f * Mathf.Sin(now * 24f);
            Quad(head, right * (1.85f * projectileScale), up * (1.85f * projectileScale), Fade(Violet, 0.94f), Tile.Glow);
            Quad(head, right * (0.87f * projectileScale), up * (0.87f * projectileScale), Ice, Tile.Glow);
            Quad(head, right * (1.38f * projectileScale * pulse), up * (1.38f * projectileScale * pulse), Ice, Tile.Star);
        }

        private Vector3 FlightPoint(float progress)
        {
            return approach * (30f * fall * (1f - progress * (0.63f + 0.37f * progress)));
        }

        private void Impact(Vector3 right, Vector3 up, float age)
        {
            float flash = Mathf.Clamp01(1f - age / 0.34f);
            DustCloud(right, up, age);

            if (flash > 0f)
            {
                float size = impactRadius * (0.26f + age);
                Quad(Vector3.up * 0.12f, right * size, up * size, Fade(Ice, flash), Tile.Star);
            }

            for (int i = 0; i < ImpactSparks; i++)
            {
                // Stratify azimuths for a full radial spray, but choose each spark's speed,
                // launch elevation, and lifetime independently to avoid a spiral pattern.
                float elapsed = age - Noise(i, 1) * 0.07f;
                float lifetime = Mathf.Lerp(0.45f, 1.18f, Noise(i, 2));
                if (elapsed < 0f || elapsed >= lifetime)
                    continue;
                float phase = elapsed / lifetime;
                float angle = (i + Noise(i, 3)) * (2f * Mathf.PI / ImpactSparks);
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float speed = impactRadius * Mathf.Lerp(0.9f, 4.5f, Noise(i, 4));
                float drag = Mathf.Exp(-elapsed * 3.8f);
                float travel = speed * (1f - drag) / 3.8f;
                float peak = impactRadius * Mathf.Lerp(0.035f, 0.41f, Noise(i, 5));
                float rise = 4f * peak * phase * (1f - phase);
                Vector3 point = direction * travel + Vector3.up * (0.08f + rise);
                float size = projectileScale * Mathf.Lerp(0.10f, 0.34f, Noise(i, 6));
                float flicker = 0.78f + 0.22f * Mathf.Cos(elapsed * 27f + i);
                Color color = Noise(i, 7) < 0.3f ? Gold : Noise(i, 8) < 0.4f ? Ice : Lilac;
                if (phase < 0.38f)
                {
                    Vector3 velocity = direction * (speed * drag) +
                        Vector3.up * (4f * peak * (1f - 2f * phase) / lifetime);
                    Vector3 axis = (right * Vector3.Dot(velocity, right) + up * Vector3.Dot(velocity, up)).normalized;
                    Vector3 cross = right * Vector3.Dot(axis, up) - up * Vector3.Dot(axis, right);
                    Quad(point, cross * (size * 0.46f), axis * (size * (1f + 4f * drag)),
                        Fade(color, 1f - phase), Tile.Glow);
                }
                else
                {
                    Quad(point, right * size, up * size, Fade(color, (1f - phase) * flicker),
                        i % 3 == 0 ? Tile.Star : Tile.Glow);
                }
            }
        }

        private void DustCloud(Vector3 right, Vector3 up, float age)
        {
            for (int i = 0; i < ImpactDust; i++)
            {
                float elapsed = age - Noise(i, 9) * 0.22f;
                float life = Mathf.Lerp(1.05f, Afterglow - 0.22f, Noise(i, 10));
                if (elapsed < 0f || elapsed >= life)
                    continue;
                float phase = elapsed / life;
                float angle = (i + Noise(i, 11)) * (2f * Mathf.PI / ImpactDust);
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float travel = impactRadius * Mathf.Lerp(0.34f, 0.83f, Noise(i, 12)) *
                    (1f - Mathf.Exp(-elapsed * 3.6f));
                float height = impactRadius * Mathf.Lerp(0.04f, 0.21f, Noise(i, 13));
                Vector3 point = direction * travel + Vector3.up * (0.1f + height * Mathf.Sin(phase * 2.3f));
                float width = impactRadius * Mathf.Lerp(0.085f, 0.22f, phase) *
                    Mathf.Lerp(0.8f, 1.25f, Noise(i, 14));
                float opacity = Mathf.Clamp01(elapsed * 13f) * (1f - phase) * (1f - phase);
                Quad(point, right * width, up * (width * 0.65f),
                    Fade(i % 3 == 0 ? Lilac : i % 2 == 0 ? Violet : Indigo, 0.84f * opacity), Tile.Dust);

                float glint = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(elapsed * 15f + i * 3.4f)), 3f);
                float size = projectileScale * Mathf.Lerp(0.09f, 0.22f, Noise(i, 15));
                Vector3 gleam = point + up * (width * 0.36f) + right * (width * (Noise(i, 16) - 0.5f));
                Quad(gleam, right * size, up * size, Fade(i % 3 == 0 ? Gold : Ice, opacity * glint), Tile.Star);
            }
        }

        private void Quad(Vector3 center, Vector3 right, Vector3 up, Color color, Tile tile)
        {
            int i = used++ * 4;
            vertices[i] = center - right - up;
            vertices[i + 1] = center - right + up;
            vertices[i + 2] = center + right + up;
            vertices[i + 3] = center + right - up;
            float u = (int)tile * TileWidth;
            uv[i] = new Vector2(u, 0f);
            uv[i + 1] = new Vector2(u, 1f);
            uv[i + 2] = new Vector2(u + TileWidth, 1f);
            uv[i + 3] = new Vector2(u + TileWidth, 0f);
            colors[i] = colors[i + 1] = colors[i + 2] = colors[i + 3] = color;
        }

        private static float Variation(int i)
        {
            return Mathf.Repeat(i * 0.618034f, 1f);
        }

        private static float Noise(int i, int stream)
        {
            unchecked
            {
                uint n = (uint)i + (uint)stream * 0x9e3779b9u;
                n = (n ^ (n >> 16)) * 0x7feb352du;
                n = (n ^ (n >> 15)) * 0x846ca68bu;
                return ((n ^ (n >> 16)) & 0x00ffffffu) / 16777216f;
            }
        }

        private static Color Fade(Color color, float alpha)
        {
            color.a = Mathf.Clamp01(alpha);
            return color;
        }

        internal static Texture2D CreateAtlas()
        {
            const int size = 64;
            const int width = size * AtlasColumns;
            var pixels = new Color32[width * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = (2f * x / (size - 1)) - 1f;
                    float py = (2f * y / (size - 1)) - 1f;
                    float a = Mathf.Abs(px);
                    float b = Mathf.Abs(py);
                    float radius = Mathf.Sqrt(a * a + b * b);
                    float edge = Mathf.Clamp01((1f - radius) * 4f);
                    float halo = Mathf.Exp(-5f * radius * radius) * edge;
                    float arms = Mathf.Exp(-38f * Mathf.Min(a, b) - 3.3f * Mathf.Max(a, b));
                    float star = Mathf.Clamp01(Mathf.Exp(-18f * radius * radius) + arms * 2.8f) * edge;
                    pixels[y * width + x] = Fade(Color.white, halo);
                    pixels[y * width + x + size] = Fade(Color.white, star);
                    float billows = Puff(px + 0.35f, py + 0.14f, 7f) * 0.61f +
                        Puff(px - 0.28f, py - 0.21f, 8f) * 0.57f +
                        Puff(px - 0.14f, py + 0.30f, 9f) * 0.36f;
                    float detail = 0.84f + 0.11f * Mathf.Sin(px * 31f + Mathf.Cos(py * 12f)) +
                        0.05f * Mathf.Cos(py * 43f + px * 14f);
                    pixels[y * width + x + 2 * size] = Fade(Color.white, billows * edge * detail);
                }
            }
            var texture = new Texture2D(width, size, TextureFormat.RGBA32, false)
            {
                name = "Comet Glow, Twinkle and Dust",
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static float Puff(float x, float y, float falloff)
        {
            return Mathf.Exp(-falloff * (x * x + y * y));
        }

        internal void Stop()
        {
            root.SetActive(false);
            crater.Hide();
            Playing = false;
        }

        public void Dispose()
        {
            crater.Dispose();
            UnityEngine.Object.Destroy(root);
            UnityEngine.Object.Destroy(mesh);
        }
    }
}
