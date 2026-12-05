using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MalbersAnimations.Controls
{
    /// <summary>One changed control: which product, which action, which device column and slot, and the new path.</summary>
    [Serializable]
    public sealed class ControlOverride
    {
        /// <summary>Stable product id, such as "inventory-v3", "character" or "questforge".</summary>
        public string provider;
        /// <summary>The action's name inside that product.</summary>
        public string action;
        /// <summary><see cref="ControlDevices.KeyboardMouseId"/> or <see cref="ControlDevices.GamepadId"/>.</summary>
        public string device;
        /// <summary>The binding's position among that device's bindings (0 is the first).</summary>
        public int slot;
        /// <summary>The control path, such as "&lt;Gamepad&gt;/buttonWest"; empty means the binding is switched off.</summary>
        public string path;

        public ControlOverride() { }

        public ControlOverride(string provider, string action, ControlDevice device, int slot, string path)
        {
            this.provider = provider;
            this.action = action;
            this.device = ControlDevices.ToId(device);
            this.slot = slot;
            this.path = path ?? string.Empty;
        }

        public bool TryGetDevice(out ControlDevice value) => ControlDevices.TryParse(device, out value);

        internal bool SameSlot(ControlOverride other) =>
            other != null && provider == other.provider && action == other.action && device == other.device && slot == other.slot;
    }

    [Serializable]
    internal sealed class ControlSettingsData
    {
        public int version = 1;
        public List<ControlOverride> overrides = new List<ControlOverride>();
        public List<string> migrated = new List<string>();
    }

    /// <summary>
    /// The one place every product's control rebinds are saved: <c>&lt;persistentDataPath&gt;/Malbers/controls.json</c>.
    /// Written straight away on every change (so a rebind survives a quit with no game save) and shared by every
    /// product and save slot. Each product owns its own entries by provider id.
    /// </summary>
    public static class ControlSettingsStore
    {
        public const string FolderName = "Malbers";
        public const string FileName = "controls.json";

        private static string rootOverride;
        private static ControlSettingsData data;
        private static string loadedPath;

        /// <summary>Raised after a product's entries change (the argument is its provider id, or null for everything).</summary>
        public static event Action<string> Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            rootOverride = null;
            data = null;
            loadedPath = null;
            Changed = null;
        }

        /// <summary>The folder holding the file (the persistent data path unless a scope is pushed).</summary>
        public static string Root => string.IsNullOrWhiteSpace(rootOverride) ? Application.persistentDataPath : rootOverride;

        public static string FilePath => Path.Combine(Root, FolderName, FileName);

        /// <summary>
        /// Points the store at another folder until the returned scope is disposed. For tests and hosts that keep
        /// their data elsewhere; the developer's real file is never touched.
        /// </summary>
        public static IDisposable PushScope(string root)
        {
            if (string.IsNullOrWhiteSpace(root)) throw new ArgumentException("A root folder is required.", nameof(root));
            string previous = rootOverride;
            rootOverride = Path.GetFullPath(root);
            data = null;
            return new Scope(() =>
            {
                rootOverride = previous;
                data = null;
            });
        }

        /// <summary>Forgets what was read, so the next call reads the file again (as a fresh launch would).</summary>
        public static void Reload() => data = null;

        /// <summary>Every saved entry for one product.</summary>
        public static List<ControlOverride> GetOverrides(string provider)
        {
            var result = new List<ControlOverride>();
            foreach (ControlOverride entry in Data.overrides)
                if (entry != null && entry.provider == provider) result.Add(Copy(entry));
            return result;
        }

        /// <summary>True when the product has at least one saved entry.</summary>
        public static bool HasOverrides(string provider)
        {
            foreach (ControlOverride entry in Data.overrides)
                if (entry != null && entry.provider == provider) return true;
            return false;
        }

        /// <summary>
        /// Replaces every entry of one product with <paramref name="overrides"/> and saves when anything changed.
        /// Entries for other products are kept.
        /// </summary>
        public static void ReplaceProvider(string provider, IEnumerable<ControlOverride> overrides)
        {
            if (string.IsNullOrEmpty(provider)) return;
            ControlSettingsData current = Data;
            var next = new List<ControlOverride>();
            foreach (ControlOverride entry in current.overrides)
                if (entry != null && entry.provider != provider) next.Add(entry);
            var mine = new List<ControlOverride>();
            if (overrides != null)
                foreach (ControlOverride entry in overrides)
                {
                    if (entry == null || string.IsNullOrEmpty(entry.action)) continue;
                    ControlOverride copy = Copy(entry);
                    copy.provider = provider;
                    mine.RemoveAll(existing => existing.SameSlot(copy));
                    mine.Add(copy);
                }
            if (SameEntries(current.overrides, provider, mine)) return;
            next.AddRange(mine);
            current.overrides = next;
            Save();
            Changed?.Invoke(provider);
        }

        /// <summary>Removes every entry of one product.</summary>
        public static void ClearProvider(string provider) => ReplaceProvider(provider, null);

        /// <summary>True when a one-time import (for example an older save location) has already run.</summary>
        public static bool IsMigrated(string source) => !string.IsNullOrEmpty(source) && Data.migrated.Contains(source);

        /// <summary>Records that a one-time import ran, so it never runs again.</summary>
        public static void MarkMigrated(string source)
        {
            if (string.IsNullOrEmpty(source) || Data.migrated.Contains(source)) return;
            Data.migrated.Add(source);
            Save();
        }

        private static ControlSettingsData Data
        {
            get
            {
                string path = FilePath;
                if (data != null && loadedPath == path) return data;
                loadedPath = path;
                data = Read(path) ?? new ControlSettingsData();
                data.overrides ??= new List<ControlOverride>();
                data.migrated ??= new List<string>();
                return data;
            }
        }

        private static ControlSettingsData Read(string path)
        {
            foreach (string candidate in new[] { path, path + ".bak" })
            {
                try
                {
                    if (!File.Exists(candidate)) continue;
                    var read = JsonUtility.FromJson<ControlSettingsData>(File.ReadAllText(candidate));
                    if (read != null) return read;
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[Malbers Controls] {candidate} couldn't be read ({exception.Message}).");
                }
            }
            return null;
        }

        private static void Save()
        {
            string path = FilePath;
            try
            {
                string folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                string temporary = path + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(Data, true));
                if (!File.Exists(path))
                {
                    File.Move(temporary, path);
                    return;
                }
                string backup = path + ".bak";
                try
                {
                    if (File.Exists(backup)) File.Delete(backup);
                    File.Replace(temporary, path, backup, true);
                }
                catch (PlatformNotSupportedException)
                {
                    File.Copy(path, backup, true);
                    File.Copy(temporary, path, true);
                    File.Delete(temporary);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[Malbers Controls] Control settings couldn't be saved to {path} ({exception.Message}).");
            }
        }

        private static bool SameEntries(List<ControlOverride> all, string provider, List<ControlOverride> mine)
        {
            int count = 0;
            foreach (ControlOverride entry in all)
            {
                if (entry == null || entry.provider != provider) continue;
                count++;
                ControlOverride match = mine.Find(candidate => candidate.SameSlot(entry));
                if (match == null || (match.path ?? string.Empty) != (entry.path ?? string.Empty)) return false;
            }
            return count == mine.Count;
        }

        private static ControlOverride Copy(ControlOverride entry) => new ControlOverride
        {
            provider = entry.provider,
            action = entry.action,
            device = entry.device,
            slot = entry.slot,
            path = entry.path ?? string.Empty
        };

        private sealed class Scope : IDisposable
        {
            private Action restore;
            public Scope(Action restore) => this.restore = restore;

            public void Dispose()
            {
                Action action = restore;
                restore = null;
                action?.Invoke();
            }
        }
    }
}
