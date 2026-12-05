using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryUIKitTests
    {
        private const string ThemePath = "Assets/Malbers Animations/Integrations/InventorySystemV3/Data/Themes/InventoryV3QuestForgeTheme.asset";

        private GameObject canvas;
        private InventoryUITheme theme;

        [SetUp]
        public void SetUp()
        {
            theme = AssetDatabase.LoadAssetAtPath<InventoryUITheme>(ThemePath);
            Assert.That(theme, Is.Not.Null);
            canvas = new GameObject("Kit Test Canvas", typeof(RectTransform), typeof(Canvas));
        }

        [TearDown]
        public void TearDown()
        {
            if (canvas != null) Object.DestroyImmediate(canvas);
        }

        [Test]
        public void Window_BuildsAThemedShellWithTabsAndACloseButton()
        {
            RectTransform root = InventoryUIKit.Rect("Window Root", canvas.transform);
            InventoryKitWindow window = InventoryUIKit.Window(root, theme, "test.title", "Inventory", new Vector2(1560f, 860f), "test.window");
            InventoryKitTab first = InventoryUIKit.Tab(window, "test.tab.1", "General", "test.tab.1");
            InventoryUIKit.Tab(window, "test.tab.2", "Weapons");
            window.SelectTab(0);
            window.SetTabCount(0, 17);

            AssertNoMissingReferences(window, "headerRight");
            Assert.That(window.window.GetComponent<Image>().color, Is.EqualTo(theme.WindowColor));
            Assert.That(window.title.color, Is.EqualTo(theme.AccentColor), "Window titles are gold.");
            Assert.That(window.title.GetComponent<InventoryLocalizedText>().Key, Is.EqualTo("test.title"));
            Assert.That(first.underline.enabled, Is.True);
            Assert.That(window.tabs[1].underline.enabled, Is.False);
            Assert.That(first.count.text, Is.EqualTo("17"));
            Assert.That(InventoryUIAnchor.Find(canvas.transform, "test.window"), Is.Not.Null);
            Assert.That(InventoryUIAnchor.Find(canvas.transform, "test.window.close"), Is.Not.Null);
            Assert.That(InventoryUIAnchor.Find(canvas.transform, "test.tab.1"), Is.Not.Null);
            Assert.That(window.closeButton.GetComponent<InventoryAccessibilityNode>(), Is.Not.Null);
            Assert.That(((RectTransform)window.window).sizeDelta, Is.EqualTo(new Vector2(1560f, 860f)));
        }

        [Test]
        public void Buttons_TakeTheirColoursFromTheirRole()
        {
            InventoryKitButton primary = InventoryUIKit.Button(canvas.transform, "Use", "test.use", "Use", InventoryKitButtonRole.Primary, theme, 200f);
            InventoryKitButton secondary = InventoryUIKit.Button(canvas.transform, "Drop", "test.drop", "Drop", InventoryKitButtonRole.Secondary, theme, 200f);
            InventoryKitButton destructive = InventoryUIKit.Button(canvas.transform, "Delete", "test.delete", "Delete", InventoryKitButtonRole.Destructive, theme, 200f);

            Assert.That(primary.background.color, Is.EqualTo(theme.AccentColor));
            Assert.That(primary.label.color, Is.EqualTo(theme.OnAccentTextColor));
            Assert.That(secondary.background.color, Is.EqualTo(theme.SurfaceColor));
            Assert.That(destructive.outline.enabled, Is.True, "Destructive buttons are outlined.");
            Assert.That(secondary.outline.enabled, Is.False);

            primary.Interactable = false;
            Assert.That(primary.background.color, Is.EqualTo(theme.SurfaceRaisedColor), "A disabled primary drops its gold.");
            foreach (InventoryKitButton button in new[] { primary, secondary, destructive })
            {
                Assert.That(button.GetComponent<InventoryAccessibilityNode>(), Is.Not.Null);
                Assert.That(button.label.GetComponent<InventoryLocalizedText>(), Is.Not.Null);
            }
        }

        [Test]
        public void Slot_ShowsModificationsDurabilityAndState()
        {
            InventoryKitSlot slot = InventoryUIKit.Slot(canvas.transform, theme, 112f, "Slot", "test.slot");
            AssertNoMissingReferences(slot, "keyLabel", "modifications");
            slot.Bind(new InventoryKitSlotData
            {
                occupied = true,
                rarity = InventoryItemRarity.Rare,
                quantity = 1,
                durability = 0.2f,
                equipped = true,
                enhancement = 3,
                sockets = new[] { Color.red, Color.clear },
                enchanted = true
            });

            Assert.That(slot.enhancement.gameObject.activeSelf, Is.True);
            Assert.That(slot.enhancement.text, Is.EqualTo("+3"));
            Assert.That(slot.sockets.Count(value => value.gameObject.activeSelf), Is.EqualTo(2));
            Assert.That(slot.sockets[0].color, Is.EqualTo(Color.red), "A filled socket takes its gem's colour.");
            Assert.That(slot.enchant.enabled, Is.True);
            Assert.That(slot.equipped.enabled, Is.True);
            Assert.That(slot.lockIcon.enabled, Is.False);
            Assert.That(slot.quantity.gameObject.activeSelf, Is.False, "Single items show no count.");
            Assert.That(slot.durabilityFill.color, Is.EqualTo(theme.LossColor), "20% durability is in the loss band.");
            Assert.That(slot.stripe.color, Is.EqualTo(theme.GetRarityColor(InventoryItemRarity.Rare)));

            slot.SetSelected(true);
            Assert.That(slot.selection.enabled, Is.True);
            Assert.That(slot.background.color, Is.EqualTo(theme.SurfaceRaisedColor));

            slot.Bind(InventoryKitSlotData.Empty);
            Assert.That(slot.enhancement.gameObject.activeSelf, Is.False);
            Assert.That(slot.socketsRoot.gameObject.activeSelf, Is.False);
            Assert.That(slot.background.color, Is.EqualTo(theme.EmptyCellColor));
        }

        [Test]
        public void SlotData_ReadsItemInstancesAndProtection()
        {
            var item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            try
            {
                var serialized = new SerializedObject(item);
                serialized.FindProperty("maxDurability").intValue = 100;
                serialized.FindProperty("socketCount").intValue = 2;
                serialized.FindProperty("droppable").boolValue = false;
                serialized.FindProperty("discardable").boolValue = false;
                serialized.FindProperty("sellable").boolValue = false;
                serialized.FindProperty("stackable").boolValue = false;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var state = new InventorySlotState(item, 1, 0, 1, "instance",
                    new InventoryItemModifications(2, new[] { "gem", null }, null, "frost", 5));

                InventoryKitSlotData data = InventoryKitSlotData.From(state, false, theme);
                Assert.That(data.occupied, Is.True);
                Assert.That(data.broken, Is.True, "Zero durability is broken.");
                Assert.That(data.locked, Is.True, "An item that can't be dropped, discarded, or sold is protected.");
                Assert.That(data.enhancement, Is.EqualTo(2));
                Assert.That(data.sockets.Length, Is.EqualTo(2));
                Assert.That(data.sockets[0].a, Is.GreaterThan(0f));
                Assert.That(data.sockets[1], Is.EqualTo(Color.clear));
                Assert.That(data.enchanted, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(item);
            }
        }

        [Test]
        public void Stepper_SegmentedSwitchAndFacts_BehaveAsControls()
        {
            InventoryKitStepper stepper = InventoryUIKit.Stepper(canvas.transform, theme, "test.quantity");
            stepper.SetRange(1, 5);
            stepper.Set(9);
            Assert.That(stepper.Value, Is.EqualTo(5), "The stepper clamps to its range.");
            Assert.That(stepper.plus.Interactable, Is.False);
            stepper.Set(1);
            Assert.That(stepper.minus.Interactable, Is.False);

            InventoryKitSegmented amounts = InventoryUIKit.Segmented(canvas.transform, theme,
                new[] { "a", "b", "c" }, new[] { "1", "Half", "All" }, 46f, "test.amount");
            int changed = -1;
            amounts.Changed += value => changed = value;
            amounts.Step(1);
            Assert.That(amounts.Selected, Is.EqualTo(1));
            Assert.That(changed, Is.EqualTo(1));
            amounts.Step(5);
            Assert.That(amounts.Selected, Is.EqualTo(2), "Stepping stops at the last option.");
            Assert.That(amounts.underlines[2].enabled, Is.True);

            InventoryKitFacts facts = InventoryUIKit.Facts(canvas.transform, theme);
            facts.Begin();
            facts.Add("Damage", "18");
            facts.Add("Weight", "4 kg");
            facts.End();
            facts.Begin();
            facts.Add("Damage", "20");
            facts.End();
            Assert.That(facts.rows.Count, Is.EqualTo(2), "Rows are pooled.");
            Assert.That(facts.rows[1].activeSelf, Is.False);
            Assert.That(facts.values[0].text, Is.EqualTo("20"));
        }

        [Test]
        public void ModalToastRowAndDetail_BuildCompleteViews()
        {
            InventoryKitModal modal = InventoryUIKit.Modal(canvas.transform, "Split", theme, 800f, 520f,
                "test.eyebrow", "Stack splitting", "test.confirm", "Confirm", "test.cancel", "Cancel", "test.split");
            AssertNoMissingReferences(modal);
            Assert.That(modal.IsOpen, Is.False, "Modals start hidden.");
            modal.Show("Split stack", "How many should move?");
            Assert.That(modal.IsOpen, Is.True);
            Assert.That(InventoryUIAnchor.Find(canvas.transform, "test.split.confirm"), Is.Not.Null);

            InventoryKitToast toast = InventoryUIKit.Toast(canvas.transform, theme);
            AssertNoMissingReferences(toast, "dismiss");
            toast.Bind(InventoryNotificationKind.Error, null, "Purchase failed", "Not enough gold");
            Assert.That(toast.accent.color, Is.EqualTo(theme.LossColor));
            toast.SetRemaining(1.26f, 4f);
            Assert.That(toast.timer.text, Is.EqualTo("1.3s"));

            InventoryKitRow row = InventoryUIKit.ListRow(canvas.transform, theme, 80f, true, true, "test.take", "Take", "test.row");
            AssertNoMissingReferences(row);
            row.SetDimmed(true);
            Assert.That(row.title.color, Is.EqualTo(theme.TextSecondaryColor));
            row.SetChecked(true);
            Assert.That(row.check.color, Is.EqualTo(theme.AccentColor));

            InventoryKitDetail detail = InventoryUIKit.Detail(canvas.transform, theme);
            AssertNoMissingReferences(detail, "markDiamond");
            detail.ShowEmpty("Select an item", "This category is empty.");
            Assert.That(detail.emptyState.activeSelf, Is.True);
            detail.ShowItem(null, "Iron Sword +3", "Weapon · Rare", "Equipped · Main hand", true);
            detail.SetModifications(3, 10, "Ruby · Empty", null);
            Assert.That(detail.emptyState.activeSelf, Is.False);
            Assert.That(detail.enhancementDiamonds.Count(value => value.gameObject.activeSelf), Is.EqualTo(10));
            Assert.That(detail.enchantmentRow.activeSelf, Is.False);
            Assert.That(detail.socketsRow.activeSelf, Is.True);
        }

        /// <summary>Every UnityEngine.Object field on a kit view is set, except the ones named as optional.</summary>
        private static void AssertNoMissingReferences(Component view, params string[] optional)
        {
            foreach (FieldInfo field in view.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!typeof(Object).IsAssignableFrom(field.FieldType) || optional.Contains(field.Name)) continue;
                Assert.That((Object)field.GetValue(view) != null, Is.True, $"{view.GetType().Name}.{field.Name} is not set.");
            }
        }
    }
}
