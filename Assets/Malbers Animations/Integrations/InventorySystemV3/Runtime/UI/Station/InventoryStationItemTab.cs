using System;
using System.Collections.Generic;
using System.Linq;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>What a station window tab needs to run an item operation.</summary>
    public sealed class InventoryStationTabContext
    {
        public InventoryWorkbench Workbench;
        public InventoryCraftingStation Station;
        public Predicate<string> IsReserved;
        public Random Random;

        public InventoryContainer Inventory => Workbench != null ? Workbench.Inventory : null;
        public InventoryCurrencyLedger Ledger => Workbench != null ? Workbench.Ledger : null;
        public IInventoryModificationRules Rules => Workbench != null ? Workbench.Rules : null;
        public InventoryModificationCatalog Catalog => Workbench != null ? Workbench.ModificationCatalog : null;
    }

    /// <summary>
    /// A station window tab that works on items in the backpack (Salvage, Repair, Enhance, Socket, Enchant). The window
    /// lists the items the tab accepts, previews the operation for the selected one, confirms before anything
    /// irreversible, and runs it. Tabs with choices (which gem, which enchantment) expose options that the quantity
    /// buttons cycle through; tabs with a bulk action show it on the Max button.
    /// </summary>
    public abstract class InventoryStationItemTab
    {
        public abstract InventoryStationTabs Tab { get; }
        public abstract string Label { get; }
        /// <summary>The action button's verb, such as "Salvage".</summary>
        public abstract string Verb { get; }
        /// <summary>Label above the result lines.</summary>
        public virtual string ResultLabel => "Result";
        /// <summary>Seconds to hold the action button; destructive tabs use a hold.</summary>
        public virtual float HoldSeconds => 0f;
        public virtual string EmptyText => "Nothing here can use this.";

        /// <summary>Items this tab lists.</summary>
        public abstract bool Lists(InventorySlotState slot, InventoryStationTabContext context);
        public abstract InventoryItemOperationPreview Preview(InventoryStationTabContext context, int slotIndex, int option);
        public abstract InventoryStationOperationResult Execute(InventoryStationTabContext context, int slotIndex, int option);

        /// <summary>One line describing the operation for the details pane.</summary>
        public virtual string Describe(InventoryItemOperationPreview preview) => string.Empty;
        /// <summary>The action button's label for the chosen option, such as "Place rune El".</summary>
        public virtual string ActionLabel(InventoryStationTabContext context, int slotIndex, int option) => Verb;

        /// <summary>Short row status when the operation can run.</summary>
        public virtual string ReadyText(InventoryItemOperationPreview preview) => Verb;

        /// <summary>Choices for the selected item (gems, enchantments). Empty when the tab has none.</summary>
        public virtual IReadOnlyList<string> Options(InventoryStationTabContext context, int slotIndex) => Array.Empty<string>();

        /// <summary>The bulk action's label, or null when the tab has none.</summary>
        public virtual string BulkLabel(InventoryStationTabContext context) => null;
        public virtual InventoryItemOperationPreview PreviewBulk(InventoryStationTabContext context) => null;
        public virtual InventoryStationOperationResult ExecuteBulk(InventoryStationTabContext context) =>
            InventoryStationOperationResult.Failure(InventoryStationBlockReason.InvalidRequest, "This tab has no bulk action.");
    }

    /// <summary>Salvage tab: break gear down into materials, one item or everything common at once.</summary>
    public sealed class InventoryStationSalvageTab : InventoryStationItemTab
    {
        public override InventoryStationTabs Tab => InventoryStationTabs.Salvage;
        public override string Label => "Salvage";
        public override string Verb => "Salvage";
        public override string ResultLabel => "You get";
        public override float HoldSeconds => 0.6f;
        public override string EmptyText => "Nothing you carry can be salvaged.";

        public override bool Lists(InventorySlotState slot, InventoryStationTabContext context) =>
            slot != null && !slot.IsEmpty && slot.Definition.Salvageable && !slot.Definition.Stackable &&
            slot.Definition.Category != InventoryItemCategory.KeyItem;

        public override InventoryItemOperationPreview Preview(InventoryStationTabContext context, int slotIndex, int option) =>
            context.Workbench.Salvage.Preview(context.Inventory, slotIndex, context.Workbench.SalvageProfile, context.IsReserved, context.Rules);

        public override InventoryStationOperationResult Execute(InventoryStationTabContext context, int slotIndex, int option) =>
            context.Workbench.Salvage.Execute(context.Inventory, slotIndex, context.Workbench.SalvageProfile, context.IsReserved,
                context.Rules, context.Random);

        public override string Describe(InventoryItemOperationPreview preview) =>
            "Break it down into materials. Gems come back; runes and enchantments are destroyed.";

        public override string BulkLabel(InventoryStationTabContext context)
        {
            InventorySalvageProfile profile = context.Workbench.SalvageProfile;
            // Every unequipped item of this rarity or lower, for example "Salvage all up to Uncommon".
            return profile == null ? null : $"Salvage all up to {profile.BulkMaximumRarity}";
        }

        public override InventoryItemOperationPreview PreviewBulk(InventoryStationTabContext context) =>
            context.Workbench.Salvage.PreviewAll(context.Inventory, context.Workbench.SalvageProfile, context.IsReserved, context.Rules);

        public override InventoryStationOperationResult ExecuteBulk(InventoryStationTabContext context) =>
            context.Workbench.Salvage.ExecuteAll(context.Inventory, context.Workbench.SalvageProfile, context.IsReserved, context.Rules, context.Random);
    }

    /// <summary>Enhance tab: raise the enhancement level, optionally protected by the profile's protection item.</summary>
    public sealed class InventoryStationEnhanceTab : InventoryStationItemTab
    {
        public override InventoryStationTabs Tab => InventoryStationTabs.Enhance;
        public override string Label => "Enhance";
        public override string Verb => "Enhance";
        public override float HoldSeconds => 0.6f;
        public override string EmptyText => "Nothing you carry can be enhanced.";

        public override bool Lists(InventorySlotState slot, InventoryStationTabContext context) =>
            slot != null && !slot.IsEmpty && slot.Definition.CanEnhance;

        public override IReadOnlyList<string> Options(InventoryStationTabContext context, int slotIndex)
        {
            InventoryItemDefinition charm = context.Workbench.EnhancementProfile?.ProtectionItem;
            if (charm == null) return Array.Empty<string>();
            int owned = context.Inventory.GetTotalQuantity(charm.ItemId);
            return new[] { "No protection", $"{charm.DisplayName} ({owned})" };
        }

        public override InventoryItemOperationPreview Preview(InventoryStationTabContext context, int slotIndex, int option) =>
            context.Workbench.Enhancement.Preview(context.Inventory, slotIndex, context.Workbench.EnhancementProfile, context.Ledger, option == 1);

        public override InventoryStationOperationResult Execute(InventoryStationTabContext context, int slotIndex, int option) =>
            context.Workbench.Enhancement.Execute(context.Inventory, slotIndex, context.Workbench.EnhancementProfile, context.Ledger,
                option == 1, context.Random);

        public override string Describe(InventoryItemOperationPreview preview) =>
            "Raise the enhancement level to grow its bonuses. Every attempt uses its materials, whatever the roll.";

        public override string ReadyText(InventoryItemOperationPreview preview) =>
            $"+{preview.Modifications.EnhancementLevel} → +{preview.Modifications.EnhancementLevel + 1}  ·  {preview.SuccessChance:P0}";
    }

    /// <summary>Socket tab: set and remove gems, place permanent runes, and see which rune words the runes can spell.</summary>
    public sealed class InventoryStationSocketTab : InventoryStationItemTab
    {
        public override InventoryStationTabs Tab => InventoryStationTabs.Socket;
        public override string Label => "Socket";
        public override string Verb => "Apply";
        public override string ResultLabel => "Returned";
        public override string EmptyText => "Nothing you carry has sockets or rune slots.";

        public override bool Lists(InventorySlotState slot, InventoryStationTabContext context) =>
            slot != null && !slot.IsEmpty && (slot.Definition.SocketCount > 0 || slot.Definition.RuneSlotCount > 0);

        private static List<InventorySocketChoice> Choices(InventoryStationTabContext context, int slotIndex) =>
            context.Workbench.Socketing.Choices(context.Inventory, slotIndex, context.Catalog);

        public override IReadOnlyList<string> Options(InventoryStationTabContext context, int slotIndex) =>
            Choices(context, slotIndex).Select(choice => choice.Label).ToList();

        public override InventoryItemOperationPreview Preview(InventoryStationTabContext context, int slotIndex, int option)
        {
            List<InventorySocketChoice> choices = Choices(context, slotIndex);
            if (option >= 0 && option < choices.Count)
                return context.Workbench.Socketing.Preview(context.Inventory, slotIndex, choices[option], context.Catalog, context.Ledger);
            InventoryItemOperations.TryGetSlot(context.Inventory, slotIndex, out InventorySlotState slot);
            var empty = new InventoryItemOperationPreview(slotIndex, slot);
            Describe(empty, slot, context);
            return empty.Block(InventoryStationBlockReason.NotEligible, "You carry no gem or rune that fits, and nothing is socketed.");
        }

        public override InventoryStationOperationResult Execute(InventoryStationTabContext context, int slotIndex, int option)
        {
            List<InventorySocketChoice> choices = Choices(context, slotIndex);
            return option >= 0 && option < choices.Count
                ? context.Workbench.Socketing.Execute(context.Inventory, slotIndex, choices[option], context.Catalog, context.Ledger)
                : InventoryStationOperationResult.Failure(InventoryStationBlockReason.NotEligible, "Choose a gem or rune.");
        }

        public override string ActionLabel(InventoryStationTabContext context, int slotIndex, int option)
        {
            List<InventorySocketChoice> choices = Choices(context, slotIndex);
            return option >= 0 && option < choices.Count ? choices[option].Label : Verb;
        }

        public override string Describe(InventoryItemOperationPreview preview) =>
            "Gems can be removed for a fee. Runes are permanent; placed in the right order they spell rune words.";

        public override string ReadyText(InventoryItemOperationPreview preview)
        {
            InventoryItemDefinition item = preview.Item;
            if (item == null) return Verb;
            return $"Gems {preview.Modifications.GemCount}/{item.SocketCount}  ·  Runes {preview.Modifications.RuneIds.Count}/{item.RuneSlotCount}";
        }

        private static void Describe(InventoryItemOperationPreview preview, InventorySlotState slot, InventoryStationTabContext context)
        {
            if (slot == null) return;
            preview.Facts.Add($"Gems {slot.Modifications.GemCount} of {slot.Definition.SocketCount}  ·  Runes {slot.Modifications.RuneIds.Count} of {slot.Definition.RuneSlotCount}");
        }
    }

    /// <summary>Enchant tab: apply one of the catalog's enchantments (confirming a replacement), or remove the current one.</summary>
    public sealed class InventoryStationEnchantTab : InventoryStationItemTab
    {
        public override InventoryStationTabs Tab => InventoryStationTabs.Enchant;
        public override string Label => "Enchant";
        public override string Verb => "Enchant";
        public override string EmptyText => "Nothing you carry can be enchanted.";

        public override bool Lists(InventorySlotState slot, InventoryStationTabContext context) =>
            slot != null && !slot.IsEmpty && slot.Definition.CanEnchant;

        /// <summary>Enchantments for this item, then "remove" (null) when it has one.</summary>
        private static List<InventoryEnchantmentDefinition> Choices(InventoryStationTabContext context, int slotIndex)
        {
            var choices = new List<InventoryEnchantmentDefinition>();
            if (!InventoryItemOperations.TryGetSlot(context.Inventory, slotIndex, out InventorySlotState slot) || context.Catalog == null) return choices;
            choices.AddRange(context.Catalog.Enchantments.Where(value => value != null && value.Accepts(slot.Definition)));
            if (slot.Modifications.HasEnchantment) choices.Add(null);
            return choices;
        }

        private static InventoryStationType StationType(InventoryStationTabContext context) =>
            context.Station != null ? context.Station.StationType : null;

        public override IReadOnlyList<string> Options(InventoryStationTabContext context, int slotIndex)
        {
            InventoryItemOperations.TryGetSlot(context.Inventory, slotIndex, out InventorySlotState slot);
            string current = slot != null ? context.Catalog?.GetDisplayName(slot.Modifications.EnchantmentId) : null;
            return Choices(context, slotIndex).Select(value => value != null ? value.DisplayName : $"Remove {current}").ToList();
        }

        public override InventoryItemOperationPreview Preview(InventoryStationTabContext context, int slotIndex, int option)
        {
            List<InventoryEnchantmentDefinition> choices = Choices(context, slotIndex);
            if (option >= 0 && option < choices.Count && choices[option] == null)
                return context.Workbench.Enchanting.PreviewRemove(context.Inventory, slotIndex, context.Catalog);
            InventoryEnchantmentDefinition chosen = option >= 0 && option < choices.Count ? choices[option] : null;
            InventoryItemOperationPreview preview = context.Workbench.Enchanting.Preview(context.Inventory, slotIndex, chosen,
                context.Ledger, StationType(context), context.Catalog);
            if (chosen != null && !string.IsNullOrEmpty(chosen.EffectSummary))
            {
                preview.Facts.Add(chosen.EffectSummary);
                foreach (InventoryStatusEffectApplication hit in chosen.OnHitEffects.Concat(chosen.GrantsWhileEquipped))
                    if (hit?.effect != null) preview.Facts.Add(hit.effect.Summary);
            }
            return preview;
        }

        public override InventoryStationOperationResult Execute(InventoryStationTabContext context, int slotIndex, int option)
        {
            List<InventoryEnchantmentDefinition> choices = Choices(context, slotIndex);
            if (option >= 0 && option < choices.Count && choices[option] == null)
                return context.Workbench.Enchanting.ExecuteRemove(context.Inventory, slotIndex, context.Catalog);
            return context.Workbench.Enchanting.Execute(context.Inventory, slotIndex, option >= 0 && option < choices.Count ? choices[option] : null,
                context.Ledger, StationType(context), context.Catalog);
        }

        public override string ActionLabel(InventoryStationTabContext context, int slotIndex, int option)
        {
            List<InventoryEnchantmentDefinition> choices = Choices(context, slotIndex);
            return option >= 0 && option < choices.Count && choices[option] == null ? "Remove enchantment" : Verb;
        }

        public override string Describe(InventoryItemOperationPreview preview) =>
            "An item holds one enchantment. A new one replaces the old; limited enchantments fade after their uses.";

        public override string ReadyText(InventoryItemOperationPreview preview) =>
            preview.Modifications.HasEnchantment ? "Enchanted" : "Not enchanted";
    }

    /// <summary>Repair tab: restore durability for currency and materials, one item or everything damaged.</summary>
    public sealed class InventoryStationRepairTab : InventoryStationItemTab
    {
        public override InventoryStationTabs Tab => InventoryStationTabs.Repair;
        public override string Label => "Repair";
        public override string Verb => "Repair";
        public override string EmptyText => "Nothing you carry wears out.";

        public override bool Lists(InventorySlotState slot, InventoryStationTabContext context) =>
            slot != null && !slot.IsEmpty && slot.Definition.UsesDurability;

        public override InventoryItemOperationPreview Preview(InventoryStationTabContext context, int slotIndex, int option) =>
            context.Workbench.Repair.Preview(context.Inventory, slotIndex, context.Workbench.RepairProfile, context.Ledger);

        public override InventoryStationOperationResult Execute(InventoryStationTabContext context, int slotIndex, int option) =>
            context.Workbench.Repair.Execute(context.Inventory, slotIndex, context.Workbench.RepairProfile, context.Ledger);

        public override string Describe(InventoryItemOperationPreview preview) =>
            "Restore full durability. A broken item gives its bonuses again once repaired.";

        public override string ReadyText(InventoryItemOperationPreview preview) =>
            preview.Item != null ? $"{preview.Durability} / {preview.Item.MaxDurability}" : Verb;

        public override string BulkLabel(InventoryStationTabContext context) => "Repair all";

        public override InventoryItemOperationPreview PreviewBulk(InventoryStationTabContext context) =>
            context.Workbench.Repair.PreviewAll(context.Inventory, context.Workbench.RepairProfile, context.Ledger);

        public override InventoryStationOperationResult ExecuteBulk(InventoryStationTabContext context) =>
            context.Workbench.Repair.ExecuteAll(context.Inventory, context.Workbench.RepairProfile, context.Ledger);
    }
}
