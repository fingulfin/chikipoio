using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Why a station operation cannot run. <see cref="None"/> means it can.</summary>
    public enum InventoryStationBlockReason
    {
        None,
        InvalidRequest,
        NotLearned,
        WrongStation,
        StationTier,
        MissingItems,
        Currency,
        InventoryFull,
        // Appended: never reorder.
        QueueFull,
        NotQueueable,
        NotEligible,
        Equipped,
        NeedsConfirmation
    }

    /// <summary>
    /// Optional crafting progression supplied by the consuming game. Inventory V3 stores no XP or levels; with no
    /// provider, progression information is simply absent.
    /// </summary>
    public interface IInventoryCraftingProgression
    {
        int GetLevel(string disciplineId);
        void AwardXp(string disciplineId, int xp);
        /// <summary>
        /// Extra quality for crafts in this discipline, as a fraction (0.1 = +10%). It scales byproduct chances, so skilled
        /// crafters find more. Return 0 for none.
        /// </summary>
        float GetQualityBonus(string disciplineId);
    }

    /// <summary>Everything a craft needs. Only Recipe, RecipeBook, Inventory, and Quantity are required.</summary>
    public readonly struct InventoryCraftRequest
    {
        public InventoryCraftRequest(
            InventoryRecipeDefinition recipe,
            InventoryRecipeBook recipeBook,
            InventoryContainer inventory,
            int quantity,
            bool perfect = false,
            Predicate<string> isInstanceReserved = null,
            InventoryCurrencyLedger ledger = null,
            InventoryStationType station = null,
            int stationTier = 1,
            Random random = null,
            IInventoryCraftingProgression progression = null)
        {
            Recipe = recipe;
            RecipeBook = recipeBook;
            Inventory = inventory;
            Quantity = quantity;
            Perfect = perfect;
            IsInstanceReserved = isInstanceReserved;
            Ledger = ledger;
            Station = station;
            StationTier = stationTier;
            Random = random;
            Progression = progression;
        }

        public InventoryRecipeDefinition Recipe { get; }
        public InventoryRecipeBook RecipeBook { get; }
        public InventoryContainer Inventory { get; }
        public int Quantity { get; }
        public bool Perfect { get; }
        /// <summary>Instances that must never be consumed, such as equipped items.</summary>
        public Predicate<string> IsInstanceReserved { get; }
        /// <summary>Required only when the recipe has currency costs.</summary>
        public InventoryCurrencyLedger Ledger { get; }
        /// <summary>Null crafts without a station (the legacy cooking screen).</summary>
        public InventoryStationType Station { get; }
        public int StationTier { get; }
        /// <summary>Byproduct rolls. Null uses a time-seeded generator.</summary>
        public Random Random { get; }
        public IInventoryCraftingProgression Progression { get; }

        public InventoryCraftRequest WithQuantity(int quantity) => new InventoryCraftRequest(Recipe, RecipeBook, Inventory,
            quantity, Perfect, IsInstanceReserved, Ledger, Station, StationTier, Random, Progression);
    }

    public readonly struct InventoryIngredientStatus
    {
        public InventoryIngredientStatus(InventoryItemDefinition item, int have, int need)
        {
            Item = item;
            Have = have;
            Need = need;
        }

        public InventoryItemDefinition Item { get; }
        public int Have { get; }
        public int Need { get; }
        public bool IsShort => Have < Need;
    }

    public readonly struct InventoryCurrencyCostStatus
    {
        public InventoryCurrencyCostStatus(InventoryCurrencyDefinition currency, long amount, long balance)
        {
            Currency = currency;
            Amount = amount;
            Balance = balance;
        }

        public InventoryCurrencyDefinition Currency { get; }
        public long Amount { get; }
        public long Balance { get; }
        public bool IsShort => Balance < Amount;
    }

    public readonly struct InventoryOutputPreview
    {
        public InventoryOutputPreview(InventoryItemDefinition item, int minimumQuantity, int maximumQuantity, float chance, bool isByproduct)
        {
            Item = item;
            MinimumQuantity = minimumQuantity;
            MaximumQuantity = maximumQuantity;
            Chance = chance;
            IsByproduct = isByproduct;
        }

        public InventoryItemDefinition Item { get; }
        public int MinimumQuantity { get; }
        public int MaximumQuantity { get; }
        /// <summary>Chance per crafted unit (1 for the main output).</summary>
        public float Chance { get; }
        public bool IsByproduct { get; }
    }

    /// <summary>A side-effect-free description of what a craft would do. Drives the station UI.</summary>
    public sealed class InventoryCraftPreview
    {
        internal InventoryCraftPreview(InventoryCraftRequest request)
        {
            Recipe = request.Recipe;
            Quantity = request.Quantity;
        }

        public InventoryRecipeDefinition Recipe { get; }
        public int Quantity { get; }
        public bool CanCraft => BlockReason == InventoryStationBlockReason.None;
        public InventoryStationBlockReason BlockReason { get; internal set; }
        public string ReasonText { get; internal set; } = string.Empty;
        public List<InventoryIngredientStatus> Ingredients { get; } = new List<InventoryIngredientStatus>();
        public List<InventoryCurrencyCostStatus> CurrencyCosts { get; } = new List<InventoryCurrencyCostStatus>();
        public List<InventoryOutputPreview> Outputs { get; } = new List<InventoryOutputPreview>();
        public List<string> Warnings { get; } = new List<string>();
        /// <summary>Largest quantity that could be crafted now, ignoring the requested quantity.</summary>
        public int MaximumCraftable { get; internal set; }
        /// <summary>Seconds for the requested quantity: the timed duration for Timed recipes, otherwise the cook duration.</summary>
        public float Duration { get; internal set; }
        /// <summary>XP for the requested quantity, or zero when no progression provider is present.</summary>
        public int Xp { get; internal set; }
    }

    public readonly struct InventoryProducedItem
    {
        public InventoryProducedItem(InventoryItemDefinition item, int quantity, bool isByproduct)
        {
            Item = item;
            Quantity = quantity;
            IsByproduct = isByproduct;
        }

        public InventoryItemDefinition Item { get; }
        public int Quantity { get; }
        public bool IsByproduct { get; }
    }

    /// <summary>Typed result of a station operation. Failed operations never change authoritative state.</summary>
    public sealed class InventoryStationOperationResult
    {
        private InventoryStationOperationResult(InventoryStationBlockReason reason, string message)
        {
            Reason = reason;
            Message = message ?? string.Empty;
        }

        public bool Succeeded => Reason == InventoryStationBlockReason.None;
        public InventoryStationBlockReason Reason { get; }
        public string Message { get; }
        public List<InventoryProducedItem> Produced { get; } = new List<InventoryProducedItem>();
        /// <summary>Byproducts that were rolled but did not fit. They were never granted, so nothing was lost.</summary>
        public List<InventoryProducedItem> SkippedByproducts { get; } = new List<InventoryProducedItem>();
        /// <summary>Instance ID carried from the upgraded ingredient to the output, if any.</summary>
        public string PreservedInstanceId { get; internal set; } = string.Empty;
        /// <summary>How an enhancement attempt ended (None for other operations).</summary>
        public InventoryEnhancementOutcome EnhancementOutcome { get; internal set; }
        /// <summary>The enhancement level after an attempt.</summary>
        public int ResultingLevel { get; internal set; }
        /// <summary>True when an enhancement attempt used its protection item.</summary>
        public bool ProtectionUsed { get; internal set; }
        /// <summary>The enhancement level before an attempt.</summary>
        public int PreviousLevel { get; internal set; }
        /// <summary>The enchantment an Enchant replaced (empty when there was none).</summary>
        public string ReplacedEnchantmentId { get; internal set; } = string.Empty;

        public static InventoryStationOperationResult Success(string message = null) =>
            new InventoryStationOperationResult(InventoryStationBlockReason.None, message);

        public static InventoryStationOperationResult Failure(InventoryStationBlockReason reason, string message) =>
            new InventoryStationOperationResult(reason == InventoryStationBlockReason.None ? InventoryStationBlockReason.InvalidRequest : reason, message);
    }
}
