using System.Collections.Generic;
using MalbersAnimations;
using MalbersAnimations.Items;
using MalbersAnimations.Weapons;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Malbers
{
    /// <summary>
    /// Identity bridge between Inventory V3 and the Malbers Super Item system. Each entry maps an
    /// Inventory V3 stable string item ID to the Super Item prefab that represents it, plus its equip
    /// footprint (holster-first vs straight-to-hand, two-handed, optional equip point / holster).
    ///
    /// The authoritative identity is the <b>Inventory V3 item ID</b> (forward lookup: item → Super Item
    /// prefab). A Super Item's own <c>ItemType</c> (<see cref="SuperItemID"/>) is a weapon <b>category</b>
    /// (e.g. Melee, Bow, Shield) shared by many weapons — it is NOT a unique item identity, so it is kept
    /// only as optional metadata and never used as a lookup key. Reverse resolution (e.g. editor tooling
    /// that asks "which inventory item is this Super Item prefab?") keys on the specific prefab. The
    /// world-pickup path resolves to an inventory item via an authored item ID on the pickup, not via the
    /// category (see SUPER_ITEM_INTEGRATION_DESIGN.md §6/§7.1).
    ///
    /// This asset lives in the Malbers integration assembly so Inventory V3 core keeps no Super Item
    /// dependency.
    /// </summary>
    [CreateAssetMenu(
        menuName = "Malbers Animations/Inventory V3/Super Item Catalog",
        fileName = "InventoryV3SuperItemCatalog", order = 1200)]
    public sealed class MalbersSuperItemCatalog : ScriptableObject
    {
        [System.Serializable]
        public sealed class Entry
        {
            [Tooltip("Inventory V3 stable item ID this Super Item represents. The authoritative identity.")]
            public string inventoryItemId;

            [Tooltip("Super Item prefab instantiated when this item is equipped.")]
            public SuperItem superItemPrefab;

            [Tooltip("Optional weapon category (Super Item Item Type / Mode ID). Shared across weapons of " +
                     "the same kind, so it is metadata only and never a unique key. Empty uses the prefab's Item Type.")]
            public SuperItemID superItemId;

            [Tooltip("ON: the item is stored in its holster first and must be drawn to the hand. " +
                     "OFF: it is equipped straight to the hand.")]
            public bool equipToHolsterFirst;

            [Tooltip("This item occupies both the main and off hand (a two-handed weapon).")]
            public bool twoHanded;

            [Tooltip("Optional equip point override. Empty uses the Super Item prefab's own equip point.")]
            public EquipPointID equipPoint;

            [Tooltip("Optional holster override. Empty uses the Super Item prefab's own holster.")]
            public HolsterID holster;

            /// <summary>The item's weapon category (explicit override, else the prefab's Item Type). Metadata only — not unique.</summary>
            public SuperItemID CategoryId =>
                superItemId != null ? superItemId :
                superItemPrefab != null ? superItemPrefab.ItemType : null;
        }

        /// <summary>
        /// An ammo item and what it is to Malbers: the Pouch reserve it feeds (the Projectile ID the weapons fire) and
        /// the projectile that flies when it is fired. Several ammo items can feed one reserve (Hunting and Broadhead
        /// Arrows both feed Arrow); the one the player chose is the one fired.
        /// </summary>
        [System.Serializable]
        public sealed class AmmoEntry
        {
            [Tooltip("Inventory V3 stable item ID of the ammo item.")]
            public string inventoryItemId;

            [Tooltip("The Pouch reserve this ammo feeds: the Projectile ID the weapons' Fire actions use (Arrow).")]
            public ProjectileID projectileId;

            [Tooltip("The projectile that flies when this ammo is fired. Empty keeps the Pouch's own prefab for the reserve.")]
            public MProjectile projectilePrefab;
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();
        [Tooltip("Ammo items and the Pouch reserves they feed. The Pouch bridge wires these on its own.")]
        [SerializeField] private List<AmmoEntry> ammo = new List<AmmoEntry>();

        public IReadOnlyList<Entry> Entries => entries;
        public IReadOnlyList<AmmoEntry> Ammo => ammo ?? (ammo = new List<AmmoEntry>());

        private Dictionary<string, Entry> byItemId;
        private Dictionary<SuperItem, Entry> byPrefab;
        private Dictionary<string, AmmoEntry> ammoByItemId;

        private static readonly List<MalbersSuperItemCatalog> loaded = new List<MalbersSuperItemCatalog>();

        /// <summary>Every catalog currently loaded (referenced by a scene, a prefab or a test).</summary>
        public static IReadOnlyList<MalbersSuperItemCatalog> Loaded => loaded;

        private void OnEnable()
        {
            if (!loaded.Contains(this)) loaded.Add(this);
            Rebuild();
        }

        private void OnDisable() => loaded.Remove(this);

        private void OnValidate() => byItemId = null; // force a lazy rebuild after inspector edits

        /// <summary>Rebuilds the runtime lookup dictionaries, warning on duplicate identities.</summary>
        public void Rebuild()
        {
            byItemId = new Dictionary<string, Entry>();
            byPrefab = new Dictionary<SuperItem, Entry>();
            ammoByItemId = new Dictionary<string, AmmoEntry>();
            if (ammo != null)
                foreach (AmmoEntry entry in ammo)
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.inventoryItemId) && !ammoByItemId.ContainsKey(entry.inventoryItemId))
                        ammoByItemId[entry.inventoryItemId] = entry;
            if (entries == null) return;

            foreach (Entry entry in entries)
            {
                if (entry == null) continue;

                if (!string.IsNullOrWhiteSpace(entry.inventoryItemId))
                {
                    if (!byItemId.ContainsKey(entry.inventoryItemId)) byItemId[entry.inventoryItemId] = entry;
                    else Debug.LogWarning(
                        $"[Super Item Catalog] Duplicate inventory item ID '{entry.inventoryItemId}'. Keeping the first entry.", this);
                }

                if (entry.superItemPrefab != null)
                {
                    if (!byPrefab.ContainsKey(entry.superItemPrefab)) byPrefab[entry.superItemPrefab] = entry;
                    else Debug.LogWarning(
                        $"[Super Item Catalog] Duplicate Super Item prefab '{entry.superItemPrefab.name}'. Keeping the first entry.", this);
                }
            }
        }

        private void EnsureBuilt()
        {
            if (byItemId == null) Rebuild();
        }

        /// <summary>Resolves the entry for an Inventory V3 item ID (the equip path). This is the primary lookup.</summary>
        public bool TryGetByItemId(string itemId, out Entry entry)
        {
            EnsureBuilt();
            entry = null;
            return !string.IsNullOrWhiteSpace(itemId) && byItemId.TryGetValue(itemId, out entry);
        }

        /// <summary>
        /// Resolves the entry for a specific Super Item prefab (editor tooling / authoring). Keyed on the
        /// prefab, not on the weapon category, so it is unambiguous. Note that a world Super Item instance
        /// must be matched to its source prefab before this can resolve it.
        /// </summary>
        public bool TryGetBySuperItemPrefab(SuperItem prefab, out Entry entry)
        {
            EnsureBuilt();
            entry = null;
            return prefab != null && byPrefab.TryGetValue(prefab, out entry);
        }

        /// <summary>The ammo entry for an Inventory V3 ammo item.</summary>
        public bool TryGetAmmo(string itemId, out AmmoEntry entry)
        {
            EnsureBuilt();
            entry = null;
            return !string.IsNullOrWhiteSpace(itemId) && ammoByItemId.TryGetValue(itemId, out entry) && entry.projectileId != null;
        }

        public bool Contains(string itemId)
        {
            EnsureBuilt();
            return !string.IsNullOrWhiteSpace(itemId) && byItemId.ContainsKey(itemId);
        }

#if UNITY_EDITOR
        public void EditorSetEntries(List<Entry> newEntries)
        {
            entries = newEntries ?? new List<Entry>();
            Rebuild();
        }

        public void EditorSetAmmo(List<AmmoEntry> newAmmo)
        {
            ammo = newAmmo ?? new List<AmmoEntry>();
            Rebuild();
        }
#endif
    }
}
