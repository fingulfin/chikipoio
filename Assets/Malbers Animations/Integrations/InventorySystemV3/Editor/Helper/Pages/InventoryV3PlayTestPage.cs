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
    /// <summary>Play Test: while the game runs, give items and money, apply status effects, open any screen and watch the bag.</summary>
    public sealed class InventoryV3PlayTestPage : InventoryV3HelperPage
    {
        public const string PageId = "playtest";

        private InventoryItemDefinition giveItem;
        private int giveQuantity = 1;
        private string message;
        private VisualElement actions;
        private InventoryV3HelperSection body, live;
        private int lastBagHash;

        public override string Id => PageId;
        public override string Title => "Play Test";
        public override string Icon => "play";
        public override InventoryV3HelperGroup Group => InventoryV3HelperGroup.CheckAndTest;

        protected override void BuildPage()
        {
            Content.Add(Header("Play Test", "Try things out while the game runs: give items and money, apply status effects and open any screen.", out actions));
            body = Section(FillBody);
            live = Section(FillLive);
        }

        public override void Refresh()
        {
            actions.Clear();
            if (EditorApplication.isPlaying)
                actions.Add(InventoryV3HelperUI.Btn("Stop", () => EditorApplication.isPlaying = false, icon: "x"));
            else
                actions.Add(InventoryV3HelperUI.Btn("Play", () => EditorApplication.isPlaying = true, InventoryV3HelperButton.Primary, icon: "play"));
            body.Rebuild();
            live.Rebuild();
        }

        public override void PlayModeTick()
        {
            int hash = BagHash();
            if (hash == lastBagHash) return;
            lastBagHash = hash;
            live.Rebuild();
        }

        public override IEnumerable<InventoryV3HelperCommand> Commands
        {
            get
            {
                yield return new InventoryV3HelperCommand("THINGS TO DO", "Give the player an item (Play Mode)", "Play Test", "plus", () => Frame.Select(PageId), "cheat test add spawn give");
                yield return new InventoryV3HelperCommand("THINGS TO DO", "Try a status effect on the player (Play Mode)", "Play Test", "flame", () => Frame.Select(PageId), "burning frozen poison haste test");
            }
        }

        private static InventoryV3Controller Core => Object.FindAnyObjectByType<InventoryV3Controller>();

        // Puts the reaction's first part on the target, then its second (a weapon-hit reaction gets a struck notice), so it happens.
        private static string TriggerReaction(InventoryStatusReaction reaction, GameObject target)
        {
            if (reaction == null || target == null) return "No player.";
            InventoryStatusEffectCatalog catalog = InventoryV3StatusEffectLibrary.Catalog;
            InventoryStatusEffectDefinition first = reaction.HasEffect ?? catalog?.Effects.FirstOrDefault(effect => effect != null && effect.HasTag(reaction.HasTag));
            if (first == null) return $"{reaction.DisplayName}: no effect has the tag {reaction.HasTag}.";
            InventoryStatusEffects.Apply(target, new InventoryStatusEffectApplication(first, 1f, Mathf.Max(first.Duration, 5f)), "helper:reaction");
            if (reaction.Trigger == InventoryStatusReactionTrigger.WeaponHit)
            {
                InventoryStatusEffects.GetOrAddReceiver(target)?.NotifyStruck(null);
                return $"{reaction.DisplayName}: {first.DisplayName}, then a hit.";
            }
            InventoryStatusEffectDefinition second = reaction.ReceivesEffect ?? catalog?.Effects.FirstOrDefault(effect => effect != null && effect.HasTag(reaction.ReceivesTag));
            if (second == null) return $"{reaction.DisplayName}: no effect has the tag {reaction.ReceivesTag}.";
            InventoryStatusApplyResult result = InventoryStatusEffects.Apply(target, new InventoryStatusEffectApplication(second), "helper:reaction");
            return $"{reaction.DisplayName}: {first.DisplayName}, then {second.DisplayName} ({result}).";
        }

        private static GameObject Player()
        {
            GameObject player = InventoryV3OneClickSetup.FindPlayer(SceneManager.GetActiveScene(), out _);
            return player;
        }

        private void FillBody(VisualElement host)
        {
            if (!EditorApplication.isPlaying)
            {
                VisualElement idle = InventoryV3HelperUI.Panel("Not playing");
                idle.Add(InventoryV3HelperUI.Note("Press Play to use these tools. Your changes in Play Mode are thrown away when you stop, except the saved game, which uses your real save file."));
                idle.Add(InventoryV3HelperUI.Btn("Play", () => EditorApplication.isPlaying = true, InventoryV3HelperButton.Primary, icon: "play"));
                host.Add(idle);
                return;
            }

            InventoryV3Controller core = Core;
            if (core == null)
            {
                host.Add(InventoryV3HelperUI.Panel("No inventory in this scene").WithNote("Stop, then use One-Click Setup on Home."));
                return;
            }
            if (!string.IsNullOrEmpty(message))
            {
                VisualElement note = InventoryV3HelperUI.Panel("Done");
                note.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, message, null));
                host.Add(note);
            }

            var split = InventoryV3HelperUI.Box("hlp-split");
            // Give items.
            VisualElement give = InventoryV3HelperUI.Panel("Give items");
            give.AddToClassList("hlp-split-main");
            var item = new ObjectField { objectType = typeof(InventoryItemDefinition), allowSceneObjects = false, value = giveItem };
            item.RegisterValueChangedCallback(change => giveItem = change.newValue as InventoryItemDefinition);
            give.Add(InventoryV3HelperUI.Field("Item", item));
            var quantity = new IntegerField { value = giveQuantity };
            quantity.RegisterValueChangedCallback(change => giveQuantity = Mathf.Max(1, change.newValue));
            var giveRow = InventoryV3HelperUI.Box("hlp-field");
            giveRow.Add(InventoryV3HelperUI.Text("How many", "hlp-field-label"));
            quantity.style.width = 70;
            giveRow.Add(quantity);
            giveRow.Add(InventoryV3HelperUI.Btn("Give to player", () => Give(core, giveItem, giveQuantity), InventoryV3HelperButton.Primary, icon: "plus"));
            give.Add(giveRow);
            var quick = InventoryV3HelperUI.Box("hlp-chiprow");
            quick.Add(InventoryV3HelperUI.Btn("10 of every material", () => GiveCategory(core, InventoryItemCategory.Resource, 10), InventoryV3HelperButton.Link, true));
            quick.Add(InventoryV3HelperUI.Btn("5 of every consumable", () => GiveCategory(core, InventoryItemCategory.Consumable, 5), InventoryV3HelperButton.Link, true));
            quick.Add(InventoryV3HelperUI.Btn("One of each weapon and armour", () => { GiveCategory(core, InventoryItemCategory.Weapon, 1); GiveCategory(core, InventoryItemCategory.Armour, 1); }, InventoryV3HelperButton.Link, true));
            give.Add(quick);
            split.Add(give);

            // Money.
            VisualElement money = InventoryV3HelperUI.Panel("Money");
            money.AddToClassList("hlp-split-side");
            InventoryCurrencyAccount wallet = core.GetComponentInParent<Canvas>()?.GetComponentInChildren<InventoryCurrencyAccount>(true) ?? Object.FindAnyObjectByType<InventoryCurrencyAccount>();
            if (wallet?.Ledger == null) money.Add(InventoryV3HelperUI.Note("No wallet found."));
            else
                foreach (InventoryCurrencyDefinition currency in wallet.Currencies.Where(value => value != null))
                {
                    InventoryCurrencyDefinition captured = currency;
                    var row = InventoryV3HelperUI.Box("hlp-field");
                    row.Add(InventoryV3HelperUI.Text($"{InventoryV3ContentTypes.DisplayName(currency)}  {wallet.Ledger.GetBalance(currency.CurrencyId)}", "hlp-field-label"));
                    row.Add(InventoryV3HelperUI.Btn("+100", () => { wallet.Ledger.Add(captured.CurrencyId, 100, "Helper play test"); body.Rebuild(); }, small: true));
                    row.Add(InventoryV3HelperUI.Btn("+1000", () => { wallet.Ledger.Add(captured.CurrencyId, 1000, "Helper play test"); body.Rebuild(); }, small: true));
                    money.Add(row);
                }
            split.Add(money);
            host.Add(split);

            // Status effects.
            GameObject player = Player();
            VisualElement effects = InventoryV3HelperUI.Panel("Status effects on the player", out Label meta);
            meta.text = player != null ? player.name : "No player found";
            var chips = InventoryV3HelperUI.Box("hlp-chiprow");
            IEnumerable<InventoryStatusEffectDefinition> known = InventoryV3StatusEffectLibrary.Catalog != null
                ? InventoryV3StatusEffectLibrary.Catalog.Effects
                : InventoryV3ProjectAuditService.FindContent(InventoryV3ContentKind.StatusEffects).OfType<InventoryStatusEffectDefinition>();
            foreach (InventoryStatusEffectDefinition effect in known.Where(value => value != null))
            {
                InventoryStatusEffectDefinition captured = effect;
                Button chip = InventoryV3HelperUI.Btn(effect.DisplayName, () =>
                {
                    InventoryStatusApplyResult result = InventoryStatusEffects.Apply(player, new InventoryStatusEffectApplication(captured), "helper:playtest");
                    message = $"{captured.DisplayName} on {player.name}: {result}.";
                    body.Rebuild();
                }, small: true);
                chip.SetEnabled(player != null);
                chips.Add(chip);
            }
            effects.Add(chips);
            InventoryStatusReceiver receiver = player != null ? player.GetComponent<InventoryStatusReceiver>() : null;
            if (receiver != null && receiver.ActiveEffects.Count > 0)
            {
                foreach (InventoryActiveStatusEffect active in receiver.ActiveEffects)
                    effects.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Info, active.Definition.DisplayName,
                        active.IsPermanent ? "Until removed" : $"{active.TimeLeft:0.0} s left" + (active.Stacks > 1 ? $" · ×{active.Stacks}" : string.Empty)));
                effects.Add(InventoryV3HelperUI.Btn("Clear all", () => { receiver.Clear(); body.Rebuild(); }, InventoryV3HelperButton.Link, true));
            }
            host.Add(effects);

            // Reactions: set each one off on the player (its first part, then its second).
            IReadOnlyList<InventoryStatusReaction> reactions = InventoryV3StatusEffectLibrary.Catalog != null
                ? InventoryV3StatusEffectLibrary.Catalog.Reactions : System.Array.Empty<InventoryStatusReaction>();
            VisualElement reactionPanel = InventoryV3HelperUI.Panel("Reactions", out Label reactionMeta);
            reactionMeta.text = reactions.Count + " in the status catalog";
            foreach (InventoryStatusReaction reaction in reactions.Where(value => value != null))
            {
                InventoryStatusReaction captured = reaction;
                var row = InventoryV3HelperUI.Box("hlp-field");
                row.Add(InventoryV3HelperUI.Text($"{reaction.DisplayName}: {reaction.HasLabel} + {reaction.ReceivesLabel}", "hlp-field-label"));
                Button trigger = InventoryV3HelperUI.Btn("Set it off on me", () =>
                {
                    message = TriggerReaction(captured, player);
                    body.Rebuild();
                }, small: true);
                trigger.SetEnabled(player != null);
                row.Add(trigger);
                reactionPanel.Add(row);
            }
            if (reactions.Count == 0) reactionPanel.Add(InventoryV3HelperUI.Note("No reactions yet. Apply Demo Status Effects adds the five demo reactions."));
            host.Add(reactionPanel);

            // Open a screen.
            VisualElement open = InventoryV3HelperUI.Panel("Open a screen");
            var buttons = InventoryV3HelperUI.Box("hlp-chiprow");
            InventoryWindowController window = Object.FindAnyObjectByType<InventoryWindowController>(FindObjectsInactive.Include);
            if (window != null) buttons.Add(InventoryV3HelperUI.Btn("Bag", window.Open, small: true));
            InventoryFeatureShowcaseController features = Object.FindAnyObjectByType<InventoryFeatureShowcaseController>(FindObjectsInactive.Include);
            foreach (InventoryCraftingStation station in Object.FindObjectsByType<InventoryCraftingStation>())
                buttons.Add(InventoryV3HelperUI.Btn(station.name, station.Open, small: true));
            if (features != null)
                foreach (InventoryVendor vendor in Object.FindObjectsByType<InventoryVendor>())
                {
                    InventoryVendor captured = vendor;
                    buttons.Add(InventoryV3HelperUI.Btn(vendor.name, () => features.OpenVendor(captured), small: true));
                }
            foreach (InventoryChest chest in Object.FindObjectsByType<InventoryChest>())
                buttons.Add(InventoryV3HelperUI.Btn(chest.name, chest.Open, small: true));
            open.Add(buttons);
            open.Add(InventoryV3HelperUI.Note("Click the Game view afterwards so it gets keyboard and gamepad input."));
            host.Add(open);

            // Saved game.
            InventoryPersistenceCoordinator saves = Object.FindAnyObjectByType<InventoryPersistenceCoordinator>();
            if (saves != null)
            {
                VisualElement save = InventoryV3HelperUI.Panel("Saved game");
                save.Add(InventoryV3HelperUI.Note("Play Mode uses your real save file. Start over resets the inventory, chests and wallets to how the scene sets them up, and saves that."));
                var row = InventoryV3HelperUI.Box("hlp-chiprow");
                row.Add(InventoryV3HelperUI.Btn("Save now", () => { message = "Saved: " + saves.Save(); body.Rebuild(); }, small: true, icon: "save"));
                row.Add(InventoryV3HelperUI.Btn("Start over…", () =>
                {
                    if (!EditorUtility.DisplayDialog("Start over", "Reset the saved game to the scene's starting state?", "Start over", "Cancel")) return;
                    message = "Reset: " + saves.ResetAndSave();
                    body.Rebuild();
                }, InventoryV3HelperButton.Danger, true));
                save.Add(row);
                host.Add(save);
            }
        }

        private void Give(InventoryV3Controller core, InventoryItemDefinition item, int quantity)
        {
            if (item == null) { message = "Pick an item first."; body.Rebuild(); return; }
            InventoryOperationResult result = core.AddItem(item, quantity);
            message = result.Succeeded ? $"Gave {InventoryV3ContentTypes.DisplayName(item)} ×{result.QuantityChanged}."
                : $"Couldn't give {InventoryV3ContentTypes.DisplayName(item)}: {ObjectNames.NicifyVariableName(result.Code.ToString()).ToLowerInvariant()}.";
            body.Rebuild();
        }

        private void GiveCategory(InventoryV3Controller core, InventoryItemCategory category, int quantity)
        {
            int given = 0;
            foreach (InventoryItemDefinition item in InventoryV3ProjectAuditService.FindContent(InventoryV3ContentKind.Items).OfType<InventoryItemDefinition>()
                         .Where(value => value.Category == category))
                if (core.AddItem(item, quantity).Succeeded) given++;
            message = $"Gave {given} kind{(given == 1 ? string.Empty : "s")} of {ObjectNames.NicifyVariableName(category.ToString()).ToLowerInvariant()}.";
            body.Rebuild();
        }

        private static int BagHash()
        {
            InventoryContainer container = EditorApplication.isPlaying ? Core?.Container : null;
            if (container == null) return 0;
            int hash = container.Capacity;
            for (int i = 0; i < container.Capacity; i++)
            {
                InventorySlotState slot = container.GetSlot(i);
                hash = hash * 31 + (slot == null || slot.IsEmpty ? 0 : slot.Definition.GetEntityId().GetHashCode() * 7 + slot.Quantity);
            }
            return hash;
        }

        private void FillLive(VisualElement host)
        {
            InventoryContainer container = EditorApplication.isPlaying ? Core?.Container : null;
            if (container == null) return;
            VisualElement panel = InventoryV3HelperUI.Panel("The player's bag", out Label meta);
            meta.text = $"{container.OccupiedSlotCount} of {container.Capacity} slots · live";
            var grid = InventoryV3HelperUI.Box("hlp-bag");
            for (int i = 0; i < container.Capacity; i++)
            {
                InventorySlotState slot = container.GetSlot(i);
                var cell = InventoryV3HelperUI.Box("hlp-slot");
                if (slot != null && !slot.IsEmpty)
                {
                    cell.tooltip = InventoryV3ContentTypes.DisplayName(slot.Definition);
                    if (slot.Definition.Icon != null) cell.style.backgroundImage = new StyleBackground(slot.Definition.Icon);
                    if (slot.Quantity > 1) cell.Add(InventoryV3HelperUI.Text(slot.Quantity.ToString(), "hlp-slot-qty"));
                    InventoryItemDefinition captured = slot.Definition;
                    cell.RegisterCallback<ClickEvent>(_ => InventoryV3HelperUI.Select(captured));
                }
                grid.Add(cell);
            }
            panel.Add(grid);
            host.Add(panel);
        }
    }

    internal static class InventoryV3HelperPanelExtensions
    {
        public static VisualElement WithNote(this VisualElement panel, string note)
        {
            panel.Add(InventoryV3HelperUI.Note(note));
            return panel;
        }

    }
}
