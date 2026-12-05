using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Development aid: builds every UI kit control into a new, unsaved scene at 1920×1080 so the kit can be reviewed and
    /// screenshotted. Nothing here ships in customer menus or scenes.
    /// </summary>
    public static class InventoryV3KitGallery
    {
        [MenuItem("Tools/Malbers Animations/Inventory V3/Development/Build UI Kit Gallery")]
        private static void RunFromMenu() => Build();

        public static GameObject Build()
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var theme = AssetDatabase.LoadAssetAtPath<InventoryUITheme>(InventoryV3QuestForgeThemeAssets.ThemePath);
            var canvasObject = new GameObject("Kit Gallery", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            // Camera space so edit-mode screenshots include the UI.
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = Camera.main;
            canvas.planeDistance = 1f;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            new GameObject("EventSystem", typeof(EventSystem));

            RectTransform root = InventoryUIKit.Rect("Window Root", canvasObject.transform);
            InventoryKitWindow window = InventoryUIKit.Window(root, theme, null, "Inventory", new Vector2(1560f, 860f), "gallery.window");
            window.SetSubtitle("Field inventory · <color=#ECE6D6>17 / 30</color> slots");
            string[] tabs = { "General", "Weapons", "Armour", "Resources", "Key Items" };
            int[] counts = { 17, 4, 2, 4, 1 };
            for (int i = 0; i < tabs.Length; i++) InventoryUIKit.Tab(window, null, tabs[i]);
            window.SelectTab(0);
            for (int i = 0; i < counts.Length; i++) window.SetTabCount(i, counts[i]);

            // Slots in every state.
            RectTransform grid = InventoryUIKit.Rect("Slots", window.body);
            InventoryUIKit.Anchor(grid, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -390f), new Vector2(34f + 6 * 124f, -24f));
            InventoryUIKit.Grid(grid.gameObject, 112f, 12f, 6);
            var states = new[]
            {
                new InventoryKitSlotData { occupied = true, rarity = InventoryItemRarity.Rare, quantity = 1, durability = 0.72f, equipped = true, enhancement = 3, sockets = new[] { new Color(0.86f, 0.4f, 0.33f), Color.clear } },
                new InventoryKitSlotData { occupied = true, rarity = InventoryItemRarity.Epic, quantity = 1, durability = 1f, enchanted = true, isNew = true },
                new InventoryKitSlotData { occupied = true, rarity = InventoryItemRarity.Common, quantity = 12, durability = -1f },
                new InventoryKitSlotData { occupied = true, rarity = InventoryItemRarity.Legendary, quantity = 1, durability = -1f, locked = true, isNew = true },
                new InventoryKitSlotData { occupied = true, rarity = InventoryItemRarity.Uncommon, quantity = 1, durability = 0f, broken = true, equipped = true },
                new InventoryKitSlotData { occupied = true, rarity = InventoryItemRarity.Uncommon, quantity = 0, durability = -1f, dimmed = true },
                InventoryKitSlotData.Empty
            };
            for (int i = 0; i < 18; i++)
            {
                InventoryKitSlot slot = InventoryUIKit.Slot(grid, theme, 112f, "Slot " + (i + 1));
                slot.Bind(i < states.Length ? states[i] : InventoryKitSlotData.Empty);
                if (i == 0) slot.SetSelected(true);
            }

            // Buttons.
            RectTransform buttons = InventoryUIKit.Rect("Buttons", window.body);
            InventoryUIKit.Anchor(buttons, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(34f, 190f), new Vector2(34f + 780f, 244f));
            InventoryUIKit.Row(buttons.gameObject, 10f);
            InventoryUIKit.Button(buttons, "Use", null, "Use", InventoryKitButtonRole.Primary, theme, 180f);
            InventoryUIKit.Button(buttons, "Drop", null, "Drop", InventoryKitButtonRole.Secondary, theme, 180f);
            InventoryUIKit.Button(buttons, "Delete", null, "Delete", InventoryKitButtonRole.Destructive, theme, 180f);
            InventoryKitButton disabled = InventoryUIKit.Button(buttons, "Sell", null, "Sell", InventoryKitButtonRole.Secondary, theme, 180f);
            disabled.Interactable = false;

            RectTransform controls = InventoryUIKit.Rect("Controls", window.body);
            InventoryUIKit.Anchor(controls, Vector2.zero, Vector2.zero, new Vector2(34f, 110f), new Vector2(34f + 780f, 170f));
            InventoryUIKit.Row(controls.gameObject, 20f);
            InventoryKitSegmented amounts = InventoryUIKit.Segmented(controls, theme, null, new[] { "1", "Half", "All" });
            InventoryUIKit.Fixed(amounts.gameObject, 300f, 46f);
            amounts.Select(2);
            InventoryKitStepper stepper = InventoryUIKit.Stepper(controls, theme);
            stepper.SetRange(1, 12);
            stepper.Set(3);

            // Detail and a row list on the right.
            RectTransform right = InventoryUIKit.Rect("Right", window.body);
            InventoryUIKit.Anchor(right, new Vector2(0f, 0f), Vector2.one, new Vector2(880f, 24f), new Vector2(-40f, -24f));
            InventoryUIKit.VerticalRule(window.body, theme, 850f, 24f, 24f);
            RectTransform detailRoot = InventoryUIKit.Rect("Detail Root", right);
            InventoryUIKit.Anchor(detailRoot, new Vector2(0f, 0.42f), Vector2.one, Vector2.zero, Vector2.zero);
            InventoryKitDetail detail = InventoryUIKit.Detail(detailRoot, theme);
            detail.ShowItem(null, "Iron Sword +3", "Weapon · <color=#6FB3C9>Rare</color>", "Equipped · Main hand", true);
            detail.BeginChips();
            detail.AddChip("Weight", "4 kg");
            detail.AddChip("Durability", "72 / 100");
            detail.EndChips();
            detail.SetDurability(72, 100, "72%");
            detail.SetModifications(3, 10, "Ruby  ·  Empty", null, new[] { new Color(0.86f, 0.4f, 0.33f), Color.clear });
            detail.breakdown.gameObject.SetActive(false);
            detail.SetLock(null);

            RectTransform list = InventoryUIKit.Rect("Rows", right);
            InventoryUIKit.Anchor(list, Vector2.zero, new Vector2(1f, 0.4f), Vector2.zero, Vector2.zero);
            InventoryUIKit.Column(list.gameObject, 6f);
            InventoryKitRow row = InventoryUIKit.ListRow(list, theme, 72f, false, true, null, "Take");
            row.Bind(null, theme.GetRarityColor(InventoryItemRarity.Common), "Iron Ore", "Resource · 0.5 kg each");
            row.tally.SetTally(5, 8);
            row.SetSelected(true);
            InventoryKitRow dimmed = InventoryUIKit.ListRow(list, theme, 72f, true);
            dimmed.Bind(null, theme.GetRarityColor(InventoryItemRarity.Legendary), "Ancient Key", "Protected key item");
            dimmed.SetDimmed(true);

            window.promptBar.SetEntries(new[]
            {
                new InventoryPromptEntry("select", "Select / carry", "Enter", "A", InventoryPromptGlyphStyle.FaceSouth),
                new InventoryPromptEntry("actions", "Actions", "F", "Y", InventoryPromptGlyphStyle.FaceNorth),
                new InventoryPromptEntry("tabs", "Categories", "Q E", "LB RB", InventoryPromptGlyphStyle.Shoulder),
                new InventoryPromptEntry("close", "Close", "Esc", "B", InventoryPromptGlyphStyle.FaceEast)
            });

            RectTransform toasts = InventoryUIKit.Rect("Toasts", canvasObject.transform);
            InventoryUIKit.Place(toasts, Vector2.one, Vector2.one, new Vector2(-40f, -40f), new Vector2(560f, 200f));
            InventoryUIKit.Column(toasts.gameObject, 8f);
            InventoryKitToast toast = InventoryUIKit.Toast(toasts, theme);
            toast.Bind(InventoryNotificationKind.Success, null, "Health restored +10", "Red Apple · 12 left");
            toast.SetRemaining(3.1f, 4f);
            return canvasObject;
        }
    }
}
