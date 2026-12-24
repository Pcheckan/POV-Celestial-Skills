using System;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PoVCelestialSkills
{
    internal sealed class EikthyrsSparkCosmetic : IGemCosmetic
    {
        private const string PatchId = "povspellcosmetics.eikthyrsspark";
        private static readonly string[] Modes = { "Original", "Celestial" };
        private static EikthyrsSparkCosmetic active;
        [ThreadStatic] private static bool localCast;

        private readonly ConfigFile config;
        private readonly ConfigEntry<bool> celestial;
        private readonly ConfigEntry<bool> diagnostics;
        private readonly ManualLogSource log;
        private readonly Transform owner;
        private readonly Plugin host;
        private readonly Harmony harmony = new Harmony(PatchId);
        private readonly ConstellationStrike[] strikes = new ConstellationStrike[8];
        private MethodInfo cast;
        private MethodInfo show;
        private MethodInfo showArc;
        private PropertyInfo definition;
        private FieldInfo gemId;
        private int sparkFall;
        private int arcHit;
        private Material material;
        private Texture2D atlas;
        private bool unavailable;

        public string Name { get { return "Eikthyr's Spark"; } }

        internal EikthyrsSparkCosmetic(ConfigFile config, ConfigEntry<bool> diagnostics, ManualLogSource log,
            Transform owner, Assembly pov)
        {
            this.config = config;
            this.diagnostics = diagnostics;
            this.log = log;
            this.owner = owner;
            host = owner.GetComponent<Plugin>();
            celestial = config.Bind("Eikthyrs Spark", "Celestial", false, "Replace your opening strike and chain jumps with lightning constellations.");
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            var looks = pov.GetType("PassiveTree.Gems.SpellLooks", false);
            var look = pov.GetType("PassiveTree.Gems.SpellLooks+Look", false);
            var dropLooks = pov.GetType("PassiveTree.Gems.DropLooks", false);
            var dropLook = pov.GetType("PassiveTree.Gems.DropLooks+Look", false);
            var spells = pov.GetType("PassiveTree.Gems.SpellGems", false);
            var node = pov.GetType("PassiveTree.Gems.Node", false);
            var evt = pov.GetType("PassiveTree.Gems.GemEvent", false);
            if (spells != null && node != null && evt != null)
                cast = spells.GetMethod("RunCast", flags, null, new[] { node, evt, typeof(Player), typeof(bool) }, null);
            if (looks != null)
                show = looks.GetMethod("Show", flags, null, new[] { typeof(ZPackage) }, null);
            if (dropLooks != null)
                showArc = dropLooks.GetMethod("Show", flags, null, new[] { typeof(ZPackage) }, null);
            if (node != null)
                definition = node.GetProperty("Def", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (definition != null)
                gemId = definition.PropertyType.GetField("Id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (cast == null || show == null || show.ReturnType != typeof(void) ||
                look == null || !look.IsEnum || !Enum.IsDefined(look, "SparkFall") ||
                showArc == null || showArc.ReturnType != typeof(void) ||
                dropLook == null || !dropLook.IsEnum || !Enum.IsDefined(dropLook, "ArcHit") ||
                gemId == null || gemId.FieldType != typeof(string))
            {
                unavailable = true;
                log.LogWarning(Name + ": PoV's sky-strike visual path was not found; keeping Original.");
                return;
            }
            sparkFall = Convert.ToInt32(Enum.Parse(look, "SparkFall"));
            arcHit = Convert.ToInt32(Enum.Parse(dropLook, "ArcHit"));
            try
            {
                harmony.Patch(cast, prefix: new HarmonyMethod(typeof(EikthyrsSparkCosmetic), "EnterCast"),
                    finalizer: new HarmonyMethod(typeof(EikthyrsSparkCosmetic), "ExitCast"));
                harmony.Patch(show, prefix: new HarmonyMethod(typeof(EikthyrsSparkCosmetic), "ReplaceSkyStrike"));
                harmony.Patch(showArc, prefix: new HarmonyMethod(typeof(EikthyrsSparkCosmetic), "ReplaceChainJump"));
                active = this;
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                unavailable = true;
                log.LogWarning(Name + ": could not attach visual hook: " + error.Message);
            }
        }

        private static void EnterCast(object __0, Player __2, out bool __state)
        {
            __state = localCast;
            localCast = false;
            var module = active;
            if (module == null || !module.celestial.Value || module.unavailable || !__2 ||
                __2 != Player.m_localPlayer || __0 == null)
                return;
            try
            {
                var def = module.definition.GetValue(__0, null);
                localCast = def != null && (string)module.gemId.GetValue(def) == "storm-proc";
            }
            catch (Exception error)
            {
                module.unavailable = true;
                module.log.LogWarning(module.Name + ": could not identify the cast; keeping Original: " + error.Message);
            }
        }

        private static void ExitCast(bool __state)
        {
            localCast = __state;
        }

        private static bool ReplaceSkyStrike(ZPackage __0)
        {
            return ReplaceVisual(__0, false);
        }

        private static bool ReplaceChainJump(ZPackage __0)
        {
            return ReplaceVisual(__0, true);
        }

        private static bool ReplaceVisual(ZPackage package, bool chain)
        {
            var module = active;
            if (!localCast || module == null || module.unavailable || !module.celestial.Value || package == null ||
                !module.host || !module.host.isActiveAndEnabled || !ZNet.instance)
                return true;

            int cursor = package.GetPos();
            try
            {
                if (package.ReadInt() != (chain ? module.arcHit : module.sparkFall))
                    return true;
                Vector3 target = package.ReadVector3();
                package.ReadVector3(); // direction
                package.ReadSingle(); // scale
                package.ReadInt(); // tone
                package.ReadZDOID(); // target character, not caster
                package.ReadSingle(); // duration
                Vector3 source = package.ReadVector3();
                int hop = 0;
                if (chain)
                {
                    package.ReadSingle();
                    hop = package.ReadInt();
                }
                return !module.StartStrike(source, target, chain, hop);
            }
            catch (Exception error)
            {
                module.unavailable = true;
                module.Reset("visual hook failed");
                module.log.LogWarning(module.Name + ": using stock lightning: " + error.Message);
                return true;
            }
            finally
            {
                package.SetPos(cursor);
            }
        }

        private bool StartStrike(Vector3 source, Vector3 target, bool chain, int hop)
        {
            var camera = GameCamera.instance;
            float span = (source - target).sqrMagnitude;
            if (!camera || !(span > 0.01f) || float.IsInfinity(span))
                return false;
            if (!material)
            {
                var shader = Shader.Find("Sprites/Default");
                if (!shader || !shader.isSupported)
                {
                    unavailable = true;
                    log.LogWarning(Name + ": celestial shader unavailable; keeping Original.");
                    return false;
                }
                atlas = CelestialAtlas.Create();
                material = new Material(shader) { name = "Eikthyr Constellation", mainTexture = atlas };
            }
            for (int i = 0; i < strikes.Length; i++)
            {
                if (strikes[i] == null)
                    strikes[i] = new ConstellationStrike(owner, material);
                if (strikes[i].Playing)
                    continue;
                strikes[i].Begin(source, target, camera.transform, chain, hop);
                if (diagnostics.Value)
                    log.LogInfo(Name + (chain ? ": replaced local chain jump " + hop + "." : ": replaced the local opening sky strike."));
                return true;
            }
            return false;
        }

        public void Scan(Player player) { }

        public void Animate(Player player)
        {
            var camera = GameCamera.instance;
            if (!celestial.Value || !camera)
            {
                Reset("visual not selected");
                return;
            }
            foreach (var strike in strikes)
            {
                if (strike != null && strike.Playing)
                    strike.Render(camera.transform, Time.time);
            }
        }

        public void Reset(string reason)
        {
            foreach (var strike in strikes)
            {
                if (strike != null && strike.Playing)
                    strike.Stop();
            }
        }

        public void DrawSettings()
        {
            GUILayout.Label(Name);
            if (unavailable)
                GUILayout.Label("Celestial unavailable; stock visuals are unchanged.");
            else
                celestial.Value = GUILayout.Toolbar(celestial.Value ? 1 : 0, Modes) == 1;
        }

        public void SaveSettings() { config.Save(); }

        public void Dispose()
        {
            if (active == this)
            {
                active = null;
                harmony.UnpatchSelf();
            }
            foreach (var strike in strikes)
            {
                if (strike != null)
                    strike.Dispose();
            }
            Object.Destroy(material);
            Object.Destroy(atlas);
        }
    }
}
