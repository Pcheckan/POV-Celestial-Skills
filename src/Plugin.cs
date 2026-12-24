using System;
using System.Collections;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using UnityEngine;

[assembly: System.Reflection.AssemblyVersion("0.9.20.0")]

namespace PoVCelestialSkills
{
    [BepInPlugin("povspellcosmetics", "POV-Celestial-Skills", "0.9.20")]
    [BepInDependency(PovPluginId, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.jotunn.jotunn", "2.30.2")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const string PovPluginId = "treextr.pathofvalheiman";
        private const float ScanInterval = 0.1f;

        private List<IGemCosmetic> effects = new List<IGemCosmetic>();
        private readonly HashSet<IGemCosmetic> failed = new HashSet<IGemCosmetic>();
        private Player lastPlayer;
        private float nextScan;
        private bool available;
        private Coroutine observation;
        private CosmeticsPanel panel;

        private void Awake()
        {
            var diagnostics = Config.Bind("Diagnostics", "LogEffects", true,
                "Log observed effect activation, object hierarchy, particles, materials, and cleanup.");
            var hotkey = Config.Bind("Interface", "Hotkey", KeyCode.F9,
                "Open or close the spell cosmetics panel while in a world.");
            var panelScale = Config.Bind("Interface", "Scale", 2f,
                new ConfigDescription("Spell cosmetics panel scale. The panel shrinks to fit small screens.",
                    new AcceptableValueRange<float>(1f, 3f)));
            PluginInfo pov;
            if (!Chainloader.PluginInfos.TryGetValue(PovPluginId, out pov))
            {
                Logger.LogInfo("Path of Valheiman is not installed; cosmetics are idle.");
                return;
            }

            effects = GemCatalog.Create(Config, diagnostics, Logger, transform, pov.Instance.GetType().Assembly);
            if (effects.Count == 0)
                return;

            panel = new CosmeticsPanel(hotkey, panelScale, effects);
            available = true;
            Logger.LogInfo("Registered " + effects.Count + " gem cosmetic module(s) for Path of Valheiman " + pov.Metadata.Version + ".");
        }

        private void OnEnable()
        {
            if (available)
                observation = StartCoroutine(ObserveAfterPoV());
        }

        private void Update()
        {
            if (panel != null)
                panel.Update(available && Player.m_localPlayer && !Player.m_localPlayer.IsDead() && ZNet.instance);
        }

        private void OnGUI()
        {
            if (panel != null)
                panel.Draw();
        }

        private IEnumerator ObserveAfterPoV()
        {
            // BepInEx plugins do not need to rely on script execution order to run after PoV's LateUpdate.
            var endOfFrame = new WaitForEndOfFrame();
            while (available)
            {
                yield return endOfFrame;
                ObserveFrame();
            }
        }

        private void ObserveFrame()
        {
            if (!available)
                return;

            var player = Player.m_localPlayer;
            if (!ReferenceEquals(player, lastPlayer))
            {
                ReleaseEffects("local player changed");
                lastPlayer = player;
                nextScan = 0f;
            }

            if (!player || player.IsDead() || !ZNet.instance)
            {
                ReleaseEffects("dead or out of world");
                nextScan = 0f;
                return;
            }

            float now = Time.realtimeSinceStartup;
            bool scan = now >= nextScan;
            if (scan)
                nextScan = now + ScanInterval;

            foreach (var effect in effects)
            {
                if (failed.Contains(effect))
                    continue;

                try
                {
                    if (scan)
                        effect.Scan(player);
                    effect.Animate(player);
                }
                catch (Exception error)
                {
                    failed.Add(effect);
                    Logger.LogError(effect.Name + " cosmetics disabled for this session: " + error);
                    ResetEffect(effect, "observation failed");
                }
            }
        }

        private void OnDisable()
        {
            if (panel != null)
                panel.Close();
            if (observation != null)
                StopCoroutine(observation);
            observation = null;
            ReleaseEffects("plugin disabled");
            lastPlayer = null;
            nextScan = 0f;
        }

        private void OnDestroy()
        {
            // Disable may be temporary: keep pooled visuals and registered hooks until teardown.
            foreach (var effect in effects)
                effect.Dispose();
        }

        private void ReleaseEffects(string reason)
        {
            foreach (var effect in effects)
            {
                if (!failed.Contains(effect))
                    ResetEffect(effect, reason);
            }
        }

        private void ResetEffect(IGemCosmetic effect, string reason)
        {
            try
            {
                effect.Reset(reason);
            }
            catch (Exception error)
            {
                failed.Add(effect);
                Logger.LogError(effect.Name + " cosmetics could not reset: " + error);
            }
        }
    }
}
