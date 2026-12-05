using System;
using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Integrations
{
    /// <summary>
    /// Maps status effect damage types (Fire, Ice, Poison…) to Malbers Elements, so effect damage carries the Element:
    /// floating numbers take its colour and targets' Element weaknesses apply. A default map ships in a Resources folder
    /// and is found automatically; names match the Malbers Element assets. It is the only one the game reads, so there is no
    /// Create menu for another: edit the shipped one.
    /// </summary>
    public sealed class MalbersDamageTypeMap : ScriptableObject
    {
        public const string ResourceName = "InventoryV3 Damage Types";

        [Serializable]
        public sealed class Entry
        {
            public string damageType;
            public StatElement element;
        }

        [SerializeField] private List<Entry> entries = new List<Entry>();

        public IReadOnlyList<Entry> Entries => entries;

        private static MalbersDamageTypeMap loaded;
        private static bool searched;

        /// <summary>The Malbers Element for a damage type name, or null.</summary>
        public static StatElement Find(string damageType)
        {
            if (string.IsNullOrWhiteSpace(damageType)) return null;
            if (!searched) { loaded = Resources.Load<MalbersDamageTypeMap>(ResourceName); searched = true; }
            return loaded != null ? loaded.Get(damageType) : null;
        }

        /// <summary>The damage type name for a Malbers Element (its own name when the map has no entry for it), or empty.</summary>
        public static string TypeOf(StatElement element)
        {
            if (element == null) return string.Empty;
            if (!searched) { loaded = Resources.Load<MalbersDamageTypeMap>(ResourceName); searched = true; }
            if (loaded != null)
                foreach (Entry entry in loaded.entries)
                    if (entry != null && entry.element == element && !string.IsNullOrWhiteSpace(entry.damageType)) return entry.damageType;
            return element.name;
        }

        public StatElement Get(string damageType)
        {
            foreach (Entry entry in entries)
                if (entry != null && entry.element != null && string.Equals(entry.damageType, damageType, StringComparison.OrdinalIgnoreCase))
                    return entry.element;
            return null;
        }

        public void SetEntries(IEnumerable<Entry> values) => entries = new List<Entry>(values ?? Array.Empty<Entry>());

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() { loaded = null; searched = false; }
    }
}
