using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// The upgrade popup panel: a dimmed backdrop, an accent rule, the item (icon in a rarity frame, badge, name), one
    /// result block (level track, enchantment card, sockets, rune word), the stats that changed, what was used, and a
    /// Dismiss button. Built once with the UI kit by <see cref="Build"/>; every graphic carries a palette role.
    /// </summary>
    [InventoryDescription("The upgrade popup panel drawn by the upgrade popup presenter")]
    [DisallowMultipleComponent]
    public sealed class InventoryUpgradePopupView : MonoBehaviour, IInventoryThemeable
    {
        public const float Width = 620f;
        public const float Padding = 36f;
        public const float IconSize = 120f;
        public const int MaxTrackNodes = 20;

        public RectTransform root;
        public Image dim;
        public Button dimButton;
        public RectTransform panel;
        public CanvasGroup panelGroup;
        public Image accentRule;
        public Image eyebrowMark;
        public TMP_Text eyebrow;
        public TMP_Text counter;
        public Image iconFrame;
        public Image iconGlow;
        public Image icon;
        public Image badge;
        public TMP_Text badgeText;
        public TMP_Text title;
        public TMP_Text subtitle;
        public RectTransform body;
        public RectTransform levelBlock;
        public TMP_Text levelLabel;
        public TMP_Text levelValue;
        public RectTransform track;
        public TMP_Text chance;
        public Image reasonBox;
        public Image reasonMark;
        public TMP_Text reasonText;
        public Image enchantCard;
        public Image enchantIconFrame;
        public Image enchantIcon;
        public TMP_Text enchantName;
        public TMP_Text enchantDescription;
        public TMP_Text replacedText;
        public RectTransform socketBlock;
        public TMP_Text socketLabel;
        public TMP_Text socketValue;
        public RectTransform socketRow;
        public Image wordBlock;
        public TMP_Text wordEyebrow;
        public TMP_Text wordName;
        public TMP_Text wordBonus;
        public TMP_Text wordSequence;
        public InventoryKitFacts stats;
        public TMP_Text consumedText;
        public InventoryPromptBar prompts;
        public InventoryKitButton dismiss;
        public InventoryUITheme theme;

        private readonly List<Image> trackNodes = new List<Image>();
        private readonly List<Image> socketCells = new List<Image>();
        private readonly List<TMP_Text> socketGlyphs = new List<TMP_Text>();
        private readonly StringBuilder builder = new StringBuilder(96);
        private Image newNode;
        private Image newSocket;
        private float shownAt;

        public bool IsOpen => root != null && root.gameObject.activeSelf;
        public InventoryPaletteColor Accent { get; private set; }

        public void ApplyTheme(InventoryUITheme value) => theme = value;

        // ─── Binding ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Fills the panel for <paramref name="report"/>. <paramref name="index"/> and <paramref name="total"/> drive the "1 / 2" counter.</summary>
        public void Bind(InventoryUpgradeReport report, int index, int total)
        {
            newNode = null;
            newSocket = null;
            Accent = AccentFor(report);
            InventoryUIKit.SetColor(accentRule, Accent);
            InventoryUIKit.SetColor(eyebrowMark, Accent);
            InventoryUIKit.SetColor(eyebrow, Accent);
            eyebrow.text = EyebrowText(report);
            counter.gameObject.SetActive(total > 1);
            counter.text = $"{index} / {total}";

            InventoryPaletteColor rarity = P.Rarity(theme, report.Rarity);
            InventoryUIKit.SetColor(iconFrame, rarity);
            icon.sprite = report.Icon;
            icon.enabled = report.Icon != null;
            icon.color = report.IsDestroyed ? (Color)P.Muted(theme) : (Color)P.Text(theme);
            iconGlow.gameObject.SetActive(!report.IsFailure || report.Outcome == InventoryUpgradeOutcome.ProtectedByCharm);
            InventoryUIKit.SetColor(iconGlow, P.WithAlpha(Accent, 0.15f));
            string badgeValue = BadgeText(report);
            badge.gameObject.SetActive(!string.IsNullOrEmpty(badgeValue));
            badgeText.text = badgeValue;
            InventoryUIKit.SetColor(badge, Accent);
            InventoryUIKit.SetColor(badgeText, P.OnAccent(theme));

            title.text = TitleText(report);
            subtitle.text = SubtitleText(report, rarity);

            BindEnhance(report);
            BindEnchant(report);
            BindSockets(report);
            BindCraft(report);
            BindStats(report);
            BindConsumed(report);

            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            shownAt = Time.unscaledTime;
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
        }

        public void Hide()
        {
            if (root != null) root.gameObject.SetActive(false);
        }

        /// <summary>Fades Dismiss's label while the input lock runs. It stays selectable so it can take focus at once.</summary>
        public void SetLocked(bool locked)
        {
            if (dismiss != null && dismiss.label != null) dismiss.label.canvasRenderer.SetAlpha(locked ? 0.55f : 1f);
        }

        private void Update()
        {
            if (!IsOpen) return;
            bool still = InventoryMotion.Reduced(theme);
            float t = Time.unscaledTime - shownAt;
            // A short settle as it opens, then a slow pulse on what changed. Reduce Motion keeps it still.
            float settle = still ? 1f : Mathf.Clamp01(t / 0.22f);
            panel.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, 1f - (1f - settle) * (1f - settle));
            panelGroup.alpha = Mathf.Clamp01(t / 0.15f);
            float pulse = still ? 1f : 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(t * 2.6f));
            if (iconGlow.gameObject.activeSelf)
            {
                iconGlow.rectTransform.localScale = Vector3.one * (still ? 1f : 1f + 0.06f * Mathf.Sin(t * 2.2f));
                iconGlow.canvasRenderer.SetAlpha(pulse);
            }
            if (newNode != null) newNode.rectTransform.localScale = Vector3.one * (still ? 1f : 1f + 0.18f * Mathf.Abs(Mathf.Sin(t * 3f)));
            if (newSocket != null) newSocket.canvasRenderer.SetAlpha(pulse);
        }

        private void BindEnhance(InventoryUpgradeReport report)
        {
            bool enhance = report.Kind == InventoryUpgradeKind.Enhance;
            levelBlock.gameObject.SetActive(enhance && !report.IsDestroyed && report.MaxLevel > 0);
            chance.gameObject.SetActive(enhance && report.IsFailure);
            reasonBox.gameObject.SetActive(enhance && report.IsFailure);
            if (!enhance) return;

            levelLabel.text = InventoryLocalization.Get("inventory-v3.upgrade-popup.level", "ENHANCEMENT LEVEL");
            levelValue.text = $"{report.ResultingLevel} / {report.MaxLevel}";
            int count = Mathf.Clamp(report.MaxLevel, 0, MaxTrackNodes);
            while (trackNodes.Count < count) trackNodes.Add(CreateNode(track, 18f));
            for (int i = 0; i < trackNodes.Count; i++)
            {
                Image node = trackNodes[i];
                bool used = i < count;
                node.gameObject.SetActive(used);
                node.rectTransform.localScale = Vector3.one;
                if (!used) continue;
                int level = i + 1;
                bool filled = level <= report.ResultingLevel;
                bool isNew = report.Outcome == InventoryUpgradeOutcome.Upgraded && level == report.ResultingLevel;
                bool lost = report.Outcome == InventoryUpgradeOutcome.Dropped && level == report.PreviousLevel;
                bool risky = !filled && report.FirstRiskyLevel > 0 && level >= report.FirstRiskyLevel;
                node.sprite = InventoryUIKit.Diamond(theme, filled ? InventoryThemeShape.DiamondFilled
                    : lost ? InventoryThemeShape.DiamondDashed : InventoryThemeShape.DiamondOutline);
                InventoryUIKit.SetColor(node, filled ? P.Accent(theme) : lost ? P.Loss(theme) : risky ? P.WithAlpha(P.Loss(theme), 0.55f) : P.Lift(theme));
                if (isNew) newNode = node;
            }

            if (!report.IsFailure) return;
            chance.text = InventoryLocalization.Format("inventory-v3.upgrade-popup.chance", "Chance {0}  ·  Level +{1} → +{2}",
                Mathf.RoundToInt(report.SuccessChance * 100f) + "%", report.PreviousLevel, report.PreviousLevel + 1);
            bool saved = report.Outcome == InventoryUpgradeOutcome.ProtectedByCharm;
            InventoryPaletteColor tone = saved ? P.Info(theme) : P.Loss(theme);
            InventoryUIKit.SetColor(reasonBox, P.WithAlpha(tone, 0.12f));
            InventoryUIKit.SetColor(reasonMark, tone);
            reasonMark.sprite = InventoryUIKit.Diamond(theme, saved ? InventoryThemeShape.DiamondCheck : InventoryThemeShape.DiamondDashed);
            InventoryUIKit.SetColor(reasonText, P.Mix(tone, P.Text(theme), 0.45f));
            reasonText.text = ReasonText(report);
        }

        private void BindEnchant(InventoryUpgradeReport report)
        {
            bool enchant = report.Kind == InventoryUpgradeKind.Enchant;
            enchantCard.gameObject.SetActive(enchant);
            replacedText.gameObject.SetActive(enchant && report.Outcome == InventoryUpgradeOutcome.ReplacedEnchantment);
            if (!enchant) return;
            InventoryEnchantmentDefinition definition = report.Enchantment;
            InventoryPaletteColor tone = P.Enchant(theme);
            InventoryUIKit.SetColor(enchantCard, P.WithAlpha(tone, 0.1f));
            InventoryUIKit.SetColor(enchantIconFrame, P.WithAlpha(tone, 0.18f));
            Sprite sprite = EnchantIcon(definition);
            enchantIcon.sprite = sprite;
            enchantIcon.enabled = sprite != null;
            InventoryUIKit.SetColor(enchantIcon, tone);
            enchantName.text = definition != null ? definition.DisplayName : report.ModificationsAfter.EnchantmentId;
            InventoryUIKit.SetColor(enchantName, tone);
            string description = definition != null ? definition.Description : string.Empty;
            enchantDescription.text = description;
            enchantDescription.gameObject.SetActive(!string.IsNullOrWhiteSpace(description));
            if (replacedText.gameObject.activeSelf) replacedText.alignment = TextAlignmentOptions.Left;
            if (replacedText.gameObject.activeSelf)
                replacedText.text = InventoryLocalization.Format("inventory-v3.upgrade-popup.replaced", "Replaced <s><color=#{0}>{1}</color></s>. Only one enchantment per item.",
                    ColorUtility.ToHtmlStringRGB(P.Loss(theme)), report.ReplacedEnchantmentName);
        }

        private void BindSockets(InventoryUpgradeReport report)
        {
            bool socket = report.Kind == InventoryUpgradeKind.Socket;
            socketBlock.gameObject.SetActive(socket && report.SocketsTotal > 0);
            wordBlock.gameObject.SetActive(socket && report.RuneWord != null);
            if (!socket) return;
            socketLabel.text = report.IsRune
                ? InventoryLocalization.Get("inventory-v3.upgrade-popup.rune-slots", "RUNE SLOTS")
                : InventoryLocalization.Get("inventory-v3.upgrade-popup.sockets", "SOCKETS");
            socketValue.text = InventoryLocalization.Format("inventory-v3.upgrade-popup.filled", "{0} / {1} filled", report.SocketsFilled, report.SocketsTotal);
            int count = Mathf.Clamp(report.SocketsTotal, 0, 8);
            while (socketCells.Count < count) CreateSocketCell();
            InventoryModificationCatalog catalog = report.Catalog != null ? report.Catalog : InventoryLootRuntime.ModificationCatalog;
            IReadOnlyList<string> ids = report.IsRune ? report.ModificationsAfter.RuneIds : report.ModificationsAfter.GemIds;
            int newIndex = report.IsRune ? report.SocketsFilled - 1 : report.SocketIndex;
            for (int i = 0; i < socketCells.Count; i++)
            {
                bool used = i < count;
                socketCells[i].transform.parent.gameObject.SetActive(used);
                if (!used) continue;
                string id = i < ids.Count ? ids[i] : string.Empty;
                bool filled = !string.IsNullOrEmpty(id);
                bool isNew = i == newIndex;
                InventorySocketableDefinition definition = filled && catalog != null ? catalog.GetSocketable(id) : null;
                if (isNew && report.Socketable != null) definition = report.Socketable;
                socketCells[i].sprite = InventoryUIKit.Diamond(theme, filled ? InventoryThemeShape.DiamondFilled : InventoryThemeShape.DiamondDashed);
                InventoryUIKit.SetColor(socketCells[i], isNew ? P.Accent(theme) : filled ? P.Lift(theme) : P.Lift(theme));
                socketCells[i].canvasRenderer.SetAlpha(1f);
                socketGlyphs[i].text = filled ? (definition != null ? definition.Glyph : id.Substring(0, 1).ToUpperInvariant()) : string.Empty;
                InventoryUIKit.SetColor(socketGlyphs[i], isNew ? P.OnAccent(theme) : P.Text(theme));
                if (isNew) newSocket = socketCells[i];
            }

            if (report.RuneWord == null) return;
            InventoryUIKit.SetColor(wordBlock, P.Mix(P.Ink(theme), P.Accent(theme), 0.12f)); // solid: alpha reads too strong in linear colour
            wordEyebrow.text = InventoryLocalization.Get("inventory-v3.upgrade-popup.rune-word", "RUNE WORD");
            wordName.text = report.RuneWord.DisplayName;
            wordBonus.text = report.RuneWord.WordBonus.Summary();
            wordBonus.gameObject.SetActive(!string.IsNullOrWhiteSpace(wordBonus.text));
            builder.Clear();
            foreach (InventorySocketableDefinition rune in report.RuneWord.Sequence)
            {
                if (rune == null) continue;
                if (builder.Length > 0) builder.Append(" + ");
                builder.Append(rune.Glyph);
            }
            wordSequence.text = builder.ToString();
        }

        private void BindCraft(InventoryUpgradeReport report)
        {
            if (report.Kind != InventoryUpgradeKind.Craft) return;
            // Byproducts use the muted line the enchant uses for "Replaced".
            builder.Clear();
            foreach (InventoryProducedItem extra in report.Byproducts)
            {
                if (builder.Length > 0) builder.Append(", ");
                builder.Append(extra.Item.DisplayName).Append(" \u00d7").Append(extra.Quantity);
            }
            replacedText.gameObject.SetActive(builder.Length > 0);
            if (builder.Length > 0)
            {
                replacedText.alignment = TextAlignmentOptions.Center;
                replacedText.text = InventoryLocalization.Format("inventory-v3.upgrade-popup.also-made", "Also made  {0}", builder.ToString());
            }
        }

        private void BindStats(InventoryUpgradeReport report)
        {
            stats.Begin();
            foreach (InventoryItemComparison.Line line in report.StatLines)
                stats.Add(line.Name, InventoryItemComparison.Format(line, theme));
            stats.End();
            stats.gameObject.SetActive(stats.Count > 0);
        }

        private void BindConsumed(InventoryUpgradeReport report)
        {
            builder.Clear();
            foreach (InventoryUpgradeCost cost in report.Consumed)
            {
                if (builder.Length > 0) builder.Append("    ");
                if (cost.IsCurrency) builder.Append(cost.Amount).Append(' ').Append(cost.Name);
                else builder.Append(cost.Amount).Append(" × ").Append(cost.Name);
            }
            consumedText.gameObject.SetActive(builder.Length > 0);
            if (builder.Length > 0)
                consumedText.text = InventoryLocalization.Format("inventory-v3.upgrade-popup.used", "Used  {0}", builder.ToString());
        }

        // ─── Text ───────────────────────────────────────────────────────────────────────────────────────────────

        public InventoryPaletteColor AccentFor(InventoryUpgradeReport report)
        {
            switch (report.Outcome)
            {
                case InventoryUpgradeOutcome.Kept:
                case InventoryUpgradeOutcome.Dropped:
                case InventoryUpgradeOutcome.Destroyed: return P.Loss(theme);
                case InventoryUpgradeOutcome.ProtectedByCharm: return P.Info(theme);
                case InventoryUpgradeOutcome.Enchanted:
                case InventoryUpgradeOutcome.ReplacedEnchantment: return P.Enchant(theme);
                case InventoryUpgradeOutcome.GemSocketed:
                case InventoryUpgradeOutcome.RuneSocketed: return P.Text(theme);
                default: return P.Accent(theme);
            }
        }

        public static string EyebrowText(InventoryUpgradeReport report)
        {
            switch (report.Outcome)
            {
                case InventoryUpgradeOutcome.Upgraded: return InventoryLocalization.Get("inventory-v3.upgrade-popup.enhanced", "ENHANCED");
                case InventoryUpgradeOutcome.Kept:
                case InventoryUpgradeOutcome.Dropped: return InventoryLocalization.Get("inventory-v3.upgrade-popup.failed", "ENHANCEMENT FAILED");
                case InventoryUpgradeOutcome.ProtectedByCharm: return InventoryLocalization.Format("inventory-v3.upgrade-popup.charm-used", "{0} USED",
                    report.ProtectionItem != null ? report.ProtectionItem.DisplayName.ToUpperInvariant() : "CHARM");
                case InventoryUpgradeOutcome.Destroyed: return InventoryLocalization.Get("inventory-v3.upgrade-popup.destroyed", "ITEM DESTROYED");
                case InventoryUpgradeOutcome.Enchanted:
                case InventoryUpgradeOutcome.ReplacedEnchantment: return InventoryLocalization.Get("inventory-v3.upgrade-popup.enchanted", "ENCHANTED");
                case InventoryUpgradeOutcome.GemSocketed: return InventoryLocalization.Get("inventory-v3.upgrade-popup.gem-socketed", "GEM SOCKETED");
                case InventoryUpgradeOutcome.Crafted: return InventoryLocalization.Get("inventory-v3.upgrade-popup.crafted", "CRAFTED");
                case InventoryUpgradeOutcome.PerfectCraft: return InventoryLocalization.Get("inventory-v3.upgrade-popup.perfect-craft", "PERFECT CRAFT");
                case InventoryUpgradeOutcome.RuneSocketed: return InventoryLocalization.Get("inventory-v3.upgrade-popup.rune-socketed", "RUNE SOCKETED");
                default: return InventoryLocalization.Get("inventory-v3.upgrade-popup.rune-word-complete", "RUNE WORD COMPLETE");
            }
        }

        public static string BadgeText(InventoryUpgradeReport report)
        {
            if (report.IsDestroyed) return string.Empty;
            if (report.Kind == InventoryUpgradeKind.Craft) return report.Quantity > 1 ? "\u00d7" + report.Quantity : string.Empty;
            if (report.Kind == InventoryUpgradeKind.Enhance) return report.ResultingLevel > 0 ? "+" + report.ResultingLevel : string.Empty;
            if (report.Kind == InventoryUpgradeKind.Socket && report.SocketsTotal > 0 && report.SocketsFilled >= report.SocketsTotal)
                return InventoryLocalization.Get("inventory-v3.upgrade-popup.full", "FULL");
            return string.Empty;
        }

        private string TitleText(InventoryUpgradeReport report)
        {
            if (report.IsDestroyed) return report.DisplayNameBefore;
            string name = report.Item != null ? report.Item.DisplayName : report.DisplayNameAfter;
            string accent = "#" + ColorUtility.ToHtmlStringRGB(Accent);
            switch (report.Kind)
            {
                case InventoryUpgradeKind.Enhance:
                    return report.ResultingLevel > 0 ? $"{name} <color={accent}>+{report.ResultingLevel}</color>" : name;
                case InventoryUpgradeKind.Enchant:
                    return report.Enchantment != null
                        ? InventoryLocalization.Format("inventory-v3.upgrade-popup.title-enchanted", "{0} <color={2}>of {1}</color>", report.DisplayNameAfter,
                            report.Enchantment.DisplayName, accent)
                        : report.DisplayNameAfter;
                default:
                    if (report.RuneWord == null) return report.DisplayNameAfter;
                    string suffix = " · " + report.RuneWord.DisplayName;
                    string plain = report.DisplayNameAfter.EndsWith(suffix)
                        ? report.DisplayNameAfter.Substring(0, report.DisplayNameAfter.Length - suffix.Length)
                        : report.DisplayNameAfter;
                    return $"{plain} <color={accent}>· {report.RuneWord.DisplayName}</color>";
            }
        }

        private string SubtitleText(InventoryUpgradeReport report, InventoryPaletteColor rarity)
        {
            string rarityName = report.Item != null ? report.Item.Rarity.ToString() : string.Empty;
            string category = report.Item != null ? report.Item.Category.ToString() : string.Empty;
            string muted = "#" + ColorUtility.ToHtmlStringRGB(P.Muted(theme));
            return $"<color=#{ColorUtility.ToHtmlStringRGB(rarity)}><b>{rarityName}</b></color><color={muted}>  ·  {category}</color>";
        }

        private static string ReasonText(InventoryUpgradeReport report)
        {
            switch (report.Outcome)
            {
                case InventoryUpgradeOutcome.Dropped:
                    return InventoryLocalization.Format("inventory-v3.upgrade-popup.reason-dropped",
                        "The attempt failed and the item dropped from +{0} to +{1}.{2}", report.PreviousLevel, report.ResultingLevel,
                        report.ProtectionItem != null
                            ? " " + InventoryLocalization.Format("inventory-v3.upgrade-popup.reason-prevent", "A {0} prevents this.", report.ProtectionItem.DisplayName)
                            : string.Empty);
                case InventoryUpgradeOutcome.ProtectedByCharm:
                    return InventoryLocalization.Format("inventory-v3.upgrade-popup.reason-charm",
                        "The attempt failed, but your {0} kept the item at +{1}. The {0} was used up.",
                        report.ProtectionItem != null ? report.ProtectionItem.DisplayName : "charm", report.ResultingLevel);
                case InventoryUpgradeOutcome.Destroyed:
                    return InventoryLocalization.Format("inventory-v3.upgrade-popup.reason-destroyed", "The attempt failed and {0} was destroyed.",
                        report.DisplayNameBefore);
                default:
                    return report.FirstRiskyLevel > 0 && report.PreviousLevel + 1 < report.FirstRiskyLevel
                        ? InventoryLocalization.Format("inventory-v3.upgrade-popup.reason-kept-safe",
                            "The attempt failed. The materials were used, but the item keeps +{0}. Below +{1} a failure never lowers the level.",
                            report.ResultingLevel, report.FirstRiskyLevel)
                        : InventoryLocalization.Format("inventory-v3.upgrade-popup.reason-kept",
                            "The attempt failed. The materials were used, but the item keeps +{0}.", report.ResultingLevel);
            }
        }

        private static Sprite EnchantIcon(InventoryEnchantmentDefinition definition)
        {
            if (definition == null) return null;
            foreach (InventoryStatusEffectApplication hit in definition.OnHitEffects)
                if (hit?.effect != null && hit.effect.Icon != null) return hit.effect.Icon;
            foreach (InventoryStatusEffectApplication grant in definition.GrantsWhileEquipped)
                if (grant?.effect != null && grant.effect.Icon != null) return grant.effect.Icon;
            return definition.Icon;
        }

        // ─── Building ───────────────────────────────────────────────────────────────────────────────────────────

        private Image CreateNode(Transform parent, float size)
        {
            Image node = InventoryUIKit.DiamondImage(parent, "Level", InventoryThemeShape.DiamondOutline, P.Lift(theme), theme, size);
            InventoryUIKit.Fixed(node.gameObject, size, size);
            node.preserveAspect = true;
            return node;
        }

        private void CreateSocketCell()
        {
            RectTransform cell = InventoryUIKit.Rect("Socket", socketRow);
            InventoryUIKit.Fixed(cell.gameObject, 58f, 58f);
            Image diamond = InventoryUIKit.DiamondImage(cell, "Diamond", InventoryThemeShape.DiamondDashed, P.Lift(theme), theme, 50f);
            InventoryUIKit.Place(diamond.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50f, 50f));
            diamond.preserveAspect = true;
            TMP_Text glyph = InventoryUIKit.Text(cell, "Glyph", 19f, P.Text(theme), theme, TextAlignmentOptions.Center, true);
            glyph.fontStyle = FontStyles.Bold; // upright: italic run glyphs such as "El" run together
            glyph.characterSpacing = 4f;
            InventoryUIKit.Stretch(glyph.rectTransform);
            socketCells.Add(diamond);
            socketGlyphs.Add(glyph);
        }

        private static TMP_Text Wrapping(TMP_Text text)
        {
            text.textWrappingMode = TextWrappingModes.Normal;
            text.richText = true;
            return text;
        }

        private static RectTransform Column(Transform parent, string name, float spacing, TextAnchor alignment = TextAnchor.UpperCenter)
        {
            RectTransform rect = InventoryUIKit.Rect(name, parent);
            VerticalLayoutGroup column = InventoryUIKit.Column(rect.gameObject, spacing);
            column.childAlignment = alignment;
            column.childForceExpandWidth = true;
            return rect;
        }

        private static RectTransform LabelRow(Transform parent, string name, InventoryUITheme theme, out TMP_Text label, out TMP_Text value)
        {
            RectTransform row = InventoryUIKit.Rect(name, parent);
            InventoryUIKit.Row(row.gameObject, 8f, TextAnchor.MiddleLeft).childForceExpandWidth = false;
            InventoryUIKit.Fixed(row.gameObject, -1f, 24f);
            label = InventoryUIKit.Text(row, "Label", 15f, P.Muted(theme), theme, TextAlignmentOptions.MidlineLeft, true);
            label.characterSpacing = 6f;
            label.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
            label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            value = InventoryUIKit.Text(row, "Value", 16f, P.Muted(theme), theme, TextAlignmentOptions.MidlineRight);
            return row;
        }

        /// <summary>Builds the popup under <paramref name="parent"/> (the Modal Layer). It starts hidden.</summary>
        public static InventoryUpgradePopupView Build(RectTransform parent, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Upgrade Popup", parent);
            InventoryUIKit.Stretch(root);
            var view = root.gameObject.AddComponent<InventoryUpgradePopupView>();
            view.theme = theme;
            view.root = root;
            InventoryUIKit.Id(view, InventoryUIIds.UpgradePopup);
            view.dim = InventoryUIKit.Img(root.gameObject, P.Dim(theme), true);
            view.dimButton = root.gameObject.AddComponent<Button>();
            view.dimButton.transition = Selectable.Transition.None;
            view.dimButton.navigation = new Navigation { mode = Navigation.Mode.None };

            // The panel: a solid ink card that grows to fit what it shows.
            view.panel = InventoryUIKit.Rect("Panel", root);
            InventoryUIKit.Place(view.panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Width, 400f));
            InventoryUIKit.Img(view.panel.gameObject, P.Ink(theme), true);
            view.panelGroup = view.panel.gameObject.AddComponent<CanvasGroup>();
            VerticalLayoutGroup panelColumn = InventoryUIKit.Column(view.panel.gameObject, 0f);
            panelColumn.childForceExpandWidth = true;
            view.panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Image outline = InventoryUIKit.Outline(view.panel, "Outline", P.Rule(theme), theme);
            outline.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            RectTransform rule = InventoryUIKit.Rect("Accent Rule", view.panel);
            InventoryUIKit.Fixed(rule.gameObject, -1f, 4f);
            view.accentRule = InventoryUIKit.Img(rule.gameObject, P.Accent(theme));

            // Top: eyebrow, the item, its name.
            RectTransform top = Column(view.panel, "Top", 8f);
            top.GetComponent<VerticalLayoutGroup>().padding = new RectOffset((int)Padding, (int)Padding, 26, 18);
            RectTransform eyebrowRow = InventoryUIKit.Rect("Eyebrow", top);
            HorizontalLayoutGroup eyebrowLayout = InventoryUIKit.Row(eyebrowRow.gameObject, 10f, TextAnchor.MiddleCenter);
            eyebrowLayout.childForceExpandWidth = false;
            InventoryUIKit.Fixed(eyebrowRow.gameObject, -1f, 22f);
            view.eyebrowMark = InventoryUIKit.DiamondImage(eyebrowRow, "Mark", InventoryThemeShape.DiamondFilled, P.Accent(theme), theme, 11f);
            InventoryUIKit.Fixed(view.eyebrowMark.gameObject, 11f, 11f);
            view.eyebrow = InventoryUIKit.Text(eyebrowRow, "Text", 15f, P.Accent(theme), theme, TextAlignmentOptions.Center, true);
            view.eyebrow.characterSpacing = 8f;
            view.eyebrow.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
            view.counter = InventoryUIKit.Text(eyebrowRow, "Counter", 14f, P.Muted(theme), theme, TextAlignmentOptions.Center);
            view.counter.fontStyle = FontStyles.Normal;

            RectTransform iconHolder = InventoryUIKit.Rect("Item", top);
            InventoryUIKit.Fixed(iconHolder.gameObject, -1f, IconSize + 26f);
            RectTransform glow = InventoryUIKit.Rect("Glow", iconHolder);
            InventoryUIKit.Place(glow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(IconSize + 70f, IconSize + 70f));
            view.iconGlow = InventoryUIKit.DiamondImage(glow, "Halo", InventoryThemeShape.DiamondFilled, P.WithAlpha(P.Accent(theme), 0.22f), theme, IconSize + 70f);
            InventoryUIKit.Stretch(view.iconGlow.rectTransform);
            RectTransform frame = InventoryUIKit.Rect("Frame", iconHolder);
            InventoryUIKit.Place(frame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(IconSize, IconSize));
            view.iconFrame = InventoryUIKit.Panel(frame.gameObject, P.Lift(theme), theme);
            Image frameFill = InventoryUIKit.Img(InventoryUIKit.Rect("Fill", frame).gameObject, P.Lift(theme));
            InventoryUIKit.Inset(frameFill.rectTransform, 3f, 3f, 3f, 3f);
            RectTransform iconRect = InventoryUIKit.Rect("Icon", frame);
            InventoryUIKit.Inset(iconRect, 22f, 22f, 22f, 22f);
            view.icon = InventoryUIKit.Img(iconRect.gameObject, P.Text(theme));
            view.icon.preserveAspect = true;
            RectTransform badgeRect = InventoryUIKit.Rect("Badge", frame);
            InventoryUIKit.Place(badgeRect, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-4f, 6f), new Vector2(72f, 36f));
            view.badge = InventoryUIKit.Panel(badgeRect.gameObject, P.Accent(theme), theme);
            view.badgeText = InventoryUIKit.Text(badgeRect, "Text", 21f, P.OnAccent(theme), theme, TextAlignmentOptions.Center, true);
            InventoryUIKit.Stretch(view.badgeText.rectTransform);

            view.title = Wrapping(InventoryUIKit.Text(top, "Title", 36f, P.Text(theme), theme, TextAlignmentOptions.Center, true));
            view.subtitle = Wrapping(InventoryUIKit.Text(top, "Subtitle", 17f, P.Muted(theme), theme, TextAlignmentOptions.Center));

            // Body: one result block, the stats, what was used.
            view.body = Column(view.panel, "Body", 14f);
            view.body.GetComponent<VerticalLayoutGroup>().padding = new RectOffset((int)Padding, (int)Padding, 0, 22);

            view.levelBlock = Column(view.body, "Level", 8f);
            LabelRow(view.levelBlock, "Label", theme, out view.levelLabel, out view.levelValue);
            view.track = InventoryUIKit.Rect("Track", view.levelBlock);
            InventoryUIKit.Row(view.track.gameObject, 10f, TextAnchor.MiddleCenter).childForceExpandWidth = false;
            InventoryUIKit.Fixed(view.track.gameObject, -1f, 30f);

            view.chance = Wrapping(InventoryUIKit.Text(view.body, "Chance", 16f, P.Muted(theme), theme, TextAlignmentOptions.Center));

            RectTransform reason = InventoryUIKit.Rect("Reason", view.body);
            view.reasonBox = InventoryUIKit.Img(reason.gameObject, P.WithAlpha(P.Loss(theme), 0.12f));
            HorizontalLayoutGroup reasonRow = InventoryUIKit.Row(reason.gameObject, 12f, TextAnchor.UpperLeft);
            reasonRow.childForceExpandWidth = false;
            reasonRow.padding = new RectOffset(16, 16, 12, 12);
            view.reasonMark = InventoryUIKit.DiamondImage(reason, "Mark", InventoryThemeShape.DiamondDashed, P.Loss(theme), theme, 16f);
            InventoryUIKit.Fixed(view.reasonMark.gameObject, 16f, 22f);
            view.reasonMark.preserveAspect = true;
            view.reasonText = Wrapping(InventoryUIKit.Text(reason, "Text", 17f, P.Text(theme), theme, TextAlignmentOptions.TopLeft));
            view.reasonText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            RectTransform card = InventoryUIKit.Rect("Enchantment", view.body);
            view.enchantCard = InventoryUIKit.Img(card.gameObject, P.WithAlpha(P.Enchant(theme), 0.1f));
            HorizontalLayoutGroup cardRow = InventoryUIKit.Row(card.gameObject, 14f, TextAnchor.MiddleLeft);
            cardRow.childForceExpandWidth = false;
            cardRow.padding = new RectOffset(16, 16, 14, 14);
            RectTransform enchantFrame = InventoryUIKit.Rect("Icon Frame", card);
            InventoryUIKit.Fixed(enchantFrame.gameObject, 56f, 56f);
            view.enchantIconFrame = InventoryUIKit.Panel(enchantFrame.gameObject, P.WithAlpha(P.Enchant(theme), 0.18f), theme);
            RectTransform enchantIconRect = InventoryUIKit.Rect("Icon", enchantFrame);
            InventoryUIKit.Inset(enchantIconRect, 10f, 10f, 10f, 10f);
            view.enchantIcon = InventoryUIKit.Img(enchantIconRect.gameObject, P.Enchant(theme));
            view.enchantIcon.preserveAspect = true;
            RectTransform enchantTexts = Column(card, "Texts", 2f, TextAnchor.MiddleLeft);
            enchantTexts.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            view.enchantName = InventoryUIKit.Text(enchantTexts, "Name", 22f, P.Enchant(theme), theme, TextAlignmentOptions.Left, true);
            view.enchantDescription = Wrapping(InventoryUIKit.Text(enchantTexts, "Description", 16f, P.Text(theme, 0.85f), theme, TextAlignmentOptions.TopLeft));

            view.replacedText = Wrapping(InventoryUIKit.Text(view.body, "Replaced", 16f, P.Muted(theme), theme, TextAlignmentOptions.Left));

            view.socketBlock = Column(view.body, "Sockets", 8f);
            LabelRow(view.socketBlock, "Label", theme, out view.socketLabel, out view.socketValue);
            view.socketRow = InventoryUIKit.Rect("Row", view.socketBlock);
            InventoryUIKit.Row(view.socketRow.gameObject, 14f, TextAnchor.MiddleCenter).childForceExpandWidth = false;
            InventoryUIKit.Fixed(view.socketRow.gameObject, -1f, 62f);

            RectTransform word = InventoryUIKit.Rect("Rune Word", view.body);
            view.wordBlock = InventoryUIKit.Img(word.gameObject, P.WithAlpha(P.Accent(theme), 0.12f));
            VerticalLayoutGroup wordColumn = InventoryUIKit.Column(word.gameObject, 2f);
            wordColumn.childAlignment = TextAnchor.UpperCenter;
            wordColumn.padding = new RectOffset(16, 16, 12, 12);
            view.wordEyebrow = InventoryUIKit.Text(word, "Eyebrow", 13f, P.Accent(theme), theme, TextAlignmentOptions.Center, true);
            view.wordEyebrow.characterSpacing = 8f;
            view.wordName = InventoryUIKit.Text(word, "Name", 30f, P.Accent(theme), theme, TextAlignmentOptions.Center, true);
            view.wordBonus = Wrapping(InventoryUIKit.Text(word, "Bonus", 16f, P.Text(theme, 0.85f), theme, TextAlignmentOptions.Center));
            view.wordSequence = InventoryUIKit.Text(word, "Sequence", 14f, P.Muted(theme), theme, TextAlignmentOptions.Center);
            view.wordSequence.fontStyle = FontStyles.Normal;

            view.stats = InventoryUIKit.Facts(view.body, theme, 34f, 18f, "Stats");
            view.consumedText = Wrapping(InventoryUIKit.Text(view.body, "Used", 15f, P.Muted(theme), theme, TextAlignmentOptions.Center));

            // Footer: the close hint and Dismiss.
            RectTransform footer = InventoryUIKit.Rect("Footer", view.panel);
            InventoryUIKit.Img(footer.gameObject, P.WithAlpha(P.Lift(theme), 0.35f));
            HorizontalLayoutGroup footerRow = InventoryUIKit.Row(footer.gameObject, 12f, TextAnchor.MiddleLeft);
            footerRow.childForceExpandWidth = false;
            footerRow.childForceExpandHeight = false;
            footerRow.padding = new RectOffset((int)Padding, (int)Padding, 14, 16);
            // The same prompt chips as the station's prompt bar, following the device and any rebinding.
            // Laid out like the station's prompt bar: it sizes itself inside a holder, so the footer row can't stretch it.
            RectTransform holder = InventoryUIKit.Rect("Prompts", footer);
            LayoutElement holderLayout = holder.gameObject.AddComponent<LayoutElement>();
            holderLayout.flexibleWidth = 1f;
            holderLayout.minHeight = holderLayout.preferredHeight = 44f;
            RectTransform prompts = InventoryUIKit.Rect("Prompt Bar", holder);
            prompts.anchorMin = prompts.anchorMax = new Vector2(0f, 0.5f);
            prompts.pivot = new Vector2(0f, 0.5f);
            prompts.anchoredPosition = Vector2.zero;
            ContentSizeFitter promptFit = prompts.gameObject.AddComponent<ContentSizeFitter>();
            promptFit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            promptFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            view.prompts = prompts.gameObject.AddComponent<InventoryPromptBar>();
            view.prompts.Configure(theme, null);
            view.prompts.SetEntries(new[]
            {
                new InventoryPromptEntry("dismiss", InventoryLocalization.Get("inventory-v3.upgrade-popup.dismiss", "Dismiss"), "Enter", "A",
                    InventoryPromptGlyphStyle.FaceSouth).WithCommands(InventoryInputCommand.Submit),
                new InventoryPromptEntry("close", InventoryLocalization.Get("inventory-v3.upgrade-popup.close", "Close"), "Esc", "B",
                    InventoryPromptGlyphStyle.FaceEast).WithCommands(InventoryInputCommand.Cancel)
            });
            view.dismiss = InventoryUIKit.Button(footer, "Dismiss", "inventory-v3.upgrade-popup.dismiss", "Dismiss", InventoryKitButtonRole.Primary,
                theme, 200f, 54f, InventoryUIIds.UpgradePopup + ".dismiss");
            InventoryUIKit.Fixed(view.dismiss.gameObject, 200f, 54f);
            var group = footer.gameObject.AddComponent<InventoryUINavigationGroup>();
            group.Configure(InventoryUINavigationLayout.HorizontalRow);

            root.gameObject.SetActive(false);
            return view;
        }
    }
}
