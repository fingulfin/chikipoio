using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    // ---------------------------------------------------------------------------------------------------------------
    // Inventory V2's save file (playerInventories.json), as V2's JSONDataService writes it. Only the fields the import
    // uses are declared; JsonUtility ignores the rest. V2's code is not needed to read it.
    // ---------------------------------------------------------------------------------------------------------------

    [Serializable]
    public sealed class InventoryV2SaveRoot
    {
        public List<InventoryV2SavedInventory> inventoryData = new List<InventoryV2SavedInventory>();
        public List<InventoryV2SavedRecipe> LearnedRecipeList = new List<InventoryV2SavedRecipe>();
        public List<InventoryV2SavedInventory> chestInventoryData = new List<InventoryV2SavedInventory>();
        public List<InventoryV2SavedShop> shopData = new List<InventoryV2SavedShop>();
        public List<InventoryV2SavedHotbarSlot> hotbarSlots = new List<InventoryV2SavedHotbarSlot>();
        public InventoryV2SavedWallet wallet = new InventoryV2SavedWallet();
    }

    [Serializable]
    public sealed class InventoryV2SavedInventory
    {
        public string inventoryName;
        public InventoryV2SavedInventoryData inventoryData = new InventoryV2SavedInventoryData();
        public List<InventoryV2SavedSlot> slotList = new List<InventoryV2SavedSlot>();
    }

    [Serializable]
    public sealed class InventoryV2SavedInventoryData
    {
        public List<InventoryV2SavedItemInstance> itemList = new List<InventoryV2SavedItemInstance>();
        // V2 kept quantities in a list parallel to itemList.
        public List<int> quantityList = new List<int>();
    }

    [Serializable]
    public sealed class InventoryV2SavedItemInstance
    {
        public InventoryV2SavedItem item;
        public int UniqueInstanceID;
        public float Durability;
    }

    [Serializable]
    public sealed class InventoryV2SavedItem
    {
        public int ID;
        public string itemName;
    }

    [Serializable]
    public sealed class InventoryV2SavedSlot
    {
        public string inventoryName;
        public bool equippedSlot;
        public int SlotID;
    }

    [Serializable]
    public sealed class InventoryV2SavedHotbarSlot
    {
        public bool HasItem;
        public bool isEquipped;
        public InventoryV2SavedSlot linkedInventorySlot;
        public int SlotID;
    }

    [Serializable]
    public sealed class InventoryV2SavedRecipe
    {
        public string RecipeName;
    }

    [Serializable]
    public sealed class InventoryV2SavedShop
    {
        public int ID;
        public string shopName;
    }

    [Serializable]
    public sealed class InventoryV2SavedWallet
    {
        public List<InventoryV2SavedCurrency> Currencies = new List<InventoryV2SavedCurrency>();
    }

    [Serializable]
    public sealed class InventoryV2SavedCurrency
    {
        public string Name;
        public int CurrentAmount;
    }

    /// <summary>Reads Inventory V2 save files, plain or encrypted, without V2's code.</summary>
    public static class InventoryV2SaveReader
    {
        /// <summary>V2's default save file, relative to Application.persistentDataPath.</summary>
        public const string DefaultRelativePath = "/playerInventories.json";

        // Inventory V2 shipped this AES-256 key and IV in JSONDataService.cs. Projects that replaced them must enter
        // their own on the importer.
        public const string DefaultKey = "p9yAe48+ul4muZtGww6V/1DeE0J/wTt2p3iBrWM2Ssk=";
        public const string DefaultIV = "nmT4KnFsYKJe3hq/XFwncw==";

        /// <summary>True when the bytes are plain JSON rather than V2's encrypted format.</summary>
        public static bool IsPlainJson(byte[] bytes)
        {
            if (bytes == null) return false;
            int start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
            for (int i = start; i < bytes.Length; i++)
            {
                byte value = bytes[i];
                if (value == ' ' || value == '\t' || value == '\r' || value == '\n') continue;
                return value == '{';
            }
            return false;
        }

        public static bool TryRead(byte[] bytes, out InventoryV2SaveRoot save, out string error, string key = DefaultKey, string iv = DefaultIV)
        {
            save = null;
            error = null;
            if (bytes == null || bytes.Length == 0) { error = "The V2 save file is empty."; return false; }

            string json;
            try
            {
                json = IsPlainJson(bytes) ? Encoding.UTF8.GetString(bytes).TrimStart('﻿') : Decrypt(bytes, key, iv);
            }
            catch (Exception exception)
            {
                error = "The V2 save is encrypted and could not be decrypted with this key and IV (" + exception.Message + "). " +
                        "If your project changed the key in V2's JSONDataService.cs, enter that key and IV.";
                return false;
            }

            try
            {
                save = JsonUtility.FromJson<InventoryV2SaveRoot>(json);
            }
            catch (Exception exception)
            {
                error = "The V2 save is not valid JSON: " + exception.Message;
                return false;
            }

            if (save == null) { error = "The V2 save has no data."; return false; }
            return true;
        }

        public static string Decrypt(byte[] bytes, string key, string iv)
        {
            using Aes aes = Aes.Create();
            aes.Key = Convert.FromBase64String(key);
            aes.IV = Convert.FromBase64String(iv);
            using ICryptoTransform decryptor = aes.CreateDecryptor(aes.Key, aes.IV);
            using var input = new MemoryStream(bytes);
            using var crypto = new CryptoStream(input, decryptor, CryptoStreamMode.Read);
            using var reader = new StreamReader(crypto, Encoding.ASCII);
            return reader.ReadToEnd();
        }

        /// <summary>Encrypts the way V2 did. Used by tests to build encrypted fixtures.</summary>
        public static byte[] Encrypt(string json, string key = DefaultKey, string iv = DefaultIV)
        {
            using Aes aes = Aes.Create();
            aes.Key = Convert.FromBase64String(key);
            aes.IV = Convert.FromBase64String(iv);
            using ICryptoTransform encryptor = aes.CreateEncryptor();
            using var output = new MemoryStream();
            using (var crypto = new CryptoStream(output, encryptor, CryptoStreamMode.Write))
            {
                byte[] data = Encoding.ASCII.GetBytes(json);
                crypto.Write(data, 0, data.Length);
            }
            return output.ToArray();
        }
    }

    /// <summary>What the import maps V2 names and IDs onto.</summary>
    public sealed class InventoryV2ImportMapping
    {
        /// <summary>Items converted by the V2 Migration tool have the ID "v2.item.{V2 ID}"; other items match by name.</summary>
        public InventoryItemCatalog Items;
        public IReadOnlyList<InventoryRecipeDefinition> Recipes = Array.Empty<InventoryRecipeDefinition>();
        public IReadOnlyList<InventoryCurrencyDefinition> Currencies = Array.Empty<InventoryCurrencyDefinition>();
        /// <summary>The player's currency account. Empty uses the first account in the snapshot.</summary>
        public string PlayerAccountId;
        /// <summary>The V3 chest ID a V2 chest's name maps to. Null uses <see cref="InventoryV2SaveConverter.DefaultChestId"/>.</summary>
        public Func<string, string> ChestIdFor;
    }

    /// <summary>What an import did, line by line, plus totals.</summary>
    public sealed class InventoryV2ImportReport
    {
        public readonly List<string> Lines = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public int Stacks;
        public int Chests;
        public int Currencies;
        public int Recipes;
        public int HotbarBindings;
        public int Equipped;

        public void Info(string line) => Lines.Add(line);

        public void Warn(string line)
        {
            Warnings.Add(line);
            Lines.Add("WARN " + line);
        }

        public override string ToString() => string.Join("\n", Lines);
    }

    /// <summary>
    /// Writes an Inventory V2 save into a V3 world snapshot. The snapshot should come from the scene the player will
    /// play in (InventoryPersistenceCoordinator.PreviewSnapshot), so it already has the right capacity, hotbar size,
    /// chests and accounts; only their contents are replaced. Covers the bag (all V2 inventories merged), equipped
    /// items, hotbar, wallet, learned recipes and chests. V2 shop stock is not imported: vendors keep their V3 stock.
    /// </summary>
    public static class InventoryV2SaveConverter
    {
        public const string MigratedItemIdPrefix = "v2.item.";

        public static string DefaultChestId(string v2Name) =>
            "v2-chest-" + new string((v2Name ?? string.Empty).Trim().ToLowerInvariant()
                .Select(character => char.IsLetterOrDigit(character) ? character : '-').ToArray()).Trim('-');

        public static InventoryV2ImportReport Apply(InventoryV2SaveRoot v2, InventoryWorldSnapshot target, InventoryV2ImportMapping mapping)
        {
            if (v2 == null) throw new ArgumentNullException(nameof(v2));
            if (target?.player == null) throw new ArgumentException("The target snapshot has no player inventory.", nameof(target));
            if (mapping?.Items == null) throw new ArgumentException("The mapping needs an item catalog.", nameof(mapping));

            var report = new InventoryV2ImportReport();
            var usedInstanceIds = new HashSet<string>(StringComparer.Ordinal);
            // (V2 inventory name, V2 slot) -> the first V3 slot written from it, for hotbar links.
            var slotMap = new Dictionary<(string, int), InventorySlotSaveData>();

            // Bag: every V2 inventory (General, Weapons, Armour...) goes into the one V3 bag, in order.
            target.player.slots.Clear();
            long order = 0;
            foreach (InventoryV2SavedInventory inventory in v2.inventoryData ?? new List<InventoryV2SavedInventory>())
                WriteContainer(inventory, target.player, mapping, report, usedInstanceIds, slotMap, ref order, "bag");
            report.Info($"Bag: {target.player.slots.Count} stacks from {v2.inventoryData?.Count ?? 0} V2 inventories.");

            ImportEquipment(v2, target, mapping, slotMap, report);
            ImportHotbar(v2, target, slotMap, report);
            ImportChests(v2, target, mapping, report, usedInstanceIds);
            ImportWallet(v2, target, mapping, report);
            ImportRecipes(v2, target, mapping, report);

            if (v2.shopData != null && v2.shopData.Count > 0)
                report.Info($"Shops: {v2.shopData.Count} V2 shops were not imported. Vendors keep their V3 stock.");
            return report;
        }

        public static InventoryItemDefinition ResolveItem(InventoryV2SavedItem item, InventoryItemCatalog catalog)
        {
            if (item == null || catalog == null) return null;
            if (catalog.TryGet(MigratedItemIdPrefix + item.ID, out InventoryItemDefinition definition)) return definition;
            return catalog.Items.FirstOrDefault(value => value != null &&
                string.Equals(value.DisplayName, item.itemName, StringComparison.OrdinalIgnoreCase));
        }

        private static void WriteContainer(InventoryV2SavedInventory source, InventorySaveData target, InventoryV2ImportMapping mapping,
            InventoryV2ImportReport report, HashSet<string> usedInstanceIds, Dictionary<(string, int), InventorySlotSaveData> slotMap,
            ref long order, string label)
        {
            List<InventoryV2SavedItemInstance> items = source?.inventoryData?.itemList;
            List<int> quantities = source?.inventoryData?.quantityList;
            if (items == null) return;

            for (int i = 0; i < items.Count; i++)
            {
                InventoryV2SavedItemInstance saved = items[i];
                int quantity = quantities != null && i < quantities.Count ? quantities[i] : 0;
                if (saved?.item == null || quantity <= 0) continue;

                InventoryItemDefinition definition = ResolveItem(saved.item, mapping.Items);
                if (definition == null)
                {
                    report.Warn($"{label}: V2 item '{saved.item.itemName}' (ID {saved.item.ID}) has no V3 item. Convert it with the V2 Migration tool first.");
                    continue;
                }

                int remaining = quantity;
                bool first = true;
                while (remaining > 0)
                {
                    if (target.slots.Count >= target.capacity)
                    {
                        report.Warn($"{label}: full ({target.capacity} slots). {remaining} × {definition.DisplayName} did not fit.");
                        return;
                    }

                    int amount = Mathf.Min(remaining, definition.StackLimit);
                    var slot = new InventorySlotSaveData
                    {
                        slotIndex = target.slots.Count,
                        itemId = definition.ItemId,
                        quantity = amount,
                        acquiredOrder = ++order,
                        instanceId = definition.Stackable ? string.Empty : UniqueInstanceId(saved.UniqueInstanceID, usedInstanceIds),
                        durability = Durability(definition, saved.Durability, report)
                    };
                    target.slots.Add(slot);
                    if (first && source.inventoryName != null) slotMap[(source.inventoryName, i)] = slot;
                    first = false;
                    remaining -= amount;
                    report.Stacks++;
                }
            }
        }

        private static int Durability(InventoryItemDefinition definition, float saved, InventoryV2ImportReport report)
        {
            if (!definition.UsesDurability) return 0;
            int value = Mathf.RoundToInt(saved);
            if (value > 0) return Mathf.Min(value, definition.MaxDurability);
            report.Info($"{definition.DisplayName}: V2 saved no durability, so it starts at full ({definition.MaxDurability}).");
            return definition.MaxDurability;
        }

        private static string UniqueInstanceId(int v2Id, HashSet<string> used)
        {
            string id = v2Id > 0 ? "v2-" + v2Id : Guid.NewGuid().ToString("N");
            while (!used.Add(id)) id = Guid.NewGuid().ToString("N");
            return id;
        }

        private static void ImportEquipment(InventoryV2SaveRoot v2, InventoryWorldSnapshot target, InventoryV2ImportMapping mapping,
            Dictionary<(string, int), InventorySlotSaveData> slotMap, InventoryV2ImportReport report)
        {
            if (target.loadout == null) return;
            target.loadout.equipment.Clear();
            foreach (InventoryV2SavedInventory inventory in v2.inventoryData ?? new List<InventoryV2SavedInventory>())
            foreach (InventoryV2SavedSlot slot in inventory.slotList ?? new List<InventoryV2SavedSlot>())
            {
                if (slot == null || !slot.equippedSlot) continue;
                if (!slotMap.TryGetValue((inventory.inventoryName, slot.SlotID), out InventorySlotSaveData bag)) continue;
                mapping.Items.TryGet(bag.itemId, out InventoryItemDefinition definition);
                string slotId = definition?.EquipmentSlotId;
                if (string.IsNullOrWhiteSpace(slotId))
                {
                    report.Warn($"Equipment: {bag.itemId} was equipped in V2 but has no V3 equipment slot, so it stays in the bag.");
                    continue;
                }
                if (target.loadout.equipment.Any(value => value.slotId == slotId))
                {
                    report.Warn($"Equipment: two V2 items use the '{slotId}' slot; only the first is equipped.");
                    continue;
                }
                target.loadout.equipment.Add(new EquipmentSlotSaveData
                {
                    slotId = slotId,
                    slot = (int)definition.EquipmentSlot,
                    itemId = bag.itemId,
                    instanceId = bag.instanceId
                });
                report.Equipped++;
            }
            if (report.Equipped > 0) report.Info($"Equipment: {report.Equipped} items equipped.");
        }

        private static void ImportHotbar(InventoryV2SaveRoot v2, InventoryWorldSnapshot target, Dictionary<(string, int), InventorySlotSaveData> slotMap,
            InventoryV2ImportReport report)
        {
            if (target.loadout == null) return;
            target.loadout.hotbar.Clear();
            List<InventoryV2SavedHotbarSlot> slots = v2.hotbarSlots ?? new List<InventoryV2SavedHotbarSlot>();
            for (int i = 0; i < slots.Count; i++)
            {
                InventoryV2SavedHotbarSlot hotbar = slots[i];
                InventoryV2SavedSlot link = hotbar?.linkedInventorySlot;
                if (hotbar == null || !hotbar.HasItem || link == null) continue;
                if (!slotMap.TryGetValue((link.inventoryName, link.SlotID), out InventorySlotSaveData bag))
                {
                    report.Warn($"Hotbar {i + 1}: its V2 item could not be found, so the slot is left empty.");
                    continue;
                }
                if (i >= target.loadout.hotbarCapacity)
                {
                    report.Warn($"Hotbar {i + 1}: the V3 hotbar has {target.loadout.hotbarCapacity} slots, so {bag.itemId} was not placed.");
                    continue;
                }
                target.loadout.hotbar.Add(new HotbarSlotSaveData { slotIndex = i, itemId = bag.itemId, instanceId = bag.instanceId });
                report.HotbarBindings++;
            }
            if (report.HotbarBindings > 0) report.Info($"Hotbar: {report.HotbarBindings} slots.");
        }

        private static void ImportChests(InventoryV2SaveRoot v2, InventoryWorldSnapshot target, InventoryV2ImportMapping mapping,
            InventoryV2ImportReport report, HashSet<string> usedInstanceIds)
        {
            foreach (InventoryV2SavedInventory chest in v2.chestInventoryData ?? new List<InventoryV2SavedInventory>())
            {
                string id = (mapping.ChestIdFor ?? DefaultChestId)(chest?.inventoryName);
                InventorySaveData destination = target.chests?.FirstOrDefault(value => value != null && value.containerId == id);
                if (destination == null)
                {
                    report.Warn($"Chest '{chest?.inventoryName}': no V3 chest with ID '{id}' in this scene, so its items were not imported.");
                    continue;
                }
                destination.slots.Clear();
                long order = 0;
                WriteContainer(chest, destination, mapping, report, usedInstanceIds, new Dictionary<(string, int), InventorySlotSaveData>(), ref order,
                    $"Chest '{chest.inventoryName}'");
                report.Chests++;
                report.Info($"Chest '{chest.inventoryName}' -> '{id}': {destination.slots.Count} stacks.");
            }
        }

        private static void ImportWallet(InventoryV2SaveRoot v2, InventoryWorldSnapshot target, InventoryV2ImportMapping mapping, InventoryV2ImportReport report)
        {
            List<InventoryV2SavedCurrency> currencies = v2.wallet?.Currencies;
            if (currencies == null || currencies.Count == 0) return;
            InventoryAccountSnapshot account = string.IsNullOrWhiteSpace(mapping.PlayerAccountId)
                ? target.accounts?.FirstOrDefault()
                : target.accounts?.FirstOrDefault(value => value.accountId == mapping.PlayerAccountId);
            if (account == null)
            {
                report.Warn("Wallet: this scene has no V3 currency account, so V2 money was not imported.");
                return;
            }

            foreach (InventoryV2SavedCurrency currency in currencies)
            {
                InventoryCurrencyDefinition definition = mapping.Currencies.FirstOrDefault(value => value != null && Matches(value, currency.Name));
                if (definition == null)
                {
                    report.Warn($"Wallet: V2 currency '{currency.Name}' has no V3 currency with that name.");
                    continue;
                }
                InventoryNamedBalanceSaveData balance = account.balances.FirstOrDefault(value => value.id == definition.CurrencyId);
                if (balance == null)
                {
                    report.Warn($"Wallet: account '{account.accountId}' does not hold {definition.DisplayName}.");
                    continue;
                }
                balance.amount = Math.Max(0, currency.CurrentAmount);
                report.Currencies++;
                report.Info($"Wallet: {definition.DisplayName} = {balance.amount}.");
            }
        }

        private static bool Matches(InventoryCurrencyDefinition definition, string v2Name)
        {
            if (string.IsNullOrWhiteSpace(v2Name)) return false;
            string name = v2Name.Trim();
            string trimmed = name.EndsWith(" Coins", StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - 6) : name;
            return string.Equals(definition.DisplayName, name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(definition.DisplayName, trimmed, StringComparison.OrdinalIgnoreCase)
                || string.Equals(definition.CurrencyId, name, StringComparison.OrdinalIgnoreCase);
        }

        private static void ImportRecipes(InventoryV2SaveRoot v2, InventoryWorldSnapshot target, InventoryV2ImportMapping mapping, InventoryV2ImportReport report)
        {
            foreach (InventoryV2SavedRecipe recipe in v2.LearnedRecipeList ?? new List<InventoryV2SavedRecipe>())
            {
                InventoryRecipeDefinition definition = mapping.Recipes.FirstOrDefault(value => value != null &&
                    string.Equals(value.DisplayName, recipe?.RecipeName, StringComparison.OrdinalIgnoreCase));
                if (definition == null)
                {
                    report.Warn($"Recipes: V2 recipe '{recipe?.RecipeName}' has no V3 recipe with that name.");
                    continue;
                }
                // Learned recipes are only ever added: V3's own starting recipes stay known.
                if (!target.learnedRecipeIds.Contains(definition.RecipeId)) target.learnedRecipeIds.Add(definition.RecipeId);
                report.Recipes++;
            }
            if (report.Recipes > 0) report.Info($"Recipes: {report.Recipes} learned.");
        }
    }
}
