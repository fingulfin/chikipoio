using System;
using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryItemCategory
    {
        General,
        Consumable,
        Weapon,
        Armour,
        Resource,
        KeyItem,
        Recipe,
        // Appended: never reorder, values are saved in item assets.
        /// <summary>Arrows, bolts and bullets. Shown in the Weapons tab, next to what fires them.</summary>
        Ammo
    }

    public enum InventoryItemRarity
    {
        Common,
        Uncommon,
        Rare,
        Epic,
        Legendary
    }

    [CreateAssetMenu(fileName = "Inventory Item", menuName = "Malbers/Inventory V3/Item Definition")]
    public sealed class InventoryItemDefinition : ScriptableObject
    {
        [SerializeField, Tooltip("Immutable persistence and integration identifier. Never recycle an ID.")]
        private string itemId;

        [SerializeField] private string displayName = "New Item";
        [SerializeField] private string subtitle;
        [SerializeField, TextArea(2, 6)] private string description;
        [Tooltip("Optional extra line at the bottom of its tooltip (mouse and keyboard), for example \"Quest item: keep this for the Smith\".")]
        [SerializeField, TextArea(1, 3)] private string tooltipNote;
        [SerializeField] private Sprite icon;
        [SerializeField] private InventoryItemCategory category;
        [SerializeField] private InventoryItemRarity rarity;
        [SerializeField] private bool stackable = true;
        [InventoryShowIf(nameof(stackable))]
        [SerializeField, Min(1)] private int stackLimit = 20;
        [SerializeField, Min(0f)] private float weight;
        [SerializeField] private bool usable;
        [InventoryShowIf(nameof(usable))]
        [SerializeField] private bool consumeOnUse = true;
        [SerializeField] private bool canUseOnHotbar = true;
        [SerializeField] private bool droppable = true;
        [SerializeField] private bool discardable = true;
        [SerializeField] private bool sellable = true;
        [Tooltip("Worthless loot the player will want to sell in one go. The vendor Sell screen's Select junk picks every junk item (never equipped, hotbar, key, or unsellable items).")]
        [InventoryShowIf(nameof(sellable))]
        [SerializeField] private bool junk;
        [SerializeField, Min(0)] private int buyPriceGold;
        [InventoryShowIf(nameof(sellable))]
        [SerializeField, Min(0)] private int sellPriceGold;
        [InventoryShowIf(nameof(sellable))]
        [SerializeField] private InventoryCurrencyDefinition sellCurrency;
        [SerializeField, Min(0)] private int maxDurability;
        [InventoryShowIf(nameof(equipmentSlotDefinition), InventoryShowWhen.NotSet)]
        [SerializeField] private InventoryEquipmentSlot equipmentSlot;
        [SerializeField] private InventoryEquipmentSlotDefinition equipmentSlotDefinition;
        [Tooltip("Held in both hands: equipping it puts away whatever is in the other hand, and it can't go in the off hand.")]
        [SerializeField] private bool twoHanded;
        [Tooltip("More armour slots this one item also covers: Right Foot for a pair of boots, Right Hand for a pair of gloves. " +
                 "It is still one item: one bag slot, one durability, and its stats count once.")]
        [SerializeField] private List<InventoryEquipmentSlotDefinition> alsoCovers = new List<InventoryEquipmentSlotDefinition>();
        [Tooltip("Optional: a separate mesh for each side of a pair. Empty uses the one Equipment Prefab for the whole pair.")]
        [SerializeField] private List<InventoryEquipmentSideVisual> sideVisuals = new List<InventoryEquipmentSideVisual>();
        [InventoryShowIf(nameof(usable))]
        [SerializeField, TextArea(1, 3)] private string useDescription;
        [SerializeField] private GameObject worldPrefab;
        [SerializeField] private GameObject equipmentPrefab;
        [SerializeField] private InventoryRecipeDefinition recipeToLearn;
        [SerializeField] private List<InventoryItemAction> useActions = new List<InventoryItemAction>();
        [SerializeField] private List<InventoryItemAction> equipActions = new List<InventoryItemAction>();
        [SerializeField] private List<InventoryItemAction> unequipActions = new List<InventoryItemAction>();
        [SerializeField] private List<InventoryItemAction> dropActions = new List<InventoryItemAction>();
        [SerializeField] private List<InventoryItemAction> removeActions = new List<InventoryItemAction>();
        [Tooltip("Run when the item comes into the bag: picked up, looted, bought, crafted, rewarded or taken from a chest.")]
        [SerializeField] private List<InventoryItemAction> acquireActions = new List<InventoryItemAction>();
        [SerializeField] private List<InventoryItemAction> sellActions = new List<InventoryItemAction>();
        [SerializeField] private List<InventoryItemAction> buyActions = new List<InventoryItemAction>();
        [SerializeField] private List<InventoryItemAction> craftActions = new List<InventoryItemAction>();
        [Tooltip("Run when its durability runs out, before its Remove actions.")]
        [SerializeField] private List<InventoryItemAction> breakActions = new List<InventoryItemAction>();

        [Header("Workbench")]
        [Tooltip("Gem sockets on each instance. Non-stackable items only.")]
        [InventoryShowIf(nameof(stackable), InventoryShowWhen.NotSet)]
        [SerializeField, Range(0, 3)] private int socketCount;
        [Tooltip("Rune slots on each instance. Non-stackable items only.")]
        [InventoryShowIf(nameof(stackable), InventoryShowWhen.NotSet)]
        [SerializeField, Range(0, 6)] private int runeSlotCount;
        [InventoryShowIf(nameof(stackable), InventoryShowWhen.NotSet)]
        [SerializeField] private bool canEnhance;
        [InventoryShowIf(nameof(stackable), InventoryShowWhen.NotSet)]
        [InventoryShowIf(nameof(canEnhance))]
        [SerializeField, Min(0)] private int maxEnhancementLevel = 10;
        [InventoryShowIf(nameof(stackable), InventoryShowWhen.NotSet)]
        [SerializeField] private bool canEnchant;
        [Tooltip("Every new copy of this item comes with this enchantment, for example a Lightning Sword. Empty: none. " +
                 "Can Enchant only decides whether a station can change it later.")]
        [InventoryShowIf(nameof(stackable), InventoryShowWhen.NotSet)]
        [SerializeField] private InventoryEnchantmentDefinition startingEnchantment;
        [Tooltip("Can be broken down at a salvage station.")]
        [SerializeField] private bool salvageable = true;
        [Tooltip("What this item gives when salvaged. Empty uses the salvage profile's yields for its rarity.")]
        [InventoryShowIf(nameof(salvageable))]
        [SerializeField] private List<InventorySalvageYield> salvageYields = new List<InventorySalvageYield>();
        [Tooltip("Bonuses this item gives while equipped, scaled by its enhancement level. Separate from equip actions.")]
        [SerializeField] private InventoryStatBlock baseStats = new InventoryStatBlock();

        [Header("Status effects")]
        [Tooltip("Effects this weapon applies to what it hits (for example Burning).")]
        [SerializeField] private List<InventoryStatusEffectApplication> onHitEffects = new List<InventoryStatusEffectApplication>();
        [Tooltip("Effects the wearer has while this is equipped (for example Haste from boots). They last until it is removed.")]
        [SerializeField] private List<InventoryStatusEffectApplication> grantsWhileEquipped = new List<InventoryStatusEffectApplication>();
        [Tooltip("Effects the wearer resists while this is equipped (for example Chilled 50%).")]
        [SerializeField] private List<InventoryStatusResistance> statusResistances = new List<InventoryStatusResistance>();
        [Tooltip("When something happens while this is equipped (you hit, you are struck, you kill, your health is low, a hit would kill you), apply effects.")]
        [SerializeField] private List<InventoryStatusTrigger> triggers = new List<InventoryStatusTrigger>();
        [Tooltip("Extra damage this weapon deals against some targets (for example under 25% health, or Burning).")]
        [SerializeField] private List<InventoryBonusDamage> bonusDamage = new List<InventoryBonusDamage>();
        [Tooltip("The on-hit effects also jump to up to this many other targets near the one hit. 0 never chains.")]
        [SerializeField, Min(0)] private int chainTargets;
        [InventoryShowIf(nameof(chainTargets))]
        [SerializeField, Min(0.5f)] private float chainRadius = 5f;

        [Header("Ammo")]
        [Tooltip("Ammo items: what kind of ammo this is (Arrow, Bolt). Weapons that fire this kind can fire it.")]
        [SerializeField] private InventoryAmmoType ammoType;
        [Tooltip("Ammo items: the chance a fired one can be picked up again (0 to 1).")]
        [InventoryShowIf(nameof(ammoType))]
        [SerializeField, Range(0f, 1f)] private float recoverChance = 0.5f;
        [Tooltip("Ammo items: what a fired one that breaks becomes when it's picked up (for example Broken Arrows). Empty: nothing.")]
        [InventoryShowIf(nameof(ammoType))]
        [SerializeField] private InventoryItemDefinition brokenResult;
        [Tooltip("Ranged weapons: the kind of ammo this weapon fires. Empty for weapons that don't fire ammo.")]
        [SerializeField] private InventoryAmmoType firesAmmo;
        [Tooltip("Ranged weapons: durability lost with every shot, on top of the usual wear. 0: none.")]
        [InventoryShowIf(nameof(firesAmmo))]
        [SerializeField, Min(0)] private int durabilityPerShot;

        public string ItemId => itemId;
        public string DisplayName => displayName;
        public string Subtitle => subtitle;
        public string Description => description;
        /// <summary>The designer's extra tooltip line, or empty.</summary>
        public string TooltipNote => tooltipNote ?? string.Empty;
        /// <summary>Sets the tooltip note (editor tools and tests).</summary>
        public void SetTooltipNote(string value) => tooltipNote = value;
        public Sprite Icon => icon;
        public InventoryItemCategory Category => category;
        public InventoryItemRarity Rarity => rarity;
        public bool Stackable => stackable;
        public int StackLimit => stackable ? Mathf.Max(1, stackLimit) : 1;
        public float Weight => Mathf.Max(0f, weight);
        public bool Usable => usable;
        public bool ConsumeOnUse => consumeOnUse;
        public bool CanUseOnHotbar => canUseOnHotbar;
        public bool Droppable => droppable;
        public bool Discardable => discardable;
        public bool Sellable => sellable;
        /// <summary>Marked as junk: Select junk on the Sell screen picks it.</summary>
        public bool Junk => junk;
        public int BuyPriceGold => Mathf.Max(0, buyPriceGold);
        public int SellPriceGold => Mathf.Max(0, sellPriceGold);
        public InventoryCurrencyDefinition SellCurrency => sellCurrency;
        public int MaxDurability => Mathf.Max(0, maxDurability);
        public bool UsesDurability => MaxDurability > 0;
        public InventoryEquipmentSlot EquipmentSlot => equipmentSlot;
        public InventoryEquipmentSlotDefinition EquipmentSlotDefinition => equipmentSlotDefinition;
        public string EquipmentSlotId => equipmentSlotDefinition != null
            ? equipmentSlotDefinition.SlotId
            : InventoryEquipmentSlotIds.FromLegacy(equipmentSlot);
        public bool IsEquippable => !string.IsNullOrWhiteSpace(EquipmentSlotId);
        /// <summary>The extra slots this item covers besides its own (a pair of boots: Right Foot). Usually empty.</summary>
        public IReadOnlyList<InventoryEquipmentSlotDefinition> AlsoCovers => alsoCovers ?? (alsoCovers = new List<InventoryEquipmentSlotDefinition>());
        /// <summary>Optional per-side meshes for a pair. Empty uses <see cref="EquipmentPrefab"/> once for the whole item.</summary>
        public IReadOnlyList<InventoryEquipmentSideVisual> SideVisuals => sideVisuals ?? (sideVisuals = new List<InventoryEquipmentSideVisual>());

        /// <summary>
        /// Every slot this item takes when worn in its own slot: its slot first, then each covered slot, without
        /// blanks or duplicates. One entry for an ordinary item; two for a pair of boots.
        /// </summary>
        public IReadOnlyList<string> CoveredSlotIds
        {
            get
            {
                var result = new List<string>(2);
                string own = EquipmentSlotId;
                if (string.IsNullOrWhiteSpace(own)) return result;
                result.Add(own);
                foreach (InventoryEquipmentSlotDefinition slot in AlsoCovers)
                {
                    string id = slot != null ? slot.SlotId : null;
                    if (!string.IsNullOrWhiteSpace(id) && !result.Contains(id)) result.Add(id);
                }
                return result;
            }
        }

        /// <summary>True for an item that covers more than one slot, such as a pair of boots or gloves.</summary>
        public bool IsMultiSlot
        {
            get
            {
                string own = EquipmentSlotId;
                if (string.IsNullOrWhiteSpace(own)) return false;
                foreach (InventoryEquipmentSlotDefinition slot in AlsoCovers)
                    if (slot != null && !string.IsNullOrWhiteSpace(slot.SlotId) && slot.SlotId != own) return true;
                return false;
            }
        }

        /// <summary>True when worn, this item also covers the slot (not counting its own slot).</summary>
        public bool AlsoCoversSlot(string slotId)
        {
            if (string.IsNullOrWhiteSpace(slotId) || slotId == EquipmentSlotId) return false;
            foreach (InventoryEquipmentSlotDefinition slot in AlsoCovers)
                if (slot != null && slot.SlotId == slotId) return true;
            return false;
        }

        /// <summary>True when the item can be worn in, or covers, the slot.</summary>
        public bool TakesSlot(string slotId) =>
            !string.IsNullOrWhiteSpace(slotId) && (slotId == EquipmentSlotId || AlsoCoversSlot(slotId));

        /// <summary>The mesh set for this side of a pair, or null when the item uses one mesh for every side.</summary>
        public GameObject GetSideVisual(string slotId)
        {
            foreach (InventoryEquipmentSideVisual side in SideVisuals)
                if (side != null && side.Slot != null && side.Slot.SlotId == slotId) return side.Prefab;
            return null;
        }

        /// <summary>True when at least one side of a pair has its own mesh.</summary>
        public bool HasSideVisuals
        {
            get
            {
                foreach (InventoryEquipmentSideVisual side in SideVisuals)
                    if (side != null && side.Slot != null && side.Prefab != null) return true;
                return false;
            }
        }
        /// <summary>Held in both hands. The Malbers Super Item catalog can also mark an item two-handed.</summary>
        public bool TwoHanded => twoHanded;
        public string UseDescription => useDescription;
        public GameObject WorldPrefab => worldPrefab;
        public GameObject EquipmentPrefab => equipmentPrefab;
        public InventoryRecipeDefinition RecipeToLearn => recipeToLearn;
        // Modifications need a physical instance, so stackable items never have sockets, runes, enhancement, or enchantment.
        public int SocketCount => stackable ? 0 : Mathf.Clamp(socketCount, 0, 3);
        public int RuneSlotCount => stackable ? 0 : Mathf.Clamp(runeSlotCount, 0, 6);
        public bool CanEnhance => !stackable && canEnhance;
        public int MaxEnhancementLevel => CanEnhance ? Mathf.Max(0, maxEnhancementLevel) : 0;
        public bool CanEnchant => !stackable && canEnchant;
        /// <summary>The enchantment every new copy comes with, or null. Stackable items never have one.</summary>
        public InventoryEnchantmentDefinition StartingEnchantment => stackable ? null : startingEnchantment;
        /// <summary>What a brand-new copy of this item starts with: its starting enchantment at full uses, or none.</summary>
        public InventoryItemModifications StartingModifications
        {
            get
            {
                InventoryEnchantmentDefinition enchantment = StartingEnchantment;
                return enchantment == null || string.IsNullOrEmpty(enchantment.EnchantmentId)
                    ? InventoryItemModifications.None
                    : InventoryItemModifications.None.WithEnchantment(enchantment.EnchantmentId, enchantment.MaxUses);
            }
        }
        public bool Salvageable => salvageable;
        public IReadOnlyList<InventorySalvageYield> SalvageYields => salvageYields ?? (salvageYields = new List<InventorySalvageYield>());
        public InventoryStatBlock BaseStats => baseStats ?? (baseStats = new InventoryStatBlock());
        public IReadOnlyList<InventoryStatusEffectApplication> OnHitEffects => onHitEffects ?? (onHitEffects = new List<InventoryStatusEffectApplication>());
        public IReadOnlyList<InventoryStatusEffectApplication> GrantsWhileEquipped => grantsWhileEquipped ?? (grantsWhileEquipped = new List<InventoryStatusEffectApplication>());
        public IReadOnlyList<InventoryStatusResistance> StatusResistances => statusResistances ?? (statusResistances = new List<InventoryStatusResistance>());
        public IReadOnlyList<InventoryStatusTrigger> Triggers => triggers ?? (triggers = new List<InventoryStatusTrigger>());
        public IReadOnlyList<InventoryBonusDamage> BonusDamage => bonusDamage ?? (bonusDamage = new List<InventoryBonusDamage>());
        public int ChainTargets => Mathf.Max(0, chainTargets);
        public float ChainRadius => Mathf.Max(0.5f, chainRadius);

        /// <summary>Sets the triggers, bonus damage rules, and chain. Used by the editor, demo tools, and tests.</summary>
        public void SetTriggers(IEnumerable<InventoryStatusTrigger> values, IEnumerable<InventoryBonusDamage> bonus = null, int chain = 0, float radius = 5f)
        {
            triggers = new List<InventoryStatusTrigger>(values ?? System.Array.Empty<InventoryStatusTrigger>());
            bonusDamage = new List<InventoryBonusDamage>(bonus ?? System.Array.Empty<InventoryBonusDamage>());
            chainTargets = Mathf.Max(0, chain);
            chainRadius = Mathf.Max(0.5f, radius);
        }

        /// <summary>The kind of ammo this item is, or null when it isn't ammo.</summary>
        public InventoryAmmoType AmmoType => ammoType;
        /// <summary>True for ammo: it has an ammo type.</summary>
        public bool IsAmmo => ammoType != null;
        /// <summary>The chance (0 to 1) that a fired one can be picked up again.</summary>
        public float RecoverChance => Mathf.Clamp01(recoverChance);
        /// <summary>What a fired one that breaks becomes, or null.</summary>
        public InventoryItemDefinition BrokenResult => brokenResult;
        /// <summary>The kind of ammo this weapon fires, or null.</summary>
        public InventoryAmmoType FiresAmmo => firesAmmo;
        /// <summary>True for a weapon that fires ammo (a bow, a crossbow, a gun).</summary>
        public bool IsRangedWeapon => firesAmmo != null;
        /// <summary>Durability a ranged weapon loses with every shot.</summary>
        public int DurabilityPerShot => Mathf.Max(0, durabilityPerShot);

        /// <summary>Sets the ammo fields. Used by the editor, demo tools, and tests.</summary>
        public void SetAmmo(InventoryAmmoType isAmmo, InventoryAmmoType fires, float recover = 0.5f,
            InventoryItemDefinition broken = null, int wearPerShot = 0)
        {
            ammoType = isAmmo;
            firesAmmo = fires;
            recoverChance = Mathf.Clamp01(recover);
            brokenResult = broken;
            durabilityPerShot = Mathf.Max(0, wearPerShot);
        }

        /// <summary>Its status effects in words: what hits apply, what it grants, and what it resists.</summary>
        public IEnumerable<string> StatusEffectLines
        {
            get
            {
                string hit = InventoryStatusEffectApplication.DescribeOnHit(OnHitEffects);
                if (!string.IsNullOrEmpty(hit)) yield return hit;
                string grants = InventoryStatusEffectApplication.DescribeGrants(GrantsWhileEquipped);
                if (!string.IsNullOrEmpty(grants)) yield return grants;
                foreach (InventoryStatusResistance resistance in StatusResistances)
                    if (resistance != null && (resistance.effect != null || !string.IsNullOrWhiteSpace(resistance.tag))) yield return resistance.Label;
                foreach (InventoryItemAction action in GetActions(InventoryItemActionPhase.Use))
                {
                    if (action is InventoryApplyStatusEffectAction apply && !string.IsNullOrEmpty(apply.Description)) yield return apply.Description;
                    else if (action is InventoryRemoveStatusEffectAction remove && !string.IsNullOrEmpty(remove.Description)) yield return remove.Description;
                }
            }
        }

        /// <summary>Sets the item's status effects. Used by the editor, demo tools, and tests.</summary>
        public void SetStatusEffects(IEnumerable<InventoryStatusEffectApplication> onHit, IEnumerable<InventoryStatusEffectApplication> grants = null,
            IEnumerable<InventoryStatusResistance> resistances = null)
        {
            onHitEffects = new List<InventoryStatusEffectApplication>(onHit ?? System.Array.Empty<InventoryStatusEffectApplication>());
            grantsWhileEquipped = new List<InventoryStatusEffectApplication>(grants ?? System.Array.Empty<InventoryStatusEffectApplication>());
            statusResistances = new List<InventoryStatusResistance>(resistances ?? System.Array.Empty<InventoryStatusResistance>());
        }

        public IReadOnlyList<InventoryItemAction> GetActions(InventoryItemActionPhase phase)
        {
            switch (phase)
            {
                case InventoryItemActionPhase.Equip: return equipActions;
                case InventoryItemActionPhase.Unequip: return unequipActions;
                case InventoryItemActionPhase.Drop: return dropActions;
                case InventoryItemActionPhase.Remove: return removeActions;
                case InventoryItemActionPhase.Acquire: return acquireActions;
                case InventoryItemActionPhase.Sell: return sellActions;
                case InventoryItemActionPhase.Buy: return buyActions;
                case InventoryItemActionPhase.Craft: return craftActions;
                case InventoryItemActionPhase.Break: return breakActions;
                default: return useActions;
            }
        }

        /// <summary>The serialized field holding a phase's actions (for editor tools).</summary>
        public static string ActionFieldName(InventoryItemActionPhase phase) => phase.ToString().Substring(0, 1).ToLowerInvariant() + phase.ToString().Substring(1) + "Actions";

        public string GetActionDescription(InventoryItemActionPhase phase)
        {
            if (phase == InventoryItemActionPhase.Use && !string.IsNullOrWhiteSpace(useDescription)) return useDescription;
            IReadOnlyList<InventoryItemAction> actions = GetActions(phase);
            var descriptions = new List<string>();
            for (int i = 0; i < actions.Count; i++)
                if (actions[i] != null && !string.IsNullOrWhiteSpace(actions[i].Description)) descriptions.Add(actions[i].Description);
            return string.Join("; ", descriptions);
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(itemId))
            {
                itemId = Guid.NewGuid().ToString("N");
            }

            stackLimit = stackable ? Mathf.Max(1, stackLimit) : 1;
            weight = Mathf.Max(0f, weight);
            buyPriceGold = Mathf.Max(0, buyPriceGold);
            sellPriceGold = Mathf.Max(0, sellPriceGold);
            maxDurability = Mathf.Max(0, maxDurability);
            // Equippable and durable items are physical, per-instance objects: they must be non-stackable so each
            // copy can carry its own stable InstanceId, durability and future per-instance state.
            if (maxDurability > 0 || IsEquippable)
            {
                stackable = false;
                stackLimit = 1;
            }
        }

