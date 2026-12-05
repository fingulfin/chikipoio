using TMPro;
using UnityEngine;
using UnityEngine.UI;

using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Builds the station window hierarchy from a theme, in 1920×1080 reference units: a dimmed full-screen root, a
    /// 1560×860 window with an 84-unit header, a 516-unit recipe list, a details pane, a footer with quantity and a
    /// hold-to-craft button, a prompt bar, and a gamepad focus frame. Used by the editor setup to bake the window into
    /// the production prefab, and at runtime when a window has not been baked.
    /// </summary>
    public static class InventoryStationWindowBuilder
    {
        public const float WindowWidth = 1560f;
        public const float WindowHeight = 860f;
        public const float HeaderHeight = 84f;
        public const float ListWidth = 516f;
        public const float RowHeight = 76f;
        public const float FooterHeight = 72f;

        /// <summary>Bottom margin of the list and details: room for the prompt strip.</summary>
        private const float BodyBottom = 58f;

        public static InventoryStationWindowView Build(RectTransform root, InventoryUITheme theme)
        {
            var view = root.GetComponent<InventoryStationWindowView>();
            if (view == null) view = root.gameObject.AddComponent<InventoryStationWindowView>();
            view.theme = theme;
            Stretch(root);

            Image dim = Img(root.gameObject, P.Dim(theme));
            dim.raycastTarget = true;

            RectTransform window = Rect("Window", root);
            window.anchorMin = window.anchorMax = new Vector2(0.5f, 0.5f);
            window.sizeDelta = new Vector2(WindowWidth, WindowHeight);
            window.anchoredPosition = new Vector2(0f, 43f);
            Img(window.gameObject, Surface(theme, 0));
            view.window = window;

            BuildHeader(view, window, theme);
            BuildList(view, window, theme);
            Rule(window, theme, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(24f + ListWidth + 24f, BodyBottom),
                new Vector2(24f + ListWidth + 25f, -HeaderHeight - 16f));
            BuildDetail(view, window, theme);

            // In-window prompt bar: a strip along the window's bottom edge, so header tabs have the whole header row and
            // the prompts never cover the HUD.
            RectTransform prompts = Rect("Prompt Bar", window);
            prompts.anchorMin = prompts.anchorMax = Vector2.zero;
            prompts.pivot = Vector2.zero;
            prompts.anchoredPosition = new Vector2(34f, 14f);
            prompts.sizeDelta = new Vector2(600f, 44f);
            var promptFit = prompts.gameObject.AddComponent<ContentSizeFitter>();
            promptFit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            promptFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            view.promptBar = prompts.gameObject.AddComponent<InventoryPromptBar>();
            view.promptBar.Configure(theme, null);

            view.focusFrame = window.gameObject.AddComponent<InventoryFocusFrame>();
            view.focusFrame.Configure(theme, null);
            return view;
        }

        private static void BuildHeader(InventoryStationWindowView view, RectTransform window, InventoryUITheme theme)
        {
            RectTransform header = Rect("Header", window);
            Anchor(header, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -HeaderHeight), Vector2.zero);
            Rule(header, theme, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1f));

            view.title = Text("Title", header, Size(theme, s => s.title), Accent(theme), TextAlignmentOptions.BottomLeft);
            Anchor(view.title.rectTransform, new Vector2(0f, 0.33f), new Vector2(0f, 1f), new Vector2(34f, 0f), new Vector2(420f, -2f));
            view.title.fontStyle = FontStyles.Bold;
            view.subtitle = Eyebrow("Subtitle", header, theme);
            Anchor(view.subtitle.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0.33f), new Vector2(34f, 4f), new Vector2(420f, 0f));

            view.tabsRoot = Rect("Tabs", header);
            Anchor(view.tabsRoot, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(440f, 0f), new Vector2(-420f, 0f));
            var tabs = view.tabsRoot.gameObject.AddComponent<HorizontalLayoutGroup>();
            tabs.spacing = 10f;
            tabs.childAlignment = TextAnchor.MiddleLeft;
            tabs.childControlWidth = tabs.childControlHeight = true;
            tabs.childForceExpandWidth = false;
            tabs.childForceExpandHeight = true;

            view.balance = Text("Balance", header, 20f, Accent(theme), TextAlignmentOptions.MidlineRight);
            Anchor(view.balance.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-400f, 0f), new Vector2(-168f, 0f));
            view.balance.alignment = TextAlignmentOptions.MidlineRight;
            view.balance.fontStyle = FontStyles.Bold;

            view.closeButton = TextButton("Close", header, "Close", theme, 20f);
            RectTransform close = (RectTransform)view.closeButton.transform;
            close.anchorMin = close.anchorMax = new Vector2(1f, 0.5f);
            close.pivot = new Vector2(1f, 0.5f);
            close.anchoredPosition = new Vector2(-28f, 0f);
            close.sizeDelta = new Vector2(120f, 46f);
            view.closeButton.navigation = new Navigation { mode = Navigation.Mode.None };
        }

        /// <summary>Creates a header tab. Tabs switch with the shoulder buttons, so they are not in the navigation graph.</summary>
        public static Button CreateTab(InventoryStationWindowView view, string label)
        {
            InventoryUITheme theme = view.theme;
            Button tab = TextButton(label + " Tab", view.tabsRoot, label, theme, 21f, transparent: true);
            var element = tab.gameObject.AddComponent<LayoutElement>();
            element.minWidth = 90f;
            element.preferredWidth = 36f + label.Length * 13f;
            tab.GetComponentInChildren<TMP_Text>().rectTransform.offsetMin = new Vector2(18f, 0f);
            tab.GetComponentInChildren<TMP_Text>().rectTransform.offsetMax = new Vector2(-18f, 0f);
            RectTransform underline = Rect("Underline", tab.transform);
            Anchor(underline, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(12f, 0f), new Vector2(-12f, 3f));
            Img(underline.gameObject, Accent(theme));
            tab.navigation = new Navigation { mode = Navigation.Mode.None };
            return tab;
        }

        private static void BuildList(InventoryStationWindowView view, RectTransform window, InventoryUITheme theme)
        {
            RectTransform list = Rect("Recipe List", window);
            Anchor(list, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(24f, BodyBottom), new Vector2(24f + ListWidth, -HeaderHeight - 16f));

            RectTransform chips = Rect("Filters", list);
            Anchor(chips, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -40f), Vector2.zero);
            var chipLayout = chips.gameObject.AddComponent<HorizontalLayoutGroup>();
            chipLayout.spacing = 8f;
            chipLayout.childAlignment = TextAnchor.MiddleLeft;
            chipLayout.childControlWidth = chipLayout.childControlHeight = true;
            chipLayout.childForceExpandWidth = chipLayout.childForceExpandHeight = false;
            view.filterChips = new Button[3];
            string[] labels = { "All", "Craftable", "Pinned" };
            for (int i = 0; i < labels.Length; i++)
            {
                Button chip = TextButton(labels[i] + " Filter", chips, labels[i], theme, 16f);
                Image background = chip.GetComponent<Image>();
                if (theme != null && theme.Pill != null) { background.sprite = theme.Pill; background.type = Image.Type.Sliced; }
                var element = chip.gameObject.AddComponent<LayoutElement>();
                element.preferredHeight = 36f;
                element.preferredWidth = 120f;
                view.filterChips[i] = chip;
            }
            view.chipsGroup = chips.gameObject.AddComponent<InventoryUINavigationGroup>();
            view.chipsGroup.Configure(InventoryUINavigationLayout.HorizontalRow);

            var scroll = Rect("Scroll", list);
            Anchor(scroll, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, -52f));
            view.listScroll = scroll.gameObject.AddComponent<ScrollRect>();
            view.listScroll.horizontal = false;
            view.listScroll.movementType = ScrollRect.MovementType.Clamped;
            view.listScroll.scrollSensitivity = 30f;
            RectTransform viewport = Rect("Viewport", scroll);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            Img(viewport.gameObject, Color.clear).raycastTarget = true;
            view.listScroll.viewport = viewport;
            view.listContent = Rect("Content", viewport);
            view.listContent.anchorMin = new Vector2(0f, 1f);
            view.listContent.anchorMax = new Vector2(1f, 1f);
            view.listContent.pivot = new Vector2(0.5f, 1f);
            view.listContent.sizeDelta = Vector2.zero;
            var layout = view.listContent.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.padding = new RectOffset(4, 4, 4, 8);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            view.listContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            view.listScroll.content = view.listContent;
            scroll.gameObject.AddComponent<InventoryKitScrollFollow>().scroll = view.listScroll;
            view.listGroup = view.listContent.gameObject.AddComponent<InventoryUINavigationGroup>();
            view.listGroup.Configure(InventoryUINavigationLayout.VerticalList);

            view.listEmpty = Text("Empty", list, 22f, Muted(theme), TextAlignmentOptions.Center);
            Anchor(view.listEmpty.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -40f), new Vector2(0f, 40f));
            view.listEmpty.textWrappingMode = TextWrappingModes.Normal;
            BuildQueue(view, list, theme);
        }

        /// <summary>Height of the queue panel under the recipe list. The list shrinks by this much while it shows.</summary>
        public const float QueueHeight = 200f;

        private static void BuildQueue(InventoryStationWindowView view, RectTransform list, InventoryUITheme theme)
        {
            RectTransform queue = Rect("Queue", list);
            Anchor(queue, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, QueueHeight));
            Img(queue.gameObject, Surface(theme, 1));
            view.queueRoot = queue;
            view.queueTitle = Eyebrow("Title", queue, theme);
            Anchor(view.queueTitle.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -40f), new Vector2(-170f, -6f));
            view.collectButton = TextButton("Collect All", queue, "Collect all", theme, 16f);
            Anchor((RectTransform)view.collectButton.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-164f, -40f), new Vector2(-10f, -8f));
            Image collectBackground = view.collectButton.GetComponent<Image>();
            if (theme != null && theme.Pill != null) { collectBackground.sprite = theme.Pill; collectBackground.type = Image.Type.Sliced; }
            view.collectLabel = view.collectButton.GetComponentInChildren<TMP_Text>();

            view.queueRowsRoot = Rect("Orders", queue);
            Anchor(view.queueRowsRoot, Vector2.zero, Vector2.one, new Vector2(10f, 10f), new Vector2(-10f, -46f));
            var rowsLayout = view.queueRowsRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            rowsLayout.spacing = 6f;
            rowsLayout.childControlWidth = rowsLayout.childControlHeight = true;
            rowsLayout.childForceExpandWidth = true;
            rowsLayout.childForceExpandHeight = false;
            view.queueEmpty = Text("Empty", queue, 17f, Muted(theme), TextAlignmentOptions.Center);
            Anchor(view.queueEmpty.rectTransform, Vector2.zero, Vector2.one, new Vector2(16f, 10f), new Vector2(-16f, -46f));
            view.queueEmpty.textWrappingMode = TextWrappingModes.Normal;
            view.queueGroup = queue.gameObject.AddComponent<InventoryUINavigationGroup>();
            view.queueGroup.Configure(InventoryUINavigationLayout.VerticalList);
            queue.gameObject.SetActive(false);
        }

        public static InventoryStationQueueRow CreateQueueRow(InventoryStationWindowView view)
        {
            InventoryUITheme theme = view.theme;
            RectTransform rect = Rect("Order", view.queueRowsRoot);
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.preferredHeight = element.minHeight = 44f;
            Img(rect.gameObject, Surface(theme, 2));
            var row = rect.gameObject.AddComponent<InventoryStationQueueRow>();
            row.title = Text("Title", rect, 17f, Primary(theme), TextAlignmentOptions.MidlineLeft);
            Anchor(row.title.rectTransform, Vector2.zero, new Vector2(1f, 1f), new Vector2(12f, 6f), new Vector2(-200f, 0f));
            row.title.fontStyle = FontStyles.Bold;
            row.detail = Text("Detail", rect, 15f, Muted(theme), TextAlignmentOptions.MidlineRight);
            Anchor(row.detail.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-196f, 6f), new Vector2(-92f, 0f));
            RectTransform track = Rect("Track", rect);
            Anchor(track, Vector2.zero, new Vector2(1f, 0f), new Vector2(12f, 4f), new Vector2(-92f, 8f));
            Img(track.gameObject, P.Rule(theme));
            row.fill = Rect("Fill", track);
            Anchor(row.fill, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            Img(row.fill.gameObject, Accent(theme));
            row.cancelButton = TextButton("Cancel", rect, "Cancel", theme, 15f);
            Anchor((RectTransform)row.cancelButton.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-84f, -15f), new Vector2(-6f, 15f));
            return row;
        }

        public static InventoryStationRecipeRow CreateRecipeRow(InventoryStationWindowView view)
        {
            InventoryUITheme theme = view.theme;
            RectTransform rect = Rect("Recipe Row", view.listContent);
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = RowHeight;
            var row = rect.gameObject.AddComponent<InventoryStationRecipeRow>();
            row.background = InventoryUIKit.Img(rect.gameObject, Surface(theme, 1), true);
            row.button = rect.gameObject.AddComponent<Button>();
            row.button.targetGraphic = row.background;
            row.button.colors = RowColors(theme);

            RectTransform stripe = Rect("Stripe", rect);
            Anchor(stripe, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(8f, 12f), new Vector2(14f, -12f));
            row.stripe = Img(stripe.gameObject, Accent(theme));
            RectTransform iconBox = Rect("Icon Box", rect);
            iconBox.anchorMin = iconBox.anchorMax = new Vector2(0f, 0.5f);
            iconBox.pivot = new Vector2(0f, 0.5f);
            iconBox.anchoredPosition = new Vector2(28f, 0f);
            iconBox.sizeDelta = new Vector2(44f, 44f);
            Img(iconBox.gameObject, Surface(theme, 2));
            RectTransform icon = Rect("Icon", iconBox);
            Anchor(icon, Vector2.zero, Vector2.one, new Vector2(6f, 6f), new Vector2(-6f, -6f));
            row.icon = Img(icon.gameObject, Color.white);
            row.icon.preserveAspect = true;
            RectTransform marker = Rect("New", iconBox);
            marker.anchorMin = marker.anchorMax = new Vector2(1f, 1f);
            marker.sizeDelta = new Vector2(10f, 10f);
            row.newMarker = Img(marker.gameObject, Accent(theme));
            if (theme != null && theme.Pill != null) row.newMarker.sprite = theme.Pill;

            row.title = Text("Name", rect, Size(theme, s => s.row), Primary(theme), TextAlignmentOptions.BottomLeft);
            Anchor(row.title.rectTransform, new Vector2(0f, 0.45f), new Vector2(1f, 1f), new Vector2(88f, 0f), new Vector2(-70f, -8f));
            row.title.fontStyle = FontStyles.Bold;
            row.detail = Text("Detail", rect, Size(theme, s => s.caption), Muted(theme), TextAlignmentOptions.TopLeft);
            Anchor(row.detail.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.45f), new Vector2(88f, 8f), new Vector2(-70f, -2f));

            RectTransform pin = Rect("Pin", rect);
            pin.anchorMin = pin.anchorMax = new Vector2(1f, 0.5f);
            pin.anchoredPosition = new Vector2(-35f, 0f);
            pin.sizeDelta = new Vector2(30f, 30f);
            row.pin = Img(pin.gameObject, Muted(theme));
            row.pin.preserveAspect = true;
            return row;
        }

        public static RectTransform CreateCategoryHeader(InventoryStationWindowView view, string label)
        {
            TMP_Text header = Eyebrow("Category", view.listContent, view.theme);
            header.text = label;
            header.margin = new Vector4(22f, 0f, 0f, 0f);
            header.alignment = TextAlignmentOptions.MidlineLeft;
            header.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;
            return header.rectTransform;
        }

        private static void BuildDetail(InventoryStationWindowView view, RectTransform window, InventoryUITheme theme)
        {
            RectTransform detail = Rect("Details", window);
            Anchor(detail, Vector2.zero, Vector2.one, new Vector2(24f + ListWidth + 69f, BodyBottom), new Vector2(-46f, -HeaderHeight - 26f));

            view.meta = Eyebrow("Meta", detail, theme);
            Anchor(view.meta.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -26f), new Vector2(-260f, 0f));
            view.pinChip = TextButton("Pin Chip", detail, "Pin to HUD", theme, 18f, transparent: true);
            RectTransform chip = (RectTransform)view.pinChip.transform;
            Anchor(chip, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-240f, -30f), new Vector2(0f, 0f));
            view.pinChipLabel = view.pinChip.GetComponentInChildren<TMP_Text>();
            view.pinChipLabel.alignment = TextAlignmentOptions.MidlineRight;
            view.pinChipLabel.rectTransform.offsetMax = new Vector2(-30f, 0f);
            RectTransform diamond = Rect("Diamond", chip);
            diamond.anchorMin = diamond.anchorMax = new Vector2(1f, 0.5f);
            diamond.anchoredPosition = new Vector2(-10f, 0f);
            diamond.sizeDelta = new Vector2(18f, 18f);
            view.pinChipDiamond = Img(diamond.gameObject, Accent(theme));
            view.pinChip.navigation = new Navigation { mode = Navigation.Mode.None };

            RectTransform titleRow = Rect("Title Row", detail);
            Anchor(titleRow, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -114f), new Vector2(0f, -38f));
            RectTransform accent = Rect("Accent", titleRow);
            accent.anchorMin = accent.anchorMax = new Vector2(0f, 0.5f);
            accent.pivot = new Vector2(0f, 0.5f);
            accent.sizeDelta = new Vector2(8f, 50f);
            view.accentBar = Img(accent.gameObject, Accent(theme));
            RectTransform frame = Rect("Icon Frame", titleRow);
            frame.anchorMin = frame.anchorMax = new Vector2(0f, 0.5f);
            frame.pivot = new Vector2(0f, 0.5f);
            frame.anchoredPosition = new Vector2(26f, 0f);
            frame.sizeDelta = new Vector2(72f, 72f);
            view.iconFrame = Img(frame.gameObject, Surface(theme, 2));
            RectTransform icon = Rect("Icon", frame);
            Anchor(icon, Vector2.zero, Vector2.one, new Vector2(10f, 10f), new Vector2(-10f, -10f));
            view.icon = Img(icon.gameObject, Color.white);
            view.icon.preserveAspect = true;
            view.detailTitle = Text("Title", titleRow, Size(theme, s => s.heading), Primary(theme), TextAlignmentOptions.MidlineLeft);
            Anchor(view.detailTitle.rectTransform, Vector2.zero, Vector2.one, new Vector2(118f, 0f), Vector2.zero);
            view.detailTitle.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
            view.detailTitle.characterSpacing = 12f;

            view.description = Text("Description", detail, Size(theme, s => s.body), Primary(theme, 0.85f), TextAlignmentOptions.TopLeft);
            Anchor(view.description.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -196f), new Vector2(0f, -126f));
            view.description.textWrappingMode = TextWrappingModes.Normal;
            view.description.overflowMode = TextOverflowModes.Ellipsis;

            RectTransform columns = Rect("Columns", detail);
            Anchor(columns, Vector2.zero, Vector2.one, new Vector2(0f, FooterHeight + 112f), new Vector2(0f, -214f));
            RectTransform left = Rect("Ingredients", columns);
            Anchor(left, Vector2.zero, new Vector2(0.56f, 1f), Vector2.zero, new Vector2(-20f, 0f));
            view.ingredientsLabel = Eyebrow("Label", left, theme);
            view.ingredientsLabel.text = "Ingredients";
            Anchor(view.ingredientsLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -24f), Vector2.zero);
            view.ingredientsRoot = List(left, -34f);
            RectTransform right = Rect("Output", columns);
            Anchor(right, new Vector2(0.56f, 0f), Vector2.one, new Vector2(20f, 0f), Vector2.zero);
            view.outputsLabel = Eyebrow("Label", right, theme);
            view.outputsLabel.text = "Output";
            Anchor(view.outputsLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -24f), Vector2.zero);
            view.outputsRoot = List(right, -34f);
            view.facts = Text("Facts", right, 17f, Muted(theme), TextAlignmentOptions.BottomLeft);
            Anchor(view.facts.rectTransform, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 96f));
            view.facts.textWrappingMode = TextWrappingModes.Normal;
            view.facts.richText = true;

            RectTransform reason = Rect("Reason", detail);
            Anchor(reason, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, FooterHeight + 16f), new Vector2(0f, FooterHeight + 96f));
            Img(reason.gameObject, Surface(theme, 1));
            view.reasonBox = reason.gameObject;
            view.reasonText = Text("Text", reason, 18f, Primary(theme, 0.85f), TextAlignmentOptions.MidlineLeft);
            Anchor(view.reasonText.rectTransform, Vector2.zero, Vector2.one, new Vector2(20f, 6f), new Vector2(-20f, -6f));
            view.reasonText.textWrappingMode = TextWrappingModes.Normal;

            RectTransform minigame = Rect("Minigame", detail);
            Anchor(minigame, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, FooterHeight + 16f), new Vector2(0f, FooterHeight + 96f));
            Img(minigame.gameObject, Surface(theme, 1));
            view.minigameRoot = minigame.gameObject;
            view.minigameTrack = Rect("Track", minigame);
            Anchor(view.minigameTrack, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(20f, -4f), new Vector2(-20f, 20f));
            Img(view.minigameTrack.gameObject, Surface(theme, 2));
            view.perfectZone = Rect("Perfect Zone", view.minigameTrack);
            Stretch(view.perfectZone);
            Img(view.perfectZone.gameObject, WithAlpha(Accent(theme), 0.35f));
            view.marker = Rect("Marker", view.minigameTrack);
            view.marker.anchorMin = view.marker.anchorMax = new Vector2(0f, 0.5f);
            view.marker.sizeDelta = new Vector2(6f, 40f);
            Img(view.marker.gameObject, Primary(theme));
            view.minigameHint = Text("Hint", minigame, 16f, Muted(theme), TextAlignmentOptions.BottomLeft);
            Anchor(view.minigameHint.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.5f), new Vector2(20f, 8f), new Vector2(-20f, -16f));
            minigame.gameObject.SetActive(false);

            RectTransform footer = Rect("Footer", detail);
            Anchor(footer, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, FooterHeight));
            Rule(footer, theme, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -1f), Vector2.zero);
            RectTransform controls = Rect("Controls", footer);
            Stretch(controls);
            var controlLayout = controls.gameObject.AddComponent<HorizontalLayoutGroup>();
            controlLayout.spacing = 8f;
            controlLayout.padding = new RectOffset(0, 0, 14, 0);
            controlLayout.childAlignment = TextAnchor.MiddleLeft;
            controlLayout.childControlWidth = controlLayout.childControlHeight = true;
            controlLayout.childForceExpandWidth = controlLayout.childForceExpandHeight = false;
            view.quantityMinus = FooterButton(controls, "Less", "−", theme, 46f);
            view.quantityValue = Text("Quantity", controls, 28f, Primary(theme), TextAlignmentOptions.Center);
            view.quantityValue.fontStyle = FontStyles.Bold;
            Fixed(view.quantityValue.gameObject, 64f, 46f);
            view.quantityPlus = FooterButton(controls, "More", "+", theme, 46f);
            view.quantityMax = FooterButton(controls, "Max", "Max", theme, 90f);
            view.costText = Text("Cost", controls, 18f, Muted(theme), TextAlignmentOptions.MidlineLeft);
            view.costText.richText = true;
            var costElement = view.costText.gameObject.AddComponent<LayoutElement>();
            costElement.flexibleWidth = 1f;
            costElement.preferredHeight = 46f;

            RectTransform craft = Rect("Craft", controls);
            Fixed(craft.gameObject, 330f, 60f);
            Image craftBackground = InventoryUIKit.Img(craft.gameObject, Accent(theme), true);
            view.craftButton = craft.gameObject.AddComponent<InventoryHoldButton>();
            view.craftButton.targetGraphic = craftBackground;
            view.craftButton.colors = CraftColors(theme);
            RectTransform fill = Rect("Fill", craft);
            Stretch(fill);
            Image fillImage = Img(fill.gameObject, WithAlpha(Surface(theme, 0), 0.22f));
            view.craftButton.Configure(fillImage, 0.9f);
            view.craftLabel = Text("Label", craft, 22f, Surface(theme, 0), TextAlignmentOptions.Center);
            view.craftLabel.fontStyle = FontStyles.Bold;
            Stretch(view.craftLabel.rectTransform);

            view.footerGroup = controls.gameObject.AddComponent<InventoryUINavigationGroup>();
            view.footerGroup.Configure(InventoryUINavigationLayout.HorizontalRow);
        }

        public static InventoryStationLineRow CreateLineRow(InventoryStationWindowView view, RectTransform parent, bool withTally)
        {
            InventoryUITheme theme = view.theme;
            RectTransform rect = Rect("Line", parent);
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = 60f;
            var row = rect.gameObject.AddComponent<InventoryStationLineRow>();
            RectTransform box = Rect("Icon Box", rect);
            box.anchorMin = box.anchorMax = new Vector2(0f, 0.5f);
            box.pivot = new Vector2(0f, 0.5f);
            box.sizeDelta = new Vector2(48f, 48f);
            Img(box.gameObject, Surface(theme, 2));
            RectTransform icon = Rect("Icon", box);
            Anchor(icon, Vector2.zero, Vector2.one, new Vector2(9f, 9f), new Vector2(-9f, -9f));
            row.icon = Img(icon.gameObject, Color.white);
            row.icon.preserveAspect = true;
            row.title = Text("Name", rect, 22f, Primary(theme), TextAlignmentOptions.BottomLeft);
            Anchor(row.title.rectTransform, new Vector2(0f, 0.4f), new Vector2(1f, 1f), new Vector2(62f, 0f), new Vector2(-130f, 0f));
            row.title.fontStyle = FontStyles.Bold;
            row.detail = Text("Detail", rect, 16f, Muted(theme), TextAlignmentOptions.TopLeft);
            Anchor(row.detail.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0.4f), new Vector2(62f, 2f), new Vector2(-130f, 0f));
            if (withTally)
            {
                RectTransform pill = Rect("Tally", rect);
                pill.anchorMin = pill.anchorMax = new Vector2(1f, 0.5f);
                pill.pivot = new Vector2(1f, 0.5f);
                pill.sizeDelta = new Vector2(120f, 36f);
                Image background = Img(pill.gameObject, Accent(theme));
                TMP_Text label = Text("Count", pill, Size(theme, s => s.tally), Accent(theme), TextAlignmentOptions.Center);
                Stretch(label.rectTransform);
                row.tally = pill.gameObject.AddComponent<InventoryTallyPill>();
                row.tally.Configure(theme, background, label);
            }
            else
            {
                row.value = Text("Value", rect, 20f, Accent(theme), TextAlignmentOptions.MidlineRight);
                Anchor(row.value.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-130f, 0f), Vector2.zero);
                row.value.fontStyle = FontStyles.Bold;
            }

            return row;
        }

        // ─── Primitives ────────────────────────────────────────────────────────────────────────────────────────────

        private static RectTransform List(RectTransform parent, float top)
        {
            RectTransform list = Rect("Rows", parent);
            Anchor(list, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, top), new Vector2(0f, top));
            list.pivot = new Vector2(0.5f, 1f);
            var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return list;
        }

        private static Button FooterButton(RectTransform parent, string name, string label, InventoryUITheme theme, float width)
        {
            Button button = TextButton(name, parent, label, theme, 20f);
            Fixed(button.gameObject, width, 46f);
            return button;
        }

        private static Button TextButton(string name, Transform parent, string label, InventoryUITheme theme, float size, bool transparent = false)
        {
            RectTransform rect = Rect(name, parent);
            Image background = InventoryUIKit.Img(rect.gameObject, transparent ? (InventoryPaletteColor)Color.clear : Surface(theme, 1), true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.colors = transparent ? TransparentColors(theme) : RowColors(theme);
            TMP_Text text = Text("Label", rect, size, Primary(theme), TextAlignmentOptions.Center);
            text.text = label;
            text.fontStyle = FontStyles.Bold;
            Stretch(text.rectTransform);
            return button;
        }

        private static TMP_Text Eyebrow(string name, Transform parent, InventoryUITheme theme)
        {
            TMP_Text text = Text(name, parent, Size(theme, s => s.eyebrow), Muted(theme), TextAlignmentOptions.MidlineLeft);
            text.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
            text.characterSpacing = theme != null ? theme.TypeScale.eyebrowSpacing : 28f;
            return text;
        }

        // The station window draws with the shared kit; only its text style (upright, truncating) is its own.
        private static TMP_Text Text(string name, Transform parent, float size, InventoryPaletteColor color, TextAlignmentOptions alignment)
        {
            InventoryStationWindowView view = parent != null ? parent.GetComponentInParent<InventoryStationWindowView>(true) : null;
            TMP_Text text = InventoryUIKit.Text(parent, name, size, color, view != null ? view.theme : null, alignment);
            text.fontStyle = FontStyles.Normal;
            return InventoryUIKit.Truncate(text);
        }

        private static void Rule(RectTransform parent, InventoryUITheme theme, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax) =>
            InventoryUIKit.Rule(parent, theme, anchorMin, anchorMax, offsetMin, offsetMax);

        private static RectTransform Rect(string name, Transform parent) => InventoryUIKit.Rect(name, parent);
        private static Image Img(GameObject target, InventoryPaletteColor color) => InventoryUIKit.Img(target, color);
        private static void Fixed(GameObject target, float width, float height) => InventoryUIKit.Fixed(target, width, height);
        private static void Stretch(RectTransform rect) => InventoryUIKit.Stretch(rect);
        private static void Anchor(RectTransform rect, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax) =>
            InventoryUIKit.Anchor(rect, min, max, offsetMin, offsetMax);

        private static ColorBlock RowColors(InventoryUITheme theme) => InventoryUIKit.TintColors(theme);
        private static ColorBlock TransparentColors(InventoryUITheme theme) => InventoryUIKit.TintColors(theme, true);
        private static ColorBlock CraftColors(InventoryUITheme theme) => P.PrimaryTint();
        private static InventoryPaletteColor WithAlpha(InventoryPaletteColor color, float alpha) => P.WithAlpha(color, alpha);
        private static InventoryPaletteColor Accent(InventoryUITheme theme) => P.Accent(theme);
        private static InventoryPaletteColor Muted(InventoryUITheme theme) => P.Muted(theme);
        private static InventoryPaletteColor Primary(InventoryUITheme theme, float alpha = 1f) => alpha >= 1f ? P.Text(theme) : P.Text(theme, alpha);
        private static InventoryPaletteColor Surface(InventoryUITheme theme, int level) => level == 0 ? P.Ink(theme) : level == 1 ? P.Slate(theme) : P.Lift(theme);

        private static float Size(InventoryUITheme theme, System.Func<InventoryThemeTypeScale, float> pick) =>
            theme != null ? pick(theme.TypeScale) : pick(new InventoryThemeTypeScale());
    }
}
