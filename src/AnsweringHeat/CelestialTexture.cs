using System;
using UnityEngine;

namespace PoVCelestialSkills
{
    internal static class CelestialTexture
    {
        private const int Size = 384;
        private static readonly Color Void = new Color(0.018f, 0.008f, 0.045f);
        private static readonly Color Indigo = new Color(0.15f, 0.09f, 0.5f);
        private static readonly Color Violet = new Color(0.68f, 0.14f, 0.98f);
        private static readonly Color Blue = new Color(0.35f, 0.83f, 1f);
        private static readonly Color Gold = new Color(1f, 0.76f, 0.34f);

        internal static Texture2D Create()
        {
            var pixels = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                    pixels[y * Size + x] = Nebula(2f * x / (Size - 1) - 1f, 2f * y / (Size - 1) - 1f);
            }
            ScatterStars(pixels);

            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
            {
                name = "Celestial Nebula Texture",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4
            };
            texture.SetPixels(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static Color Nebula(float x, float y)
        {
            float radius = Mathf.Sqrt(x * x + y * y);
            if (radius >= 1f)
                return Color.clear;

            float angle = Mathf.Atan2(y, x);
            float curl = 1.2f * Mathf.Log(radius + 0.14f);
            float u = Mathf.Cos(angle + curl) * radius;
            float v = Mathf.Sin(angle + curl) * radius;
            float clouds = Mathf.PerlinNoise(16f + u * 3.4f, 23f + v * 3.4f) * 0.58f +
                Mathf.PerlinNoise(37f + u * 8f, 19f + v * 8f) * 0.28f +
                Mathf.PerlinNoise(58f + u * 21f, 46f + v * 21f) * 0.14f;
            float arms = 0.5f + 0.5f * Mathf.Cos(3f * (angle + curl) + clouds * 5f);
            float fog = Mathf.Clamp01((clouds - 0.22f) * 1.65f);
            Color result = Color.Lerp(Void, Indigo, fog);
            result = Color.Lerp(result, Violet, Mathf.Pow(arms, 2.4f) * fog * 0.83f);

            float core = Mathf.Exp(-radius * radius * 67f);
            result = Color.Lerp(result, Blue, core * (0.34f + 0.66f * arms));
            float rim = Mathf.Exp(-Mathf.Pow((radius - 0.937f) / 0.019f, 2f));
            float arcs = 0.28f + 0.72f * Mathf.Pow(0.5f + 0.5f * Mathf.Cos(7f * angle + 0.8f), 4f);
            result = Color.Lerp(result, Color.Lerp(Violet, Gold, arcs), rim * 0.9f);
            result.a = (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.942f, 1f, radius))) *
                Mathf.Clamp01((0.65f + 0.28f * fog + 0.18f * rim) / 0.8f);
            return result;
        }

        private static void ScatterStars(Color[] pixels)
        {
            var random = new System.Random(43817);
            for (int i = 0; i < 165; i++)
            {
                double angle = random.NextDouble() * Math.PI * 2;
                double radius = Math.Sqrt(random.NextDouble()) * 0.91;
                int x = (int)((0.5 + Math.Cos(angle) * radius * 0.5) * Size);
                int y = (int)((0.5 + Math.Sin(angle) * radius * 0.5) * Size);
                bool flare = i % 15 == 0;
                int spread = flare ? 5 : 2;
                Color star = Color.Lerp(Blue, Color.white, (float)random.NextDouble());
                for (int dy = -spread; dy <= spread; dy++)
                {
                    for (int dx = -spread; dx <= spread; dx++)
                    {
                        float glow = Mathf.Exp(-(dx * dx + dy * dy) * (flare ? 0.76f : 1.7f));
                        if (flare && (dx == 0 || dy == 0))
                            glow = Mathf.Max(glow, 0.72f * (1f - (float)(Mathf.Abs(dx + dy)) / (spread + 1)));
                        int index = (y + dy) * Size + x + dx;
                        Color pixel = pixels[index];
                        pixels[index] = Color.Lerp(pixel, star, glow * (flare ? 0.98f : 0.72f));
                        pixels[index].a = Mathf.Max(pixel.a, glow);
                    }
                }
            }
        }
    }
}
