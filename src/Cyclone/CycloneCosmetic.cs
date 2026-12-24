using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace PoVCelestialSkills
{
    internal sealed class CycloneCosmetic : IGemCosmetic
    {
        // Read the same visual state PoV 7.6.6 publishes for its own Cyclone animation.
        private const string SpinKey = "pt.cyclone";
        private const string ReachKey = "pt.cyclone.reach";
        private const float LoopStart = 0.44f;
        private static readonly int SpinAnimation = Animator.StringToHash("atgeir_secondary");
        private static readonly string[] Modes = { "Original", "Celestial" };

        private readonly ConfigFile config;
        private readonly ConfigEntry<bool> celestial;
        private readonly ConfigEntry<bool> diagnostics;
        private readonly ManualLogSource log;
        private readonly TerrainAura aura;
        private Player observedPlayer;
        private ZNetView view;
        private Animator animator;
        private bool showing;
        private bool unavailable;

        public string Name { get { return "Cyclone"; } }

        internal CycloneCosmetic(ConfigFile config, ConfigEntry<bool> diagnostics, ManualLogSource log, Transform owner)
        {
            this.config = config;
            this.diagnostics = diagnostics;
            this.log = log;
            celestial = config.Bind(Name, "Celestial", false, "Show the celestial ground effect only during your live Cyclone spin.");
            aura = new TerrainAura(owner, CycloneTexture.Create, 20, 0.95f);
        }

        public void Scan(Player player) { }

        public void Animate(Player player)
        {
            if (!celestial.Value || unavailable)
            {
                Stop();
                return;
            }
            if (observedPlayer != player)
            {
                observedPlayer = player;
                view = player.GetComponent<ZNetView>();
                animator = player.GetComponentInChildren<Animator>();
            }

            float reach = SpinReach(player);
            if (reach <= 0f)
            {
                Stop();
                return;
            }
            if (!aura.Prepare())
            {
                unavailable = true;
                log.LogWarning("Cyclone: celestial shader unavailable; leaving stock visuals unchanged.");
                return;
            }
            aura.Render(player.transform.position + Vector3.up * 0.1f, reach, 1f, player.IsOnGround());
            if (!showing && diagnostics.Value)
                log.LogInfo(string.Format("Cyclone: live spin detected (visual radius {0:F2} m).", reach));
            showing = true;
        }

        private float SpinReach(Player player)
        {
            if (!view || !view.IsValid() || !animator || !player.InAttack() || player.IsStaggering())
                return 0f;

            var data = view.GetZDO();
            if (data == null || !data.GetBool(SpinKey, false) || animator.IsInTransition(0))
                return 0f;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.shortNameHash != SpinAnimation || state.normalizedTime < LoopStart)
                return 0f;

            float reach = data.GetFloat(ReachKey, 0f);
            return reach > 0f && !float.IsInfinity(reach) ? reach : 0f;
        }

        private void Stop()
        {
            if (!showing)
                return;
            aura.Hide();
            showing = false;
        }

        public void Reset(string reason)
        {
            Stop();
            observedPlayer = null;
            view = null;
            animator = null;
        }

        public void DrawSettings()
        {
            GUILayout.Label(Name);
            if (unavailable)
                GUILayout.Label("Celestial unavailable; stock visuals are unchanged.");
            else
                celestial.Value = GUILayout.Toolbar(celestial.Value ? 1 : 0, Modes) == 1;
            GUILayout.Label("Celestial appears only during your active spin.");
        }

        public void SaveSettings() { config.Save(); }
        public void Dispose() { aura.Dispose(); }
    }
}
