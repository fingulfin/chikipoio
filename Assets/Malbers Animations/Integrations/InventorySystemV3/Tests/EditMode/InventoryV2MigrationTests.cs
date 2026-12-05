using System.Collections.Generic;
using System.Linq;
using System.Text;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Moving from Inventory V2 must work without V2's code: assets are read as text, saves as JSON.</summary>
    public sealed class InventoryV2MigrationTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created)
                if (value != null) Object.DestroyImmediate(value);
            created.Clear();
        }

        // -------------------------------------------------------------------------------------------------------------
        // Reading V2 assets as text
        // -------------------------------------------------------------------------------------------------------------

        private const string ItemYaml = @"%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_Script: {fileID: 11500000, guid: 8e63ce81d1de48343862dbb33f4fda3d, type: 3}
  m_Name: Apple
  m_EditorClassIdentifier:
  ID: 6
  type: {fileID: 11400000, guid: 4e5a472575f9c9440a7753d5aa08c156, type: 2}
  RecipeToLearn: {fileID: 0}
  itemName: Apple
  description: 'It''s a tasty treat that goes on for quite a long way,
    so Unity folded it'
  BuySellCurrencies:
  - desc: 'Silver Coins - Buy: 50 - Sell: 25'
    CurrencyName: Silver Coins
    BuyValue: 50
    SellValue: 25
  - desc: Gold
    CurrencyName: Gold Coins
    BuyValue: 2
    SellValue: 1
  Stackable: 1
  maxStacks: 99
  UseReaction2:
    reactions:
    - rid: 9045209635447898379
  EquipReaction2:
    reactions: []
";

        private const string LootYaml = @"--- !u!114 &11400000
MonoBehaviour:
  m_Script: {fileID: 11500000, guid: 13d2ad000f48b4b43a7f0cd03d8d69c2, type: 3}
  m_Name: ExampleTable1
  LootTableUniqueID: 1
  lootTable:
    lootEntries:
    - description: 'ID: [2] Item Name: [Baked Apple] -  Amount: [1 ~ 5] - Chance:
        [56%]'
      LootTableID: 2
      item: {fileID: 11400000, guid: e9920b3735c37624597186a4f6dc3132, type: 2}
      ChanceToDrop:
        minValue: 0
        maxValue: 0.56
      minMaxQuantity:
        minValue: 1
        maxValue: 5
    - description: second
      LootTableID: 3
      item: {fileID: 0}
