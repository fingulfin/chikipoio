using System;
using System.Collections.Generic;
using System.Linq;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    public enum InventoryV3ActionKind
    {
        ModifyPlayerStat,
        ModifyCombat,
        SuperItemStat,
        ChangeDurability,
        LearnRecipe,
        MalbersReaction,
        Sequence,
        // Appended.
        ApplyStatusEffect,
        CureStatusEffect,
        GiveItems,
        TurnInto,
        Currency,
        UpgradeItem,
        BiggerBag,
        MalbersEvent,
        Spawn,
        Teleport,
        StartQuest,
        Random
    }

    public enum InventoryV3ActionGroup
    {
        StatsAndCombat,
        /// <summary>Items &amp; money.</summary>
        ItemAndRecipe,
        Advanced,
        // Appended.
        World,
        Quests
    }

    /// <summary>Inline fields an action scenario exposes (bound live to the created asset's SerializedObject).</summary>
    public enum InventoryV3ActionField
    {
        StatIdName,
        StatOperation,
        Value,
        CombatModifier,
        SuperItemStat,
        SuperItemStatOp,
        SuperItemTarget,
        DurabilityAmount,
        Recipe,
        ReactionInline,
        SequenceList,
        // Appended.
        StatusEffects,
        /// <summary>The scenario's own serialized property names (<see cref="InventoryV3ActionScenario.Properties"/>).</summary>
        Properties
    }

    /// <summary>Read-only, customer-facing description of one item-action type. Drives the cards, copy, and which
    /// inline fields the Helper renders after the action asset is created.</summary>
    public sealed class InventoryV3ActionScenario
    {
        public InventoryV3ActionScenario(InventoryV3ActionKind kind, string title, string icon, string tagline,
            string detail, InventoryV3ActionGroup group, Type actionType, bool requiresMalbers,
            InventoryV3ActionField[] fields, string createLabel, params string[] properties)
        {
            Properties = properties ?? new string[0];
            if (Properties.Length > 0 && Array.IndexOf(fields ?? new InventoryV3ActionField[0], InventoryV3ActionField.Properties) < 0)
                fields = (fields ?? new InventoryV3ActionField[0]).Concat(new[] { InventoryV3ActionField.Properties }).ToArray();
            Kind = kind;
            Title = title;
            Icon = icon;
            Tagline = tagline;
            Detail = detail;
            Group = group;
            ActionType = actionType;
            RequiresMalbers = requiresMalbers;
            Fields = fields ?? new InventoryV3ActionField[0];
            CreateLabel = createLabel;
        }

        public InventoryV3ActionKind Kind { get; }
        public string Title { get; }
        public string Icon { get; }
        public string Tagline { get; }
        public string Detail { get; }
        public InventoryV3ActionGroup Group { get; }
        public Type ActionType { get; }
        public bool RequiresMalbers { get; }
        public InventoryV3ActionField[] Fields { get; }
        public string CreateLabel { get; }
        /// <summary>Serialized fields the Create form draws as they are (for actions without bespoke fields).</summary>
        public string[] Properties { get; }
        /// <summary>True when the action only makes sense on Use, so the Create form fixes the phase.</summary>
        public bool UseOnly { get; set; }
        /// <summary>True when this card belongs to the QuestForge integration (its type is only found when QuestForge is present).</summary>
        public bool RequiresQuestForge { get; set; }
        /// <summary>New in this release: the Create page tags the card NEW.</summary>
        public bool IsNew { get; set; }

        public bool Shows(InventoryV3ActionField field) => Array.IndexOf(Fields, field) >= 0;
    }

    public static class InventoryV3ActionCatalog
    {
        private static readonly InventoryV3ActionScenario[] Scenarios =
        {
            new InventoryV3ActionScenario(InventoryV3ActionKind.ModifyPlayerStat, "Restore / Modify Player Stat", "❤️",
                "Change a player stat — heal, restore stamina, etc.",
                "Adds or restores a Malbers stat on the player (Health, Stamina…). Pick the stat, how to change it, and by how much.",
                InventoryV3ActionGroup.StatsAndCombat, typeof(InventoryModifyStatAction), false,
                new[] { InventoryV3ActionField.StatIdName, InventoryV3ActionField.StatOperation, InventoryV3ActionField.Value },
                "Create Player Stat action"),

            new InventoryV3ActionScenario(InventoryV3ActionKind.ModifyCombat, "Modify Combat", "⚔️",
                "Buff or debuff damage or critical values.",
                "Changes a combat value on the player (damage, critical chance, critical multiplier). Great for equip/unequip bonuses.",
                InventoryV3ActionGroup.StatsAndCombat, typeof(InventoryCombatModifierAction), false,
                new[] { InventoryV3ActionField.CombatModifier, InventoryV3ActionField.Value },
                "Create Combat action"),

            new InventoryV3ActionScenario(InventoryV3ActionKind.SuperItemStat, "Buff / Debuff Equipped Item", "🗡️",
                "Change a stat on the equipped Super Item (a weapon's damage, charge, durability).",
                "Modifies a stat on the character's equipped Super Item. Best used while the item is equipped (its own Use/Equip actions, or a consumable that targets the active weapon).",
                InventoryV3ActionGroup.StatsAndCombat, typeof(MalbersAnimations.InventorySystem.V3.Malbers.MalbersSuperItemStatAction), true,
                new[] { InventoryV3ActionField.SuperItemStat, InventoryV3ActionField.SuperItemStatOp, InventoryV3ActionField.Value, InventoryV3ActionField.SuperItemTarget },
                "Create Super Item Stat action"),

            new InventoryV3ActionScenario(InventoryV3ActionKind.ApplyStatusEffect, "Apply Status Effect", "🔥",
                "Give a status effect: Well Fed, Haste, Regeneration…",
                "Applies one or more status effects to the player who uses the item — a meal that makes you Well Fed, a potion of Haste.",
                InventoryV3ActionGroup.StatsAndCombat, typeof(InventoryApplyStatusEffectAction), false,
                new[] { InventoryV3ActionField.StatusEffects },
                "Create Status Effect action"),

            new InventoryV3ActionScenario(InventoryV3ActionKind.CureStatusEffect, "Cure Status Effect", "✚",
                "Removes effects: an antidote, holy water.",
                "Removes named status effects, or every effect with a tag, from the player who uses the item (an antidote cures every Poison, holy water lifts every Curse).",
                InventoryV3ActionGroup.StatsAndCombat, typeof(InventoryRemoveStatusEffectAction), false,
                null, "Create Cure action", "effects", "tags") { IsNew = true },

            new InventoryV3ActionScenario(InventoryV3ActionKind.GiveItems, "Give Items", "📦",
                "Items or a loot table: a supply crate.",
                "Gives items (always) and/or rolls a loot table (currency rows pay the wallet). The fixed items must fit or the use is refused; loot that doesn't fit drops at the player's feet.",
                InventoryV3ActionGroup.ItemAndRecipe, typeof(InventoryGiveItemsAction), false,
                null, "Create Give Items action", "items", "lootTable") { IsNew = true },

            new InventoryV3ActionScenario(InventoryV3ActionKind.TurnInto, "Turn Into", "🍶",
                "Becomes another item: an empty bottle.",
                "Turns the used item into another (a potion leaves an Empty Bottle), or into something from a loot table (an Unidentified Sword). The last one becomes the new item in the same slot. The item must be Consume on use.",
                InventoryV3ActionGroup.ItemAndRecipe, typeof(InventoryTurnIntoAction), false,
                null, "Create Turn Into action", "result", "quantity", "lootTable", "keepUpgrades") { IsNew = true, UseOnly = true },

            new InventoryV3ActionScenario(InventoryV3ActionKind.UpgradeItem, "Upgrade Another Item", "📜",
                "Enchant, sharpen, repair or socket: a scroll.",
                "Upgrades another item: enchants it (a scroll), enhances it (a whetstone), repairs it (a repair kit) or sets a gem. The player chooses the item in the bag and the scroll is used up only when they confirm. Skips station costs but keeps every rule.",
                InventoryV3ActionGroup.ItemAndRecipe, typeof(InventoryUpgradeItemAction), false,
                null, "Create Upgrade action", "mode", "enchantment", "levels", "repairAmount", "gem", "target", "slot") { IsNew = true, UseOnly = true },

            new InventoryV3ActionScenario(InventoryV3ActionKind.BiggerBag, "Bigger Bag", "🎒",
                "More slots and weight: a backpack.",
                "Makes the player's bag bigger for good (extra slots, extra carry limit), saved with the bag. The capacity profile's Max Extra Slots caps it. For a bonus only while an item is worn, use a status effect instead.",
                InventoryV3ActionGroup.ItemAndRecipe, typeof(InventoryGrowBagAction), false,
                null, "Create Bigger Bag action", "extraSlots", "extraCarryWeight") { IsNew = true, UseOnly = true },

            new InventoryV3ActionScenario(InventoryV3ActionKind.Currency, "Currency", "🪙",
                "Give or take money: a coin pouch, a toll token.",
                "Gives money to, or takes it from, the player's wallet. Taking is refused when the wallet is short, so the item isn't used up.",
                InventoryV3ActionGroup.ItemAndRecipe, typeof(InventoryCurrencyAction), false,
                null, "Create Currency action", "currency", "operation", "amount") { IsNew = true, UseOnly = true },

            new InventoryV3ActionScenario(InventoryV3ActionKind.MalbersEvent, "Malbers Event", "📯",
                "Raise an MEvent: a key opens a door.",
                "Raises a Malbers event (MEvent) that scene objects listen to. For a scene object without an event asset, add an Item Used Listener to it instead: it needs no action on the item.",
                InventoryV3ActionGroup.World, typeof(MalbersAnimations.InventorySystem.V3.Integrations.MalbersEventItemAction), true,
                null, "Create Event action", "mEvent", "value", "intValue", "floatValue", "boolValue") { IsNew = true },

            new InventoryV3ActionScenario(InventoryV3ActionKind.Spawn, "Spawn", "⤓",
                "Place a prefab: a campfire kit.",
                "Places a prefab on the ground in front of the player (a campfire, a trap, a flare). It can remove itself after a while. Spawned objects aren't saved.",
                InventoryV3ActionGroup.World, typeof(InventorySpawnPrefabAction), false,
                null, "Create Spawn action", "prefab", "distance", "height", "onGround", "facePlayer", "lifetime") { IsNew = true },

            new InventoryV3ActionScenario(InventoryV3ActionKind.Teleport, "Teleport", "📍",
                "To a Teleport Point: a recall stone.",
                "Teleports the player to a Teleport Point in the loaded scenes (add one from Helper → Scene). Refused, and not used up, when that point isn't in this area.",
                InventoryV3ActionGroup.World, typeof(InventoryTeleportAction), false,
                null, "Create Teleport action", "pointId", "pointName") { IsNew = true, UseOnly = true },

            new InventoryV3ActionScenario(InventoryV3ActionKind.StartQuest, "Start Quest", "🚩",
                "QuestForge: a letter starts a quest.",
                "Starts a QuestForge quest. Refused, and the item kept, when the quest is under way, done (unless Allow repeat), or locked. For \"use this 3 times\", add the QuestForge objective Inventory: Use item.",
                InventoryV3ActionGroup.Quests, FindType("MalbersAnimations.InventorySystem.V3.QuestForge.InventoryStartQuestAction"), false,
                null, "Create Start Quest action", "quest", "questId", "allowRepeat") { IsNew = true, UseOnly = true, RequiresQuestForge = true },

            new InventoryV3ActionScenario(InventoryV3ActionKind.Random, "Random", "🎲",
                "Chance or pick one: a mystery potion.",
                "Runs its actions some of the time (Chance), or one of several by weight (Pick one). Every possible outcome is checked first, so an item is never used up on a roll that couldn't happen.",
                InventoryV3ActionGroup.Advanced, typeof(InventoryRandomAction), false,
                null, "Create Random action", "mode", "chancePercent", "actions", "outcomes") { IsNew = true },

            new InventoryV3ActionScenario(InventoryV3ActionKind.ChangeDurability, "Change Durability", "🛠️",
                "Add or remove durability from the item.",
                "Changes the used item's durability (e.g. -1 on use for a consumable, or repair with a positive value).",
                InventoryV3ActionGroup.ItemAndRecipe, typeof(InventoryDurabilityAction), false,
                new[] { InventoryV3ActionField.DurabilityAmount },
                "Create Durability action"),

            new InventoryV3ActionScenario(InventoryV3ActionKind.LearnRecipe, "Learn Recipe", "📜",
                "Teach the player a crafting recipe.",
                "Adds a recipe to the player's recipe book (e.g. a recipe scroll). Leave the recipe empty to learn the item's own recipe.",
                InventoryV3ActionGroup.ItemAndRecipe, typeof(InventoryLearnRecipeAction), false,
                new[] { InventoryV3ActionField.Recipe },
                "Create Learn Recipe action"),

            new InventoryV3ActionScenario(InventoryV3ActionKind.MalbersReaction, "Malbers Reaction", "✨",
                "Run any Malbers Reaction — play a mode, trigger animation, sound, state, Super Item effect…",
                "The most powerful option: runs a Malbers Reaction2 on the player. Build the reaction inline below (no code) — pick from stats, modes, animator, audio, Super Item and more.",
                InventoryV3ActionGroup.Advanced, typeof(MalbersAnimations.InventorySystem.V3.Integrations.MalbersReactionItemAction), true,
                new[] { InventoryV3ActionField.ReactionInline },
                "Create Reaction action"),

            new InventoryV3ActionScenario(InventoryV3ActionKind.Sequence, "Sequence", "🧩",
                "Run several actions in order.",
                "Bundles several item actions so one use runs them all — e.g. restore health AND stamina AND lose a durability.",
                InventoryV3ActionGroup.Advanced, typeof(InventoryActionSequence), false,
                new[] { InventoryV3ActionField.SequenceList },
                "Create Sequence action"),
        };

        /// <summary>Every card whose action type is available (QuestForge cards only appear when QuestForge is installed).</summary>
        // Start Quest always compiles (its items must load without QuestForge), so it is listed only while the integration is on.
        public static IReadOnlyList<InventoryV3ActionScenario> All { get; } = Scenarios
            .Where(scenario => scenario.ActionType != null && (!scenario.RequiresQuestForge || InventoryQuestForgeIntegrationMenu.IsEnabled)).ToArray();

        /// <summary>The groups in the order the Create page shows them.</summary>
        public static readonly InventoryV3ActionGroup[] GroupOrder =
        {
            InventoryV3ActionGroup.StatsAndCombat, InventoryV3ActionGroup.ItemAndRecipe, InventoryV3ActionGroup.World,
            InventoryV3ActionGroup.Quests, InventoryV3ActionGroup.Advanced
        };

        /// <summary>Finds a type by name in the loaded assemblies (integration types this assembly may not reference).</summary>
        public static Type FindType(string fullName)
        {
            foreach (System.Reflection.Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType(fullName, false);
                if (type != null) return type;
            }
            return null;
        }

        public static IEnumerable<InventoryV3ActionScenario> InGroup(InventoryV3ActionGroup group) =>
            All.Where(scenario => scenario.Group == group);

        public static InventoryV3ActionScenario Get(InventoryV3ActionKind kind) =>
            All.FirstOrDefault(scenario => scenario.Kind == kind) ?? Scenarios.First(scenario => scenario.Kind == kind);

        public static string GroupTitle(InventoryV3ActionGroup group)
        {
            switch (group)
            {
                case InventoryV3ActionGroup.StatsAndCombat: return "Stats & combat";
                case InventoryV3ActionGroup.ItemAndRecipe: return "Items & money";
                case InventoryV3ActionGroup.World: return "World";
                case InventoryV3ActionGroup.Quests: return "Quests";
                default: return "Advanced";
            }
        }
    }
}
