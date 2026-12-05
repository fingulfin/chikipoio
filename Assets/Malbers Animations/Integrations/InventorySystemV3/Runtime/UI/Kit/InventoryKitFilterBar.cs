using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A row of filter chips ("All 6", "Weapons 2", "More") and a Sort button, above a vendor list. The active chip is
    /// raised with an accent underline. Draw it from <see cref="InventoryShopListState.Chips"/>.
    /// </summary>
    [InventoryDescription("Filter chips and sort button for shop and sell lists", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryKitFilterBar : MonoBehaviour, IInventoryThemeable
    {
        [Serializable]
        public sealed class ChipView
        {
            public Button button;
            public Image background;
            public Image underline;
            public TMP_Text label;
        }

        public RectTransform chipsRoot;
        public List<ChipView> chips = new List<ChipView>();
        public InventoryKitButton sortButton;
        public InventoryUITheme theme;

        private readonly List<InventoryShopListState.Chip> shown = new List<InventoryShopListState.Chip>();
        private InventoryShopSort sort;

        /// <summary>A chip was pressed (its key is null for an empty "More").</summary>
        public event Action<InventoryShopListState.Chip> ChipPressed;
        public event Action SortPressed;

        public IReadOnlyList<InventoryShopListState.Chip> Shown => shown;
        public string SortText => sortButton != null && sortButton.label != null ? sortButton.label.text : null;
        public Selectable FirstChip => chips.Count > 0 && chips[0].button.gameObject.activeSelf ? chips[0].button : null;

        private void Awake()
        {
            for (int i = 0; i < chips.Count; i++)
            {
                int index = i;
                chips[i].button.onClick.AddListener(() =>
                {
                    if (index < shown.Count) ChipPressed?.Invoke(shown[index]);
                });
            }
            if (sortButton != null) sortButton.button.onClick.AddListener(() => SortPressed?.Invoke());
        }

        public void Draw(IReadOnlyList<InventoryShopListState.Chip> values, InventoryShopSort currentSort)
        {
            shown.Clear();
            if (values != null) shown.AddRange(values);
            sort = currentSort;
            string muted = "#" + ColorUtility.ToHtmlStringRGB(P.Muted(theme));
            string accent = "#" + ColorUtility.ToHtmlStringRGB(P.Accent(theme));
            for (int i = 0; i < chips.Count; i++)
            {
                ChipView view = chips[i];
                bool show = i < shown.Count;
                view.button.gameObject.SetActive(show);
                if (!show) continue;
                InventoryShopListState.Chip chip = shown[i];
                string count = chip.Count > 0 ? "  <size=75%><color=" + (chip.Active ? accent : muted) + ">" + chip.Count + "</color></size>" : string.Empty;
                view.label.text = chip.Label + count;
                LayoutElement size = view.button.GetComponent<LayoutElement>();
                if (size == null) size = view.button.gameObject.AddComponent<LayoutElement>();
                size.preferredWidth = view.label.GetPreferredValues(view.label.text).x + 30f;
                InventoryUIKit.SetColor(view.label, chip.Active ? P.Text(theme) : P.Muted(theme));
                InventoryUIKit.SetColor(view.background, chip.Active ? P.Lift(theme) : P.Slate(theme));
                view.underline.enabled = chip.Active;
            }
            if (sortButton != null)
                sortButton.SetLabel(InventoryLocalization.Get("inventory-v3.vendor-sort.label", "Sort") + "  <b>" + InventoryShopListState.SortLabel(sort) + "</b>");
        }

        /// <summary>Left and right move along the chips and on to Sort; down goes to <paramref name="down"/>.</summary>
        public void Link(Selectable down)
        {
            var visible = new List<Selectable>();
            foreach (ChipView view in chips) if (view.button.gameObject.activeSelf) visible.Add(view.button);
            if (sortButton != null) visible.Add(sortButton.button);
            for (int i = 0; i < visible.Count; i++)
                visible[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = i > 0 ? visible[i - 1] : null,
                    selectOnRight = i + 1 < visible.Count ? visible[i + 1] : null,
                    selectOnDown = down
                };
        }

        public void ApplyTheme(InventoryUITheme value)
        {
            theme = value;
            foreach (ChipView view in chips) if (view.button != null) view.button.colors = InventoryUIKit.TintColors(theme);
            if (shown.Count > 0) Draw(new List<InventoryShopListState.Chip>(shown), sort);
        }

        /// <summary>Builds the bar filling <paramref name="parent"/> (about 44 high): chips on the left, Sort on the right.</summary>
        public static InventoryKitFilterBar Build(RectTransform parent, InventoryUITheme theme, string id, int maxChips = 4, float sortWidth = 190f)
        {
            RectTransform root = InventoryUIKit.Rect("Filter Bar", parent);
            InventoryUIKit.Stretch(root);
            var bar = root.gameObject.AddComponent<InventoryKitFilterBar>();
            bar.theme = theme;

            bar.chipsRoot = InventoryUIKit.Rect("Chips", root);
            InventoryUIKit.Anchor(bar.chipsRoot, Vector2.zero, new Vector2(1f, 1f), Vector2.zero, new Vector2(-sortWidth - 10f, 0f));
            HorizontalLayoutGroup row = InventoryUIKit.Row(bar.chipsRoot.gameObject, 6f, TextAnchor.MiddleLeft);
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = true;

            for (int i = 0; i < Mathf.Max(2, maxChips); i++)
            {
                RectTransform chipRect = InventoryUIKit.Rect("Chip " + (i + 1), bar.chipsRoot);
                var view = new ChipView { background = InventoryUIKit.Panel(chipRect.gameObject, P.Slate(theme), theme, true) };
                view.button = chipRect.gameObject.AddComponent<Button>();
                view.button.targetGraphic = view.background;
                view.button.colors = InventoryUIKit.TintColors(theme);
                HorizontalLayoutGroup pad = chipRect.gameObject.AddComponent<HorizontalLayoutGroup>();
                pad.padding = new RectOffset(14, 14, 0, 0);
                pad.childControlWidth = pad.childControlHeight = true;
                pad.childForceExpandWidth = false;
                pad.childForceExpandHeight = true;
                view.label = InventoryUIKit.Text(chipRect, "Label", 17f, P.Muted(theme), theme, TextAlignmentOptions.Center, true);
                view.label.richText = true;
                view.label.textWrappingMode = TextWrappingModes.NoWrap;
                RectTransform line = InventoryUIKit.Rect("Underline", chipRect);
                line.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                InventoryUIKit.Anchor(line, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 3f));
                view.underline = InventoryUIKit.Img(line.gameObject, P.Accent(theme));
                view.underline.enabled = false;
                if (!string.IsNullOrEmpty(id)) InventoryUIKit.Id(view.button, id + ".chip." + (i + 1));
                bar.chips.Add(view);
            }

            bar.sortButton = InventoryUIKit.Button(root, "Sort", null, "Sort", InventoryKitButtonRole.Secondary, theme, sortWidth, 40f,
                !string.IsNullOrEmpty(id) ? id + ".sort" : null, 16f);
            InventoryUIKit.Place((RectTransform)bar.sortButton.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero,
                new Vector2(sortWidth, 40f));
            if (bar.sortButton.label != null) bar.sortButton.label.richText = true;
            return bar;
        }
    }
}
