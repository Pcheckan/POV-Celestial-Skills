using System.Collections.Generic;
using BepInEx.Configuration;
using Jotunn.Managers;
using UnityEngine;

namespace PoVCelestialSkills
{
    internal sealed class CosmeticsPanel
    {
        private readonly ConfigEntry<KeyCode> hotkey;
        private readonly ConfigEntry<float> panelScale;
        private readonly IReadOnlyList<IGemCosmetic> effects;
        private readonly string[] names;
        private int selected;
        private bool open;

        internal CosmeticsPanel(ConfigEntry<KeyCode> hotkey, ConfigEntry<float> panelScale, IReadOnlyList<IGemCosmetic> effects)
        {
            this.hotkey = hotkey;
            this.panelScale = panelScale;
            this.effects = effects;
            names = new string[effects.Count];
            for (int i = 0; i < effects.Count; i++)
                names[i] = effects[i].Name;
        }

        internal void Update(bool inWorld)
        {
            if (!inWorld || Menu.IsVisible())
            {
                Close();
                return;
            }

            if (hotkey.Value == KeyCode.None || !ZInput.GetKeyDown(hotkey.Value, true))
                return;

            if (open)
            {
                Close();
                return;
            }

            if (global::Console.IsVisible() || TextInput.IsVisible() || (Chat.instance && Chat.instance.HasFocus()))
                return;

            GUIManager.BlockInput(true);
            open = true;
            ZCursor.LockState = CursorLockMode.None;
            ZCursor.Show();
        }

        internal void Draw()
        {
            if (!open)
                return;

            float scale = Mathf.Min(panelScale.Value,
                Mathf.Min((Screen.width - 32f) / 360f, (Screen.height - 32f) / 290f));
            var previousMatrix = GUI.matrix;
            GUI.matrix = previousMatrix * Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            try
            {
                DrawPanel(Screen.width / scale, Screen.height / scale);
            }
            finally
            {
                GUI.matrix = previousMatrix;
            }
        }

        private void DrawPanel(float viewportWidth, float viewportHeight)
        {
            float width = Mathf.Min(effects.Count > 4 ? 560f : 420f, viewportWidth - 32f);
            int columns = width < 500f && effects.Count > 4 ? 3 : effects.Count;
            float height = effects.Count > 1 ? 238f : 204f;
            if (columns < effects.Count)
                height += 26f;
            Rect bounds = new Rect((viewportWidth - width) * 0.5f,
                Mathf.Clamp(viewportHeight - height - 16f, 16f, 48f), width, height);
            GUI.Box(bounds, "Spell Cosmetics");
            GUILayout.BeginArea(new Rect(bounds.x + 16f, bounds.y + 28f, bounds.width - 32f, bounds.height - 34f));
            if (effects.Count > 1)
            {
                int choice = columns < effects.Count ? GUILayout.SelectionGrid(selected, names, columns) :
                    GUILayout.Toolbar(selected, names);
                if (choice != selected)
                {
                    effects[selected].SaveSettings();
                    selected = choice;
                }
            }
            effects[selected].DrawSettings();
            if (GUILayout.Button("Close (" + hotkey.Value + ")"))
                Close();
            GUILayout.EndArea();
        }

        internal void Close()
        {
            if (!open)
                return;

            open = false;
            effects[selected].SaveSettings();
            GUIManager.BlockInput(false);
        }
    }
}
