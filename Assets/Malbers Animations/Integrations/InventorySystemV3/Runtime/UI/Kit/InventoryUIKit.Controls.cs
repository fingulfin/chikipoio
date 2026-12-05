using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    public static partial class InventoryUIKit
    {
        // ─── Buttons and small controls ────────────────────────────────────────────────────────────────────────────

        /// <summary>A kit button. Pass a negative width to let a layout size it.</summary>
        public static InventoryKitButton Button(Transform parent, string name, string key, string fallback,
            InventoryKitButtonRole role, InventoryUITheme theme, float width = -1f, float height = 50f, string id = null,
            float fontSize = 19f, Sprite iconSprite = null)
        {
            RectTransform rect = Rect(name, parent);
            if (width >= 0f || height >= 0f) Fixed(rect.gameObject, width, height);
            rect.sizeDelta = new Vector2(Mathf.Max(0f, width), Mathf.Max(0f, height));
            var view = rect.gameObject.AddComponent<InventoryKitButton>();
            view.theme = theme;
            view.background = Panel(rect.gameObject, P.Slate(theme), theme, true);
            view.button = rect.gameObject.AddComponent<Button>();
            view.button.targetGraphic = view.background;
            view.outline = Outline(rect, "Outline", P.Rule(theme), theme);

            float textLeft = 16f;
            if (iconSprite != null)
            {
                RectTransform iconRect = Rect("Icon", rect);
                Place(iconRect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(20f, 20f));
                view.icon = Img(iconRect.gameObject, P.Muted(theme));
                view.icon.sprite = iconSprite;
                view.icon.preserveAspect = true;
                textLeft = 46f;
            }

            view.label = Label(rect, "Label", key, fallback, fontSize, P.Text(theme), theme,
                iconSprite != null ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center, true);
            Inset(view.label.rectTransform, textLeft, 0f, 16f, 0f);
            view.ApplyRole(role);
            Accessible(view.button, id ?? name, view.label, fallback);
            if (!string.IsNullOrEmpty(id)) Id(view, id);
            rect.gameObject.AddComponent<InventoryUIFeedback>();
            return view;
        }

        /// <summary>A stat chip ("Weight 4 kg") on a slate pill. Returns its text.</summary>
        public static TMP_Text CreateChip(Transform parent, InventoryUITheme theme)
        {
            RectTransform chip = Rect("Chip", parent);
            Panel(chip.gameObject, P.Slate(theme), theme);
            var fit = chip.gameObject.AddComponent<HorizontalLayoutGroup>();
            fit.padding = new RectOffset(14, 14, 6, 6);
            fit.childControlWidth = fit.childControlHeight = true;
            fit.childForceExpandWidth = fit.childForceExpandHeight = false;
            TMP_Text text = Text(chip, "Text", 18f, P.Muted(theme), theme);
            text.richText = true;
            text.overflowMode = TextOverflowModes.Overflow;
            return text;
        }

        /// <summary>A small diamond used for sockets and the enhancement track.</summary>
        public static Image CreateSocketDiamond(Transform parent, InventoryUITheme theme, float size = 9f)
        {
            RectTransform rect = Rect("Diamond", parent);
            Fixed(rect.gameObject, size, size);
            rect.sizeDelta = new Vector2(size, size);
            Image image = Img(rect.gameObject, P.Muted(theme));
            image.sprite = Diamond(theme, InventoryThemeShape.DiamondOutline);
            image.preserveAspect = true;
            return image;
        }

        public static Image DiamondImage(Transform parent, string name, InventoryThemeShape shape, InventoryPaletteColor color, InventoryUITheme theme, float size)
        {
            RectTransform rect = Rect(name, parent);
            rect.sizeDelta = new Vector2(size, size);
            Image image = Img(rect.gameObject, color);
            image.sprite = Diamond(theme, shape);
            image.preserveAspect = true;
            return image;
        }

        /// <summary>A themed horizontal slider: slate track, gold fill, gold handle.</summary>
        public static Slider Slider(Transform parent, string name, InventoryUITheme theme, string id = null)
        {
            RectTransform rect = Rect(name, parent);
            Fixed(rect.gameObject, -1f, 32f);
            var slider = rect.gameObject.AddComponent<Slider>();
            RectTransform track = Rect("Track", rect);
            Anchor(track, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -4f), new Vector2(0f, 4f));
            Panel(track.gameObject, P.Lift(theme), theme);
            RectTransform fillArea = Rect("Fill Area", rect);
            Anchor(fillArea, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -4f), new Vector2(0f, 4f));
            RectTransform fill = Rect("Fill", fillArea);
            Stretch(fill);
            Panel(fill.gameObject, P.Accent(theme), theme);
            RectTransform handleArea = Rect("Handle Area", rect);
            Inset(handleArea, 10f, 0f, 10f, 0f);
            RectTransform handle = Rect("Handle", handleArea);
            handle.sizeDelta = new Vector2(22f, 22f);
            Image handleImage = Img(handle.gameObject, P.Accent(theme), true);
            handleImage.sprite = Diamond(theme, InventoryThemeShape.DiamondFilled);
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.wholeNumbers = true;
            slider.colors = TintColors(theme);
            Accessible(slider, id ?? name, null, name);
            if (!string.IsNullOrEmpty(id)) Id(slider, id);
            return slider;
        }

        // ─── Window shell ──────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Builds the window shell into <paramref name="root"/>, which becomes a full-screen dimmed layer. The window is
        /// centred, <paramref name="size"/> units, with the header, a body, and the bottom prompt strip.
        /// </summary>
        public static InventoryKitWindow Window(RectTransform root, InventoryUITheme theme, string titleKey, string titleFallback,
            Vector2 size, string id = null, bool dim = true)
        {
            Stretch(root);
            var view = root.gameObject.AddComponent<InventoryKitWindow>();
            view.theme = theme;
            if (dim) Img(root.gameObject, P.Dim(theme), true);
            if (!string.IsNullOrEmpty(id)) Id(view, id);

            view.window = Rect("Window", root);
            Place(view.window, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            Panel(view.window.gameObject, P.Ink(theme), theme, true);

            view.header = Rect("Header", view.window);
            Anchor(view.header, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -HeaderHeight), Vector2.zero);
            Rule(view.header, theme, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1f));

            view.title = Label(view.header, "Title", titleKey, titleFallback, Size(theme, s => s.title), P.Accent(theme), theme,
                TextAlignmentOptions.BottomLeft, true);
            Anchor(view.title.rectTransform, new Vector2(0f, 0.34f), new Vector2(0f, 1f), new Vector2(34f, 0f), new Vector2(330f, 0f));
            view.title.fontStyle = FontStyles.Bold | FontStyles.Italic;
            view.subtitle = Text(view.header, "Subtitle", 17f, P.Muted(theme), theme, TextAlignmentOptions.TopLeft);
            Anchor(view.subtitle.rectTransform, Vector2.zero, new Vector2(0f, 0.34f), new Vector2(34f, 4f), new Vector2(330f, 0f));
            view.subtitle.richText = true;

            view.tabsRoot = Rect("Tabs", view.header);
            Anchor(view.tabsRoot, Vector2.zero, Vector2.one, new Vector2(352f, 0f), new Vector2(-330f, 0f));
            HorizontalLayoutGroup tabs = Row(view.tabsRoot.gameObject, 4f);
            tabs.childForceExpandHeight = true;

            view.headerRight = Rect("Header Right", view.header);
            Anchor(view.headerRight, new Vector2(1f, 0f), Vector2.one, new Vector2(-320f, 0f), new Vector2(-84f, 0f));
            HorizontalLayoutGroup right = Row(view.headerRight.gameObject, 20f, TextAnchor.MiddleRight);
            right.childControlHeight = false;

            view.closeButton = Button(view.header, "Close", null, "×", InventoryKitButtonRole.Secondary, theme, 46f, 46f,
                id != null ? id + ".close" : null, 26f);
            Place((RectTransform)view.closeButton.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-26f, 0f), new Vector2(46f, 46f));
            InventoryUIKit.SetColor(view.closeButton.label, P.Muted(theme));
            view.closeButton.button.navigation = new Navigation { mode = Navigation.Mode.None };

            view.body = Rect("Body", view.window);
            Anchor(view.body, Vector2.zero, Vector2.one, new Vector2(0f, PromptStripHeight), new Vector2(0f, -HeaderHeight));

            RectTransform strip = Rect("Prompt Strip", view.window);
            Anchor(strip, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, PromptStripHeight));
            Rule(strip, theme, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -1f), Vector2.zero);
            RectTransform prompts = Rect("Prompt Bar", strip);
            Place(prompts, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(34f, 0f), new Vector2(800f, 44f));
            var fit = prompts.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            view.promptBar = prompts.gameObject.AddComponent<InventoryPromptBar>();
            view.promptBar.Configure(theme, null);

            view.focusFrame = view.window.gameObject.AddComponent<InventoryFocusFrame>();
            view.focusFrame.Configure(theme, null);
            return view;
        }

        /// <summary>Adds a header tab. Tabs switch with the shoulder buttons, so they are outside the navigation graph.</summary>
        public static InventoryKitTab Tab(InventoryKitWindow window, string key, string fallback, string id = null)
        {
            InventoryUITheme theme = window.theme;
            RectTransform rect = Rect(fallback + " Tab", window.tabsRoot);
            var tab = rect.gameObject.AddComponent<InventoryKitTab>();
            tab.theme = theme;
            Image hit = Img(rect.gameObject, Color.white, true);
            tab.button = rect.gameObject.AddComponent<Button>();
            tab.button.targetGraphic = hit;
            tab.button.colors = TintColors(theme, true);
            tab.button.navigation = new Navigation { mode = Navigation.Mode.None };
            HorizontalLayoutGroup layout = Row(rect.gameObject, 8f, TextAnchor.MiddleCenter);
            layout.padding = new RectOffset(18, 18, 0, 0);
            tab.label = Label(rect, "Label", key, fallback, 24f, P.Muted(theme), theme, TextAlignmentOptions.Center, true);
            tab.label.overflowMode = TextOverflowModes.Overflow;
            tab.count = Text(rect, "Count", 16f, P.Muted(theme), theme, TextAlignmentOptions.Center);
            tab.count.fontStyle = FontStyles.Normal;
            tab.count.overflowMode = TextOverflowModes.Overflow;
            tab.count.gameObject.SetActive(false);
            RectTransform underline = Rect("Underline", rect);
            underline.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Anchor(underline, Vector2.zero, new Vector2(1f, 0f), new Vector2(14f, 0f), new Vector2(-14f, 4f));
            tab.underline = Img(underline.gameObject, P.Accent(theme));
            tab.SetSelected(false);
            Accessible(tab.button, id ?? fallback, tab.label, fallback);
            if (!string.IsNullOrEmpty(id)) Id(tab, id);
            window.tabs.Add(tab);
            return tab;
        }

        // ─── Slot cell ─────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>A slot cell of <paramref name="size"/> units. The root carries a Button for selection.</summary>
        public static InventoryKitSlot Slot(Transform parent, InventoryUITheme theme, float size, string name = "Slot", string id = null)
        {
            RectTransform rect = Rect(name, parent);
            rect.sizeDelta = new Vector2(size, size);
            var slot = rect.gameObject.AddComponent<InventoryKitSlot>();
            slot.theme = theme;
            slot.background = Panel(rect.gameObject, P.EmptyCell(theme), theme, true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = slot.background;
            button.transition = Selectable.Transition.None;

            RectTransform stripe = Rect("Stripe", rect);
            Anchor(stripe, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, size * 0.12f), new Vector2(StripeWidth, -size * 0.12f));
            slot.stripe = Img(stripe.gameObject, P.Muted(theme));

            RectTransform icon = Rect("Icon", rect);
            Inset(icon, size * 0.24f, size * 0.22f, size * 0.24f, size * 0.26f);
            slot.icon = Img(icon.gameObject, Color.white);
            slot.icon.preserveAspect = true;

            slot.quantity = Text(rect, "Quantity", Mathf.Round(size * 0.16f), P.Text(theme), theme, TextAlignmentOptions.BottomRight);
            slot.quantity.fontStyle = FontStyles.Normal;
            Inset(slot.quantity.rectTransform, 8f, 8f, 7f, 4f);

            slot.keyLabel = Text(rect, "Key", Mathf.Round(size * 0.15f), P.Muted(theme), theme, TextAlignmentOptions.TopLeft);
            slot.keyLabel.fontStyle = FontStyles.Normal;
            Inset(slot.keyLabel.rectTransform, 8f, 4f, 8f, 8f);
            slot.keyLabel.gameObject.SetActive(false);

            slot.durabilityTrack = Rect("Durability", rect);
            Anchor(slot.durabilityTrack, Vector2.zero, new Vector2(1f, 0f), new Vector2(14f, 7f), new Vector2(-10f, 12f));
            Img(slot.durabilityTrack.gameObject, P.Shade(theme, 0.55f));
            RectTransform fill = Rect("Fill", slot.durabilityTrack);
            Anchor(fill, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            slot.durabilityFill = Img(fill.gameObject, P.Gain(theme));

            slot.equipped = DiamondImage(rect, "Equipped", InventoryThemeShape.DiamondFilled, P.Accent(theme), theme, 14f);
            Place(slot.equipped.rectTransform, Vector2.one, Vector2.one, new Vector2(-8f, -8f), new Vector2(14f, 14f));

            RectTransform lockRect = Rect("Lock", rect);
            Place(lockRect, Vector2.one, Vector2.one, new Vector2(-7f, -7f), new Vector2(18f, 18f));
            slot.lockIcon = Img(lockRect.gameObject, P.Muted(theme));
            slot.lockIcon.sprite = Diamond(theme, InventoryThemeShape.DiamondDashed);
            slot.lockIcon.preserveAspect = true;

            slot.newDot = DiamondImage(rect, "New", InventoryThemeShape.DiamondFilled, P.Accent(theme), theme, 10f);
            Place(slot.newDot.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -8f), new Vector2(10f, 10f));

            slot.enhancement = Text(rect, "Enhancement", Mathf.Round(size * 0.15f), P.Accent(theme), theme, TextAlignmentOptions.TopLeft, true);
            slot.enhancement.fontStyle = FontStyles.Bold;
            Place(slot.enhancement.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -4f), new Vector2(48f, 22f));
            slot.enhancement.overflowMode = TextOverflowModes.Overflow;

            slot.socketsRoot = Rect("Sockets", rect);
            Place(slot.socketsRoot, Vector2.zero, Vector2.zero, new Vector2(14f, 17f), new Vector2(60f, 10f));
            Row(slot.socketsRoot.gameObject, 5f);

            RectTransform spark = Rect("Enchanted", rect);
            Place(spark, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-7f, 16f), new Vector2(15f, 15f));
            slot.enchant = Img(spark.gameObject, P.Enchant(theme));
            slot.enchant.sprite = Diamond(theme, InventoryThemeShape.DiamondCheck);
            slot.enchant.preserveAspect = true;

            slot.brokenFrame = Outline(rect, "Broken", P.Loss(theme), theme);
            RectTransform sweep = Rect("Cooldown", rect);
            Stretch(sweep);
            slot.cooldown = Panel(sweep.gameObject, P.Shade(theme, 0.66f), theme);
            slot.cooldown.type = Image.Type.Filled;
            slot.cooldown.fillMethod = Image.FillMethod.Radial360;
            slot.cooldown.fillOrigin = (int)Image.Origin360.Top;
            slot.cooldown.fillClockwise = false;
            slot.cooldown.enabled = false;
            slot.cooldownText = Text(rect, "Cooldown Seconds", Mathf.Round(size * 0.2f), P.Text(theme), theme, TextAlignmentOptions.Center, true);
            Stretch(slot.cooldownText.rectTransform);
            slot.cooldownText.gameObject.SetActive(false);
            slot.selection = Outline(rect, "Selection", P.Accent(theme), theme);
            slot.Bind(InventoryKitSlotData.Empty);
            Accessible(button, id ?? name, null, name);
            if (!string.IsNullOrEmpty(id)) Id(slot, id);
            return slot;
        }

        // ─── Rows ──────────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>A list row. Options add a leading check box, a trailing tally pill, or a trailing mini button.</summary>
        public static InventoryKitRow ListRow(Transform parent, InventoryUITheme theme, float height = 80f, bool withCheck = false,
            bool withTally = false, string actionKey = null, string actionFallback = null, string id = null, string name = "Row")
        {
            RectTransform rect = Rect(name, parent);
            Fixed(rect.gameObject, -1f, height);
            var row = rect.gameObject.AddComponent<InventoryKitRow>();
            row.theme = theme;
            row.background = Panel(rect.gameObject, P.Slate(theme), theme, true);
            row.button = rect.gameObject.AddComponent<Button>();
            row.button.targetGraphic = row.background;
            row.button.colors = TintColors(theme);

            float left = 26f;
            RectTransform stripe = Rect("Stripe", rect);
            Anchor(stripe, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 14f), new Vector2(StripeWidth, -14f));
            row.stripe = Img(stripe.gameObject, P.Muted(theme));

            if (withCheck)
            {
                RectTransform check = Rect("Check", rect);
                Place(check, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(left, 0f), new Vector2(24f, 24f));
                row.check = Img(check.gameObject, P.Muted(theme));
                row.check.preserveAspect = true;
                row.SetChecked(false);
                left += 40f;
            }

            RectTransform box = Rect("Icon Box", rect);
            float boxSize = Mathf.Min(58f, height - 18f);
            Place(box, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(left, 0f), new Vector2(boxSize, boxSize));
            row.iconBox = Panel(box.gameObject, P.Lift(theme), theme);
            RectTransform icon = Rect("Icon", box);
            Inset(icon, 8f, 8f, 8f, 8f);
            row.icon = Img(icon.gameObject, Color.white);
            row.icon.preserveAspect = true;
            left += boxSize + 18f;

            float right = 20f;
            if (!string.IsNullOrEmpty(actionFallback))
            {
                row.action = Button(rect, "Action", actionKey, actionFallback, InventoryKitButtonRole.Primary, theme, 96f, 38f,
                    id != null ? id + ".action" : null, 17f);
                Place((RectTransform)row.action.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-right, 0f), new Vector2(96f, 38f));
                right += 110f;
            }

            if (withTally)
            {
                RectTransform pill = Rect("Tally", rect);
                Place(pill, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-right, 0f), new Vector2(120f, 34f));
                Image background = Img(pill.gameObject, P.Accent(theme));
                background.sprite = Diamond(theme, InventoryThemeShape.Pill);
                background.type = Image.Type.Sliced;
                TMP_Text count = Text(pill, "Count", Size(theme, s => s.tally) * 0.85f, P.Accent(theme), theme, TextAlignmentOptions.Center);
                count.fontStyle = FontStyles.Normal;
                Stretch(count.rectTransform);
                row.tally = pill.gameObject.AddComponent<InventoryTallyPill>();
                row.tally.Configure(theme, background, count);
                right += 134f;
            }

            row.trailing = Text(rect, "Trailing", 20f, P.Text(theme), theme, TextAlignmentOptions.MidlineRight, true);
            Anchor(row.trailing.rectTransform, new Vector2(1f, 0f), Vector2.one, new Vector2(-right - 200f, 0f), new Vector2(-right, 0f));
            row.trailing.richText = true;
            row.trailing.gameObject.SetActive(false);

            // Hint chip under the trailing value, sized to its text (SetHint shows it).
            RectTransform hintRoot = Rect("Hint", rect);
            hintRoot.anchorMin = hintRoot.anchorMax = new Vector2(1f, 0.27f);
            hintRoot.pivot = new Vector2(1f, 0.5f);
            hintRoot.anchoredPosition = new Vector2(-right, 0f);
            hintRoot.sizeDelta = new Vector2(0f, 26f);
            row.hintBackground = Img(hintRoot.gameObject, P.Shade(theme, 0.35f));
            var hintLayout = hintRoot.gameObject.AddComponent<HorizontalLayoutGroup>();
            hintLayout.padding = new RectOffset(9, 9, 1, 1);
            hintLayout.childControlWidth = true;
            hintLayout.childControlHeight = true;
            hintLayout.childForceExpandWidth = false;
            hintLayout.childForceExpandHeight = true;
            hintRoot.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            row.hint = Text(hintRoot, "Text", 15f, P.Muted(theme), theme, TextAlignmentOptions.MidlineRight, true);
            row.hint.textWrappingMode = TextWrappingModes.NoWrap;
            row.hint.richText = true;
            row.hintRoot = hintRoot;
            hintRoot.gameObject.SetActive(false);

            row.title = Truncate(Text(rect, "Name", Size(theme, s => s.row), P.Text(theme), theme, TextAlignmentOptions.BottomLeft, true));
            Anchor(row.title.rectTransform, new Vector2(0f, 0.46f), Vector2.one, new Vector2(left, 0f), new Vector2(-right - 10f, 0f));
            row.subtitle = Truncate(Text(rect, "Detail", 18f, P.Muted(theme), theme, TextAlignmentOptions.TopLeft));
            Anchor(row.subtitle.rectTransform, Vector2.zero, new Vector2(1f, 0.46f), new Vector2(left, 0f), new Vector2(-right - 10f, 0f));
            row.subtitle.richText = true;

            row.selection = Outline(rect, "Selection", P.Accent(theme), theme);
            row.selection.enabled = false;
            Accessible(row.button, id ?? name, row.title, name);
            if (!string.IsNullOrEmpty(id)) Id(row, id);
            return row;
        }

        // ─── Modal, toast, switches ────────────────────────────────────────────────────────────────────────────────

        /// <summary>A modal: full-screen dim, a centred panel with a gold top rule, and Cancel and Confirm in its footer.</summary>
        public static InventoryKitModal Modal(Transform parent, string name, InventoryUITheme theme, float width, float height,
            string eyebrowKey, string eyebrowFallback, string confirmKey, string confirmFallback, string cancelKey,
            string cancelFallback, string id = null)
        {
            RectTransform root = Rect(name, parent);
            Stretch(root);
            Img(root.gameObject, P.Dim(theme), true);
            var modal = root.gameObject.AddComponent<InventoryKitModal>();
            modal.theme = theme;
            modal.panel = Rect("Panel", root);
            Place(modal.panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, height));
            Panel(modal.panel.gameObject, P.Ink(theme), theme, true);
            RectTransform rule = Rect("Top Rule", modal.panel);
            Anchor(rule, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -4f), Vector2.zero);
            Img(rule.gameObject, P.Accent(theme));

            modal.eyebrow = Eyebrow(modal.panel, "Eyebrow", eyebrowKey, eyebrowFallback, theme);
            Anchor(modal.eyebrow.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(40f, -62f), new Vector2(-40f, -30f));
            modal.heading = Text(modal.panel, "Heading", 42f, P.Text(theme), theme, TextAlignmentOptions.TopLeft, true);
            Anchor(modal.heading.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(40f, -120f), new Vector2(-40f, -64f));
            modal.message = Text(modal.panel, "Message", 20f, P.Text(theme, 0.85f), theme, TextAlignmentOptions.TopLeft);
            Anchor(modal.message.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(40f, -176f), new Vector2(-40f, -126f));
            modal.message.textWrappingMode = TextWrappingModes.Normal;

            modal.body = Rect("Body", modal.panel);
            Anchor(modal.body, Vector2.zero, Vector2.one, new Vector2(40f, 100f), new Vector2(-40f, -190f));

            RectTransform footer = Rect("Footer", modal.panel);
            Anchor(footer, Vector2.zero, new Vector2(1f, 0f), new Vector2(40f, 26f), new Vector2(-40f, 86f));
            Rule(footer, theme, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, 8f), new Vector2(0f, 9f));
            Row(footer.gameObject, 12f, TextAnchor.MiddleRight);
            modal.cancel = Button(footer, "Cancel", cancelKey, cancelFallback, InventoryKitButtonRole.Ghost, theme, 170f, 54f,
                id != null ? id + ".cancel" : null);
            modal.confirm = Button(footer, "Confirm", confirmKey, confirmFallback, InventoryKitButtonRole.Primary, theme, 210f, 54f,
                id != null ? id + ".confirm" : null);
            if (!string.IsNullOrEmpty(id)) Id(modal, id);
            var group = footer.gameObject.AddComponent<InventoryUINavigationGroup>();
            group.Configure(InventoryUINavigationLayout.HorizontalRow);
            root.gameObject.SetActive(false);
            return modal;
        }

        /// <summary>A toast row for the notification stack.</summary>
        public static InventoryKitToast Toast(Transform parent, InventoryUITheme theme, float width = 560f, float height = 92f)
        {
            RectTransform rect = Rect("Toast", parent);
            Fixed(rect.gameObject, width, height);
            rect.sizeDelta = new Vector2(width, height);
            var toast = rect.gameObject.AddComponent<InventoryKitToast>();
            toast.theme = theme;
            toast.group = rect.gameObject.AddComponent<CanvasGroup>();
            toast.group.blocksRaycasts = false;
            toast.group.interactable = false;
            Panel(rect.gameObject, P.WithAlpha(P.Ink(theme), 0.96f), theme);
            Outline(rect, "Border", P.Rule(theme), theme);

            RectTransform accent = Rect("Accent", rect);
            Anchor(accent, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(8f, 0f));
            toast.accent = Img(accent.gameObject, P.Accent(theme));

            RectTransform box = Rect("Icon Box", rect);
            Place(box, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(54f, 54f));
            Panel(box.gameObject, P.Lift(theme), theme);
            RectTransform icon = Rect("Icon", box);
            Inset(icon, 10f, 10f, 10f, 10f);
            toast.icon = Img(icon.gameObject, Color.white);
            toast.icon.preserveAspect = true;

            toast.title = Text(rect, "Title", 22f, P.Text(theme), theme, TextAlignmentOptions.BottomLeft, true);
            Anchor(toast.title.rectTransform, new Vector2(0f, 0.5f), Vector2.one, new Vector2(98f, 0f), new Vector2(-80f, -8f));
            toast.body = Text(rect, "Body", 18f, P.Muted(theme), theme, TextAlignmentOptions.TopLeft);
            Anchor(toast.body.rectTransform, Vector2.zero, new Vector2(1f, 0.5f), new Vector2(98f, 8f), new Vector2(-20f, -2f));
            toast.timer = Text(rect, "Timer", 16f, P.Muted(theme), theme, TextAlignmentOptions.TopRight);
            toast.timer.fontStyle = FontStyles.Normal;
            Anchor(toast.timer.rectTransform, new Vector2(1f, 0.5f), Vector2.one, new Vector2(-76f, 0f), new Vector2(-18f, -12f));

            toast.drain = Rect("Drain", rect);
            Anchor(toast.drain, Vector2.zero, new Vector2(1f, 0f), new Vector2(8f, 0f), new Vector2(0f, 3f));
            toast.drainImage = Img(toast.drain.gameObject, P.WithAlpha(P.Accent(theme), 0.5f));
            return toast;
        }

        /// <summary>
        /// A vertical scroll area: a masked viewport and a top-anchored content that grows with its layout. The selected
        /// control is kept in view for controller navigation.
        /// </summary>
        public static ScrollRect ScrollArea(Transform parent, string name, InventoryUITheme theme, out RectTransform content)
        {
            RectTransform rect = Rect(name, parent);
            var scroll = rect.gameObject.AddComponent<ScrollRect>();
            RectTransform viewport = Rect("Viewport", rect);
            Stretch(viewport);
            Img(viewport.gameObject, Color.clear, true);
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Rect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = 40f;
            rect.gameObject.AddComponent<InventoryKitScrollFollow>().scroll = scroll;
            return scroll;
        }

        /// <summary>
        /// A thin vertical scrollbar on the right edge of a scroll area. It hides while everything fits, so it only
        /// appears when there is more to read.
        /// </summary>
        public static Scrollbar VerticalScrollbar(ScrollRect scroll, InventoryUITheme theme, float width = 6f)
        {
            if (scroll == null) return null;
            RectTransform bar = Rect("Scrollbar", scroll.transform);
            Anchor(bar, new Vector2(1f, 0f), Vector2.one, new Vector2(-width, 0f), Vector2.zero);
            Img(bar.gameObject, P.WithAlpha(P.Lift(theme), 0.6f), true);
            RectTransform area = Rect("Sliding Area", bar);
            Stretch(area);
            RectTransform handle = Rect("Handle", area);
            Stretch(handle);
            Image handleImage = Img(handle.gameObject, P.Muted(theme), true);
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handleImage;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            // Mouse and touch only: keyboard and controller navigation never stops on it.
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return scrollbar;
        }

        /// <summary>A segmented switch with one option per label.</summary>
        public static InventoryKitSegmented Segmented(Transform parent, InventoryUITheme theme, string[] keys, string[] fallbacks,
            float height = 46f, string id = null)
        {
            RectTransform rect = Rect("Switch", parent);
            Fixed(rect.gameObject, -1f, height);
            Panel(rect.gameObject, P.Slate(theme), theme);
            HorizontalLayoutGroup layout = Row(rect.gameObject, 4f);
            layout.padding = new RectOffset(4, 4, 4, 4);
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            var view = rect.gameObject.AddComponent<InventoryKitSegmented>();
            view.theme = theme;
            for (int i = 0; i < fallbacks.Length; i++)
            {
                InventoryKitButton option = Button(rect, fallbacks[i], keys != null && i < keys.Length ? keys[i] : null, fallbacks[i],
                    InventoryKitButtonRole.Secondary, theme, -1f, -1f, id != null ? id + "." + (i + 1) : null, 18f);
                LayoutElement element = option.GetComponent<LayoutElement>();
                if (element != null) element.flexibleWidth = 1f;
                if (option.outline != null) option.outline.enabled = false;
                RectTransform underline = Rect("Underline", option.transform);
                Anchor(underline, Vector2.zero, new Vector2(1f, 0f), new Vector2(6f, 0f), new Vector2(-6f, 3f));
                view.underlines.Add(Img(underline.gameObject, P.Accent(theme)));
                view.options.Add(option);
            }
            var group = rect.gameObject.AddComponent<InventoryUINavigationGroup>();
            group.Configure(InventoryUINavigationLayout.HorizontalRow);
            if (!string.IsNullOrEmpty(id)) Id(view, id);
            view.Refresh();
            return view;
        }

        /// <summary>A quantity stepper: −, value, +, and Max.</summary>
        public static InventoryKitStepper Stepper(Transform parent, InventoryUITheme theme, string id = null)
        {
            RectTransform rect = Rect("Quantity", parent);
            Fixed(rect.gameObject, 270f, 50f);
            Row(rect.gameObject, 6f);
            var view = rect.gameObject.AddComponent<InventoryKitStepper>();
            view.minus = Button(rect, "Less", null, "-", InventoryKitButtonRole.Secondary, theme, 50f, 50f, id != null ? id + ".less" : null, 26f);
            view.value = Text(rect, "Value", 32f, P.Text(theme), theme, TextAlignmentOptions.Center, true);
            Fixed(view.value.gameObject, 70f, 50f);
            view.plus = Button(rect, "More", null, "+", InventoryKitButtonRole.Secondary, theme, 50f, 50f, id != null ? id + ".more" : null, 26f);
            view.max = Button(rect, "Max", "inventory-v3.kit.max", "Max", InventoryKitButtonRole.Secondary, theme, 80f, 50f, id != null ? id + ".max" : null);
            var group = rect.gameObject.AddComponent<InventoryUINavigationGroup>();
            group.Configure(InventoryUINavigationLayout.HorizontalRow);
            if (!string.IsNullOrEmpty(id)) Id(view, id);
            return view;
        }

        /// <summary>A currency chip.</summary>
        public static InventoryKitCurrencyChip CurrencyChip(Transform parent, InventoryUITheme theme, float fontSize = 22f)
        {
            RectTransform rect = Rect("Currency", parent);
            HorizontalLayoutGroup layout = Row(rect.gameObject, 8f);
            layout.childControlWidth = true;
            rect.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var chip = rect.gameObject.AddComponent<InventoryKitCurrencyChip>();
            chip.theme = theme;
            RectTransform coin = Rect("Coin", rect);
            Fixed(coin.gameObject, fontSize * 0.85f, fontSize * 0.85f);
            chip.coin = Img(coin.gameObject, P.Accent(theme));
            chip.coin.preserveAspect = true;
            chip.amount = Text(rect, "Amount", fontSize, P.Text(theme), theme, TextAlignmentOptions.MidlineLeft, true);
            chip.amount.overflowMode = TextOverflowModes.Overflow;
            chip.delta = Text(rect, "Delta", fontSize * 0.75f, P.Gain(theme), theme);
            chip.delta.fontStyle = FontStyles.Normal;
            chip.delta.overflowMode = TextOverflowModes.Overflow;
            chip.delta.gameObject.SetActive(false);
            return chip;
        }

        /// <summary>A pooled fact list in a vertical layout.</summary>
        public static InventoryKitFacts Facts(Transform parent, InventoryUITheme theme, float rowHeight = 40f, float fontSize = 19f, string name = "Facts")
        {
            RectTransform rect = Rect(name, parent);
            Column(rect.gameObject, 0f);
            rect.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var facts = rect.gameObject.AddComponent<InventoryKitFacts>();
            facts.theme = theme;
            facts.content = rect;
            facts.rowHeight = rowHeight;
            facts.fontSize = fontSize;
            return facts;
        }

        /// <summary>A section eyebrow with an optional italic note on the right, as used above lists and blocks.</summary>
        public static TMP_Text SectionLabel(Transform parent, string key, string fallback, InventoryUITheme theme, out TMP_Text note)
        {
            RectTransform rect = Rect(fallback + " Label", parent);
            Fixed(rect.gameObject, -1f, 32f);
            TMP_Text label = Eyebrow(rect, "Eyebrow", key, fallback, theme);
            Stretch(label.rectTransform);
            note = Text(rect, "Note", 18f, P.Muted(theme), theme, TextAlignmentOptions.MidlineRight);
            Stretch(note.rectTransform);
            note.richText = true;
            return label;
        }
    }
}