";

        [Test]
        public void AssetReader_ReadsScalarsReferencesListsAndFoldedStrings()
        {
            InventoryV2Asset asset = InventoryV2AssetReader.Parse(ItemYaml);

            Assert.That(asset.ScriptGuid, Is.EqualTo(InventoryV2AssetReader.ItemScriptGuid));
            Assert.That(asset.Name, Is.EqualTo("Apple"));
            Assert.That(asset.Root.Int("ID"), Is.EqualTo(6));
            Assert.That(asset.Root.Bool("Stackable"), Is.True);
            Assert.That(asset.Root.Reference("type").Guid, Is.EqualTo("4e5a472575f9c9440a7753d5aa08c156"));
            Assert.That(asset.Root.Reference("RecipeToLearn").IsSet, Is.False);
            Assert.That(asset.Root.String("description"), Is.EqualTo("It's a tasty treat that goes on for quite a long way, so Unity folded it"));

            List<InventoryV2YamlNode> prices = asset.Root["BuySellCurrencies"].Items;
            Assert.That(prices.Count, Is.EqualTo(2));
            Assert.That(prices[0].Int("BuyValue"), Is.EqualTo(50));
            Assert.That(prices[0].String("desc"), Is.EqualTo("Silver Coins - Buy: 50 - Sell: 25"));
            Assert.That(prices[1].String("CurrencyName"), Is.EqualTo("Gold Coins"));

            Assert.That(asset.Root["UseReaction2"]["reactions"].Items.Count, Is.EqualTo(1));
            Assert.That(asset.Root["EquipReaction2"]["reactions"].Items.Count, Is.Zero);
        }

        [Test]
        public void AssetReader_ReadsNestedLootEntries()
        {
            InventoryV2Asset asset = InventoryV2AssetReader.Parse(LootYaml);
            Assert.That(asset.ScriptGuid, Is.EqualTo(InventoryV2AssetReader.LootTableScriptGuid));

            List<InventoryV2YamlNode> entries = asset.Root["lootTable"]["lootEntries"].Items;
            Assert.That(entries.Count, Is.EqualTo(2));
            Assert.That(entries[0].String("description"), Is.EqualTo("ID: [2] Item Name: [Baked Apple] -  Amount: [1 ~ 5] - Chance: [56%]"));
            Assert.That(entries[0].Reference("item").Guid, Is.EqualTo("e9920b3735c37624597186a4f6dc3132"));
            Assert.That(entries[0]["ChanceToDrop"].Float("maxValue"), Is.EqualTo(0.56f).Within(0.0001f));
            Assert.That(entries[0]["minMaxQuantity"].Int("maxValue"), Is.EqualTo(5));
            Assert.That(entries[1].Reference("item").IsSet, Is.False);
            Assert.That(asset.Root.Int("LootTableUniqueID"), Is.EqualTo(1));
        }

        // -------------------------------------------------------------------------------------------------------------
        // Reading V2 saves
        // -------------------------------------------------------------------------------------------------------------

        private const string SaveJson = @"{
  ""inventoryData"": [
    { ""inventoryName"": ""General"",
      ""inventoryData"": { ""inventoryName"": ""General"",
        ""itemList"": [ { ""item"": { ""ID"": 6, ""itemName"": ""Apple"" }, ""UniqueInstanceID"": 1, ""Durability"": 0.0 },
                        { ""item"": null, ""UniqueInstanceID"": 0, ""Durability"": 0.0 },
                        { ""item"": { ""ID"": 6, ""itemName"": ""Apple"" }, ""UniqueInstanceID"": 2, ""Durability"": 0.0 } ],
        ""quantityList"": [ 150, 0, 9 ] },
      ""slotList"": [] },
    { ""inventoryName"": ""Weapons"",
      ""inventoryData"": { ""inventoryName"": ""Weapons"",
        ""itemList"": [ { ""item"": { ""ID"": 4, ""itemName"": ""Basic Sword"" }, ""UniqueInstanceID"": 42, ""Durability"": 0.0 },
                        { ""item"": { ""ID"": 77, ""itemName"": ""Unknown Thing"" }, ""UniqueInstanceID"": 43, ""Durability"": 0.0 } ],
        ""quantityList"": [ 1, 1 ] },
      ""slotList"": [ { ""inventoryName"": ""Weapons"", ""equippedSlot"": true, ""linkedHotbarSlot"": null, ""SlotID"": 0 } ] }
  ],
  ""uniqueIdentifierList"": [1, 2, 42],
  ""LearnedRecipeList"": [ { ""RecipeName"": ""Baked Apple"", ""Description"": ""A Baked Apple"" }, { ""RecipeName"": ""Lost Recipe"" } ],
  ""chestInventoryData"": [
    { ""inventoryName"": ""Super Duper Chest"",
      ""inventoryData"": { ""inventoryName"": ""Super Duper Chest"",
        ""itemList"": [ { ""item"": { ""ID"": 6, ""itemName"": ""Apple"" }, ""UniqueInstanceID"": 5, ""Durability"": 0.0 } ],
        ""quantityList"": [ 3 ] },
      ""slotList"": [] },
    { ""inventoryName"": ""Missing Chest"", ""inventoryData"": { ""itemList"": [], ""quantityList"": [] }, ""slotList"": [] }
  ],
  ""shopData"": [ { ""ID"": 1, ""shopName"": ""Item Shop"" } ],
  ""hotbarSlots"": [
    { ""HasItem"": false, ""isEquipped"": false, ""linkedInventorySlot"": null, ""SlotID"": 0 },
    { ""HasItem"": true, ""isEquipped"": false, ""linkedInventorySlot"": { ""inventoryName"": ""General"", ""equippedSlot"": false, ""SlotID"": 2 }, ""SlotID"": 1 }
  ],
  ""wallet"": { ""Currencies"": [ { ""Name"": ""Gold Coins"", ""CurrentAmount"": 1100, ""MaxAmount"": 0 },
                              { ""Name"": ""Gems"", ""CurrentAmount"": 5, ""MaxAmount"": 0 } ] }
}";

        [Test]
        public void SaveReader_ReadsPlainAndEncryptedSaves()
        {
            Assert.That(InventoryV2SaveReader.IsPlainJson(Encoding.UTF8.GetBytes(SaveJson)), Is.True);
            Assert.That(InventoryV2SaveReader.TryRead(Encoding.UTF8.GetBytes(SaveJson), out InventoryV2SaveRoot plain, out string error), Is.True, error);
            Assert.That(plain.inventoryData.Count, Is.EqualTo(2));
            Assert.That(plain.inventoryData[0].inventoryData.quantityList, Is.EqualTo(new[] { 150, 0, 9 }));

            byte[] encrypted = InventoryV2SaveReader.Encrypt(SaveJson);
            Assert.That(InventoryV2SaveReader.IsPlainJson(encrypted), Is.False);
            Assert.That(InventoryV2SaveReader.TryRead(encrypted, out InventoryV2SaveRoot decrypted, out error), Is.True, error);
            Assert.That(decrypted.wallet.Currencies[0].CurrentAmount, Is.EqualTo(1100));
        }

        [Test]
        public void SaveReader_ExplainsAWrongKeyWithoutThrowing()
        {
            byte[] encrypted = InventoryV2SaveReader.Encrypt(SaveJson);
            const string otherKey = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=";
            Assert.That(InventoryV2SaveReader.TryRead(encrypted, out _, out string error, otherKey), Is.False);
            Assert.That(error, Does.Contain("key"));
        }

        // -------------------------------------------------------------------------------------------------------------
        // Converting a V2 save into a V3 snapshot
        // -------------------------------------------------------------------------------------------------------------

        [Test]
        public void Converter_MovesBagEquipmentHotbarChestsWalletAndRecipes()
        {
            var (snapshot, mapping) = Fixture(bagCapacity: 10, hotbarCapacity: 8);
            InventoryV2SaveReader.TryRead(Encoding.UTF8.GetBytes(SaveJson), out InventoryV2SaveRoot v2, out _);

            InventoryV2ImportReport report = InventoryV2SaveConverter.Apply(v2, snapshot, mapping);

            // 150 apples split by the V3 stack limit (99), then 9 more, then the sword. The unknown item is reported.
            List<InventorySlotSaveData> bag = snapshot.player.slots;
            Assert.That(bag.Select(slot => slot.itemId + ":" + slot.quantity),
                Is.EqualTo(new[] { "v2.item.6:99", "v2.item.6:51", "v2.item.6:9", "v2.item.4:1" }));
            Assert.That(bag.Select(slot => slot.slotIndex), Is.EqualTo(new[] { 0, 1, 2, 3 }));
            Assert.That(bag[0].instanceId, Is.Empty, "Stacks carry no instance ID.");
            Assert.That(bag[3].instanceId, Is.EqualTo("v2-42"), "A unique item keeps its V2 identity.");
            Assert.That(report.Warnings.Any(line => line.Contains("Unknown Thing")), Is.True);

            Assert.That(snapshot.loadout.equipment.Single().slotId, Is.EqualTo("main-hand"));
            Assert.That(snapshot.loadout.equipment.Single().instanceId, Is.EqualTo("v2-42"));
            Assert.That(snapshot.loadout.hotbar.Single().slotIndex, Is.EqualTo(1));
            Assert.That(snapshot.loadout.hotbar.Single().itemId, Is.EqualTo("v2.item.6"));

            Assert.That(snapshot.chests[0].slots.Single().quantity, Is.EqualTo(3));
            Assert.That(report.Warnings.Any(line => line.Contains("Missing Chest")), Is.True);

            Assert.That(snapshot.accounts[0].balances.Single(value => value.id == "gold").amount, Is.EqualTo(1100));
            Assert.That(report.Warnings.Any(line => line.Contains("Gems")), Is.True);

            Assert.That(snapshot.learnedRecipeIds, Is.EquivalentTo(new[] { "seed-recipe", "v2.recipe.baked" }), "Recipes are added, never removed.");
            Assert.That(report.Warnings.Any(line => line.Contains("Lost Recipe")), Is.True);
            Assert.That(report.Lines.Any(line => line.Contains("Shops")), Is.True);
        }

        [Test]
        public void Converter_ReportsWhatDoesNotFitInsteadOfDroppingItSilently()
        {
            var (snapshot, mapping) = Fixture(bagCapacity: 2, hotbarCapacity: 1);
            InventoryV2SaveReader.TryRead(Encoding.UTF8.GetBytes(SaveJson), out InventoryV2SaveRoot v2, out _);

            InventoryV2ImportReport report = InventoryV2SaveConverter.Apply(v2, snapshot, mapping);

            Assert.That(snapshot.player.slots.Count, Is.EqualTo(2));
            Assert.That(report.Warnings.Any(line => line.Contains("did not fit")), Is.True);
            Assert.That(report.Warnings.Any(line => line.Contains("Hotbar 2")), Is.True);
        }

        [Test]
        public void Converter_FindsItemsByNameWhenTheyWereNotMigrated()
        {
            InventoryItemDefinition apple = Item("my-own-apple", "Apple", stackable: true);
            InventoryItemCatalog catalog = Catalog(apple);
            Assert.That(InventoryV2SaveConverter.ResolveItem(new InventoryV2SavedItem { ID = 6, itemName = "apple" }, catalog), Is.SameAs(apple));
        }

        [Test]
        public void DefaultChestId_IsStableAndReadable()
        {
            Assert.That(InventoryV2SaveConverter.DefaultChestId("Super Duper Chest"), Is.EqualTo("v2-chest-super-duper-chest"));
        }

        private (InventoryWorldSnapshot, InventoryV2ImportMapping) Fixture(int bagCapacity, int hotbarCapacity)
        {
            InventoryEquipmentSlotDefinition mainHand = Track(ScriptableObject.CreateInstance<InventoryEquipmentSlotDefinition>());
            mainHand.EditorSetData("main-hand", "Main Hand", InventoryEquipmentSlot.MainHand, default, string.Empty, false);
            InventoryItemDefinition apple = Item("v2.item.6", "Apple", stackable: true);
            InventoryItemDefinition sword = Item("v2.item.4", "Basic Sword", stackable: false, slot: mainHand);

            InventoryCurrencyDefinition gold = Track(ScriptableObject.CreateInstance<InventoryCurrencyDefinition>());
            gold.EditorSetData("gold", "Gold", null, 0, 1f);
            InventoryRecipeDefinition baked = Track(ScriptableObject.CreateInstance<InventoryRecipeDefinition>());
            baked.EditorSetData("v2.recipe.baked", "Baked Apple", string.Empty, null, apple, null, 1, new List<InventoryRecipeIngredient>(), 1f, false);

            var snapshot = new InventoryWorldSnapshot
            {
                player = new InventorySaveData { containerId = "player", capacity = bagCapacity },
                loadout = new InventoryLoadoutSaveData { hotbarCapacity = hotbarCapacity }
            };
            snapshot.learnedRecipeIds.Add("seed-recipe");
            snapshot.accounts.Add(new InventoryAccountSnapshot { accountId = "player", balances = new List<InventoryNamedBalanceSaveData> { new InventoryNamedBalanceSaveData { id = "gold" } } });
            snapshot.chests.Add(new InventorySaveData { containerId = "v2-chest-super-duper-chest", capacity = 5 });

            return (snapshot, new InventoryV2ImportMapping
            {
                Items = Catalog(apple, sword),
                Recipes = new[] { baked },
                Currencies = new[] { gold },
                PlayerAccountId = "player"
            });
        }

        private InventoryItemDefinition Item(string id, string name, bool stackable, InventoryEquipmentSlotDefinition slot = null)
        {
            InventoryItemDefinition item = Track(ScriptableObject.CreateInstance<InventoryItemDefinition>());
            item.EditorSetData(id, name, string.Empty, null, InventoryItemCategory.General, InventoryItemRarity.Common,
                stackable, 99, 0f, false, true, string.Empty, slotDefinition: slot);
            return item;
        }

        private InventoryItemCatalog Catalog(params InventoryItemDefinition[] items)
        {
            InventoryItemCatalog catalog = Track(ScriptableObject.CreateInstance<InventoryItemCatalog>());
            catalog.EditorSetItems(items);
            return catalog;
        }

        private T Track<T>(T value) where T : Object
        {
            created.Add(value);
            return value;
        }
    }
}
