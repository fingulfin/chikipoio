using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// The shared window shell: gold title and subtitle, header tabs, a right-hand header slot, a close button, a body,
    /// and the bottom prompt strip. Screens build their content into <see cref="body"/>.
    /// </summary>
    [InventoryDescription("Window chrome: header, tabs, body, prompt bar and focus frame", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryKitWindow : MonoBehaviour, IInventoryThemeable
    {
        public RectTransform window;
        public RectTransform header;
        public RectTransform body;
        public RectTransform tabsRoot;
        public RectTransform headerRight;
        public TMP_Text title;
        public TMP_Text subtitle;
        public InventoryKitButton closeButton;
        public InventoryPromptBar promptBar;
        public InventoryFocusFrame focusFrame;
        public List<InventoryKitTab> tabs = new List<InventoryKitTab>();
        public InventoryUITheme theme;

        public int SelectedTab { get; private set; } = -1;

        public void ApplyTheme(InventoryUITheme value) => theme = value;

        public void SetTitle(string value)
        {
            if (title != null) title.text = value;
        }

        public void SetSubtitle(string value)
        {
            if (subtitle != null) subtitle.text = value;
        }

        public void SelectTab(int index)
        {
            SelectedTab = index;
            for (int i = 0; i < tabs.Count; i++) if (tabs[i] != null) tabs[i].SetSelected(i == index);
        }

        public void SetTabCount(int index, int count)
        {
            if (index >= 0 && index < tabs.Count && tabs[index] != null) tabs[index].SetCount(count);
        }

        public void SetTabVisible(int index, bool visible)
        {
            if (index >= 0 && index < tabs.Count && tabs[index] != null) tabs[index].gameObject.SetActive(visible);
        }
    }
}
