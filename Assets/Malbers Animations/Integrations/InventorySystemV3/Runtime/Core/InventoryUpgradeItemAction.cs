using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A use action that upgrades another item: an enchant scroll (Enchant), a whetstone (Enhance), a repair kit (Repair) or
    /// a gem used straight from the bag (Add gem). By default the player chooses the item in the bag (pick mode) and the
    /// scroll is used up only once they confirm. Scrolls skip station costs but keep every rule a station has: Can Enchant,
    /// valid categories, the highest level, free sockets. Replacing an enchantment asks first.
    /// </summary>
    [CreateAssetMenu(fileName = "Upgrade Item", menuName = "Malbers/Inventory V3/Actions/Upgrade Another Item", order = 69)]
    public sealed class InventoryUpgradeItemAction : InventoryItemAction, IInventoryTargetedAction
    {
        public enum Mode { Enchant, Enhance, Repair, AddGem }
        public enum Target { Pick, EquippedInSlot }

        [SerializeField] private Mode mode = Mode.Enchant;
        [InventoryShowIf(nameof(mode), Mode.Enchant)]
        [SerializeField] private InventoryEnchantmentDefinition enchantment;
        [Tooltip("Levels added (never above the item's highest level).")]
        [InventoryShowIf(nameof(mode), Mode.Enhance)]
        [SerializeField, Min(1)] private int levels = 1;
        [Tooltip("Durability restored. 0 repairs it fully.")]
        [InventoryShowIf(nameof(mode), Mode.Repair)]
        [SerializeField, Min(0)] private int repairAmount;
        [Tooltip("The gem or rune to set. Empty uses the gem this item is (from the modification catalog).")]
        [InventoryShowIf(nameof(mode), Mode.AddGem)]
        [SerializeField] private InventorySocketableDefinition gem;
        [Tooltip("Pick: the player chooses the item in the bag. Equipped in slot: always the item equipped there.")]
        [SerializeField] private Target target = Target.Pick;
        [InventoryShowIf(nameof(target), Target.EquippedInSlot)]
        [SerializeField] private InventoryEquipmentSlotDefinition slot;

        public Mode UpgradeMode => mode;
        public Target TargetMode => target;
        public InventoryEnchantmentDefinition Enchantment => enchantment;
        public bool NeedsPick => target == Target.Pick;

        public string Verb
        {
            get
            {
                switch (mode)
                {
                    case Mode.Enchant: return InventoryLocalization.Get("inventory-v3.action.upgrade.verb-enchant", "Enchant");
                    case Mode.Enhance: return InventoryLocalization.Get("inventory-v3.action.upgrade.verb-enhance", "Sharpen");
                    case Mode.Repair: return InventoryLocalization.Get("inventory-v3.action.upgrade.verb-repair", "Repair");
                    default: return InventoryLocalization.Get("inventory-v3.action.upgrade.verb-socket", "Socket");
                }
            }
        }

        public override string Description
        {
            get
            {
                string which = target == Target.Pick
                    ? InventoryLocalization.Get("inventory-v3.action.upgrade.you-choose", "you choose the item")
                    : InventoryLocalization.Format("inventory-v3.action.upgrade.equipped", "the item in {0}", slot != null ? slot.DisplayName : "a slot");
                switch (mode)
                {
                    case Mode.Enchant:
                        return enchantment == null ? "Enchants an item (choose an enchantment)."
                            : InventoryLocalization.Format("inventory-v3.action.upgrade.enchant", "Enchants with {0} ({1}).", enchantment.DisplayName, which);
                    case Mode.Enhance: return InventoryLocalization.Format("inventory-v3.action.upgrade.enhance", "Enhances by +{0} ({1}).", Mathf.Max(1, levels), which);
                    case Mode.Repair:
                        return repairAmount > 0
                            ? InventoryLocalization.Format("inventory-v3.action.upgrade.repair", "Repairs {0} durability ({1}).", repairAmount, which)
                            : InventoryLocalization.Format("inventory-v3.action.upgrade.repair-full", "Repairs fully ({0}).", which);
                    default:
                        return InventoryLocalization.Format("inventory-v3.action.upgrade.gem", "Sets {0} in a socket ({1}).", gem != null ? gem.name : "this gem", which);
                }
            }
        }

        private string ThingName(in InventoryItemActionContext context) =>
            mode == Mode.Enchant && enchantment != null ? enchantment.DisplayName
            : context.Item != null ? context.Item.DisplayName : name;

        public override string SetupProblem => mode == Mode.Enchant && enchantment == null ? "Choose an enchantment."
            : target == Target.EquippedInSlot && slot == null ? "Choose the equipment slot it works on." : null;

        public override bool CanExecute(in InventoryItemActionContext context, out string reason)
        {
            if (mode == Mode.Enchant && enchantment == null) { reason = "Choose an enchantment."; return false; }
            if (mode == Mode.AddGem && Gem(context) == null) { reason = "Choose the gem or rune to set."; return false; }
            InventoryContainer bag = context.Inventory;
            if (bag == null) { reason = "There's no bag."; return false; }
            if (context.Outcome.ChosenTarget != null)
                return IsValidTarget(context, context.Outcome.ChosenTarget, out reason);
            if (target == Target.EquippedInSlot)
            {
                InventorySlotState equipped = Equipped(context, out int _);
                if (equipped == null)
                {
                    reason = InventoryLocalization.Format("inventory-v3.action.upgrade.nothing-equipped", "Nothing is equipped in {0}", slot != null ? slot.DisplayName : "that slot");
                    return false;
                }
                return IsValidTarget(context, equipped, out reason);
            }
            if (FirstValid(context, out _) != null) { reason = string.Empty; return true; }
            reason = InventoryLocalization.Format("inventory-v3.action.upgrade.no-target", "Nothing in your bag can take {0}", ThingName(context));
            return false;
        }

        public override void Execute(in InventoryItemActionContext context)
        {
            InventorySlotState chosen = context.Outcome.ChosenTarget;
            if (chosen == null)
                chosen = target == Target.EquippedInSlot ? Equipped(context, out _) : FirstValid(context, out _);
            if (chosen != null) ExecuteOn(context, chosen, out _);
        }

        public bool IsValidTarget(in InventoryItemActionContext context, InventorySlotState candidate, out string reason)
        {
            reason = string.Empty;
            if (candidate == null || candidate.IsEmpty) { reason = "Nothing there."; return false; }
            if (context.Slot != null && candidate == context.Slot) { reason = InventoryLocalization.Get("inventory-v3.action.upgrade.self", "That's the item you're using"); return false; }
            InventoryItemDefinition item = candidate.Definition;
            if (item.Stackable) { reason = InventoryLocalization.Get("inventory-v3.action.upgrade.stack", "Only single items can be upgraded"); return false; }
            InventoryItemModifications mods = InventoryItemModifications.OrNone(candidate.Modifications);
            switch (mode)
            {
                case Mode.Enchant:
                    if (!item.CanEnchant) { reason = InventoryLocalization.Get("inventory-v3.action.upgrade.cant-enchant", "Can't be enchanted"); return false; }
                    if (!enchantment.Accepts(item))
                    {
                        reason = InventoryLocalization.Format("inventory-v3.action.upgrade.wrong-kind", "{0} can't take {1}", Plural(item.Category), enchantment.DisplayName);
                        return false;
                    }
                    if (mods.EnchantmentId == enchantment.EnchantmentId && enchantment.Permanent)
                    {
                        reason = InventoryLocalization.Format("inventory-v3.action.upgrade.already", "Already has {0}", enchantment.DisplayName);
                        return false;
                    }
                    return true;
                case Mode.Enhance:
                    if (!item.CanEnhance) { reason = InventoryLocalization.Get("inventory-v3.action.upgrade.cant-enhance", "Can't be enhanced"); return false; }
                    if (mods.EnhancementLevel >= item.MaxEnhancementLevel)
                    {
                        reason = InventoryLocalization.Format("inventory-v3.action.upgrade.max", "Already at its highest level (+{0})", item.MaxEnhancementLevel);
                        return false;
                    }
                    return true;
                case Mode.Repair:
                    if (!item.UsesDurability) { reason = InventoryLocalization.Get("inventory-v3.action.upgrade.no-wear", "Doesn't wear out"); return false; }
                    if (candidate.Durability >= item.MaxDurability) { reason = InventoryLocalization.Get("inventory-v3.action.upgrade.full", "Already at full durability"); return false; }
                    return true;
                default:
                    InventorySocketableDefinition socketable = Gem(context);
                    if (socketable == null) { reason = "Choose the gem or rune to set."; return false; }
                    if (socketable.Kind == InventorySocketableKind.Rune)
                    {
                        if (item.RuneSlotCount == 0) { reason = InventoryLocalization.Get("inventory-v3.action.upgrade.no-runes", "No rune slots"); return false; }
                        if (mods.RuneIds.Count >= item.RuneSlotCount) { reason = InventoryLocalization.Get("inventory-v3.action.upgrade.runes-full", "Its rune slots are full"); return false; }
                        return true;
                    }
                    if (item.SocketCount == 0) { reason = InventoryLocalization.Get("inventory-v3.action.upgrade.no-sockets", "No sockets"); return false; }
                    if (FirstEmptySocket(item, mods) < 0) { reason = InventoryLocalization.Get("inventory-v3.action.upgrade.sockets-full", "Its sockets are full"); return false; }
                    return true;
            }
        }

        public IReadOnlyList<InventoryTargetChange> Preview(in InventoryItemActionContext context, InventorySlotState candidate)
        {
            var rows = new List<InventoryTargetChange>();
            if (candidate == null || candidate.IsEmpty) return rows;
            InventoryItemDefinition item = candidate.Definition;
            InventoryItemModifications mods = InventoryItemModifications.OrNone(candidate.Modifications);
            InventoryModificationCatalog catalog = InventoryLootRuntime.ModificationCatalog;
            switch (mode)
            {
                case Mode.Enchant:
                    string current = mods.HasEnchantment ? catalog?.GetDisplayName(mods.EnchantmentId) ?? mods.EnchantmentId : "None";
                    rows.Add(new InventoryTargetChange("Enchantment", current, enchantment.DisplayName, mods.HasEnchantment && mods.EnchantmentId != enchantment.EnchantmentId));
                    if (mods.HasEnchantment && mods.EnchantmentId != enchantment.EnchantmentId)
                    {
                        string lost = catalog?.GetEnchantment(mods.EnchantmentId)?.Stats.Summary();
                        if (!string.IsNullOrEmpty(lost)) rows.Add(new InventoryTargetChange("Loses", lost, "—", true));
                    }
                    string bonus = enchantment.Stats.Summary();
                    if (!string.IsNullOrEmpty(bonus)) rows.Add(new InventoryTargetChange("Bonus", "—", bonus));
                    if (!string.IsNullOrEmpty(enchantment.EffectSummary)) rows.Add(new InventoryTargetChange("Effect", "—", enchantment.EffectSummary));
                    rows.Add(new InventoryTargetChange("Lasts", "—", enchantment.Permanent ? "Permanent" : $"{enchantment.MaxUses} uses"));
                    break;
                case Mode.Enhance:
                    int level = mods.EnhancementLevel;
                    rows.Add(new InventoryTargetChange("Enhancement", "+" + level, "+" + Mathf.Min(item.MaxEnhancementLevel, level + Mathf.Max(1, levels))));
                    break;
                case Mode.Repair:
                    rows.Add(new InventoryTargetChange("Durability", $"{candidate.Durability} / {item.MaxDurability}", $"{Repaired(candidate)} / {item.MaxDurability}"));
                    break;
                default:
                    InventorySocketableDefinition socketable = Gem(context);
                    if (socketable == null) break;
                    string gemName = socketable.Item != null ? socketable.Item.DisplayName : socketable.name;
                    if (socketable.Kind == InventorySocketableKind.Rune)
                        rows.Add(new InventoryTargetChange($"Rune slot {mods.RuneIds.Count + 1}", "Empty", gemName));
                    else
                        rows.Add(new InventoryTargetChange($"Socket {FirstEmptySocket(item, mods) + 1}", "Empty", gemName));
                    string gemBonus = socketable.Stats.Summary();
                    if (!string.IsNullOrEmpty(gemBonus)) rows.Add(new InventoryTargetChange("Bonus", "—", gemBonus));
                    break;
            }
            return rows;
        }

        public string ConfirmationFor(in InventoryItemActionContext context, InventorySlotState candidate)
        {
            if (mode != Mode.Enchant || candidate == null || candidate.IsEmpty) return null;
            InventoryItemModifications mods = InventoryItemModifications.OrNone(candidate.Modifications);
            if (!mods.HasEnchantment || mods.EnchantmentId == enchantment.EnchantmentId) return null;
            string old = InventoryLootRuntime.ModificationCatalog?.GetDisplayName(mods.EnchantmentId) ?? mods.EnchantmentId;
            return InventoryLocalization.Format("inventory-v3.action.upgrade.replace", "{0} is already enchanted with {1}. Enchanting it with {2} removes {1} for good.",
                candidate.Definition.DisplayName, old, enchantment.DisplayName);
        }

        public bool ExecuteOn(in InventoryItemActionContext context, InventorySlotState chosen, out string reason)
        {
            if (!IsValidTarget(context, chosen, out reason)) return false;
            InventoryContainer bag = context.Inventory;
            InventoryItemModifications mods = InventoryItemModifications.OrNone(chosen.Modifications);
            string itemName = chosen.Definition.DisplayName;
            InventoryOperationResult done;
            string line;
            // Remembers the item before it changes, for the upgrade popup (repairs keep their toast).
            InventoryUpgradeReportBuilder capture = mode == Mode.Repair ? null : InventoryUpgradeReportBuilder.Begin(
                mode == Mode.Enchant ? InventoryUpgradeKind.Enchant : mode == Mode.Enhance ? InventoryUpgradeKind.Enhance : InventoryUpgradeKind.Socket,
                chosen, InventoryLootRuntime.ModificationCatalog);
            switch (mode)
            {
                case Mode.Enchant:
                    done = bag.SetModifications(chosen.InstanceId, mods.WithEnchantment(enchantment.EnchantmentId, enchantment.MaxUses));
                    line = InventoryLocalization.Format("inventory-v3.action.upgrade.done-enchant", "{0} · Enchanted ✦ {1}", itemName, enchantment.DisplayName);
                    break;
                case Mode.Enhance:
                    int level = Mathf.Min(chosen.Definition.MaxEnhancementLevel, mods.EnhancementLevel + Mathf.Max(1, levels));
                    done = bag.SetModifications(chosen.InstanceId, mods.WithEnhancementLevel(level));
                    line = InventoryLocalization.Format("inventory-v3.action.upgrade.done-enhance", "{0} · Sharpened to +{1}", itemName, level);
                    break;
                case Mode.Repair:
                    int repaired = Repaired(chosen);
                    done = bag.SetDurability(chosen.InstanceId, repaired);
                    line = InventoryLocalization.Format("inventory-v3.action.upgrade.done-repair", "{0} · Repaired to {1} / {2}", itemName, repaired, chosen.Definition.MaxDurability);
                    break;
                default:
                    InventorySocketableDefinition socketable = Gem(context);
                    bool rune = socketable.Kind == InventorySocketableKind.Rune;
                    done = bag.SetModifications(chosen.InstanceId, rune
                        ? mods.WithRuneAdded(socketable.SocketableId)
                        : mods.WithGem(FirstEmptySocket(chosen.Definition, mods), socketable.SocketableId));
                    line = InventoryLocalization.Format("inventory-v3.action.upgrade.done-socket", "{0} · Socketed {1}", itemName,
                        socketable.Item != null ? socketable.Item.DisplayName : socketable.name);
                    break;
            }
            if (!done.Succeeded) { reason = done.Message; return false; }
            InventoryUpgradeReport report = capture?.Complete(bag);
            if (report != null && context.Item != null && context.Item.ConsumeOnUse) report.AddConsumed(context.Item, 1);
            context.Outcome.AddUpgrade(report, line);
            reason = string.Empty;
            return true;
        }

        private int Repaired(InventorySlotState candidate) =>
            repairAmount > 0 ? Mathf.Min(candidate.Definition.MaxDurability, candidate.Durability + repairAmount) : candidate.Definition.MaxDurability;

        private InventorySocketableDefinition Gem(in InventoryItemActionContext context) =>
            gem != null ? gem : context.Item != null ? InventoryLootRuntime.ModificationCatalog?.GetSocketableFor(context.Item) : null;

        private InventorySlotState FirstValid(in InventoryItemActionContext context, out int index)
        {
            InventoryContainer bag = context.Inventory;
            for (index = 0; bag != null && index < bag.Capacity; index++)
            {
                InventorySlotState candidate = bag.GetSlot(index);
                if (candidate != null && !candidate.IsEmpty && IsValidTarget(context, candidate, out _)) return candidate;
            }
            index = -1;
            return null;
        }

        private InventorySlotState Equipped(in InventoryItemActionContext context, out int index)
        {
            index = -1;
            InventoryLoadoutController loadout = context.Services.Loadout;
            if (loadout == null || slot == null || context.Inventory == null) return null;
            string instance = loadout.Equipment.GetEquippedInstanceId(slot.SlotId);
            return !string.IsNullOrEmpty(instance) && context.Inventory.TryGetByInstanceId(instance, out index, out InventorySlotState found) ? found : null;
        }

        private static int FirstEmptySocket(InventoryItemDefinition item, InventoryItemModifications mods)
        {
            for (int socket = 0; socket < item.SocketCount; socket++)
                if (socket >= mods.GemIds.Count || string.IsNullOrEmpty(mods.GemIds[socket])) return socket;
            return -1;
        }

        private static string Plural(InventoryItemCategory category)
        {
            switch (category)
            {
                case InventoryItemCategory.Weapon: return "Weapons";
                case InventoryItemCategory.Armour: return "Armour";
                case InventoryItemCategory.Consumable: return "Consumables";
                default: return category + " items";
            }
        }

#if UNITY_EDITOR
        public void EditorSet(Mode upgrade, InventoryEnchantmentDefinition value = null, int add = 1, int repair = 0,
            InventorySocketableDefinition socketable = null, Target choose = Target.Pick, InventoryEquipmentSlotDefinition equippedSlot = null)
        {
            mode = upgrade;
            enchantment = value;
            levels = Mathf.Max(1, add);
            repairAmount = Mathf.Max(0, repair);
            gem = socketable;
            target = choose;
            slot = equippedSlot;
        }
#endif
    }
}
