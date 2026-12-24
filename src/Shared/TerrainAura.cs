using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PoVCelestialSkills
{
    internal sealed class TerrainAura
    {
        private readonly int grid;
        private readonly int row;
        private readonly Func<Texture2D> createTexture;
        private readonly float rotationSpeed;
        private readonly Transform owner;
        private readonly Vector3[] vertices;
        private readonly Vector2[] uv;
        private readonly Color32[] coverage;
        private readonly int groundMask = LayerMask.GetMask("terrain", "piece", "static_solid", "Default");
        private readonly int terrainMask = LayerMask.GetMask("terrain");
        private GameObject surface;
        private Mesh mesh;
        private Material material;
        private Texture2D texture;
        private Vector3 lastSample;
        private float lastRadius;
        private float lastOpacity = -1f;
        private float nextSample;

        internal TerrainAura(Transform owner, Func<Texture2D> createTexture, int grid, float rotationSpeed)
        {
            this.owner = owner;
            this.createTexture = createTexture;
            this.grid = grid;
            this.rotationSpeed = rotationSpeed;
            row = grid + 1;
            vertices = new Vector3[row * row];
            uv = new Vector2[row * row];
            coverage = new Color32[row * row];
        }

        internal bool Prepare()
        {
            return surface || CreateSurface();
        }

        internal void Render(Vector3 center, float radius, float opacity, bool grounded)
        {
            if (opacity <= 0f)
            {
                Hide();
                return;
            }

            float now = Time.time;
            if (opacity != lastOpacity)
            {
                lastOpacity = opacity;
                material.color = new Color(1f, 1f, 1f, opacity);
            }

            float dx = center.x - lastSample.x;
            float dz = center.z - lastSample.z;
            bool movedHorizontally = dx * dx + dz * dz > 0.08f * 0.08f;
            bool movedOnGround = grounded && Mathf.Abs(center.y - lastSample.y) > 0.08f;
            if (lastRadius == 0f || Mathf.Abs(radius - lastRadius) > 0.01f ||
                ((movedHorizontally || movedOnGround) && now >= nextSample))
            {
                lastSample = GroundCenter(center, grounded);
                SampleSurface(lastSample, radius);
                surface.transform.position = lastSample;
                lastRadius = radius;
                nextSample = now + 0.06f;
            }
            float angle = now * rotationSpeed;
            float sin = Mathf.Sin(angle);
            float cos = Mathf.Cos(angle);
            for (int i = 0; i < uv.Length; i++)
            {
                float x = (float)(i % row) / grid - 0.5f;
                float y = (float)(i / row) / grid - 0.5f;
                uv[i] = new Vector2(0.5f + x * cos - y * sin, 0.5f + x * sin + y * cos);
            }
            mesh.uv = uv;
            if (!surface.activeSelf)
                surface.SetActive(true);
        }

        private Vector3 GroundCenter(Vector3 playerCenter, bool grounded)
        {
            if (grounded)
                return playerCenter;

            // Use a longer probe just at the center when moving in the air. The full grid
            // still samples near the terrain with the same short rays and the same cadence.
            RaycastHit hit;
            if (Physics.Raycast(playerCenter + Vector3.up * 0.1f, Vector3.down, out hit, 12f,
                groundMask, QueryTriggerInteraction.Ignore))
                playerCenter.y = hit.point.y + 0.05f;
            else if (lastRadius > 0f)
                playerCenter.y = lastSample.y;

            return playerCenter;
        }

        private bool CreateSurface()
        {
            // Alpha blending matters: an additive flame shader cannot render dark nebula lanes.
            var shader = Shader.Find("Sprites/Default");
            if (!shader || !shader.isSupported)
                return false;

            surface = new GameObject("POV-Celestial-Skills Celestial Aura");
            surface.SetActive(false);
            surface.transform.SetParent(owner, false);
            mesh = new Mesh { name = "Celestial Ground" };
            mesh.MarkDynamic();
            mesh.vertices = vertices;

            var indices = new int[grid * grid * 6];
            int index = 0;
            for (int y = 0; y < grid; y++)
            {
                for (int x = 0; x < grid; x++)
                {
                    int corner = y * row + x;
                    indices[index++] = corner;
                    indices[index++] = corner + row;
                    indices[index++] = corner + 1;
                    indices[index++] = corner + 1;
                    indices[index++] = corner + row;
                    indices[index++] = corner + row + 1;
                }
            }
            mesh.triangles = indices;

            texture = createTexture();
            material = new Material(shader) { name = "Celestial Nebula", mainTexture = texture };
            material.renderQueue = (int)RenderQueue.Transparent;
            surface.AddComponent<MeshFilter>().sharedMesh = mesh;
            var groundRenderer = surface.AddComponent<MeshRenderer>();
            groundRenderer.sharedMaterial = material;
            groundRenderer.shadowCastingMode = ShadowCastingMode.Off;
            groundRenderer.receiveShadows = false;
            lastOpacity = -1f;
            return true;
        }

        private void SampleSurface(Vector3 center, float radius)
        {
            // Slight padding keeps the soft outside edge within the tessellated surface.
            float extent = radius * 1.04f;
            var heightmap = Heightmap.FindHeightmap(center);
            for (int i = 0; i < vertices.Length; i++)
            {
                float x = 2f * (i % row) / grid - 1f;
                float z = 2f * (i / row) / grid - 1f;
                var offset = new Vector3(x * extent, 0f, z * extent);
                RaycastHit hit;
                bool hasGround = SampleGround(center + offset, heightmap, out hit);
                // On slopes, add a little clearance for changes in pitch between neighboring samples.
                float clearance = hasGround ? 0.17f + (1f - Mathf.Clamp01(hit.normal.y)) * 0.20f : 0f;
                offset.y = hasGround ? hit.point.y - center.y + clearance : 0f;
                vertices[i] = offset;
                coverage[i] = new Color32(255, 255, 255, hasGround ? (byte)255 : (byte)0);
            }
            mesh.vertices = vertices;
            mesh.colors32 = coverage;
            mesh.RecalculateBounds();
        }

        private bool SampleGround(Vector3 point, Heightmap heightmap, out RaycastHit hit)
        {
            float terrainHeight;
            bool hasHeight = (heightmap && heightmap.GetWorldHeight(point, out terrainHeight)) ||
                Heightmap.GetHeight(point, out terrainHeight);
            // A ray fired from the bottom of a hollow starts below the rim. For columns
            // outside the local height band, start above the terrain itself and ignore roofs.
            if (hasHeight && (terrainHeight > point.y + 0.45f || terrainHeight < point.y - 1.8f))
                return TraceTerrain(point, terrainHeight, out hit);

            if (Physics.Raycast(point + Vector3.up * 0.9f, Vector3.down, out hit, 3.2f,
                groundMask, QueryTriggerInteraction.Ignore))
                return true;

            return hasHeight && TraceTerrain(point, terrainHeight, out hit);
        }

        private bool TraceTerrain(Vector3 point, float terrainHeight, out RaycastHit hit)
        {
            point.y = terrainHeight + 8f;
            return Physics.Raycast(point, Vector3.down, out hit, 16f, terrainMask, QueryTriggerInteraction.Ignore);
        }

        internal void Hide()
        {
            if (surface && surface.activeSelf)
                surface.SetActive(false);
            lastRadius = 0f;
        }

        internal void Dispose()
        {
            Hide();
            Object.Destroy(surface);
            Object.Destroy(mesh);
            Object.Destroy(material);
            Object.Destroy(texture);
            surface = null;
        }
    }
}
