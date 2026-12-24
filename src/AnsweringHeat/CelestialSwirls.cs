using UnityEngine;
using UnityEngine.Rendering;

namespace PoVCelestialSkills
{
    internal sealed class CelestialSwirls
    {
        private const int Steps = 32;
        private const int Row = 3;
        private const int Strand = (Steps + 1) * Row;
        private static readonly Color[] Tints =
        {
            new Color(0.62f, 0.25f, 1f), new Color(0.83f, 0.49f, 1f), new Color(1f, 0.77f, 0.36f)
        };
        private readonly Transform owner;
        private readonly Vector3[] centers = new Vector3[Steps + 1];
        private readonly Vector3[] vertices = new Vector3[Strand * Tints.Length];
        private readonly Color32[] colors = new Color32[Strand * Tints.Length];
        private GameObject visual;
        private Mesh mesh;
        private Material material;

        internal CelestialSwirls(Transform owner)
        {
            this.owner = owner;
        }

        internal bool Prepare()
        {
            if (visual)
                return true;

            var shader = Shader.Find("Sprites/Default");
            if (!shader || !shader.isSupported)
                return false;

            visual = new GameObject("Celestial Character Swirls");
            visual.SetActive(false);
            visual.transform.SetParent(owner, false);
            mesh = new Mesh { name = "Celestial Swirl Ribbons", vertices = vertices, uv = new Vector2[vertices.Length] };
            mesh.MarkDynamic();
            var indices = new int[Tints.Length * Steps * 12];
            int index = 0;
            for (int strand = 0; strand < Tints.Length; strand++)
            {
                for (int step = 0; step < Steps; step++)
                {
                    for (int edge = 0; edge < Row - 1; edge++)
                    {
                        int a = strand * Strand + step * Row + edge;
                        indices[index++] = a;
                        indices[index++] = a + Row;
                        indices[index++] = a + 1;
                        indices[index++] = a + 1;
                        indices[index++] = a + Row;
                        indices[index++] = a + Row + 1;
                    }
                }
            }
            mesh.triangles = indices;
            // The animation stays within this volume; no per-frame bounds recalculation.
            mesh.bounds = new Bounds(Vector3.up, new Vector3(2f, 2.5f, 2f));
            material = new Material(shader) { name = "Celestial Swirl Light", mainTexture = Texture2D.whiteTexture };
            visual.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = visual.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return true;
        }

        internal void Render(Vector3 origin)
        {
            float time = Time.time;
            var camera = GameCamera.instance;
            Vector3 view = camera ? camera.transform.position - origin : Vector3.back;
            visual.transform.position = origin;

            for (int strand = 0; strand < Tints.Length; strand++)
            {
                // Stagger the purple ribbons and let the finer gold strand trace their edges.
                float phase = time * 1.9f + (strand == 1 ? Mathf.PI : strand * 0.24f);
                for (int step = 0; step <= Steps; step++)
                {
                    float height = (float)step / Steps;
                    float angle = height * 11.4f - phase;
                    float radius = Mathf.Lerp(0.40f, 0.24f, height) + 0.075f * Mathf.Sin(height * 7f + phase);
                    centers[step] = new Vector3(Mathf.Cos(angle) * radius, 0.08f + 1.84f * height, Mathf.Sin(angle) * radius);
                }

                for (int step = 0; step <= Steps; step++)
                {
                    float height = (float)step / Steps;
                    Vector3 tangent = centers[Mathf.Min(step + 1, Steps)] - centers[Mathf.Max(step - 1, 0)];
                    Vector3 side = Vector3.Cross(tangent, view - centers[step]).normalized;
                    float taper = Mathf.Sin(Mathf.PI * height);
                    float streak = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(height * 24f - time * 7f + strand), 3f);
                    float width = (strand == 2 ? 0.018f : 0.057f) * (0.55f + taper * 0.45f);
                    int vertex = strand * Strand + step * Row;
                    vertices[vertex] = centers[step] - side * width;
                    vertices[vertex + 1] = centers[step];
                    vertices[vertex + 2] = centers[step] + side * width;
                    var color = Color.Lerp(Tints[strand], Color.white, streak * 0.28f);
                    color.a = Mathf.Clamp01(taper * (0.25f + streak * 0.6f));
                    colors[vertex + 1] = color;
                    color.a = 0f;
                    colors[vertex] = color;
                    colors[vertex + 2] = color;
                }
            }

            mesh.vertices = vertices;
            mesh.colors32 = colors;
            if (!visual.activeSelf)
                visual.SetActive(true);
        }

        internal void Hide()
        {
            if (visual && visual.activeSelf)
                visual.SetActive(false);
        }

        internal void Dispose()
        {
            Hide();
            Object.Destroy(visual);
            Object.Destroy(mesh);
            Object.Destroy(material);
            visual = null;
        }
    }
}
