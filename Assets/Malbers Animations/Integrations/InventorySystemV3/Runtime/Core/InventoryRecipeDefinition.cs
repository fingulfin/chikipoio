using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryCookingPolicy
    {
        OneWayTiming,
        OscillatingTiming,
        InstantChance
    }

    public enum InventoryRecipeDifficulty
    {
        Easy,
        Normal,
        Hard,
        Expert
    }

    /// <summary>How a recipe is crafted at a station.</summary>
    public enum InventoryCraftPresentation
    {
        /// <summary>The timing minigame selected by the recipe's cooking policy.</summary>
        Minigame,
        /// <summary>Completes immediately when confirmed.</summary>
        Instant,
        /// <summary>Completes after a hold-to-confirm press.</summary>
        Hold,
        /// <summary>Queues at stations that support queues and completes over time.</summary>
        Timed
    }

    /// <summary>An extra output with a chance to appear on each crafted unit.</summary>
    [Serializable]
    public sealed class InventoryRecipeByproduct
    {
        [SerializeField] private InventoryItemDefinition item;
        [SerializeField, Min(1)] private int minimumQuantity = 1;
        [SerializeField, Min(1)] private int maximumQuantity = 1;
        [SerializeField, Range(0f, 1f)] private float chance = 0.25f;

        public InventoryItemDefinition Item => item;
        public int MinimumQuantity => Mathf.Max(1, minimumQuantity);
        public int MaximumQuantity => Mathf.Max(MinimumQuantity, maximumQuantity);
        public float Chance => Mathf.Clamp01(chance);

#if UNITY_EDITOR
        public InventoryRecipeByproduct(InventoryItemDefinition definition, int minimum, int maximum, float probability)
        {
            item = definition;
            minimumQuantity = Mathf.Max(1, minimum);
            maximumQuantity = Mathf.Max(minimumQuantity, maximum);
            chance = Mathf.Clamp01(probability);
        }
#endif
    }

    [Serializable]
    public sealed class InventoryRecipeIngredient
    {
        [SerializeField] private InventoryItemDefinition item;
        [SerializeField, Min(1)] private int quantity = 1;

        public InventoryItemDefinition Item => item;
        public int Quantity => Mathf.Max(1, quantity);

        public InventoryRecipeIngredient() { }

        // Not editor-only: socketing and enhancement build ingredient lists at runtime.
        public InventoryRecipeIngredient(InventoryItemDefinition definition, int amount)
        {
            item = definition;
            quantity = Mathf.Max(1, amount);
        }
    }

    [CreateAssetMenu(fileName = "Inventory Recipe", menuName = "Malbers/Inventory V3/Recipe")]
    public sealed class InventoryRecipeDefinition : ScriptableObject
    {
        [SerializeField] private string recipeId;
        [SerializeField] private string displayName = "New Recipe";
        [SerializeField, TextArea(2, 5)] private string description;
        [SerializeField] private Sprite icon;
        [SerializeField] private InventoryItemDefinition output;
        [InventoryShowIf(nameof(presentation), InventoryCraftPresentation.Minigame)]
        [SerializeField] private InventoryItemDefinition perfectOutput;
        [SerializeField, Min(1)] private int outputQuantity = 1;
        [SerializeField] private List<InventoryRecipeIngredient> ingredients = new List<InventoryRecipeIngredient>();
        [SerializeField, Min(0.1f)] private float cookDuration = 2f;
        [SerializeField] private bool learnedByDefault;
        [SerializeField] private InventoryItemRarity rarity = InventoryItemRarity.Common;
        [InventoryShowIf(nameof(presentation), InventoryCraftPresentation.Minigame)]
        [InventoryShowIf(nameof(cookingPolicy), InventoryCookingPolicy.InstantChance, Not = true)]
        [SerializeField] private InventoryRecipeDifficulty difficulty = InventoryRecipeDifficulty.Normal;
        [InventoryShowIf(nameof(presentation), InventoryCraftPresentation.Minigame)]
        [SerializeField] private InventoryCookingPolicy cookingPolicy = InventoryCookingPolicy.OneWayTiming;
        [InventoryShowIf(nameof(presentation), InventoryCraftPresentation.Minigame)]
        [InventoryShowIf(nameof(cookingPolicy), InventoryCookingPolicy.InstantChance)]
        [SerializeField, Range(0f, 1f)] private float instantPerfectChance = 0.15f;

        [Header("Stations")]
        [Tooltip("Station types that can craft this recipe. Empty means any station that offers crafting.")]
        [SerializeField] private List<InventoryStationType> stationTypes = new List<InventoryStationType>();
        [SerializeField, Min(1)] private int minimumStationTier = 1;
        [SerializeField] private InventoryCraftPresentation presentation = InventoryCraftPresentation.Minigame;
        [Tooltip("Seconds per unit for Timed recipes. Zero uses the cook duration.")]
        [InventoryShowIf(nameof(presentation), InventoryCraftPresentation.Timed)]
        [SerializeField, Min(0f)] private float timedDuration;

        [Header("Costs and extra outputs")]
        [SerializeField] private List<InventoryCurrencyPrice> currencyCosts = new List<InventoryCurrencyPrice>();
        [SerializeField] private List<InventoryRecipeByproduct> byproducts = new List<InventoryRecipeByproduct>();
        [Tooltip("Upgrade recipes: the first non-stackable ingredient keeps its instance ID and durability and becomes the output.")]
        [SerializeField] private bool preserveInstance;

        [Header("Discovery and progression")]
        [Tooltip("Learn this recipe the first time this item is acquired.")]
        [SerializeField] private InventoryItemDefinition firstPickupItem;
        [Tooltip("Optional discipline ID reported to a crafting progression provider.")]
        [SerializeField] private string progressionDisciplineId;
        [InventoryShowIf(nameof(progressionDisciplineId))]
        [SerializeField, Min(0)] private int progressionXp;
        [Tooltip("Actions run for the crafting actor after a successful craft.")]
        [SerializeField] private List<InventoryItemAction> craftedActions = new List<InventoryItemAction>();

        public string RecipeId => recipeId;
        public string DisplayName => displayName;
        public string Description => description;
        public Sprite Icon => icon;
        public InventoryItemDefinition Output => output;
        public InventoryItemDefinition PerfectOutput => perfectOutput != null ? perfectOutput : output;
        public int OutputQuantity => Mathf.Max(1, outputQuantity);
        public IReadOnlyList<InventoryRecipeIngredient> Ingredients => ingredients;
        public float CookDuration => Mathf.Max(0.1f, cookDuration);
        public bool LearnedByDefault => learnedByDefault;
        public InventoryItemRarity Rarity => rarity;
        public InventoryRecipeDifficulty Difficulty => difficulty;
        public InventoryCookingPolicy CookingPolicy => cookingPolicy;
        public float InstantPerfectChance => Mathf.Clamp01(instantPerfectChance);
        public IReadOnlyList<InventoryStationType> StationTypes => stationTypes ?? (stationTypes = new List<InventoryStationType>());
        public int MinimumStationTier => Mathf.Max(1, minimumStationTier);
        public InventoryCraftPresentation Presentation => presentation;
        public float TimedDuration => timedDuration > 0f ? timedDuration : CookDuration;
        public IReadOnlyList<InventoryCurrencyPrice> CurrencyCosts => currencyCosts ?? (currencyCosts = new List<InventoryCurrencyPrice>());
        public IReadOnlyList<InventoryRecipeByproduct> Byproducts => byproducts ?? (byproducts = new List<InventoryRecipeByproduct>());
        public bool PreserveInstance => preserveInstance;
        public InventoryItemDefinition FirstPickupItem => firstPickupItem;
        public string ProgressionDisciplineId => progressionDisciplineId;
        public int ProgressionXp => Mathf.Max(0, progressionXp);
        public IReadOnlyList<InventoryItemAction> CraftedActions => craftedActions ?? (craftedActions = new List<InventoryItemAction>());

        /// <summary>
        /// Whether this recipe can be crafted at a station. With no station (the legacy cooking screen) only recipes
        /// that name no station types are available. With a station, a recipe that names no station types is
        /// available anywhere that offers crafting; otherwise the station type must be listed and meet the tier.
        /// </summary>
        public bool IsAvailableAt(InventoryStationType station, int tier)
        {
            bool anyStation = StationTypes.All(type => type == null);
            if (station == null) return anyStation;
            if (!station.Offers(InventoryStationTabs.Craft)) return false;
            if (!anyStation && !StationTypes.Contains(station)) return false;
            return tier >= MinimumStationTier;
        }
        public float PerfectWindowWidth
        {
            get
            {
                switch (difficulty)
                {
                    case InventoryRecipeDifficulty.Easy: return 0.24f;
                    case InventoryRecipeDifficulty.Hard: return 0.12f;
                    case InventoryRecipeDifficulty.Expert: return 0.08f;
                    default: return 0.17f;
                }
            }
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(recipeId))
            {
                recipeId = Guid.NewGuid().ToString("N");
            }
        }

