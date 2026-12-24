using System;
using System.Collections;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace PoVSpellCosmetics
{
    internal sealed class CometCosmetic : IGemCosmetic
    {
        private const string PatchId = "povspellcosmetics.comet";
        private const int MaxCasts = 4;
        private static readonly string[] Modes = { "Original", "Celestial" };
        private static CometCosmetic active;

        private readonly ConfigFile config;
        private readonly ConfigEntry<bool> celestial;
        private readonly ConfigEntry<bool> diagnostics;
        private readonly ManualLogSource log;
        private readonly Transform owner;
        private readonly Plugin host;
        private readonly CometVisual[] casts = new CometVisual[MaxCasts];
        private readonly Harmony harmony = new Harmony(PatchId);
        private MethodInfo visualFactory;
        private Material material;
        private Texture2D atlas;
        private bool unavailable;

        public string Name { get { return "Comet"; } }

        internal CometCosmetic(ConfigFile config, ConfigEntry<bool> diagnostics, ManualLogSource log,
            Transform owner, Assembly povAssembly)
        {
            this.config = config;
            this.diagnostics = diagnostics;
            this.log = log;
            this.owner = owner;
            host = owner.GetComponent<Plugin>();
            celestial = config.Bind(Name, "Celestial", true, "Replace the local player's Comet visuals with a falling star.");

            // PoV has no public VFX event. Match only the visual coroutine factory, never DropSpells.CometFall.
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            var looks = povAssembly.GetType("PassiveTree.Gems.DropLooks", false);
            var tone = povAssembly.GetType("PassiveTree.Gems.SpellLooks+Tone", false);
            if (looks != null && tone != null)
                visualFactory = looks.GetMethod("CometFall", flags, null,
                    new[] { typeof(Vector3), typeof(Vector3), typeof(float), typeof(float), tone, typeof(Player) }, null);
            if (visualFactory == null || visualFactory.ReturnType != typeof(IEnumerator))
            {
                Disable("PoV's Comet visual hook was not found.");
                return;
            }

            try
            {
                harmony.Patch(visualFactory, postfix: new HarmonyMethod(typeof(CometCosmetic), "ReplaceVisual"));
                active = this;
                if (diagnostics.Value)
                    log.LogInfo("Comet: hooked PoV's visual coroutine; damage and networking are untouched.");
            }
            catch (Exception error)
            {
                Disable("Could not hook Comet visuals: " + error.Message);
            }
        }

        private static void ReplaceVisual(Vector3 __0, Vector3 __1, float __2, float __3, Player __5,
            ref IEnumerator __result)
        {
            var module = active;
            if (module == null || module.unavailable || !module.host || !module.host.isActiveAndEnabled ||
                !module.celestial.Value ||
                !__5 || __5 != Player.m_localPlayer || __5.IsDead() || !ZNet.instance)
                return;

            try
            {
                if (module.StartVisual(__0, __1, __2, __3))
                    __result = Empty();
            }
            catch (Exception error)
            {
                module.Disable("Falling star could not start: " + error.Message);
            }
        }

        private static IEnumerator Empty()
        {
            yield break;
        }

        private bool StartVisual(Vector3 target, Vector3 side, float radius, float delay)
        {
            if (float.IsNaN(delay) || float.IsInfinity(delay) || delay <= 0f ||
                float.IsNaN(radius) || float.IsInfinity(radius) || radius <= 0f)
                return false;

            if (!material)
            {
                var shader = Shader.Find("Sprites/Default");
                if (!shader || !shader.isSupported)
                {
                    Disable("The celestial shader was unavailable.");
                    return false;
                }
                atlas = CometVisual.CreateAtlas();
                material = new Material(shader) { name = "Celestial Comet", mainTexture = atlas };
            }

            for (int i = 0; i < casts.Length; i++)
            {
                if (casts[i] == null)
                    casts[i] = new CometVisual(owner, material);
                if (casts[i].Playing)
                    continue;
                casts[i].Begin(target, side, radius, delay);
                if (diagnostics.Value)
                    log.LogInfo(string.Format("Comet: Celestial cast queued (radius {0:F2}m, visual delay {1:F2}s).",
                        radius, delay));
                return true;
            }
            // Under heavy trigger spam, let PoV render casts beyond the local pool budget.
            return false;
        }

        public void Scan(Player player) { }

        public void Animate(Player player)
        {
            var camera = GameCamera.instance;
            if (!camera)
                return;
            try
            {
                foreach (var cast in casts)
                {
                    if (cast != null && cast.Playing)
                        cast.Render(camera.transform, Time.time);
                }
            }
            catch (Exception error)
            {
                Disable("Falling star could not render: " + error.Message);
            }
        }

        public void Reset(string reason)
        {
            foreach (var cast in casts)
            {
                if (cast != null && cast.Playing)
                    cast.Stop();
            }
        }

        public void DrawSettings()
        {
            GUILayout.Label(Name);
            if (unavailable)
                GUILayout.Label("Celestial is unavailable. PoV's original effect is unchanged.");
            else
                celestial.Value = GUILayout.Toolbar(celestial.Value ? 1 : 0, Modes) == 1;
            GUILayout.Label("Applies to your next Comet cast.");
        }

        public void SaveSettings()
        {
            config.Save();
        }

        public void Dispose()
        {
            if (active == this)
            {
                active = null;
                harmony.Unpatch(visualFactory, HarmonyPatchType.Postfix, PatchId);
            }
            foreach (var cast in casts)
            {
                if (cast != null)
                    cast.Dispose();
            }
            UnityEngine.Object.Destroy(material);
            UnityEngine.Object.Destroy(atlas);
        }

        private void Disable(string message)
        {
            unavailable = true;
            Reset("Comet unavailable");
            log.LogWarning("Comet: " + message + " Using the original visuals.");
        }
    }
}
