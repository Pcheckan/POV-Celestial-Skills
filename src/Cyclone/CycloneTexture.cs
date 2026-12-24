using UnityEngine;

namespace PoVCelestialSkills
{
    internal static class CycloneTexture
    {
        private const int Size = 256;
        private static readonly Color Indigo = new Color(0.14f, 0.07f, 0.40f);
        private static readonly Color Purple = new Color(0.56f, 0.17f, 0.88f);
        private static readonly Color Gold = new Color(1f, 0.72f, 0.29f);

        internal static Texture2D Create()
        {
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                    pixels[y * Size + x] = Sample(2f * x / (Size - 1) - 1f, 2f * y / (Size - 1) - 1f);
            }

            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
            {
                name = "Cyclone — Celestial Rim and Wisps",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static Color Sample(float x, float y)
        {
            // TerrainAura pads its mesh by 4%; compensate so the outside edge matches PoV reach.
            float radius = Mathf.Sqrt(x * x + y * y) * 1.04f;
            if (radius >= 1f)
                return Color.clear;

            float angle = Mathf.Atan2(y, x) + (1f - radius) * 5.6f;
            float u = Mathf.Cos(angle);
            float v = Mathf.Sin(angle);
            float flow = Mathf.PerlinNoise(21f + u * 2.7f, 8f + v * 2.7f);
            float detail = Mathf.PerlinNoise(8f + u * radius * 8f, 19f + v * radius * 8f);
            float dust = Mathf.PerlinNoise(37f + x * 67f, 39f + y * 67f);

            if (radius >= 0.90f)
            {
                float edge = Mathf.SmoothStep(0f, 1f, (radius - 0.90f) / 0.028f) *
                    Mathf.SmoothStep(0f, 1f, (1f - radius) / 0.031f);
                float filament = Mathf.Exp(-Mathf.Pow((radius - 0.962f - (flow - 0.5f) * 0.027f) / 0.016f, 2f));
                float gold = filament * Mathf.SmoothStep(0f, 1f, (flow - 0.29f) * 2.7f);
                Color rim = Color.Lerp(Color.Lerp(Indigo, Purple, 0.52f + detail * 0.48f), Gold, gold);
                rim.a = edge * (0.32f + flow * 0.30f + filament * 0.26f);
                return rim;
            }

            // Keep the interior open: only thin, broken wisps with a few embedded dust pinpoints.
            float wisp = Mathf.Clamp01((1f - Mathf.Abs(detail - 0.60f) * 7f) * (flow - 0.25f) * 1.8f);
            float fade = Mathf.SmoothStep(0f, 1f, (0.90f - radius) / 0.08f) *
                Mathf.SmoothStep(0f, 1f, (radius - 0.15f) / 0.5f);
            float glint = Mathf.Clamp01((dust - 0.78f) * 4f) * wisp;
            Color inside = Color.Lerp(Color.Lerp(Indigo, Purple, wisp), Gold, glint);
            inside.a = fade * (wisp * 0.13f + glint * 0.23f);
            return inside;
        }
    }
}
