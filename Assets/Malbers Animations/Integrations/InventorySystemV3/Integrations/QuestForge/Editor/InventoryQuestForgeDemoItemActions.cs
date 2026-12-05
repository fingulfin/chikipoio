#if MALBERS_QUESTFORGE
using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.QuestForge;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.QuestForge.Editor
{
    /// <summary>
    /// The QuestForge part of the item actions demo: a Sealed Letter that starts "The Sealed Letter", a small quest that asks
    /// you to use a Whetstone once (the Use item objective). Called by Apply Demo Item Actions when QuestForge is installed.
    /// QuestForge itself isn't changed. The quest isn't an asset: <see cref="InventoryQuestForgeDemoQuests"/> builds it in
    /// Play Mode, and the letter's action starts it by ID, so the letter and its action open cleanly without QuestForge.
    /// </summary>
    public static class InventoryQuestForgeDemoItemActions
    {
        public const string QuestId = InventoryQuestForgeDemoQuests.SealedLetterQuestId;

        public static string Apply(string itemsFolder, string actionsFolder, InventoryItemDefinition whetstone)
        {
            if (whetstone == null) return null;
            var report = new List<string>();
            string actionPath = actionsFolder + "/Read Sealed Letter.asset";
            var start = AssetDatabase.LoadAssetAtPath<InventoryStartQuestAction>(actionPath);
            if (start == null)
            {
                start = ScriptableObject.CreateInstance<InventoryStartQuestAction>();
                start.EditorSet(QuestId);
                AssetDatabase.CreateAsset(start, actionPath);
                report.Add("the Read Sealed Letter action");
            }
            else if (start.QuestId != QuestId)
            {
                start.EditorSet(QuestId);
                EditorUtility.SetDirty(start);
                report.Add("the Read Sealed Letter action's quest");
            }

            string itemPath = itemsFolder + "/SealedLetter.asset";
            var letter = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(itemPath);
            if (letter == null)
            {
                var source = AssetDatabase.LoadAssetAtPath<InventoryItemDefinition>(itemsFolder + "/BakedAppleRecipe.asset");
                letter = ScriptableObject.CreateInstance<InventoryItemDefinition>();
                letter.EditorSetData("malbers.v3.demo.sealed-letter", "Sealed Letter", "Wax-sealed. Read it to start a quest.", source != null ? source.Icon : null,
                    InventoryItemCategory.Consumable, InventoryItemRarity.Uncommon, true, 5, 0.05f, true, true, string.Empty, InventoryEquipmentSlot.None, true, true, 5, 0);
                letter.EditorSetActions(InventoryItemActionPhase.Use, new InventoryItemAction[] { start });
                AssetDatabase.CreateAsset(letter, itemPath);
                report.Add("Sealed Letter");
            }

            var catalog = AssetDatabase.LoadAssetAtPath<InventoryItemCatalog>(MalbersAnimations.InventorySystem.V3.Editor.InventoryV3PackagePaths.Combine("Data/InventoryV3DemoCatalog.asset"));
            if (catalog != null && !catalog.Items.Contains(letter))
            {
                catalog.EditorSetItems(catalog.Items.Append(letter).ToList());
                EditorUtility.SetDirty(catalog);
            }
            var trader = AssetDatabase.LoadAssetAtPath<InventoryVendorDefinition>(MalbersAnimations.InventorySystem.V3.Editor.InventoryV3PackagePaths.Combine("Data/Vendors/SupplyTrader.asset"));
            var gold = AssetDatabase.LoadAssetAtPath<InventoryCurrencyDefinition>(MalbersAnimations.InventorySystem.V3.Editor.InventoryV3PackagePaths.Combine("Data/Currencies/Gold.asset"));
            if (trader != null && gold != null && trader.Stock.All(entry => entry.Item != letter))
            {
                trader.EditorSetData(trader.VendorId, trader.DisplayName, trader.Stock.Append(new InventoryVendorEntryDefinition(letter, 3,
                    InventoryCurrencyRequirementMode.Any, new[] { new InventoryCurrencyPrice(gold, 5) })).ToList());
                EditorUtility.SetDirty(trader);
            }

            return report.Count == 0 ? null : string.Join(", ", report);
        }
    }
}
#endif
