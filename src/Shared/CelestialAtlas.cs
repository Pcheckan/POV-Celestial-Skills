using System;
using UnityEngine;

namespace PoVCelestialSkills
{
    internal static class CelestialAtlas
    {
        internal enum Tile { Glow, Star, Dust, Custom }
        private const int AtlasColumns = 4;
        internal const float TileWidth = 1f / AtlasColumns;
        internal static readonly Vector2 GlowTileCenter = new Vector2(TileWidth * 0.5f, 0.5f);

        internal static Texture2D Create(Func<float, float, Color> customTile = null)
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
                    pixels[y * width + x] = White(halo);
                    pixels[y * width + x + size] = White(star);
                    float billows = Puff(px + 0.35f, py + 0.14f, 7f) * 0.61f +
                        Puff(px - 0.28f, py - 0.21f, 8f) * 0.57f +
                        Puff(px - 0.14f, py + 0.30f, 9f) * 0.36f;
                    float detail = 0.84f + 0.11f * Mathf.Sin(px * 31f + Mathf.Cos(py * 12f)) +
                        0.05f * Mathf.Cos(py * 43f + px * 14f);
                    pixels[y * width + x + 2 * size] = White(billows * edge * detail);
                    if (customTile != null)
                        pixels[y * width + x + (int)Tile.Custom * size] = customTile(px, py);
                }
            }
            var texture = new Texture2D(width, size, TextureFormat.RGBA32, false)
            {
                name = "Celestial Glow, Twinkle and Dust",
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

        private static Color White(float alpha)
        {
            return new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
        }
    }
}
