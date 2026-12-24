using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PoVCelestialSkills
{
    internal sealed class SkeletonCosmetic : IGemCosmetic
    {
        private const string SettingsSection = "Summoned Skeletons";
        private const int MaxSkins = 16;
        private const float RangeSquared = 45f * 45f;
        // Read-only PoV 7.6.6 ownership field, written by both stock and PoV staff routes.
        private const string KeeperKey = "pt_minion_keeper";
        private static readonly string[] Modes = { "Original", "Celestial" };
        private static readonly HashSet<string> Prefabs = new HashSet<string>(StringComparer.Ordinal)
        {
            "Skeleton_Friendly", "PT_BoneThrall", "PT_GraveThrall",
            "PT_BarrowThrall", "PT_FrostboneThrall", "PT_WarboneThrall"
        };
        private static readonly HashSet<string> BodyMaterials = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Skeleton", "SkeletonBig", "Skeleton_dark", "Skeleton_burned", "Skeleton_Meadows",
            "Skeleton_Swamps", "Skeleton_Mountains", "Skeleton_DeepNorth"
        };

        private readonly ConfigFile config;
        private readonly ConfigEntry<bool> celestial;
        private readonly ConfigEntry<bool> diagnostics;
        private readonly ManualLogSource log;
        private readonly Transform owner;
        private readonly List<SkeletonSkin> skins = new List<SkeletonSkin>(MaxSkins);
        private readonly HashSet<string> reported = new HashSet<string>();
        private readonly Dictionary<Material, Material> goldMaterials = new Dictionary<Material, Material>();
        private Material cloudMaterial;
        private Texture2D atlas;
        private bool triedCloud;
        private float nextScan;

        public string Name { get { return "Skeletons"; } }

        internal SkeletonCosmetic(ConfigFile config, ConfigEntry<bool> diagnostics, ManualLogSource log, Transform owner)
        {
            this.config = config;
            this.diagnostics = diagnostics;
            this.log = log;
            this.owner = owner;
            celestial = config.Bind(SettingsSection, "Celestial", false, "Give your summoned skeletons golden bones and astral stardust.");
        }

        public void Scan(Player player)
        {
            if (!celestial.Value || Time.unscaledTime < nextScan)
                return;
            nextScan = Time.unscaledTime + 0.35f;

            long playerId = player.GetPlayerID();
            if (playerId == 0)
                return;

            for (int i = skins.Count - 1; i >= 0; i--)
            {
                var skin = skins[i];
                if (!skin.Active || !IsOwnedNearby(skin.Character, player, playerId))
                    RemoveAt(i);
            }

            foreach (var character in Character.GetAllCharacters())
            {
                if (skins.Count >= MaxSkins)
                    break;
                if (!character || character.IsDead())
                    continue;

                string prefab = Utils.GetPrefabName(character.gameObject);
                if (!Prefabs.Contains(prefab) || !IsOwnedNearby(character, player, playerId) || IsSkinned(character))
                    continue;
                var visual = character.GetVisual();
                if (!visual)
                    continue;

                var skinForCharacter = new SkeletonSkin(character);
                skins.Add(skinForCharacter);
                foreach (var renderer in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    skinForCharacter.Apply(renderer, GoldMaterial);
                if (diagnostics.Value && reported.Add(prefab + (skinForCharacter.HasBody ? ":matched" : ":unknown")))
                {
                    if (skinForCharacter.HasBody)
                        log.LogInfo(Name + ": matched a locally owned " + prefab + " body.");
                    else
                        log.LogWarning(Name + ": no recognized body material for " + prefab + ". Leaving it original.\n" +
                            VisualDiagnostics.Describe(visual));
                }
                if (!skinForCharacter.HasBody)
                {
                    RemoveAt(skins.Count - 1);
                    continue;
                }

                EnsureCloudMaterial();
                if (cloudMaterial)
                    skinForCharacter.AddCloud(owner, cloudMaterial);
            }
        }

        private bool IsSkinned(Character character)
        {
            foreach (var skin in skins)
            {
                if (skin.Character == character)
                    return true;
            }
            return false;
        }

        private static bool IsOwnedNearby(Character character, Player player, long playerId)
        {
            if (!character || (character.transform.position - player.transform.position).sqrMagnitude > RangeSquared)
                return false;
            var view = character.GetComponent<ZNetView>();
            return view && view.IsValid() && view.GetZDO().GetLong(KeeperKey, 0L) == playerId;
        }

        private Material GoldMaterial(Material original)
        {
            if (!original)
                return null;
            // Match material slots, not every renderer under the skeleton: gear and eyes stay original.
            string name = original.name.Replace(" (Instance)", "");
            if (!BodyMaterials.Contains(name) || (!original.HasProperty("_Color") && !original.HasProperty("_BaseColor")))
                return null;
            Material gold;
            if (goldMaterials.TryGetValue(original, out gold))
                return gold;

            gold = new Material(original) { name = "Celestial Bones (" + name + ")" };
            goldMaterials.Add(original, gold);
            string tint = gold.HasProperty("_Color") ? "_Color" : "_BaseColor";
            gold.SetColor(tint, new Color(1f, 0.70f, 0.24f, original.GetColor(tint).a));
            if (gold.HasProperty("_Metallic"))
                gold.SetFloat("_Metallic", 0.38f);
            if (gold.HasProperty("_Glossiness"))
                gold.SetFloat("_Glossiness", 0.67f);
            if (gold.HasProperty("_EmissionColor"))
            {
                gold.EnableKeyword("_EMISSION");
                gold.SetColor("_EmissionColor", new Color(0.20f, 0.095f, 0.018f));
            }
            return gold;
        }

        private void EnsureCloudMaterial()
        {
            if (triedCloud)
                return;
            triedCloud = true;
            var shader = Shader.Find("Sprites/Default");
            if (!shader || !shader.isSupported)
            {
                log.LogWarning(Name + ": stardust shader unavailable; using the gold body material only.");
                return;
            }
            atlas = CelestialAtlas.Create();
            cloudMaterial = new Material(shader) { name = "Skeleton Astral Stardust", mainTexture = atlas };
        }

        public void Animate(Player player)
        {
            if (!celestial.Value)
            {
                Reset("Original selected");
                return;
            }

            var camera = GameCamera.instance;
            var view = camera ? camera.transform : null;
            if (view == null && skins.Count != 0)
            {
                var main = Camera.main;
                if (main)
                    view = main.transform;
            }
            for (int i = skins.Count - 1; i >= 0; i--)
            {
                var skin = skins[i];
                if (!skin.Active)
                    RemoveAt(i);
                else
                    skin.Render(view, Time.time);
            }
        }

        private void RemoveAt(int i)
        {
            skins[i].Dispose();
            skins.RemoveAt(i);
        }

        public void Reset(string reason)
        {
            for (int i = skins.Count - 1; i >= 0; i--)
                RemoveAt(i);
            nextScan = 0f;
        }

        public void DrawSettings()
        {
            GUILayout.Label(SettingsSection);
            celestial.Value = GUILayout.Toolbar(celestial.Value ? 1 : 0, Modes) == 1;
            GUILayout.Label("Applies to your nearby summoned melee, archer and mage skeletons.");
        }

        public void SaveSettings() { config.Save(); }

        public void Dispose()
        {
            Reset("plugin unloaded");
            foreach (var material in goldMaterials.Values)
                Object.Destroy(material);
            goldMaterials.Clear();
            Object.Destroy(cloudMaterial);
            Object.Destroy(atlas);
        }
    }
}
