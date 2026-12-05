using System;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>How <see cref="InventoryShowIfAttribute"/> tests its source field when no values are given.</summary>
    public enum InventoryShowWhen
    {
        /// <summary>A bool is on, an object is assigned, a string has text, a number is above zero, a list has entries.</summary>
        Set,
        /// <summary>The opposite of <see cref="Set"/>.</summary>
        NotSet
    }

    /// <summary>
    /// Shows a field in the inspector only when another field next to it has a value. Several on one field must all pass.
    /// The source is resolved beside the field, so it works inside rows and lists. Hidden fields keep their values.
    /// <code>
    /// [InventoryShowIf(nameof(autoSave))]                                  // a bool is on
    /// [InventoryShowIf(nameof(capacityProfile), InventoryShowWhen.NotSet)] // an object is empty
    /// [InventoryShowIf(nameof(kind), InventoryLootRowKind.Item, InventoryLootRowKind.Currency)] // an enum is one of these
    /// </code>
    /// </summary>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = true, Inherited = true)]
    public sealed class InventoryShowIfAttribute : PropertyAttribute
    {
        public InventoryShowIfAttribute(string source) : this(source, InventoryShowWhen.Set) { }

        public InventoryShowIfAttribute(string source, InventoryShowWhen when)
        {
            Source = source;
            When = when;
            Values = Array.Empty<int>();
            order = -100;
        }

        public InventoryShowIfAttribute(string source, bool value) : this(source, value ? InventoryShowWhen.Set : InventoryShowWhen.NotSet) { }

        /// <summary>Shown when an enum or int source equals any of <paramref name="values"/>.</summary>
        public InventoryShowIfAttribute(string source, params object[] values) : this(source, InventoryShowWhen.Set)
        {
            Values = new int[values?.Length ?? 0];
            for (int i = 0; i < Values.Length; i++) Values[i] = Convert.ToInt32(values[i]);
        }

        /// <summary>The sibling field that decides.</summary>
        public string Source { get; }
        public InventoryShowWhen When { get; }
        /// <summary>Enum or int values that show the field. Empty: <see cref="When"/> decides.</summary>
        public int[] Values { get; }
        /// <summary>Inverts the test.</summary>
        public bool Not { get; set; }
        /// <summary>Greys the field out instead of hiding it.</summary>
        public bool Grey { get; set; }
    }

    /// <summary>
    /// The phrase an Inventory V3 inspector shows in its description bar, in Malbers' voice and with no full stop.
    /// <see cref="PrefabWiring"/> marks components the Production UI builder fills in.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class InventoryDescriptionAttribute : Attribute
    {
        public InventoryDescriptionAttribute(string text) => Text = text;
        public string Text { get; }
        public bool PrefabWiring { get; set; }
    }
}