#if UNITY_EDITOR
        public void EditorSetData(
            string stableId,
            string recipeName,
            string recipeDescription,
            Sprite recipeIcon,
            InventoryItemDefinition normalOutput,
            InventoryItemDefinition specialOutput,
            int producedQuantity,
            IEnumerable<InventoryRecipeIngredient> requiredIngredients,
            float duration,
            bool initiallyLearned)
        {
            recipeId = stableId;
            displayName = recipeName;
            description = recipeDescription;
            icon = recipeIcon;
            output = normalOutput;
            perfectOutput = specialOutput;
            outputQuantity = Mathf.Max(1, producedQuantity);
            ingredients = requiredIngredients != null
                ? new List<InventoryRecipeIngredient>(requiredIngredients)
                : new List<InventoryRecipeIngredient>();
            cookDuration = Mathf.Max(0.1f, duration);
            learnedByDefault = initiallyLearned;
        }

        public void EditorSetPresentation(InventoryItemRarity recipeRarity, InventoryRecipeDifficulty recipeDifficulty,
            InventoryCookingPolicy policy, float perfectChance = 0.15f)
        {
            rarity = recipeRarity;
            difficulty = recipeDifficulty;
            cookingPolicy = policy;
            instantPerfectChance = Mathf.Clamp01(perfectChance);
        }

        public void EditorSetWorkbench(
            IEnumerable<InventoryStationType> types,
            int minimumTier = 1,
            InventoryCraftPresentation craftPresentation = InventoryCraftPresentation.Minigame,
            IEnumerable<InventoryCurrencyPrice> costs = null,
            IEnumerable<InventoryRecipeByproduct> extraOutputs = null,
            bool keepInstance = false,
            InventoryItemDefinition learnOnPickup = null,
            string disciplineId = null,
            int xp = 0,
            float secondsPerUnit = 0f)
        {
            stationTypes = types != null ? new List<InventoryStationType>(types) : new List<InventoryStationType>();
            minimumStationTier = Mathf.Max(1, minimumTier);
            presentation = craftPresentation;
            currencyCosts = costs != null ? new List<InventoryCurrencyPrice>(costs) : new List<InventoryCurrencyPrice>();
            byproducts = extraOutputs != null ? new List<InventoryRecipeByproduct>(extraOutputs) : new List<InventoryRecipeByproduct>();
            preserveInstance = keepInstance;
            firstPickupItem = learnOnPickup;
            progressionDisciplineId = disciplineId;
            progressionXp = Mathf.Max(0, xp);
            timedDuration = Mathf.Max(0f, secondsPerUnit);
        }
#endif
    }
}
