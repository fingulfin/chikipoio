using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Production UI (v2) vendor dialogue (feature 5): a bottom panel with the portrait, speaker, and typewriter line
    /// (driven by <see cref="InventoryDialogueController"/>), and the Buy, Sell, and Leave choices with their counts. A
    /// vendor with an <see cref="IInventoryVendorConversation"/> skips this panel.
    /// </summary>
    [InventoryDescription("Vendor greeting: Buy, Sell, Leave and standing", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryVendorDialogueScreen : InventoryFeatureScreen
    {
        public const int DialogueFeatureIndex = 5;

        [SerializeField] private RectTransform panel;
        [SerializeField] private Image portrait;
        [SerializeField] private TMP_Text initial;
        [SerializeField] private TMP_Text speaker;
        [SerializeField] private TMP_Text body;
        [SerializeField] private Button advance;
        [SerializeField] private InventoryKitRow buy;
        [SerializeField] private InventoryKitRow sell;
        [SerializeField] private InventoryKitRow leave;
        [SerializeField] private InventoryPromptBar prompts;
        [SerializeField] private RectTransform standingRoot;
        [InventoryShowIf(nameof(standingRoot))]
        [SerializeField] private Image standingMark;
        [InventoryShowIf(nameof(standingRoot))]
        [SerializeField] private TMP_Text standing;

        public override int FeatureIndex => DialogueFeatureIndex;
        public override GameObject FocusRoot => panel != null ? panel.gameObject : gameObject;
        public override Selectable FirstSelectable =>
            Refused && leave != null ? leave.button : buy != null ? buy.button : null;
        /// <summary>True while the vendor refuses service: Buy and Sell are replaced by the reason.</summary>
        public bool Refused { get; private set; }
        /// <summary>The standing line's text, or null when hidden.</summary>
        public string StandingText => standingRoot != null && standingRoot.gameObject.activeSelf && standing != null ? standing.text : null;
        public InventoryKitRow BuyChoice => buy;
        public InventoryKitRow SellChoice => sell;
        public InventoryKitRow LeaveChoice => leave;
        public TMP_Text Body => body;
        public TMP_Text Speaker => speaker;
        public Button AdvanceButton => advance;

        protected override void Awake()
        {
            base.Awake();
            if (buy != null) buy.button.onClick.AddListener(() => features?.ChooseVendorOption(features.ActiveVendor, InventoryVendorChoice.Buy));
            if (sell != null) sell.button.onClick.AddListener(() => features?.ChooseVendorOption(features.ActiveVendor, InventoryVendorChoice.Sell));
            if (leave != null) leave.button.onClick.AddListener(() => features?.ChooseVendorOption(features.ActiveVendor, InventoryVendorChoice.Leave));
        }

        public override void Show()
        {
            base.Show();
            if (prompts != null)
            {
                prompts.Configure(theme, input);
                prompts.SetEntries(Prompts());
            }
        }

        public override bool HandleCommand(InventoryInputCommand command)
        {
            if (command != InventoryInputCommand.QuickTransfer) return false;
            features?.Dialogue?.Advance();
            return true;
        }

        public override void Refresh()
        {
            if (features == null) return;
            string name = features.VendorName;
            if (speaker != null) speaker.text = name;
            Sprite picture = features.VendorPortrait;
            if (portrait != null)
            {
                portrait.sprite = picture;
                portrait.enabled = picture != null;
            }
            if (initial != null)
            {
                initial.gameObject.SetActive(picture == null);
                initial.text = string.IsNullOrWhiteSpace(name) ? "M" : name.Trim().Substring(0, 1).ToUpperInvariant();
            }
            int stock = features.ShopInStockCount;
            int sellable = features.SellableCount;
            string refusal = features.VendorRefusal;
            Refused = refusal != null;
            if (buy != null)
            {
                if (Refused)
                    buy.Bind(null, P.Loss(theme), InventoryLocalization.Get("inventory-v3.vendor.refused", "Won't trade with you"), refusal);
                else
                    buy.Bind(null, P.Accent(theme), InventoryLocalization.Get("inventory-v3.vendor.buy", "Buy"),
                        InventoryLocalization.Format("inventory-v3.vendor.in-stock", stock == 1 ? "{0} item in stock" : "{0} items in stock", stock));
                buy.SetSubtitleColor(Refused ? P.Text(theme, 0.85f) : P.Muted(theme));
                buy.button.interactable = !Refused;
                InventoryUIKit.SetColor(buy.title, Refused ? P.Loss(theme) : P.Text(theme));
            }
            if (sell != null)
            {
                sell.gameObject.SetActive(!Refused);
                sell.Bind(null, P.Gain(theme), InventoryLocalization.Get("inventory-v3.vendor.sell", "Sell"),
                    InventoryLocalization.Format("inventory-v3.vendor.sellable", "{0} sellable", sellable));
            }
            if (leave != null && buy != null && sell != null)
            {
                SetVertical(buy.button, null, Refused ? leave.button : sell.button);
                SetVertical(leave.button, Refused ? null : sell.button, null);
            }
            if (Refused && leave != null && UnityEngine.EventSystems.EventSystem.current != null &&
                UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject == buy?.gameObject)
                leave.button.Select();

            bool hasStanding = features.TryGetVendorStanding(out InventoryVendorStanding standingValue) && !string.IsNullOrEmpty(standingValue.Name);
            if (standingRoot != null) standingRoot.gameObject.SetActive(hasStanding);
            if (hasStanding)
            {
                if (standingMark != null) InventoryUIKit.SetColor(standingMark, (InventoryPaletteColor)standingValue.Color);
                string muted = "#" + ColorUtility.ToHtmlStringRGB(P.Muted(theme));
                string effect = standingValue.EffectText;
                if (standing != null)
                    standing.text = "<b>" + standingValue.Name + "</b> <color=" + muted + ">" +
                                    (string.IsNullOrEmpty(standingValue.Towards) ? string.Empty
                                        : InventoryLocalization.Format("inventory-v3.standing.with", "with {0}", standingValue.Towards)) +
                                    (string.IsNullOrEmpty(effect) ? string.Empty : " · " + effect) + "</color>";
            }
            if (leave != null)
                leave.Bind(null, Color.clear, InventoryLocalization.Get("inventory-v3.vendor.leave", "Leave"), string.Empty);
        }

        protected override IEnumerable<InventoryPromptEntry> Prompts()
        {
            yield return new InventoryPromptEntry("choose", InventoryLocalization.Get("inventory-v3.prompt.choose", "Choose"), "Enter", "A",
                InventoryPromptGlyphStyle.FaceSouth).WithCommands(InventoryInputCommand.Submit);
            yield return new InventoryPromptEntry("next", InventoryLocalization.Get("inventory-v3.prompt.next", "Next line"), "L Shift", "X",
                InventoryPromptGlyphStyle.FaceWest).WithCommands(InventoryInputCommand.QuickTransfer);
            yield return new InventoryPromptEntry("leave", InventoryLocalization.Get("inventory-v3.prompt.leave", "Leave"), "Esc", "B",
                InventoryPromptGlyphStyle.FaceEast).WithCommands(InventoryInputCommand.Cancel);
        }

        /// <summary>Builds the dialogue panel into a screen layer.</summary>
        public static InventoryVendorDialogueScreen Build(RectTransform layer, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Vendor Dialogue", layer);
            InventoryUIKit.Stretch(root);
            var screen = root.gameObject.AddComponent<InventoryVendorDialogueScreen>();

            screen.panel = InventoryUIKit.Rect("Panel", root);
            InventoryUIKit.Anchor(screen.panel, Vector2.zero, new Vector2(1f, 0f), new Vector2(120f, 44f), new Vector2(-120f, 364f));
            InventoryUIKit.Panel(screen.panel.gameObject, P.WithAlpha(P.Ink(theme), 0.96f), theme, true);
            InventoryUIKit.Id(screen.panel, InventoryUIIds.DialogueBox);
            RectTransform rule = InventoryUIKit.Rect("Top Rule", screen.panel);
            InventoryUIKit.Anchor(rule, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -4f), Vector2.zero);
            InventoryUIKit.Img(rule.gameObject, P.Accent(theme));

            // Portrait frame: the vendor's sprite, or its initial.
            RectTransform frame = InventoryUIKit.Rect("Portrait", screen.panel);
            InventoryUIKit.Place(frame, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -34f), new Vector2(190f, 190f));
            InventoryUIKit.Panel(frame.gameObject, P.Lift(theme), theme);
            InventoryUIKit.Outline(frame, "Outline", P.Accent(theme), theme);
            InventoryUIKit.Id(frame, InventoryUIIds.DialoguePortrait);
            RectTransform picture = InventoryUIKit.Rect("Picture", frame);
            InventoryUIKit.Inset(picture, 6f, 6f, 6f, 6f);
            screen.portrait = InventoryUIKit.Img(picture.gameObject, Color.white);
            screen.portrait.preserveAspect = true;
            screen.initial = InventoryUIKit.Text(frame, "Initial", 96f, P.Accent(theme), theme, TextAlignmentOptions.Center, true);
            InventoryUIKit.Stretch(screen.initial.rectTransform);

            // Speaker and line. The line is one big button: A or a click completes it, then moves on.
            const float textLeft = 256f;
            const float choicesWidth = 440f;
            screen.speaker = InventoryUIKit.Text(screen.panel, "Speaker", 20f, P.Accent(theme), theme, TextAlignmentOptions.BottomLeft, true);
            screen.speaker.characterSpacing = 8f;
            InventoryUIKit.Anchor(screen.speaker.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(textLeft, -70f), new Vector2(-choicesWidth - 60f, -30f));
            RectTransform line = InventoryUIKit.Rect("Line", screen.panel);
            InventoryUIKit.Anchor(line, Vector2.zero, Vector2.one, new Vector2(textLeft, 104f), new Vector2(-choicesWidth - 60f, -80f));
            Image hit = InventoryUIKit.Img(line.gameObject, Color.clear, true);
            screen.advance = line.gameObject.AddComponent<Button>();
            screen.advance.targetGraphic = hit;
            screen.advance.transition = Selectable.Transition.None;
            screen.advance.navigation = new Navigation { mode = Navigation.Mode.None };
            InventoryUIKit.Id(screen.advance, InventoryUIIds.DialogueAdvance);
            screen.body = InventoryUIKit.Text(line, "Body", 27f, P.Text(theme), theme, TextAlignmentOptions.TopLeft);
            screen.body.fontStyle = FontStyles.Normal;
            screen.body.textWrappingMode = TextWrappingModes.Normal;
            InventoryUIKit.Stretch(screen.body.rectTransform);

            // Standing with the vendor's faction or person (only for a vendor that reports one).
            screen.standingRoot = InventoryUIKit.Rect("Standing", screen.panel);
            InventoryUIKit.Anchor(screen.standingRoot, Vector2.zero, new Vector2(1f, 0f), new Vector2(textLeft, 64f), new Vector2(-choicesWidth - 60f, 98f));
            RectTransform mark = InventoryUIKit.Rect("Mark", screen.standingRoot);
            InventoryUIKit.Place(mark, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(14f, 14f));
            mark.pivot = new Vector2(0f, 0.5f);
            screen.standingMark = InventoryUIKit.Img(mark.gameObject, P.Gain(theme));
            screen.standingMark.sprite = InventoryUIKit.Diamond(theme, InventoryThemeShape.DiamondFilled);
            screen.standingMark.preserveAspect = true;
            screen.standing = InventoryUIKit.Text(screen.standingRoot, "Text", 19f, P.Text(theme), theme, TextAlignmentOptions.MidlineLeft, true);
            screen.standing.richText = true;
            screen.standing.textWrappingMode = TextWrappingModes.NoWrap;
            screen.standing.overflowMode = TextOverflowModes.Ellipsis;
            InventoryUIKit.Anchor(screen.standing.rectTransform, Vector2.zero, Vector2.one, new Vector2(24f, 0f), Vector2.zero);
            screen.standingRoot.gameObject.SetActive(false);

            RectTransform promptRoot = InventoryUIKit.Rect("Prompt Bar", screen.panel);
            InventoryUIKit.Place(promptRoot, Vector2.zero, Vector2.zero, new Vector2(textLeft, 18f), new Vector2(700f, 40f));
            var fit = promptRoot.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            screen.prompts = promptRoot.gameObject.AddComponent<InventoryPromptBar>();
            screen.prompts.Configure(theme, null);

            // Choices.
            RectTransform choices = InventoryUIKit.Rect("Choices", screen.panel);
            InventoryUIKit.Anchor(choices, new Vector2(1f, 0f), Vector2.one, new Vector2(-choicesWidth - 30f, 28f), new Vector2(-30f, -28f));
            VerticalLayoutGroup column = InventoryUIKit.Column(choices.gameObject, 10f);
            column.childAlignment = TextAnchor.MiddleCenter;
            screen.buy = InventoryUIKit.ListRow(choices, theme, 76f, false, false, null, null, InventoryUIIds.DialogueBuy, "Buy");
            screen.sell = InventoryUIKit.ListRow(choices, theme, 76f, false, false, null, null, InventoryUIIds.DialogueSell, "Sell");
            screen.leave = InventoryUIKit.ListRow(choices, theme, 60f, false, false, null, null, InventoryUIIds.DialogueLeave, "Leave");
            foreach (InventoryKitRow row in new[] { screen.buy, screen.sell, screen.leave })
            {
                if (row.iconBox != null) row.iconBox.gameObject.SetActive(false);
                row.title.rectTransform.offsetMin = new Vector2(28f, row.title.rectTransform.offsetMin.y);
                row.subtitle.rectTransform.offsetMin = new Vector2(28f, row.subtitle.rectTransform.offsetMin.y);
            }
            screen.leave.title.rectTransform.anchorMin = Vector2.zero;
            screen.leave.title.alignment = TextAlignmentOptions.MidlineLeft;
            screen.leave.subtitle.gameObject.SetActive(false);
            InventoryUIKit.SetColor(screen.leave.background, Color.clear);
            InventoryUIKit.Outline(screen.leave.transform, "Ghost", P.Rule(theme), theme);
            SetVertical(screen.buy.button, null, screen.sell.button);
            SetVertical(screen.sell.button, screen.buy.button, screen.leave.button);
            SetVertical(screen.leave.button, screen.sell.button, null);

            root.gameObject.SetActive(false);
            return screen;
        }

        private static void SetVertical(Selectable target, Selectable up, Selectable down) =>
            target.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down };
    }
}
