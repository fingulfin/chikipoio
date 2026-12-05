using System;
using System.Collections.Generic;
using System.Linq;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventorySocketAction
    {
        SocketGem,
        RemoveGem,
        PlaceRune
    }

    /// <summary>One thing that can be done to an item's sockets or rune slots.</summary>
    public readonly struct InventorySocketChoice
    {
        public InventorySocketChoice(InventorySocketAction action, int socket, InventorySocketableDefinition socketable)
        {
            Action = action;
            Socket = socket;
            Socketable = socketable;
        }

        public InventorySocketAction Action { get; }
        /// <summary>The gem socket (−1 for runes).</summary>
        public int Socket { get; }
        public InventorySocketableDefinition Socketable { get; }

        public string Label => Action switch
        {
            InventorySocketAction.SocketGem => $"Socket {Socketable.DisplayName}",
            InventorySocketAction.RemoveGem => $"Remove {Socketable.DisplayName}",
            _ => $"Place rune {Socketable.DisplayName}"
        };
    }

    /// <summary>
    /// Gem sockets and rune slots. Gems go into the first empty socket and can be removed for the catalog's fee (the gem
    /// comes back). Runes fill rune slots in order and are permanent, so placing one needs confirmation; rune words are
    /// evaluated on the exact sequence for the item's slot and category.
    /// </summary>
    public sealed class InventorySocketingService
    {
        /// <summary>Everything possible for this item with what the inventory holds.</summary>
        public List<InventorySocketChoice> Choices(InventoryContainer inventory, int slotIndex, InventoryModificationCatalog catalog)
        {
            var choices = new List<InventorySocketChoice>();
            if (!InventoryItemOperations.TryGetSlot(inventory, slotIndex, out InventorySlotState slot) || catalog == null) return choices;
            InventoryItemDefinition item = slot.Definition;
            InventoryItemModifications mods = slot.Modifications;
            List<InventorySocketableDefinition> owned = catalog.Socketables
                .Where(value => value != null && value.Item != null && inventory.GetTotalQuantity(value.Item.ItemId) > 0)
                .ToList();

            int empty = FirstEmptySocket(item, mods);
            if (empty >= 0)
                foreach (InventorySocketableDefinition gem in owned.Where(value => value.Kind == InventorySocketableKind.Gem))
                    choices.Add(new InventorySocketChoice(InventorySocketAction.SocketGem, empty, gem));
            for (int socket = 0; socket < Math.Min(item.SocketCount, mods.GemIds.Count); socket++)
            {
                InventorySocketableDefinition gem = catalog.GetSocketable(mods.GemIds[socket]);
                if (gem != null) choices.Add(new InventorySocketChoice(InventorySocketAction.RemoveGem, socket, gem));
            }

            if (mods.RuneIds.Count < item.RuneSlotCount)
                foreach (InventorySocketableDefinition rune in owned.Where(value => value.Kind == InventorySocketableKind.Rune))
                    choices.Add(new InventorySocketChoice(InventorySocketAction.PlaceRune, -1, rune));
            return choices;
        }

        public InventoryItemOperationPreview Preview(InventoryContainer inventory, int slotIndex, InventorySocketChoice choice,
            InventoryModificationCatalog catalog, InventoryCurrencyLedger ledger)
        {
            InventoryItemOperations.TryGetSlot(inventory, slotIndex, out InventorySlotState slot);
            var preview = new InventoryItemOperationPreview(slotIndex, slot);
            if (slot == null) return preview.Block(InventoryStationBlockReason.InvalidRequest, "Select an item.");
            InventoryItemDefinition item = slot.Definition;
            InventoryItemModifications mods = slot.Modifications;
            InventorySocketableDefinition socketable = choice.Socketable;
            if (catalog == null || socketable == null || socketable.Item == null)
                return preview.Block(InventoryStationBlockReason.NotEligible, "Choose a gem or rune.");

            switch (choice.Action)
            {
                case InventorySocketAction.SocketGem:
                    if (socketable.Kind != InventorySocketableKind.Gem) return preview.Block(InventoryStationBlockReason.NotEligible, "That is not a gem.");
                    if (choice.Socket < 0 || choice.Socket >= item.SocketCount || !IsEmptySocket(mods, choice.Socket))
                        return preview.Block(InventoryStationBlockReason.NotEligible, $"{item.DisplayName} has no empty socket.");
                    InventoryItemOperations.AddMaterials(preview, inventory, new[] { new InventoryRecipeIngredient(socketable.Item, 1) }, 1, null);
                    preview.Facts.Add($"Socket {choice.Socket + 1}: {socketable.DisplayName}  ·  {socketable.Stats.Summary()}");
                    preview.Facts.Add($"Removing it later costs {catalog.UnsocketCost} {catalog.UnsocketCurrency?.DisplayName ?? string.Empty}".TrimEnd());
                    break;
                case InventorySocketAction.RemoveGem:
                    if (choice.Socket < 0 || choice.Socket >= mods.GemIds.Count || mods.GemIds[choice.Socket] != socketable.SocketableId)
                        return preview.Block(InventoryStationBlockReason.NotEligible, "That socket does not hold this gem.");
                    InventoryItemOperations.AddCost(preview, ledger, catalog.UnsocketCurrency, catalog.UnsocketCost);
                    preview.Outputs.Add(new InventoryOutputPreview(socketable.Item, 1, 1, 1f, false));
                    if (inventory.GetAddableQuantity(socketable.Item) < 1)
                        preview.Block(InventoryStationBlockReason.InventoryFull, $"There is no room for the {socketable.DisplayName}.");
                    preview.Facts.Add($"Socket {choice.Socket + 1} becomes empty; the gem returns to your bag");
                    break;
                default:
                    if (socketable.Kind != InventorySocketableKind.Rune) return preview.Block(InventoryStationBlockReason.NotEligible, "That is not a rune.");
                    if (mods.RuneIds.Count >= item.RuneSlotCount)
                        return preview.Block(InventoryStationBlockReason.NotEligible, $"{item.DisplayName} has no free rune slot.");
                    InventoryItemOperations.AddMaterials(preview, inventory, new[] { new InventoryRecipeIngredient(socketable.Item, 1) }, 1, null);
                    var after = mods.RuneIds.Concat(new[] { socketable.SocketableId }).ToList();
                    preview.Facts.Add($"Rune slot {after.Count} of {item.RuneSlotCount}: {socketable.DisplayName}  ·  {socketable.Stats.Summary()}");
                    InventoryRuneWordDefinition spelled = catalog.GetRuneWord(item, after);
                    if (spelled != null) preview.Facts.Add($"Spells {spelled.DisplayName}: {spelled.WordBonus.Summary()}");
                    else
                    {
                        List<InventoryRuneWordDefinition> possible = catalog.PossibleRuneWords(item, after).ToList();
                        preview.Facts.Add(possible.Count > 0
                            ? "Could become " + string.Join(", ", possible.Select(word => $"{word.DisplayName} ({string.Join(" · ", word.Sequence.Select(rune => rune.Glyph))})"))
                            : "No rune word starts this way on this item");
                    }

                    preview.Warnings.Add("Runes are permanent: this one can never be removed.");
                    preview.RequiresConfirmation = true;
                    break;
            }

            return preview;
        }

        public InventoryStationOperationResult Execute(InventoryContainer inventory, int slotIndex, InventorySocketChoice choice,
            InventoryModificationCatalog catalog, InventoryCurrencyLedger ledger)
        {
            InventoryItemOperationPreview preview = Preview(inventory, slotIndex, choice, catalog, ledger);
            if (!preview.CanExecute) return InventoryStationOperationResult.Failure(preview.BlockReason, preview.ReasonText);
            InventorySlotState slot = inventory.GetSlot(slotIndex);
            string name = slot.Definition.DisplayName;
            InventoryItemModifications mods = slot.Modifications;
            InventorySocketableDefinition socketable = choice.Socketable;
            var transaction = new InventoryStationTransaction(inventory, ledger);
            InventoryContainer working = transaction.Working;
            string message;
            switch (choice.Action)
            {
                case InventorySocketAction.SocketGem:
                    working.Remove(socketable.Item.ItemId, 1);
                    working.SetModifications(slot.InstanceId, mods.WithGem(choice.Socket, socketable.SocketableId));
                    message = $"{socketable.DisplayName} set in {name}";
                    break;
                case InventorySocketAction.RemoveGem:
                    working.SetModifications(slot.InstanceId, mods.WithGem(choice.Socket, string.Empty));
                    if (working.Add(socketable.Item, 1).QuantityChanged != 1)
                        return InventoryStationOperationResult.Failure(InventoryStationBlockReason.InventoryFull, "There is no room for the gem.");
                    foreach (InventoryCurrencyCostStatus cost in preview.Costs) transaction.AddCharge(cost.Currency.CurrencyId, cost.Amount);
                    message = $"{socketable.DisplayName} removed from {name}";
                    break;
                default:
                    working.Remove(socketable.Item.ItemId, 1);
                    InventoryItemModifications runed = mods.WithRuneAdded(socketable.SocketableId);
                    working.SetModifications(slot.InstanceId, runed);
                    InventoryRuneWordDefinition spelled = catalog.GetRuneWord(slot.Definition, runed.RuneIds);
                    message = spelled != null ? $"{name} now spells {spelled.DisplayName}" : $"Rune {socketable.DisplayName} placed in {name}";
                    break;
            }

            return transaction.TryCommit("Sockets", out string error)
                ? InventoryStationOperationResult.Success(message)
                : InventoryStationOperationResult.Failure(InventoryStationBlockReason.Currency, error);
        }

        private static bool IsEmptySocket(InventoryItemModifications mods, int socket) =>
            socket >= mods.GemIds.Count || string.IsNullOrEmpty(mods.GemIds[socket]);

        private static int FirstEmptySocket(InventoryItemDefinition item, InventoryItemModifications mods)
        {
            for (int socket = 0; socket < item.SocketCount; socket++)
                if (IsEmptySocket(mods, socket)) return socket;
            return -1;
        }
    }
}
