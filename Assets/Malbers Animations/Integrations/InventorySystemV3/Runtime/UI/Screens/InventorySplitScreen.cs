using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Production UI (v2) stack split modal: source and new-stack boxes, the amount, a slider, and 1 / Half / All but one
    /// presets. Confirm splits through the showcase, which closes the modal on success.
    /// </summary>
    [InventoryDescription("Splits a stack, with quick presets", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventorySplitScreen : InventoryFeatureScreen
    {
        public const int SplitFeatureIndex = 2;

        [SerializeField] private InventoryKitModal modal;
        [SerializeField] private Slider slider;
        [SerializeField] private Image sourceIcon;
        [SerializeField] private Image resultIcon;
        [SerializeField] private TMP_Text sourceQuantity;
        [SerializeField] private TMP_Text resultQuantity;
        [SerializeField] private TMP_Text amount;
        [SerializeField] private TMP_Text note;
        [SerializeField] private InventoryKitSegmented presets;

        private bool refreshing;

        public override int FeatureIndex => SplitFeatureIndex;
        public override GameObject FocusRoot => modal != null ? modal.panel.gameObject : gameObject;
        public override Selectable FirstSelectable => slider;
        public int Amount => slider != null ? Mathf.RoundToInt(slider.value) : 1;
        public Slider AmountSlider => slider;

        protected override void Awake()
        {
            base.Awake();
            if (slider != null) slider.onValueChanged.AddListener(_ => { if (!refreshing) Refresh(); });
            if (presets != null) presets.Changed += ApplyPreset;
            if (modal != null)
            {
                modal.confirm.button.onClick.AddListener(() => Confirm());
                modal.cancel.button.onClick.AddListener(() => features?.BackOrCloseFeature());
            }
            WireNavigation();
        }

        /// <summary>
        /// Gamepad flow, top to bottom: the slider (left and right change the amount), the 1 / Half / All but one presets,
        /// then Cancel and Confirm, and back up the same way. Set here rather than only when the prefab is built, so UIs
        /// built before this keep working.
        /// </summary>
        private void WireNavigation()
        {
            if (slider == null || presets == null || presets.options.Count == 0 || modal == null) return;
            var presetGroup = presets.GetComponent<InventoryUINavigationGroup>();
            var footerGroup = modal.confirm != null ? modal.confirm.transform.parent.GetComponent<InventoryUINavigationGroup>() : null;

            Navigation sliderNav = slider.navigation;
            sliderNav.mode = Navigation.Mode.Explicit;
            sliderNav.selectOnUp = null;
            sliderNav.selectOnDown = presets.options[Mathf.Min(1, presets.options.Count - 1)].button;
            sliderNav.selectOnLeft = null;
            sliderNav.selectOnRight = null;
            slider.navigation = sliderNav;

            if (presetGroup != null)
            {
                presetGroup.SetExternalNeighbours(slider, modal.confirm != null ? modal.confirm.button : null, null, null);
                presetGroup.SetExternalGroups(null, footerGroup, null, null);
            }
            if (footerGroup != null)
            {
                footerGroup.SetExternalNeighbours(presets.options[Mathf.Min(1, presets.options.Count - 1)].button, null, null, null);
                footerGroup.SetExternalGroups(presetGroup, null, null, null);
            }
        }

        public override void Show()
        {
            base.Show();
            if (modal != null) modal.Show(InventoryLocalization.Get("inventory-v3.split.title", "Split stack"),
                InventoryLocalization.Get("inventory-v3.split.question", "How many should move to a new stack?"));
            int quantity = CurrentQuantity();
            SetAmount((quantity + 1) / 2);
            if (presets != null) presets.Select(1);
        }

        public override void Hide()
        {
            if (modal != null) modal.Hide();
            base.Hide();
        }

        /// <summary>Applies a preset: 0 moves one, 1 moves half (rounded up), 2 moves all but one.</summary>
        public void ApplyPreset(int preset)
        {
            int quantity = CurrentQuantity();
            SetAmount(preset == 0 ? 1 : preset == 1 ? (quantity + 1) / 2 : Mathf.Max(1, quantity - 1));
        }

        public void SetAmount(int value)
        {
            if (slider == null) return;
            refreshing = true;
            slider.value = Mathf.Clamp(value, slider.minValue, slider.maxValue);
            refreshing = false;
            Refresh();
        }

        public InventoryOperationResult Confirm() => features != null
            ? features.ConfirmSplit(Amount)
            : InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "No feature controller.");

        public override void Refresh()
        {
            InventorySlotState slot = features != null && features.Inventory != null ? features.Inventory.SelectedSlot : null;
            bool hasItem = slot != null && !slot.IsEmpty;
            int quantity = CurrentQuantity();
            refreshing = true;
            if (slider != null)
            {
                slider.minValue = 1;
                slider.maxValue = Mathf.Max(1, quantity);
                slider.value = Mathf.Clamp(slider.value, 1, quantity);
            }
            refreshing = false;
            int moving = Amount;
            Sprite icon = hasItem ? slot.Definition.Icon : null;
            if (sourceIcon != null) { sourceIcon.sprite = icon; sourceIcon.enabled = icon != null; }
            if (resultIcon != null) { resultIcon.sprite = icon; resultIcon.enabled = icon != null; }
            if (sourceQuantity != null) sourceQuantity.text = hasItem ? "x" + Mathf.Max(0, slot.Quantity - moving) : "x0";
            if (resultQuantity != null) resultQuantity.text = "x" + moving;
            if (amount != null) amount.text = InventoryLocalization.Format("inventory-v3.split.amount", "{0} of {1}", moving, quantity);
            if (modal != null && modal.eyebrow != null && hasItem)
                modal.eyebrow.text = InventoryLocalization.Format("inventory-v3.split.eyebrow", "Stack splitting · {0}", slot.Definition.DisplayName);

            int free = FreeSlots();
            bool canSplit = hasItem && quantity > 1 && free > 0;
            if (note != null)
            {
                note.text = free > 0
                    ? InventoryLocalization.Format("inventory-v3.split.free", "Needs 1 free slot · {0} free", free)
                    : InventoryLocalization.Get("inventory-v3.split.full", "No free slot. Store, drop or sell an item first.");
                InventoryUIKit.SetColor(note, free > 0 ? P.Muted(theme) : P.Loss(theme));
            }
            if (modal != null) modal.confirm.Interactable = canSplit;
        }

        private int CurrentQuantity()
        {
            InventorySlotState slot = features != null && features.Inventory != null ? features.Inventory.SelectedSlot : null;
            return slot != null && !slot.IsEmpty && slot.Definition.Stackable ? slot.Quantity : 1;
        }

        private int FreeSlots()
        {
            InventoryContainer container = features != null && features.Inventory != null ? features.Inventory.Container : null;
            if (container == null) return 0;
            int free = 0;
            for (int i = 0; i < container.Capacity; i++) if (container.GetSlot(i).IsEmpty) free++;
            return free;
        }

        protected override IEnumerable<InventoryPromptEntry> Prompts()
        {
            yield return new InventoryPromptEntry("confirm", "Confirm", "Enter", "A", InventoryPromptGlyphStyle.FaceSouth)
                .WithCommands(InventoryInputCommand.Submit);
            yield return new InventoryPromptEntry("cancel", "Cancel", "Esc", "B", InventoryPromptGlyphStyle.FaceEast)
                .WithCommands(InventoryInputCommand.Cancel);
        }

        /// <summary>Builds the split modal into a modal layer.</summary>
        public static InventorySplitScreen Build(RectTransform layer, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Stack Split", layer);
            InventoryUIKit.Stretch(root);
            InventoryKitModal modal = InventoryUIKit.Modal(root, "Modal", theme, 820f, 640f,
                "inventory-v3.split.eyebrow-default", "Stack splitting", "inventory-v3.split.confirm", "Confirm",
                "inventory-v3.split.cancel", "Cancel");
            InventoryUIKit.Id(modal.panel, InventoryUIIds.SplitPanel);
            InventoryUIKit.Id(modal.confirm, InventoryUIIds.SplitConfirm);
            InventoryUIKit.Id(modal.cancel, InventoryUIIds.SplitCancel);
            var screen = root.gameObject.AddComponent<InventorySplitScreen>();
            screen.modal = modal;

            RectTransform body = modal.body;
            // Source → new stack boxes.
            screen.BuildBox(body, theme, "Source", "inventory-v3.split.source", "Source stack", 0f, out screen.sourceIcon, out screen.sourceQuantity);
            screen.BuildBox(body, theme, "Result", "inventory-v3.split.result", "New stack", 0.54f, out screen.resultIcon, out screen.resultQuantity);
            InventoryUIKit.Id(screen.sourceQuantity, InventoryUIIds.SplitSourceQuantity);
            InventoryUIKit.Id(screen.resultQuantity, InventoryUIIds.SplitResultQuantity);
            Image arrow = InventoryUIKit.DiamondImage(body, "Arrow", InventoryThemeShape.Chevron, P.Accent(theme), theme, 24f);
            InventoryUIKit.Place(arrow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(24f, 24f));

            screen.amount = InventoryUIKit.Text(body, "Amount", 22f, P.Text(theme), theme, TextAlignmentOptions.MidlineLeft, true);
            InventoryUIKit.Anchor(screen.amount.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -178f), new Vector2(0f, -140f));
            InventoryUIKit.Id(screen.amount, InventoryUIIds.SplitAmount);
            screen.slider = InventoryUIKit.Slider(body, "Slider", theme, InventoryUIIds.SplitSlider);
            InventoryUIKit.Anchor((RectTransform)screen.slider.transform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -220f), new Vector2(0f, -186f));
            screen.presets = InventoryUIKit.Segmented(body, theme,
                new[] { "inventory-v3.split.one", "inventory-v3.split.half", "inventory-v3.split.all-but-one" },
                new[] { "1", "Half", "All but one" }, 46f, "split.preset");
            InventoryUIKit.Anchor((RectTransform)screen.presets.transform, new Vector2(0f, 1f), new Vector2(0.62f, 1f), new Vector2(0f, -284f), new Vector2(0f, -238f));
            screen.note = InventoryUIKit.Text(body, "Note", 17f, P.Muted(theme), theme, TextAlignmentOptions.MidlineRight);
            InventoryUIKit.Anchor(screen.note.rectTransform, new Vector2(0.62f, 1f), Vector2.one, new Vector2(12f, -284f), new Vector2(0f, -238f));

            // Slider → presets → footer.
            Navigation sliderNav = screen.slider.navigation;
            sliderNav.mode = Navigation.Mode.Explicit;
            sliderNav.selectOnDown = screen.presets.options[1].button;
            sliderNav.selectOnUp = null;
            screen.slider.navigation = sliderNav;
            root.gameObject.SetActive(false);
            return screen;
        }

        private void BuildBox(RectTransform body, InventoryUITheme theme, string name, string key, string fallback, float x,
            out Image icon, out TMP_Text quantity)
        {
            RectTransform box = InventoryUIKit.Rect(name, body);
            InventoryUIKit.Anchor(box, new Vector2(x, 1f), new Vector2(x + 0.46f, 1f), new Vector2(0f, -120f), new Vector2(0f, 0f));
            InventoryUIKit.Panel(box.gameObject, P.Slate(theme), theme);
            RectTransform iconBox = InventoryUIKit.Rect("Icon Box", box);
            InventoryUIKit.Place(iconBox, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(70f, 70f));
            InventoryUIKit.Panel(iconBox.gameObject, P.Lift(theme), theme);
            RectTransform iconRect = InventoryUIKit.Rect("Icon", iconBox);
            InventoryUIKit.Inset(iconRect, 10f, 10f, 10f, 10f);
            icon = InventoryUIKit.Img(iconRect.gameObject, Color.white);
            icon.preserveAspect = true;
            quantity = InventoryUIKit.Text(box, "Quantity", 44f, P.Text(theme), theme, TextAlignmentOptions.BottomLeft, true);
            InventoryUIKit.Anchor(quantity.rectTransform, new Vector2(0f, 0.4f), Vector2.one, new Vector2(104f, 0f), new Vector2(-12f, -8f));
            TMP_Text label = InventoryUIKit.Label(box, "Label", key, fallback, 17f, P.Muted(theme), theme, TextAlignmentOptions.TopLeft);
            InventoryUIKit.Anchor(label.rectTransform, Vector2.zero, new Vector2(1f, 0.4f), new Vector2(104f, 8f), new Vector2(-12f, 0f));
        }
    }
}
