using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// The Effects Codex (feature 15): every status effect, enchantment and reaction the game knows, what each one does,
    /// and (with Developer Tools on) buttons to try them on yourself or on the nearest practice target. All of its text
    /// comes from the assets' own descriptions, so it always matches what the game does. Effects come from the player's
    /// status catalog, enchantments from the scene's modification catalog (or the ones set here).
    /// </summary>
    [InventoryDescription("Lists every status effect, enchantment and reaction, and lets developers try them", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryEffectsCodexScreen : InventoryFeatureScreen
    {
        public const int CodexFeatureIndex = 15;
        private const float DummyRange = 30f;

        [SerializeField] private RectTransform listContent;
        [SerializeField] private ScrollRect listScroll;
        [SerializeField] private InventoryKitSegmented effectFilters;
        [SerializeField] private InventoryKitSegmented enchantmentFilters;
        [SerializeField] private Image detailIcon;
        [SerializeField] private TMP_Text detailTitle;
        [SerializeField] private TMP_Text detailChips;
        [SerializeField] private TMP_Text detailBody;
        [SerializeField] private ScrollRect detailScroll;
        [SerializeField] private RectTransform tryBar;
        [SerializeField] private InventoryKitButton tryPrimary;
        [SerializeField] private InventoryKitButton trySecondary;
        [SerializeField] private InventoryKitButton tryClear;
        [SerializeField] private TMP_Text tryNote;
        [Tooltip("Show the Try it buttons (apply to me, apply to the dummy, enchant my gear). For developers and the demo.")]
        [SerializeField] private bool developerTools = true;
        [Tooltip("Optional: the status catalog to list. Empty uses the player's.")]
        [SerializeField] private InventoryStatusEffectCatalog effectCatalog;
        [Tooltip("Optional: the modification catalog to list enchantments from. Empty uses the scene's.")]
        [SerializeField] private InventoryModificationCatalog modificationCatalog;

        private enum Section { Effects, Enchantments, Reactions }

        private sealed class Entry
        {
            public Object Asset;
            public Sprite Icon;
            public Color Color;
            public string Title;
            public string Summary;
            public string Tag;
            public InventoryPaletteColor TagColor;
        }

        private readonly List<InventoryKitRow> rows = new List<InventoryKitRow>();
        private readonly List<Entry> shown = new List<Entry>();
        private Section section;
        private int selected;
        private bool confirming;
        private readonly Dictionary<string, string> replaced = new Dictionary<string, string>();

        public override int FeatureIndex => CodexFeatureIndex;
        public override Selectable FirstSelectable => rows.Count > 0 && rows[0].gameObject.activeSelf ? rows[0].button : null;
        public bool DeveloperTools { get => developerTools; set { developerTools = value; if (IsOpen) Refresh(); } }
        /// <summary>Rows listed now (the current tab and filter).</summary>
        public int ShownCount => shown.Count;
        /// <summary>The tab shown: 0 effects, 1 enchantments, 2 reactions.</summary>
        public int CurrentSection => (int)section;
        /// <summary>The detail text shown for the selected row.</summary>
        public string DetailText => detailBody != null ? detailBody.text : string.Empty;
        public string SelectedTitle => selected >= 0 && selected < shown.Count ? shown[selected].Title : string.Empty;

        protected override void Awake()
        {
            base.Awake();
            if (window != null)
                for (int i = 0; i < window.tabs.Count; i++)
                {
                    int index = i;
                    if (window.tabs[i] != null) window.tabs[i].button.onClick.AddListener(() => ShowSection((Section)index));
                }
            if (effectFilters != null) effectFilters.Changed += _ => { selected = 0; Refresh(); };
            if (enchantmentFilters != null) enchantmentFilters.Changed += _ => { selected = 0; Refresh(); };
            if (tryPrimary != null) tryPrimary.button.onClick.AddListener(TryPrimary);
            if (trySecondary != null) trySecondary.button.onClick.AddListener(TrySecondary);
            if (tryClear != null) tryClear.button.onClick.AddListener(ClearAll);
        }

        public override void Show()
        {
            base.Show();
            confirming = false;
            Refresh();
        }

        /// <summary>Opens a tab: 0 effects, 1 enchantments, 2 reactions.</summary>
        public void ShowSection(int index) => ShowSection((Section)Mathf.Clamp(index, 0, 2));

        private void ShowSection(Section value)
        {
            section = value;
            selected = 0;
            confirming = false;
            Refresh();
            if (FirstSelectable != null) UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(FirstSelectable.gameObject);
        }

        public override bool HandleCommand(InventoryInputCommand command)
        {
            switch (command)
            {
                case InventoryInputCommand.PreviousTab:
                case InventoryInputCommand.NextTab:
                    ShowSection((Section)(((int)section + (command == InventoryInputCommand.NextTab ? 1 : 2)) % 3));
                    return true;
                case InventoryInputCommand.PreviousPage:
                case InventoryInputCommand.NextPage:
                    InventoryKitSegmented filters = section == Section.Effects ? effectFilters : section == Section.Enchantments ? enchantmentFilters : null;
                    if (filters == null) return false;
                    filters.Step(command == InventoryInputCommand.NextPage ? 1 : -1);
                    return true;
                case InventoryInputCommand.Secondary:
                    if (!developerTools) return false;
                    TrySecondary();
                    return true;
                default:
                    return false;
            }
        }

        protected override IEnumerable<InventoryPromptEntry> Prompts()
        {
            yield return new InventoryPromptEntry("tabs", "Sections", "Q / E", "LB / RB", InventoryPromptGlyphStyle.Shoulder)
                .WithCommands(InventoryInputCommand.PreviousTab, InventoryInputCommand.NextTab);
            yield return new InventoryPromptEntry("filter", "Filter", "[ / ]", "LT / RT", InventoryPromptGlyphStyle.Shoulder)
                .WithCommands(InventoryInputCommand.PreviousPage, InventoryInputCommand.NextPage);
            if (developerTools)
                yield return new InventoryPromptEntry("try", "Try it", "R", "X", InventoryPromptGlyphStyle.FaceWest)
                    .WithCommands(InventoryInputCommand.Secondary);
            foreach (InventoryPromptEntry entry in base.Prompts()) yield return entry;
        }

        // ─── Data ───────────────────────────────────────────────────────────────────────────────────────────────

        private InventoryStatusEffectCatalog Effects
        {
            get
            {
                if (effectCatalog != null) return effectCatalog;
                InventoryStatusReceiver player = InventoryStatusReceiver.Player;
                return player != null ? player.Catalog : null;
            }
        }

        private InventoryModificationCatalog Modifications
        {
            get
            {
                if (modificationCatalog != null) return modificationCatalog;
                if (InventoryLootRuntime.ModificationCatalog != null) return InventoryLootRuntime.ModificationCatalog;
                InventoryInstanceStats stats = FindAnyObjectByType<InventoryInstanceStats>();
                return stats != null ? stats.Service.Rules as InventoryModificationCatalog : null;
            }
        }

        /// <summary>Lists catalogs explicitly (tests, or a scene without a player).</summary>
        public void SetCatalogs(InventoryStatusEffectCatalog effects, InventoryModificationCatalog modifications)
        {
            effectCatalog = effects;
            modificationCatalog = modifications;
            if (IsOpen) Refresh();
        }

        private void Collect()
        {
            shown.Clear();
            switch (section)
            {
                case Section.Effects:
                {
                    int filter = effectFilters != null ? effectFilters.Selected : 0;
                    IEnumerable<InventoryStatusEffectDefinition> all = Effects != null ? Effects.Effects.Where(value => value != null) : Enumerable.Empty<InventoryStatusEffectDefinition>();
                    foreach (InventoryStatusEffectDefinition effect in all.OrderBy(value => value.DisplayName))
                    {
                        if (filter == 1 && !effect.IsBuff || filter == 2 && effect.IsBuff || filter == 3 && !effect.AffectsPlayerOnly) continue;
                        shown.Add(new Entry
                        {
                            Asset = effect, Icon = effect.Icon, Color = effect.Color, Title = effect.DisplayName,
                            Summary = FirstSentence(effect.DescribeEffects(effect.Duration)),
                            Tag = effect.IsBuff ? Loc("buff", "BUFF") : Loc("debuff", "DEBUFF"),
                            TagColor = effect.IsBuff ? P.Gain(theme) : P.Loss(theme)
                        });
                    }
                    break;
                }
                case Section.Enchantments:
                {
                    int filter = enchantmentFilters != null ? enchantmentFilters.Selected : 0;
                    IEnumerable<InventoryEnchantmentDefinition> all = Modifications != null ? Modifications.Enchantments.Where(value => value != null) : Enumerable.Empty<InventoryEnchantmentDefinition>();
                    foreach (InventoryEnchantmentDefinition enchantment in all.OrderBy(value => value.DisplayName))
                    {
                        bool armour = IsArmour(enchantment);
                        bool triggers = enchantment.Triggers.Any(value => value != null && value.HasEffects);
                        if (filter == 1 && armour || filter == 2 && !armour || filter == 3 && !enchantment.HasOnHitEffects || filter == 4 && !triggers) continue;
                        string summary = enchantment.EffectSummary;
                        shown.Add(new Entry
                        {
                            Asset = enchantment, Icon = enchantment.Icon, Color = P.Enchant(theme).Color, Title = enchantment.DisplayName,
                            Summary = string.IsNullOrEmpty(summary) ? enchantment.Stats.Summary() : Capital(summary),
                            Tag = armour ? Loc("armour", "ARMOUR") : Loc("weapon", "WEAPON"),
                            TagColor = armour ? P.Info(theme) : P.Enchant(theme)
                        });
                    }
                    break;
                }
                default:
                {
                    IEnumerable<InventoryStatusReaction> all = Effects != null ? Effects.Reactions.Where(value => value != null) : Enumerable.Empty<InventoryStatusReaction>();
                    foreach (InventoryStatusReaction reaction in all)
                        shown.Add(new Entry
                        {
                            Asset = reaction, Icon = reaction.Icon, Color = reaction.Color, Title = reaction.DisplayName,
                            Summary = reaction.HasLabel + " + " + reaction.ReceivesLabel,
                            Tag = Loc("reaction", "REACTION"), TagColor = P.Accent(theme)
                        });
                    break;
                }
            }
        }

        private static bool IsArmour(InventoryEnchantmentDefinition enchantment)
        {
            // An enchantment that only accepts armour is armour; one with no categories, or any weapon, lists as a weapon.
            var probe = new List<InventoryItemCategory>();
            foreach (InventoryItemCategory category in System.Enum.GetValues(typeof(InventoryItemCategory)))
                if (Accepts(enchantment, category)) probe.Add(category);
            return probe.Count > 0 && probe.All(value => value == InventoryItemCategory.Armour);
        }

        private static bool Accepts(InventoryEnchantmentDefinition enchantment, InventoryItemCategory category)
        {
            // Accepts() needs an item; read the categories through the summary of what it goes on.
            System.Reflection.FieldInfo field = typeof(InventoryEnchantmentDefinition).GetField("validCategories",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var list = field?.GetValue(enchantment) as List<InventoryItemCategory>;
            return list == null || list.Count == 0 || list.Contains(category);
        }

        // ─── Drawing ────────────────────────────────────────────────────────────────────────────────────────────

        public override void Refresh()
        {
            if (window != null)
            {
                window.SelectTab((int)section);
                window.SetTabCount(0, Effects != null ? Effects.Effects.Count(value => value != null) : 0);
                window.SetTabCount(1, Modifications != null ? Modifications.Enchantments.Count(value => value != null) : 0);
                window.SetTabCount(2, Effects != null ? Effects.Reactions.Count(value => value != null) : 0);
            }
            if (effectFilters != null) effectFilters.gameObject.SetActive(section == Section.Effects);
            if (enchantmentFilters != null) enchantmentFilters.gameObject.SetActive(section == Section.Enchantments);
            if (listScroll != null)
            {
                var list = (RectTransform)listScroll.transform;
                list.offsetMax = new Vector2(list.offsetMax.x, section == Section.Reactions ? -20f : -82f);
            }
            Collect();
            selected = Mathf.Clamp(selected, 0, Mathf.Max(0, shown.Count - 1));
            DrawRows();
            DrawDetail();
        }

        private void DrawRows()
        {
            if (listContent == null) return;
            while (rows.Count < shown.Count)
            {
                InventoryKitRow row = InventoryUIKit.ListRow(listContent, theme, 66f, false, false, null, null, "codex.row." + rows.Count, "Row");
                int index = rows.Count;
                row.button.onClick.AddListener(() => Select(index));
                var trigger = row.gameObject.AddComponent<InventoryCodexRowFocus>();
                trigger.Configure(this, index);
                // Title and summary stop short of the tag on the right, and long summaries end in an ellipsis.
                foreach (TMP_Text text in new[] { row.title, row.subtitle })
                {
                    if (text == null) continue;
                    text.rectTransform.offsetMax = new Vector2(-130f, text.rectTransform.offsetMax.y);
                    text.textWrappingMode = TextWrappingModes.NoWrap;
                    text.overflowMode = TextOverflowModes.Ellipsis;
                }
                rows.Add(row);
            }
            for (int i = 0; i < rows.Count; i++)
            {
                bool used = i < shown.Count;
                rows[i].gameObject.SetActive(used);
                if (!used) continue;
                Entry entry = shown[i];
                rows[i].Bind(entry.Icon, new InventoryPaletteColor(entry.Color, InventoryThemeColor.None), entry.Title, entry.Summary);
                if (rows[i].icon != null) rows[i].icon.color = entry.Color;
                rows[i].SetTrailing(entry.Tag, entry.TagColor);
                rows[i].SetSelected(i == selected);
            }
            for (int i = 0; i < shown.Count; i++)
                rows[i].button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = rows[(i - 1 + shown.Count) % shown.Count].button,
                    selectOnDown = rows[(i + 1) % shown.Count].button,
                    selectOnRight = developerTools && tryPrimary != null && tryPrimary.gameObject.activeInHierarchy ? tryPrimary.button : null
                };
        }

        /// <summary>Shows row <paramref name="index"/> in the detail pane.</summary>
        public void Select(int index)
        {
            if (index < 0 || index >= shown.Count) return;
            if (index != selected) confirming = false;
            selected = index;
            for (int i = 0; i < rows.Count; i++) rows[i].SetSelected(i == selected);
            DrawDetail();
        }

        private void DrawDetail()
        {
            Entry entry = selected >= 0 && selected < shown.Count ? shown[selected] : null;
            if (detailTitle != null) detailTitle.text = entry != null ? entry.Title : Loc("empty", "Nothing to show");
            if (detailIcon != null)
            {
                detailIcon.sprite = entry?.Icon;
                detailIcon.enabled = entry?.Icon != null;
                detailIcon.color = entry != null ? entry.Color : Color.white;
            }
            if (detailChips != null) detailChips.text = entry != null ? Chips(entry) : string.Empty;
            if (detailBody != null)
                detailBody.text = entry == null ? Loc("empty-text", "No content found. Add effects to the status catalog, or enchantments to the modification catalog.")
                    : entry.Asset is InventoryStatusEffectDefinition effect ? EffectText(effect)
                    : entry.Asset is InventoryEnchantmentDefinition enchantment ? EnchantmentText(enchantment)
                    : ReactionText((InventoryStatusReaction)entry.Asset);
            if (detailScroll != null) detailScroll.verticalNormalizedPosition = 1f;
            DrawTryBar(entry);
        }

        private string Chips(Entry entry)
        {
            var parts = new List<string> { Colour(entry.Tag, entry.TagColor.Color) };
            if (entry.Asset is InventoryStatusEffectDefinition effect)
            {
                foreach (string tag in effect.Tags) if (!string.IsNullOrWhiteSpace(tag)) parts.Add(Colour(tag, P.Text(theme).Color));
                parts.Add(Colour(effect.AffectsPlayerOnly ? Loc("player-only", "Player only") : Loc("any-target", "Any target"), P.Muted(theme).Color));
            }
            else if (entry.Asset is InventoryEnchantmentDefinition enchantment)
            {
                parts.Add(Colour(enchantment.Permanent ? Loc("permanent", "Permanent") : string.Format(Loc("uses", "{0} uses"), enchantment.MaxUses), P.Text(theme).Color));
                if (enchantment.HasOnHitEffects) parts.Add(Colour(Loc("on-hit", "On hit"), P.Muted(theme).Color));
                if (enchantment.Triggers.Count > 0) parts.Add(Colour(Loc("triggers", "Triggers"), P.Muted(theme).Color));
            }
            return string.Join("   ·   ", parts);
        }

        private string Heading(string key, string fallback) =>
            "\n<size=80%><color=#" + ColorUtility.ToHtmlStringRGB(P.Muted(theme).Color) + "><b>" + Loc(key, fallback).ToUpperInvariant() + "</b></color></size>\n";

        private static string Colour(string text, Color color) => "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + text + "</color>";

        private string EffectText(InventoryStatusEffectDefinition effect)
        {
            var text = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(effect.Description)) text.Append(effect.Description).Append('\n');
            text.Append(Heading("what", "What it does"));
            foreach (InventoryStatusModifier modifier in effect.Modifiers)
                if (modifier != null) text.Append("•  ").Append(Capital(effect.DescribeModifier(modifier))).Append('\n');
            text.Append("•  ").Append(effect.IsPermanent ? Loc("until-removed", "Lasts until removed (or while its item is equipped).")
                : string.Format(Loc("lasts", "Lasts {0}."), InventoryStatusEffectDefinition.FormatSeconds(effect.Duration))).Append('\n');
            text.Append("•  ").Append(effect.ReapplySentence).Append('\n');
            string extras = effect.ExtrasSentence.Trim();
            if (extras.Length > 0) text.Append("•  ").Append(extras).Append('\n');

            List<string> appliedBy = AppliedBy(effect);
            text.Append(Heading("applied-by", "Applied by"));
            text.Append(appliedBy.Count > 0 ? string.Join(", ", appliedBy) : Loc("nothing", "Nothing in this game yet.")).Append('\n');
            List<string> resistedBy = ResistedBy(effect);
            text.Append(Heading("resisted-by", "Resisted by"));
            text.Append(resistedBy.Count > 0 ? string.Join(", ", resistedBy) : Loc("nothing-resists", "Nothing resists it.")).Append('\n');
            List<string> reactions = ReactionsWith(effect);
            if (reactions.Count > 0)
            {
                text.Append(Heading("reactions", "Part of reactions"));
                text.Append(string.Join(", ", reactions)).Append('\n');
            }
            if (!string.IsNullOrWhiteSpace(effect.TooltipNote)) text.Append('\n').Append(Colour(effect.TooltipNote, P.Muted(theme).Color));
            return text.ToString().TrimEnd();
        }

        private string EnchantmentText(InventoryEnchantmentDefinition enchantment)
        {
            var text = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(enchantment.Description)) text.Append(enchantment.Description).Append('\n');
            string stats = enchantment.Stats.Summary();
            if (!string.IsNullOrWhiteSpace(stats))
            {
                text.Append(Heading("stats", "Stats"));
                text.Append(Colour(stats, P.Gain(theme).Color)).Append('\n');
            }
            if (enchantment.IsMultishot)
            {
                text.Append(Heading("multishot", "Multishot")).Append(enchantment.MultishotSentence).Append('\n');
                text.Append(Colour(string.Format(Loc("multishot-spread", "They fan out {0}° either side. Every projectile counts as a hit."),
                    enchantment.ProjectileSpread.ToString("0")), P.Muted(theme).Color)).Append('\n');
            }
            string hits = InventoryStatusEffectApplication.DescribeOnHit(enchantment.OnHitEffects);
            if (!string.IsNullOrEmpty(hits))
            {
                text.Append(Heading("on-hit", "On hit")).Append(hits);
                if (enchantment.ChainTargets > 0)
                    text.Append(' ').Append(string.Format(Loc("chain", "They also jump to up to {0} more within {1} m."), enchantment.ChainTargets,
                        enchantment.ChainRadius.ToString("0.#")));
                text.Append('\n');
                foreach (InventoryStatusEffectApplication value in enchantment.OnHitEffects)
                    if (value?.effect != null) text.Append(Colour("   " + value.effect.Summary, P.Muted(theme).Color)).Append('\n');
            }
            string bonus = InventoryBonusDamage.DescribeAll(enchantment.BonusDamage);
            if (!string.IsNullOrEmpty(bonus)) text.Append(Heading("bonus", "Bonus damage")).Append(bonus).Append('\n');
            string when = InventoryStatusTrigger.DescribeAll(enchantment.Triggers);
            if (!string.IsNullOrEmpty(when)) text.Append(Heading("triggers", "Triggers")).Append(when).Append('\n');
            string grants = InventoryStatusEffectApplication.DescribeGrants(enchantment.GrantsWhileEquipped);
            if (!string.IsNullOrEmpty(grants))
            {
                text.Append(Heading("while-equipped", "While equipped")).Append(grants).Append('\n');
                foreach (InventoryStatusEffectApplication value in enchantment.GrantsWhileEquipped)
                    if (value?.effect != null) text.Append(Colour("   " + value.effect.DescribeEffects(0f), P.Muted(theme).Color)).Append('\n');
            }
            string resists = string.Join(" ", enchantment.StatusResistances.Where(value => value != null).Select(value => value.Label));
            if (!string.IsNullOrWhiteSpace(resists)) text.Append(Heading("resists", "Resistances")).Append(resists).Append('\n');
            var cost = new List<string>();
            foreach (InventoryRecipeIngredient ingredient in enchantment.Materials)
                if (ingredient?.Item != null) cost.Add(ingredient.Quantity + " × " + ingredient.Item.DisplayName);
            foreach (InventoryCurrencyPrice price in enchantment.CurrencyCosts)
                if (price?.Currency != null) cost.Add(price.Amount + " " + price.Currency.DisplayName);
            if (cost.Count > 0) text.Append(Heading("cost", "Cost")).Append(string.Join(", ", cost)).Append('\n');
            if (enchantment.RequiredStationType != null)
                text.Append(Colour(string.Format(Loc("station", "At a {0}."), enchantment.RequiredStationType.DisplayName), P.Muted(theme).Color)).Append('\n');
            return text.ToString().TrimEnd();
        }

        private string ReactionText(InventoryStatusReaction reaction)
        {
            var text = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(reaction.Description)) text.Append(reaction.Description).Append('\n');
            text.Append(Heading("when", "When"));
            text.Append(string.Format(Loc("reaction-when", "A target that has {0} receives {1}."), Colour(reaction.HasLabel, P.Text(theme).Color),
                Colour(reaction.ReceivesLabel, P.Text(theme).Color))).Append('\n');
            text.Append(Heading("result", "What happens"));
            foreach (string line in reaction.DescribeResult()) text.Append("•  ").Append(line).Append('\n');
            if (reaction.Cooldown > 0f)
                text.Append(Colour(string.Format(Loc("reaction-cooldown", "At most once every {0} per target."), InventoryStatusEffectDefinition.FormatSeconds(reaction.Cooldown)),
                    P.Muted(theme).Color)).Append('\n');
            text.Append('\n').Append(Colour(Loc("reaction-rules", "The first matching reaction in the list wins. Effects a reaction applies never start another one. Traps and zones can set them off too."),
                P.Muted(theme).Color));
            return text.ToString().TrimEnd();
        }

        private List<string> AppliedBy(InventoryStatusEffectDefinition effect)
        {
            var result = new List<string>();
            if (Modifications != null)
                foreach (InventoryEnchantmentDefinition enchantment in Modifications.Enchantments.Where(value => value != null))
                {
                    bool hits = enchantment.OnHitEffects.Any(value => value?.effect == effect);
                    bool grants = enchantment.GrantsWhileEquipped.Any(value => value?.effect == effect);
                    bool triggers = enchantment.Triggers.Any(value => value != null && value.effects.Any(app => app?.effect == effect));
                    if (hits || grants || triggers) result.Add(enchantment.DisplayName + Colour(" " + Loc("enchantment", "(enchantment)"), P.Muted(theme).Color));
                }
            if (Effects != null)
                foreach (InventoryStatusReaction reaction in Effects.Reactions.Where(value => value != null))
                    if (reaction.Apply.Any(value => value?.effect == effect) || reaction.AreaEffects.Any(value => value?.effect == effect))
                        result.Add(reaction.DisplayName + Colour(" " + Loc("reaction-label", "(reaction)"), P.Muted(theme).Color));
            foreach (InventoryStatusEffectZone zone in FindObjectsByType<InventoryStatusEffectZone>(FindObjectsInactive.Include))
                if (zone != null && zone.Effects.Any(value => value?.effect == effect))
                    result.Add(zone.name + Colour(" " + Loc("zone", "(zone)"), P.Muted(theme).Color));
            InventoryV3Controller inventory = FindAnyObjectByType<InventoryV3Controller>();
            if (inventory != null && inventory.Catalog != null)
                foreach (InventoryItemDefinition item in inventory.Catalog.Items.Where(value => value != null))
                {
                    bool uses = item.GetActions(InventoryItemActionPhase.Use).OfType<InventoryApplyStatusEffectAction>().Any(action => action.Effects.Any(value => value?.effect == effect));
                    bool wears = item.OnHitEffects.Any(value => value?.effect == effect) || item.GrantsWhileEquipped.Any(value => value?.effect == effect);
                    if (uses || wears) result.Add(item.DisplayName + Colour(" " + Loc("item", "(item)"), P.Muted(theme).Color));
                }
            return result.Distinct().ToList();
        }

        private List<string> ResistedBy(InventoryStatusEffectDefinition effect)
        {
            var result = new List<string>();
            if (Modifications != null)
                foreach (InventoryEnchantmentDefinition enchantment in Modifications.Enchantments.Where(value => value != null))
                    foreach (InventoryStatusResistance resistance in enchantment.StatusResistances)
                        if (resistance != null && resistance.Covers(effect))
                            result.Add(enchantment.DisplayName + Colour($" ({resistance.percent:0}%)", P.Muted(theme).Color));
            if (Effects != null)
                foreach (InventoryStatusEffectDefinition other in Effects.Effects.Where(value => value != null))
                    foreach (InventoryStatusModifier modifier in other.Modifiers)
                        if (modifier != null && modifier.kind == InventoryStatusModifierKind.GrantResistance && effect.HasTag(modifier.tag))
                            result.Add(other.DisplayName + Colour($" ({Mathf.Clamp(modifier.value, 0f, 100f):0}%)", P.Muted(theme).Color));
            InventoryV3Controller inventory = FindAnyObjectByType<InventoryV3Controller>();
            if (inventory != null && inventory.Catalog != null)
                foreach (InventoryItemDefinition item in inventory.Catalog.Items.Where(value => value != null))
                    foreach (InventoryStatusResistance resistance in item.StatusResistances)
                        if (resistance != null && resistance.Covers(effect))
                            result.Add(item.DisplayName + Colour($" ({resistance.percent:0}%)", P.Muted(theme).Color));
            return result.Distinct().ToList();
        }

        private List<string> ReactionsWith(InventoryStatusEffectDefinition effect)
        {
            var result = new List<string>();
            if (Effects == null) return result;
            foreach (InventoryStatusReaction reaction in Effects.Reactions.Where(value => value != null))
                if (reaction.MatchesHas(effect) || reaction.MatchesReceives(effect))
                    result.Add(reaction.DisplayName + Colour($" ({reaction.HasLabel} + {reaction.ReceivesLabel})", P.Muted(theme).Color));
            return result;
        }

        // ─── Try it (Developer Tools) ───────────────────────────────────────────────────────────────────────────

        private void DrawTryBar(Entry entry)
        {
            if (tryBar == null) return;
            tryBar.gameObject.SetActive(developerTools && entry != null);
            if (!developerTools || entry == null) return;
            GameObject dummy = NearestDummy(out float distance);
            string target = dummy != null ? string.Format(Loc("dummy-near", "{0}, {1} m away"), dummy.name, distance.ToString("0")) : Loc("no-dummy", "No practice target within 30 m");
            switch (entry.Asset)
            {
                case InventoryStatusEffectDefinition _:
                    Set(tryPrimary, Loc("apply-me", "Apply to me"), true);
                    Set(trySecondary, Loc("apply-dummy", "Apply to dummy"), dummy != null);
                    if (tryNote != null) tryNote.text = target;
                    break;
                case InventoryEnchantmentDefinition enchantment:
                {
                    bool armour = IsArmour(enchantment);
                    InventorySlotState gear = EquippedFor(armour);
                    string current = gear != null && gear.Modifications.HasEnchantment && Modifications != null
                        ? Modifications.GetDisplayName(gear.Modifications.EnchantmentId) : null;
                    string label = confirming ? Loc("confirm", "Press again to replace")
                        : armour ? Loc("enchant-armour", "Enchant my armour") : Loc("enchant-weapon", "Enchant my weapon");
                    Set(tryPrimary, label, gear != null);
                    Set(trySecondary, Loc("restore", "Restore my enchantment"), gear != null && replaced.ContainsKey(gear.InstanceId));
                    if (tryNote != null)
                        tryNote.text = gear == null ? (armour ? Loc("no-armour", "Equip some armour first.") : Loc("no-weapon", "Equip a weapon first."))
                            : string.IsNullOrEmpty(current) ? string.Format(Loc("will-enchant", "Enchants your {0} (free, developer tool)."), gear.Definition.DisplayName)
                            : string.Format(Loc("will-replace", "Replaces {0} on your {1}. Asks first."), current, gear.Definition.DisplayName);
                    break;
                }
                default:
                    Set(tryPrimary, Loc("set-up", "Set it up"), dummy != null);
                    Set(trySecondary, Loc("set-up-me", "Set it up on me"), true);
                    if (tryNote != null) tryNote.text = target;
                    break;
            }
            Set(tryClear, Loc("clear", "Clear all effects"), true);
        }

        private static void Set(InventoryKitButton button, string label, bool interactable)
        {
            if (button == null) return;
            button.SetLabel(label);
            button.Interactable = interactable;
        }

        private void TryPrimary()
        {
            Entry entry = selected >= 0 && selected < shown.Count ? shown[selected] : null;
            if (entry == null) return;
            GameObject player = InventoryStatusReceiver.Player != null ? InventoryStatusReceiver.Player.gameObject : null;
            switch (entry.Asset)
            {
                case InventoryStatusEffectDefinition effect:
                    if (player != null) InventoryStatusEffects.Apply(player, new InventoryStatusEffectApplication(effect), "codex");
                    break;
                case InventoryEnchantmentDefinition enchantment:
                    Enchant(enchantment);
                    break;
                case InventoryStatusReaction reaction:
                    SetUp(reaction, NearestDummy(out _));
                    break;
            }
            DrawDetail();
        }

        private void TrySecondary()
        {
            Entry entry = selected >= 0 && selected < shown.Count ? shown[selected] : null;
            if (entry == null) return;
            switch (entry.Asset)
            {
                case InventoryStatusEffectDefinition effect:
                    GameObject dummy = NearestDummy(out _);
                    if (dummy != null) InventoryStatusEffects.Apply(dummy, new InventoryStatusEffectApplication(effect), "codex", null,
                        InventoryStatusReceiver.Player != null ? InventoryStatusReceiver.Player.gameObject : null);
                    break;
                case InventoryEnchantmentDefinition enchantment:
                    Restore(IsArmour(enchantment));
                    break;
                case InventoryStatusReaction reaction:
                    SetUp(reaction, InventoryStatusReceiver.Player != null ? InventoryStatusReceiver.Player.gameObject : null);
                    break;
            }
            DrawDetail();
        }

        /// <summary>Removes every timed effect from the player and the nearest practice target.</summary>
        public void ClearAll()
        {
            InventoryStatusReceiver.Player?.Clear();
            GameObject dummy = NearestDummy(out _);
            dummy?.GetComponent<InventoryStatusReceiver>()?.Clear();
            DrawDetail();
        }

        // Puts the reaction's first part on the target, so the second part sets it off.
        private void SetUp(InventoryStatusReaction reaction, GameObject target)
        {
            if (reaction == null || target == null) return;
            InventoryStatusEffectDefinition first = reaction.HasEffect;
            if (first == null && Effects != null)
                first = Effects.Effects.FirstOrDefault(effect => effect != null && effect.HasTag(reaction.HasTag) && !effect.AffectsPlayerOnly);
            if (first != null) InventoryStatusEffects.Apply(target, new InventoryStatusEffectApplication(first, 1f, Mathf.Max(first.Duration, 8f)), "codex", null, null);
        }

        private InventorySlotState EquippedFor(bool armour)
        {
            InventoryStatusReceiver player = InventoryStatusReceiver.Player;
            InventoryLoadoutController loadout = player != null ? player.Loadout : null;
            InventoryV3Controller inventory = player != null ? player.Inventory : null;
            if (loadout?.Equipment == null || inventory?.Container == null) return null;
            foreach (EquipmentSlotSnapshot slot in loadout.Equipment.Capture())
            {
                if (string.IsNullOrEmpty(slot.InstanceId) || !inventory.Container.TryGetByInstanceId(slot.InstanceId, out _, out InventorySlotState state) || state.IsEmpty) continue;
                bool isArmour = state.Definition.Category == InventoryItemCategory.Armour;
                bool isWeapon = state.Definition.Category == InventoryItemCategory.Weapon;
                if (armour ? isArmour : isWeapon) return state;
            }
            return null;
        }

        /// <summary>Puts <paramref name="enchantment"/> on the equipped weapon (or armour). Asks once before replacing one.</summary>
        public bool Enchant(InventoryEnchantmentDefinition enchantment)
        {
            InventorySlotState gear = EquippedFor(IsArmour(enchantment));
            InventoryV3Controller inventory = InventoryStatusReceiver.Player?.Inventory;
            if (gear == null || inventory == null) return false;
            if (gear.Modifications.HasEnchantment && gear.Modifications.EnchantmentId != enchantment.EnchantmentId && !confirming)
            {
                confirming = true;
                return false;
            }
            confirming = false;
            if (!replaced.ContainsKey(gear.InstanceId)) replaced[gear.InstanceId] = gear.Modifications.EnchantmentId ?? string.Empty;
            inventory.Container.SetModifications(gear.InstanceId, gear.Modifications.WithEnchantment(enchantment.EnchantmentId, enchantment.MaxUses));
            Debug.Log($"[Inventory V3] Effects Codex (developer tool): enchanted {gear.Definition.DisplayName} with {enchantment.DisplayName}.", this);
            return true;
        }

        private void Restore(bool armour)
        {
            InventorySlotState gear = EquippedFor(armour);
            InventoryV3Controller inventory = InventoryStatusReceiver.Player?.Inventory;
            if (gear == null || inventory == null || !replaced.TryGetValue(gear.InstanceId, out string previous)) return;
            InventoryEnchantmentDefinition before = string.IsNullOrEmpty(previous) || Modifications == null ? null : Modifications.GetEnchantment(previous);
            inventory.Container.SetModifications(gear.InstanceId, before != null
                ? gear.Modifications.WithEnchantment(before.EnchantmentId, before.MaxUses)
                : gear.Modifications.WithoutEnchantment());
            replaced.Remove(gear.InstanceId);
        }

        /// <summary>The nearest character within 30 m of the player that isn't the player (a Dummy Bag in the demo), or null.</summary>
        public GameObject NearestDummy(out float distance)
        {
            distance = 0f;
            InventoryStatusReceiver player = InventoryStatusReceiver.Player;
            if (player == null) return null;
            Vector3 from = player.transform.position;
            GameObject best = null;
            float bestDistance = float.MaxValue;
            foreach (Collider collider in Physics.OverlapSphere(from, DummyRange, ~0, QueryTriggerInteraction.Ignore))
            {
                GameObject root = InventoryStatusEffects.ResolveCharacter(collider.gameObject);
                if (root == null || root == player.gameObject) continue;
                float d = Vector3.Distance(from, root.transform.position);
                if (d < bestDistance) { bestDistance = d; best = root; }
            }
            distance = best != null ? bestDistance : 0f;
            return best;
        }

        // ─── Helpers ────────────────────────────────────────────────────────────────────────────────────────────

        private static string Loc(string key, string fallback) => InventoryLocalization.Get("inventory-v3.codex." + key, fallback);

        private static string FirstSentence(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            int colon = text.IndexOf(": ", System.StringComparison.Ordinal);
            if (colon > 0 && colon < 30) text = text.Substring(colon + 2);
            return Capital(text);
        }

        private static string Capital(string text) => string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);

        // ─── Building ───────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Builds the Codex under <paramref name="layer"/> (closed). Production UI setup and Add Effects Codex call it.</summary>
        public static InventoryEffectsCodexScreen Build(RectTransform layer, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Effects Codex", layer);
            InventoryKitWindow window = InventoryUIKit.Window(root, theme, "inventory-v3.codex.title", "Effects Codex", new Vector2(1640f, 900f), "codex.window");
            window.SetSubtitle(Loc("subtitle", "Every status effect, enchantment and reaction"));
            InventoryUIKit.Tab(window, "inventory-v3.codex.tab-effects", "Status Effects", "codex.tab.effects");
            InventoryUIKit.Tab(window, "inventory-v3.codex.tab-enchantments", "Enchantments", "codex.tab.enchantments");
            InventoryUIKit.Tab(window, "inventory-v3.codex.tab-reactions", "Reactions", "codex.tab.reactions");
            var screen = root.gameObject.AddComponent<InventoryEffectsCodexScreen>();
            screen.window = window;

            // Left: filters and the list.
            RectTransform left = InventoryUIKit.Rect("List Panel", window.body);
            InventoryUIKit.Anchor(left, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(600f, 0f));
            InventoryUIKit.Panel(left.gameObject, P.Slate(theme), theme);
            InventoryUIKit.VerticalRule(window.body, theme, 600f);
            screen.effectFilters = InventoryUIKit.Segmented(left, theme, null,
                new[] { Loc("f-all", "All"), Loc("f-buffs", "Buffs"), Loc("f-debuffs", "Debuffs"), Loc("f-player", "Player only") }, 46f, "codex.filter.effects");
            InventoryUIKit.Anchor((RectTransform)screen.effectFilters.transform, new Vector2(0f, 1f), Vector2.one, new Vector2(20f, -66f), new Vector2(-20f, -20f));
            screen.enchantmentFilters = InventoryUIKit.Segmented(left, theme, null,
                new[] { Loc("f-all", "All"), Loc("f-weapons", "Weapons"), Loc("f-armour", "Armour"), Loc("f-onhit", "On hit"), Loc("f-triggers", "Triggers") }, 46f, "codex.filter.enchantments");
            InventoryUIKit.Anchor((RectTransform)screen.enchantmentFilters.transform, new Vector2(0f, 1f), Vector2.one, new Vector2(20f, -66f), new Vector2(-20f, -20f));
            screen.listScroll = InventoryUIKit.ScrollArea(left, "List", theme, out RectTransform content);
            InventoryUIKit.Anchor((RectTransform)screen.listScroll.transform, Vector2.zero, Vector2.one, new Vector2(20f, 16f), new Vector2(-14f, -82f));
            InventoryUIKit.VerticalScrollbar(screen.listScroll, theme);
            VerticalLayoutGroup column = InventoryUIKit.Column(content.gameObject, 6f);
            column.padding = new RectOffset(0, 12, 0, 0);
            screen.listContent = content;

            // Right: the detail.
            RectTransform right = InventoryUIKit.Rect("Detail", window.body);
            InventoryUIKit.Anchor(right, Vector2.zero, Vector2.one, new Vector2(601f, 0f), Vector2.zero);
            RectTransform iconFrame = InventoryUIKit.Rect("Icon Frame", right);
            InventoryUIKit.Place(iconFrame, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -26f), new Vector2(96f, 96f));
            InventoryUIKit.Panel(iconFrame.gameObject, P.Lift(theme), theme);
            RectTransform icon = InventoryUIKit.Rect("Icon", iconFrame);
            InventoryUIKit.Anchor(icon, Vector2.zero, Vector2.one, new Vector2(14f, 14f), new Vector2(-14f, -14f));
            screen.detailIcon = InventoryUIKit.Img(icon.gameObject, Color.white);
            screen.detailIcon.preserveAspect = true;
            screen.detailTitle = InventoryUIKit.Text(right, "Title", 38f, P.Text(theme), theme, TextAlignmentOptions.BottomLeft, true);
            screen.detailTitle.fontStyle = FontStyles.Bold | FontStyles.Italic;
            InventoryUIKit.Anchor(screen.detailTitle.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(150f, -72f), new Vector2(-34f, -22f));
            screen.detailChips = InventoryUIKit.Text(right, "Chips", 17f, P.Muted(theme), theme, TextAlignmentOptions.TopLeft);
            screen.detailChips.richText = true;
            InventoryUIKit.Anchor(screen.detailChips.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(150f, -124f), new Vector2(-34f, -80f));
            screen.detailScroll = InventoryUIKit.ScrollArea(right, "Body", theme, out RectTransform bodyContent);
            InventoryUIKit.Anchor((RectTransform)screen.detailScroll.transform, Vector2.zero, Vector2.one, new Vector2(34f, 110f), new Vector2(-24f, -146f));
            InventoryUIKit.VerticalScrollbar(screen.detailScroll, theme);
            InventoryUIKit.Column(bodyContent.gameObject, 0f).padding = new RectOffset(0, 18, 0, 10);
            screen.detailBody = InventoryUIKit.Text(bodyContent, "Text", 20f, P.Text(theme), theme, TextAlignmentOptions.TopLeft);
            screen.detailBody.richText = true;
            screen.detailBody.textWrappingMode = TextWrappingModes.Normal;
            screen.detailBody.lineSpacing = 6f;
            screen.detailBody.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Try it (Developer Tools).
            screen.tryBar = InventoryUIKit.Rect("Try It", right);
            InventoryUIKit.Anchor(screen.tryBar, Vector2.zero, new Vector2(1f, 0f), new Vector2(34f, 22f), new Vector2(-34f, 92f));
            InventoryUIKit.Rule(screen.tryBar, theme, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, 0f), new Vector2(0f, 1f));
            HorizontalLayoutGroup bar = InventoryUIKit.Row(screen.tryBar.gameObject, 12f);
            bar.childForceExpandWidth = false;
            bar.childControlWidth = true;
            bar.padding = new RectOffset(0, 0, 14, 0);
            TMP_Text eyebrow = InventoryUIKit.Eyebrow(screen.tryBar, "Eyebrow", "inventory-v3.codex.try", "TRY IT", theme);
            InventoryUIKit.Fixed(eyebrow.gameObject, 86f, 50f);
            screen.tryPrimary = InventoryUIKit.Button(screen.tryBar, "Primary", null, "Apply to me", InventoryKitButtonRole.Primary, theme, 250f, 50f, "codex.try.primary");
            screen.trySecondary = InventoryUIKit.Button(screen.tryBar, "Secondary", null, "Apply to dummy", InventoryKitButtonRole.Secondary, theme, 250f, 50f, "codex.try.secondary");
            screen.tryClear = InventoryUIKit.Button(screen.tryBar, "Clear", null, "Clear all effects", InventoryKitButtonRole.Destructive, theme, 200f, 50f, "codex.try.clear");
            screen.tryNote = InventoryUIKit.Text(screen.tryBar, "Note", 16f, P.Muted(theme), theme, TextAlignmentOptions.MidlineRight);
            InventoryUIKit.Fixed(screen.tryNote.gameObject, 220f, 50f).flexibleWidth = 1f;
            screen.tryNote.textWrappingMode = TextWrappingModes.Normal;

            root.gameObject.SetActive(false);
            return screen;
        }
    }

    /// <summary>Shows a Codex row's detail as soon as keyboard or controller focus lands on it (not only on Submit).</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class InventoryCodexRowFocus : MonoBehaviour, UnityEngine.EventSystems.ISelectHandler
    {
        [SerializeField] private InventoryEffectsCodexScreen screen;
        [SerializeField] private int index;

        public void Configure(InventoryEffectsCodexScreen owner, int row)
        {
            screen = owner;
            index = row;
        }

        public void OnSelect(UnityEngine.EventSystems.BaseEventData eventData) => screen?.Select(index);
    }
}
