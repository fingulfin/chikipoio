using System;
using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Everything a tooltip source may need: the theme, whether More detail is held, and the player's services.</summary>
    public readonly struct InventoryTooltipRequest
    {
        public InventoryTooltipRequest(InventoryUITheme theme, bool extended, InventoryV3Controller inventory = null,
            InventoryLoadoutController loadout = null, InventoryInputRouter input = null, InventoryModificationCatalog rules = null)
        {
            Theme = theme;
            Extended = extended;
            Inventory = inventory;
            Loadout = loadout;
            Input = input;
            Rules = rules;
        }

        public InventoryUITheme Theme { get; }
        /// <summary>True while More detail is held. Sources may add more lines, or mark lines <c>more</c> and ignore this.</summary>
        public bool Extended { get; }
        public InventoryV3Controller Inventory { get; }
        public InventoryLoadoutController Loadout { get; }
        public InventoryInputRouter Input { get; }
        /// <summary>The forge rules: gem, rune and enchantment names and stats.</summary>
        public InventoryModificationCatalog Rules { get; }

        /// <summary>The keyboard key a command uses now, rebinds included ("Alt"), or null when it has none.</summary>
        public string KeyOf(InventoryInputCommand command)
        {
            if (Input == null) return null;
            string path = Input.GetBindingPath(command, InventoryInputDeviceMode.KeyboardMouse);
            return string.IsNullOrEmpty(path) ? null : MalbersAnimations.Controls.ControlNames.ShortName(path);
        }
    }

    /// <summary>
    /// Code that fills its own tooltip. Put a component implementing this next to an <see cref="InventoryTooltip"/> (or
    /// any <see cref="InventoryTooltipTrigger"/>) and it is asked instead of the trigger's own text.
    /// </summary>
    public interface IInventoryTooltipSource
    {
        /// <summary>Fill <paramref name="content"/>. Return false when there is nothing useful to show.</summary>
        bool TryGetTooltip(InventoryTooltipContent content, in InventoryTooltipRequest request);
    }

    /// <summary>Builds every tooltip of one kind from its subject (an item slot, a status effect, a price...).</summary>
    public interface IInventoryTooltipProvider
    {
        /// <summary>Fill <paramref name="content"/> for <paramref name="subject"/>. Return false to show nothing.</summary>
        bool Build(object subject, InventoryTooltipContent content, in InventoryTooltipRequest request);
    }

    /// <summary>
    /// The source of each tooltip kind. The built-in ones live in <see cref="InventoryTooltipBuilders"/>; a game can swap
    /// one for its own with <see cref="Replace"/> (TT-D15) and the trigger, view and behaviour stay the same.
    /// </summary>
    public static class InventoryTooltipProviders
    {
        public delegate bool BuildFunction(object subject, InventoryTooltipContent content, in InventoryTooltipRequest request);

        private sealed class FunctionProvider : IInventoryTooltipProvider
        {
            private readonly BuildFunction build;
            public FunctionProvider(BuildFunction function) => build = function;
            public bool Build(object subject, InventoryTooltipContent content, in InventoryTooltipRequest request) => build(subject, content, request);
        }

        private static readonly Dictionary<InventoryTooltipKind, IInventoryTooltipProvider> replaced =
            new Dictionary<InventoryTooltipKind, IInventoryTooltipProvider>();
        private static readonly Dictionary<InventoryTooltipKind, IInventoryTooltipProvider> builtIn =
            new Dictionary<InventoryTooltipKind, IInventoryTooltipProvider>
            {
                { InventoryTooltipKind.Item, new FunctionProvider(InventoryTooltipBuilders.Item) },
                { InventoryTooltipKind.Stat, new FunctionProvider(InventoryTooltipBuilders.Stat) },
                { InventoryTooltipKind.Enchantment, new FunctionProvider(InventoryTooltipBuilders.Enchantment) },
                { InventoryTooltipKind.Socket, new FunctionProvider(InventoryTooltipBuilders.Socket) },
                { InventoryTooltipKind.StatusEffect, new FunctionProvider(InventoryTooltipBuilders.StatusEffect) },
                { InventoryTooltipKind.EquipmentSlot, new FunctionProvider(InventoryTooltipBuilders.EquipmentSlot) },
                { InventoryTooltipKind.Capacity, new FunctionProvider(InventoryTooltipBuilders.Capacity) },
                { InventoryTooltipKind.Hotbar, new FunctionProvider(InventoryTooltipBuilders.Hotbar) },
                { InventoryTooltipKind.Price, new FunctionProvider(InventoryTooltipBuilders.Price) },
                { InventoryTooltipKind.Ingredient, new FunctionProvider(InventoryTooltipBuilders.Ingredient) },
                { InventoryTooltipKind.Action, new FunctionProvider(InventoryTooltipBuilders.Action) },
                { InventoryTooltipKind.Simple, new FunctionProvider(InventoryTooltipBuilders.Simple) }
            };

        /// <summary>Uses <paramref name="provider"/> for every tooltip of <paramref name="kind"/>; null restores the built-in one.</summary>
        public static void Replace(InventoryTooltipKind kind, IInventoryTooltipProvider provider)
        {
            if (provider == null) replaced.Remove(kind);
            else replaced[kind] = provider;
        }

        /// <summary>Uses <paramref name="build"/> for every tooltip of <paramref name="kind"/>.</summary>
        public static void Replace(InventoryTooltipKind kind, BuildFunction build) =>
            Replace(kind, build != null ? new FunctionProvider(build) : null);

        /// <summary>Restores the built-in source of <paramref name="kind"/>.</summary>
        public static void Reset(InventoryTooltipKind kind) => replaced.Remove(kind);

        public static void ResetAll() => replaced.Clear();

        public static bool IsReplaced(InventoryTooltipKind kind) => replaced.ContainsKey(kind);

        /// <summary>The source in use for <paramref name="kind"/>, or null (Custom has none).</summary>
        public static IInventoryTooltipProvider Get(InventoryTooltipKind kind)
        {
            if (replaced.TryGetValue(kind, out IInventoryTooltipProvider provider)) return provider;
            return builtIn.TryGetValue(kind, out provider) ? provider : null;
        }

        /// <summary>Fills <paramref name="content"/> for a subject of <paramref name="kind"/>. One broken source never breaks the UI.</summary>
        public static bool Build(InventoryTooltipKind kind, object subject, InventoryTooltipContent content, in InventoryTooltipRequest request)
        {
            IInventoryTooltipProvider provider = Get(kind);
            if (provider == null || subject == null || content == null) return false;
            try
            {
                return provider.Build(subject, content, request) && !content.IsEmpty;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return false;
            }
        }
    }

    // ─── Subjects: what a trigger points at, for kinds that need more than one object ──────────────────────────────

    /// <summary>One stat line of an item: the item and the stat key ("Attack", or "combat:Damage").</summary>
    public sealed class InventoryTooltipStat
    {
        public InventorySlotState Slot;
        public string StatKey;
    }

    /// <summary>One socket of an item, by index.</summary>
    public sealed class InventoryTooltipSocket
    {
        public InventorySlotState Slot;
        public int Index;
    }

    /// <summary>An equipment slot of the player's loadout.</summary>
    public sealed class InventoryTooltipEquipmentSlot
    {
        public InventoryEquipmentSlotDefinition Slot;
    }

    /// <summary>A hotbar slot, by index (0-based).</summary>
    public sealed class InventoryTooltipHotbar
    {
        public int Index;
    }

    /// <summary>A price in a shop list: the item, its quote, and whether the player is selling.</summary>
    public sealed class InventoryTooltipPrice
    {
        public InventoryItemDefinition Item;
        public InventoryPriceQuote Quote;
        public bool Selling;
        /// <summary>The player's balance in the quote's currency.</summary>
        public long Balance;
        /// <summary>What the vendor pays back for it later, when known (buying only); negative when unknown.</summary>
        public long SellBack = -1;
        public InventoryCurrencyDefinition Currency;
    }

    /// <summary>A crafting ingredient: the item, how many the player has and how many are needed.</summary>
    public sealed class InventoryTooltipIngredient
    {
        public InventoryItemDefinition Item;
        public int Have;
        public int Need;
    }

    /// <summary>A button and why it can't be used: a checklist when there is one, otherwise one reason.</summary>
    public sealed class InventoryTooltipAction
    {
        public string Title;
        public string Subtitle;
        public Sprite Icon;
        /// <summary>The single reason, used when <see cref="Checks"/> is empty. Empty means the button is available.</summary>
        public string Reason;
        public readonly List<(bool Met, string Text)> Checks = new List<(bool Met, string Text)>();

        public bool Blocked => !string.IsNullOrEmpty(Reason) || Checks.Exists(check => !check.Met);

        public void Clear()
        {
            Title = Subtitle = Reason = null;
            Icon = null;
            Checks.Clear();
        }
    }

    /// <summary>A short explanation: a title, an optional value on the right, and an optional line under it.</summary>
    public sealed class InventoryTooltipSimple
    {
        public string Title;
        public string Value;
        public string Body;
        public InventoryTooltipTone ValueTone = InventoryTooltipTone.Accent;

        public InventoryTooltipSimple() { }

        public InventoryTooltipSimple(string title, string body = null)
        {
            Title = title;
            Body = body;
        }
    }
}
