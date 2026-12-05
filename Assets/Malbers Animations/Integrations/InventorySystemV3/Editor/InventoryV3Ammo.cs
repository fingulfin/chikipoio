using System.Collections.Generic;
using System.IO;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Malbers;
using MalbersAnimations.Items;
using MalbersAnimations.Weapons;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Editor tools for bows and their ammo: ammo types, linking an ammo item to the Pouch reserve its weapons fire, the
    /// Inventory V3 projectile variants (a Malbers arrow with the arrow bridge), and reading which Projectile ID a Malbers
    /// weapon fires. The Create cards, the health checks and the demo all go through here.
    /// </summary>
    public static class InventoryV3Ammo
    {
        /// <summary>Where ammo types and projectile variants are made when an item has no folder of its own.</summary>
        public const string DefaultFolder = "Assets/Inventory V3 Content/Ammo";

        // ─── Ammo types ─────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Every ammo type in the project.</summary>
        public static List<InventoryAmmoType> AmmoTypes() =>
            AssetDatabase.FindAssets("t:" + nameof(InventoryAmmoType))
                .Select(guid => AssetDatabase.LoadAssetAtPath<InventoryAmmoType>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(value => value != null).OrderBy(value => value.DisplayName).ToList();

        /// <summary>The ammo type with this name (Arrow), made in <paramref name="folder"/> when there is none.</summary>
        public static InventoryAmmoType EnsureAmmoType(string displayName, string plural, string folder, string stableId = null)
        {
            InventoryAmmoType existing = AmmoTypes().FirstOrDefault(value =>
                stableId != null ? value.AmmoTypeId == stableId : string.Equals(value.DisplayName, displayName, System.StringComparison.OrdinalIgnoreCase));
            if (existing != null) return existing;
            EnsureFolder(folder);
            var type = ScriptableObject.CreateInstance<InventoryAmmoType>();
            type.SetData(stableId, displayName, plural);
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{displayName} Ammo Type.asset");
            AssetDatabase.CreateAsset(type, path);
            Undo.RegisterCreatedObjectUndo(type, "Create ammo type");
            return type;
        }

        // ─── What a Malbers weapon fires ────────────────────────────────────────────────────────────────────────

        /// <summary>The Projectile ID a Super Item weapon's Fire actions use (Arrow for the Malbers bow), or null.</summary>
        public static ProjectileID FiredProjectile(SuperItem weapon)
        {
            if (weapon == null || weapon.actionSets == null) return null;
            foreach (ItemActionSet set in weapon.actionSets)
            {
                if (set?.actions == null) continue;
                foreach (ItemAction action in set.actions)
                {
                    if (action?.processors == null) continue;
                    foreach (ItemProcessor processor in action.processors)
                        if (processor is ItemProcessorProjectile fire && fire.projectileID != null) return fire.projectileID;
                }
            }
            return null;
        }

        /// <summary>A projectile that fits a Projectile ID: one a Pouch Manager prefab already fires for it, else a Malbers projectile named like it.</summary>
        public static MProjectile DefaultProjectile(ProjectileID id)
        {
            if (id == null) return null;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Malbers Animations" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                PouchManager pouch = prefab != null ? prefab.GetComponent<PouchManager>() : null;
                if (pouch?.ammo == null) continue;
                foreach (Ammo ammo in pouch.ammo)
                    if (ammo != null && ammo.ID == id && ammo.projectile != null) return ammo.projectile;
            }
            foreach (string guid in AssetDatabase.FindAssets(id.name + " t:Prefab"))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                MProjectile projectile = prefab != null ? prefab.GetComponent<MProjectile>() : null;
                if (projectile != null) return projectile;
            }
            return null;
        }

        /// <summary>The Projectile ID named like an ammo type (Arrow), or null.</summary>
        public static ProjectileID ProjectileNamed(string name)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:ProjectileID"))
            {
                var id = AssetDatabase.LoadAssetAtPath<ProjectileID>(AssetDatabase.GUIDToAssetPath(guid));
                if (id != null && string.Equals(id.name, name, System.StringComparison.OrdinalIgnoreCase)) return id;
            }
            return null;
        }

        // ─── Projectile variants ────────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Saves a prefab variant of a Malbers projectile with the arrow bridge on it ("Broadhead Arrows (Projectile).prefab"),
        /// so its shots carry the bow's upgrades and enchantment and can be picked up again. A projectile that already has
        /// the bridge is returned as it is.
        /// </summary>
        public static MProjectile CreateProjectileVariant(MProjectile source, string name, string folder)
        {
            if (source == null) return null;
            if (source.GetComponent<MalbersArrowBridge>() != null) return source;
            EnsureFolder(folder);
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{name} (Projectile).prefab");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source.gameObject);
            try
            {
                instance.AddComponent<MalbersArrowBridge>();
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, path, out bool success);
                return success && saved != null ? saved.GetComponent<MProjectile>() : null;
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        // ─── Linking ammo items ─────────────────────────────────────────────────────────────────────────────────

        /// <summary>The catalog ammo entry for an item, or null.</summary>
        public static MalbersSuperItemCatalog.AmmoEntry AmmoEntry(InventoryItemDefinition item, out MalbersSuperItemCatalog owner)
        {
            owner = null;
            if (item == null) return null;
            foreach (MalbersSuperItemCatalog catalog in InventoryV3ContentRegistrations.SuperItemCatalogs)
                if (catalog.TryGetAmmo(item.ItemId, out MalbersSuperItemCatalog.AmmoEntry entry)) { owner = catalog; return entry; }
            return null;
        }

        /// <summary>
        /// Links an ammo item to the Pouch reserve its kind feeds, in the scene's Super Item catalog. The reserve and projectile
        /// come from <paramref name="projectileId"/>/<paramref name="projectile"/> when given, else from another item of the
        /// same kind, else from the Projectile ID named like the kind (Arrow). The projectile gets the arrow bridge (a V3
        /// variant) so shots carry the bow's upgrades. Returns what it did, in words, or null when it couldn't.
        /// </summary>
        public static string LinkAmmo(InventoryItemDefinition item, ProjectileID projectileId = null, MProjectile projectile = null)
        {
            if (item == null || item.AmmoType == null) return null;
            MalbersSuperItemCatalog catalog = InventoryV3ContentRegistrations.SceneSuperItemCatalog() ??
                                              InventoryV3ContentRegistrations.SuperItemCatalogs.FirstOrDefault();
            catalog = InventoryV3ContentRegistrations.Writable(catalog) as MalbersSuperItemCatalog;
            if (catalog == null || AmmoEntry(item, out _) != null) return null;
            if (projectileId == null || projectile == null)
            {
                MalbersSuperItemCatalog.AmmoEntry sibling = Sibling(item);
                projectileId ??= sibling?.projectileId ?? ProjectileNamed(item.AmmoType.DisplayName);
                projectile ??= sibling?.projectilePrefab;
            }
            if (projectileId == null) return null;
            if (projectile == null) projectile = DefaultProjectile(projectileId);
            string folder = EditorUtility.IsPersistent(item) ? Path.GetDirectoryName(AssetDatabase.GetAssetPath(item))?.Replace('\\', '/') : DefaultFolder;
            MProjectile variant = CreateProjectileVariant(projectile, item.name, folder);
            var entry = new MalbersSuperItemCatalog.AmmoEntry { inventoryItemId = item.ItemId, projectileId = projectileId, projectilePrefab = variant != null ? variant : projectile };
            Undo.RecordObject(catalog, "Link ammo to its Pouch reserve");
            catalog.EditorSetAmmo(catalog.Ammo.Concat(new[] { entry }).ToList());
            EditorUtility.SetDirty(catalog);
            InventoryV3ContentRegistrations.Invalidate();
            return $"Feeds the {projectileId.name} reserve" + (entry.projectilePrefab != null ? $", fires {entry.projectilePrefab.name}" : string.Empty);
        }

        /// <summary>Gives a copied ammo item the same reserve and projectile as the item it was copied from.</summary>
        public static string LinkAmmoLike(InventoryItemDefinition copy, InventoryItemDefinition source)
        {
            MalbersSuperItemCatalog.AmmoEntry entry = AmmoEntry(source, out MalbersSuperItemCatalog catalog);
            if (entry == null || copy == null) return null;
            catalog = InventoryV3ContentRegistrations.Writable(catalog) as MalbersSuperItemCatalog;
            if (catalog == null || catalog.TryGetAmmo(copy.ItemId, out _)) return null;
            var linked = new MalbersSuperItemCatalog.AmmoEntry { inventoryItemId = copy.ItemId, projectileId = entry.projectileId, projectilePrefab = entry.projectilePrefab };
            Undo.RecordObject(catalog, "Link ammo to its Pouch reserve");
            catalog.EditorSetAmmo(catalog.Ammo.Concat(new[] { linked }).ToList());
            EditorUtility.SetDirty(catalog);
            InventoryV3ContentRegistrations.Invalidate();
            return $"Feeds the {entry.projectileId.name} reserve";
        }

        /// <summary>Removes an item's ammo links (before it is deleted).</summary>
        public static void Unlink(InventoryItemDefinition item)
        {
            if (item == null) return;
            foreach (MalbersSuperItemCatalog catalog in InventoryV3ContentRegistrations.SuperItemCatalogs)
            {
                if (!catalog.Ammo.Any(value => value != null && value.inventoryItemId == item.ItemId)) continue;
                Undo.RecordObject(catalog, "Unlink ammo");
                catalog.EditorSetAmmo(catalog.Ammo.Where(value => value == null || value.inventoryItemId != item.ItemId).ToList());
                EditorUtility.SetDirty(catalog);
            }
        }

        /// <summary>Gives an ammo entry's projectile the arrow bridge (a V3 variant) when it lacks one.</summary>
        public static bool GiveArrowBridge(InventoryItemDefinition item)
        {
            MalbersSuperItemCatalog.AmmoEntry entry = AmmoEntry(item, out MalbersSuperItemCatalog catalog);
            if (entry?.projectilePrefab == null || entry.projectilePrefab.GetComponent<MalbersArrowBridge>() != null) return false;
            string folder = EditorUtility.IsPersistent(item) ? Path.GetDirectoryName(AssetDatabase.GetAssetPath(item))?.Replace('\\', '/') : DefaultFolder;
            MProjectile variant = CreateProjectileVariant(entry.projectilePrefab, item.name, folder);
            if (variant == null) return false;
            List<MalbersSuperItemCatalog.AmmoEntry> list = catalog.Ammo.ToList();
            list[list.IndexOf(entry)] = new MalbersSuperItemCatalog.AmmoEntry { inventoryItemId = entry.inventoryItemId, projectileId = entry.projectileId, projectilePrefab = variant };
            Undo.RecordObject(catalog, "Give ammo the arrow bridge");
            catalog.EditorSetAmmo(list);
            EditorUtility.SetDirty(catalog);
            return true;
        }

        /// <summary>
        /// Makes an ammo item for a weapon made on the Weapon card: a copy of the demo's Hunting Arrows when there is one
        /// (else a plain stack of 99), of this kind, listed in <paramref name="catalog"/> and linked to <paramref name="fired"/>.
        /// </summary>
        public static InventoryItemDefinition CreateAmmoItem(string displayName, InventoryAmmoType kind, ProjectileID fired, string folder,
            InventoryItemCatalog catalog)
        {
            InventoryV3ContentType ammoCard = InventoryV3ContentTypes.Get("ammo");
            var template = InventoryV3ContentTypes.Templates(ammoCard).OfType<InventoryItemDefinition>().FirstOrDefault(value => value.AmmoType == kind) ??
                           InventoryV3ContentTypes.Templates(ammoCard).OfType<InventoryItemDefinition>().FirstOrDefault();
            InventoryItemDefinition item = template != null ? Object.Instantiate(template) : ScriptableObject.CreateInstance<InventoryItemDefinition>();
            var serialized = new SerializedObject(item);
            InventoryV3ContentAuthoring.RegenerateStableIds(serialized);
            serialized.FindProperty("displayName").stringValue = displayName;
            serialized.FindProperty("category").enumValueIndex = (int)InventoryItemCategory.Ammo;
            serialized.FindProperty("stackable").boolValue = true;
            if (template == null)
            {
                serialized.FindProperty("stackLimit").intValue = 99;
                serialized.FindProperty("weight").floatValue = 0.05f;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            item.SetAmmo(kind, null, template != null ? template.RecoverChance : 0.5f, template != null ? template.BrokenResult : null);
            EnsureFolder(folder);
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{InventoryV3ContentTypes.FileName(displayName)}.asset");
            item.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(item, path);
            Undo.RegisterCreatedObjectUndo(item, "Create ammo");
            if (catalog != null) InventoryV3ContentAuthoring.TryAddToCatalog(item, catalog, out _);
            else InventoryV3ContentRegistrations.AddToCatalogs(item);
            LinkAmmo(item, fired, null);
            return item;
        }

        /// <summary>True when some item in the project is ammo of this kind.</summary>
        public static bool AnyAmmoOfType(InventoryAmmoType type) =>
            type != null && InventoryV3ContentRegistrations.ItemCatalogs.SelectMany(catalog => catalog.Items).Any(value => value != null && value.AmmoType == type);

        private static MalbersSuperItemCatalog.AmmoEntry Sibling(InventoryItemDefinition item)
        {
            foreach (MalbersSuperItemCatalog catalog in InventoryV3ContentRegistrations.SuperItemCatalogs)
                foreach (MalbersSuperItemCatalog.AmmoEntry entry in catalog.Ammo)
                {
                    if (entry == null || entry.projectileId == null || entry.inventoryItemId == item.ItemId) continue;
                    InventoryItemDefinition other = InventoryV3ContentRegistrations.ItemCatalogs.SelectMany(value => value.Items)
                        .FirstOrDefault(value => value != null && value.ItemId == entry.inventoryItemId);
                    if (other != null && other.AmmoType == item.AmmoType) return entry;
                }
            return null;
        }

        internal static void EnsureFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
