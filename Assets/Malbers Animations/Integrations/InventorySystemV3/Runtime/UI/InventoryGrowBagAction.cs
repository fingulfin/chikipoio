using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A use action that makes the player's bag bigger for good: a Traveller's Backpack gives +10 slots and +15 kg of carry
    /// limit. Saved with the bag. The capacity profile's Max Extra Slots caps it, and the backpack is refused (not used up)
    /// once the bag is as big as it gets. For a bonus that lasts only while an item is worn, use a status effect instead.
    /// </summary>
    [CreateAssetMenu(fileName = "Bigger Bag", menuName = "Malbers/Inventory V3/Actions/Bigger Bag", order = 70)]
    public sealed class InventoryGrowBagAction : InventoryItemAction
    {
        [Tooltip("Slots added to the bag.")]
        [SerializeField, Min(0)] private int extraSlots = 10;
        [Tooltip("Kilograms added to the carry limit (only when the capacity profile has a limit).")]
        [SerializeField, Min(0f)] private float extraCarryWeight;

        public int ExtraSlots => Mathf.Max(0, extraSlots);
        public float ExtraCarryWeight => Mathf.Max(0f, extraCarryWeight);

        public override string Description
        {
            get
            {
                if (ExtraSlots > 0 && ExtraCarryWeight > 0f)
                    return InventoryLocalization.Format("inventory-v3.action.bag.both", "Gives the bag +{0} slots and +{1:0.#} kg.", ExtraSlots, ExtraCarryWeight);
                if (ExtraSlots > 0) return InventoryLocalization.Format("inventory-v3.action.bag.slots", "Gives the bag +{0} slots.", ExtraSlots);
                if (ExtraCarryWeight > 0f) return InventoryLocalization.Format("inventory-v3.action.bag.weight", "Raises the carry limit by {0:0.#} kg.", ExtraCarryWeight);
                return InventoryLocalization.Get("inventory-v3.action.bag.none", "Makes the bag bigger (set slots or kilograms).");
            }
        }

        public override string SetupProblem => ExtraSlots == 0 && ExtraCarryWeight <= 0f ? "Set extra slots or kilograms." : null;

        public override bool CanExecute(in InventoryItemActionContext context, out string reason)
        {
            InventoryV3Controller inventory = context.Services.Inventory;
            if (ExtraSlots == 0 && ExtraCarryWeight <= 0f) { reason = "Set extra slots or kilograms."; return false; }
            if (inventory == null) { reason = "There's no bag to make bigger."; return false; }
            if (ExtraSlots > 0 && inventory.MaxExtraSlots > 0 && inventory.BonusSlots + ExtraSlots > inventory.MaxExtraSlots)
            {
                reason = InventoryLocalization.Format("inventory-v3.action.bag.cap", "Your bag is as big as it gets (+{0} slots)", inventory.MaxExtraSlots);
                return false;
            }
            if (ExtraSlots == 0 && !inventory.HasCarryLimit)
            {
                reason = InventoryLocalization.Get("inventory-v3.action.bag.no-limit", "There's no carry limit to raise");
                return false;
            }
            reason = string.Empty;
            return true;
        }

        public override void Execute(in InventoryItemActionContext context)
        {
            InventoryV3Controller inventory = context.Services.Inventory;
            float weight = inventory != null && inventory.HasCarryLimit ? ExtraCarryWeight : 0f;
            if (inventory == null || !inventory.GrowBag(ExtraSlots, weight)) return;
            if (ExtraSlots > 0)
                context.Outcome.AddReward(InventoryLocalization.Format("inventory-v3.action.bag.done-slots", "Bag +{0} slots · now {1}", ExtraSlots, inventory.Container.Capacity));
            if (weight > 0f)
                context.Outcome.AddReward(InventoryLocalization.Format("inventory-v3.action.bag.done-weight", "Carry limit +{0:0.#} kg · now {1:0.#} kg", weight, inventory.MaxCarryWeight));
        }

#if UNITY_EDITOR
        public void EditorSet(int slots, float kilograms)
        {
            extraSlots = Mathf.Max(0, slots);
            extraCarryWeight = Mathf.Max(0f, kilograms);
        }
#endif
    }
}
