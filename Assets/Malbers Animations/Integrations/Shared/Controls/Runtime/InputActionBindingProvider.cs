using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MalbersAnimations.Controls
{
    /// <summary>
    /// A provider whose rows are Input System actions it can change directly (a character's PlayerInput). It layers three
    /// things on each binding: the action's own default, then any clash layout, then the player's rebinds (saved in the
    /// shared controls file under <see cref="Id"/>). Nothing is ever written to the asset on disk, and every override it
    /// applied is removed again when it's released or play ends, so a shared in-memory asset is left as it was found.
    /// </summary>
    public abstract class InputActionBindingProvider : IControlBindingProvider, IDisposable
    {
        private static readonly List<InputActionBindingProvider> live = new List<InputActionBindingProvider>();
        private static bool quitHooked;

        // (action, device, slot) → path the player chose; "" means that binding is switched off.
        private readonly Dictionary<(string, ControlDevice, int), string> player = new Dictionary<(string, ControlDevice, int), string>();
        private readonly HashSet<InputAction> touched = new HashSet<InputAction>();
        private List<ControlBindingRow> rows;
        private int rowsFrame = -1;
        private bool released;

        protected InputActionBindingProvider(string id, string displayName, int order)
        {
            Id = id;
            DisplayName = displayName;
            Order = order;
            live.Add(this);
            if (!quitHooked)
            {
                quitHooked = true;
                Application.quitting += ReleaseAll;
            }
        }

        public string Id { get; }
        public string DisplayName { get; protected set; }
        public int Order { get; }
        public virtual bool IsAvailable => !released;
        public event Action Changed;

        /// <summary>
        /// The rows, built fresh at most once a frame: what a character listens to can change after it starts (other
        /// components connect to its input rows in their own Start).
        /// </summary>
        public IReadOnlyList<ControlBindingRow> Rows
        {
            get
            {
                if (rows == null || rowsFrame != Time.frameCount)
                {
                    rows = BuildRowsWithLayout();
                    rowsFrame = Time.frameCount;
                }
                return rows;
            }
        }

        /// <summary>The action with this name, whether or not it's listed (layouts can switch off unlisted ones).</summary>
        public virtual InputAction FindAction(string actionName)
        {
            foreach (ControlBindingRow row in Rows)
                if (row.Action == actionName) return GetAction(row);
            return null;
        }

        /// <summary>The rows this provider lists, each with its <see cref="InputAction"/> in <see cref="ControlBindingRow.Tag"/>.</summary>
        protected abstract List<ControlBindingRow> BuildRows();

        /// <summary>Builds the rows again (for example after the character's input rows change) and re-applies bindings.</summary>
        public void RefreshRows()
        {
            rows = null;
            ApplyAll();
            RaiseChanged();
        }

        /// <summary>
        /// Reads the saved rebinds and applies defaults, layout and rebinds. Call once after creating it. Without
        /// <paramref name="readSaved"/> (the Helper's report) nothing saved is read, and nothing is ever written.
        /// </summary>
        public void Load(bool readSaved = true)
        {
            player.Clear();
            readOnly = !readSaved;
            if (readSaved)
                foreach (ControlOverride entry in ControlSettingsStore.GetOverrides(Id))
                    if (entry.TryGetDevice(out ControlDevice device)) player[(entry.action, device, entry.slot)] = entry.path ?? string.Empty;
            ControlLayouts.Changed -= HandleLayoutsChanged;
            ControlLayouts.Changed += HandleLayoutsChanged;
            rows = null;
            ApplyAll();
        }

        public InputAction GetAction(ControlBindingRow row) => row?.Tag as InputAction;

        public IReadOnlyList<string> GetPaths(ControlBindingRow row, ControlDevice device)
        {
            var paths = new List<string>();
            InputAction action = GetAction(row);
            if (action == null || row.IsOff) return paths;
            foreach (int index in ControlDevices.Slots(action, device))
            {
                string path = action.bindings[index].effectivePath;
                if (!string.IsNullOrEmpty(path)) paths.Add(path);
            }
            // Read-only rows (Move, Look) show their composite parts too: W A S D.
            if (row.ReadOnly)
                foreach (InputBinding binding in action.bindings)
                    if (binding.isPartOfComposite && ControlDevices.Of(binding.path) == device && !string.IsNullOrEmpty(binding.effectivePath) &&
                        !paths.Contains(binding.effectivePath))
                        paths.Add(binding.effectivePath);
            return paths;
        }

        public string GetDefaultPath(ControlBindingRow row, ControlDevice device)
        {
            InputAction action = GetAction(row);
            if (action == null) return null;
            string layout = ControlLayouts.DefaultFor(Id, row.Action, device);
            if (layout != null) return layout;
            int index = ControlDevices.BindingIndex(action, device, 0);
            return index >= 0 ? action.bindings[index].path : null;
        }

        public int GetBindingIndex(ControlBindingRow row, ControlDevice device) =>
            ControlDevices.BindingIndex(GetAction(row), device, 0);

        public bool Apply(ControlBindingRow row, ControlDevice device, string path)
        {
            InputAction action = GetAction(row);
            if (action == null || row == null || !row.CanRebind(device) || string.IsNullOrEmpty(path)) return false;
            List<int> slots = ControlDevices.Slots(action, device);
            if (slots.Count == 0) return false;
            ClearPlayer(row.Action, device);
            string natural = GetDefaultPath(row, device);
            if (!string.Equals(path, natural, StringComparison.OrdinalIgnoreCase) || slots.Count > 1)
                player[(row.Action, device, 0)] = path;
            // A second key (Reload is R and 3) would keep working unseen, so it's switched off (RB-D22).
            for (int slot = 1; slot < slots.Count; slot++) player[(row.Action, device, slot)] = string.Empty;
            ApplyAction(row.Action, action);
            Save();
            RaiseChanged();
            return true;
        }

        public bool Reset(ControlBindingRow row, ControlDevice device)
        {
            InputAction action = GetAction(row);
            if (action == null || row.IsLockedOn(device)) return false;
            ClearPlayer(row.Action, device);
            ApplyAction(row.Action, action);
            Save();
            RaiseChanged();
            return true;
        }

        public void ResetAll()
        {
            player.Clear();
            ApplyAll();
            Save();
            RaiseChanged();
        }

        /// <summary>
        /// Takes the overrides already on the actions (applied by other code, such as a product restoring its own saved
        /// JSON) as the player's choices: they are kept, saved and re-applied from now on. Locked devices are skipped.
        /// </summary>
        public void AdoptOverrides()
        {
            player.Clear();
            foreach (ControlBindingRow row in Rows)
            {
                InputAction action = GetAction(row);
                if (action == null || row.ReadOnly) continue;
                foreach (ControlDevice device in new[] { ControlDevice.KeyboardMouse, ControlDevice.Gamepad })
                {
                    if (row.IsLockedOn(device)) continue;
                    List<int> slots = ControlDevices.Slots(action, device);
                    string layout = ControlLayouts.DefaultFor(Id, row.Action, device);
                    for (int slot = 0; slot < slots.Count; slot++)
                    {
                        string current = action.bindings[slots[slot]].overridePath;
                        if (current == null || (slot == 0 && current == layout)) continue;
                        if (slot == 0 && string.Equals(current, action.bindings[slots[slot]].path, StringComparison.OrdinalIgnoreCase)) continue;
                        player[(row.Action, device, slot)] = current;
                    }
                }
            }
            ApplyAll();
            Save();
            RaiseChanged();
        }

        /// <summary>Removes every override this provider applied and stops listening. The asset is as it was found.</summary>
        public void Dispose()
        {
            if (released) return;
            released = true;
            ControlLayouts.Changed -= HandleLayoutsChanged;
            foreach (InputAction action in touched)
                if (action != null) action.RemoveAllBindingOverrides();
            touched.Clear();
            live.Remove(this);
            OnReleased();
            ControlBindingProviders.Unregister(this);
        }

        protected virtual void OnReleased() { }

        protected void RaiseChanged() => Changed?.Invoke();

        private void HandleLayoutsChanged()
        {
            if (released) return;
            rows = null;
            ApplyAll();
            RaiseChanged();
        }

        private List<ControlBindingRow> BuildRowsWithLayout()
        {
            List<ControlBindingRow> built = BuildRows() ?? new List<ControlBindingRow>();
            foreach (ControlBindingRow row in built)
            {
                row.Section ??= "character";
                ControlSections.Apply(row);
                row.OffReason = ControlLayouts.OffReasonFor(Id, row.Action);
            }
            return built;
        }

        private void ApplyAll()
        {
            var names = new HashSet<string>();
            foreach (ControlBindingRow row in Rows)
                if (!row.ReadOnly) names.Add(row.Action);
            foreach ((string, ControlDevice, int) key in player.Keys) names.Add(key.Item1);
            foreach (string name in ControlLayouts.ActionsFor(Id)) names.Add(name);
            foreach (string name in previouslyLaidOut) names.Add(name);
            previouslyLaidOut.Clear();
            foreach (string name in ControlLayouts.ActionsFor(Id)) previouslyLaidOut.Add(name);
            foreach (string name in names)
            {
                InputAction action = FindAction(name);
                if (action != null) ApplyAction(name, action);
            }
        }

        // Actions a layout touched last time, so they're put back when the layout goes.
        private readonly HashSet<string> previouslyLaidOut = new HashSet<string>();

        private void ApplyAction(string actionName, InputAction action)
        {
            bool off = ControlLayouts.OffReasonFor(Id, actionName) != null;
            foreach (ControlDevice device in new[] { ControlDevice.KeyboardMouse, ControlDevice.Gamepad })
            {
                List<int> slots = ControlDevices.Slots(action, device);
                string layout = ControlLayouts.DefaultFor(Id, actionName, device);
                for (int slot = 0; slot < slots.Count; slot++)
                {
                    string desired = off ? string.Empty
                        : player.TryGetValue((actionName, device, slot), out string chosen) ? chosen
                        : slot == 0 ? layout : null;
                    string current = action.bindings[slots[slot]].overridePath;
                    if (desired == null)
                    {
                        if (current != null) action.RemoveBindingOverride(slots[slot]);
                    }
                    else if (current != desired)
                    {
                        action.ApplyBindingOverride(slots[slot], desired);
                        touched.Add(action);
                    }
                }
            }
        }

        private void ClearPlayer(string actionName, ControlDevice device)
        {
            var remove = new List<(string, ControlDevice, int)>();
            foreach ((string, ControlDevice, int) key in player.Keys)
                if (key.Item1 == actionName && key.Item2 == device) remove.Add(key);
            foreach ((string, ControlDevice, int) key in remove) player.Remove(key);
        }

        private bool readOnly;

        private void Save()
        {
            if (readOnly) return;
            var overrides = new List<ControlOverride>();
            foreach (KeyValuePair<(string, ControlDevice, int), string> entry in player)
                overrides.Add(new ControlOverride(Id, entry.Key.Item1, entry.Key.Item2, entry.Key.Item3, entry.Value));
            ControlSettingsStore.ReplaceProvider(Id, overrides);
        }

        private static void ReleaseAll()
        {
            foreach (InputActionBindingProvider provider in new List<InputActionBindingProvider>(live)) provider.Dispose();
        }

        /// <summary>"SpeedUp" → "Speed up", "Holster1" → "Holster 1", "Heavy Attack" → "Heavy attack".</summary>
        public static string Tidy(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return string.Empty;
            var builder = new StringBuilder();
            string trimmed = name.Trim().Replace('_', ' ');
            for (int i = 0; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                char previous = i > 0 ? trimmed[i - 1] : ' ';
                bool boundary = i > 0 && previous != ' ' && c != ' ' &&
                                ((char.IsUpper(c) && !char.IsUpper(previous)) || (char.IsDigit(c) && !char.IsDigit(previous)) ||
                                 (char.IsLetter(c) && char.IsDigit(previous)));
                if (boundary) builder.Append(' ');
                builder.Append(c);
            }
            string[] words = builder.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 1; i < words.Length; i++)
                if (words[i].Length > 1 && !IsAllUpper(words[i])) words[i] = char.ToLowerInvariant(words[i][0]) + words[i].Substring(1);
            return string.Join(" ", words);
        }

        private static bool IsAllUpper(string word)
        {
            foreach (char c in word) if (char.IsLetter(c) && !char.IsUpper(c)) return false;
            return true;
        }
    }

    /// <summary>
    /// The Character section for any character that uses a Unity <see cref="PlayerInput"/>: every button action in its
    /// active map, named after the action ("SpeedUp" → "Speed up"); Move and Look are shown read-only.
    /// </summary>
    public class PlayerInputBindingProvider : InputActionBindingProvider
    {
        public override InputAction FindAction(string actionName) =>
            Player != null && Player.actions != null ? Player.actions.FindAction(actionName, false) : null;

        public const string ProviderId = "character";

        public PlayerInputBindingProvider(PlayerInput player, int order = 10)
            : base(ProviderId, player != null ? player.gameObject.name : "Character", order)
        {
            Player = player;
        }

        public PlayerInput Player { get; }

        public override bool IsAvailable => base.IsAvailable && Player != null && Player.actions != null;

        /// <summary>The map whose buttons are listed: the player's current map, else its first.</summary>
        protected InputActionMap ActiveMap =>
            Player == null || Player.actions == null ? null
            : Player.currentActionMap ?? (Player.actions.actionMaps.Count > 0 ? Player.actions.actionMaps[0] : null);

        protected override List<ControlBindingRow> BuildRows()
        {
            var result = new List<ControlBindingRow>();
            InputActionMap map = ActiveMap;
            if (map == null) return result;
            foreach (InputAction action in map.actions)
            {
                if (action.type == InputActionType.Button) result.Add(ButtonRow(action, Tidy(action.name)));
                else if (IsStick(action)) result.Add(ReadOnlyRow(action));
            }
            return result;
        }

        protected ControlBindingRow ButtonRow(InputAction action, string label)
        {
            bool menu = IsMenuName(action.name);
            int startIndex = ControlDevices.BindingIndex(action, ControlDevice.Gamepad, 0);
            bool onStart = startIndex >= 0 && string.Equals(action.bindings[startIndex].path, "<Gamepad>/start", StringComparison.OrdinalIgnoreCase);
            return new ControlBindingRow
            {
                Action = action.name,
                Label = label,
                Description = string.Empty,
                Section = "character",
                Contexts = ControlContext.World,
                IsMenuButton = menu,
                // Start always opens menus (the same lock as the inventory's): a pause row on Start stays there.
                Locked = menu && onStart ? ControlDeviceMask.Gamepad : ControlDeviceMask.None,
                Tag = action
            };
        }

        protected ControlBindingRow ReadOnlyRow(InputAction action) => new ControlBindingRow
        {
            Action = action.name,
            Label = Tidy(action.name),
            Description = string.Empty,
            Section = "character",
            Contexts = ControlContext.World,
            ReadOnly = true,
            Tag = action
        };

        protected static bool IsStick(InputAction action) =>
            action.type != InputActionType.Button &&
            (string.Equals(action.name, "Move", StringComparison.OrdinalIgnoreCase) || string.Equals(action.name, "Look", StringComparison.OrdinalIgnoreCase));

        protected static bool IsMenuName(string name) =>
            string.Equals(name, "Pause", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "Inventory", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "Menu", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Keeps track of the one player character whose controls the Controls screen lists. A product calls
    /// <see cref="Use"/> with the player's GameObject; the best provider for it is made (Malbers characters get row names
    /// from their MInputLink when that support is installed), loaded from the save file and registered.
    /// </summary>
    public static class ControlCharacter
    {
        /// <summary>Makes a provider for a player, or returns null when it doesn't apply.</summary>
        public delegate InputActionBindingProvider Factory(GameObject player);

        private static readonly List<(int priority, Factory factory)> factories = new List<(int, Factory)>();
        private static GameObject currentPlayer;

        public static InputActionBindingProvider Current { get; private set; }

        /// <summary>Raised when the character provider changes (made, replaced or released).</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            currentPlayer = null;
            Current = null;
            Changed = null;
        }

        /// <summary>Adds a way to make a provider; higher priorities are tried first.</summary>
        public static void AddFactory(int priority, Factory factory)
        {
            if (factory == null) return;
            factories.RemoveAll(entry => entry.factory == factory);
            factories.Add((priority, factory));
            factories.Sort((a, b) => b.priority.CompareTo(a.priority));
        }

        /// <summary>Lists this player's controls. Does nothing when it's already the one listed.</summary>
        public static InputActionBindingProvider Use(GameObject player)
        {
            if (player == null) return Current;
            if (currentPlayer == player && Current != null && Current.IsAvailable) return Current;
            Release(currentPlayer);
            InputActionBindingProvider made = null;
            foreach ((int _, Factory factory) in factories)
            {
                try { made = factory(player); }
                catch (Exception exception) { Debug.LogWarning("[Malbers Controls] A character controls provider failed: " + exception.Message); }
                if (made != null) break;
            }
            if (made == null)
            {
                PlayerInput input = player.GetComponentInParent<PlayerInput>();
                if (input == null) input = player.GetComponentInChildren<PlayerInput>();
                if (input != null) made = new PlayerInputBindingProvider(input);
            }
            if (made == null) return null;
            currentPlayer = player;
            Current = made;
            made.Load();
            ControlBindingProviders.Register(made);
            Changed?.Invoke();
            return made;
        }

        /// <summary>Stops listing this player's controls and puts its bindings back as they were.</summary>
        public static void Release(GameObject player)
        {
            if (Current == null || (player != null && currentPlayer != player)) return;
            InputActionBindingProvider old = Current;
            Current = null;
            currentPlayer = null;
            old.Dispose();
            Changed?.Invoke();
        }
    }
}
