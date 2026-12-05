using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// The built-in tooltip sources, one per <see cref="InventoryTooltipKind"/>. Each reads the game's own services (the
    /// stat breakdown, price quotes, the status receiver, the loadout) so a tooltip can never disagree with the panel or
    /// rule it explains. A line appears only when the data behind it exists (plan section 4.5.1).
    /// </summary>
    public static class InventoryTooltipBuilders
    {
        public const string DamageKey = "combat:Damage";
        private const int MaxListed = 2;

        private static readonly List<InventoryItemDefinition> itemBuffer = new List<InventoryItemDefinition>();
        private static readonly List<(string Label, float Percent)> resistanceBuffer = new List<(string, float)>();
        private static readonly List<string> textBuffer = new List<string>();

        // ─── Item ───────────────────────────────────────────────────────────────────────────────────────────────

        public static bool Item(object subject, InventoryTooltipContent content, in InventoryTooltipRequest request)
        {
            var slot = subject as InventorySlotState;
            if (slot == null || slot.IsEmpty || slot.Definition == null) return false;
            InventoryItemDefinition item = slot.Definition;
            InventoryUITheme theme = request.Theme;
            bool equipped = IsEquipped(slot, request);
            string subtitle = RarityName(item.Rarity) + "  ·  " + CategoryName(item);
            // A pair says what it covers: "Rare · Armour · Both feet".
            if (item.IsMultiSlot)
                subtitle += "  ·  " + InventoryEquipmentCoverage.Describe(item, request.Loadout != null ? request.Loadout.EquipmentProfile : null);
            if (equipped) subtitle += "  ·  " + InventoryLocalization.Get("inventory-v3.details.equipped", "Equipped");
            content.Header(item.Icon, InventoryItemPresentation.DisplayName(slot, request.Rules), subtitle, P.Rarity(theme, item.Rarity));

            var stats = new InventoryInstanceStatService(request.Rules);
            InventoryStatTotals total = stats.Compute(slot);
            bool broken = InventoryInstanceStatService.IsBroken(item, slot.Durability);
            if (InventoryWeaponDamage.HasDamage(item, total))
            {
                float own = 0f, bonus = 0f;
                float damage = broken ? 0f : InventoryWeaponDamage.Total(item, total, out own, out bonus);
                string parts = !broken && own > 0f && bonus != 0f ? Muted(theme, "  (" + Number(own) + " + " + Number(bonus) + ")") : string.Empty;
                content.Row(InventoryLocalization.Get("inventory-v3.details.damage", "Damage"), Number(damage) + parts,
                    broken ? InventoryTooltipTone.Loss : InventoryTooltipTone.Normal);
            }
            foreach (string key in InventoryItemComparison.StatKeys(total))
            {
                if (key == DamageKey) continue;
                content.Row(InventoryItemComparison.StatName(key), Signed(InventoryItemComparison.Value(total, key)));
            }
            if (item.UsesDurability)
            {
                float fraction = slot.Durability / (float)item.MaxDurability;
                content.Row(InventoryLocalization.Get("inventory-v3.details.durability", "Durability"), slot.Durability + " / " + item.MaxDurability,
                    broken ? InventoryTooltipTone.Loss : InventoryTooltipTone.Normal);
                content.Meter(fraction, P.Durability(theme, fraction));
            }

            InventoryItemModifications mods = InventoryItemModifications.OrNone(slot.Modifications);
            if (mods.HasEnchantment)
            {
                string name = request.Rules != null ? request.Rules.GetDisplayName(mods.EnchantmentId) : mods.EnchantmentId;
                content.Row(InventoryLocalization.Get("inventory-v3.tooltip.enchantment", "Enchantment"), name, InventoryTooltipTone.Enchant);
            }
            if (mods.EnhancementLevel > 0)
                content.Row(InventoryLocalization.Get("inventory-v3.tooltip.enhancement", "Enhancement"), "+" + mods.EnhancementLevel, InventoryTooltipTone.Accent);
            if (item.SocketCount > 0)
                content.Row(InventoryLocalization.Get("inventory-v3.tooltip.sockets", "Sockets"),
                    InventoryLocalization.Format("inventory-v3.tooltip.sockets-filled", "{0} / {1} filled", mods.GemCount, item.SocketCount));
            if (item.RuneSlotCount > 0)
                content.Row(InventoryLocalization.Get("inventory-v3.tooltip.runes", "Runes"), mods.RuneIds.Count + " / " + item.RuneSlotCount);
            AmmoLines(item, content, request);
            foreach (string line in item.StatusEffectLines) content.Text(line, InventoryTooltipTone.Info);

            content.Separator();
            string weight = Number(item.Weight * slot.Quantity) + " kg";
            content.Row(InventoryLocalization.Get("inventory-v3.details.weight", "Weight"), weight);
            if (item.Sellable && item.SellPriceGold > 0)
                content.Row(InventoryLocalization.Get("inventory-v3.tooltip.sells-for", "Sells for"),
                    (item.SellPriceGold * Mathf.Max(1, slot.Quantity)).ToString("N0", CultureInfo.CurrentCulture), InventoryTooltipTone.Accent);
            if (request.Loadout != null && slot.InstanceId != null && request.Loadout.IsLocked(slot.InstanceId))
                content.Text(InventoryLocalization.Get("inventory-v3.tooltip.cursed", "Cursed: it can't be unequipped until the curse ends."), InventoryTooltipTone.Loss);

            // More detail: the description, and the comparison with what is equipped in the same slot.
            if (!string.IsNullOrWhiteSpace(item.Description))
            {
                content.Separator(true);
                content.Text(item.Description, InventoryTooltipTone.Muted, true);
            }
            // Compared with everything it would take off: a pair against both single boots, added together.
            List<InventorySlotState> replaced = equipped || request.Inventory == null ? null
                : InventoryItemComparison.EquippedReplacedBy(request.Loadout, request.Inventory.Container, item, slot.InstanceId);
            if (replaced != null && replaced.Count > 0)
            {
                content.Separator(true);
                content.Heading(InventoryLocalization.Format("inventory-v3.stats.compare", "Compared with {0}",
                    InventoryItemComparison.ReplacedName(replaced, request.Rules, request.Loadout.EquipmentProfile)), true);
                List<InventoryItemComparison.Line> lines = InventoryItemComparison.Compare(total, item, slot.Durability, replaced, stats);
                foreach (InventoryItemComparison.Line line in lines) content.Row(line.Name, InventoryItemComparison.Format(line, theme), InventoryTooltipTone.Normal, true);
                if (lines.Count == 0) content.Text(InventoryLocalization.Get("inventory-v3.tooltip.compare-same", "No stat differences."), InventoryTooltipTone.Muted, true);
                string bare = InventoryItemComparison.BareSideNote(request.Loadout, item, replaced);
                if (bare != null) content.Text(bare, InventoryTooltipTone.Accent, true);
                if (replaced.Count > 1)
                    content.Text(InventoryLocalization.Format("inventory-v3.tooltip.takes-off", "Takes off {0} items.", replaced.Count), InventoryTooltipTone.Muted, true);
            }
            content.Note = item.TooltipNote;
            return true;
        }

        private static void AmmoLines(InventoryItemDefinition item, InventoryTooltipContent content, in InventoryTooltipRequest request)
        {
            InventoryAmmoSelection ammo = request.Loadout != null ? request.Loadout.Ammo : null;
            InventoryContainer bag = request.Inventory != null ? request.Inventory.Container : null;
            if (item.IsRangedWeapon && item.FiresAmmo != null)
            {
                InventoryItemDefinition active = ammo?.GetActive(item.FiresAmmo);
                content.Row(InventoryLocalization.Get("inventory-v3.tooltip.fires", "Fires"),
                    active != null && bag != null ? active.DisplayName + " (" + bag.GetTotalQuantity(active.ItemId) + ")" : item.FiresAmmo.PluralName,
                    active != null ? InventoryTooltipTone.Normal : InventoryTooltipTone.Loss);
            }
            if (!item.IsAmmo || bag == null) return;
            textBuffer.Clear();
            for (int i = 0; i < bag.Capacity; i++)
            {
                InventorySlotState other = bag.GetSlot(i);
                if (other != null && !other.IsEmpty && other.Definition.FiresAmmo == item.AmmoType && !textBuffer.Contains(other.Definition.DisplayName))
                    textBuffer.Add(other.Definition.DisplayName);
            }
            content.Row(InventoryLocalization.Get("inventory-v3.tooltip.ammo-for", "Ammo for"),
                textBuffer.Count > 0 ? string.Join(", ", textBuffer) : InventoryLocalization.Get("inventory-v3.tooltip.ammo-none", "nothing you carry"),
                textBuffer.Count > 0 ? InventoryTooltipTone.Normal : InventoryTooltipTone.Muted);
            if (ammo != null && ammo.IsActive(item))
                content.Text(InventoryLocalization.Get("inventory-v3.tooltip.nocked", "Nocked: this is the ammo your weapon uses now."), InventoryTooltipTone.Accent);
        }

        // ─── Stat ───────────────────────────────────────────────────────────────────────────────────────────────

        public static bool Stat(object subject, InventoryTooltipContent content, in InventoryTooltipRequest request)
        {
            var stat = subject as InventoryTooltipStat;
            InventorySlotState slot = stat?.Slot;
            if (slot == null || slot.IsEmpty || string.IsNullOrEmpty(stat.StatKey)) return false;
            InventoryItemDefinition item = slot.Definition;
            var service = new InventoryInstanceStatService(request.Rules);
            InventoryStatBreakdown parts = service.Breakdown(item, slot.Durability, slot.Modifications);
            bool damage = stat.StatKey == DamageKey;
            bool broken = InventoryInstanceStatService.IsBroken(item, slot.Durability);
            float own = damage && !broken && InventoryWeaponDamage.TryGetBaseDamage(item, out float weapon) ? weapon : 0f;
            float total = InventoryItemComparison.Value(parts.Total, stat.StatKey) + own;
            if (Mathf.Approximately(total, 0f) && Mathf.Approximately(InventoryItemComparison.Value(parts.Base, stat.StatKey), 0f)) return false;

            content.Header(null, InventoryItemComparison.StatName(stat.StatKey), InventoryItemPresentation.DisplayName(slot, request.Rules), P.Accent(request.Theme));
            if (own > 0f) content.Row(InventoryLocalization.Get("inventory-v3.tooltip.part-weapon", "Weapon"), Number(own));
            Part(content, InventoryLocalization.Get("inventory-v3.tooltip.part-base", "Base"), InventoryItemComparison.Value(parts.Base, stat.StatKey), own <= 0f);
            Part(content, InventoryLocalization.Get("inventory-v3.tooltip.part-enhancement", "Enhancement"), InventoryItemComparison.Value(parts.Enhancement, stat.StatKey), false);
            Part(content, InventoryLocalization.Get("inventory-v3.tooltip.part-sockets", "Gems and runes"), InventoryItemComparison.Value(parts.Sockets, stat.StatKey), false);
            Part(content, InventoryLocalization.Get("inventory-v3.tooltip.part-enchantment", "Enchantment"), InventoryItemComparison.Value(parts.Enchantment, stat.StatKey), false);
            if (broken) content.Text(InventoryLocalization.Get("inventory-v3.tooltip.broken", "Broken: it gives nothing until it is repaired."), InventoryTooltipTone.Loss);
            content.Separator();
            content.Row(InventoryLocalization.Get("inventory-v3.tooltip.total", "Total"), Number(total), InventoryTooltipTone.Accent);
            return true;
        }

        private static void Part(InventoryTooltipContent content, string label, float value, bool always)
        {
            if (!always && Mathf.Approximately(value, 0f)) return;
            content.Row(label, always ? Number(value) : Signed(value), value < 0f ? InventoryTooltipTone.Loss : always ? InventoryTooltipTone.Normal : InventoryTooltipTone.Gain);
        }

        // ─── Enchantment ────────────────────────────────────────────────────────────────────────────────────────

        public static bool Enchantment(object subject, InventoryTooltipContent content, in InventoryTooltipRequest request)
        {
            InventoryEnchantmentDefinition enchantment = subject as InventoryEnchantmentDefinition;
            InventoryItemModifications mods = InventoryItemModifications.None;
            if (subject is InventorySlotState slot && !slot.IsEmpty)
            {
                mods = InventoryItemModifications.OrNone(slot.Modifications);
                if (mods.HasEnchantment && request.Rules != null) enchantment = request.Rules.GetEnchantment(mods.EnchantmentId);
            }
            if (enchantment == null) return false;
            InventoryUITheme theme = request.Theme;
            string subtitle = InventoryLocalization.Get("inventory-v3.tooltip.enchantment", "Enchantment");
            if (!enchantment.Permanent && mods.EnchantmentUsesRemaining > 0)
                subtitle += "  ·  " + InventoryLocalization.Format("inventory-v3.tooltip.uses-left", "{0} uses left", mods.EnchantmentUsesRemaining);
            content.Header(enchantment.Icon, enchantment.DisplayName, subtitle, P.Enchant(theme));
            if (!string.IsNullOrWhiteSpace(enchantment.Description)) content.Text(enchantment.Description, InventoryTooltipTone.Muted);
            InventoryStatBlock bonus = enchantment.Stats;
            if (bonus != null)
            {
                foreach (InventoryStatBonus value in bonus.stats)
                    if (value != null && !string.IsNullOrWhiteSpace(value.statId) && value.value != 0f)
                        content.Row(InventoryItemComparison.StatName(value.statId), Signed(value.value), value.value > 0f ? InventoryTooltipTone.Gain : InventoryTooltipTone.Loss);
                foreach (InventoryCombatBonus value in bonus.combat)
                    if (value != null && value.value != 0f)
                        content.Row(InventoryItemComparison.StatName("combat:" + value.modifier), Signed(value.value), value.value > 0f ? InventoryTooltipTone.Gain : InventoryTooltipTone.Loss);
            }
            if (enchantment.IsMultishot) content.Text(enchantment.MultishotSentence, InventoryTooltipTone.Enchant);
            foreach (InventoryStatusEffectApplication hit in enchantment.OnHitEffects)
            {
                if (hit?.effect == null) continue;
                string chance = hit.chance < 1f ? " (" + Mathf.RoundToInt(hit.chance * 100f) + "%)" : string.Empty;
                content.Row(InventoryLocalization.Get("inventory-v3.tooltip.on-hit", "On hit"), hit.effect.DisplayName + chance, hit.effect.Color);
                float seconds = hit.durationOverride > 0f ? hit.durationOverride : hit.effect.Duration;
                content.Text(hit.effect.DescribeEffects(seconds), InventoryTooltipTone.Muted);
                content.Text(hit.effect.ReapplySentence, InventoryTooltipTone.Muted, true);
            }
            if (enchantment.ChainTargets > 0 && enchantment.HasOnHitEffects)
                content.Text(InventoryLocalization.Format("inventory-v3.status.chain", "They also jump to up to {0} more within {1} m.", enchantment.ChainTargets,
                    enchantment.ChainRadius.ToString("0.#")), InventoryTooltipTone.Muted, true);
            foreach (InventoryBonusDamage rule in enchantment.BonusDamage)
                if (rule != null) content.Text(rule.Describe(), InventoryTooltipTone.Gain);
            foreach (InventoryStatusEffectApplication grant in enchantment.GrantsWhileEquipped)
                if (grant?.effect != null)
                    content.Row(InventoryLocalization.Get("inventory-v3.tooltip.while-equipped", "While equipped"), grant.effect.DisplayName, grant.effect.Color);
            foreach (InventoryStatusTrigger trigger in enchantment.Triggers)
                if (trigger != null && trigger.HasEffects) content.Text(trigger.Describe(), InventoryTooltipTone.Normal);
            foreach (InventoryStatusResistance resistance in enchantment.StatusResistances)
                if (resistance != null && (resistance.effect != null || !string.IsNullOrWhiteSpace(resistance.tag)))
                    content.Text(resistance.Label, InventoryTooltipTone.Gain);
            if (!enchantment.Permanent)
                content.Text(InventoryLocalization.Format("inventory-v3.tooltip.enchant-uses", "Wears off after {0} uses.", enchantment.MaxUses), InventoryTooltipTone.Muted, true);
            content.Note = enchantment.TooltipNote;
            return true;
        }

        // ─── Socket ─────────────────────────────────────────────────────────────────────────────────────────────

        public static bool Socket(object subject, InventoryTooltipContent content, in InventoryTooltipRequest request)
        {
            var socket = subject as InventoryTooltipSocket;
            InventorySlotState slot = socket?.Slot;
            if (slot == null || slot.IsEmpty || socket.Index < 0 || socket.Index >= slot.Definition.SocketCount) return false;
            InventoryItemDefinition item = slot.Definition;
            InventoryItemModifications mods = InventoryItemModifications.OrNone(slot.Modifications);
            InventoryUITheme theme = request.Theme;
            string gemId = socket.Index < mods.GemIds.Count ? mods.GemIds[socket.Index] : null;
            string position = InventoryLocalization.Format("inventory-v3.tooltip.socket-of", "Socket {0} of {1}", socket.Index + 1, item.SocketCount);
            InventorySocketableDefinition gem = !string.IsNullOrEmpty(gemId) && request.Rules != null ? request.Rules.GetSocketable(gemId) : null;
            if (!string.IsNullOrEmpty(gemId))
            {
                content.Header(gem?.Item != null ? gem.Item.Icon : null, gem != null ? gem.DisplayName : gemId, position,
                    gem != null ? (InventoryPaletteColor)gem.Color : P.GemFallback(theme));
                if (gem != null)
                {
                    foreach (InventoryStatBonus value in gem.Stats.stats)
                        if (value != null && !string.IsNullOrWhiteSpace(value.statId) && value.value != 0f)
                            content.Row(InventoryItemComparison.StatName(value.statId), Signed(value.value), InventoryTooltipTone.Gain);
                    foreach (InventoryCombatBonus value in gem.Stats.combat)
                        if (value != null && value.value != 0f)
                            content.Row(InventoryItemComparison.StatName("combat:" + value.modifier), Signed(value.value), InventoryTooltipTone.Gain);
                }
            }
            else
            {
                content.Header(null, InventoryLocalization.Get("inventory-v3.tooltip.socket-empty", "Empty socket"), position, P.Muted(theme), null, P.Text(theme));
                content.Row(InventoryLocalization.Get("inventory-v3.tooltip.accepts", "Accepts"), InventoryLocalization.Get("inventory-v3.tooltip.gems", "Gems"));
                int owned = OwnedSocketables(request, InventorySocketableKind.Gem);
                content.Row(InventoryLocalization.Get("inventory-v3.tooltip.in-bag", "In your bag"),
                    owned > 0 ? InventoryLocalization.Format("inventory-v3.tooltip.gems-owned", "{0} gems", owned) : InventoryLocalization.Get("inventory-v3.tooltip.none", "None"),
                    owned > 0 ? InventoryTooltipTone.Normal : InventoryTooltipTone.Muted);
            }
            RuneWordLines(item, mods, content, request);
            return true;
        }

        private static void RuneWordLines(InventoryItemDefinition item, InventoryItemModifications mods, InventoryTooltipContent content, in InventoryTooltipRequest request)
        {
            if (item.RuneSlotCount <= 0 || request.Rules == null || mods.RuneIds.Count == 0) return;
            InventoryRuneWordDefinition word = null;
            foreach (InventoryRuneWordDefinition candidate in request.Rules.PossibleRuneWords(item, mods.RuneIds)) { word = candidate; break; }
            if (word == null) return;
            content.Separator();
            int done = Mathf.Min(mods.RuneIds.Count, word.Sequence.Count);
            content.Row(InventoryLocalization.Format("inventory-v3.tooltip.rune-word", "Rune word: {0}", word.DisplayName), done + " / " + word.Sequence.Count,
                InventoryTooltipTone.Enchant);
            if (done < word.Sequence.Count && word.Sequence[done] != null)
            {
                content.Text(InventoryLocalization.Format("inventory-v3.tooltip.rune-next", "Next in order: {0}.", word.Sequence[done].DisplayName));
                int owned = CountInBag(request, word.Sequence[done].Item);
                content.Row(InventoryLocalization.Get("inventory-v3.tooltip.you-own", "You own"), owned.ToString(), owned > 0 ? InventoryTooltipTone.Normal : InventoryTooltipTone.Muted, true);
            }
            string bonus = word.WordBonus.Summary();
            if (!string.IsNullOrEmpty(bonus))
                content.Text(InventoryLocalization.Format("inventory-v3.tooltip.rune-bonus", "Completing it adds {0}.", bonus), InventoryTooltipTone.Gain);
        }

        private static int OwnedSocketables(in InventoryTooltipRequest request, InventorySocketableKind kind)
        {
            if (request.Rules == null || request.Inventory == null) return 0;
            int count = 0;
            foreach (InventorySocketableDefinition value in request.Rules.Socketables)
                if (value != null && value.Kind == kind && value.Item != null) count += CountInBag(request, value.Item);
            return count;
        }

        private static int CountInBag(in InventoryTooltipRequest request, InventoryItemDefinition item) =>
            item != null && request.Inventory != null && request.Inventory.Container != null ? request.Inventory.Container.GetTotalQuantity(item.ItemId) : 0;

        // ─── Status effect ──────────────────────────────────────────────────────────────────────────────────────

        public static bool StatusEffect(object subject, InventoryTooltipContent content, in InventoryTooltipRequest request)
        {
            var effect = subject as InventoryActiveStatusEffect;
            InventoryStatusEffectDefinition definition = effect?.Definition;
            if (definition == null) return false;
            InventoryUITheme theme = request.Theme;
            string kind = definition.IsBuff
                ? InventoryLocalization.Get("inventory-v3.tooltip.buff", "Buff")
                : InventoryLocalization.Get("inventory-v3.tooltip.debuff", "Debuff");
            if (definition.Tags.Count > 0 && !string.IsNullOrWhiteSpace(definition.Tags[0])) kind += "  ·  " + definition.Tags[0];
            content.Header(definition.Icon, definition.DisplayName, kind, definition.Color, definition.Color);
            content.Live = !effect.IsPermanent;
            if (!string.IsNullOrWhiteSpace(definition.Description)) content.Text(definition.Description, InventoryTooltipTone.Muted);
            InventoryTooltipTone tone = definition.IsBuff ? InventoryTooltipTone.Gain : InventoryTooltipTone.Loss;
            foreach (InventoryStatusModifier modifier in definition.Modifiers)
                if (modifier != null) content.Text(Capitalise(definition.DescribeModifier(modifier, effect.Stacks)), tone);
            content.Separator();
            if (effect.ShieldMax > 0f)
                content.Row(InventoryLocalization.Get("inventory-v3.tooltip.shield", "Shield left"),
                    Mathf.CeilToInt(effect.ShieldLeft) + " / " + Mathf.CeilToInt(effect.ShieldMax), InventoryTooltipTone.Info);
            string extras = definition.ExtrasSentence.Trim();
            if (extras.Length > 0) content.Text(extras, InventoryTooltipTone.Muted, true);
            if (definition.MaxStacks > 1)
                content.Row(InventoryLocalization.Get("inventory-v3.tooltip.stacks", "Stacks"),
                    effect.Stacks + " / " + definition.MaxStacks + (effect.Stacks >= definition.MaxStacks ? Muted(theme, "  " + InventoryLocalization.Get("inventory-v3.tooltip.max", "(max)")) : string.Empty));
            if (!effect.IsPermanent)
            {
                content.Row(InventoryLocalization.Get("inventory-v3.tooltip.time-left", "Time left"), InventoryStatusEffectDefinition.FormatSeconds(Mathf.Max(0f, Mathf.Round(effect.TimeLeft * 10f) / 10f)));
                content.Meter(effect.Remaining01, definition.Color);
            }
            else content.Row(InventoryLocalization.Get("inventory-v3.tooltip.lasts", "Lasts"), SourceIsGrant(effect.Source)
                ? InventoryLocalization.Get("inventory-v3.tooltip.while-worn", "While the item is worn")
                : InventoryLocalization.Get("inventory-v3.tooltip.until-removed", "Until removed"));

            // Cured by: only items the player owns, so nothing is spoiled.
            InventoryItemCatalog catalog = request.Inventory != null ? request.Inventory.Catalog : null;
            itemBuffer.Clear();
            if (!definition.IsBuff && InventoryContentIndex.CuresFor(catalog, definition, itemBuffer) > 0)
            {
                textBuffer.Clear();
                int extra = 0;
                foreach (InventoryItemDefinition cure in itemBuffer)
                {
                    int owned = CountInBag(request, cure);
                    if (owned <= 0) continue;
                    if (textBuffer.Count < MaxListed) textBuffer.Add(cure.DisplayName + Muted(theme, " (" + owned + ")"));
                    else extra++;
                }
                if (textBuffer.Count > 0)
                    content.Row(InventoryLocalization.Get("inventory-v3.tooltip.cured-by", "Cured by"),
                        string.Join(", ", textBuffer) + (extra > 0 ? Muted(theme, " +" + extra) : string.Empty), InventoryTooltipTone.Gain);
            }

            // More detail.
            if (effect.Stacks > 1)
                foreach (InventoryStatusModifier modifier in definition.Modifiers)
                    if (modifier != null)
                        content.Row(InventoryLocalization.Get("inventory-v3.tooltip.per-stack", "Per stack"), definition.DescribeModifier(modifier, 1), InventoryTooltipTone.Normal, true);
            if (!effect.IsPermanent) content.Text(definition.ReapplySentence, InventoryTooltipTone.Muted, true);
            InventoryStatusReceiver receiver = InventoryStatusReceiver.Player;
            resistanceBuffer.Clear();
            if (receiver != null && receiver.ResistanceSources(definition, resistanceBuffer) > 0)
            {
                content.Heading(InventoryLocalization.Get("inventory-v3.tooltip.resistance", "Your resistance"), true);
                foreach ((string label, float percent) in resistanceBuffer)
                    content.Row(label, Mathf.RoundToInt(percent) + "%", InventoryTooltipTone.Gain, true);
            }
            string source = SourceName(effect.Source, request);
            if (!string.IsNullOrEmpty(source)) content.Row(InventoryLocalization.Get("inventory-v3.tooltip.source", "From"), source, InventoryTooltipTone.Normal, true);
            content.Note = definition.TooltipNote;
            return true;
        }

        private static bool SourceIsGrant(string source) => source != null && source.StartsWith("equipped:", System.StringComparison.Ordinal);

        /// <summary>A readable name for a status source ("used:potion" → the potion's name, "zone:Trap" → Trap), or null.</summary>
        public static string SourceName(string source, in InventoryTooltipRequest request)
        {
            if (string.IsNullOrEmpty(source)) return null;
            int colon = source.IndexOf(':');
            if (colon < 0) return null;
            string kind = source.Substring(0, colon);
            string value = source.Substring(colon + 1);
            InventoryItemCatalog catalog = request.Inventory != null ? request.Inventory.Catalog : null;
            switch (kind)
            {
                case "used":
                    return catalog != null && catalog.TryGet(value, out InventoryItemDefinition used) ? used.DisplayName : null;
                case "equipped":
                    InventoryContainer bag = request.Inventory != null ? request.Inventory.Container : null;
                    return bag != null && bag.TryGetByInstanceId(value, out _, out InventorySlotState worn) && !worn.IsEmpty ? worn.Definition.DisplayName : null;
                case "zone":
                    return string.IsNullOrWhiteSpace(value) ? null : value;
                default:
                    return null;
            }
        }

        // ─── Equipment slot ─────────────────────────────────────────────────────────────────────────────────────

        public static bool EquipmentSlot(object subject, InventoryTooltipContent content, in InventoryTooltipRequest request)
        {
            InventoryEquipmentSlotDefinition slot = (subject as InventoryTooltipEquipmentSlot)?.Slot;
            InventoryLoadoutController loadout = request.Loadout;
            if (slot == null || loadout == null || loadout.Equipment == null) return false;
            InventoryUITheme theme = request.Theme;
            InventoryItemDefinition equipped = loadout.Equipment.GetEquipped(slot.SlotId);
            if (equipped != null)
            {
                // An equipped item shows its own tooltip.
                string instance = loadout.Equipment.GetEquippedInstanceId(slot.SlotId);
                InventoryContainer bag = request.Inventory != null ? request.Inventory.Container : null;
                int index = bag == null ? -1 : !string.IsNullOrEmpty(instance) ? bag.FindByInstanceId(instance) : bag.FindFirst(equipped.ItemId);
                InventorySlotState state = index >= 0 ? bag.GetSlot(index) : null;
                if (state == null || state.IsEmpty) state = new InventorySlotState(equipped, 1, equipped.MaxDurability, 0, instance);
                return Item(state, content, request);
            }

            InventoryItemDefinition mainHand = loadout.Equipment.GetEquipped(InventoryEquipmentSlot.MainHand);
            bool lockedByTwoHands = slot.LegacySlot == InventoryEquipmentSlot.OffHand && mainHand != null && mainHand.TwoHanded;
            if (lockedByTwoHands)
            {
                content.Header(null, InventoryLocalization.Format("inventory-v3.tooltip.slot-locked", "{0} · locked", slot.DisplayName), null, P.Loss(theme));
                content.Text(InventoryLocalization.Format("inventory-v3.tooltip.two-handed", "Your {0} uses both hands. Unequip it to use this slot.", mainHand.DisplayName));
                return true;
            }

            content.Header(null, InventoryLocalization.Format("inventory-v3.tooltip.slot-empty", "{0} · empty", slot.DisplayName), null, P.Muted(theme), null, P.Text(theme));
            int fits = 0;
            InventoryContainer container = request.Inventory != null ? request.Inventory.Container : null;
            if (container != null)
                for (int i = 0; i < container.Capacity; i++)
                {
                    InventorySlotState candidate = container.GetSlot(i);
                    if (candidate != null && !candidate.IsEmpty && Fits(candidate.Definition, slot)) fits++;
                }
            content.Row(InventoryLocalization.Get("inventory-v3.tooltip.in-bag", "In your bag"),
                fits > 0 ? InventoryLocalization.Format("inventory-v3.tooltip.fit-count", "{0} that fit", fits) : InventoryLocalization.Get("inventory-v3.tooltip.none-fit", "Nothing that fits"),
                fits > 0 ? InventoryTooltipTone.Normal : InventoryTooltipTone.Muted);
            if (fits > 0) content.AddPrompt("LMB", InventoryLocalization.Get("inventory-v3.tooltip.pick-one", "Pick one"));
            return true;
        }

        /// <summary>True when <paramref name="item"/> can go in <paramref name="slot"/> (one-handed weapons also go in the off hand).</summary>
        public static bool Fits(InventoryItemDefinition item, InventoryEquipmentSlotDefinition slot)
        {
            if (item == null || !item.IsEquippable || slot == null) return false;
            if (item.EquipmentSlotId == slot.SlotId || item.AlsoCoversSlot(slot.SlotId)) return true;
            return slot.LegacySlot == InventoryEquipmentSlot.OffHand && item.EquipmentSlot == InventoryEquipmentSlot.MainHand && !item.TwoHanded;
        }

        // ─── Capacity ───────────────────────────────────────────────────────────────────────────────────────────

        public static bool Capacity(object subject, InventoryTooltipContent content, in InventoryTooltipRequest request)
        {
            var inventory = subject as InventoryV3Controller;
            InventoryContainer bag = inventory != null ? inventory.Container : null;
            if (bag == null) return false;
            InventoryUITheme theme = request.Theme;
            float weight = inventory.CarryWeight;
            float limit = inventory.MaxCarryWeight;
            bool over = inventory.IsOverweight;
            content.Live = true;
            if (over)
                content.Header(null, InventoryLocalization.Get("inventory-v3.tooltip.over-limit", "Over your carry limit"),
                    InventoryLocalization.Format("inventory-v3.tooltip.too-heavy", "{0} kg too heavy", Number(weight - limit)), P.Loss(theme));
            else
                content.Header(null, InventoryLocalization.Get("inventory-v3.tooltip.carry", "Carry weight"),
                    limit > 0f ? InventoryLocalization.Format("inventory-v3.tooltip.carry-left", "{0} kg to spare", Number(limit - weight)) : null, P.Accent(theme));

            content.Row(InventoryLocalization.Get("inventory-v3.details.weight", "Weight"),
                limit > 0f ? Number(weight) + " / " + Number(limit) + " kg" : Number(weight) + " kg", over ? InventoryTooltipTone.Loss : InventoryTooltipTone.Normal);
            if (limit > 0f)
            {
                float fill = weight / limit;
                content.Meter(fill, over ? P.Loss(theme) : fill >= 0.9f ? P.Kind(theme, InventoryNotificationKind.Warning) : P.Gain(theme));
                if (over)
                    content.Text(inventory.BlocksOverWeight
                        ? InventoryLocalization.Get("inventory-v3.tooltip.over-block", "New items that would go over it are refused, and you move more slowly.")
                        : InventoryLocalization.Get("inventory-v3.tooltip.over-encumber", "You move more slowly until you drop or stash some."), InventoryTooltipTone.Loss);
                // The limit's parts, when anything changes it.
                InventoryCapacityProfile profile = inventory.CapacityProfile;
                float scale = inventory.CarryWeightScale;
                if (profile != null && (inventory.BonusCarryWeight > 0f || !Mathf.Approximately(scale, 1f)))
                {
                    content.Row(InventoryLocalization.Get("inventory-v3.tooltip.limit-base", "Base limit"), Number(profile.MaxCarryWeight) + " kg");
                    if (inventory.BonusCarryWeight > 0f)
                        content.Row(InventoryLocalization.Get("inventory-v3.tooltip.limit-bonus", "Bag upgrades"), "+" + Number(inventory.BonusCarryWeight) + " kg", InventoryTooltipTone.Gain);
                    if (!Mathf.Approximately(scale, 1f))
                        content.Row(InventoryLocalization.Get("inventory-v3.tooltip.limit-status", "Status effects"),
                            (scale > 1f ? "+" : "−") + Mathf.RoundToInt(Mathf.Abs(scale - 1f) * 100f) + "%", scale > 1f ? InventoryTooltipTone.Gain : InventoryTooltipTone.Loss);
                }
            }
            content.Row(InventoryLocalization.Get("inventory-v3.tooltip.slots", "Slots"), bag.OccupiedSlotCount + " / " + bag.Capacity,
                bag.OccupiedSlotCount >= bag.Capacity ? InventoryTooltipTone.Loss : InventoryTooltipTone.Normal);

            // More detail: the three heaviest stacks.
            Heaviest(bag, content);
            return true;
        }

        private static readonly int[] heaviest = new int[3];

        private static void Heaviest(InventoryContainer bag, InventoryTooltipContent content)
        {
            for (int k = 0; k < heaviest.Length; k++) heaviest[k] = -1;
            for (int i = 0; i < bag.Capacity; i++)
            {
                float weight = StackWeight(bag.GetSlot(i));
                if (weight <= 0f) continue;
                for (int k = 0; k < heaviest.Length; k++)
                {
                    if (heaviest[k] >= 0 && StackWeight(bag.GetSlot(heaviest[k])) >= weight) continue;
                    for (int m = heaviest.Length - 1; m > k; m--) heaviest[m] = heaviest[m - 1];
                    heaviest[k] = i;
                    break;
                }
            }
            if (heaviest[0] < 0) return;
            content.Heading(InventoryLocalization.Get("inventory-v3.tooltip.heaviest", "Heaviest"), true);
            foreach (int index in heaviest)
            {
                if (index < 0) break;
                InventorySlotState slot = bag.GetSlot(index);
                string name = slot.Quantity > 1 ? slot.Definition.DisplayName + " × " + slot.Quantity : slot.Definition.DisplayName;
                content.Row(name, Number(StackWeight(slot)) + " kg", InventoryTooltipTone.Normal, true);
            }
        }

        private static float StackWeight(InventorySlotState slot) =>
            slot == null || slot.IsEmpty || slot.Definition == null ? 0f : slot.Definition.Weight * slot.Quantity;

        // ─── Hotbar ─────────────────────────────────────────────────────────────────────────────────────────────

        public static bool Hotbar(object subject, InventoryTooltipContent content, in InventoryTooltipRequest request)
        {
            var hotbar = subject as InventoryTooltipHotbar;
            InventoryLoadoutController loadout = request.Loadout;
            if (hotbar == null || loadout == null || loadout.Hotbar == null || hotbar.Index < 0 || hotbar.Index >= loadout.Hotbar.Capacity) return false;
            InventoryItemDefinition item = loadout.Hotbar.GetAssignment(hotbar.Index);
            if (item == null) return false;
            InventoryContainer bag = request.Inventory != null ? request.Inventory.Container : null;
            string instance = loadout.Hotbar.GetAssignmentInstanceId(hotbar.Index);
            int index = bag == null ? -1 : !string.IsNullOrEmpty(instance) ? bag.FindByInstanceId(instance) : bag.FindFirst(item.ItemId);
            InventorySlotState state = index >= 0 ? bag.GetSlot(index) : null;
            int owned = bag != null ? bag.GetTotalQuantity(item.ItemId) : 0;
            if (state == null || state.IsEmpty)
            {
                content.Header(item.Icon, item.DisplayName, RarityName(item.Rarity) + "  ·  " + CategoryName(item), P.Rarity(request.Theme, item.Rarity));
                content.Text(InventoryLocalization.Get("inventory-v3.tooltip.hotbar-none", "None left in your bag."), InventoryTooltipTone.Loss);
            }
            else
            {
                Item(state, content, request);
                if (item.Stackable && owned > 1)
                    content.Row(InventoryLocalization.Get("inventory-v3.tooltip.in-bag", "In your bag"), owned.ToString());
            }
            string key = HotbarSlotView.KeyLabelFor(request.Input, hotbar.Index);
            if (!string.IsNullOrEmpty(key)) content.AddPrompt(key, InventoryLocalization.Get("inventory-v3.tooltip.use", "Use"));
            else content.AddPrompt("LMB", InventoryLocalization.Get("inventory-v3.tooltip.use", "Use"));
            if (item.IsAmmo && loadout.Ammo != null && item.AmmoType != null)
            {
                int kinds = loadout.Ammo.Matching(item.AmmoType).Count;
                if (kinds > 1)
                {
                    string next = request.KeyOf(InventoryInputCommand.NextAmmo);
                    if (!string.IsNullOrEmpty(next)) content.AddPrompt(next, InventoryLocalization.Get("inventory-v3.tooltip.next-ammo", "Next ammo"));
                }
            }
            content.AddPrompt("RMB", InventoryLocalization.Get("inventory-v3.tooltip.unbind", "Remove"));
            return true;
        }

        // ─── Price ──────────────────────────────────────────────────────────────────────────────────────────────

        public static bool Price(object subject, InventoryTooltipContent content, in InventoryTooltipRequest request)
        {
            var price = subject as InventoryTooltipPrice;
            InventoryPriceQuote quote = price?.Quote;
            if (quote == null || price.Item == null) return false;
            if (!quote.HasAdjustments && !quote.IsBlocked) return false;
            InventoryUITheme theme = request.Theme;
            string currency = price.Currency != null ? price.Currency.DisplayName : string.Empty;
            content.Header(price.Item.Icon, price.Item.DisplayName, price.Selling
                ? InventoryLocalization.Get("inventory-v3.tooltip.sell-price", "Sell price")
                : InventoryLocalization.Get("inventory-v3.tooltip.buy-price", "Buy price"), P.Accent(theme));
            content.Row(InventoryLocalization.Get("inventory-v3.tooltip.value", "Value"), Money(quote.UnitBase));
            foreach (InventoryPriceAdjustment adjustment in quote.Adjustments)
            {
                if (adjustment.Amount == 0) continue;
                // A lower buy price and a higher sell price are good for the player.
                bool good = price.Selling ? adjustment.Amount > 0 : adjustment.Amount < 0;
                string percent = Mathf.Abs(adjustment.Percent) > 0.001f
                    ? Muted(theme, (adjustment.Percent > 0f ? "+" : "−") + Mathf.Abs(adjustment.Percent).ToString("0.#", CultureInfo.CurrentCulture) + "%  ")
                    : string.Empty;
                content.Row(adjustment.Label, percent + (adjustment.Amount > 0 ? "+" : "−") + Money(System.Math.Abs(adjustment.Amount)),
                    good ? InventoryTooltipTone.Gain : InventoryTooltipTone.Loss);
            }
            content.Separator();
            content.Row(price.Selling ? InventoryLocalization.Get("inventory-v3.tooltip.you-get", "You get") : InventoryLocalization.Get("inventory-v3.tooltip.you-pay", "You pay"),
                Money(quote.UnitPrice) + (string.IsNullOrEmpty(currency) ? string.Empty : " " + currency), InventoryTooltipTone.Accent);
            if (quote.Quantity > 1)
                content.Row(InventoryLocalization.Format("inventory-v3.tooltip.for-n", "For {0}", quote.Quantity), Money(quote.Total), InventoryTooltipTone.Accent);
            if (price.Balance >= 0)
            {
                long after = price.Selling ? price.Balance + quote.Total : price.Balance - quote.Total;
                content.Row(InventoryLocalization.Get("inventory-v3.tooltip.balance", "Balance"), Money(price.Balance) + "  →  " + Money(after),
                    after < 0 ? InventoryTooltipTone.Loss : InventoryTooltipTone.Normal);
            }
            if (quote.IsBlocked) content.Text(quote.BlockReason, InventoryTooltipTone.Loss);
            if (!price.Selling && price.SellBack >= 0)
                content.Row(InventoryLocalization.Get("inventory-v3.tooltip.sells-back", "Sells back for"), Money(price.SellBack), InventoryTooltipTone.Normal, true);
            return true;
        }

        // ─── Ingredient ─────────────────────────────────────────────────────────────────────────────────────────

        public static bool Ingredient(object subject, InventoryTooltipContent content, in InventoryTooltipRequest request)
        {
            var ingredient = subject as InventoryTooltipIngredient;
            InventoryItemDefinition item = ingredient?.Item;
            if (item == null) return false;
            InventoryUITheme theme = request.Theme;
            bool shortOf = ingredient.Have < ingredient.Need;
            content.Header(item.Icon, item.DisplayName, RarityName(item.Rarity) + "  ·  " + CategoryName(item), shortOf ? P.Loss(theme) : P.Rarity(theme, item.Rarity),
                null, P.Rarity(theme, item.Rarity));
            content.Row(InventoryLocalization.Get("inventory-v3.tooltip.you-have", "You have"),
                shortOf
                    ? InventoryLocalization.Format("inventory-v3.tooltip.have-short", "{0} of {1} · short {2}", ingredient.Have, ingredient.Need, ingredient.Need - ingredient.Have)
                    : InventoryLocalization.Format("inventory-v3.tooltip.have-enough", "{0} of {1}", ingredient.Have, ingredient.Need),
                shortOf ? InventoryTooltipTone.Loss : InventoryTooltipTone.Gain);

            // Make it from: learned recipes only.
            InventoryWorkbench workbench = request.Inventory != null ? request.Inventory.GetComponent<InventoryWorkbench>() : null;
            if (workbench != null && workbench.RecipeCatalog != null)
            {
                textBuffer.Clear();
                int extra = 0;
                foreach (InventoryRecipeDefinition recipe in InventoryContentIndex.RecipesMaking(workbench.RecipeCatalog, item))
                {
                    if (!workbench.RecipeBook.IsLearned(recipe.RecipeId)) continue;
                    if (textBuffer.Count < MaxListed) textBuffer.Add(recipe.DisplayName);
                    else extra++;
                }
                if (textBuffer.Count > 0)
                {
                    content.Separator();
                    content.Check(true, InventoryLocalization.Format("inventory-v3.tooltip.make-from", "You can make it: {0}", string.Join(", ", textBuffer) +
                        (extra > 0 ? " +" + extra : string.Empty)));
                }
            }
            if (!string.IsNullOrWhiteSpace(item.Description))
            {
                content.Separator(true);
                content.Text(item.Description, InventoryTooltipTone.Muted, true);
            }
            content.Note = item.TooltipNote;
            return true;
        }

        // ─── Action ─────────────────────────────────────────────────────────────────────────────────────────────

        public static bool Action(object subject, InventoryTooltipContent content, in InventoryTooltipRequest request)
        {
            var action = subject as InventoryTooltipAction;
            if (action == null || !action.Blocked) return false;
            InventoryUITheme theme = request.Theme;
            content.Header(action.Icon, string.IsNullOrEmpty(action.Title) ? InventoryLocalization.Get("inventory-v3.tooltip.cant-yet", "Can't do this yet") : action.Title,
                action.Subtitle, P.Loss(theme), null, P.Text(theme));
            if (action.Checks.Count > 0)
                foreach ((bool met, string text) in action.Checks) content.Check(met, text);
            else content.Text(action.Reason, InventoryTooltipTone.Loss);
            return true;
        }

        /// <summary>
        /// Fills <paramref name="action"/> from a station preview: a tick or cross per material and cost, then the block
        /// reason when it is something else (wrong station, not learned, bag full). Nothing when it isn't blocked.
        /// </summary>
        public static void FillChecklist(InventoryTooltipAction action, IEnumerable<InventoryIngredientStatus> materials,
            IEnumerable<InventoryCurrencyCostStatus> costs, InventoryStationBlockReason reason, string reasonText)
        {
            if (action == null || reason == InventoryStationBlockReason.None || reason == InventoryStationBlockReason.NeedsConfirmation) return;
            if (materials != null)
                foreach (InventoryIngredientStatus material in materials)
                    if (material.Item != null)
                        action.Checks.Add((!material.IsShort, InventoryLocalization.Format("inventory-v3.tooltip.check-item", "{0}  {1} / {2}",
                            material.Item.DisplayName, material.Have, material.Need)));
            if (costs != null)
                foreach (InventoryCurrencyCostStatus cost in costs)
                    if (cost.Currency != null)
                        action.Checks.Add((!cost.IsShort, InventoryLocalization.Format("inventory-v3.tooltip.check-cost", "{0} {1}  (you have {2})",
                            Money(cost.Amount), cost.Currency.DisplayName, Money(cost.Balance))));
            bool listed = reason == InventoryStationBlockReason.MissingItems || reason == InventoryStationBlockReason.Currency;
            if (!listed && !string.IsNullOrWhiteSpace(reasonText)) action.Checks.Add((false, reasonText));
            else if (!listed) action.Reason = InventoryLocalization.Get("inventory-v3.tooltip.cant-yet", "Can't do this yet");
        }

        // ─── Simple ─────────────────────────────────────────────────────────────────────────────────────────────

        public static bool Simple(object subject, InventoryTooltipContent content, in InventoryTooltipRequest request)
        {
            var simple = subject as InventoryTooltipSimple;
            if (simple == null || string.IsNullOrWhiteSpace(simple.Title) && string.IsNullOrWhiteSpace(simple.Body)) return false;
            if (!string.IsNullOrEmpty(simple.Value)) content.Row(simple.Title, simple.Value, simple.ValueTone);
            else if (!string.IsNullOrWhiteSpace(simple.Title)) content.Text(simple.Title);
            if (!string.IsNullOrWhiteSpace(simple.Body)) content.Text(simple.Body, InventoryTooltipTone.Muted);
            return true;
        }

        // ─── Helpers ────────────────────────────────────────────────────────────────────────────────────────────

        private static bool IsEquipped(InventorySlotState slot, in InventoryTooltipRequest request)
        {
            if (request.Loadout == null || request.Loadout.Equipment == null || slot.Definition == null || !slot.Definition.IsEquippable) return false;
            string instance = request.Loadout.Equipment.GetEquippedInstanceId(slot.Definition.EquipmentSlotId);
            if (!string.IsNullOrEmpty(instance) && instance == slot.InstanceId) return true;
            if (slot.Definition.EquipmentSlot != InventoryEquipmentSlot.MainHand) return false;
            string offHand = request.Loadout.Equipment.GetEquippedInstanceId(request.Loadout.Equipment.ResolveLegacySlotId(InventoryEquipmentSlot.OffHand));
            return !string.IsNullOrEmpty(offHand) && offHand == slot.InstanceId;
        }

        public static string RarityName(InventoryItemRarity rarity) =>
            InventoryLocalization.Get("inventory-v3.rarity." + rarity.ToString().ToLowerInvariant(), rarity.ToString());

        public static string CategoryName(InventoryItemDefinition item) =>
            InventoryLocalization.Get("inventory-v3.category." + item.Category.ToString().ToLowerInvariant(),
                System.Text.RegularExpressions.Regex.Replace(item.Category.ToString(), "(\\B[A-Z])", " $1"));

        public static string Number(float value) => value.ToString("0.##", CultureInfo.CurrentCulture);

        private static string Signed(float value) => (value > 0f ? "+" : value < 0f ? "−" : string.Empty) + Number(Mathf.Abs(value));

        private static string Money(long value) => value.ToString("N0", CultureInfo.CurrentCulture);

        private static string Muted(InventoryUITheme theme, string text) =>
            "<color=#" + ColorUtility.ToHtmlStringRGB(P.Muted(theme)) + ">" + text + "</color>";

        private static string Capitalise(string text) =>
            string.IsNullOrEmpty(text) ? text : char.ToUpper(text[0], CultureInfo.CurrentCulture) + text.Substring(1);
    }
}
