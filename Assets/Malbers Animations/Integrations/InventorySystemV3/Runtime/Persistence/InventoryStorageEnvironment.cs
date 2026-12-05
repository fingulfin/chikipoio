using System;
using System.IO;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Storage boundary shared by every Inventory V3 persistence surface. Production
    /// defaults remain unchanged; tests and host applications may temporarily scope
    /// storage without touching the developer's normal persistent data.
    /// </summary>
    public static class InventoryStorageEnvironment
    {
        private static string rootOverride;
        private static string preferenceNamespace;

        public static string PersistentRoot => string.IsNullOrWhiteSpace(rootOverride)
            ? Application.persistentDataPath
            : rootOverride;

        public static string PreferenceKey(string stableKey) => string.IsNullOrWhiteSpace(preferenceNamespace)
            ? stableKey
            : $"{preferenceNamespace}.{stableKey}";

        public static IDisposable PushScope(string persistentRoot, string playerPrefsNamespace = null)
        {
            if (string.IsNullOrWhiteSpace(persistentRoot))
                throw new ArgumentException("A scoped persistence root is required.", nameof(persistentRoot));

            string previousRoot = rootOverride;
            string previousNamespace = preferenceNamespace;
            // Control rebinds live in the shared controls file; scope it to the same folder.
            IDisposable controls = MalbersAnimations.Controls.ControlSettingsStore.PushScope(persistentRoot);
            rootOverride = Path.GetFullPath(persistentRoot);
            preferenceNamespace = string.IsNullOrWhiteSpace(playerPrefsNamespace)
                ? $"InventoryV3.Scope.{Guid.NewGuid():N}"
                : playerPrefsNamespace.Trim();
            return new Scope(() =>
            {
                rootOverride = previousRoot;
                preferenceNamespace = previousNamespace;
                controls.Dispose();
            });
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            rootOverride = null;
            preferenceNamespace = null;
        }

        private sealed class Scope : IDisposable
        {
            private Action restore;

            public Scope(Action restoreAction) => restore = restoreAction;

            public void Dispose()
            {
                Action action = restore;
                restore = null;
                action?.Invoke();
            }
        }
    }
}
