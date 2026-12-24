using System.Collections.Generic;
using BepInEx.Configuration;
using Jotunn.Managers;
using UnityEngine;

namespace PoVSpellCosmetics
{
    internal sealed class CosmeticsPanel
    {
        private readonly ConfigEntry<KeyCode> hotkey;
        private readonly IReadOnlyList<IGemCosmetic> effects;
        private readonly string[] names;
        private int selected;
        private bool open;

        internal CosmeticsPanel(ConfigEntry<KeyCode> hotkey, IReadOnlyList<IGemCosmetic> effects)
        {
            this.hotkey = hotkey;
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

            float width = Mathf.Min(420f, Screen.width - 32f);
            float height = effects.Count > 1 ? 238f : 204f;
            Rect bounds = new Rect((Screen.width - width) * 0.5f, 48f, width, height);
            GUI.Box(bounds, "Spell Cosmetics");
            GUILayout.BeginArea(new Rect(bounds.x + 16f, bounds.y + 28f, bounds.width - 32f, bounds.height - 34f));
            if (effects.Count > 1)
            {
                int choice = GUILayout.Toolbar(selected, names);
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
