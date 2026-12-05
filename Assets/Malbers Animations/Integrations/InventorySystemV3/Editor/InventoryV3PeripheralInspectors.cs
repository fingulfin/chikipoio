using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.InventorySystem.V3.Malbers;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    [CustomEditor(typeof(InventoryChest)), CanEditMultipleObjects]
    public sealed class InventoryChestEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Events" };

        protected override string Description => "Stores items in the world, saved with its scene";
        protected override string[] Tabs => tabs;
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PeripheralValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            if (tab == 1) { Group(() => Fields("onOpened", "onClosed")); return; }

            Group(() => Fields("capacity", "catalog", "coordinator", "requiredKey"));
            Group(() => Field("startingItems"));
            Group(() => Fields("useCoordinatedPersistence", "loadOnAwake"));
            if (Foldout("chestId", "Advanced")) Group(() => StableId("chestId", "Chest ID"));
        }
    }

    [CustomEditor(typeof(InventoryChestCoordinator)), CanEditMultipleObjects]
    public sealed class InventoryChestCoordinatorEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Events" };

        protected override string Description => "Moves items between the player and an open chest";
        protected override string[] Tabs => tabs;
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PeripheralValidationService.Validate(value);
        protected override bool HasRuntime => true;

        protected override void DrawTab(int tab)
        {
            if (tab == 1) { Group(() => Fields("onChestOpened", "onChestClosed")); return; }
            Group(() =>
            {
                Fields("playerInventory", "featureShowcase");
                AutoField("transferQuantitySlider", "found in the chest window at runtime");
            });
        }

        protected override void DrawRuntime()
        {
            InventoryChest chest = ((InventoryChestCoordinator)target).ActiveChest;
            Readout("Open chest", chest != null ? chest.name : "none");
        }
    }

    [CustomEditor(typeof(InventoryVendor)), CanEditMultipleObjects]
    public sealed class InventoryVendorEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Selling", "Events" };

        protected override string Description => "Sells, buys back and restocks items for the player";
        protected override string[] Tabs => tabs;
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PeripheralValidationService.Validate(value);
        protected override bool HasRuntime => true;

        protected override void DrawTab(int tab)
        {
            switch (tab)
            {
                case 1: DrawSelling(); break;
                case 2: Group(() => Fields("onOpened", "onClosed", "onPurchased", "onSold", "onBoughtBack", "onRestocked")); break;
                default: DrawGeneral(); break;
            }
        }

        private void DrawGeneral()
        {
            Group(() => Fields("definition", "playerInventory", "playerCurrencyAccount", "currencies", "defaultSellCurrency"));
            Group(() => Fields("featureShowcase", "cameraHook"));
            Group(() => Field("useCoordinatedPersistence"));
#if MALBERS_QUESTFORGE
            if (Single && ((InventoryVendor)target).GetComponent<IInventoryVendorStandingSource>() == null)
                Info("QuestForge is installed: right-click this component's header and choose Add QuestForge Reputation " +
                     "for prices by standing, refusal, and locked stock.");
#endif
        }

        private void DrawSelling()
        {
            Group(() => Fields("sellValueProfile", "buybackCapacity"));

            SerializedProperty definition = Find("definition");
            var stock = definition != null && !definition.hasMultipleDifferentValues
                ? (definition.objectReferenceValue as InventoryVendorDefinition)?.Stock
                : null;
            bool unknown = definition == null || definition.hasMultipleDifferentValues;
            bool timed = unknown || (stock?.Any(entry => entry != null && entry.Restocks && entry.Restock == InventoryRestockRule.Every) ?? false);
            bool restocks = unknown || (stock?.Any(entry => entry != null && entry.Restocks) ?? false);
            Group(() =>
            {
                Field("restockClock", show: timed);
                Field("clearBuybackOnRestock", show: restocks);
                Hint(restocks
                    ? "Each stock row's Restock rule is set on the vendor definition. Call Restock() from a UnityEvent (for example when the player sleeps) to refill Manual rows."
                    : "No stock row restocks. Set a row's Restock rule on the vendor definition.");
            });
        }

        protected override void DrawRuntime()
        {
            var vendor = (InventoryVendor)target;
            InventoryVendorStock stock = vendor.Stock;
            if (stock == null) { Readout("Stock", "not started"); return; }
            IReadOnlyList<InventoryVendorEntryDefinition> rows = stock.Definition.Stock;
            double now = vendor.RestockClock.Now;
            double next = -1;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i] == null) continue;
                int left = stock.GetRemainingStock(i);
                Readout(rows[i].Item != null ? rows[i].Item.DisplayName : $"Row {i + 1}", left < 0 ? "unlimited" : left.ToString());
                double wait = stock.SecondsUntilRestock(i, now);
                if (wait >= 0 && (next < 0 || wait < next)) next = wait;
            }
            Readout("Buyback", $"{vendor.Buyback.Count} / {vendor.Buyback.Capacity}");
            Readout("Next restock", next < 0 ? "—" : $"{next:0} s");
        }
    }

    [CustomEditor(typeof(InventoryCurrencyAccount)), CanEditMultipleObjects]
    public sealed class InventoryCurrencyAccountEditor : InventoryV3Inspector
    {
        protected override string Description => "A wallet of currencies with starting balances";
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PeripheralValidationService.Validate(value);
        protected override bool HasRuntime => true;

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                Fields("accountId", "travelsWithPlayer");
                SerializedProperty travels = Find("travelsWithPlayer");
                if (travels != null && !travels.hasMultipleDifferentValues)
                    Hint(travels.boolValue
                        ? "Saved with the player and carried to every scene."
                        : "Belongs to this scene and is saved with it.");
            });
            Group(() => Fields("currencies", "startingBalances"));
            Group(() =>
            {
                Field("useCoordinatedPersistence");
                SerializedProperty coordinated = Find("useCoordinatedPersistence");
                if (coordinated != null && !coordinated.hasMultipleDifferentValues && !coordinated.boolValue)
                    Hint($"Writes its own file (currency-{Find("accountId")?.stringValue}.json). Starting balances apply only when there is no file yet.");
            });
        }

        protected override void DrawRuntime()
        {
            IReadOnlyDictionary<string, long> balances = ((InventoryCurrencyAccount)target).CaptureBalances();
            if (balances == null || balances.Count == 0) { Readout("Balances", "none"); return; }
            foreach (KeyValuePair<string, long> balance in balances) Readout(balance.Key, balance.Value.ToString("N0"));
        }
    }

    [CustomEditor(typeof(InventoryCookingStation)), CanEditMultipleObjects]
    public sealed class InventoryCookingStationEditor : InventoryV3Inspector
    {
        protected override string Description => "Opens the campfire's crafting station";
        protected override string Note => "Kept for campfires built before crafting stations. New campfires use a Crafting Station directly.";
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PeripheralValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                AutoField("station", "the crafting station on this object");
                if (!Single) return;
                // Reads the field without the runtime getter, which caches what it finds into the component.
                var station = Find("station")?.objectReferenceValue as InventoryCraftingStation;
                if (station == null) station = ((InventoryCookingStation)target).GetComponent<InventoryCraftingStation>();
                if (station != null) Info("Opens " + station.name + ".");
            });
            Group(() => Fields("onOpened", "onClosed"));
        }
    }

    [CustomEditor(typeof(InventoryLootBag)), CanEditMultipleObjects]
    public sealed class InventoryLootBagEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Events" };

        protected override string Description => "A bag or body the player opens to take loot";
        protected override string[] Tabs => tabs;
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PeripheralValidationService.Validate(value);
        protected override bool HasRuntime => true;

        protected override void DrawTab(int tab)
        {
            if (tab == 1) { Group(() => Fields("onOpened", "onEmptied")); return; }

            Group(() =>
            {
                Field("lootTable");
                AutoField("featureShowcase", "found at runtime");
            });
            Group(() =>
            {
                Fields("despawnPolicy", "despawnSeconds", "despawnDistance");
                AutoField("distanceTarget", "the player");
                Field("destroyWhenEmpty");
            });
            if (Foldout("persistentId", "Advanced")) Group(() => StableId("persistentId", "Persistent ID"));
        }

        protected override void DrawRuntime()
        {
            var bag = (InventoryLootBag)target;
            Readout("Kind", bag.IsBody ? "Lootable body" : "Bag");
            Readout("Created at runtime", bag.SpawnedAtRuntime ? "Yes" : "No");
        }
    }

    [CustomEditor(typeof(InventoryWorldSpawner)), CanEditMultipleObjects]
    public sealed class InventoryWorldSpawnerEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Items" };

        protected override string Description => "Rolls loot into the world at scene start or on demand";
        protected override string[] Tabs => tabs;
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PeripheralValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            if (tab == 1)
            {
                Group(() =>
                {
                    Field("itemEntries");
                    Hint("When this list has rows, it is rolled instead of the loot table.");
                });
                return;
            }

            SerializedProperty entries = Find("itemEntries");
            bool listWins = entries != null && (entries.hasMultipleDifferentValues || entries.arraySize > 0);
            Group(() => DrivenField("lootTable", "Overridden by the item list (Items tab).", listWins));
            Group(DrawDelivery);
            Group(() =>
            {
                AutoField("spawnOrigin", "this transform");
                Fields("spawnOnStart", "onlyOnce", "seed");
                SerializedProperty seed = Find("seed");
                if (seed != null && !seed.hasMultipleDifferentValues && seed.intValue == 0) Hint("Seed 0: a different roll every time.");
            });

            if (Foldout("persistentId", "Advanced"))
                Group(() =>
                {
                    StableId("persistentId", "Persistent ID");
                    DrivenField("dropService", "Unused, kept for old scenes.", label: "Drop Service (unused)");
                });

            if (!Single) return;
            var spawner = (InventoryWorldSpawner)target;
            Tools(("Spawn now", Application.isPlaying, () => spawner.Spawn()));
        }

        private void DrawDelivery()
        {
            Field("delivery");
            SerializedProperty delivery = Find("delivery");
            var value = (InventoryLootDelivery)(delivery?.intValue ?? 0);
            if (delivery != null && !delivery.hasMultipleDifferentValues &&
                (value == InventoryLootDelivery.LootableBody || value == InventoryLootDelivery.Automatic))
                Info("A spawner has no body, so this drops a loot bag. Use Loot Drop on enemies.");
            AutoField("lootBagPrefab", "the bag in Loot Settings");
            AutoField("autoLootInventory", "the player's inventory");
            Field("scatterRadius");
        }
    }

    [CustomEditor(typeof(InventoryWorldItem)), CanEditMultipleObjects]
    public sealed class InventoryWorldItemEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Events" };

        protected override string Description => "An item the player picks up from the world";
        protected override string[] Tabs => tabs;
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PeripheralValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            if (tab == 1) { Group(() => Field("onPickedUp")); return; }

            InventoryItemDefinition[] items = targets.Cast<InventoryWorldItem>().Select(value => value.Item).ToArray();
            bool durability = items.Any(item => item != null && item.UsesDurability);
            bool unique = items.Any(item => item != null && !item.Stackable);

            Group(() =>
            {
                Fields("item", "quantity");
                Field("durability", show: durability);
                if (durability && Single && items[0] != null) Hint($"0 to {items[0].MaxDurability}.");
                AutoField("targetInventory", "the player's inventory");
                Field("destroyWhenEmpty");
                bool enchantable = items.Any(item => item != null && item.CanEnchant);
                Field("enchantment", "Comes enchanted with", enchantable);
                if (enchantable && Single && items[0] != null && serializedObject.FindProperty("enchantment")?.objectReferenceValue is InventoryEnchantmentDefinition chosen)
                {
                    if (!chosen.Accepts(items[0])) Warning($"{chosen.DisplayName} doesn't go on {items[0].DisplayName}, so the copy comes with its own starting enchantment instead.");
                    else Hint(string.IsNullOrEmpty(chosen.EffectSummary) ? chosen.DisplayName : chosen.EffectSummary);
                }
            });

            if (Foldout("persistentId", "Advanced"))
                Group(() =>
                {
                    StableId("persistentId", "Persistent ID");
                    Field("instanceId", show: unique);
                    Field("acquiredOrder", show: unique);
                });
        }
    }

    [CustomEditor(typeof(InventoryCurrencyPickup)), CanEditMultipleObjects]
    public sealed class InventoryCurrencyPickupEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Events" };

        protected override string Description => "Money the player collects from the world";
        protected override string[] Tabs => tabs;
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PeripheralValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            if (tab == 1) { Group(() => Field("onCollected")); return; }

            Group(() =>
            {
                AutoField("account", "the player's wallet");
                Fields("currency", "amount", "destroyOnCollect", "featureShowcase");
            });
            if (Foldout("persistentId", "Advanced")) Group(() => StableId("persistentId", "Persistent ID"));
        }
    }

    [CustomEditor(typeof(InventoryWorldInteractable)), CanEditMultipleObjects]
    public sealed class InventoryWorldInteractableEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Events" };

        private static readonly (InventoryInteractionKind kind, string property)[] targetFields =
        {
            (InventoryInteractionKind.Item, "worldItem"),
            (InventoryInteractionKind.Chest, "chest"),
            (InventoryInteractionKind.Loot, "lootBag"),
            (InventoryInteractionKind.Shop, "vendor"),
            (InventoryInteractionKind.Cooking, "cookingStation"),
            (InventoryInteractionKind.Station, "craftingStation"),
            (InventoryInteractionKind.Currency, "currencyPickup")
        };

        protected override string Description => "What the player's Interact does on this object";
        protected override string[] Tabs => tabs;
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PeripheralValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            if (tab == 1) { Group(() => Field("onInteract")); return; }

            Group(() => Fields("kind", "title", "description"));

            var kinds = new HashSet<InventoryInteractionKind>(targets.Cast<InventoryWorldInteractable>().Select(value => value.Kind));
            Group(() =>
            {
                foreach ((InventoryInteractionKind kind, string property) in targetFields)
                    Field(property, show: kinds.Contains(kind));
                if (kinds.All(kind => targetFields.All(pair => pair.kind != kind)))
                    Hint("No target for this kind: On Interact (Events tab) does the work.");
            });

            if (!Single) return;
            var kindOf = ((InventoryWorldInteractable)target).Kind;
            string[] stray = targetFields
                .Where(pair => pair.kind != kindOf && Find(pair.property)?.objectReferenceValue != null)
                .Select(pair => pair.property).ToArray();
            if (stray.Length == 0) return;
            Warning($"{string.Join(", ", stray.Select(ObjectNames.NicifyVariableName))} is still assigned from another kind and is ignored.");
            Tools(("Clear unused targets", true, () =>
            {
                foreach (string property in stray) Find(property).objectReferenceValue = null;
            }));
        }
    }

    [CustomEditor(typeof(InventoryShopCameraHook)), CanEditMultipleObjects]
    public sealed class InventoryShopCameraHookEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Events" };

        protected override string Description => "Switches to a shop camera while the shop is open";
        protected override string[] Tabs => tabs;
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PeripheralValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            if (tab == 1) { Group(() => Fields("onShopViewOpened", "onShopViewClosed")); return; }
            Group(() => Fields("gameplayCamera", "shopCamera"));
            Group(() => Fields("alignPlayer", "playerRoot", "alignmentTarget"));
        }
    }

    [CustomEditor(typeof(InventoryWorldDropService)), CanEditMultipleObjects]
    public sealed class InventoryWorldDropServiceEditor : InventoryV3Inspector
    {
        protected override string Description => "Spawns the items the player drops";

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                AutoField("dropOrigin", "this transform");
                Fields("localOffset", "outwardForce");
            });
            Group(() => AutoField("targetInventory", "the inventory on this object, else the first in the scene"));
        }
    }

    [CustomEditor(typeof(InventoryCraftingStation)), CanEditMultipleObjects]
    public sealed class InventoryCraftingStationEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Events" };

        protected override string Description => "A place in the world where the player crafts";
        protected override string[] Tabs => tabs;
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PeripheralValidationService.Validate(value);

        protected override void DrawTab(int tab)
        {
            if (tab == 1) { Group(() => Fields("onOpened", "onClosed")); return; }

            Group(() =>
            {
                Field("stationType");
                AutoField("window", "found in the scene when opened");
            });
            Group(() =>
            {
                AutoField("displayName", "the station type's name");
                Field("subtitle");
            });
            Group(() =>
            {
                Fields("baseTier", "addonRadius");
                if (Single) Info(Offers((InventoryCraftingStation)target));
            });
            if (Foldout("stationId", "Advanced")) Group(() => StableId("stationId", "Station ID"));
        }

        private static string Offers(InventoryCraftingStation station)
        {
            InventoryStationType type = station.StationType;
            string offers = type == null || type.Tabs == InventoryStationTabs.None ? "nothing (no station type)" : type.Tabs.ToString();
            int tier = Application.isPlaying ? station.CurrentTier : station.BaseTier + EditorAddonBonus(station);
            int bonus = tier - station.BaseTier;
            return $"Offers: {offers}  ·  tier {tier}" + (bonus > 0 ? $" (+{bonus} from add-ons in range)" : string.Empty);
        }

        // Add-ons register when enabled in Play Mode, so the editor looks them up itself.
        private static int EditorAddonBonus(InventoryCraftingStation station)
        {
            float range = station.AddonRadius * station.AddonRadius;
            return Object.FindObjectsByType<InventoryStationAddon>()
                .Where(addon => addon.enabled && addon.gameObject.activeInHierarchy && addon.gameObject.scene == station.gameObject.scene &&
                                addon.Serves(station.StationType) &&
                                (addon.transform.position - station.transform.position).sqrMagnitude <= range)
                .Sum(addon => addon.TierBonus);
        }
    }

    [CustomEditor(typeof(InventoryStationAddon)), CanEditMultipleObjects]
    public sealed class InventoryStationAddonEditor : InventoryV3Inspector
    {
        protected override string Description => "Raises the tier of nearby crafting stations";

        protected override void DrawTab(int tab)
        {
            Group(() =>
            {
                AutoField("stationType", "every station type");
                Field("tierBonus");
                if (!Single) return;
                var type = Find("stationType")?.objectReferenceValue as InventoryStationType;
                Info($"+{Mathf.Max(1, Find("tierBonus")?.intValue ?? 1)} tier to {(type != null ? type.DisplayName + " stations" : "all stations")} whose add-on radius reaches this object.");
            });
        }
    }

    /// <summary>
    /// Malbers' own Interactable inspector (General / Events / Reactions, remembered in its serialized tab), with an
    /// Inventory V3 box at the top of General.
    /// </summary>
    [CustomEditor(typeof(MalbersWorldInteractionBridge)), CanEditMultipleObjects]
    public sealed class MalbersWorldInteractionBridgeEditor : InventoryV3Inspector
    {
        private static readonly string[] tabs = { "General", "Events", "Reactions" };

        protected override string Description => "Lets Malbers Interactors use an Inventory V3 interaction";
        protected override string[] Tabs => tabs;
        protected override InventoryV3ValidationResult Validate(Object value) => InventoryV3PeripheralValidationService.Validate(value);
        public override IEnumerable<string> Omitted => new[] { "Editor_Tabs1" };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            InventoryV3InspectorStyle.DrawDescription(Description);
            foreach (Object value in targets)
                foreach (InventoryV3ValidationIssue issue in Validate(value).Issues)
                    EditorGUILayout.HelpBox(issue.Message, issue.Severity == InventoryV3IssueSeverity.Error ? MessageType.Error
                        : issue.Severity == InventoryV3IssueSeverity.Warning ? MessageType.Warning : MessageType.Info);

            SerializedProperty tab = Find("Editor_Tabs1");
            if (tab != null)
            {
                tab.intValue = Mathf.Clamp(GUILayout.Toolbar(tab.intValue, tabs), 0, tabs.Length - 1);
                DrawTab(tab.intValue);
            }

            if (Application.isPlaying && Single)
            {
                using (new GUILayout.VerticalScope(EditorStyles.helpBox))
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.ObjectField("Current Interactor", ((MalbersWorldInteractionBridge)target).FocusedBy?.UserGo, typeof(GameObject), false);
                Repaint();
            }
            serializedObject.ApplyModifiedProperties();
        }

        protected override void DrawTab(int tab)
        {
            var bridge = (MalbersWorldInteractionBridge)target;
            switch (tab)
            {
                case 1:
                    Fields("OnInteractWithGO", "OnInteractWithID", "OnFocused", "OnUnfocused");
                    Field("OnCoolDown", show: targets.Cast<MalbersWorldInteractionBridge>().Any(value => value.Cooldown > 0));
                    break;
                case 2:
                    Fields("reactions", "focusedReactions");
                    break;
                default:
                    Group("Inventory V3", () =>
                    {
                        Fields("inventoryInteraction", "presenter", "Description");
                        Hint("Setup sets Auto and Single Interaction off, Delay 0 and Cooldown 0.15, and copies the description from the interaction.");
                    });
                    Group(() =>
                    {
                        using (new GUILayout.HorizontalScope())
                        {
                            Field("m_ID", "Index");
                            SerializedProperty debug = Find("debug");
                            if (debug != null) MalbersEditor.DrawDebugIcon(debug);
                        }
                        Field("m_InteractorID", "Interactor ID");
                        Field("FocusTags");
                        EditorGUI.indentLevel++;
                        Field("FocusConditions", "Focus Conditions");
                        EditorGUI.indentLevel--;
                        Field("m_Auto", "Auto Interact");
                        Field("m_singleInteraction", "Single Interaction");
                        Field("m_Delay");
                        Field("m_CoolDown", "Cooldown", show: !bridge.SingleInteraction);
                        Field("m_Destroy", show: bridge.SingleInteraction);
                    });
                    break;
            }
        }
    }
}
