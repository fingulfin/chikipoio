using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Production UI world prompt card for chests, vendors, loot, and crafting stations: accent stripe, title, a detail
    /// line (a station's tabs, a chest's fill), and the device glyph with its verb. A chest that needs a key keeps its
    /// card but dims the glyph and names the key in the loss colour.
    /// </summary>
    [InventoryDescription("World interaction card: title, detail and input glyph", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryWorldPromptCard : MonoBehaviour, IInventoryThemeable
    {
        [SerializeField] private Image stripe;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text detail;
        [SerializeField] private TMP_Text glyph;
        [SerializeField] private Image glyphChip;
        [SerializeField] private TMP_Text verb;
        [SerializeField] private InventoryUITheme theme;
        [SerializeField] private InventoryInputRouter input;
        [SerializeField] private InventoryWorkbench workbench;
        [SerializeField] private InventoryV3Controller inventory;

        public string TitleText => title != null ? title.text : string.Empty;
        public string DetailText => detail != null ? detail.text : string.Empty;
        public string VerbText => verb != null ? verb.text : string.Empty;
        public bool Locked { get; private set; }

        public void Configure(InventoryUITheme uiTheme, InventoryInputRouter router, InventoryWorkbench bench, InventoryV3Controller player,
            Image accent, TMP_Text heading, TMP_Text line, TMP_Text glyphText, Image chip, TMP_Text action)
        {
            theme = uiTheme;
            input = router;
            workbench = bench;
            inventory = player;
            stripe = accent;
            title = heading;
            detail = line;
            glyph = glyphText;
            glyphChip = chip;
            verb = action;
        }

        // Hold to take all (loot bags and bodies): a second chip with a fill ring and "Hold · Take all", built on first use.
        private RectTransform holdGroup;
        private TMP_Text holdGlyph;
        private Image holdChip;
        private Image holdRing;
        private TMP_Text holdVerb;
        private static Sprite ringSprite;
        private Image glyphIcon;
        private Image holdIcon;

        /// <summary>The text on the interact chip ("Y", "E"…), or empty when an icon shows instead.</summary>
        public string GlyphText => glyph != null && glyph.gameObject.activeSelf ? glyph.text : string.Empty;
        /// <summary>The controller or key icon shown for interact, if any.</summary>
        public Sprite GlyphIcon => glyphIcon != null && glyphIcon.gameObject.activeSelf ? glyphIcon.sprite : null;

        // The chip shows the button that really interacts: its icon from the theme's prompt sets, else its name as text.
        private void ApplyGlyph(TMP_Text text, Image chip, ref Image icon)
        {
            if (text == null || chip == null) return;
            InventoryInputDeviceMode mode = input != null ? input.DeviceMode : InventoryInputDeviceMode.KeyboardMouse;
            string path = InventoryInteractBinding.PathFor(input, mode);
            IReadOnlyList<MalbersAnimations.ControlPrompts.ControlPromptSet> sets = theme != null ? theme.ControlPromptSets : null;
            bool hasIcon = InventoryInteractBinding.TryGetIcon(sets, path, out Sprite sprite);
            if (hasIcon && icon == null)
            {
                RectTransform iconRect = InventoryUIKit.Rect("Icon", (RectTransform)chip.transform);
                InventoryUIKit.Place(iconRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(38f, 38f));
                icon = iconRect.gameObject.AddComponent<Image>();
                icon.preserveAspect = true;
                icon.raycastTarget = false;
            }
            if (icon != null)
            {
                icon.gameObject.SetActive(hasIcon);
                if (hasIcon) icon.sprite = sprite;
            }
            chip.enabled = !hasIcon;
            text.gameObject.SetActive(!hasIcon);
            text.text = InventoryInteractBinding.ShortText(path, mode);
        }

        public bool ShowsHold => holdGroup != null && holdGroup.gameObject.activeSelf;
        public string HoldVerbText => holdVerb != null ? holdVerb.text : string.Empty;
        public float HoldFill => holdRing != null ? holdRing.fillAmount : 0f;

        /// <summary>Fills the hold ring, 0 to 1.</summary>
        public void SetHoldProgress(float value)
        {
            if (holdRing != null) holdRing.fillAmount = Mathf.Clamp01(value);
        }

        private InventoryWorldInteractable shownTarget;

        public void Show(InventoryWorldInteractable target)
        {
            if (target == null) { Hide(); return; }
            if (target != shownTarget) SetHoldProgress(0f);
            shownTarget = target;
            gameObject.SetActive(true);
            bool gamepad = input != null && input.DeviceMode != InventoryInputDeviceMode.KeyboardMouse;
            ApplyGlyph(glyph, glyphChip, ref glyphIcon);
            if (title != null) title.text = target.Title;
            Locked = false;
            string line = target.Description;
            string action = InventoryLocalization.Get("inventory-v3.prompt.interact", "Interact");
            InventoryPaletteColor accent = P.Accent(theme);

            InventoryCraftingStation station = target.CraftingStation;
            InventoryChest chest = target.Chest;
            InventoryLootBag bag = target.LootBag;
            bool hold = InventoryInteractionPresenter.SupportsHold(target);
            if (bag != null)
            {
                if (title != null) title.text = bag.DisplayName;
                action = InventoryLocalization.Get("inventory-v3.prompt.open", "Open");
                int left = bag.Collection.RemainingCount;
                InventoryItemRarity? best = bag.Collection.BestRarity;
                line = InventoryLocalization.Format("inventory-v3.prompt.loot-count", left == 1 ? "{0} item" : "{0} items", left);
                if (best != null)
                {
                    string colour = ColorUtility.ToHtmlStringRGB(P.Rarity(theme, best.Value));
                    line += " · " + InventoryLocalization.Get("inventory-v3.prompt.loot-best", "best:") + $" <b><color=#{colour}>{best.Value}</color></b>";
                }
            }
            SetHoldVisible(hold && bag != null && bag.Collection.RemainingCount > 0, gamepad);
            if (station != null && station.StationType != null)
            {
                string[] tabs = System.Enum.GetValues(typeof(InventoryStationTabs)).Cast<InventoryStationTabs>()
                    .Where(tab => tab != InventoryStationTabs.None && station.Offers(tab)).Select(tab => tab.ToString()).ToArray();
                line = string.Join(" · ", tabs);
                action = InventoryLocalization.Get("inventory-v3.prompt.use", "Use");
                InventoryCraftQueue queue = workbench != null && station.StationType.SupportsQueue ? workbench.GetQueue(station.StationId) : null;
                int queued = queue != null ? queue.Jobs.Count : 0;
                if (queued > 0) action += "  ·  " + InventoryLocalization.Format("inventory-v3.prompt.queue", "{0} in the queue", queued);
            }
            else if (chest != null)
            {
                action = InventoryLocalization.Get("inventory-v3.prompt.open", "Open");
                if (chest.IsLocked(inventory != null ? inventory.Container : null))
                {
                    Locked = true;
                    action = InventoryLocalization.Format("inventory-v3.prompt.needs", "Needs {0}", chest.RequiredKey.DisplayName);
                }
                else if (chest.Container != null)
                    line = InventoryLocalization.Format("inventory-v3.prompt.chest", "Chest · {0} / {1}", chest.Container.OccupiedSlotCount, chest.Container.Capacity);
            }

            if (stripe != null) InventoryUIKit.SetColor(stripe, Locked ? P.Loss(theme) : accent);
            if (detail != null)
            {
                detail.gameObject.SetActive(!string.IsNullOrEmpty(line));
                detail.text = line;
            }
            if (verb != null)
            {
                verb.text = action;
                InventoryUIKit.SetColor(verb, Locked ? P.Loss(theme) : P.Text(theme, 0.85f));
            }
            if (glyphChip != null) InventoryUIKit.SetColor(glyphChip, P.WithAlpha(P.Text(theme), Locked ? 0.45f : 1f));
        }

        public void Hide() => gameObject.SetActive(false);

        private void SetHoldVisible(bool visible, bool gamepad)
        {
            if (!visible && holdGroup == null) return;
            if (visible) EnsureHold();
            holdGroup.gameObject.SetActive(visible);
            if (!visible) return;
            ApplyGlyph(holdGlyph, holdChip, ref holdIcon);
            holdVerb.text = InventoryLocalization.Get("inventory-v3.prompt.hold-take-all", "Hold · Take all");
            InventoryUIKit.SetColor(holdChip, P.Text(theme));
            InventoryUIKit.SetColor(holdGlyph, P.Ink(theme));
            InventoryUIKit.SetColor(holdVerb, P.Text(theme, 0.85f));
            InventoryUIKit.SetColor(holdRing, P.Accent(theme));
        }

        private void EnsureHold()
        {
            if (holdGroup != null) return;
            var root = (RectTransform)transform;
            holdGroup = InventoryUIKit.Rect("Hold", root);
            InventoryUIKit.Anchor(holdGroup, Vector2.zero, new Vector2(1f, 0.36f), new Vector2(150f, 4f), new Vector2(-20f, 0f));

            RectTransform chipRect = InventoryUIKit.Rect("Glyph", holdGroup);
            InventoryUIKit.Place(chipRect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(15f, 0f), new Vector2(30f, 28f));
            RectTransform ringRect = InventoryUIKit.Rect("Ring", chipRect);
            InventoryUIKit.Place(ringRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));
            Image track = InventoryUIKit.Img(ringRect.gameObject, P.WithAlpha(P.Text(theme), 0.25f));
            track.sprite = RingSprite();
            track.raycastTarget = false;
            RectTransform fillRect = InventoryUIKit.Rect("Fill", ringRect);
            InventoryUIKit.Stretch(fillRect);
            holdRing = InventoryUIKit.Img(fillRect.gameObject, P.Accent(theme));
            holdRing.sprite = RingSprite();
            holdRing.type = Image.Type.Filled;
            holdRing.fillMethod = Image.FillMethod.Radial360;
            holdRing.fillOrigin = (int)Image.Origin360.Top;
            holdRing.fillClockwise = true;
            holdRing.fillAmount = 0f;
            holdRing.raycastTarget = false;
            holdChip = InventoryUIKit.Panel(chipRect.gameObject, P.Text(theme), theme);
            holdGlyph = InventoryUIKit.Text(chipRect, "Key", 16f, P.Ink(theme), theme, TextAlignmentOptions.Center, true);
            InventoryUIKit.Stretch(holdGlyph.rectTransform);
            holdVerb = InventoryUIKit.Text(holdGroup, "Verb", 18f, P.Text(theme, 0.85f), theme, TextAlignmentOptions.MidlineLeft, true);
            InventoryUIKit.Anchor(holdVerb.rectTransform, Vector2.zero, Vector2.one, new Vector2(56f, 0f), Vector2.zero);
            holdVerb.raycastTarget = false;
        }

        // A white ring (alpha only), tinted by the image colour.
        private static Sprite RingSprite()
        {
            if (ringSprite != null) return ringSprite;
            const int size = 96;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Inventory Hold Ring", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var pixels = new Color32[size * size];
            float outer = size * 0.5f - 1f, inner = outer - 6f, centre = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = Mathf.Sqrt((x - centre) * (x - centre) + (y - centre) * (y - centre));
                float alpha = Mathf.Clamp01(outer - distance + 0.5f) * Mathf.Clamp01(distance - inner + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            ringSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            ringSprite.hideFlags = HideFlags.DontSave;
            return ringSprite;
        }

        /// <summary>Builds the card at the lower centre of <paramref name="hud"/>.</summary>
        /// <summary>Takes a new theme; later drawing uses it.</summary>
        public void ApplyTheme(InventoryUITheme value) => theme = value;

        public static InventoryWorldPromptCard Build(RectTransform hud, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Interaction Prompt", hud);
            InventoryUIKit.Place(root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(520f, 106f));
            InventoryUIKit.Panel(root.gameObject, P.WithAlpha(P.Ink(theme), 0.94f), theme);
            InventoryUIKit.Id(root, InventoryUIIds.InteractionPrompt);
            RectTransform accentRect = InventoryUIKit.Rect("Stripe", root);
            InventoryUIKit.Anchor(accentRect, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 12f), new Vector2(6f, -12f));
            Image accent = InventoryUIKit.Img(accentRect.gameObject, P.Accent(theme));
            TMP_Text heading = InventoryUIKit.Text(root, "Title", 26f, P.Text(theme), theme, TextAlignmentOptions.BottomLeft, true);
            InventoryUIKit.Anchor(heading.rectTransform, new Vector2(0f, 0.6f), Vector2.one, new Vector2(26f, 0f), new Vector2(-20f, -6f));
            InventoryUIKit.Truncate(heading);
            InventoryUIKit.Id(heading, InventoryUIIds.InteractionPromptTitle);
            TMP_Text line = InventoryUIKit.Text(root, "Description", 17f, P.Muted(theme), theme, TextAlignmentOptions.MidlineLeft);
            InventoryUIKit.Anchor(line.rectTransform, new Vector2(0f, 0.36f), new Vector2(1f, 0.6f), new Vector2(26f, 0f), new Vector2(-20f, 0f));
            InventoryUIKit.Truncate(line);
            InventoryUIKit.Id(line, InventoryUIIds.InteractionPromptDescription);
            RectTransform chipRect = InventoryUIKit.Rect("Glyph", root);
            InventoryUIKit.Place(chipRect, new Vector2(0f, 0.18f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(30f, 28f));
            Image chip = InventoryUIKit.Panel(chipRect.gameObject, P.Text(theme), theme);
            TMP_Text glyphText = InventoryUIKit.Text(chipRect, "Key", 16f, P.Ink(theme), theme, TextAlignmentOptions.Center, true);
            InventoryUIKit.Stretch(glyphText.rectTransform);
            TMP_Text action = InventoryUIKit.Text(root, "Verb", 18f, P.Text(theme, 0.85f), theme, TextAlignmentOptions.MidlineLeft, true);
            InventoryUIKit.Anchor(action.rectTransform, Vector2.zero, new Vector2(1f, 0.36f), new Vector2(66f, 4f), new Vector2(-20f, 0f));
            var card = root.gameObject.AddComponent<InventoryWorldPromptCard>();
            card.Configure(theme, null, null, null, accent, heading, line, glyphText, chip, action);
            root.gameObject.SetActive(false);
            return card;
        }
    }
}
