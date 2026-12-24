using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace PoVCelestialSkills
{
    internal sealed class CometCrater : IDisposable
    {
        private const int Segments = 40;
        private static readonly int Tint = Shader.PropertyToID("_Color");
        private static readonly int BuildingMask = LayerMask.GetMask("piece", "static_solid");
        private static readonly float[] Bands = { 0f, 0.42f, 0.73f, 0.89f, 0.96f, 1f };
        private static readonly Color[] BandColors =
        {
            new Color(0.20f, 0.085f, 0.50f, 0.60f),
            new Color(0.085f, 0.026f, 0.22f, 0.55f),
            new Color(0.15f, 0.045f, 0.36f, 0.39f),
            new Color(0.34f, 0.13f, 0.74f, 0.76f),
            new Color(0.58f, 0.32f, 0.85f, 0.52f),
            new Color(0.34f, 0.14f, 0.68f, 0f)
        };

        private readonly GameObject visual;
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        private readonly Vector3[] vertices = new Vector3[1 + Segments * (Bands.Length - 1)];
        private readonly Color32[] colors;

        internal CometCrater(Transform parent, Material material)
        {
            visual = new GameObject("Celestial Comet Crater");
            visual.transform.SetParent(parent, false);
            visual.SetActive(false);
            mesh = new Mesh { name = "Celestial Comet Crater Bands", vertices = vertices };
            mesh.MarkDynamic();
            colors = new Color32[vertices.Length];
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < uv.Length; i++)
                uv[i] = CelestialAtlas.GlowTileCenter;
            mesh.uv = uv;
            var triangles = new int[Segments * (3 + (Bands.Length - 2) * 6)];
            int next = 0;
            for (int segment = 0; segment < Segments; segment++)
            {
                int following = (segment + 1) % Segments;
                triangles[next++] = 0;
                triangles[next++] = Index(1, following);
                triangles[next++] = Index(1, segment);
                for (int band = 2; band < Bands.Length; band++)
                {
                    int a = Index(band - 1, segment);
                    int b = Index(band - 1, following);
                    int c = Index(band, segment);
                    int d = Index(band, following);
                    triangles[next++] = a;
                    triangles[next++] = b;
                    triangles[next++] = c;
                    triangles[next++] = b;
                    triangles[next++] = d;
                    triangles[next++] = c;
                }
            }
            mesh.triangles = triangles;
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        internal void Project(float radius)
        {
            Vector3 center = visual.transform.position;
            var terrain = Heightmap.FindHeightmap(center);
            PlaceVertex(0, Vector3.zero, center, terrain, BandColors[0], 1f);
            for (int segment = 0; segment < Segments; segment++)
            {
                float angle = segment * (2f * Mathf.PI / Segments);
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float variation = 0.79f + 0.15f * Mathf.Sin(angle * 5f) + 0.06f * Mathf.Cos(angle * 13f);
                for (int band = 1; band < Bands.Length; band++)
                {
                    Vector3 point = radial * (radius * Bands[band]);
                    PlaceVertex(Index(band, segment), point, center, terrain, BandColors[band], variation);
                }
            }
            mesh.vertices = vertices;
            mesh.colors32 = colors;
            mesh.RecalculateBounds();
            visual.SetActive(true);
        }

        private void PlaceVertex(int index, Vector3 offset, Vector3 center, Heightmap terrain, Color color,
            float opacity)
        {
            Vector3 position = center + offset;
            float height;
            bool hasTerrain = (terrain && terrain.GetWorldHeight(position, out height)) ||
                Heightmap.GetHeight(position, out height);

            // Floors and solid objects near the actual impact level take precedence over buried terrain.
            RaycastHit hit;
            bool hasSurface = Physics.Raycast(position + Vector3.up * 0.8f, Vector3.down, out hit,
                2.8f, BuildingMask, QueryTriggerInteraction.Ignore);
            if (hasSurface && (!hasTerrain || hit.point.y >= height))
                height = hit.point.y;
            else if (!hasTerrain)
                height = center.y - 0.24f;

            offset.y = height - center.y + 0.18f;
            vertices[index] = offset;
            color.a *= opacity;
            colors[index] = color;
        }

        internal void Fade(float progress)
        {
            Color color = Color.white;
            color.a = (1f - progress) * (1f - progress);
            properties.SetColor(Tint, color);
            renderer.SetPropertyBlock(properties);
        }

        internal void Hide()
        {
            visual.SetActive(false);
        }

        private static int Index(int band, int segment)
        {
            return 1 + (band - 1) * Segments + segment;
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(visual);
            UnityEngine.Object.Destroy(mesh);
        }
    }
}
