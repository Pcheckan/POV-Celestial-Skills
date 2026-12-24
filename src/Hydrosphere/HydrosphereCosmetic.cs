using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PoVCelestialSkills
{
    internal sealed class HydrosphereCosmetic : IGemCosmetic
    {
        private const string PatchId = "povspellcosmetics.hydrosphere";
        private const int MaxSpheres = 6;
        private static readonly string[] Modes = { "Original", "Celestial" };
        private static HydrosphereCosmetic active;
        private readonly Harmony harmony = new Harmony(PatchId);
        private readonly ConfigFile config;
        private readonly ConfigEntry<bool> enabled;
        private readonly ConfigEntry<bool> diagnostics;
        private readonly ManualLogSource log;
        private readonly Transform host;
        private readonly List<Sphere> spheres = new List<Sphere>(MaxSpheres);
        private MethodInfo bodyHook;
        private Type sphereType;
        private FieldInfo ownerField;
        private Material material;
        private Material horizonMaterial;
        private Mesh horizonMesh;
        private Texture2D atlas;
        private bool unavailable;

        private sealed class Sphere
        {
            internal GameObject Root;
            internal float Radius;
            internal BlackHoleVisual Visual;
            internal VisualVisibility Stock;

            internal void Restore()
            {
                if (Stock != null)
                    Stock.Restore();
                Stock = null;
                if (Visual != null)
                    Visual.Dispose();
                Visual = null;
            }
        }

        public string Name { get { return "Hydrosphere"; } }

        internal HydrosphereCosmetic(ConfigFile config, ConfigEntry<bool> diagnostics, ManualLogSource log,
            Transform host, Assembly povAssembly)
        {
            this.config = config;
            this.diagnostics = diagnostics;
            this.log = log;
            this.host = host;
            enabled = config.Bind(Name, "Celestial", false, "Replace your Hydrosphere's water body with an animated black hole.");

            const BindingFlags methods = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            var looks = povAssembly.GetType("PassiveTree.Gems.NewLooks", false);
            var tone = povAssembly.GetType("PassiveTree.Gems.SpellLooks+Tone", false);
            sphereType = povAssembly.GetType("PassiveTree.Gems.NewSpells+Sphere", false);
            if (sphereType != null && typeof(Component).IsAssignableFrom(sphereType))
                ownerField = sphereType.GetField("Owner", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (looks != null && tone != null)
                bodyHook = looks.GetMethod("Body", methods, null,
                    new[] { typeof(GameObject), typeof(float), typeof(float), tone }, null);
            if (bodyHook == null || bodyHook.ReturnType != typeof(void) || ownerField == null ||
                ownerField.FieldType != typeof(Character))
            {
                unavailable = true;
                log.LogWarning("Hydrosphere: PoV visual body signature not found; leaving stock visuals alone.");
                return;
            }
            try
            {
                harmony.Patch(bodyHook, postfix: new HarmonyMethod(typeof(HydrosphereCosmetic), "ObserveBody"));
                active = this;
            }
            catch (Exception error)
            {
                unavailable = true;
                log.LogWarning("Hydrosphere: could not observe the stock body: " + error.Message);
            }
        }

        // Only observe the existing client-side body. PoV continues to create, move and remove its own sphere.
        private static void ObserveBody(GameObject __0, float __1)
        {
            var module = active;
            if (module == null || !module.host || !module.host.gameObject.activeInHierarchy || !__0 ||
                !Player.m_localPlayer || Player.m_localPlayer.IsDead() || !ZNet.instance ||
                !(__1 > 0f) || float.IsInfinity(__1) || module.spheres.Count >= MaxSpheres)
                return;

            try
            {
                var sphere = __0.GetComponent(module.sphereType);
                if (sphere && (Character)module.ownerField.GetValue(sphere) == Player.m_localPlayer)
                    module.spheres.Add(new Sphere { Root = __0, Radius = __1 });
            }
            catch (Exception error)
            {
                module.log.LogWarning("Hydrosphere: could not match the local sphere: " + error.Message);
            }
        }

        public void Scan(Player player) { }

        public void Animate(Player player)
        {
            var camera = GameCamera.instance;
            for (int i = spheres.Count - 1; i >= 0; i--)
            {
                var sphere = spheres[i];
                if (!sphere.Root)
                {
                    sphere.Restore();
                    spheres.RemoveAt(i);
                    continue;
                }
                if (!enabled.Value || unavailable || !camera || !sphere.Root.activeInHierarchy)
                {
                    if (sphere.Visual != null)
                        sphere.Restore();
                    continue;
                }
                if (sphere.Visual == null)
                {
                    if (!Prepare())
                        continue;
                    sphere.Visual = new BlackHoleVisual(host, material, horizonMaterial, horizonMesh, sphere.Root.GetInstanceID());
                    sphere.Stock = new VisualVisibility(sphere.Root);
                    if (diagnostics.Value)
                        log.LogInfo(string.Format("Hydrosphere: local black hole attached (PoV radius {0:F2} m).", sphere.Radius));
                }
                sphere.Visual.Render(sphere.Root.transform.position, sphere.Radius, camera.transform, Time.time);
            }
        }

        private bool Prepare()
        {
            if (material)
                return true;
            var shader = Shader.Find("Sprites/Default");
            if (!shader || !shader.isSupported)
            {
                unavailable = true;
                log.LogWarning("Hydrosphere: Sprites/Default unavailable; leaving stock visuals alone.");
                return false;
            }
            atlas = CelestialAtlas.Create(BlackHoleVisual.AccretionGrain);
            material = new Material(shader) { name = "Hydrosphere Accretion", mainTexture = atlas };
            horizonMaterial = new Material(shader)
            {
                name = "Hydrosphere Horizon",
                mainTexture = Texture2D.whiteTexture,
                color = Color.black,
                renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 1
            };
            horizonMesh = BlackHoleVisual.CreateHorizon();
            if (diagnostics.Value)
                log.LogInfo("Hydrosphere: using Sprites/Default and geometric horizon masking.");
            return true;
        }

        public void Reset(string reason)
        {
            foreach (var sphere in spheres)
                sphere.Restore();
            spheres.Clear();
        }

        public void DrawSettings()
        {
            GUILayout.Label(Name);
            if (unavailable)
                GUILayout.Label("Celestial unavailable; stock visuals are unchanged.");
            else
                enabled.Value = GUILayout.Toolbar(enabled.Value ? 1 : 0, Modes) == 1;
        }

        public void SaveSettings() { config.Save(); }

        public void Dispose()
        {
            if (active == this)
            {
                active = null;
                harmony.Unpatch(bodyHook, HarmonyPatchType.Postfix, PatchId);
            }
            Reset("plugin unloaded");
            Object.Destroy(material);
            Object.Destroy(horizonMaterial);
            Object.Destroy(horizonMesh);
            Object.Destroy(atlas);
        }
    }
}
