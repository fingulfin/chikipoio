using System.Collections.Generic;
using System.Linq;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Builds an <see cref="InventoryUpgradeReport"/> around any operation that changes an item: call <see cref="Begin"/>
    /// before the change (it remembers the item as it is) and <see cref="Complete"/> after it. It only reads; it never
    /// changes the operation. Complete returns null when nothing worth a popup happened: the operation was blocked, or it
    /// removed something (a gem, an enchantment) instead of adding it.
    /// </summary>
    /// <example>
    /// var capture = InventoryUpgradeReportBuilder.Begin(InventoryUpgradeKind.Enchant, bag, slotIndex, catalog);
    /// // ... change the item ...
    /// InventoryUpgradeReport report = capture.Complete(bag);
    /// if (report != null) controller.UpgradeFeed.Publish(report);
    /// </example>
    public sealed class InventoryUpgradeReportBuilder
    {
        private readonly InventoryUpgradeKind kind;
        private readonly IInventoryModificationRules rules;
        private readonly InventoryItemOperationPreview preview;
        private readonly InventoryEnhancementProfile profile;
        private readonly InventoryItemDefinition item;
        private readonly string instanceId;
        private readonly int durability;
        private readonly InventoryItemModifications before;

        private InventoryUpgradeReportBuilder(InventoryUpgradeKind kind, InventorySlotState slot, IInventoryModificationRules rules,
            InventoryItemOperationPreview preview, InventoryEnhancementProfile profile)
        {
            this.kind = kind;
            this.rules = rules;
            this.preview = preview;
            this.profile = profile;
            if (slot == null || slot.IsEmpty) return;
            item = slot.Definition;
            instanceId = slot.InstanceId ?? string.Empty;
            durability = slot.Durability;
            before = InventoryItemModifications.OrNone(slot.Modifications);
        }

        /// <summary>True when the slot held an item to report on.</summary>
        public bool IsValid => item != null && !string.IsNullOrEmpty(instanceId);

        /// <summary>
        /// Remembers the item in <paramref name="slotIndex"/> before it changes. Pass the operation's preview for its odds
        /// and costs, and the enhancement profile for the risky levels.
        /// </summary>
        public static InventoryUpgradeReportBuilder Begin(InventoryUpgradeKind kind, InventoryContainer inventory, int slotIndex,
            IInventoryModificationRules rules = null, InventoryItemOperationPreview preview = null, InventoryEnhancementProfile profile = null)
        {
            InventorySlotState slot = inventory != null && slotIndex >= 0 && slotIndex < inventory.Capacity ? inventory.GetSlot(slotIndex) : null;
            return new InventoryUpgradeReportBuilder(kind, slot, rules, preview, profile);
        }

        /// <summary>Remembers <paramref name="slot"/> before it changes.</summary>
        public static InventoryUpgradeReportBuilder Begin(InventoryUpgradeKind kind, InventorySlotState slot,
            IInventoryModificationRules rules = null, InventoryItemOperationPreview preview = null, InventoryEnhancementProfile profile = null) =>
            new InventoryUpgradeReportBuilder(kind, slot, rules, preview, profile);

        /// <summary>
        /// Builds the report from the item as it is now in <paramref name="inventory"/>. With a station
        /// <paramref name="result"/>, a blocked operation gives null and the enhancement outcome comes from the result.
        /// </summary>
        public InventoryUpgradeReport Complete(InventoryContainer inventory, InventoryStationOperationResult result = null)
        {
            if (!IsValid || result != null && !result.Succeeded) return null;
            int index = inventory != null ? inventory.FindByInstanceId(instanceId) : -1;
            InventorySlotState now = index >= 0 ? inventory.GetSlot(index) : null;
            bool gone = now == null || now.IsEmpty;
            InventoryItemModifications after = gone ? before : InventoryItemModifications.OrNone(now.Modifications);
            InventoryModificationCatalog catalog = rules as InventoryModificationCatalog ?? InventoryLootRuntime.ModificationCatalog;
            IInventoryModificationRules statRules = rules ?? catalog;

            var report = new InventoryUpgradeReport
            {
                Kind = kind,
                Catalog = catalog,
                Item = item,
                InstanceId = instanceId,
                Durability = gone ? durability : now.Durability,
                ModificationsBefore = before,
                ModificationsAfter = after,
                DisplayNameBefore = InventoryItemPresentation.DisplayName(item, before, statRules),
                DisplayNameAfter = InventoryItemPresentation.DisplayName(item, after, statRules)
            };

            bool described;
            switch (kind)
            {
                case InventoryUpgradeKind.Enhance: described = DescribeEnhance(report, result, gone); break;
                case InventoryUpgradeKind.Enchant: described = DescribeEnchant(report, catalog, gone); break;
                default: described = DescribeSocket(report, catalog, gone); break;
            }
            if (!described) return null;

            if (!report.IsDestroyed)
            {
                var service = new InventoryInstanceStatService(statRules);
                int beforeDurability = durability;
                InventoryStatTotals old = InventoryItemComparison.WithWeaponDamage(service.Compute(item, beforeDurability, before), item, beforeDurability);
                InventoryStatTotals fresh = InventoryItemComparison.WithWeaponDamage(service.Compute(item, report.Durability, after), item, report.Durability);
                report.SetStatLines(InventoryItemComparison.Compare(fresh, old));
            }

            if (preview != null)
            {
                foreach (InventoryIngredientStatus material in preview.Materials) report.AddConsumed(material.Item, material.Need);
                foreach (InventoryCurrencyCostStatus cost in preview.Costs) report.AddConsumed(cost.Currency, cost.Amount);
            }
            if (report.ProtectionUsed) report.AddConsumed(report.ProtectionItem, 1);
            return report;
        }

        /// <summary>
        /// A report for a finished craft: the main output, how many, any byproducts, and what the preview said it would use.
        /// Null when the craft failed or made nothing.
        /// </summary>
        public static InventoryUpgradeReport ForCraft(InventoryStationOperationResult result, InventoryRecipeDefinition recipe,
            InventoryCraftPreview preview = null, bool perfect = false)
        {
            if (result == null || !result.Succeeded) return null;
            InventoryProducedItem main = default;
            bool found = false;
            foreach (InventoryProducedItem produced in result.Produced)
            {
                if (produced.IsByproduct || produced.Item == null) continue;
                if (!found) { main = produced; found = true; }
                else if (produced.Item == main.Item) main = new InventoryProducedItem(main.Item, main.Quantity + produced.Quantity, false);
            }
            if (!found) return null;
            var report = new InventoryUpgradeReport
            {
                Kind = InventoryUpgradeKind.Craft,
                Outcome = perfect ? InventoryUpgradeOutcome.PerfectCraft : InventoryUpgradeOutcome.Crafted,
                Item = main.Item,
                Quantity = main.Quantity,
                Recipe = recipe,
                DisplayNameBefore = main.Item.DisplayName,
                DisplayNameAfter = main.Item.DisplayName
            };
            foreach (InventoryProducedItem produced in result.Produced)
                if (produced.IsByproduct && produced.Item != null) report.AddByproduct(produced);
            if (preview != null)
            {
                foreach (InventoryIngredientStatus ingredient in preview.Ingredients) report.AddConsumed(ingredient.Item, ingredient.Need);
                foreach (InventoryCurrencyCostStatus cost in preview.CurrencyCosts) report.AddConsumed(cost.Currency, cost.Amount);
            }
            return report;
        }

        private bool DescribeEnhance(InventoryUpgradeReport report, InventoryStationOperationResult result, bool gone)
        {
            report.PreviousLevel = before.EnhancementLevel;
            report.ResultingLevel = gone ? 0 : report.ModificationsAfter.EnhancementLevel;
            report.MaxLevel = item.MaxEnhancementLevel;
            report.SuccessChance = preview != null ? preview.SuccessChance : 1f;
            report.ProtectionItem = profile != null ? profile.ProtectionItem : null;
            report.FirstRiskyLevel = FirstRiskyLevel(profile);

            InventoryEnhancementOutcome outcome = result != null ? result.EnhancementOutcome : InventoryEnhancementOutcome.None;
            if (outcome == InventoryEnhancementOutcome.None)
            {
                // No station result (an item action or custom code): read the outcome from the levels.
                if (gone) outcome = InventoryEnhancementOutcome.Destroyed;
                else if (report.ResultingLevel > report.PreviousLevel) outcome = InventoryEnhancementOutcome.Upgraded;
                else if (report.ResultingLevel < report.PreviousLevel) outcome = InventoryEnhancementOutcome.Dropped;
                else return false;
            }

            report.ProtectionUsed = result != null && result.ProtectionUsed;
            switch (outcome)
            {
                case InventoryEnhancementOutcome.Upgraded: report.Outcome = InventoryUpgradeOutcome.Upgraded; break;
                case InventoryEnhancementOutcome.Dropped: report.Outcome = InventoryUpgradeOutcome.Dropped; break;
                case InventoryEnhancementOutcome.Destroyed:
                    report.Outcome = InventoryUpgradeOutcome.Destroyed;
                    report.ResultingLevel = 0;
                    break;
                default:
                    report.Outcome = report.ProtectionUsed ? InventoryUpgradeOutcome.ProtectedByCharm : InventoryUpgradeOutcome.Kept;
                    break;
            }
            if (result != null && outcome != InventoryEnhancementOutcome.Destroyed) report.ResultingLevel = result.ResultingLevel;
            return true;
        }

        private bool DescribeEnchant(InventoryUpgradeReport report, InventoryModificationCatalog catalog, bool gone)
        {
            InventoryItemModifications after = report.ModificationsAfter;
            if (gone || !after.HasEnchantment) return false; // removing an enchantment keeps its toast
            if (after.EnchantmentId == before.EnchantmentId && after.EnchantmentUsesRemaining == before.EnchantmentUsesRemaining) return false;
            report.Enchantment = catalog != null ? catalog.GetEnchantment(after.EnchantmentId) : null;
            bool replaced = before.HasEnchantment && before.EnchantmentId != after.EnchantmentId;
            if (replaced)
            {
                report.ReplacedEnchantment = catalog != null ? catalog.GetEnchantment(before.EnchantmentId) : null;
                report.ReplacedEnchantmentName = report.ReplacedEnchantment != null ? report.ReplacedEnchantment.DisplayName
                    : catalog != null ? catalog.GetDisplayName(before.EnchantmentId) : before.EnchantmentId;
            }
            report.Outcome = replaced ? InventoryUpgradeOutcome.ReplacedEnchantment : InventoryUpgradeOutcome.Enchanted;
            return true;
        }

        private bool DescribeSocket(InventoryUpgradeReport report, InventoryModificationCatalog catalog, bool gone)
        {
            if (gone) return false;
            InventoryItemModifications after = report.ModificationsAfter;
            if (after.RuneIds.Count > before.RuneIds.Count)
            {
                string rune = after.RuneIds[after.RuneIds.Count - 1];
                report.Socketable = catalog != null ? catalog.GetSocketable(rune) : null;
                report.SocketIndex = -1;
                report.SocketsFilled = after.RuneIds.Count;
                report.SocketsTotal = item.RuneSlotCount;
                InventoryRuneWordDefinition old = catalog != null ? catalog.GetRuneWord(item, before.RuneIds) : null;
                InventoryRuneWordDefinition word = catalog != null ? catalog.GetRuneWord(item, after.RuneIds) : null;
                report.RuneWord = word != null && word != old ? word : null;
                report.Outcome = report.RuneWord != null ? InventoryUpgradeOutcome.RuneWordCompleted : InventoryUpgradeOutcome.RuneSocketed;
                return true;
            }

            for (int socket = 0; socket < after.GemIds.Count; socket++)
            {
                string was = socket < before.GemIds.Count ? before.GemIds[socket] : string.Empty;
                string gem = after.GemIds[socket];
                if (string.IsNullOrEmpty(gem) || gem == was) continue;
                report.Socketable = catalog != null ? catalog.GetSocketable(gem) : null;
                report.SocketIndex = socket;
                report.SocketsFilled = after.GemCount;
                report.SocketsTotal = item.SocketCount;
                report.Outcome = InventoryUpgradeOutcome.GemSocketed;
                return true;
            }
            return false; // a gem was taken out: that keeps its toast
        }

        private static int FirstRiskyLevel(InventoryEnhancementProfile profile)
        {
            if (profile == null) return -1;
            IEnumerable<InventoryEnhancementStep> risky = profile.Steps.Where(step => step != null && step.successChance < 1f &&
                                                                                       step.failure != InventoryEnhancementFailure.Nothing);
            return risky.Any() ? risky.Min(step => step.level) : -1;
        }
    }
}
