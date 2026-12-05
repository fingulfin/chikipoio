using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    public sealed class InventoryFeatureSaveService
    {
        public const int CurrentSchemaVersion = 1;

        private readonly string savePath;

        public InventoryFeatureSaveService(string savePath)
        {
            this.savePath = savePath ?? throw new ArgumentNullException(nameof(savePath));
        }

        public string SavePath => savePath;

        public InventoryPersistenceResult Save(
            InventoryContainer chest,
            InventoryCurrencyWallet wallet,
            InventoryRecipeBook recipeBook,
            InventoryLootCollection loot)
        {
            if (chest == null || wallet == null || recipeBook == null || loot == null)
            {
                return new InventoryPersistenceResult(false, "All feature state is required.");
            }

            try
            {
                string json = JsonUtility.ToJson(CreateData(chest, wallet, recipeBook, loot), true);
                AtomicJsonFile.WriteAllText(savePath, json);
                return new InventoryPersistenceResult(true, savePath);
            }
            catch (Exception exception)
            {
                return new InventoryPersistenceResult(false, $"Could not save feature state: {exception.Message}");
            }
        }

        public InventoryPersistenceResult Load(
            InventoryContainer chest,
            InventoryCurrencyWallet wallet,
            InventoryRecipeBook recipeBook,
            InventoryLootCollection loot,
            InventoryItemCatalog itemCatalog,
            InventoryRecipeCatalog recipeCatalog)
        {
            if (!File.Exists(savePath))
            {
                return new InventoryPersistenceResult(false, "No V3 feature save exists yet.");
            }

            try
            {
                return TryApplyJson(
                    File.ReadAllText(savePath), chest, wallet, recipeBook, loot, itemCatalog, recipeCatalog);
            }
            catch (Exception exception)
            {
                return new InventoryPersistenceResult(false, $"Could not load feature state: {exception.Message}");
            }
        }

        public static InventoryFeatureSaveData CreateData(
            InventoryContainer chest,
            InventoryCurrencyWallet wallet,
            InventoryRecipeBook recipeBook,
            InventoryLootCollection loot)
        {
            var data = new InventoryFeatureSaveData
            {
                schemaVersion = CurrentSchemaVersion,
                chest = InventorySaveService.CreateData(chest, "inventory-v3-demo-chest"),
                learnedRecipeIds = recipeBook.Capture().OrderBy(id => id, StringComparer.Ordinal).ToList()
            };

            foreach (InventoryCurrencyBalance balance in wallet.Capture())
            {
                data.wallet.Add(new InventoryCurrencySaveData
                {
                    currency = (int)balance.Currency,
                    amount = balance.Amount
                });
            }

            foreach (InventoryLootSnapshot snapshot in loot.Capture())
            {
                data.loot.Add(InventoryLootSaveConversion.ToSave(snapshot));
            }

            return data;
        }

        public static InventoryPersistenceResult TryApplyJson(
            string json,
            InventoryContainer chest,
            InventoryCurrencyWallet wallet,
            InventoryRecipeBook recipeBook,
            InventoryLootCollection loot,
            InventoryItemCatalog itemCatalog,
            InventoryRecipeCatalog recipeCatalog)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return new InventoryPersistenceResult(false, "Feature save data is empty.");
            }

            InventoryFeatureSaveData data;
            try
            {
                data = JsonUtility.FromJson<InventoryFeatureSaveData>(json);
            }
            catch (Exception exception)
            {
                return new InventoryPersistenceResult(false, $"Feature save data is not valid JSON: {exception.Message}");
            }

            if (data == null || data.schemaVersion != CurrentSchemaVersion || data.chest == null)
            {
                return new InventoryPersistenceResult(false, "Feature save schema is missing or unsupported.");
            }

            var workingChest = new InventoryContainer(chest.Capacity);
            InventoryPersistenceResult chestResult = InventorySaveService.TryApplyJson(
                JsonUtility.ToJson(data.chest), workingChest, itemCatalog);
            if (!chestResult.Succeeded)
            {
                return chestResult;
            }

            var balances = new List<InventoryCurrencyBalance>();
            foreach (InventoryCurrencySaveData saved in data.wallet ?? new List<InventoryCurrencySaveData>())
            {
                if (saved == null || !Enum.IsDefined(typeof(InventoryCurrency), saved.currency))
                {
                    return new InventoryPersistenceResult(false, "Feature save contains invalid wallet data.");
                }

                balances.Add(new InventoryCurrencyBalance((InventoryCurrency)saved.currency, saved.amount));
            }

            var workingWallet = new InventoryCurrencyWallet();
            if (!workingWallet.TryRestore(balances, out string walletError))
            {
                return new InventoryPersistenceResult(false, walletError);
            }

            var workingBook = new InventoryRecipeBook();
            if (!workingBook.TryRestore(data.learnedRecipeIds, recipeCatalog, out string recipeError))
            {
                return new InventoryPersistenceResult(false, recipeError);
            }

            var lootSnapshots = new List<InventoryLootSnapshot>();
            foreach (InventoryLootSaveData saved in data.loot ?? new List<InventoryLootSaveData>())
            {
                if (saved == null || !Enum.IsDefined(typeof(InventoryLootEntryKind), saved.kind) ||
                    !Enum.IsDefined(typeof(InventoryCurrency), saved.currency))
                {
                    return new InventoryPersistenceResult(false, "Feature save contains invalid loot data.");
                }

                lootSnapshots.Add(InventoryLootSaveConversion.FromSave(saved));
            }

            var workingLoot = new InventoryLootCollection();
            if (!workingLoot.TryRestore(lootSnapshots, itemCatalog, out string lootError))
            {
                return new InventoryPersistenceResult(false, lootError);
            }

            chest.TryRestore(workingChest.Capture(), out _);
            wallet.TryRestore(workingWallet.Capture(), out _);
            recipeBook.TryRestore(workingBook.Capture(), recipeCatalog, out _);
            recipeBook.LearnDefaults(recipeCatalog);
            loot.TryRestore(workingLoot.Capture(), itemCatalog, out _);
            return new InventoryPersistenceResult(true, "Feature state loaded.");
        }
    }
}
