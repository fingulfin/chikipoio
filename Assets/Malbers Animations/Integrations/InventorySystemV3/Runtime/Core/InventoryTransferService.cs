namespace MalbersAnimations.InventorySystem.V3
{
    public static class InventoryTransferService
    {
        public static InventoryOperationResult TransferToSlot(
            InventoryContainer source,
            InventoryContainer destination,
            int sourceSlotIndex,
            int destinationSlotIndex,
            int quantity = 0)
        {
            if (source == null || destination == null || source == destination)
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Two different containers are required.");
            InventorySlotState sourceSlot = source.GetSlot(sourceSlotIndex);
            InventorySlotState destinationSlot = destination.GetSlot(destinationSlotIndex);
            if (sourceSlot == null || destinationSlot == null)
                return InventoryOperationResult.Failure(InventoryOperationCode.InvalidSlot, "Source or destination slot is invalid.");
            if (sourceSlot.IsEmpty)
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "The source slot is empty.");

            int requested = quantity <= 0 ? sourceSlot.Quantity : System.Math.Min(quantity, sourceSlot.Quantity);
            InventoryContainer sourceCandidate = source.CreateWorkingCopy();
            InventoryContainer destinationCandidate = destination.CreateWorkingCopy();
            InventorySlotState candidateSource = sourceCandidate.GetSlot(sourceSlotIndex);
            InventorySlotState candidateDestination = destinationCandidate.GetSlot(destinationSlotIndex);
            int moved;

            if (candidateDestination.IsEmpty)
            {
                moved = requested;
                Copy(candidateSource, candidateDestination, moved);
                Reduce(candidateSource, moved);
            }
            else if (candidateSource.Definition.ItemId == candidateDestination.Definition.ItemId &&
                     candidateSource.Definition.Stackable)
            {
                moved = System.Math.Min(requested,
                    candidateDestination.Definition.StackLimit - candidateDestination.Quantity);
                if (moved <= 0)
                    return InventoryOperationResult.Failure(InventoryOperationCode.InventoryFull, "The destination stack is full.");
                candidateDestination.Quantity += moved;
                Reduce(candidateSource, moved);
            }
            else
            {
                if (requested != candidateSource.Quantity)
                    return InventoryOperationResult.Failure(InventoryOperationCode.NoChange,
                        "A partial stack cannot be swapped with a different item.");
                Swap(candidateSource, candidateDestination);
                moved = requested;
            }

            if (destination.ExceedsWeightLimit(destinationCandidate.TotalWeight, destination.TotalWeight))
                return InventoryOperationResult.Failure(InventoryOperationCode.TooHeavy,
                    InventoryLocalization.Get("inventory-v3.weight.too-heavy-short", "Too heavy to carry."));

            string sourceError = string.Empty;
            string destinationError = string.Empty;
            if (!ValidateCandidate(sourceCandidate, out sourceError) ||
                !ValidateCandidate(destinationCandidate, out destinationError))
                return InventoryOperationResult.Failure(InventoryOperationCode.InventoryFull,
                    string.IsNullOrEmpty(sourceError) ? destinationError : sourceError);

            var sourceBefore = source.Capture();
            if (!source.TryRestore(sourceCandidate.Capture(), out string commitError))
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, commitError);
            if (!destination.TryRestore(destinationCandidate.Capture(), out commitError))
            {
                source.TryRestore(sourceBefore, out _);
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, commitError);
            }

            return new InventoryOperationResult(
                moved == requested ? InventoryOperationCode.Success : InventoryOperationCode.Partial,
                moved,
                moved == requested ? string.Empty : "Only part of the requested stack could be transferred.");
        }

        public static InventoryOperationResult Transfer(
            InventoryContainer source,
            InventoryContainer destination,
            int sourceSlotIndex,
            int quantity)
        {
            if (source == null || destination == null || source == destination)
            {
                return InventoryOperationResult.Failure(
                    InventoryOperationCode.NoChange, "Two different inventory containers are required.");
            }

            InventorySlotState sourceSlot = source.GetSlot(sourceSlotIndex);
            if (sourceSlot == null || sourceSlot.IsEmpty)
            {
                return InventoryOperationResult.Failure(
                    InventoryOperationCode.InvalidSlot, "A populated source slot is required.");
            }

            // A non-stackable item is one physical instance: move it exactly so its identity, durability and
            // acquisition order survive the transfer instead of being reset by a definition-only Add.
            if (!sourceSlot.Definition.Stackable)
            {
                InventoryItemState exact = InventoryItemState.FromSlot(sourceSlot);
                InventoryOperationResult insert = destination.TryInsertExisting(exact, out _);
                if (!insert.Succeeded || insert.QuantityChanged <= 0)
                {
                    return insert;
                }

                InventoryOperationResult removeExact = source.RemoveInstance(exact.InstanceId);
                if (!removeExact.Succeeded)
                {
                    // Roll back the exact instance we just inserted — never by item id, which could pick another copy.
                    destination.RemoveInstance(exact.InstanceId);
                    return InventoryOperationResult.Failure(
                        InventoryOperationCode.NoChange, "Transfer was rolled back because the source changed.");
                }

                return InventoryOperationResult.Success(1);
            }

            int requested = quantity <= 0 ? sourceSlot.Quantity : System.Math.Min(quantity, sourceSlot.Quantity);
            int addable = destination.GetAddableQuantity(sourceSlot.Definition);
            int transferable = System.Math.Min(requested, addable);
            if (transferable <= 0)
            {
                return InventoryOperationResult.Failure(
                    InventoryOperationCode.InventoryFull, "The destination inventory has no room for this item.");
            }

            InventoryOperationResult addResult = destination.Add(sourceSlot.Definition, transferable);
            if (!addResult.Succeeded || addResult.QuantityChanged <= 0)
            {
                return addResult;
            }

            InventoryOperationResult removeResult = source.RemoveAt(sourceSlotIndex, addResult.QuantityChanged);
            if (!removeResult.Succeeded)
            {
                destination.Remove(sourceSlot.Definition.ItemId, addResult.QuantityChanged);
                return InventoryOperationResult.Failure(
                    InventoryOperationCode.NoChange, "Transfer was rolled back because the source changed.");
            }

            return new InventoryOperationResult(
                addResult.QuantityChanged == requested ? InventoryOperationCode.Success : InventoryOperationCode.Partial,
                addResult.QuantityChanged,
                addResult.QuantityChanged == requested ? string.Empty : "Only part of the requested stack could be transferred.");
        }

        /// <summary>
        /// Moves every stack in <paramref name="source"/> that matches <paramref name="include"/> (all stacks when null)
        /// into <paramref name="destination"/>. Stacks that merge into an existing destination stack go first, so free
        /// slots are spent last. Each stack moves through <see cref="Transfer"/>, so nothing is lost: whatever fits moves
        /// and the rest stays where it was. Succeeds with Partial when some matching stacks stayed.
        /// </summary>
        public static InventoryOperationResult TransferAll(
            InventoryContainer source,
            InventoryContainer destination,
            System.Func<InventoryItemDefinition, bool> include,
            out int movedStacks,
            out int remainingStacks)
        {
            movedStacks = 0;
            remainingStacks = 0;
            if (source == null || destination == null || source == destination)
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Two different inventory containers are required.");

            var merging = new System.Collections.Generic.List<int>();
            var fresh = new System.Collections.Generic.List<int>();
            for (int i = 0; i < source.Capacity; i++)
            {
                InventorySlotState slot = source.GetSlot(i);
                if (slot == null || slot.IsEmpty || (include != null && !include(slot.Definition))) continue;
                bool merges = slot.Definition.Stackable && destination.GetTotalQuantity(slot.Definition.ItemId) > 0;
                (merges ? merging : fresh).Add(i);
            }
            if (merging.Count + fresh.Count == 0)
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "There is nothing to move.");

            int moved = 0;
            merging.AddRange(fresh);
            foreach (int index in merging)
            {
                InventorySlotState slot = source.GetSlot(index);
                if (slot == null || slot.IsEmpty) continue;
                int before = slot.Quantity;
                InventoryOperationResult result = Transfer(source, destination, index, 0);
                if (result.Succeeded && result.QuantityChanged > 0)
                {
                    moved += result.QuantityChanged;
                    if (result.QuantityChanged >= before) movedStacks++;
                    else remainingStacks++;
                }
                else
                {
                    remainingStacks++;
                }
            }

            if (moved <= 0)
                return InventoryOperationResult.Failure(InventoryOperationCode.InventoryFull, "There is no room for these items.");
            return remainingStacks == 0
                ? InventoryOperationResult.Success(moved)
                : new InventoryOperationResult(InventoryOperationCode.Partial, moved,
                    remainingStacks == 1 ? "1 stack did not fit." : remainingStacks + " stacks did not fit.");
        }

        private static bool ValidateCandidate(InventoryContainer candidate, out string error)
        {
            InventoryContainer validator = candidate.CreateEmptyWithSameRules();
            return validator.TryRestore(candidate.Capture(), out error);
        }

        private static void Copy(InventorySlotState source, InventorySlotState destination, int quantity)
        {
            destination.Definition = source.Definition;
            destination.Quantity = quantity;
            destination.Durability = source.Durability;
            destination.AcquiredOrder = source.AcquiredOrder;
            destination.InstanceId = quantity == source.Quantity ? source.InstanceId : string.Empty;
            destination.Modifications = quantity == source.Quantity ? source.Modifications : InventoryItemModifications.None;
        }

        private static void Reduce(InventorySlotState slot, int quantity)
        {
            slot.Quantity -= quantity;
            if (slot.Quantity <= 0) slot.Clear();
        }

        private static void Swap(InventorySlotState left, InventorySlotState right)
        {
            InventoryItemDefinition definition = left.Definition;
            int quantity = left.Quantity;
            int durability = left.Durability;
            long acquiredOrder = left.AcquiredOrder;
            string instanceId = left.InstanceId;
            InventoryItemModifications modifications = left.Modifications;
            left.Definition = right.Definition;
            left.Quantity = right.Quantity;
            left.Durability = right.Durability;
            left.AcquiredOrder = right.AcquiredOrder;
            left.InstanceId = right.InstanceId;
            left.Modifications = right.Modifications;
            right.Definition = definition;
            right.Quantity = quantity;
            right.Durability = durability;
            right.AcquiredOrder = acquiredOrder;
            right.InstanceId = instanceId;
            right.Modifications = modifications;
        }
    }
}
