using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PoVCelestialSkills
{
    internal sealed class ConstellationStrike : IDisposable
    {
        private const float Travel = 0.24f;
        private const float Lifetime = 0.66f;
        private const int Haze = 18;
        private const int Dust = 28;
        private static readonly Vector2[] Shape =
        {
            new Vector2(0.16f, 0f), new Vector2(-0.10f, 0.28f), new Vector2(-0.17f, 0.43f),
            new Vector2(0.12f, 0.43f), new Vector2(0.05f, 0.66f), new Vector2(-0.10f, 0.85f),
            new Vector2(0f, 1f)
        };
        private static readonly Color Violet = new Color(0.51f, 0.23f, 0.96f);
        private static readonly Color Blue = new Color(0.36f, 0.53f, 1f);
        private static readonly Color Ice = new Color(0.78f, 0.90f, 1f);
        private static readonly Color Gold = new Color(1f, 0.74f, 0.34f);

        private readonly GameObject root;
        private readonly Mesh mesh;
        private readonly Vector3[] stars = new Vector3[Shape.Length];
        private readonly Vector3[] vertices;
        private readonly Color32[] colors;
        private float born;
        private float size;

        internal bool Playing { get; private set; }

        internal ConstellationStrike(Transform owner, Material material)
        {
            root = new GameObject("Eikthyr Lightning Constellation");
            root.SetActive(false);
            root.transform.SetParent(owner, false);
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            int lines = (Shape.Length - 1) * 2;
            int count = Haze + Dust + lines + Shape.Length + 1;
            vertices = new Vector3[count * 4];
            colors = new Color32[count * 4];
            var uv = new Vector2[count * 4];
            var triangles = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                int v = i * 4;
                int t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
                bool line = i >= Haze + Dust && i < Haze + Dust + lines;
                bool star = i >= Haze + Dust + lines || (i >= Haze && i % 7 == 0);
                float left = star ? CelestialAtlas.TileWidth : 0f;
                float right = left + CelestialAtlas.TileWidth;
                if (line)
                    left = right = CelestialAtlas.GlowTileCenter.x;
                uv[v] = new Vector2(left, 0f);
                uv[v + 1] = new Vector2(left, 1f);
                uv[v + 2] = new Vector2(right, 1f);
                uv[v + 3] = new Vector2(right, 0f);
            }
            mesh = new Mesh { name = "Eikthyr Star Links and Nebula" };
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
        }

        internal void Begin(Vector3 source, Vector3 target, Transform camera, bool chain, int hop)
        {
            root.transform.position = target;
            Vector3 height = source - target;
            size = height.magnitude;
            Vector3 across = chain ? Vector3.Cross(height, camera.forward).normalized :
                Vector3.ProjectOnPlane(camera.right, height).normalized;
            if (across.sqrMagnitude < 0.1f)
                across = Vector3.ProjectOnPlane(camera.up, height).normalized;
            if (chain && Vector3.Dot(across, camera.up) < 0f)
                across = -across;
            for (int i = 0; i < stars.Length; i++)
                stars[i] = height * (1f - Shape[i].y) + across * (size * Shape[i].x);
            if (chain)
                stars[0] = height;
            float now = Time.time;
            born = now + (chain ? Travel * Mathf.Clamp(hop, 1, 4) : 0f);
            Playing = true;
            Render(camera, now);
        }

        internal void Render(Transform camera, float now)
        {
            float age = now - born;
            if (age < 0f)
                return;
            if (age >= Lifetime)
            {
                Stop();
                return;
            }

            int links = stars.Length - 1;
            float wave = Mathf.Clamp01(age / Travel) * links;
            float fade = 1f - Mathf.SmoothStep(0f, 1f, (age - Travel) / (Lifetime - Travel));
            Vector3 right = camera.right;
            Vector3 up = camera.up;
            // Soft overlapping glows and specks around the bolt, not a flat cloud backdrop.
            for (int i = 0; i < Haze + Dust; i++)
            {
                float seed = Mathf.Repeat(i * 0.7548777f, 1f);
                float where = Mathf.Repeat(i * 0.618034f + 0.21f, 1f) * links;
                int link = (int)where;
                float turn = i * 2.39996f + age * (0.8f + 0.8f * seed);
                Vector3 from = stars[link];
                Vector3 to = stars[link + 1];
                float drift = size * (0.018f + 0.088f * seed);
                Vector3 point = Vector3.Lerp(from, to, where - link) +
                    drift * (right * Mathf.Sin(turn) + camera.forward * Mathf.Cos(turn)) +
                    up * (age * size * 0.034f);
                bool haze = i < Haze;
                float spread = size * (haze ? 0.079f + seed * 0.047f : 0.009f + seed * 0.015f);
                float pulse = Mathf.Exp(-Mathf.Abs(wave - where) * 1.7f);
                Color tint = Color.Lerp(Violet, Blue, seed);
                if (!haze)
                    tint = Color.Lerp(tint, seed > 0.72f ? Gold : Ice, 0.56f);
                tint.a = fade * (haze ? 0.10f + pulse * 0.18f : 0.27f + pulse * 0.67f);
                Quad(i, point, right * spread, up * (spread * (haze ? 1.38f : 1f)), tint);
            }

            int lineStart = Haze + Dust;
            for (int i = 0; i < links; i++)
            {
                Vector3 a = stars[i];
                Vector3 b = stars[i + 1];
                float travel = Mathf.Clamp01(wave - i);
                float hot = Mathf.Exp(-Mathf.Max(0f, wave - i - 1f) * 1.05f);
                Color guide = Violet;
                guide.a = 0.27f * fade;
                Line(lineStart + i * 2, a, b, camera.forward, size * 0.007f, guide);
                Color bolt = Color.Lerp(Ice, Gold, i == links - 1 ? 0.52f : 0.12f);
                bolt.a = travel > 0f ? fade * hot : 0f;
                Line(lineStart + i * 2 + 1, a, Vector3.Lerp(a, b, travel), camera.forward, size * 0.022f, bolt);
            }

            int starStart = lineStart + links * 2;
            for (int i = 0; i < stars.Length; i++)
            {
                float pulse = Mathf.Exp(-Mathf.Abs(wave - i) * 2.3f);
                Color star = Color.Lerp(i % 3 == 0 ? Gold : Ice, Color.white, pulse * 0.48f);
                star.a = fade * (0.56f + 0.44f * pulse);
                float spread = size * (0.046f + pulse * 0.041f);
                Quad(starStart + i, stars[i], right * spread, up * spread, star);
            }
            float impact = age >= Travel ? Mathf.Exp(-(age - Travel) * 15f) : 0f;
            Color flash = Color.Lerp(Ice, Gold, 0.40f);
            flash.a = impact * 0.86f;
            Quad(starStart + stars.Length, Vector3.zero, right * (size * 0.13f), up * (size * 0.13f), flash);

            mesh.vertices = vertices;
            mesh.colors32 = colors;
            mesh.bounds = new Bounds(stars[0] * 0.5f, Vector3.one * (size * 2.5f));
            if (!root.activeSelf)
                root.SetActive(true);
        }

        private void Line(int i, Vector3 a, Vector3 b, Vector3 forward, float width, Color32 tint)
        {
            Vector3 side = Vector3.Cross(forward, b - a).normalized * width;
            WriteQuad(i, a - side, a + side, b + side, b - side, tint);
        }

        private void Quad(int i, Vector3 point, Vector3 right, Vector3 up, Color32 tint)
        {
            WriteQuad(i, point - right - up, point - right + up, point + right + up, point + right - up, tint);
        }

        private void WriteQuad(int i, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 tint)
        {
            int v = i * 4;
            vertices[v] = a;
            vertices[v + 1] = b;
            vertices[v + 2] = c;
            vertices[v + 3] = d;
            colors[v] = colors[v + 1] = colors[v + 2] = colors[v + 3] = tint;
        }

        internal void Stop()
        {
            root.SetActive(false);
            Playing = false;
        }

        public void Dispose()
        {
            Stop();
            Object.Destroy(root);
            Object.Destroy(mesh);
        }
    }
}
