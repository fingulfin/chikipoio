using System;
using System.Collections;
using System.Collections.Generic;
using MalbersAnimations.Items;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Malbers
{
    /// <summary>
    /// Presents Inventory V3 equipped items that map to a Super Item (through the
    /// <see cref="MalbersSuperItemCatalog"/>) by instantiating the Super Item prefab and equipping — or
    /// holstering — it on the character's <see cref="SuperItemManager"/>. It listens to the V3 loadout and
    /// keeps the character's live Super Items in sync with the bag's equipped state.
    ///
    /// Inventory V3 remains the source of truth for ownership; this bridge only builds/destroys the
    /// visual+combat instance. Items with no catalog entry are ignored here (the legacy
    /// <c>MalbersEquipmentBridge</c> handles those — give that bridge the same catalog so it skips Super
    /// Items and the two never double-present one item).
    ///
    /// Multiple equipped items:
    /// * <b>Dual wield / sword + shield.</b> Several V3 slots can hold catalogued items at once; the bridge
    ///   equips each, and <see cref="SuperItemManager"/> resolves the hand (primary/secondary equip point by
    ///   <c>WeaponSide</c>) and honours the items' own <c>CanBeEquippedWith</c>/<c>UniqueEquipment</c> rules.
    ///   The bridge does not re-implement that compatibility logic; it reflects the outcome.
    /// * <b>Two-handed.</b> A catalog entry flagged <c>twoHanded</c> is exclusive: while it is equipped the
    ///   bridge clears every other catalogued weapon slot in the V3 loadout.
    /// * <b>Reflecting Super-Item-driven removals.</b> Super Item can drop/release an item on its own (a state
    ///   change, an eviction). The bridge listens to each live item's <c>OnUnequip</c> and, when the item
    ///   leaves the character entirely (no longer equipped nor holstered), mirrors that into the V3 loadout so
    ///   the bag/hotbar never show something that is not on the character. A single <see cref="reconciling"/>
    ///   guard stops these write-backs from looping through <see cref="Synchronize"/>.
    /// </summary>
    [DefaultExecutionOrder(510), DisallowMultipleComponent]
    public sealed class MalbersSuperItemBridge : MonoBehaviour, IInventoryHandsBusy
    {
        [Tooltip("The player's Inventory V3 loadout. The bridge listens for equip/unequip changes here.")]
        [SerializeField] private InventoryLoadoutController loadout;
        [Tooltip("Equipment profile whose slots are mirrored to the character. Each occupied slot holding a catalogued item becomes a live Super Item.")]
        [SerializeField] private InventoryEquipmentProfile equipmentProfile;
        [Tooltip("Maps Inventory V3 items to Super Item prefabs and their equip footprint.")]
        [SerializeField] private MalbersSuperItemCatalog catalog;
        [Tooltip("The character's Super Item Manager. Auto-resolved from this GameObject when empty.")]
        [SerializeField] private SuperItemManager superItemManager;
        [Tooltip("Skip the draw animation and place items instantly when equipping to the hand.")]
        [SerializeField] private bool fastEquip;

        private readonly Dictionary<string, SuperItem> instanceBySlot = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> itemIdBySlot = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> instanceIdBySlot = new(StringComparer.Ordinal);

        // True while the bridge is itself writing to the V3 loadout (two-handed exclusivity, or reflecting a
        // Super-Item-driven removal). Guards Synchronize and the OnUnequip callback against re-entrant loops.
        private bool reconciling;

        public int EquippedInstanceCount => instanceBySlot.Count;

        /// <summary>The live Super Items this bridge created for the loadout, one per occupied slot.</summary>
        public IEnumerable<SuperItem> EquippedSuperItems => instanceBySlot.Values;

        /// <summary>
        /// Resolves the live Super Item for an equipped inventory item — by instance id first (exact copy), then
        /// by item id. Used by item actions that buff/debuff the equipped Super Item's stats.
        /// </summary>
        public bool TryGetSuperItem(string instanceId, string itemId, out SuperItem item)
        {
            if (!string.IsNullOrEmpty(instanceId))
                foreach (KeyValuePair<string, string> pair in instanceIdBySlot)
                    if (string.Equals(pair.Value, instanceId, StringComparison.Ordinal) &&
                        instanceBySlot.TryGetValue(pair.Key, out item) && item != null)
                        return true;
            if (!string.IsNullOrEmpty(itemId))
                foreach (KeyValuePair<string, string> pair in itemIdBySlot)
                    if (string.Equals(pair.Value, itemId, StringComparison.Ordinal) &&
                        instanceBySlot.TryGetValue(pair.Key, out item) && item != null)
                        return true;
            item = null;
            return false;
        }

        /// <summary>The inventory item and exact copy a live Super Item of this bridge presents.</summary>
        public bool TryGetInventoryItem(SuperItem item, out string itemId, out string instanceId)
        {
            itemId = instanceId = null;
            if (item == null) return false;
            foreach (KeyValuePair<string, SuperItem> pair in instanceBySlot)
            {
                if (pair.Value != item) continue;
                itemIdBySlot.TryGetValue(pair.Key, out itemId);
                instanceIdBySlot.TryGetValue(pair.Key, out instanceId);
                return itemId != null;
            }
            return false;
        }

        /// <summary>The live Super Item in the hand (not holstered) whose inventory item passes <paramref name="match"/>. No allocation.</summary>
        public bool TryGetDrawn(Func<string, bool> match, out SuperItem item, out string itemId, out string instanceId)
        {
            foreach (KeyValuePair<string, SuperItem> pair in instanceBySlot)
            {
                if (pair.Value == null || !pair.Value.IsEquipped || !itemIdBySlot.TryGetValue(pair.Key, out itemId)) continue;
                if (!match(itemId)) continue;
                instanceIdBySlot.TryGetValue(pair.Key, out instanceId);
                item = pair.Value;
                return true;
            }
            item = null;
            itemId = instanceId = null;
            return false;
        }

        /// <summary>The catalog this bridge presents items from.</summary>
        public MalbersSuperItemCatalog Catalog => catalog;

        /// <summary>The character's Super Item Manager.</summary>
        public SuperItemManager Manager => superItemManager;

        private void Awake()
        {
            if (superItemManager == null) superItemManager = GetComponent<SuperItemManager>();
        }

        private void OnEnable()
        {
            InventoryHands.Register(this);
            MalbersInventoryControlLayout.SetManagesWeapons(this, true, CatalogUsesHolsters());
            if (loadout?.Equipment == null) return;
            loadout.Equipment.Changed += Synchronize;
            Synchronize();
        }

        private void OnDisable()
        {
            InventoryHands.Unregister(this);
            MalbersInventoryControlLayout.SetManagesWeapons(this, false, false);
            if (loadout?.Equipment != null) loadout.Equipment.Changed -= Synchronize;
            CleanupAll();
        }

        private void OnDestroy() => CleanupAll();

        /// <summary>True when any catalogued item goes to a Malbers holster: the holster buttons are then how it's drawn.</summary>
        public bool UsesHolsters => CatalogUsesHolsters();

        private bool CatalogUsesHolsters()
        {
            if (catalog == null) return false;
            foreach (MalbersSuperItemCatalog.Entry entry in catalog.Entries)
                if (entry != null && (entry.equipToHolsterFirst || entry.holster != null)) return true;
            return false;
        }

        /// <summary>True while the character can't change weapons: Super Item blocks the hands, or a weapon is still drawing.</summary>
        public bool HandsBusy
        {
            get
            {
                if (superItemManager == null) return false;
                if (superItemManager.HandsBlocked) return true;
                foreach (SuperItem item in instanceBySlot.Values)
                    if (item != null && item.IsEquipping) return true;
                return false;
            }
        }

        /// <summary>Rebuilds the character's Super Items to match the loadout's equipped catalogued items.</summary>
        public void Synchronize()
        {
            if (loadout?.Equipment == null || superItemManager == null || catalog == null) return;
            if (equipmentProfile?.Slots == null) return;
            if (reconciling) return; // a write-back is in flight; the outer call will finish reconciling

            // A two-handed item occupies both hands: clear any other catalogued weapon slot in V3 first, so the
            // loadout reflects the exclusivity that Super Item enforces on its side.
            EnforceTwoHandedExclusivity();

            foreach (InventoryEquipmentSlotDefinition slot in equipmentProfile.Slots)
            {
                if (slot == null) continue;
                string slotId = slot.SlotId;
                EquippedItemReference equipped = loadout.Equipment.GetEquippedReference(slotId);
                InventoryItemDefinition item = equipped.Definition;
                string itemId = item != null ? item.ItemId : null;

                if (itemId == null || !catalog.TryGetByItemId(itemId, out MalbersSuperItemCatalog.Entry entry))
                {
                    ClearSlot(slotId);
                    continue;
                }

                if (itemIdBySlot.TryGetValue(slotId, out string current) &&
                    string.Equals(current, itemId, StringComparison.Ordinal) &&
                    instanceIdBySlot.TryGetValue(slotId, out string currentInstance) &&
                    string.Equals(currentInstance, equipped.InstanceId, StringComparison.Ordinal))
                    continue; // the correct Super Item is already equipped for this slot

                ClearSlot(slotId);
                EquipSuperItem(slot, itemId, equipped.InstanceId, entry);
            }
        }

        /// <summary>
        /// While a two-handed catalogued item is equipped, no other catalogued weapon may share the hands, so
        /// clear every other catalogued slot in the V3 loadout. Guarded by <see cref="reconciling"/> so the
        /// resulting Changed events do not re-enter <see cref="Synchronize"/> mid-pass.
        /// </summary>
        private void EnforceTwoHandedExclusivity()
        {
            string twoHandedSlot = null;
            foreach (InventoryEquipmentSlotDefinition slot in equipmentProfile.Slots)
            {
                if (slot == null) continue;
                InventoryItemDefinition item = loadout.Equipment.GetEquipped(slot.SlotId);
                if (item != null && catalog.TryGetByItemId(item.ItemId, out MalbersSuperItemCatalog.Entry e) && (e.twoHanded || item.TwoHanded))
                {
                    twoHandedSlot = slot.SlotId;
                    break;
                }
            }
            if (twoHandedSlot == null) return;

            reconciling = true;
            try
            {
                foreach (InventoryEquipmentSlotDefinition slot in equipmentProfile.Slots)
                {
                    if (slot == null || string.Equals(slot.SlotId, twoHandedSlot, StringComparison.Ordinal)) continue;
                    InventoryItemDefinition item = loadout.Equipment.GetEquipped(slot.SlotId);
                    if (item != null && catalog.Contains(item.ItemId)) loadout.Equipment.Unequip(slot.SlotId);
                }
            }
            finally { reconciling = false; }
        }

        private void EquipSuperItem(InventoryEquipmentSlotDefinition slot, string itemId, string instanceId,
            MalbersSuperItemCatalog.Entry entry)
        {
            if (entry.superItemPrefab == null) return;
            string slotId = slot.SlotId;
            // Which hand: the catalog's override first, then the weapon's own (a bow is authored for the left hand, the
            // right one draws the string), and only then the hand its V3 slot designates (main hand → right, off hand
            // → left). The off hand is always pinned, so a dual-wielded item never piles into the right hand on top of
            // a main-hand sword (Super Item's auto-resolution fills the primary point first and can't see a legacy
            // MWeaponManager weapon already there).
            EquipPointID point = ChooseEquipPoint(entry, slot, entry.superItemPrefab);

            // Spawn it at that hand, not where the prefab was saved: until the draw attaches it, a new item would
            // otherwise show on the floor (at the world origin) for a moment, for example when swapping hands.
            Transform hand = EquipPointTransform(point);
            SuperItem instance = hand != null
                ? Instantiate(entry.superItemPrefab, hand.position, hand.rotation)
                : Instantiate(entry.superItemPrefab);
            instance.name = string.IsNullOrEmpty(instanceId)
                ? entry.superItemPrefab.name + " (Equipped)"
                : $"{entry.superItemPrefab.name} (Equipped {instanceId})";
            if (point != null) instance.EquipPoint = point;
            if (entry.holster != null) instance.HolsterID = entry.holster;

            // Listen for a Super-Item-driven unequip (state change, eviction, incompatibility resolved on its
            // side). We unsubscribe before our own teardown, so this only ever fires for changes Super Item
            // initiates — never for a removal the bridge itself requested.
            instance.OnUnequip.AddListener(HandleSuperItemUnequipped);

            if (entry.equipToHolsterFirst) superItemManager.Item_Holster(instance);
            else superItemManager.Item_Equip(instance, fastEquip);

            // A draw lands the item in the hand only when its Equip animation ends. Until then the new instance is a free
            // physics object, so it would fall from the hand (for example when swapping hands). Freeze and hide it until
            // Super Item has it, as Super Item does for an item drawn from no holster.
            if (!instance.IsEquipped && !instance.IsInHolster)
            {
                instance.Physics_Disable(true);
                StartCoroutine(HideUntilHeld(instance));
            }

            instanceBySlot[slotId] = instance;
            itemIdBySlot[slotId] = itemId;
            instanceIdBySlot[slotId] = instanceId ?? string.Empty;
        }

        /// <summary>
        /// The hand a Super Item goes to: the catalog's equip point override, else the off hand's (left) point for the
        /// off-hand slot, else the weapon's own authored equip point, else the slot's hand. Null leaves it to Super Item.
        /// </summary>
        public EquipPointID ChooseEquipPoint(MalbersSuperItemCatalog.Entry entry, InventoryEquipmentSlotDefinition slot, SuperItem item)
        {
            if (entry != null && entry.equipPoint != null) return entry.equipPoint;
            bool offHand = slot != null && slot.LegacySlot == InventoryEquipmentSlot.OffHand;
            if (offHand) return ResolveEquipPointForSlot(slot);
            if (item != null && item.EquipPoint != null) return item.EquipPoint;
            return ResolveEquipPointForSlot(slot);
        }

        /// <summary>
        /// The Super Item equip point that a V3 equipment slot maps to: the main hand → the Right-side point,
        /// the off hand → the Left-side point. Resolved from the character's own equip points by their side,
        /// so it follows whatever the Super Item Manager is configured with. Non-hand slots return null.
        /// </summary>
        private EquipPointID ResolveEquipPointForSlot(InventoryEquipmentSlotDefinition slot)
        {
            if (slot == null || superItemManager == null) return null;
            WeaponSide side = slot.LegacySlot == InventoryEquipmentSlot.OffHand ? WeaponSide.Left
                : slot.LegacySlot == InventoryEquipmentSlot.MainHand ? WeaponSide.Right
                : WeaponSide.None;
            if (side == WeaponSide.None) return null;
            foreach (SEquipPoint equipPoint in superItemManager.EquipPoints)
                if (equipPoint != null && equipPoint.ID != null && equipPoint.Side == side) return equipPoint.ID;
            return null;
        }

        /// <summary>The hand bone (or other transform) an equip point holds items at, or null.</summary>
        private Transform EquipPointTransform(EquipPointID point)
        {
            if (point == null || superItemManager == null) return null;
            foreach (SEquipPoint equipPoint in superItemManager.EquipPoints)
                if (equipPoint != null && equipPoint.ID == point && equipPoint.Point != null) return equipPoint.Point.Value;
            return null;
        }

        private static IEnumerator HideUntilHeld(SuperItem instance)
        {
            var hidden = new List<Renderer>();
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>(true))
                if (renderer.enabled) { renderer.enabled = false; hidden.Add(renderer); }

            while (instance != null && !instance.IsEquipped && !instance.IsInHolster) yield return null;
            if (instance == null) yield break;

            foreach (Renderer renderer in hidden)
                if (renderer != null) renderer.enabled = true;
        }

        private void ClearSlot(string slotId)
        {
            if (instanceBySlot.TryGetValue(slotId, out SuperItem instance) && instance != null)
                RemoveSuperItem(instance);
            instanceBySlot.Remove(slotId);
            itemIdBySlot.Remove(slotId);
            instanceIdBySlot.Remove(slotId);
        }

        /// <summary>
        /// Removes a live Super Item from every manager collection before destroying the bridge-owned instance.
        /// Item_Release uses the manager's synchronous fast-unequip/unholster path, avoiding delayed callbacks
        /// that could otherwise retain or touch a destroyed object.
        /// </summary>
        private void RemoveSuperItem(SuperItem instance)
        {
            // Stop reflecting: the removal below is bridge-initiated, not Super-Item-initiated.
            instance.OnUnequip.RemoveListener(HandleSuperItemUnequipped);

            if (superItemManager != null && superItemManager.Active && instance.IsInManager)
            {
                superItemManager.Item_Release(instance);
            }

            // A manager being disabled makes its public removal methods intentionally inert. Clear its public
            // equip/holster records directly as a teardown fallback so re-enabling it cannot expose stale refs.
            if (instance != null && instance.IsInManager && superItemManager != null)
            {
                if (instance.CurrentEquipPoint != null && instance.CurrentEquipPoint.Item == instance)
                    instance.CurrentEquipPoint.Item = null;
                instance.IsEquipped = false;
                instance.CurrentEquipPoint = null;
                if (superItemManager.D_Holsters != null)
                    foreach (SItemHolster holster in superItemManager.D_Holsters.Values)
                        if (holster != null && holster.Contains(instance)) holster.Clear(instance);
            }

            // Item_Release is Super Item's drop: it puts the item on the drop point at the character's feet. The bridge only
            // wants it gone, so hide it at once rather than leave it on the floor until the end-of-frame destroy.
            if (instance != null)
            {
                instance.gameObject.SetActive(false);
                instance.transform.SetParent(null);
            }
            DestroyInstance(instance);
        }

        /// <summary>
        /// A live item was unequipped by Super Item itself. Holstering also raises this, so we settle a frame
        /// and act only when the item has left the character entirely (neither equipped nor holstered). In
        /// that case the V3 slot no longer reflects reality, so unequip it in the loadout and drop the now-free
        /// instance the bridge created.
        /// </summary>
        private void HandleSuperItemUnequipped(GameObject itemObject)
        {
            if (reconciling || itemObject == null || !isActiveAndEnabled) return;
            StartCoroutine(ReflectSuperItemRemoval(itemObject));
        }

        private IEnumerator ReflectSuperItemRemoval(GameObject itemObject)
        {
            yield return null;
            if (itemObject == null) yield break;

            SuperItem instance = itemObject.GetComponent<SuperItem>();
            if (instance == null || instance.IsInManager) yield break; // still equipped or holstered → slot is valid

            string slotId = null;
            foreach (KeyValuePair<string, SuperItem> pair in instanceBySlot)
                if (pair.Value == instance) { slotId = pair.Key; break; }
            if (slotId == null) yield break; // not one of ours (or already reconciled)

            instanceBySlot.Remove(slotId);
            itemIdBySlot.Remove(slotId);
            instanceIdBySlot.Remove(slotId);
            instance.OnUnequip.RemoveListener(HandleSuperItemUnequipped);

            reconciling = true;
            try { loadout.Equipment.Unequip(slotId); } // item stays owned in the bag; only the equipped state clears
            finally { reconciling = false; }

            DestroyInstance(instance); // the redundant free instance; V3 still owns the item in the bag
        }

        private void CleanupAll()
        {
            foreach (KeyValuePair<string, SuperItem> pair in instanceBySlot)
            {
                if (pair.Value == null) continue;
                RemoveSuperItem(pair.Value);
            }
            instanceBySlot.Clear();
            itemIdBySlot.Clear();
            instanceIdBySlot.Clear();
        }

        private static void DestroyInstance(SuperItem instance)
        {
            if (instance == null) return;
            if (Application.isPlaying) Destroy(instance.gameObject);
            else DestroyImmediate(instance.gameObject);
        }

#if UNITY_EDITOR
        public void EditorConfigure(InventoryLoadoutController inventoryLoadout, InventoryEquipmentProfile profile,
            MalbersSuperItemCatalog itemCatalog, SuperItemManager manager, bool instantEquip = false)
        {
            loadout = inventoryLoadout;
            equipmentProfile = profile;
            catalog = itemCatalog;
            superItemManager = manager;
            fastEquip = instantEquip;
        }
#endif
    }
}
