using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Malbers;
using MalbersAnimations.Items;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>Which catalogs a new asset is listed in.</summary>
    public enum InventoryV3CatalogChoice
    {
        /// <summary>The caller lists it itself (the Create page's own catalog field).</summary>
        None,
        /// <summary>The catalog the open scene uses.</summary>
        Scene,
        /// <summary>Every catalog its original is in (none when the original is in none).</summary>
        LikeSource
    }

    /// <summary>
    /// The places outside a content asset that make it work: catalogs (saves, shops and pickups find content there), the
    /// Malbers weapon a weapon equips, the bag item a gem stands for, the wallet a currency is held in, the equipment
    /// profile a slot belongs to, and the scene components that use a profile or catalog. Every create and copy path goes
    /// through here, so a new asset is wired up the moment it exists.
    /// </summary>
    public static class InventoryV3ContentRegistrations
    {
        private static List<InventoryItemCatalog> itemCatalogs;
        private static List<MalbersSuperItemCatalog> superItemCatalogs;
        private static double cacheStamp = -10.0;

        /// <summary>Every item catalog in the project (cached for a second, so validation passes stay cheap).</summary>
        public static IReadOnlyList<InventoryItemCatalog> ItemCatalogs { get { Refresh(); return itemCatalogs; } }
        /// <summary>Every Super Item catalog in the project (cached for a second).</summary>
        public static IReadOnlyList<MalbersSuperItemCatalog> SuperItemCatalogs { get { Refresh(); return superItemCatalogs; } }

        /// <summary>Forgets the cached catalogs, so the next lookup sees assets created since.</summary>
        public static void Invalidate() => cacheStamp = -10.0;

        private static void Refresh()
        {
            double now = EditorApplication.timeSinceStartup;
            if (itemCatalogs != null && now - cacheStamp < 1.0) return;
            cacheStamp = now;
            itemCatalogs = Load<InventoryItemCatalog>();
            superItemCatalogs = Load<MalbersSuperItemCatalog>();
        }

        private static List<T> Load<T>() where T : Object => Load(typeof(T)).Cast<T>().ToList();

        private static List<Object> Load(Type type) =>
            AssetDatabase.FindAssets("t:" + type.Name)
                .Select(guid => AssetDatabase.LoadAssetAtPath(AssetDatabase.GUIDToAssetPath(guid), type))
                .Where(asset => asset != null).ToList();

        // -------------------------------------------------------------------------------------------------------------
        // Copies
        // -------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Registers <paramref name="copy"/> the way <paramref name="source"/> is: its catalogs (see <paramref name="catalogs"/>),
        /// its own prefab variant of the original's Malbers weapon (unless <paramref name="linkWeapon"/> is off, when the
        /// caller links one itself), and, for a gem or rune, its own bag item. Returns what it did, in words.
        /// </summary>
        public static List<string> CopyFrom(Object source, Object copy, InventoryV3CatalogChoice catalogs, bool linkWeapon = true)
        {
            var done = new List<string>();
            if (copy == null) return done;
            Invalidate();
            if (catalogs != InventoryV3CatalogChoice.None) done.AddRange(AddToCatalogs(copy, catalogs == InventoryV3CatalogChoice.LikeSource ? source : null));

            if (source is InventoryItemDefinition sourceItem && copy is InventoryItemDefinition item && sourceItem.ItemId != item.ItemId)
            {
                if (linkWeapon && SuperItemEntry(sourceItem, out _) is MalbersSuperItemCatalog.Entry entry && entry.superItemPrefab != null)
                    done.Add(LinkWeapon(item, entry.superItemPrefab, entry));
                // Copied ammo feeds the same Pouch reserve and fires the same projectile.
                string ammo = InventoryV3Ammo.LinkAmmoLike(item, sourceItem);
                if (ammo != null) done.Add(ammo);
                foreach (MalbersPouchBridge pouch in PouchesBinding(sourceItem.ItemId))
                    Debug.LogWarning($"[Inventory V3] {sourceItem.DisplayName} is ammo for the Pouch on {pouch.name}. {item.DisplayName} was not added: " +
                                     "add a binding there if it should feed a weapon too.", pouch);
            }

            // A gem or rune is found from its bag item, so two gems sharing one item would be ambiguous: the copy gets its own.
            if (copy is InventorySocketableDefinition gem && gem.Item != null && source is InventorySocketableDefinition original && original.Item == gem.Item)
                done.Add(GiveGemItem(gem, gem.Item, catalogs == InventoryV3CatalogChoice.LikeSource ? InventoryV3CatalogChoice.LikeSource : InventoryV3CatalogChoice.Scene));
            return done;
        }

        /// <summary>
        /// Lists <paramref name="asset"/> in the catalogs of its kind that hold <paramref name="likeSource"/> (none when it is in
        /// none), or, with no source, in the catalog the open scene uses (or the only one in the project).
        /// </summary>
        public static List<string> AddToCatalogs(Object asset, Object likeSource = null)
        {
            var done = new List<string>();
            Type catalogType = InventoryV3ContentAuthoring.CatalogTypeFor(asset);
            if (catalogType == null) return done;
            List<Object> all = Load(catalogType);
            List<Object> targets = likeSource != null ? all.Where(catalog => InventoryV3ContentAuthoring.CatalogContains(catalog, likeSource)).ToList() : new List<Object>();
            if (likeSource == null)
            {
                Object scene = InventoryV3ContentTypes.SceneCatalog(catalogType);
                if (scene != null) targets.Add(scene);
                else if (all.Count == 1) targets.Add(all[0]);
            }
            foreach (Object target in targets.Distinct().ToList())
            {
                Object catalog = Writable(target, done);
                if (InventoryV3ContentAuthoring.TryAddToCatalog(asset, catalog, out _)) done.Add("Listed in " + catalog.name);
            }
            Invalidate();
            return done;
        }

        // -------------------------------------------------------------------------------------------------------------
        // Shipped catalogs
        // -------------------------------------------------------------------------------------------------------------

        /// <summary>True for an asset or scene inside the Inventory V3 package (not its Tests), which an update replaces.</summary>
        public static bool IsShipped(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            path = path.Replace('\\', '/');
            string root = InventoryV3PackagePaths.Root + "/";
            return path.StartsWith(root, StringComparison.Ordinal) && !path.StartsWith(root + "Tests/", StringComparison.Ordinal);
        }

        public static bool IsShipped(Object asset) => asset != null && IsShipped(AssetDatabase.GetAssetPath(asset));

        /// <summary>
        /// The catalog new content may be listed in. A catalog that ships with Inventory V3 is replaced by every update, so
        /// content listed there would silently stop working after updating. Outside the demo scenes, the project gets its
        /// own copy of that catalog once (in the content folder's Catalogs), the open scene is pointed at the copy, and the
        /// copy is returned. The demo scenes keep the demo's own catalogs.
        /// </summary>
        public static Object Writable(Object catalog, List<string> done = null)
        {
            if (catalog == null || !IsShipped(catalog)) return catalog;
            if (IsShipped(SceneManager.GetActiveScene().path)) return catalog;

            string root = InventoryV3HelperSettings.instance.ContentFolder;
            if (string.IsNullOrWhiteSpace(root)) root = InventoryV3ContentTypes.SuggestedContentFolder();
            string folder = InventoryV3ContentTypes.EnsureFolder(root + "/Catalogs");
            string path = $"{folder}/{catalog.name} (Project).asset";
            Object own = AssetDatabase.LoadAssetAtPath(path, catalog.GetType());
            if (own == null)
            {
                if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(catalog), path)) return catalog;
                own = AssetDatabase.LoadAssetAtPath(path, catalog.GetType());
                if (own == null) return catalog;
                done?.Add($"Made {own.name}, your project's own copy of {catalog.name}, so an Inventory V3 update never removes what you list in it");
            }
            int moved = RePoint(catalog, own);
            if (moved > 0) done?.Add($"The open scene uses {own.name} ({moved} {(moved == 1 ? "component" : "components")})");
            Invalidate();
            return own;
        }

        /// <summary>Points the open scene's single references to <paramref name="from"/> at <paramref name="to"/>. Returns how many holders changed.</summary>
        private static int RePoint(Object from, Object to)
        {
            int changed = 0;
            foreach (KeyValuePair<Object, Object> use in SceneReferences(from.GetType()).Where(value => value.Value == from).ToList())
            {
                var serialized = new SerializedObject(use.Key);
                SerializedProperty property = serialized.GetIterator();
                Undo.RecordObject(use.Key, "Use " + to.name);
                while (property.NextVisible(true))
                    if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == from && !property.propertyPath.Contains(".Array."))
                        property.objectReferenceValue = to;
                serialized.ApplyModifiedProperties();
                MarkChanged(use.Key);
                changed++;
            }
            return changed;
        }

        /// <summary>
        /// Undoes the registrations before an asset is deleted: takes it out of its catalogs and, for an item, its Super
        /// Item link, deleting the weapon prefab variant made for it when nothing else uses it.
        /// </summary>
        public static void Forget(Object asset)
        {
            if (asset == null) return;
            Invalidate();
            Type catalogType = InventoryV3ContentAuthoring.CatalogTypeFor(asset);
            string listName = null;
            foreach (Object catalog in catalogType != null ? Load(catalogType) : new List<Object>())
            {
                listName ??= InventoryV3ContentAuthoring.CatalogListFor(asset, catalog);
                if (listName != null) RemoveFromList(catalog, listName, asset);
            }
            if (asset is InventoryItemDefinition item)
            {
                InventoryV3Ammo.Unlink(item);
                string ownPrefab = Path.GetDirectoryName(AssetDatabase.GetAssetPath(item))?.Replace('\\', '/') + $"/{item.name} (SI).prefab";
                foreach (MalbersSuperItemCatalog catalog in SuperItemCatalogs)
                {
                    if (!catalog.TryGetByItemId(item.ItemId, out MalbersSuperItemCatalog.Entry entry)) continue;
                    Undo.RecordObject(catalog, "Unlink item from its Super Item");
                    catalog.EditorSetEntries(catalog.Entries.Where(value => value != entry).ToList());
                    EditorUtility.SetDirty(catalog);
                    if (entry.superItemPrefab != null && AssetDatabase.GetAssetPath(entry.superItemPrefab) == ownPrefab &&
                        !SuperItemCatalogs.Any(value => value.TryGetBySuperItemPrefab(entry.superItemPrefab, out _)))
                        AssetDatabase.DeleteAsset(ownPrefab);
                }
            }
            Invalidate();
        }

        // -------------------------------------------------------------------------------------------------------------
        // Weapons
        // -------------------------------------------------------------------------------------------------------------

        /// <summary>The Super Item catalog the open scene's Malbers bridges use, else the only one in the project.</summary>
        public static MalbersSuperItemCatalog SceneSuperItemCatalog()
        {
            foreach (Object used in SceneReferences(typeof(MalbersSuperItemCatalog)).Select(value => value.Value))
                if (used is MalbersSuperItemCatalog catalog) return catalog;
            return SuperItemCatalogs.Count == 1 ? SuperItemCatalogs[0] : null;
        }

        /// <summary>
        /// Links an item to its own prefab variant of <paramref name="weapon"/> in the scene's Super Item catalog, copying
        /// the equip settings from <paramref name="like"/> when given. Returns what it did, in words.
        /// </summary>
        public static string LinkWeapon(InventoryItemDefinition item, SuperItem weapon, MalbersSuperItemCatalog.Entry like = null)
        {
            if (item == null || weapon == null) return null;
            MalbersSuperItemCatalog catalog = (like != null ? SuperItemCatalogs.FirstOrDefault(value => value.Entries.Contains(like)) : null) ?? SceneSuperItemCatalog();
            catalog = Writable(catalog) as MalbersSuperItemCatalog;
            if (catalog == null || catalog.Contains(item.ItemId)) return null;
            SuperItem variant = CreatePrefabVariant(weapon, item);
            var entry = new MalbersSuperItemCatalog.Entry
            {
                inventoryItemId = item.ItemId,
                superItemPrefab = variant != null ? variant : weapon,
                superItemId = like?.superItemId,
                equipToHolsterFirst = like?.equipToHolsterFirst ?? false,
                twoHanded = like?.twoHanded ?? item.TwoHanded,
                equipPoint = like?.equipPoint,
                holster = like?.holster
            };
            Undo.RecordObject(catalog, "Link item to its Super Item");
            catalog.EditorSetEntries(catalog.Entries.Concat(new[] { entry }).ToList());
            EditorUtility.SetDirty(catalog);
            Invalidate();
            return $"Equips {entry.superItemPrefab.name}";
        }

        /// <summary>The Super Item entry that links <paramref name="item"/>, or null.</summary>
        public static MalbersSuperItemCatalog.Entry SuperItemEntry(InventoryItemDefinition item, out MalbersSuperItemCatalog owner)
        {
            owner = null;
            if (item == null || string.IsNullOrWhiteSpace(item.ItemId)) return null;
            foreach (MalbersSuperItemCatalog catalog in SuperItemCatalogs)
                if (catalog.TryGetByItemId(item.ItemId, out MalbersSuperItemCatalog.Entry entry)) { owner = catalog; return entry; }
            return null;
        }

        /// <summary>The item scene pickups of this item's weapon resolve to (by name) when another item claimed the prefab first.</summary>
        public static string PrefabOwnerIfShared(InventoryItemDefinition item)
        {
            MalbersSuperItemCatalog.Entry entry = SuperItemEntry(item, out MalbersSuperItemCatalog catalog);
            if (entry?.superItemPrefab == null || !catalog.TryGetBySuperItemPrefab(entry.superItemPrefab, out MalbersSuperItemCatalog.Entry first)) return null;
            if (first.inventoryItemId == item.ItemId) return null;
            InventoryItemDefinition owner = ItemCatalogs.SelectMany(value => value.Items).FirstOrDefault(value => value != null && value.ItemId == first.inventoryItemId);
            return owner != null ? owner.DisplayName : first.inventoryItemId;
        }

        /// <summary>Gives the item a prefab variant of the weapon it shares, and links it to that instead.</summary>
        public static bool GiveOwnPrefab(InventoryItemDefinition item)
        {
            MalbersSuperItemCatalog.Entry entry = SuperItemEntry(item, out MalbersSuperItemCatalog catalog);
            if (entry?.superItemPrefab == null) return false;
            SuperItem variant = CreatePrefabVariant(entry.superItemPrefab, item);
            if (variant == null) return false;
            List<MalbersSuperItemCatalog.Entry> entries = catalog.Entries.ToList();
            entries[entries.IndexOf(entry)] = new MalbersSuperItemCatalog.Entry
            {
                inventoryItemId = item.ItemId, superItemPrefab = variant, superItemId = entry.superItemId, equipToHolsterFirst = entry.equipToHolsterFirst,
                twoHanded = entry.twoHanded, equipPoint = entry.equipPoint, holster = entry.holster
            };
            Undo.RecordObject(catalog, "Give item its own Super Item prefab");
            catalog.EditorSetEntries(entries);
            EditorUtility.SetDirty(catalog);
            Invalidate();
            return true;
        }

        /// <summary>
        /// Saves a prefab variant of <paramref name="basePrefab"/> next to the item ("Lightning Sword (SI).prefab"). It
        /// inherits every later change to the base weapon, and is the place for the item's own look.
        /// </summary>
        public static SuperItem CreatePrefabVariant(SuperItem basePrefab, InventoryItemDefinition item)
        {
            if (basePrefab == null || item == null || !EditorUtility.IsPersistent(item)) return null;
            string folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(item))?.Replace('\\', '/') ?? "Assets";
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{item.name} (SI).prefab");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab.gameObject);
            try
            {
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, path, out bool success);
                return success && saved != null ? saved.GetComponent<SuperItem>() : null;
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        /// <summary>Pouch bridges in the open scenes that feed a weapon from this item.</summary>
        public static List<MalbersPouchBridge> PouchesBinding(string itemId)
        {
            var result = new List<MalbersPouchBridge>();
            if (string.IsNullOrWhiteSpace(itemId)) return result;
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                Scene scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                foreach (MalbersPouchBridge pouch in InventoryV3HelperStatus.FindInScene<MalbersPouchBridge>(scene))
                {
                    SerializedProperty bindings = new SerializedObject(pouch).FindProperty("bindings");
                    for (int i = 0; bindings != null && i < bindings.arraySize; i++)
                        if (bindings.GetArrayElementAtIndex(i).FindPropertyRelative("inventoryItemId").stringValue == itemId) { result.Add(pouch); break; }
                }
            }
            return result;
        }

        // -------------------------------------------------------------------------------------------------------------
        // Item actions and gem items
        // -------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Gives an item started from a shipped example its own copies of that example's actions (in the content folder's
        /// Item Actions), so editing one never changes the example. Nested actions in a sequence are copied too.
        /// </summary>
        public static int OwnActions(InventoryItemDefinition item, string folder)
        {
            if (item == null) return 0;
            var copies = new Dictionary<InventoryItemAction, InventoryItemAction>();
            var serialized = new SerializedObject(item);
            foreach (InventoryItemActionPhase phase in Enum.GetValues(typeof(InventoryItemActionPhase)))
            {
                SerializedProperty list = serialized.FindProperty(InventoryItemDefinition.ActionFieldName(phase));
                for (int i = 0; list != null && i < list.arraySize; i++)
                {
                    SerializedProperty element = list.GetArrayElementAtIndex(i);
                    if (element.objectReferenceValue is InventoryItemAction action) element.objectReferenceValue = CopyAction(action, item.name, folder, copies);
                }
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(item);
            return copies.Count;
        }

        private static InventoryItemAction CopyAction(InventoryItemAction action, string owner, string folder,
            Dictionary<InventoryItemAction, InventoryItemAction> copies)
        {
            if (action == null || !EditorUtility.IsPersistent(action)) return action;
            if (copies.TryGetValue(action, out InventoryItemAction done)) return done;
            var copy = (InventoryItemAction)ScriptableObject.CreateInstance(action.GetType());
            EditorUtility.CopySerialized(action, copy);
            copies[action] = copy;
            string path = AssetDatabase.GenerateUniqueAssetPath($"{InventoryV3ContentTypes.EnsureFolder(folder)}/{owner} - {action.name}.asset");
            copy.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(copy, path);
            Undo.RegisterCreatedObjectUndo(copy, "Copy item action");
            if (copy is InventoryActionSequence)
            {
                var serialized = new SerializedObject(copy);
                SerializedProperty nested = serialized.FindProperty("actions");
                for (int i = 0; nested != null && i < nested.arraySize; i++)
                {
                    SerializedProperty element = nested.GetArrayElementAtIndex(i);
                    element.objectReferenceValue = CopyAction(element.objectReferenceValue as InventoryItemAction, owner, folder, copies);
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            return copy;
        }

        /// <summary>
        /// Gives a gem or rune its own bag item, named after it: a copy of <paramref name="like"/> when given, else a new
        /// stackable material. Saved in the content folder's Items/Materials and listed like its model (or in the scene's
        /// catalog). Returns what it did, in words.
        /// </summary>
        public static string GiveGemItem(InventorySocketableDefinition gem, InventoryItemDefinition like, InventoryV3CatalogChoice catalogs, string folder = null)
        {
            if (gem == null || !EditorUtility.IsPersistent(gem)) return null;
            folder = InventoryV3ContentTypes.EnsureFolder(folder ?? InventoryV3HelperSettings.instance.ContentFolder + "/Items/Materials");
            string name = InventoryV3ContentTypes.DisplayName(gem);
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{InventoryV3ContentTypes.FileName(name)}.asset");
            var item = ScriptableObject.CreateInstance<InventoryItemDefinition>();
            if (like != null) EditorUtility.CopySerialized(like, item);
            else item.EditorSetData(null, name, string.Empty, null, InventoryItemCategory.Resource, InventoryItemRarity.Common, true, 20, 0.1f, false, true, string.Empty);
            var serialized = new SerializedObject(item);
            InventoryV3ContentAuthoring.RegenerateStableIds(serialized);
            serialized.FindProperty("displayName").stringValue = name;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            item.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(item, path);
            Undo.RegisterCreatedObjectUndo(item, "Create gem item");
            if (catalogs != InventoryV3CatalogChoice.None) AddToCatalogs(item, catalogs == InventoryV3CatalogChoice.LikeSource ? like : null);

            var gemData = new SerializedObject(gem);
            gemData.FindProperty("item").objectReferenceValue = item;
            gemData.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(gem);
            return $"Its bag item, {name}";
        }

        // -------------------------------------------------------------------------------------------------------------
        // The open scene
        // -------------------------------------------------------------------------------------------------------------

        /// <summary>What <see cref="UseInScene"/> would change for this asset, in words, or empty when nothing in the scene takes it.</summary>
        public static List<string> ScenePlan(Object asset)
        {
            switch (asset)
            {
                case InventoryCurrencyDefinition _:
                    return Wallets().Select(wallet => $"Added to the wallet on {wallet.name}").ToList();
                case InventoryEquipmentSlotDefinition _:
                    return SceneProfiles().Select(profile => $"Added to {profile.name}").ToList();
                default:
                    if (!IsSceneSetting(asset)) return new List<string>();
                    // Grouped by component kind, so thirty inventory slots read as one line.
                    return SceneReferences(asset.GetType())
                        .Where(value => value.Value != asset)
                        .GroupBy(value => (Kind: value.Key is Component ? value.Key.GetType() : null, Old: value.Value))
                        .Select(group => group.Count() > 1 && group.Key.Kind != null
                            ? $"{Nice(group.Key.Kind)} on {group.Count()} objects use it instead of {group.Key.Old.name}"
                            : $"{Describe(group.First().Key)} uses it instead of {group.Key.Old.name}")
                        .ToList();
            }
        }

        /// <summary>
        /// Puts a new asset to work in the open scene: a currency into its wallets, an equipment slot into its equipment
        /// profiles, and a profile or catalog in place of the one of its kind the scene uses now.
        /// </summary>
        public static void UseInScene(Object asset)
        {
            switch (asset)
            {
                case InventoryCurrencyDefinition currency:
                    foreach (InventoryCurrencyAccount wallet in Wallets()) AddToList(wallet, "currencies", currency);
                    return;
                case InventoryEquipmentSlotDefinition slot:
                    foreach (InventoryEquipmentProfile profile in SceneProfiles()) AddToList(profile, "slots", slot);
                    return;
            }
            if (!IsSceneSetting(asset)) return;
            foreach (KeyValuePair<Object, Object> use in SceneReferences(asset.GetType()).Where(value => value.Value != asset).ToList())
            {
                var serialized = new SerializedObject(use.Key);
                SerializedProperty property = serialized.GetIterator();
                Undo.RecordObject(use.Key, "Use " + asset.name);
                while (property.NextVisible(true))
                    if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue != null &&
                        property.objectReferenceValue.GetType() == asset.GetType() && !property.propertyPath.Contains(".Array."))
                        property.objectReferenceValue = asset;
                serialized.ApplyModifiedProperties();
                MarkChanged(use.Key);
            }
        }

        /// <summary>Profiles, catalogs and styles: one of each kind is in use, so a new one replaces the scene's.</summary>
        private static bool IsSceneSetting(Object asset) =>
            asset is InventoryEquipmentProfile || asset is InventoryCapacityProfile || asset is InventorySellValueProfile ||
            asset is InventoryRepairProfile || asset is InventorySalvageProfile || asset is InventoryEnhancementProfile ||
            asset is InventoryNotificationStyles || asset is InventoryItemCatalog || asset is InventoryRecipeCatalog ||
            asset is InventoryModificationCatalog || asset is InventoryStatusEffectCatalog || asset is MalbersSuperItemCatalog;

        /// <summary>
        /// Single references (not list entries) of this type held by the open scene's components, and by the catalogs those
        /// components use (the enhancement profile lives on the modification catalog). Key: the holder; value: what it holds.
        /// </summary>
        private static List<KeyValuePair<Object, Object>> SceneReferences(Type type)
        {
            var result = new List<KeyValuePair<Object, Object>>();
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return result;
            var holders = new List<Object>();
            foreach (GameObject root in scene.GetRootGameObjects())
                holders.AddRange(root.GetComponentsInChildren<MonoBehaviour>(true).Where(value => value != null && IsInventoryType(value.GetType())));
            foreach (Object catalog in holders.SelectMany(Referenced).OfType<InventoryModificationCatalog>().Distinct().ToList()) holders.Add(catalog);
            foreach (Object holder in holders)
                foreach (Object value in Referenced(holder))
                    if (value.GetType() == type && result.All(pair => pair.Key != holder)) result.Add(new KeyValuePair<Object, Object>(holder, value));
            return result;
        }

        private static IEnumerable<Object> Referenced(Object holder)
        {
            SerializedProperty property = new SerializedObject(holder).GetIterator();
            while (property.NextVisible(true))
                if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue != null && !property.propertyPath.Contains(".Array."))
                    yield return property.objectReferenceValue;
        }

        private static bool IsInventoryType(Type type) => type.Namespace != null && type.Namespace.StartsWith("MalbersAnimations.InventorySystem.V3", StringComparison.Ordinal);

        private static List<InventoryCurrencyAccount> Wallets()
        {
            Scene scene = SceneManager.GetActiveScene();
            return scene.IsValid() && scene.isLoaded ? InventoryV3HelperStatus.FindInScene<InventoryCurrencyAccount>(scene).ToList() : new List<InventoryCurrencyAccount>();
        }

        private static List<InventoryEquipmentProfile> SceneProfiles() =>
            SceneReferences(typeof(InventoryEquipmentProfile)).Select(value => value.Value).OfType<InventoryEquipmentProfile>().Distinct().ToList();

        private static string Describe(Object holder) => holder is Component component ? $"{Nice(component.GetType())} on {component.name}" : holder.name;

        private static string Nice(Type type) => ObjectNames.NicifyVariableName(type.Name.Replace("Inventory", string.Empty));

        private static void AddToList(Object owner, string listName, Object value)
        {
            var serialized = new SerializedObject(owner);
            SerializedProperty list = serialized.FindProperty(listName);
            if (list == null) return;
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == value) return;
            Undo.RecordObject(owner, "Add " + value.name);
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = value;
            serialized.ApplyModifiedProperties();
            MarkChanged(owner);
        }

        private static void RemoveFromList(Object owner, string listName, Object value)
        {
            var serialized = new SerializedObject(owner);
            SerializedProperty list = serialized.FindProperty(listName);
            bool changed = false;
            for (int i = list != null ? list.arraySize - 1 : -1; i >= 0; i--)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue != value) continue;
                if (!changed) Undo.RecordObject(owner, "Remove " + value.name);
                list.GetArrayElementAtIndex(i).objectReferenceValue = null;
                list.DeleteArrayElementAtIndex(i);
                changed = true;
            }
            if (!changed) return;
            serialized.ApplyModifiedProperties();
            MarkChanged(owner);
        }

        private static void MarkChanged(Object target)
        {
            EditorUtility.SetDirty(target);
            if (target is Component component) EditorSceneManager.MarkSceneDirty(component.gameObject.scene);
        }
    }
}
