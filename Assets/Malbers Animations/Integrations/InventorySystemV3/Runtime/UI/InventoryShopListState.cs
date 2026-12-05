using System;
using System.Collections.Generic;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>How a vendor list is ordered.</summary>
    public enum InventoryShopSort
    {
        /// <summary>The vendor's own order (Buy) or the bag's order (Sell).</summary>
        Default,
        Price,
        Rarity,
        Name
    }

    /// <summary>
    /// Filter and sort for a vendor list (Buy, Sell). Filters are item categories that are present, plus extra keys a
    /// screen adds (for example "junk"). Pure logic: the screen draws the chips from <see cref="Chips"/>.
    /// </summary>
    public sealed class InventoryShopListState
    {
        public const string All = "all";
        public const string Junk = "junk";

        /// <summary>A filter chip: its key, label, how many items it shows, and whether it's the active one.</summary>
        public readonly struct Chip
        {
            public Chip(string key, string label, int count, bool active, bool overflow)
            {
                Key = key;
                Label = label;
                Count = count;
                Active = active;
                IsOverflow = overflow;
            }

            public string Key { get; }
            public string Label { get; }
            public int Count { get; }
            public bool Active { get; }
            /// <summary>The "More" chip, which cycles through the filters that don't fit.</summary>
            public bool IsOverflow { get; }
        }

        private readonly List<KeyValuePair<string, int>> options = new List<KeyValuePair<string, int>>();
        private readonly int visibleChips;

        /// <param name="chips">How many chips fit, including All and More.</param>
        public InventoryShopListState(int chips = 4) => visibleChips = Math.Max(2, chips);

        public string Filter { get; private set; } = All;
        public InventoryShopSort Sort { get; set; }

        /// <summary>The filters present (All first), each with its count.</summary>
        public IReadOnlyList<KeyValuePair<string, int>> Options => options;

        /// <summary>
        /// Counts which filters the current items fall in. Filters with nothing in them disappear; if the active one
        /// disappears, All is chosen.
        /// </summary>
        public void Count(int total, IEnumerable<string> keys)
        {
            var counts = new Dictionary<string, int>();
            var order = new List<string>();
            if (keys != null)
                foreach (string key in keys)
                {
                    if (string.IsNullOrEmpty(key)) continue;
                    if (!counts.ContainsKey(key)) { counts[key] = 0; order.Add(key); }
                    counts[key]++;
                }
            order.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
            options.Clear();
            options.Add(new KeyValuePair<string, int>(All, total));
            foreach (string key in order) options.Add(new KeyValuePair<string, int>(key, counts[key]));
            if (!options.Exists(option => option.Key == Filter)) Filter = All;
        }

        public void Choose(string key) => Filter = options.Exists(option => option.Key == key) ? key : All;

        /// <summary>Default → Price → Rarity → Name → Default.</summary>
        public InventoryShopSort NextSort() => Sort = (InventoryShopSort)(((int)Sort + 1) % 4);

        /// <summary>
        /// The chips to draw: All plus as many filters as fit. When there are more, the last chip is "More", which
        /// shows the active overflow filter's name while one is chosen.
        /// </summary>
        public List<Chip> Chips()
        {
            var chips = new List<Chip>();
            bool overflow = options.Count > visibleChips;
            int direct = overflow ? visibleChips - 1 : options.Count;
            for (int i = 0; i < direct; i++)
                chips.Add(new Chip(options[i].Key, LabelOf(options[i].Key), options[i].Value, options[i].Key == Filter, false));
            if (!overflow) return chips;
            int activeOverflow = options.FindIndex(direct, option => option.Key == Filter);
            chips.Add(activeOverflow >= 0
                ? new Chip(Filter, LabelOf(Filter), options[activeOverflow].Value, true, true)
                : new Chip(null, InventoryLocalization.Get("inventory-v3.filter.more", "More"), 0, false, true));
            return chips;
        }

        /// <summary>Pressing "More": the next filter that doesn't fit, wrapping round.</summary>
        public void CycleOverflow()
        {
            int direct = visibleChips - 1;
            if (options.Count <= visibleChips) return;
            int at = options.FindIndex(direct, option => option.Key == Filter);
            int next = at < 0 || at + 1 >= options.Count ? direct : at + 1;
            Filter = options[next].Key;
        }

        /// <summary>
        /// The source indices that pass the filter, in the sort order. <paramref name="keysOf"/> lists an index's filter
        /// keys; <paramref name="price"/> and <paramref name="item"/> feed the sorts. Default keeps the source order.
        /// </summary>
        public List<int> Apply(IReadOnlyList<int> source, Func<int, IEnumerable<string>> keysOf, Func<int, long> price,
            Func<int, InventoryItemDefinition> item, bool priceHighFirst = false)
        {
            var result = new List<int>();
            foreach (int index in source)
            {
                if (Filter == All) { result.Add(index); continue; }
                foreach (string key in keysOf(index))
                    if (key == Filter) { result.Add(index); break; }
            }
            if (Sort == InventoryShopSort.Default) return result;
            var position = new Dictionary<int, int>();
            for (int i = 0; i < result.Count; i++) position[result[i]] = i;
            result.Sort((a, b) =>
            {
                int order = 0;
                switch (Sort)
                {
                    case InventoryShopSort.Price:
                        order = price(a).CompareTo(price(b));
                        if (priceHighFirst) order = -order;
                        break;
                    case InventoryShopSort.Rarity:
                        order = -(item(a) != null ? (int)item(a).Rarity : -1).CompareTo(item(b) != null ? (int)item(b).Rarity : -1);
                        break;
                    case InventoryShopSort.Name:
                        order = string.Compare(item(a)?.DisplayName, item(b)?.DisplayName, StringComparison.CurrentCultureIgnoreCase);
                        break;
                }
                return order != 0 ? order : position[a].CompareTo(position[b]);
            });
            return result;
        }

        /// <summary>The filter key for an item's category.</summary>
        public static string KeyOf(InventoryItemCategory category) => category.ToString();

        public static string LabelOf(string key)
        {
            switch (key)
            {
                case All: return InventoryLocalization.Get("inventory-v3.filter.all", "All");
                case Junk: return InventoryLocalization.Get("inventory-v3.filter.junk", "Junk");
                case nameof(InventoryItemCategory.General): return InventoryLocalization.Get("inventory-v3.filter.general", "General");
                case nameof(InventoryItemCategory.Consumable): return InventoryLocalization.Get("inventory-v3.filter.consumables", "Consumables");
                case nameof(InventoryItemCategory.Weapon): return InventoryLocalization.Get("inventory-v3.filter.weapons", "Weapons");
                case nameof(InventoryItemCategory.Armour): return InventoryLocalization.Get("inventory-v3.filter.armour", "Armour");
                case nameof(InventoryItemCategory.Resource): return InventoryLocalization.Get("inventory-v3.filter.resources", "Resources");
                case nameof(InventoryItemCategory.KeyItem): return InventoryLocalization.Get("inventory-v3.filter.key-items", "Key items");
                case nameof(InventoryItemCategory.Recipe): return InventoryLocalization.Get("inventory-v3.filter.recipes", "Recipes");
                default: return key;
            }
        }

        public static string SortLabel(InventoryShopSort sort)
        {
            switch (sort)
            {
                case InventoryShopSort.Price: return InventoryLocalization.Get("inventory-v3.vendor-sort.price", "Price");
                case InventoryShopSort.Rarity: return InventoryLocalization.Get("inventory-v3.vendor-sort.rarity", "Rarity");
                case InventoryShopSort.Name: return InventoryLocalization.Get("inventory-v3.vendor-sort.name", "Name");
                default: return InventoryLocalization.Get("inventory-v3.vendor-sort.default", "Default");
            }
        }

        // Categories in the enum's order; Junk after them.
        private static int Rank(string key) =>
            Enum.TryParse(key, out InventoryItemCategory category) ? (int)category : key == Junk ? 100 : 200;
    }
}