#if UNITY_EDITOR
        public void EditorSetData(
            string stableId,
            string itemDisplayName,
            string itemDescription,
            Sprite itemIcon,
            InventoryItemCategory itemCategory,
            InventoryItemRarity itemRarity,
            bool isStackable,
            int maximumStack,
            float itemWeight,
            bool canUse,
            bool canDrop,
            string useText,
            InventoryEquipmentSlot itemEquipmentSlot = InventoryEquipmentSlot.None,
            bool canDiscard = true,
            bool canSell = true,
            int itemBuyPriceGold = 0,
            int itemSellPriceGold = 0,
            int itemMaxDurability = 0,
            bool canAssignToHotbar = true,
            GameObject itemWorldPrefab = null,
            GameObject itemEquipmentPrefab = null,
            InventoryRecipeDefinition taughtRecipe = null,
            InventoryEquipmentSlotDefinition slotDefinition = null,
            InventoryCurrencyDefinition itemSellCurrency = null,
            string itemSubtitle = null)
        {
            itemId = stableId;
            displayName = itemDisplayName;
            subtitle = itemSubtitle ?? string.Empty;
            description = itemDescription;
            icon = itemIcon;
            category = itemCategory;
            rarity = itemRarity;
            bool willBeEquippable = slotDefinition != null || itemEquipmentSlot != InventoryEquipmentSlot.None;
            stackable = isStackable && itemMaxDurability <= 0 && !willBeEquippable;
            stackLimit = stackable ? Mathf.Max(1, maximumStack) : 1;
            weight = Mathf.Max(0f, itemWeight);
            usable = canUse;
            droppable = canDrop;
            discardable = canDiscard;
            sellable = canSell;
            buyPriceGold = Mathf.Max(0, itemBuyPriceGold);
            sellPriceGold = Mathf.Max(0, itemSellPriceGold);
            maxDurability = Mathf.Max(0, itemMaxDurability);
            equipmentSlot = itemEquipmentSlot;
            equipmentSlotDefinition = slotDefinition;
            useDescription = useText;
            canUseOnHotbar = canAssignToHotbar;
            worldPrefab = itemWorldPrefab;
            equipmentPrefab = itemEquipmentPrefab;
            recipeToLearn = taughtRecipe;
            sellCurrency = itemSellCurrency;
        }

        public void EditorSetWorkbenchRules(int sockets = 0, int runeSlots = 0, bool enhance = false, int maxLevel = 10,
            bool enchant = false, bool canSalvage = true, InventoryStatBlock stats = null)
        {
            socketCount = Mathf.Clamp(sockets, 0, 3);
            runeSlotCount = Mathf.Clamp(runeSlots, 0, 6);
            canEnhance = enhance;
            maxEnhancementLevel = Mathf.Max(0, maxLevel);
            canEnchant = enchant;
            salvageable = canSalvage;
            baseStats = stats ?? new InventoryStatBlock();
        }

        public void EditorSetStartingEnchantment(InventoryEnchantmentDefinition enchantment) => startingEnchantment = enchantment;

        public void EditorSetJunk(bool value) => junk = value;

        public void EditorSetSalvageYields(IEnumerable<InventorySalvageYield> yields) =>
            salvageYields = new List<InventorySalvageYield>(yields ?? Array.Empty<InventorySalvageYield>());

        public void EditorSetRecipeToLearn(InventoryRecipeDefinition recipe)
        {
            recipeToLearn = recipe;
            usable = recipe != null;
            consumeOnUse = recipe != null;
        }

        public void EditorSetActions(
            IEnumerable<InventoryItemAction> use,
            IEnumerable<InventoryItemAction> equip,
            IEnumerable<InventoryItemAction> unequip,
            IEnumerable<InventoryItemAction> drop,
            IEnumerable<InventoryItemAction> remove)
        {
            useActions = new List<InventoryItemAction>(use ?? Array.Empty<InventoryItemAction>());
            equipActions = new List<InventoryItemAction>(equip ?? Array.Empty<InventoryItemAction>());
            unequipActions = new List<InventoryItemAction>(unequip ?? Array.Empty<InventoryItemAction>());
            dropActions = new List<InventoryItemAction>(drop ?? Array.Empty<InventoryItemAction>());
            removeActions = new List<InventoryItemAction>(remove ?? Array.Empty<InventoryItemAction>());
        }

        public void EditorSetTwoHanded(bool value) => twoHanded = value;

        /// <summary>Sets the extra slots this item covers (a pair). Used by the editor, demo tools, and tests.</summary>
        public void EditorSetAlsoCovers(IEnumerable<InventoryEquipmentSlotDefinition> slots) =>
            alsoCovers = new List<InventoryEquipmentSlotDefinition>(slots ?? Array.Empty<InventoryEquipmentSlotDefinition>());

        /// <summary>Sets the per-side meshes of a pair. Used by the editor, demo tools, and tests.</summary>
        public void EditorSetSideVisuals(IEnumerable<InventoryEquipmentSideVisual> sides) =>
            sideVisuals = new List<InventoryEquipmentSideVisual>(sides ?? Array.Empty<InventoryEquipmentSideVisual>());

        public void EditorSetActions(InventoryItemActionPhase phase, IEnumerable<InventoryItemAction> actions)
        {
            var list = new List<InventoryItemAction>(actions ?? Array.Empty<InventoryItemAction>());
            switch (phase)
            {
                case InventoryItemActionPhase.Equip: equipActions = list; break;
                case InventoryItemActionPhase.Unequip: unequipActions = list; break;
                case InventoryItemActionPhase.Drop: dropActions = list; break;
                case InventoryItemActionPhase.Remove: removeActions = list; break;
                case InventoryItemActionPhase.Acquire: acquireActions = list; break;
                case InventoryItemActionPhase.Sell: sellActions = list; break;
                case InventoryItemActionPhase.Buy: buyActions = list; break;
                case InventoryItemActionPhase.Craft: craftActions = list; break;
                case InventoryItemActionPhase.Break: breakActions = list; break;
                default: useActions = list; break;
            }
        }
#endif
    }
}
