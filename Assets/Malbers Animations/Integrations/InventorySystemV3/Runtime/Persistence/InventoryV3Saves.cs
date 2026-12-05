using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Save slots. Each slot is one folder with one save document, so slots never share state. The default slot keeps
    /// the file where earlier V3 versions wrote it. Call these from your menus, for example SetSlot then load the
    /// first level for "Continue", or NewGame for "New Game".
    /// </summary>
    public static class InventoryV3Saves
    {
        public const string DefaultSlot = "default";
        public const string DefaultFileName = "inventory-v3-world.json";

        private static string activeSlot = DefaultSlot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => activeSlot = DefaultSlot;

        /// <summary>The slot the next save and load use.</summary>
        public static string ActiveSlot => activeSlot;

        /// <summary>Raised when the active slot changes.</summary>
        public static event Action<string> SlotChanged;

        public static string Root => Path.Combine(InventoryStorageEnvironment.PersistentRoot, "InventorySystemV3");

        /// <summary>Use this slot from now on. Load a scene (or call the coordinator's Load) to play it.</summary>
        public static void SetSlot(string slot)
        {
            string clean = Clean(slot);
            if (clean == activeSlot) return;
            activeSlot = clean;
            SlotChanged?.Invoke(activeSlot);
        }

        /// <summary>Starts a slot from scratch: deletes its save and makes it active.</summary>
        public static void NewGame(string slot = DefaultSlot)
        {
            Delete(slot);
            SetSlot(slot);
        }

        public static bool Exists(string slot, string fileName = DefaultFileName) => File.Exists(PathFor(slot, fileName));

        /// <summary>Deletes a slot's save, its backup and its temporary file. Quarantined copies are kept.</summary>
        public static void Delete(string slot, string fileName = DefaultFileName)
        {
            string path = PathFor(slot, fileName);
            foreach (string file in new[] { path, path + ".bak", path + ".tmp" })
                if (File.Exists(file)) File.Delete(file);
        }

        /// <summary>Every slot with a save.</summary>
        public static IReadOnlyList<string> List(string fileName = DefaultFileName)
        {
            var slots = new List<string>();
            if (File.Exists(PathFor(DefaultSlot, fileName))) slots.Add(DefaultSlot);
            string folder = Path.Combine(Root, "Slots");
            if (Directory.Exists(folder))
                slots.AddRange(Directory.GetDirectories(folder).Select(Path.GetFileName)
                    .Where(slot => slot != DefaultSlot && File.Exists(PathFor(slot, fileName))).OrderBy(slot => slot, StringComparer.Ordinal));
            return slots;
        }

        /// <summary>The save file of a slot. The default slot lives where earlier versions saved.</summary>
        public static string PathFor(string slot, string fileName = DefaultFileName)
        {
            string clean = Clean(slot);
            string file = string.IsNullOrWhiteSpace(fileName) ? DefaultFileName : fileName;
            return clean == DefaultSlot ? Path.Combine(Root, file) : Path.Combine(Root, "Slots", clean, file);
        }

        private static string Clean(string slot)
        {
            if (string.IsNullOrWhiteSpace(slot)) return DefaultSlot;
            char[] invalid = Path.GetInvalidFileNameChars();
            string clean = new string(slot.Trim().Select(character => invalid.Contains(character) ? '-' : character).ToArray());
            return clean.Length == 0 ? DefaultSlot : clean;
        }
    }

    /// <summary>Settings that belong to the player's device rather than a save slot: control rebinds and the chosen theme.</summary>
    [Serializable]
    public sealed class InventoryV3SettingsData
    {
        public string inputBindingOverrides;
        public string themeName;
    }

    public static class InventoryV3Settings
    {
        public static string PathFor() => Path.Combine(InventoryV3Saves.Root, "settings.json");

        public static InventoryV3SettingsData Load()
        {
            try
            {
                string path = PathFor();
                if (File.Exists(path)) return JsonUtility.FromJson<InventoryV3SettingsData>(File.ReadAllText(path)) ?? new InventoryV3SettingsData();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Inventory V3] Settings could not be read and were reset: " + exception.Message);
            }
            return new InventoryV3SettingsData();
        }

        public static void Save(InventoryV3SettingsData settings)
        {
            try { AtomicJsonFile.WriteAllText(PathFor(), JsonUtility.ToJson(settings ?? new InventoryV3SettingsData(), true)); }
            catch (Exception exception) { Debug.LogWarning("[Inventory V3] Settings could not be saved: " + exception.Message); }
        }
    }
}
