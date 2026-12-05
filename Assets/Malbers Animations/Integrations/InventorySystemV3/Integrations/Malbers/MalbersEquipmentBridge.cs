using System;
using System.Collections.Generic;
using MalbersAnimations.InventorySystem.V3.Malbers;
using MalbersAnimations.Weapons;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Integrations
{
    public interface IMalbersInventoryEquipmentVisualAdapter
    {
        bool CanApply(InventoryEquipmentSlotDefinition slot, InventoryItemDefinition item, out string reason);
        void Apply(InventoryEquipmentSlotDefinition slot, InventoryItemDefinition item);
        void Clear(InventoryEquipmentSlotDefinition slot);
    }

    [DefaultExecutionOrder(500), DisallowMultipleComponent]
    public sealed class MalbersEquipmentBridge : MonoBehaviour
    {
        [Tooltip("The player's Inventory V3 loadout. The bridge listens for equip and unequip changes here and updates the character presentation automatically.")]
        [SerializeField] private InventoryLoadoutController loadout;
        [Tooltip("Defines each stable equipment slot, how it should be presented, and the character anchor name used for its visual. Leave empty only for a simple main-hand Weapon Manager integration.")]
        [SerializeField] private InventoryEquipmentProfile equipmentProfile;
        [Tooltip("Optional Malbers Weapon Manager used by slots whose Presentation Mode is Weapon Manager. Assign the manager on this character, not one from another player.")]
        [SerializeField] private MWeaponManager weaponManager;
        [Tooltip("The visual/skeleton root of the equipped character. Named anchors and bones are resolved beneath this transform, and custom visual adapters are discovered here.")]
        [SerializeField] private Transform characterRoot;
        [Tooltip("Optional safe parent used when a profile anchor name cannot be found. Usually a hand, equipment root, or dedicated attachment transform.")]
        [InventoryShowIf(nameof(equipmentProfile))]
        [SerializeField] private Transform fallbackAnchor;
        [Tooltip("Optional Super Item catalog. When assigned, items that map to a Super Item are skipped here and presented by the MalbersSuperItemBridge instead, so the two never double-present one item.")]
        [InventoryShowIf(nameof(equipmentProfile))]
        [SerializeField] private MalbersSuperItemCatalog superItemCatalog;

        private readonly Dictionary<string, GameObject> visualInstances = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> visualItemIds = new(StringComparer.Ordinal);
        private readonly Dictionary<string, GameObject> visualPrefabs = new(StringComparer.Ordinal);
        private readonly Dictionary<string, Transform> anchors = new(StringComparer.Ordinal);
        private string activeWeaponItemId;
        private int activeHolsterId;
        public string ActiveWeaponItemId => activeWeaponItemId;
        public int VisualInstanceCount => visualInstances.Count;

        /// <summary>
        /// The world object presenting an equipped item: its prefab visual, or its Malbers weapon (in hand or holstered).
        /// </summary>
        public bool TryGetVisual(InventoryItemDefinition item, out GameObject visual)
        {
            visual = null;
            if (item == null) return false;
            foreach (KeyValuePair<string, string> pair in visualItemIds)
                if (string.Equals(pair.Value, item.ItemId, StringComparison.Ordinal) &&
                    visualInstances.TryGetValue(pair.Key, out visual) && visual != null)
                    return true;

            MWeapon prefabWeapon = item.EquipmentPrefab != null ? item.EquipmentPrefab.GetComponent<MWeapon>() : null;
            if (prefabWeapon == null) return false;
            Transform root = characterRoot != null ? characterRoot : transform;
            root.GetComponentsInChildren(true, weaponBuffer);
            foreach (MWeapon weapon in weaponBuffer)
                if (weapon != null && weapon.WeaponID == prefabWeapon.WeaponID) { visual = weapon.gameObject; break; }
            weaponBuffer.Clear();
            return visual != null;
        }

        private readonly List<MWeapon> weaponBuffer = new List<MWeapon>();

        /// <summary>
        /// Every prefab visual presenting an equipped item: one for most items, one per side for a pair with separate
        /// meshes. Adds to <paramref name="visuals"/> and returns how many were found.
        /// </summary>
        public int GetVisuals(InventoryItemDefinition item, List<GameObject> visuals)
        {
            if (item == null || visuals == null) return 0;
            int found = 0;
            foreach (KeyValuePair<string, string> pair in visualItemIds)
                if (string.Equals(pair.Value, item.ItemId, StringComparison.Ordinal) &&
                    visualInstances.TryGetValue(pair.Key, out GameObject visual) && visual != null)
                { visuals.Add(visual); found++; }
            return found;
        }

        /// <summary>True when weapons are drawn from Malbers holsters (the holster buttons then stay on).</summary>
        public bool ManagesHolsteredWeapons => weaponManager != null && weaponManager.enabled && weaponManager.UseHolsters;

        private void OnEnable()
        {
            CacheAnchors();
            // Weapons drawn from Malbers holsters: then the holster buttons are how they're drawn, so they stay on.
            MalbersInventoryControlLayout.SetManagesWeapons(this, weaponManager != null && weaponManager.enabled,
                weaponManager != null && weaponManager.UseHolsters);
            if (loadout?.Equipment == null) return;
            loadout.Equipment.Changed += Synchronize;
            Synchronize();
        }

        private void OnDisable()
        {
            MalbersInventoryControlLayout.SetManagesWeapons(this, false, false);
            if (loadout?.Equipment != null) loadout.Equipment.Changed -= Synchronize;
            CleanupAll();
        }
        private void OnDestroy() => CleanupAll();

        public void Synchronize()
        {
            if (loadout?.Equipment == null) return;
            if (equipmentProfile == null)
            {
                SynchronizeWeapon(loadout.Equipment.GetEquipped(InventoryEquipmentSlot.MainHand));
                return;
            }
            foreach (InventoryEquipmentSlotDefinition slot in equipmentProfile.Slots)
            {
                if (slot == null) continue;
                InventoryItemDefinition item = loadout.Equipment.GetEquipped(slot.SlotId);
                if (superItemCatalog != null && item != null && superItemCatalog.Contains(item.ItemId))
                {
                    // Presented by the MalbersSuperItemBridge; clear any legacy presentation this bridge owns for the slot.
                    if (slot.PresentationMode == InventoryEquipmentPresentationMode.WeaponManager) SynchronizeWeapon(null);
                    else ClearVisual(slot.SlotId);
                    continue;
                }
                switch (slot.PresentationMode)
                {
                    case InventoryEquipmentPresentationMode.WeaponManager: SynchronizeWeapon(item); break;
                    case InventoryEquipmentPresentationMode.UnskinnedPrefab:
                    case InventoryEquipmentPresentationMode.SkinnedMesh: SynchronizePrefab(slot, item, PrefabFor(slot, item)); break;
                    case InventoryEquipmentPresentationMode.CustomAdapter: SynchronizeCustom(slot, item); break;
                    default: ClearVisual(slot.SlotId); break;
                }
            }
        }

        private void SynchronizeWeapon(InventoryItemDefinition definition)
        {
            string nextId = definition != null ? definition.ItemId : string.Empty;
            if (string.Equals(activeWeaponItemId, nextId, StringComparison.Ordinal)) return;
            ClearManagedWeapon();
            activeWeaponItemId = nextId;
            if (weaponManager != null && definition?.EquipmentPrefab != null)
            {
                MWeapon weapon = definition.EquipmentPrefab.GetComponent<MWeapon>();
                if (weaponManager.UseHolsters && weapon != null)
                {
                    activeHolsterId = weapon.HolsterID;
                    weaponManager.Holster_SetWeapon(definition.EquipmentPrefab);
                }
                else
                {
                    weaponManager.Equip_External(definition.EquipmentPrefab);
                    characterRoot?.GetComponent<MalbersInventoryStatReceiver>()?.ApplyCurrentModifiers(weaponManager.Weapon);
                }
            }
        }

        // The mesh a slot shows. An ordinary item shows its Equipment Prefab in its own slot. A pair shows its one mesh
        // once, in its own slot (rebound to the whole skeleton), and nothing in the slots it covers, unless a side has
        // a mesh of its own.
        private GameObject PrefabFor(InventoryEquipmentSlotDefinition slot, InventoryItemDefinition item)
        {
            if (item == null) return null;
            GameObject side = item.GetSideVisual(slot.SlotId);
            if (side != null) return side;
            return loadout.Equipment.IsCovered(slot.SlotId) ? null : item.EquipmentPrefab;
        }

        private void SynchronizePrefab(InventoryEquipmentSlotDefinition slot, InventoryItemDefinition item, GameObject prefab)
        {
            if (visualItemIds.TryGetValue(slot.SlotId, out string currentId) &&
                string.Equals(currentId, item?.ItemId, StringComparison.Ordinal) &&
                visualPrefabs.TryGetValue(slot.SlotId, out GameObject currentPrefab) && currentPrefab == prefab) return;
            ClearVisual(slot.SlotId);
            if (item == null || prefab == null) return;
            Transform parent = ResolveAnchor(slot.CharacterAnchorName);
            GameObject instance = Instantiate(prefab, parent != null ? parent : transform);
            instance.name = item.ItemId + " Equipment Visual";
            instance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (slot.PresentationMode == InventoryEquipmentPresentationMode.SkinnedMesh) RebindSkinnedMeshes(instance);
            visualInstances[slot.SlotId] = instance;
            visualItemIds[slot.SlotId] = item.ItemId;
            visualPrefabs[slot.SlotId] = prefab;
        }

        private void SynchronizeCustom(InventoryEquipmentSlotDefinition slot, InventoryItemDefinition item)
        {
            MonoBehaviour[] behaviours = characterRoot != null
                ? characterRoot.GetComponentsInChildren<MonoBehaviour>(true)
                : GetComponentsInChildren<MonoBehaviour>(true);
            foreach (MonoBehaviour behaviour in behaviours)
            {
                if (behaviour is not IMalbersInventoryEquipmentVisualAdapter adapter) continue;
                if (item == null) adapter.Clear(slot);
                else if (adapter.CanApply(slot, item, out _)) adapter.Apply(slot, item);
            }
        }

        private void ClearVisual(string slotId)
        {
            if (visualInstances.TryGetValue(slotId, out GameObject current) && current != null)
            { if (Application.isPlaying) Destroy(current); else DestroyImmediate(current); }
            visualInstances.Remove(slotId); visualItemIds.Remove(slotId); visualPrefabs.Remove(slotId);
        }

        private void CleanupAll()
        {
            foreach (GameObject current in visualInstances.Values)
                if (current != null) { if (Application.isPlaying) Destroy(current); else DestroyImmediate(current); }
            visualInstances.Clear(); visualItemIds.Clear(); visualPrefabs.Clear();
            ClearManagedWeapon();
            activeWeaponItemId = string.Empty;
        }

        private void ClearManagedWeapon()
        {
            if (weaponManager == null) return;
            if (weaponManager.CombatMode) weaponManager.UnEquip_Fast();
            if (weaponManager.UseHolsters && activeHolsterId != 0) weaponManager.Holster_Clear(activeHolsterId);
            else if (!string.IsNullOrEmpty(activeWeaponItemId) && weaponManager.Weapon != null) weaponManager.UnEquip_Fast();
            activeHolsterId = 0;
        }

        private void CacheAnchors()
        {
            anchors.Clear();
            if (characterRoot == null) return;
            foreach (Transform child in characterRoot.GetComponentsInChildren<Transform>(true))
                if (!anchors.ContainsKey(child.name)) anchors.Add(child.name, child);
        }

        private Transform ResolveAnchor(string anchorName)
        {
            if (!string.IsNullOrWhiteSpace(anchorName) && anchors.TryGetValue(anchorName, out Transform result)) return result;
            return fallbackAnchor != null ? fallbackAnchor : characterRoot;
        }

        private void RebindSkinnedMeshes(GameObject instance)
        {
            foreach (SkinnedMeshRenderer renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Transform[] rebound = renderer.bones;
                for (int i = 0; i < rebound.Length; i++)
                    if (rebound[i] != null && anchors.TryGetValue(rebound[i].name, out Transform target)) rebound[i] = target;
                renderer.bones = rebound;
                if (renderer.rootBone != null && anchors.TryGetValue(renderer.rootBone.name, out Transform root)) renderer.rootBone = root;
            }
        }

#if UNITY_EDITOR
        public void EditorConfigure(InventoryLoadoutController inventoryLoadout, InventoryEquipmentProfile profile,
            MWeaponManager manager, Transform root, Transform fallback, MalbersSuperItemCatalog itemCatalog = null)
        { loadout = inventoryLoadout; equipmentProfile = profile; weaponManager = manager; characterRoot = root; fallbackAnchor = fallback; superItemCatalog = itemCatalog; }

        public void EditorConfigure(InventoryLoadoutController inventoryLoadout, MWeaponManager manager,
            Transform root, Transform head, Transform chest, Transform legs, Transform feet, Transform offHand, Transform accessory)
        { loadout = inventoryLoadout; weaponManager = manager; characterRoot = root; fallbackAnchor = accessory != null ? accessory : root; }
#endif
    }
}
