using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Scene: add chests, shops, stations, pickups, effect zones and more that already work with the player's inventory.
    /// Pick a card, fill in only what that object needs, and it's created and wired as one Undo step.
    /// </summary>
    public sealed class InventoryV3ScenePage : InventoryV3HelperPage
    {
        public const string PageId = "scene";

        private enum Kind { Chest, Shop, Station, LootBag, LootDrop, ItemPickup, MoneyPickup, EffectZone, EffectIcons, Spawner, Wallet, Tooltips, UpgradePopups }

        private sealed class Card
        {
            public Kind Kind;
            public string Group, Icon, Title, Detail, About;
            public InventoryV3PeripheralKind? Peripheral;
        }

        private static readonly Card[] Cards =
        {
            new Card { Kind = Kind.Chest, Group = "THINGS PLAYERS USE", Icon = "chest", Title = "Storage chest", Detail = "Holds items", Peripheral = InventoryV3PeripheralKind.StorageChest,
                About = "A chest players open to move items between it and their bag. Its contents are saved." },
            new Card { Kind = Kind.Shop, Group = "THINGS PLAYERS USE", Icon = "store", Title = "Shop", Detail = "Buy and sell", Peripheral = InventoryV3PeripheralKind.Vendor,
                About = "A shop players browse, buy from and sell to, using the player's wallet." },
            new Card { Kind = Kind.Station, Group = "THINGS PLAYERS USE", Icon = "hammer", Title = "Crafting station", Detail = "Campfire, forge…", Peripheral = InventoryV3PeripheralKind.CookingStation,
                About = "A station that opens the crafting window with the recipes of its station type." },
            new Card { Kind = Kind.LootBag, Group = "THINGS PLAYERS USE", Icon = "bag", Title = "Loot bag", Detail = "Open to grab loot", Peripheral = InventoryV3PeripheralKind.LootBag,
                About = "A bag players open to take what's inside, rolled from a loot table." },
            new Card { Kind = Kind.LootDrop, Group = "THINGS PLAYERS USE", Icon = "sword", Title = "Loot drop", Detail = "Drops loot when it dies",
                About = "Select an enemy, a crate or anything with health: when it dies it drops loot from a table. A creature's body becomes lootable; anything else bursts its loot onto the ground." },
            new Card { Kind = Kind.ItemPickup, Group = "PICKUPS", Icon = "sword", Title = "Item pickup", Detail = "Walk up and take", Peripheral = InventoryV3PeripheralKind.ItemPickup,
                About = "An item lying in the world that the player picks up into the bag." },
            new Card { Kind = Kind.MoneyPickup, Group = "PICKUPS", Icon = "coin", Title = "Money pickup", Detail = "Adds to the wallet", Peripheral = InventoryV3PeripheralKind.CurrencyPickup,
                About = "Coins or gems the player collects by touching them." },
            new Card { Kind = Kind.EffectZone, Group = "EFFECTS", Icon = "cloud", Title = "Effect zone", Detail = "Poison cloud, fire", About =
                "An area that applies a status effect to whoever walks in, again every second while they stay." },
            new Card { Kind = Kind.EffectIcons, Group = "EFFECTS", Icon = "eye", Title = "Effect icons", Detail = "Shows effects on screen", About =
                "The row of effect icons above the hotbar, and the icons over enemies and other targets." },
            new Card { Kind = Kind.Tooltips, Group = "EFFECTS", Icon = "tag", Title = "Tooltips", Detail = "Explains things on hover", About =
                "Tooltips for mouse and keyboard players: items, status effects, prices, ingredients and greyed-out buttons. Turn kinds on or off in the theme's Tooltips tab. For your own buttons, add an Inventory Tooltip component." },
            new Card { Kind = Kind.UpgradePopups, Group = "EFFECTS", Icon = "tag", Title = "Upgrade popups", Detail = "Shows enhance, enchant and socket results", About =
                "A popup after an item is enhanced, enchanted or has a gem or rune socketed, at a station or with a scroll, closed with Dismiss. Turn kinds on or off in the theme's Popups tab. Your own code can show one through the player's Upgrade Feed." },
            new Card { Kind = Kind.Spawner, Group = "SYSTEMS", Icon = "dice", Title = "Loot spawner", Detail = "Drops loot at a spot", Peripheral = InventoryV3PeripheralKind.WorldSpawner,
                About = "Drops loot from a table at a spot when the scene starts, once. Untick Spawn On Start to drop it from an event instead. For enemies, use Loot drop." },
            new Card { Kind = Kind.Wallet, Group = "SYSTEMS", Icon = "wallet", Title = "Wallet", Detail = "Currencies for an NPC", Peripheral = InventoryV3PeripheralKind.CurrencyAccount,
                About = "A separate set of currency balances. The player already has one on the inventory screens." },
        };

        private Card card = Cards[0];
        private InventoryV3PeripheralOptions options;
        private bool onSelected;
        private InventoryStationType stationType;
        private InventoryStatusEffectDefinition zoneEffect;
        private GameObject lastAdded;
        private string lastMessage;
        private InventoryV3HelperSection strip, picks, config;

        public override string Id => PageId;
        public override string Title => "Scene";
        public override string Icon => "cube";
        public override InventoryV3HelperGroup Group => InventoryV3HelperGroup.Build;

        protected override void BuildPage()
        {
            Content.Add(Header("Scene", "Add chests, shops and pickups that already work with the player's inventory. Nothing to wire by hand.", out VisualElement actions));
            actions.Add(InventoryV3HelperUI.Btn("Select all inventory objects", SelectAll, icon: "cube"));
            actions.Add(InventoryV3HelperUI.Btn("Scene guide", InventoryV3HelperDocs.OpenOnlineDocs, InventoryV3HelperButton.Link));
            strip = Section(FillStrip);
            var columns = InventoryV3HelperUI.Box("hlp-columns");
            var left = InventoryV3HelperUI.Box("hlp-col-left");
            var main = InventoryV3HelperUI.Box("hlp-col-main");
            picks = new InventoryV3HelperSection(FillPicks);
            config = new InventoryV3HelperSection(FillConfig);
            left.Add(picks);
            main.Add(config);
            columns.Add(left);
            columns.Add(main);
            Content.Add(columns);
            ResetOptions();
        }

        public override void Refresh()
        {
            strip.Rebuild();
            picks.Rebuild();
            config.Rebuild();
        }

        public override void Open(object argument)
        {
            if (argument is GameObject target && target != null && target.scene.IsValid())
            {
                InventoryV3PeripheralKind? kind = InventoryV3HelperFixes.PeripheralKindOf(target);
                Card match = kind.HasValue ? Cards.FirstOrDefault(value => value.Peripheral == kind) : null;
                if (match != null) { Choose(match); onSelected = true; config.Rebuild(); }
            }
            else if (argument is InventoryItemDefinition item) { Choose(Cards.First(value => value.Kind == Kind.ItemPickup)); options.Item = item; config.Rebuild(); }
            else if (argument is InventoryVendorDefinition vendor) { Choose(Cards.First(value => value.Kind == Kind.Shop)); options.VendorDefinition = vendor; config.Rebuild(); }
            else if (argument is InventoryLootTable table) { Choose(Cards.First(value => value.Kind == Kind.LootBag)); options.LootTable = table; config.Rebuild(); }
            else if (argument is InventoryStatusEffectDefinition effect) { Choose(Cards.First(value => value.Kind == Kind.EffectZone)); zoneEffect = effect; config.Rebuild(); }
            else if (argument is InventoryStationType type) { Choose(Cards.First(value => value.Kind == Kind.Station)); stationType = type; config.Rebuild(); }
        }

        public override IEnumerable<InventoryV3HelperCommand> Commands =>
            Cards.Select(value => new InventoryV3HelperCommand("THINGS TO DO", "Add a " + value.Title.ToLowerInvariant() + " to the scene", "Scene", value.Icon,
                () => { Frame.Select(PageId); Choose(value); }, value.Detail + " " + value.About));

        // ---------------------------------------------------------------------------------------------------------

        private void FillStrip(VisualElement host)
        {
            InventoryV3SceneReport s = Status;
            if (!s.HasInventory && !s.Playing)
            {
                VisualElement attention = InventoryV3HelperUI.Panel("Add the inventory first", attention: true);
                attention.Add(InventoryV3HelperUI.Note("Chests, shops and pickups connect to the scene's inventory. Add it with one click, then come back."));
                attention.Add(InventoryV3HelperUI.Btn("Add Inventory V3", () => Do(() => InventoryV3OneClickSetup.Run(s.Player, false)), InventoryV3HelperButton.Primary, icon: "bolt"));
                host.Add(attention);
                return;
            }
            Scene scene = SceneManager.GetActiveScene();
            VisualElement panel = InventoryV3HelperUI.Panel("In " + s.SceneName);
            var row = InventoryV3HelperUI.Box("hlp-chiprow");
            void Stat(InventoryV3HelperState state, string value, string label)
            {
                var item = InventoryV3HelperUI.Box();
                item.style.flexDirection = FlexDirection.Row;
                item.style.alignItems = Align.Center;
                item.style.marginRight = 18;
                item.Add(InventoryV3HelperUI.Dot(state));
                Label strong = InventoryV3HelperUI.Text(value, "hlp-row-label");
                strong.style.marginLeft = 6;
                strong.style.marginRight = 4;
                item.Add(strong);
                item.Add(InventoryV3HelperUI.Text(label, "hlp-row-detail"));
                row.Add(item);
            }
            Stat(InventoryV3HelperState.Pass, "Inventory", "in scene");
            Stat(s.Player != null ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn, s.Player != null ? s.Player.name : "No player", s.Player != null ? "player" : string.Empty);
            Stat(InventoryV3HelperState.Info, InventoryV3HelperStatus.FindInScene<InventoryChest>(scene).Length.ToString(), "chests");
            Stat(InventoryV3HelperState.Info, InventoryV3HelperStatus.FindInScene<InventoryVendor>(scene).Length.ToString(), "shops");
            Stat(InventoryV3HelperState.Info, InventoryV3HelperStatus.FindInScene<InventoryCraftingStation>(scene).Length.ToString(), "stations");
            Stat(InventoryV3HelperState.Info, (InventoryV3HelperStatus.FindInScene<InventoryWorldItem>(scene).Length + InventoryV3HelperStatus.FindInScene<InventoryCurrencyPickup>(scene).Length).ToString(), "pickups");
            Stat(InventoryV3HelperState.Info, InventoryV3HelperStatus.FindInScene<InventoryStatusEffectZone>(scene).Length.ToString(), "effect zones");
            panel.Add(row);
            host.Add(panel);
        }

        private void FillPicks(VisualElement host)
        {
            foreach (IGrouping<string, Card> group in Cards.GroupBy(value => value.Group))
            {
                host.Add(InventoryV3HelperUI.Subhead(group.Key));
                var grid = InventoryV3HelperUI.Box("hlp-picks");
                foreach (Card value in group)
                {
                    Card captured = value;
                    grid.Add(InventoryV3HelperUI.Pick(value.Icon, value.Title, value.Detail, value == card, () => Choose(captured)));
                }
                host.Add(grid);
            }
        }

        private void Choose(Card chosen)
        {
            card = chosen;
            onSelected = false;
            lastAdded = null;
            lastMessage = null;
            ResetOptions();
            picks.Rebuild();
            config.Rebuild();
        }

        private void ResetOptions()
        {
            options = card.Peripheral.HasValue ? InventoryV3PeripheralOptions.DefaultForUi(card.Peripheral.Value) : InventoryV3PeripheralOptions.DefaultForUi(InventoryV3PeripheralKind.StorageChest);
        }

        // ---------------------------------------------------------------------------------------------------------
        // The chosen card
        // ---------------------------------------------------------------------------------------------------------

        private void FillConfig(VisualElement host)
        {
            if (lastAdded != null || !string.IsNullOrEmpty(lastMessage))
            {
                VisualElement done = InventoryV3HelperUI.Panel("Added");
                done.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, lastAdded != null ? lastAdded.name + " is in the scene" : lastMessage,
                    "Ctrl+Z removes it. Change it on its Inspector any time."));
                if (lastAdded != null)
                {
                    GameObject added = lastAdded;
                    var buttons = InventoryV3HelperUI.Box("hlp-actions", "hlp-mt");
                    buttons.Add(InventoryV3HelperUI.Btn("Select", () => InventoryV3HelperUI.Select(added), small: true));
                    buttons.Add(InventoryV3HelperUI.Btn("Frame in Scene view", () => { InventoryV3HelperUI.Select(added); SceneView.FrameLastActiveSceneView(); }, small: true));
                    done.Add(buttons);
                }
                host.Add(done);
            }

            VisualElement panel = InventoryV3HelperUI.Panel(card.Title);
            panel.Add(InventoryV3HelperUI.Note(card.About));
            if (card.Kind == Kind.EffectIcons) { FillEffectIcons(panel); host.Add(panel); return; }
            if (card.Kind == Kind.Tooltips) { FillTooltips(panel); host.Add(panel); return; }
            if (card.Kind == Kind.UpgradePopups) { FillUpgradePopups(panel); host.Add(panel); return; }
            if (card.Kind == Kind.LootDrop) { FillLootDrop(host, panel); return; }

            if (card.Kind == Kind.Chest) FillChest(panel);
            if (card.Kind == Kind.Shop) panel.Add(ObjectRow("Sells from", typeof(InventoryVendorDefinition), options.VendorDefinition, value => options.VendorDefinition = (InventoryVendorDefinition)value, "shop",
                "The shop list: what it sells and the prices."));
            if (card.Kind == Kind.Station)
            {
                panel.Add(ObjectRow("Station type", typeof(InventoryStationType), stationType, value => stationType = (InventoryStationType)value, "station",
                    "Which recipes it offers (Campfire, Forge, Smelter…)."));
            }
            if (card.Kind == Kind.LootBag || card.Kind == Kind.Spawner)
                panel.Add(ObjectRow("Loot table", typeof(InventoryLootTable), options.LootTable, value => options.LootTable = (InventoryLootTable)value, "loot", null));
            if (card.Kind == Kind.ItemPickup)
            {
                panel.Add(ObjectRow("Item", typeof(InventoryItemDefinition), options.Item, value => options.Item = (InventoryItemDefinition)value, "consumable", null));
                var quantity = new IntegerField { value = options.Quantity };
                quantity.RegisterValueChangedCallback(change => options.Quantity = Mathf.Max(1, change.newValue));
                panel.Add(InventoryV3HelperUI.Field("How many", quantity));
            }
            if (card.Kind == Kind.MoneyPickup)
            {
                panel.Add(ObjectRow("Currency", typeof(InventoryCurrencyDefinition), options.Currency, value => options.Currency = (InventoryCurrencyDefinition)value, "currency", null));
                var amount = new LongField { value = options.CurrencyAmount };
                amount.RegisterValueChangedCallback(change => options.CurrencyAmount = Math.Max(1, change.newValue));
                panel.Add(InventoryV3HelperUI.Field("Amount", amount));
            }
            if (card.Kind == Kind.EffectZone)
                panel.Add(ObjectRow("Effect", typeof(InventoryStatusEffectDefinition), zoneEffect, value => zoneEffect = (InventoryStatusEffectDefinition)value, "effect",
                    "Poisoned, Burning, Chilled… or one of your own."));
            if (card.Kind == Kind.Wallet)
            {
                var account = new TextField { value = options.AccountId, tooltip = "A save name for this wallet, such as 'merchant-gold'." };
                account.RegisterValueChangedCallback(change => options.AccountId = change.newValue);
                panel.Add(InventoryV3HelperUI.Field("Wallet name", account));
            }

            // Placement and look.
            GameObject selection = Selection.activeGameObject != null && Selection.activeGameObject.scene.IsValid() ? Selection.activeGameObject : null;
            var labels = new List<string> { "Scene view centre", "World origin" };
            if (selection != null && card.Kind != Kind.EffectZone) labels.Add("On " + selection.name);
            int place = onSelected && selection != null ? 2 : options.Placement == InventoryV3PlacementMode.SceneViewPivot ? 0 : 1;
            panel.Add(InventoryV3HelperUI.Field("Place", InventoryV3HelperUI.Segments(labels, Mathf.Min(place, labels.Count - 1), index =>
            {
                onSelected = index == 2;
                options.Placement = index == 1 ? InventoryV3PlacementMode.Origin : InventoryV3PlacementMode.SceneViewPivot;
                config.Rebuild();
            })));
            if (onSelected && selection != null)
                panel.Add(InventoryV3HelperUI.Hint($"Adds the {card.Title.ToLowerInvariant()} parts to {selection.name} (or repairs them if it already is one)."));
            if (!onSelected && card.Kind != Kind.EffectZone && card.Kind != Kind.Wallet)
            {
                var look = new EnumField(options.Visual) { tooltip = "Primitive adds a placeholder shape so you can see it. Prefab uses your own art. None keeps it invisible." };
                look.RegisterValueChangedCallback(change => { options.Visual = (InventoryV3VisualMode)change.newValue; config.Rebuild(); });
                panel.Add(InventoryV3HelperUI.Field("Looks like", look));
                if (options.Visual == InventoryV3VisualMode.Prefab)
                {
                    var prefab = new ObjectField { objectType = typeof(GameObject), allowSceneObjects = false, value = options.VisualPrefab };
                    prefab.RegisterValueChangedCallback(change => options.VisualPrefab = change.newValue as GameObject);
                    panel.Add(InventoryV3HelperUI.Field("Prefab", prefab));
                }
            }
            if (!onSelected)
            {
                var name = new TextField { value = options.CustomName };
                name.textEdition.placeholder = card.Title;
                name.RegisterValueChangedCallback(change => options.CustomName = change.newValue);
                panel.Add(InventoryV3HelperUI.Field("Name", name));
            }
            host.Add(panel);

            // Preview and add.
            if (card.Peripheral.HasValue)
            {
                InventoryV3SetupPlan plan = InventoryV3PeripheralSetupPlanner.Build(card.Peripheral.Value, onSelected ? selection : null, options);
                VisualElement adds = InventoryV3HelperUI.Panel("This will add");
                foreach (string component in InventoryV3PeripheralCatalog.ComponentPreview(card.Peripheral.Value, onSelected ? InventoryV3VisualMode.None : options.Visual))
                    adds.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, Friendly(component), null));
                if (card.Kind == Kind.Station && stationType != null)
                    adds.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, "Station type: " + InventoryV3ContentTypes.DisplayName(stationType), null));
                IInventoryV3SetupStep conflict = plan.Steps.FirstOrDefault(step => step.Kind == InventoryV3SetupOperationKind.Conflict);
                if (conflict != null) adds.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Error, conflict.Title, conflict.Description));
                InventoryV3HelperUI.MarkFirst(adds);
                host.Add(adds);

                var row = InventoryV3HelperUI.Box("hlp-actions");
                string verb = onSelected && selection != null && InventoryV3HelperFixes.PeripheralKindOf(selection) == card.Peripheral ? "Repair" : "Add";
                Button add = InventoryV3HelperUI.Btn(plan.HasExecutableChanges || conflict != null ? $"{verb} {card.Title.ToLowerInvariant()}" : card.Title + " already set up",
                    () => AddPeripheral(onSelected ? selection : null), InventoryV3HelperButton.Primary, icon: "plus");
                add.SetEnabled(conflict == null && plan.HasExecutableChanges && Status.HasInventory && !Status.Playing);
                row.Add(add);
                row.Add(InventoryV3HelperUI.Text("One Undo step · Ctrl+Z removes it all", "hlp-panel-note"));
                host.Add(row);
            }
            else if (card.Kind == Kind.EffectZone)
            {
                var row = InventoryV3HelperUI.Box("hlp-actions");
                Button add = InventoryV3HelperUI.Btn("Add effect zone", AddZone, InventoryV3HelperButton.Primary, icon: "plus");
                add.SetEnabled(!Status.Playing);
                row.Add(add);
                row.Add(InventoryV3HelperUI.Text("A 4 × 4 m trigger box · resize it in the Scene view", "hlp-panel-note"));
                host.Add(row);
            }
        }

        private InventoryLootTable dropTable;

        private void FillLootDrop(VisualElement host, VisualElement panel)
        {
            GameObject selection = Selection.activeGameObject != null && Selection.activeGameObject.scene.IsValid() ? Selection.activeGameObject : null;
            InventoryLootDrop existing = selection != null ? selection.GetComponent<InventoryLootDrop>() : null;
            if (dropTable == null && existing != null) dropTable = existing.LootTable;
            panel.Add(ObjectRow("Loot table", typeof(InventoryLootTable), dropTable, value => { dropTable = (InventoryLootTable)value; config.Rebuild(); }, "loot",
                "What drops. The Create page has ready tables to start from: Enemy drops, Treasure chest, Common materials, Boss."));
            var settingsRow = InventoryV3HelperUI.Box("hlp-actions");
            settingsRow.Add(InventoryV3HelperUI.Btn("Loot Settings", () => Selection.activeObject = InventoryV3LootAssets.Ensure(), InventoryV3HelperButton.Link, true));
            settingsRow.Add(InventoryV3HelperUI.Text("Beacons, the drop burst, hold to take all, the default bag", "hlp-panel-note"));
            panel.Add(settingsRow);
            if (selection == null)
            {
                panel.Add(InventoryV3HelperUI.Hint("Select the enemy (or crate) in the Hierarchy, then pick its loot table here.", true));
                host.Add(panel);
                return;
            }

            InventoryLootDeathInfo death = InventoryLootDrop.Describe(selection);
            panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Info, "Selected: " + selection.name, null));
            panel.Add(InventoryV3HelperUI.StatusRow(death.Found ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn,
                death.Found ? "Drops when " + death.Description : "No Death state or Health stat found",
                death.Found ? null : "It drops only when something calls Drop(), for example a UnityEvent on a trap or a quest."));
            panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Info,
                "Delivery: " + (death.KeepsBody ? "the body becomes lootable" : "the loot bursts onto the ground"),
                "Change it under Advanced on the component."));
            host.Add(panel);

            var row = InventoryV3HelperUI.Box("hlp-actions");
            string verb = existing != null ? "Update loot drop on " : "Add loot drop to ";
            Button add = InventoryV3HelperUI.Btn(verb + selection.name, () => AddLootDrop(selection), InventoryV3HelperButton.Primary, icon: "plus");
            add.SetEnabled(dropTable != null && !Status.Playing);
            row.Add(add);
            row.Add(InventoryV3HelperUI.Text(dropTable == null ? "Pick a loot table first" : "One Undo step · Ctrl+Z removes it", "hlp-panel-note"));
            host.Add(row);
        }

        private void AddLootDrop(GameObject target)
        {
            if (target == null || dropTable == null) return;
            Do(() =>
            {
                InventoryLootDrop drop = target.GetComponent<InventoryLootDrop>();
                if (drop == null) drop = Undo.AddComponent<InventoryLootDrop>(target);
                else Undo.RecordObject(drop, "Update loot drop");
                drop.EditorConfigure(dropTable, drop.Delivery);
                EditorUtility.SetDirty(drop);
                Selection.activeGameObject = target;
                lastAdded = target;
            });
        }

        private void FillChest(VisualElement panel)
        {
            var capacity = new IntegerField { value = options.Capacity ?? 20 };
            capacity.RegisterValueChangedCallback(change => options.Capacity = Mathf.Max(1, change.newValue));
            panel.Add(InventoryV3HelperUI.Field("Slots", capacity));
            panel.Add(InventoryV3HelperUI.Subhead("Starts with"));
            for (int i = 0; i < options.StartingItems.Count; i++)
            {
                int index = i;
                InventorySeedEntry entry = options.StartingItems[i];
                var row = InventoryV3HelperUI.Box("hlp-field");
                var item = new ObjectField { objectType = typeof(InventoryItemDefinition), allowSceneObjects = false, value = entry.Item };
                item.AddToClassList("hlp-field-input");
                item.RegisterValueChangedCallback(change => options.StartingItems[index] = new InventorySeedEntry(change.newValue as InventoryItemDefinition, options.StartingItems[index].Quantity));
                row.Add(item);
                var quantity = new IntegerField { value = entry.Quantity };
                quantity.style.width = 56;
                quantity.RegisterValueChangedCallback(change => options.StartingItems[index] = new InventorySeedEntry(options.StartingItems[index].Item, Mathf.Max(1, change.newValue)));
                row.Add(quantity);
                row.Add(InventoryV3HelperUI.Btn("Remove", () => { options.StartingItems.RemoveAt(index); config.Rebuild(); }, InventoryV3HelperButton.Link, true));
                panel.Add(row);
            }
            if (options.StartingItems.Count == 0) panel.Add(InventoryV3HelperUI.Note("Empty. Add a few items so there's something inside."));
            panel.Add(InventoryV3HelperUI.Btn("Add an item", () => { options.StartingItems.Add(new InventorySeedEntry(null, 1)); config.Rebuild(); }, InventoryV3HelperButton.Link, true, icon: "plus"));
        }

        private void FillEffectIcons(VisualElement panel)
        {
            InventoryStatusWorldDisplay[] world = Object.FindObjectsByType<InventoryStatusWorldDisplay>(FindObjectsInactive.Include);
            InventoryStatusHud[] huds = Object.FindObjectsByType<InventoryStatusHud>(FindObjectsInactive.Include);
            InventoryStatusScreenEffects[] screens = Object.FindObjectsByType<InventoryStatusScreenEffects>(FindObjectsInactive.Include);
            bool present = world.Length > 0 && huds.Length > 0 && screens.Length > 0;
            panel.Add(InventoryV3HelperUI.StatusRow(huds.Length > 0 ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn, "Player's effect row", huds.Length > 0 ? "Above the hotbar" : "Not in the scene yet"));
            panel.Add(InventoryV3HelperUI.StatusRow(world.Length > 0 ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn, "Icons over targets", world.Length > 0 ? "Over enemies and other targets" : "Not in the scene yet"));
            panel.Add(InventoryV3HelperUI.StatusRow(screens.Length > 0 ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn, "Screen effects", screens.Length > 0 ? "Blinded, Drunk, Hallucinating, and Deafened" : "Not in the scene yet"));
            InventoryV3HelperUI.MarkFirst(panel);
            Button add = InventoryV3HelperUI.Btn(present ? "Effect icons are in the scene" : "Add effect icons", () => Do(() =>
            {
                InventoryV3ProductionUIv2Setup.AddStatusDisplaysToScene(out string message);
                lastMessage = message;
            }), InventoryV3HelperButton.Primary, icon: "plus");
            add.SetEnabled(!present && Status.HasInventory && !Status.Playing);
            var row = InventoryV3HelperUI.Box("hlp-actions", "hlp-mt");
            row.Add(add);
            panel.Add(row);
        }

        private void FillTooltips(VisualElement panel)
        {
            InventoryTooltipPresenter[] presenters = Object.FindObjectsByType<InventoryTooltipPresenter>(FindObjectsInactive.Include);
            bool present = presenters.Length > 0 && presenters[0].Layer != null;
            panel.Add(InventoryV3HelperUI.StatusRow(present ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn, "Tooltip layer",
                present ? "On the inventory canvas" : "Added when the game starts; add it now to see it in the hierarchy"));
            InventoryV3HelperUI.MarkFirst(panel);
            Button add = InventoryV3HelperUI.Btn(present ? "Tooltips are in the scene" : "Add tooltips", () => Do(() =>
            {
                InventoryV3ProductionUIv2Setup.AddTooltipsToScene(out string message);
                lastMessage = message;
            }), InventoryV3HelperButton.Primary, icon: "plus");
            add.SetEnabled(!present && Status.HasInventory && !Status.Playing);
            var row = InventoryV3HelperUI.Box("hlp-actions", "hlp-mt");
            row.Add(add);
            panel.Add(row);
        }

        private void FillUpgradePopups(VisualElement panel)
        {
            InventoryUpgradePopupPresenter[] presenters = Object.FindObjectsByType<InventoryUpgradePopupPresenter>(FindObjectsInactive.Include);
            bool present = presenters.Length > 0;
            panel.Add(InventoryV3HelperUI.StatusRow(present ? InventoryV3HelperState.Pass : InventoryV3HelperState.Warn, "Upgrade popup",
                present ? "On the inventory canvas" : "Added when the game starts; add it now to see it in the hierarchy"));
            InventoryV3HelperUI.MarkFirst(panel);
            Button add = InventoryV3HelperUI.Btn(present ? "Upgrade popups are in the scene" : "Add upgrade popups", () => Do(() =>
            {
                InventoryV3ProductionUIv2Setup.AddUpgradePopupsToScene(out string message);
                lastMessage = message;
            }), InventoryV3HelperButton.Primary, icon: "plus");
            add.SetEnabled(!present && Status.HasInventory && !Status.Playing);
            var row = InventoryV3HelperUI.Box("hlp-actions", "hlp-mt");
            row.Add(add);
            panel.Add(row);
        }

        private VisualElement ObjectRow(string label, Type type, Object value, Action<Object> set, string createId, string hint)
        {
            var wrap = InventoryV3HelperUI.Box();
            var row = InventoryV3HelperUI.Box("hlp-field");
            row.Add(InventoryV3HelperUI.Text(label, "hlp-field-label"));
            var field = new ObjectField { objectType = type, allowSceneObjects = false, value = value };
            field.AddToClassList("hlp-field-input");
            field.RegisterValueChangedCallback(change => { set(change.newValue); config.Rebuild(); });
            row.Add(field);
            row.Add(InventoryV3HelperUI.Btn("New…", () => Frame.Select<InventoryV3CreatePage>(createId), small: true, tooltip: "Make a new one on the Create page."));
            wrap.Add(row);
            if (!string.IsNullOrEmpty(hint)) wrap.Add(InventoryV3HelperUI.Hint(hint));
            return wrap;
        }

        // ---------------------------------------------------------------------------------------------------------

        private void AddPeripheral(GameObject target)
        {
            Do(() =>
            {
                InventoryV3SetupReport report = InventoryV3PeripheralSetupPlanner.Execute(card.Peripheral.Value, target, options);
                if (!report.Succeeded)
                {
                    InventoryV3SetupReportEntry failed = report.Entries.FirstOrDefault(entry => entry.Status == InventoryV3SetupStepStatus.Failed);
                    EditorUtility.DisplayDialog("Couldn't add " + card.Title.ToLowerInvariant(), (failed?.Message ?? "It didn't finish.") + " Nothing was changed.", "OK");
                    return;
                }
                lastAdded = target != null ? target : Selection.activeGameObject;
                if (card.Kind == Kind.Station && stationType != null && lastAdded != null)
                {
                    InventoryCraftingStation station = lastAdded.GetComponent<InventoryCraftingStation>();
                    if (station != null)
                    {
                        var serialized = new SerializedObject(station);
                        Undo.RecordObject(station, "Set station type");
                        serialized.FindProperty("stationType").objectReferenceValue = stationType;
                        serialized.ApplyModifiedProperties();
                    }
                }
                ResetOptions();
                onSelected = false;
            });
        }

        private void AddZone()
        {
            Do(() =>
            {
                var zone = new GameObject(string.IsNullOrWhiteSpace(options.CustomName) ? (zoneEffect != null ? zoneEffect.DisplayName + " Zone" : "Status Effect Zone") : options.CustomName,
                    typeof(BoxCollider), typeof(InventoryStatusEffectZone));
                var box = zone.GetComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = new Vector3(4f, 2.5f, 4f);
                box.center = new Vector3(0f, 1.25f, 0f);
                if (options.Placement == InventoryV3PlacementMode.SceneViewPivot && SceneView.lastActiveSceneView != null)
                    zone.transform.position = SceneView.lastActiveSceneView.pivot;
                if (zoneEffect != null)
                    zone.GetComponent<InventoryStatusEffectZone>().Configure(new[] { new InventoryStatusEffectApplication(zoneEffect) });
                Undo.RegisterCreatedObjectUndo(zone, "Add effect zone");
                Selection.activeGameObject = zone;
                lastAdded = zone;
            });
        }

        private static string Friendly(string component)
        {
            string text = component.Replace("InventoryWorldInteractable", "Interact prompt").Replace("BoxCollider", "Collider")
                .Replace("SphereCollider", "Collider").Replace("Inventory", string.Empty);
            return char.ToUpperInvariant(ObjectNames.NicifyVariableName(text)[0]) + ObjectNames.NicifyVariableName(text).Substring(1);
        }

        private static void SelectAll()
        {
            Scene scene = SceneManager.GetActiveScene();
            var objects = new List<Object>();
            objects.AddRange(InventoryV3HelperStatus.FindInScene<InventoryChest>(scene).Select(value => (Object)value.gameObject));
            objects.AddRange(InventoryV3HelperStatus.FindInScene<InventoryVendor>(scene).Select(value => (Object)value.gameObject));
            objects.AddRange(InventoryV3HelperStatus.FindInScene<InventoryCraftingStation>(scene).Select(value => (Object)value.gameObject));
            objects.AddRange(InventoryV3HelperStatus.FindInScene<InventoryLootBag>(scene).Select(value => (Object)value.gameObject));
            objects.AddRange(InventoryV3HelperStatus.FindInScene<InventoryWorldItem>(scene).Select(value => (Object)value.gameObject));
            objects.AddRange(InventoryV3HelperStatus.FindInScene<InventoryCurrencyPickup>(scene).Select(value => (Object)value.gameObject));
            objects.AddRange(InventoryV3HelperStatus.FindInScene<InventoryStatusEffectZone>(scene).Select(value => (Object)value.gameObject));
            objects.AddRange(InventoryV3HelperStatus.FindInScene<InventoryWorldSpawner>(scene).Select(value => (Object)value.gameObject));
            Selection.objects = objects.Distinct().ToArray();
        }
    }
}
