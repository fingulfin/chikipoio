using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Production UI (v2) feature coverage index (feature 0), a demo-only surface: one row per showcase feature that opens
    /// it. It is not part of the production HUD.
    /// </summary>
    [InventoryDescription("Demo index of every feature and where to try it", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryFeatureIndexScreen : InventoryFeatureScreen
    {
        public const int IndexFeatureIndex = 0;

        /// <summary>Feature number, name, and what it shows.</summary>
        public static readonly (int index, string name, string description)[] Features =
        {
            (1, "Item actions", "Use, equip, drop, split, and sell from the inventory's details."),
            (2, "Stack split", "Split a stack with presets."),
            (3, "Chest", "Move items between the backpack and a chest."),
            (4, "Shop", "Buy with one or several currencies."),
            (5, "Vendor dialogue", "Talk to a vendor, then buy or sell."),
            (7, "Loot", "Take items and currency from a loot bag."),
            (8, "Wallet", "Balances, exchange, and history."),
            (9, "Notifications", "Recent toasts and their timers."),
            (10, "Hotbar", "The twelve hotbar slots."),
            (11, "Save and load", "Write and read the world snapshot."),
            (12, "Sell", "Sell one or many stacks."),
            (13, "Interaction lock", "Inventory unavailable while locked."),
            (15, "Effects Codex", "Every status effect, enchantment and reaction.")
        };

        [SerializeField] private RectTransform list;
        private readonly List<InventoryKitRow> rows = new List<InventoryKitRow>();

        public override int FeatureIndex => IndexFeatureIndex;
        public override Selectable FirstSelectable => rows.Count > 0 ? rows[0].button : null;
        public IReadOnlyList<InventoryKitRow> Rows => rows;

        public override void Show()
        {
            base.Show();
            Refresh();
        }

        public override void Refresh()
        {
            if (rows.Count > 0 || list == null) return;
            foreach ((int index, string name, string description) in Features)
            {
                InventoryKitRow row = InventoryUIKit.ListRow(list, theme, 72f, false, false, null, null, "features.row." + index, name);
                if (row.iconBox != null) row.iconBox.gameObject.SetActive(false);
                row.title.rectTransform.offsetMin = new Vector2(26f, row.title.rectTransform.offsetMin.y);
                row.subtitle.rectTransform.offsetMin = new Vector2(26f, row.subtitle.rectTransform.offsetMin.y);
                row.Bind(null, P.Info(theme), InventoryLocalization.Get("inventory-v3.features.name-" + index, name),
                    InventoryLocalization.Get("inventory-v3.features.text-" + index, description));
                row.SetTrailing(index.ToString("00"), P.Muted(theme));
                int feature = index;
                row.button.onClick.AddListener(() => features?.OpenFeature(feature));
                rows.Add(row);
            }
            for (int i = 0; i < rows.Count; i++)
                rows[i].button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = rows[(i - 2 + rows.Count) % rows.Count].button,
                    selectOnDown = rows[(i + 2) % rows.Count].button,
                    selectOnLeft = i % 2 == 1 ? rows[i - 1].button : null,
                    selectOnRight = i % 2 == 0 && i + 1 < rows.Count ? rows[i + 1].button : null
                };
        }

        public static InventoryFeatureIndexScreen Build(RectTransform layer, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Feature Index", layer);
            InventoryKitWindow window = InventoryUIKit.Window(root, theme, "inventory-v3.features.title", "Feature index", new Vector2(1320f, 760f), "features.window");
            window.SetSubtitle(InventoryLocalization.Get("inventory-v3.features.subtitle", "Demo only · opens each showcase feature"));
            var screen = root.gameObject.AddComponent<InventoryFeatureIndexScreen>();
            screen.window = window;
            RectTransform content = InventoryUIKit.Rect("Rows", window.body);
            InventoryUIKit.Anchor(content, Vector2.zero, Vector2.one, new Vector2(34f, 20f), new Vector2(-34f, -20f));
            GridLayoutGroup grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(616f, 72f);
            grid.spacing = new Vector2(20f, 10f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            screen.list = content;
            root.gameObject.SetActive(false);
            return screen;
        }
    }
}
