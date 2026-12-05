#if MALBERS_QUESTFORGE
using System;
using System.Collections.Generic;
using MalbersAnimations.Controls;
using MalbersAnimations.Controls.UI;
using MalbersAnimations.QuestForge;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MalbersAnimations.InventorySystem.V3.Integrations.QuestForge
{
    /// <summary>
    /// QuestForge's rows on the shared Controls screen, from the Inventory V3 side (CONTROL_REBINDING_PLAN 4.7). It uses
    /// only QuestForge's public router API, so QuestForge's own store, prompts and old Controls panel stay in step both
    /// ways, and QuestForge's rebinds are mirrored into the shared controls file. While the shared screen is open,
    /// QuestForge is told a Controls screen is up (its Cancel routing, map pointer and "Open the Controls" objectives
    /// keep working). When QuestForge registers a provider of its own (after it adopts the shared core), this stands aside.
    /// </summary>
    public sealed class QuestForgeBindingLink : IControlBindingProvider, IDisposable
    {
        public const string ProviderId = "questforge";
        private static readonly string[] CharacterRows = { "OpenJournal", "OpenMap", "CloseMap", "PeekPath" };

        private readonly QuestForgeInputRouter router;
        private readonly Dictionary<string, QuestForgeCommandBinding> defaults = new Dictionary<string, QuestForgeCommandBinding>();
        private List<ControlBindingRow> rows;
        private bool mirroring;

        private QuestForgeBindingLink(QuestForgeInputRouter router)
        {
            this.router = router;
            foreach (QuestForgeCommandBinding binding in QuestForgeInputRouter.DefaultBindings) defaults[binding.ActionName] = binding;
            router.BindingsChanged += HandleQuestForgeChanged;
        }

        /// <summary>Makes a link for a router. With <paramref name="syncFromStore"/>, the shared file's rebinds are applied first.</summary>
        public static QuestForgeBindingLink Create(QuestForgeInputRouter router, bool syncFromStore)
        {
            if (router == null) return null;
            var link = new QuestForgeBindingLink(router);
            if (syncFromStore) link.SyncFromStore();
            return link;
        }

        public void Dispose()
        {
            if (router != null) router.BindingsChanged -= HandleQuestForgeChanged;
        }

        public string Id => ProviderId;
        public string DisplayName => "Quest Forge";
        public int Order => 40;
        public bool IsAvailable => router != null && router.isActiveAndEnabled && !HasNativeProvider;
        public event Action Changed;

        public IReadOnlyList<ControlBindingRow> Rows => rows ??= BuildRows();

        // Newer QuestForge versions register their own provider with this id: this link then stands aside.
        private bool HasNativeProvider => NativeQuestForge;

        /// <summary>True when QuestForge lists its own commands on the shared screen (it then also reports its screen state).</summary>
        public static bool NativeQuestForge
        {
            get
            {
                foreach (IControlBindingProvider provider in ControlBindingProviders.All)
                    if (!(provider is QuestForgeBindingLink) && provider.Id == ProviderId) return true;
                return false;
            }
        }

        private List<ControlBindingRow> BuildRows()
        {
            var result = new List<ControlBindingRow>();
            foreach (QuestForgeUICommand command in router.GetRebindableCommands())
            {
                string action = router.GetActionName(command);
                defaults.TryGetValue(action, out QuestForgeCommandBinding binding);
                bool confirm = command == QuestForgeUICommand.Submit || command == QuestForgeUICommand.Cancel;
                bool controls = command == QuestForgeUICommand.ToggleControlsMenu;
                result.Add(new ControlBindingRow
                {
                    Action = action,
                    Label = InputActionBindingProvider.Tidy(action),
                    Description = string.Empty,
                    Section = ProviderId,
                    Contexts = ToContexts(binding.Scope),
                    // Select and Back never move, and Start opens Controls inside QuestForge's screens (RB-D9, RB-D10).
                    Locked = confirm ? ControlDeviceMask.Both : controls ? ControlDeviceMask.Gamepad : ControlDeviceMask.None,
                    IsMenuButton = controls,
                    SharesWith = command == QuestForgeUICommand.MapFastTravel ? new[] { router.GetActionName(QuestForgeUICommand.Submit) }
                        : command == QuestForgeUICommand.Submit ? new[] { router.GetActionName(QuestForgeUICommand.MapFastTravel) } : null,
                    Tag = command
                });
            }
            return result;
        }

        private static ControlContext ToContexts(QuestForgeCommandScope scope)
        {
            if ((scope & QuestForgeCommandScope.Global) != 0) return ControlContext.Journal | ControlContext.Map | ControlContext.Dialogue;
            ControlContext result = ControlContext.None;
            if ((scope & QuestForgeCommandScope.Journal) != 0) result |= ControlContext.Journal;
            if ((scope & QuestForgeCommandScope.Map) != 0) result |= ControlContext.Map;
            if ((scope & QuestForgeCommandScope.Dialogue) != 0) result |= ControlContext.Dialogue;
            return result == ControlContext.None ? ControlContext.Journal | ControlContext.Map : result;
        }

        private static QuestForgeUICommand Command(ControlBindingRow row) => row?.Tag is QuestForgeUICommand command ? command : default;

        public InputAction GetAction(ControlBindingRow row) => row != null ? router.GetAction(Command(row)) : null;

        public IReadOnlyList<string> GetPaths(ControlBindingRow row, ControlDevice device)
        {
            var paths = new List<string>();
            InputAction action = GetAction(row);
            if (action == null) return paths;
            foreach (int index in ControlDevices.Slots(action, device))
            {
                string path = action.bindings[index].effectivePath;
                if (!string.IsNullOrEmpty(path)) paths.Add(path);
            }
            return paths;
        }

        public string GetDefaultPath(ControlBindingRow row, ControlDevice device) =>
            row != null && defaults.TryGetValue(row.Action, out QuestForgeCommandBinding binding)
                ? device == ControlDevice.Gamepad ? binding.Gamepad : binding.Keyboard
                : null;

        public int GetBindingIndex(ControlBindingRow row, ControlDevice device) => ControlDevices.BindingIndex(GetAction(row), device, 0);

        public bool Apply(ControlBindingRow row, ControlDevice device, string path)
        {
            int index = GetBindingIndex(row, device);
            if (row == null || index < 0 || !row.CanRebind(device)) return false;
            // QuestForge records it, saves its own list and refreshes its prompts; the mirror then saves it here too.
            router.ApplyBindingOverride(row.Action, index, path);
            return true;
        }

        public bool Reset(ControlBindingRow row, ControlDevice device)
        {
            InputAction action = GetAction(row);
            if (action == null || row.IsLockedOn(device)) return false;
            // QuestForge resets a command on both devices; keep the other device's rebind.
            ControlDevice other = device == ControlDevice.Gamepad ? ControlDevice.KeyboardMouse : ControlDevice.Gamepad;
            int otherIndex = GetBindingIndex(row, other);
            string keep = otherIndex >= 0 ? action.bindings[otherIndex].overridePath : null;
            router.ResetBinding(Command(row));
            if (!string.IsNullOrEmpty(keep)) router.ApplyBindingOverride(row.Action, otherIndex, keep);
            return true;
        }

        public void ResetAll() => router.RemoveAllBindingOverrides();

        // ─── Keeping QuestForge and the shared controls file in step ─────────────────────────────────────────────

        /// <summary>
        /// On start: the shared file wins (its rebinds are applied to QuestForge); if it has nothing for QuestForge yet,
        /// QuestForge's own rebinds are copied into it.
        /// </summary>
        private void SyncFromStore()
        {
            List<ControlOverride> saved = ControlSettingsStore.GetOverrides(ProviderId);
            if (saved.Count == 0)
            {
                Mirror();
                return;
            }
            mirroring = true;
            try
            {
                foreach (ControlBindingRow row in Rows)
                    foreach (ControlDevice device in new[] { ControlDevice.KeyboardMouse, ControlDevice.Gamepad })
                    {
                        if (row.IsLockedOn(device)) continue;
                        ControlOverride entry = saved.Find(value => value.action == row.Action && value.slot == 0 &&
                                                                    value.TryGetDevice(out ControlDevice d) && d == device);
                        int index = GetBindingIndex(row, device);
                        if (index < 0) continue;
                        string current = GetAction(row).bindings[index].overridePath;
                        if (entry != null && entry.path != current) router.ApplyBindingOverride(row.Action, index, entry.path);
                    }
            }
            finally { mirroring = false; }
            Mirror();
        }

        private void HandleQuestForgeChanged()
        {
            if (!mirroring) Mirror();
            Changed?.Invoke();
        }

        private void Mirror()
        {
            var overrides = new List<ControlOverride>();
            foreach (ControlBindingRow row in Rows)
            {
                InputAction action = GetAction(row);
                if (action == null) continue;
                foreach (ControlDevice device in new[] { ControlDevice.KeyboardMouse, ControlDevice.Gamepad })
                {
                    int index = GetBindingIndex(row, device);
                    string path = index >= 0 ? action.bindings[index].overridePath : null;
                    if (!string.IsNullOrEmpty(path)) overrides.Add(new ControlOverride(ProviderId, row.Action, device, 0, path));
                }
            }
            ControlSettingsStore.ReplaceProvider(ProviderId, overrides);
        }

        // ─── Life cycle: made when QuestForge's router appears, gone when it goes ────────────────────────────────

        private static QuestForgeBindingLink current;
        private static bool screenHooked;
        private static bool questForgeScreenOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var watcher = new GameObject("QuestForge Controls Link") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(watcher);
            watcher.AddComponent<Watcher>();
            // QuestForge's journal and map rows on the character are listed under QuestForge.
            foreach (string row in CharacterRows) ControlSections.Claim(row, ProviderId);
            ControlSections.Claim("AdvanceDialogue", ProviderId, ControlContext.Dialogue);
            if (!screenHooked)
            {
                screenHooked = true;
                ControlsScreen.AnyOpened += HandleScreenOpened;
                ControlsScreen.AnyClosed += HandleScreenClosed;
            }
        }

        private sealed class Watcher : MonoBehaviour
        {
            private void Update()
            {
                QuestForgeInputRouter router = QuestForgeInputRouter.Instance;
                if (current != null && (router == null || current.router != router || NativeQuestForge))
                {
                    ControlBindingProviders.Unregister(current);
                    current.Dispose();
                    current = null;
                }
                if (current == null && router != null && router.isActiveAndEnabled && !NativeQuestForge)
                {
                    current = Create(router, true);
                    ControlBindingProviders.Register(current);
                }
            }
        }

        private static void HandleScreenOpened(ControlsScreen screen)
        {
            QuestForgeUIStateCoordinator coordinator = QuestForgeUIStateCoordinator.Instance;
            // A QuestForge with its own provider reports its screen state itself.
            if (coordinator == null || questForgeScreenOpen || NativeQuestForge) return;
            questForgeScreenOpen = true;
            coordinator.Open(QuestForgeUIScreen.Controls);
            QuestUISteps.ScreenOpened(QuestForgeUIScreen.Controls);
        }

        private static void HandleScreenClosed(ControlsScreen screen)
        {
            if (!questForgeScreenOpen) return;
            questForgeScreenOpen = false;
            QuestForgeUIStateCoordinator.Instance?.Close(QuestForgeUIScreen.Controls);
        }
    }
}
#endif
