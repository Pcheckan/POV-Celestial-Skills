using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace PoVCelestialSkills
{
    internal sealed class AnsweringHeatCosmetic : IGemCosmetic
    {
        // Small tolerance for floating-point precision, not an estimate of the ring's radius.
        private const float AnchorToleranceSquared = 0.01f * 0.01f;

        private const string ConfigSection = "Answering Heat";
        private const string RootName = "PT_RetortGround";
        private static readonly Vector3 Offset = Vector3.up * 0.05f;
        private static readonly string[] Modes = { "Original", "Celestial" };
        private readonly List<GameObject> roots = new List<GameObject>();
        private GameObject visualDriver;
        private readonly ConfigEntry<bool> celestial;
        private readonly ConfigEntry<int> groundOpacity;
        private readonly ConfigEntry<bool> diagnostics;
        private readonly ManualLogSource log;
        private readonly TerrainAura aura;
        private readonly AnsweringHeatState state;
        private readonly BurningVisuals burning;
        private readonly CelestialSwirls swirls;
        private bool showSwirls;
        private float activeRadius;
        private GameObject root;
        private VisualVisibility hidden;
        private bool observed;
        private string lastStatus;

        public string Name { get { return ConfigSection; } }
        private string Status { get; set; }
        private int? OpacityPreview { get; set; }
        private int GroundOpacity { get { return OpacityPreview ?? groundOpacity.Value; } }

        internal AnsweringHeatCosmetic(ConfigFile config, ConfigEntry<bool> diagnostics, ManualLogSource log,
            Transform owner, Assembly povAssembly)
        {
            celestial = config.Bind(ConfigSection, "Celestial", true,
                "Replace the local ring with a full-area celestial nebula.");
            groundOpacity = config.Bind(ConfigSection, "GroundOpacity", 80,
                new ConfigDescription("Celestial ground opacity in percent. Does not affect the character swirls.",
                    new AcceptableValueRange<int>(0, 100)));
            MigrateVisibility(config);
            this.diagnostics = diagnostics;
            this.log = log;
            state = new AnsweringHeatState(povAssembly, log);
            aura = new TerrainAura(owner, CelestialTexture.Create, 32, 0.34f);
            burning = new BurningVisuals(log);
            swirls = new CelestialSwirls(owner);
            Status = "Waiting for a local ring";
        }

        private void MigrateVisibility(ConfigFile config)
        {
            // Retire the old key without enabling a replacement for people who chose Hidden.
            bool saveOnChange = config.SaveOnConfigSet;
            config.SaveOnConfigSet = false;
            try
            {
                var legacy = config.Bind(ConfigSection, "Visible", true);
                if (!legacy.Value)
                    celestial.Value = false;
                config.Remove(legacy.Definition);
            }
            finally
            {
                config.SaveOnConfigSet = saveOnChange;
            }
            config.Save();
        }

        private static float RadiusFromRing(GameObject root)
        {
            var lampObject = root.transform.Find("Lamp");
            var lamp = lampObject ? lampObject.GetComponent<Light>() : null;
            return lamp ? Mathf.Max(0f, (lamp.range - 2f) / 1.6f) : 0f;
        }

        public void Scan(Player player)
        {
            ReleaseIfInactive();
            // PoV's rig lives in the driver's persistent scene, not necessarily the loader's scene.
            if (!visualDriver)
                visualDriver = GameObject.Find("/PT_RetortFx");
            try
            {
                if (visualDriver)
                    visualDriver.scene.GetRootGameObjects(roots);
                Observe(player);
            }
            finally
            {
                roots.Clear();
            }
        }

        private void Observe(Player localPlayer)
        {
            activeRadius = celestial.Value ? state.ActiveRadius() : 0f;
            string status;
            var candidate = FindLocalRoot(localPlayer, out status);
            if (activeRadius == 0f && !state.Available && candidate && celestial.Value)
                activeRadius = RadiusFromRing(candidate);

            bool replaceFlames = celestial.Value && activeRadius > 0f && swirls.Prepare();
            bool hasFlames = burning.Observe(localPlayer, replaceFlames);
            if (!showSwirls && replaceFlames && hasFlames && diagnostics.Value)
                log.LogInfo("Answering Heat: replacing local Burning flames with Celestial swirls.");
            showSwirls = replaceFlames && hasFlames;

            if (!visualDriver)
                status = "Waiting for PoV's ring visual driver";
            if (!candidate)
            {
                if (activeRadius > 0f)
                {
                    ReleaseOriginal(status);
                    Status = aura.Prepare() ? "Celestial field active" : "Celestial renderer unavailable";
                    return;
                }

                ReportStatus(status);
                return;
            }

            lastStatus = null;
            if (candidate != root)
            {
                ReleaseOriginal("visual root replaced");
                root = candidate;
            }
            Status = "Local ring detected";

            if (diagnostics.Value && !observed)
            {
                log.LogInfo(Name + " visual active: " + root.name + " #" + root.GetInstanceID());
                log.LogInfo(VisualDiagnostics.Describe(root));
                observed = true;
            }

            if (celestial.Value)
            {
                if (activeRadius > 0f && aura.Prepare())
                {
                    if (hidden == null)
                        hidden = new VisualVisibility(root);
                    return;
                }

                Status = activeRadius > 0f ? "Celestial unavailable; showing original" : "Answering Heat is not active";
            }

            aura.Hide();
            RestoreVisibility();
        }

        private void ReleaseIfInactive()
        {
            if (!ReferenceEquals(root, null) && (!root || !root.activeInHierarchy))
                ReleaseOriginal("visual pooled or destroyed");
        }

        public void Reset(string reason)
        {
            aura.Hide();
            swirls.Hide();
            showSwirls = false;
            burning.Restore();
            activeRadius = 0f;
            visualDriver = null;
            ReleaseOriginal(reason);
        }

        private void ReleaseOriginal(string reason)
        {
            RestoreVisibility();
            if (observed && diagnostics.Value)
                log.LogInfo(Name + " visual released: " + reason + ".");
            observed = false;
            root = null;
            Status = "Waiting for a local ring";
        }

        public void Animate(Player player)
        {
            ReleaseIfInactive();
            if (!celestial.Value)
            {
                RestoreVisibility();
                burning.Restore();
            }
            if (activeRadius > 0f && celestial.Value && aura.Prepare())
                aura.Render(player.transform.position + Offset, activeRadius, GroundOpacity / 100f, player.IsOnGround());
            else
                aura.Hide();

            if (showSwirls && celestial.Value)
                swirls.Render(player.transform.position);
            else
                swirls.Hide();
        }

        public void Dispose()
        {
            aura.Dispose();
            swirls.Dispose();
        }

        public void DrawSettings()
        {
            GUILayout.Label(Name);
            celestial.Value = GUILayout.Toolbar(celestial.Value ? 1 : 0, Modes, GUILayout.Height(28f)) == 1;

            GUILayout.Space(6f);
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && celestial.Value;
            GUILayout.Label("Ground opacity: " + GroundOpacity + "%");
            bool released = Event.current.rawType == EventType.MouseUp;
            int opacity = Mathf.RoundToInt(GUILayout.HorizontalSlider(GroundOpacity, 0f, 100f));
            if (opacity != GroundOpacity)
                OpacityPreview = opacity;
            if (released)
                SaveSettings();
            GUI.enabled = wasEnabled;
            GUILayout.Space(6f);
            GUILayout.Label(Status);
        }

        public void SaveSettings()
        {
            if (!OpacityPreview.HasValue)
                return;

            groundOpacity.Value = OpacityPreview.Value;
            OpacityPreview = null;
        }

        private void ReportStatus(string status)
        {
            aura.Hide();
            ReleaseOriginal(status);
            Status = status;
            if (!diagnostics.Value || status == lastStatus)
                return;

            log.LogInfo(Name + ": " + status + ".");
            lastStatus = status;
        }

        private GameObject FindLocalRoot(Player localPlayer, out string status)
        {
            Vector3 anchor = localPlayer.transform.position + Offset;
            GameObject match = null;
            bool foundActiveRoot = false;
            status = "Multiple possible ring owners";
            foreach (var candidate in roots)
            {
                if (!candidate.activeInHierarchy || candidate.name != RootName)
                    continue;

                foundActiveRoot = true;
                if ((candidate.transform.position - anchor).sqrMagnitude > AnchorToleranceSquared)
                    continue;

                if (match)
                    return null;
                match = candidate;
            }

            if (!match)
            {
                status = foundActiveRoot ? "Ring found, but not at the local player" :
                    "Waiting for an active ring";
                return null;
            }

            foreach (var player in Player.GetAllPlayers())
            {
                if (player && player != localPlayer &&
                    (player.transform.position + Offset - match.transform.position).sqrMagnitude <= AnchorToleranceSquared)
                    return null;
            }

            return match;
        }

        private void RestoreVisibility()
        {
            if (hidden == null)
                return;

            hidden.Restore();
            hidden = null;
        }
    }
}
