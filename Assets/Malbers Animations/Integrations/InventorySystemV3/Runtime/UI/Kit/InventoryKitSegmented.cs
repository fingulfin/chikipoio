using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>A two-to-four option switch, such as 1 / Half / All. The chosen option lifts with a gold underline.</summary>
    [InventoryDescription("Segmented control: option buttons with underlines", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryKitSegmented : MonoBehaviour, IInventoryThemeable
    {
        public List<InventoryKitButton> options = new List<InventoryKitButton>();
        public List<Image> underlines = new List<Image>();
        public InventoryUITheme theme;

        public int Selected { get; private set; }
        public event Action<int> Changed;

        private void Awake()
        {
            for (int i = 0; i < options.Count; i++)
            {
                int index = i;
                if (options[i] != null && options[i].button != null) options[i].button.onClick.AddListener(() => Select(index));
            }
            Refresh();
        }

        /// <summary>Takes a new theme. Option colours follow through their theme roles.</summary>
        public void ApplyTheme(InventoryUITheme value) => theme = value;

        public void Select(int index)
        {
            index = Mathf.Clamp(index, 0, Mathf.Max(0, options.Count - 1));
            bool changed = index != Selected;
            Selected = index;
            Refresh();
            if (changed) Changed?.Invoke(index);
        }

        /// <summary>Moves the choice by <paramref name="step"/> without wrapping (LT and RT).</summary>
        public void Step(int step) => Select(Selected + step);

        public void Refresh()
        {
            for (int i = 0; i < options.Count; i++)
            {
                InventoryKitButton option = options[i];
                if (option == null) continue;
                bool on = i == Selected;
                if (option.background != null) InventoryUIKit.SetColor(option.background, on ? P.Lift(theme) : P.Slate(theme));
                if (option.label != null) InventoryUIKit.SetColor(option.label, on ? P.Accent(theme) : P.Muted(theme));
                if (i < underlines.Count && underlines[i] != null)
                {
                    underlines[i].enabled = on;
                    InventoryUIKit.SetColor(underlines[i], P.Accent(theme));
                }
            }
        }
    }
}
