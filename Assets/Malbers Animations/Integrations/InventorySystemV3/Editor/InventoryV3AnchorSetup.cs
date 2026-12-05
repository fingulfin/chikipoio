using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Adds stable <see cref="InventoryUIAnchor"/> IDs to the v1 production UI, in the prefab and the open demo scene.
    /// The map below is the only place that knows v1 hierarchy paths. Safe to run again.
    /// </summary>
    public static class InventoryV3AnchorSetup
    {
        private static readonly string[] FeatureNames =
        {
            "00 Feature Coverage Index", "01 Item Actions and States", "02 Sorting and Stack Split", "03 Chest Storage",
            "04 Shop Purchase", "05 Shop Dialogue", "06 Cooking and Recipes", "07 Loot Popup", "08 Currency Wallet",
            "09 Notifications", "10 Hotbar Item States", "11 Developer Save Load", "12 Sell Mode and Confirmation",
            "13 Pickup and Locked States"
        };

        private static readonly (string mode, string child)[] SortOptions =
        {
            ("name", "Sort Name A-Z"), ("name-descending", "Sort Name Z-A"), ("type", "Sort Item Type"),
            ("rarity", "Sort Rarity"), ("quantity", "Sort Quantity"), ("weight", "Sort Weight"),
            ("newest", "Sort Newest"), ("manual", "Sort Manual")
        };

        /// <summary>v1 canvas-relative paths mapped to anchor IDs.</summary>
        public static Dictionary<string, string> V1Map()
        {
            const string window = "Inventory Window";
            const string grid = window + "/Inventory Grid Panel";
            const string details = window + "/Item Details Panel";
            const string actions = details + "/Primary Action Grid";
            const string features = "V3 Feature Mockups";
            var map = new Dictionary<string, string>
            {
                [window] = InventoryUIIds.InventoryWindow,
                [grid + "/Slot Grid"] = InventoryUIIds.InventoryGrid,
                [details] = InventoryUIIds.InventoryDetails,
                [actions] = InventoryUIIds.InventoryActions,
                [details + "/Controller Action Hint"] = InventoryUIIds.InventoryActionHint,
                [grid + "/Sort Button"] = InventoryUIIds.InventorySort,
                [grid + "/Sort Dropdown Menu"] = InventoryUIIds.InventorySortMenu,
                [window + "/Category Rail"] = InventoryUIIds.InventoryTabs,
                [actions + "/Use Button"] = InventoryUIIds.ActionUse,
                [actions + "/Equip Button"] = InventoryUIIds.ActionEquip,
                [actions + "/Off Hand Button"] = InventoryUIIds.ActionOffHand,
                [actions + "/Unequip Button"] = InventoryUIIds.ActionUnequip,
                [actions + "/Hotbar Button"] = InventoryUIIds.ActionHotbar,
                [actions + "/Split Button"] = InventoryUIIds.ActionSplit,
                [actions + "/Drop Button"] = InventoryUIIds.ActionDrop,
                [actions + "/Delete Button"] = InventoryUIIds.ActionDelete,
                ["Hotbar"] = InventoryUIIds.Hotbar,
                ["Production Interaction Prompt"] = InventoryUIIds.InteractionPrompt,
                ["Production Interaction Prompt/Title"] = InventoryUIIds.InteractionPromptTitle,
                ["Production Interaction Prompt/Description"] = InventoryUIIds.InteractionPromptDescription,
                ["Production Notifications"] = InventoryUIIds.Notifications,
                ["First Time Item Notification"] = InventoryUIIds.FirstTimeItem,
                ["Production Safe Area"] = InventoryUIIds.SafeArea,
                ["Prototype Label"] = InventoryUIIds.PrototypeLauncher,
                [features] = InventoryUIIds.FeatureRoot,
            };
            for (int i = 1; i <= 5; i++) map[window + "/Category Rail/Category " + i] = InventoryUIIds.InventoryTab(i);
            for (int i = 1; i <= 99; i++) map[grid + "/Slot Grid/Slot " + i.ToString("00")] = InventoryUIIds.InventorySlot(i);
            for (int i = 1; i <= 12; i++) map["Hotbar/Hotbar Slot " + i] = InventoryUIIds.HotbarSlot(i);
            foreach ((string mode, string child) in SortOptions) map[grid + "/Sort Dropdown Menu/" + child] = InventoryUIIds.SortOption(mode);

            for (int i = 0; i < FeatureNames.Length; i++)
            {
                string feature = features + "/" + FeatureNames[i];
                map[feature] = InventoryUIIds.Feature(i);
                map[feature + "/Window"] = InventoryUIIds.FeatureWindow(i);
                map[feature + "/Window/Close Button"] = InventoryUIIds.FeatureClose(i);
            }

            string split = features + "/" + FeatureNames[2] + "/Window";
            map[split + "/Stack Split"] = InventoryUIIds.SplitPanel;
            map[split + "/Stack Split/Slider"] = InventoryUIIds.SplitSlider;
            map[split + "/Stack Split/Confirm"] = InventoryUIIds.SplitConfirm;
            map[split + "/Stack Split/Cancel"] = InventoryUIIds.SplitCancel;
            map[split + "/Stack Split/Amount"] = InventoryUIIds.SplitAmount;
            map[split + "/Stack Split/Source/Quantity"] = InventoryUIIds.SplitSourceQuantity;
            map[split + "/Stack Split/Result/Quantity"] = InventoryUIIds.SplitResultQuantity;
            map[split + "/Sort Options"] = InventoryUIIds.SplitSortOptions;

            string chest = features + "/" + FeatureNames[3] + "/Window";
            map[chest + "/Transfer Quantity Slider"] = InventoryUIIds.ChestQuantity;
            for (int i = 1; i <= 24; i++)
            {
                map[chest + "/Player Inventory/Player Slot " + i] = InventoryUIIds.ChestPlayerSlot(i);
                map[chest + "/Chest Inventory/Chest Slot " + i] = InventoryUIIds.ChestSlot(i);
            }

            string shop = features + "/" + FeatureNames[4] + "/Window";
            string[] shopRows = { "Health Potion • 25 Gold", "Iron Sword • 180 Gold", "Hunter Armour • 420 Gold", "Ancient Key • 3 Tokens" };
            for (int i = 0; i < shopRows.Length; i++) map[shop + "/Shop List/" + shopRows[i]] = InventoryUIIds.ShopRow(i + 1);
            string[] payments = { "180 Gold Button", "1,800 Silver Button", "7,200 Bronze Button" };
            for (int i = 0; i < payments.Length; i++) map[shop + "/Purchase Details/" + payments[i]] = InventoryUIIds.ShopPayment(i + 1);
            map[shop + "/Purchase Details/Quantity Slider"] = InventoryUIIds.ShopQuantity;
            map[shop + "/Purchase Details/Buy"] = InventoryUIIds.ShopBuy;
            map[shop + "/Purchase Details/Close"] = InventoryUIIds.ShopClose;
            map[shop + "/Purchase Details/Item Artwork"] = InventoryUIIds.ShopArtwork;

            string dialogue = features + "/" + FeatureNames[5] + "/Window/Dialogue Box";
            map[dialogue] = InventoryUIIds.DialogueBox;
            map[dialogue + "/Buy"] = InventoryUIIds.DialogueBuy;
            map[dialogue + "/Sell"] = InventoryUIIds.DialogueSell;
            map[dialogue + "/Leave"] = InventoryUIIds.DialogueLeave;

            string loot = features + "/" + FeatureNames[7] + "/Window";
            for (int i = 1; i <= 8; i++) map[loot + "/Loot List/Loot Item " + i + "/Take"] = InventoryUIIds.LootTake(i);
            map[loot + "/Loot Actions/TAKE ALL Button"] = InventoryUIIds.LootTakeAll;
            map[loot + "/Loot Actions/DISCARD ALL Button"] = InventoryUIIds.LootDiscardAll;
            map[loot + "/Loot Actions/CLOSE Button"] = InventoryUIIds.LootClose;

            string sell = features + "/" + FeatureNames[12] + "/Window";
            for (int i = 1; i <= 12; i++) map[sell + "/Sell Inventory/Sell Slot " + i] = InventoryUIIds.SellSlot(i);
            map[sell + "/Confirm Sale/Slider"] = InventoryUIIds.SellConfirmSlider;
            map[sell + "/Confirm Sale/Confirm"] = InventoryUIIds.SellConfirm;
            map[sell + "/Confirm Sale/Cancel"] = InventoryUIIds.SellCancel;
            return map;
        }

        [MenuItem("Tools/Malbers Animations/Inventory V3/Maintenance/Apply UI Anchors (v1)")]
        private static void RunFromMenu() => Debug.Log("[Inventory V3] " + ApplyAll());

        public static string ApplyAll()
        {
            string prefab = ApplyToPrefab(InventoryV3StationWindowSetup.PrefabPath);
            GameObject canvas = GameObject.Find("Inventory V3 Canvas");
            string scene = "no 'Inventory V3 Canvas' in the open scene.";
            if (canvas != null)
            {
                int count = Apply(canvas.transform);
                EditorSceneManager.MarkSceneDirty(canvas.scene);
                EditorSceneManager.SaveScene(canvas.scene);
                scene = count + " anchors.";
            }
            return $"UI anchors applied. Prefab: {prefab} Scene: {scene}";
        }

        public static string ApplyToPrefab(string path)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Canvas canvas = root.GetComponentInChildren<Canvas>(true);
                if (canvas == null) return "no canvas.";
                int count = Apply(canvas.transform);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return count + " anchors.";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>Adds or updates anchors for every mapped path that exists under the canvas. Returns how many exist.</summary>
        public static int Apply(Transform canvas)
        {
            int count = 0;
            foreach (KeyValuePair<string, string> entry in V1Map())
            {
                Transform target = canvas.Find(entry.Key);
                if (target == null) continue;
                InventoryUIAnchor anchor = target.GetComponent<InventoryUIAnchor>();
                if (anchor == null) anchor = target.gameObject.AddComponent<InventoryUIAnchor>();
                if (anchor.Id != entry.Value)
                {
                    anchor.SetId(entry.Value);
                    EditorUtility.SetDirty(anchor);
                }
                count++;
            }
            return count;
        }
    }
}
