using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Upgrades a player's Inventory V2 save the first time they play a V3 build. When there is no V3 save yet and a V2
    /// save exists, it imports the bag, equipped items, hotbar, wallet, learned recipes and chests into this scene,
    /// saves, and keeps the V2 file renamed as a backup. It never runs again once a V3 save exists. Items must have been
    /// converted with the V2 Migration tool (or have the same names as in V2).
    /// </summary>
    [DefaultExecutionOrder(700)]
    [DisallowMultipleComponent]
    [AddComponentMenu("Malbers/Inventory V3/Inventory V2 Save Importer")]
    public sealed class InventoryV2SaveImporter : MonoBehaviour
    {
        [Serializable]
        public sealed class ChestLink
        {
            [Tooltip("The chest's name in Inventory V2 (its inventory name).")]
            public string v2ChestName;
            [Tooltip("The V3 chest in this scene that receives its items.")]
            public InventoryChest chest;
        }

        [SerializeField] private InventoryPersistenceCoordinator coordinator;
        [Tooltip("Items to map V2 items onto. Empty uses the inventory's item catalog.")]
        [SerializeField] private InventoryItemCatalog itemCatalog;
        [Tooltip("Recipes to map V2 learned recipes onto, by name. Empty uses the recipe book's catalog.")]
        [SerializeField] private InventoryRecipeCatalog recipeCatalog;
        [Tooltip("The player's currency account. Empty finds the one the inventory uses.")]
        [SerializeField] private InventoryCurrencyAccount playerAccount;
        [Tooltip("V2 chests and the V3 chests they go into. A V2 chest not listed goes into the V3 chest whose ID is \"v2-chest-\" plus its name.")]
        [SerializeField] private List<ChestLink> chests = new List<ChestLink>();
        [Tooltip("V2's save file, relative to Application.persistentDataPath (V2's default is /playerInventories.json).")]
        [SerializeField] private string v2SavePath = InventoryV2SaveReader.DefaultRelativePath;
        [Tooltip("Only needed if your project changed the AES key in V2's JSONDataService.cs.")]
        [SerializeField] private string encryptionKey = InventoryV2SaveReader.DefaultKey;
        [SerializeField] private string encryptionIV = InventoryV2SaveReader.DefaultIV;
        [SerializeField] private UnityEvent<string> onImported = new UnityEvent<string>();
        [SerializeField] private UnityEvent<string> onFailed = new UnityEvent<string>();

        /// <summary>The last import's details, or null before an import ran.</summary>
        public InventoryV2ImportReport LastReport { get; private set; }
        /// <summary>V2 saved under Application.persistentDataPath; this follows V3's storage scope, which is the same path in a game.</summary>
        public string V2SaveFullPath => InventoryStorageEnvironment.PersistentRoot + v2SavePath;

        private IEnumerator Start()
        {
            // One frame, so the coordinator has loaded any V3 save and the player's inventory exists.
            yield return null;
            TryImport();
        }

        /// <summary>Imports the V2 save if there is one and no V3 save yet. True when something was imported.</summary>
        public bool TryImport()
        {
            if (coordinator == null) coordinator = Find<InventoryPersistenceCoordinator>(gameObject);
            if (coordinator == null || coordinator.SaveExists || !File.Exists(V2SaveFullPath)) return false;

            if (!InventoryV2SaveReader.TryRead(File.ReadAllBytes(V2SaveFullPath), out InventoryV2SaveRoot v2, out string error, encryptionKey, encryptionIV))
                return Fail(error);

            InventoryWorldSnapshot snapshot = coordinator.PreviewSnapshot();
            if (snapshot == null) return Fail("The player's inventory isn't ready, so the V2 save was not imported.");

            InventoryV2ImportMapping mapping = BuildMapping();
            if (mapping.Items == null) return Fail("No item catalog was found to map V2 items onto.");

            LastReport = InventoryV2SaveConverter.Apply(v2, snapshot, mapping);
            InventoryPersistenceResult result = coordinator.ApplyImportedSnapshot(snapshot);
            if (!result.Succeeded) return Fail("The imported V2 save did not load: " + result.Message);

            string backup = V2SaveFullPath + ".imported-to-v3";
            if (File.Exists(backup)) backup += "-" + DateTime.UtcNow.Ticks;
            File.Move(V2SaveFullPath, backup);
            LastReport.Info("The V2 save was kept as " + backup);
            Debug.Log("[Inventory V3] Imported the Inventory V2 save.\n" + LastReport, this);
            onImported.Invoke(LastReport.ToString());
            return true;
        }

        private InventoryV2ImportMapping BuildMapping()
        {
            InventoryV3Controller inventory = Find<InventoryV3Controller>(coordinator.gameObject);
            InventoryFeatureShowcaseController features = Find<InventoryFeatureShowcaseController>(coordinator.gameObject);
            InventoryCurrencyAccount account = playerAccount != null ? playerAccount : features != null ? features.CurrencyAccount : null;
            InventoryRecipeCatalog recipes = recipeCatalog != null ? recipeCatalog : features != null ? features.RecipeCatalog : null;
            var links = chests.Where(link => link != null && link.chest != null && !string.IsNullOrWhiteSpace(link.v2ChestName))
                .ToDictionary(link => link.v2ChestName.Trim(), link => link.chest.ChestId, StringComparer.OrdinalIgnoreCase);

            return new InventoryV2ImportMapping
            {
                Items = itemCatalog != null ? itemCatalog : inventory != null ? inventory.Catalog : null,
                Recipes = recipes != null ? recipes.Recipes : Array.Empty<InventoryRecipeDefinition>(),
                Currencies = account != null ? account.Currencies : Array.Empty<InventoryCurrencyDefinition>(),
                PlayerAccountId = account != null ? account.AccountId : null,
                ChestIdFor = name => name != null && links.TryGetValue(name.Trim(), out string id) ? id : InventoryV2SaveConverter.DefaultChestId(name)
            };
        }

        // Unity objects must not use ??: a missing component can be a "fake null" in the editor.
        private static T Find<T>(GameObject near) where T : Component
        {
            T found = near.GetComponentInParent<T>();
            return found != null ? found : FindAnyObjectByType<T>();
        }

        private bool Fail(string message)
        {
            if (LastReport == null) LastReport = new InventoryV2ImportReport();
            LastReport.Warn(message);
            Debug.LogWarning("[Inventory V3] " + message + " The V2 save was left unchanged.", this);
            onFailed.Invoke(message);
            return false;
        }

#if UNITY_EDITOR
        public void EditorConfigure(InventoryPersistenceCoordinator persistence) => coordinator = persistence;
#endif
    }
}
