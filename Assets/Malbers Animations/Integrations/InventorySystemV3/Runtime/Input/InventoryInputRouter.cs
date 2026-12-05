using System;
using System.Collections.Generic;
using MalbersAnimations.ControlPrompts;
using MalbersAnimations.Controls;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryInputCommand
    {
        ToggleInventory,
        Cancel,
        Submit,
        Interact,
        QuickTransfer,
        PreviousTab,
        NextTab,
        PreviousPage,
        NextPage,
        PreviousHotbar,
        NextHotbar,
        FocusActions,
        // Appended: never reorder, values are persisted by callers.
        Pin,
        Secondary,
        /// <summary>Cycles a list's sort order (vendor Buy and Sell). Right-stick click / R.</summary>
        Sort,
        /// <summary>Swaps the main-hand and off-hand weapons during gameplay. X / D-pad up.</summary>
        SwapHands,
        /// <summary>Switches the ranged weapon to its next ammo during gameplay. G; unbound on a gamepad until rebound.</summary>
        NextAmmo,
        /// <summary>Held over something with a tooltip to show its extended version. Left Alt; keyboard only.</summary>
        MoreDetail
    }

    public enum InventoryInputDeviceMode
    {
        KeyboardMouse,
        Gamepad
    }

    /// <summary>
    /// Single rebindable command boundary for Inventory V3. A supplied InputActionAsset
    /// is used when available; otherwise an equivalent runtime map is created so the
    /// module remains usable immediately and can still be rebound through this API.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    [DisallowMultipleComponent]
    public sealed class InventoryInputRouter : MonoBehaviour
    {
        /// <summary>This product's id in the shared controls file (<see cref="ControlSettingsStore"/>).</summary>
        public const string StoreProvider = "inventory-v3";
        // Where rebinds were kept before the shared controls file; read once, then removed.
        private const string OverridePreferenceKey = "Malbers.InventoryV3.InputOverrides";
        private const string MigratedPlayerPrefs = "inventory-v3.playerprefs";
        private const string MigratedSettings = "inventory-v3.settings";
        private const string MigratedSaveFile = "inventory-v3.save";

        [SerializeField] private InputActionAsset actions;
        [SerializeField] private string actionMapName = "InventoryV3";
        [SerializeField, Min(0.05f)] private float repeatDelay = 0.32f;
        [SerializeField, Min(0.02f)] private float repeatRate = 0.10f;
        [SerializeField] private bool persistBindingOverrides = true;

        private InputActionMap map;
        private InputAction hotbarCycle;
        private bool ownsRuntimeMap;
        private int heldHotbarDirection;
        private float nextRepeatTime;
        private IDisposable anyButtonWatcher;
        private const float StickActivation = 0.5f;
        private const float MouseActivationPixels = 4f;

        public InventoryInputDeviceMode DeviceMode { get; private set; } = InventoryInputDeviceMode.KeyboardMouse;
        public InputActionAsset ActionAsset => actions;

        public event Action<InventoryInputCommand> CommandPerformed;
        /// <summary>Raised when a command's control is first pressed (before or with <see cref="CommandPerformed"/>).</summary>
        public event Action<InventoryInputCommand> CommandStarted;
        /// <summary>Raised when a command's control is released. Used for hold-to-confirm.</summary>
        public event Action<InventoryInputCommand> CommandReleased;
        public event Action<int> HotbarSlotPerformed;
        public event Action<InventoryInputDeviceMode> DeviceModeChanged;
        /// <summary>Raised when the player picks up another brand of gamepad (Xbox, PlayStation, Switch), so icons follow.</summary>
        public event Action GamepadFamilyChanged;
        /// <summary>The brand of the gamepad in use; Generic until one is used.</summary>
        public ControlDeviceFamily GamepadFamily { get; private set; } = ControlDeviceFamily.Generic;
        /// <summary>Raised after a binding override is applied, restored, or removed, so prompts can refresh.</summary>
        public event Action BindingsChanged;

        private void Awake()
        {
            EnsureInitialized();
        }

        public void EnsureInitialized()
        {
            if (map != null) return;
            BuildOrFindMap();
            LoadBindingOverrides();
            BindCallbacks();
        }

        private InventoryRouterBindingProvider bindingProvider;

        /// <summary>This router's rows on the shared Controls screen.</summary>
        public InventoryRouterBindingProvider BindingProvider => bindingProvider;

        /// <summary>The action with this name in the router's map, or null.</summary>
        public InputAction FindAction(string actionName)
        {
            EnsureInitialized();
            return map?.FindAction(actionName, false);
        }

        private void OnEnable()
        {
            EnsureInitialized();
            bindingProvider ??= new InventoryRouterBindingProvider(this);
            ControlBindingProviders.Register(bindingProvider);
            // A character with a Unity PlayerInput gets its own Character section, with no setup (the Malbers bridge
            // does this for Malbers characters; this finds any other player).
            if (ControlCharacter.Current == null) UsePlayerCharacter();
            map?.Enable();
            InputSystem.onDeviceChange -= HandleDeviceChange;
            InputSystem.onDeviceChange += HandleDeviceChange;
            // Follow the device the player is actually using from any button, not only inventory commands, so prompts
            // switch when they navigate, move, or press a gameplay button.
            anyButtonWatcher?.Dispose();
            anyButtonWatcher = InputSystem.onAnyButtonPress.Call(UpdateDeviceMode);
        }

        private void OnDisable()
        {
            CancelInteractiveRebind();
            if (bindingProvider != null) ControlBindingProviders.Unregister(bindingProvider);
            InputSystem.onDeviceChange -= HandleDeviceChange;
            anyButtonWatcher?.Dispose();
            anyButtonWatcher = null;
            map?.Disable();
            heldHotbarDirection = 0;
        }

        private void OnDestroy()
        {
            CancelInteractiveRebind();
            bindingProvider?.Dispose();
            bindingProvider = null;
            UnbindCallbacks();
            if (ownsRuntimeMap && actions != null) Destroy(actions);
        }

        private void Update()
        {
            PollAnalogDevice();
            if (heldHotbarDirection == 0 || Time.unscaledTime < nextRepeatTime) return;
            Emit(heldHotbarDirection < 0 ? InventoryInputCommand.PreviousHotbar : InventoryInputCommand.NextHotbar, null);
            nextRepeatTime = Time.unscaledTime + repeatRate;
        }

        public bool ApplyBindingOverride(string actionName, int bindingIndex, string controlPath)
        {
            InputAction action = map?.FindAction(actionName, false);
            if (action == null || bindingIndex < 0 || bindingIndex >= action.bindings.Count || string.IsNullOrWhiteSpace(controlPath))
                return false;
            // Start (open and close), Select and Back never move, so a player can always get back out of the menus.
            if (InventoryInputBindingCatalog.IsLocked(actionName, ModeOf(action.bindings[bindingIndex].path))) return false;

            action.ApplyBindingOverride(bindingIndex, controlPath);
            SaveBindingOverrides();
            BindingsChanged?.Invoke();
            return true;
        }

        // ─── Rebinding by action name and device (controls screen) ───────────────────────────────────────────────

        private ControlRebindListener rebinding;

        /// <summary>True while an interactive rebind waits for a control.</summary>
        public bool IsRebinding => rebinding != null;

        /// <summary>True when a command's control on a device can't be changed (Start, Select and Back).</summary>
        public bool IsLocked(string actionName, InventoryInputDeviceMode mode) => InventoryInputBindingCatalog.IsLocked(actionName, mode);

        private static InventoryInputDeviceMode ModeOf(string path) =>
            ControlDevices.Of(path) == ControlDevice.Gamepad ? InventoryInputDeviceMode.Gamepad : InventoryInputDeviceMode.KeyboardMouse;

        /// <summary>The binding of an action that belongs to a device (by its default path), or -1.</summary>
        public int FindBindingIndex(string actionName, InventoryInputDeviceMode mode)
        {
            EnsureInitialized();
            InputAction action = map?.FindAction(actionName, false);
            if (action == null) return -1;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding binding = action.bindings[i];
                if (binding.isComposite || binding.isPartOfComposite || string.IsNullOrEmpty(binding.path)) continue;
                bool pad = binding.path.StartsWith("<Gamepad>", StringComparison.OrdinalIgnoreCase);
                if (pad == (mode == InventoryInputDeviceMode.Gamepad)) return i;
            }
            return -1;
        }

        /// <summary>The control an action uses on a device now, including overrides; null when it has none.</summary>
        public string GetEffectivePath(string actionName, InventoryInputDeviceMode mode)
        {
            int index = FindBindingIndex(actionName, mode);
            return index >= 0 ? map.FindAction(actionName, false).bindings[index].effectivePath : null;
        }

        /// <summary>The control an action uses on a device by default; null when it has none.</summary>
        public string GetDefaultPath(string actionName, InventoryInputDeviceMode mode)
        {
            int index = FindBindingIndex(actionName, mode);
            return index >= 0 ? map.FindAction(actionName, false).bindings[index].path : null;
        }

        public bool ApplyBindingOverride(string actionName, InventoryInputDeviceMode mode, string controlPath) =>
            ApplyBindingOverride(actionName, FindBindingIndex(actionName, mode), controlPath);

        /// <summary>Returns one action's binding on a device to its default.</summary>
        public bool ResetBindingOverride(string actionName, InventoryInputDeviceMode mode)
        {
            int index = FindBindingIndex(actionName, mode);
            if (index < 0) return false;
            map.FindAction(actionName, false).RemoveBindingOverride(index);
            SaveBindingOverrides();
            BindingsChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Waits for the player to press a control for an action on a device, through the shared listener (it waits for
        /// the starting press to be released, takes keys and mouse buttons or gamepad buttons, and Esc or Start
        /// cancels). The action map is paused while it waits. <paramref name="completed"/> receives the control path
        /// pressed; nothing is applied, so the caller can check for conflicts first and then call
        /// <see cref="ApplyBindingOverride(string, InventoryInputDeviceMode, string)"/>. Locked controls can't be rebound.
        /// </summary>
        public bool StartInteractiveRebind(string actionName, InventoryInputDeviceMode mode, Action<string> completed, Action cancelled)
        {
            int index = FindBindingIndex(actionName, mode);
            if (index < 0 || rebinding != null || IsLocked(actionName, mode)) return false;
            InputAction action = map.FindAction(actionName, false);
            map.Disable();
            rebinding = ControlRebindListener.Start(action, index, ToDevice(mode), path =>
            {
                FinishRebind();
                completed?.Invoke(path);
            }, () =>
            {
                FinishRebind();
                cancelled?.Invoke();
            });
            if (rebinding != null) return true;
            map.Enable();
            return false;
        }

        public void CancelInteractiveRebind() => rebinding?.Cancel();

        private static void UsePlayerCharacter()
        {
            PlayerInput found = null;
            foreach (PlayerInput candidate in PlayerInput.all)
            {
                if (candidate == null) continue;
                if (candidate.CompareTag("Player")) { found = candidate; break; }
                if (found == null) found = candidate;
            }
            if (found != null && (found.CompareTag("Player") || PlayerInput.all.Count == 1)) ControlCharacter.Use(found.gameObject);
        }

        private void FinishRebind()
        {
            rebinding = null;
            map?.Enable();
        }

        public void RemoveAllBindingOverrides()
        {
            actions?.RemoveAllBindingOverrides();
            SaveBindingOverrides();
            BindingsChanged?.Invoke();
        }

        /// <summary>The action behind a command, or null for the hotbar commands and before initialisation.</summary>
        public InputAction GetAction(InventoryInputCommand command)
        {
            EnsureInitialized();
            return map?.FindAction(NameOf(command), false);
        }

        // Prompts look commands up every few frames; an enum's ToString makes a new string each time.
        private static readonly Dictionary<int, string> commandNames = new Dictionary<int, string>();

        private static string NameOf(InventoryInputCommand command)
        {
            if (!commandNames.TryGetValue((int)command, out string name)) commandNames[(int)command] = name = command.ToString();
            return name;
        }

        /// <summary>
        /// The effective (rebind-aware) control path a command shows for a device, such as <c>&lt;Gamepad&gt;/buttonSouth</c>.
        /// Null when the command has no binding.
        /// </summary>
        public string GetBindingPath(InventoryInputCommand command, InventoryInputDeviceMode mode)
            => ControlPromptResolver.GetBindingPath(GetAction(command), mode == InventoryInputDeviceMode.Gamepad);

        public string CaptureBindingOverrides() => actions != null ? actions.SaveBindingOverridesAsJson() : string.Empty;

        public bool RestoreBindingOverrides(string json)
        {
            if (actions == null || string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                actions.LoadBindingOverridesFromJson(json, true);
                SaveBindingOverrides();
                BindingsChanged?.Invoke();
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[Inventory V3] Invalid input binding overrides: {exception.Message}", this);
                return false;
            }
        }

        private void BuildOrFindMap()
        {
            InputActionMap configuredMap = actions != null ? actions.FindActionMap(actionMapName, false) : null;
            if (configuredMap != null)
            {
                actions = Instantiate(actions);
                ownsRuntimeMap = true;
                map = actions.FindActionMap(actionMapName, true);
                // Newer commands may be absent from an older/customer action asset. Add them to our owned clone
                // (never the source asset) so controller support stays complete without forcing a re-import.
                EnsureButton("FocusActions", "<Keyboard>/f", "<Gamepad>/buttonNorth");
                EnsureButton("PreviousPage", "<Keyboard>/leftBracket", "<Gamepad>/leftTrigger");
                EnsureButton("NextPage", "<Keyboard>/rightBracket", "<Gamepad>/rightTrigger");
                EnsureButton("Pin", "<Keyboard>/t", "<Gamepad>/buttonNorth");
                EnsureButton("Secondary", "<Keyboard>/r", "<Gamepad>/buttonWest");
                EnsureButton("Sort", "<Keyboard>/r", "<Gamepad>/rightStickPress");
                EnsureButton("SwapHands", "<Keyboard>/x", "<Gamepad>/dpad/up");
                EnsureButton("NextAmmo", "<Keyboard>/g");
                EnsureButton("MoreDetail", "<Keyboard>/leftAlt");
                return;
            }

            actions = ScriptableObject.CreateInstance<InputActionAsset>();
            map = new InputActionMap(actionMapName);
            actions.AddActionMap(map);
            ownsRuntimeMap = true;

            AddButton("ToggleInventory", "<Keyboard>/i", "<Gamepad>/start");
            AddButton("Cancel", "<Keyboard>/escape", "<Gamepad>/buttonEast");
            AddButton("Submit", "<Keyboard>/enter", "<Gamepad>/buttonSouth");
            AddButton("Interact", "<Keyboard>/e", "<Gamepad>/buttonSouth");
            AddButton("QuickTransfer", "<Keyboard>/leftShift", "<Gamepad>/buttonWest");
            AddButton("PreviousTab", "<Keyboard>/q", "<Gamepad>/leftShoulder");
            AddButton("NextTab", "<Keyboard>/e", "<Gamepad>/rightShoulder");
            AddButton("PreviousPage", "<Keyboard>/leftBracket", "<Gamepad>/leftTrigger");
            AddButton("NextPage", "<Keyboard>/rightBracket", "<Gamepad>/rightTrigger");
            AddButton("FocusActions", "<Keyboard>/f", "<Gamepad>/buttonNorth");
            AddButton("Pin", "<Keyboard>/t", "<Gamepad>/buttonNorth");
            AddButton("Secondary", "<Keyboard>/r", "<Gamepad>/buttonWest");
            AddButton("Sort", "<Keyboard>/r", "<Gamepad>/rightStickPress");
            AddButton("SwapHands", "<Keyboard>/x", "<Gamepad>/dpad/up");
            AddButton("NextAmmo", "<Keyboard>/g");
            AddButton("MoreDetail", "<Keyboard>/leftAlt");

            hotbarCycle = map.AddAction("HotbarCycle", InputActionType.Value);
            hotbarCycle.AddCompositeBinding("1DAxis")
                .With("Negative", "<Gamepad>/dpad/left")
                .With("Positive", "<Gamepad>/dpad/right");

            string[] keyboardPaths =
            {
                "<Keyboard>/1", "<Keyboard>/2", "<Keyboard>/3", "<Keyboard>/4",
                "<Keyboard>/5", "<Keyboard>/6", "<Keyboard>/7", "<Keyboard>/8",
                "<Keyboard>/9", "<Keyboard>/0", "<Keyboard>/minus", "<Keyboard>/equals"
            };
            for (int i = 0; i < keyboardPaths.Length; i++) AddButton($"Hotbar{i + 1:00}", keyboardPaths[i]);
        }

        private void AddButton(string name, params string[] paths)
        {
            InputAction action = map.AddAction(name, InputActionType.Button);
            foreach (string path in paths) action.AddBinding(path);
        }

        // Adds a button action to the owned runtime map only if it is not already present (e.g. a command that a
        // configured action asset predates). Safe because it runs before the map is enabled and on our clone.
        private void EnsureButton(string name, params string[] paths)
        {
            if (map == null || map.FindAction(name, false) != null) return;
            AddButton(name, paths);
        }

        private void BindCallbacks()
        {
            Bind("ToggleInventory", InventoryInputCommand.ToggleInventory);
            Bind("Cancel", InventoryInputCommand.Cancel);
            Bind("Submit", InventoryInputCommand.Submit);
            Bind("Interact", InventoryInputCommand.Interact);
            Bind("QuickTransfer", InventoryInputCommand.QuickTransfer);
            Bind("PreviousTab", InventoryInputCommand.PreviousTab);
            Bind("NextTab", InventoryInputCommand.NextTab);
            Bind("PreviousPage", InventoryInputCommand.PreviousPage);
            Bind("NextPage", InventoryInputCommand.NextPage);
            Bind("FocusActions", InventoryInputCommand.FocusActions);
            Bind("Pin", InventoryInputCommand.Pin);
            Bind("Secondary", InventoryInputCommand.Secondary);
            Bind("Sort", InventoryInputCommand.Sort);
            Bind("SwapHands", InventoryInputCommand.SwapHands);
            Bind("NextAmmo", InventoryInputCommand.NextAmmo);
            Bind("MoreDetail", InventoryInputCommand.MoreDetail);
            for (int i = 0; i < 12; i++)
            {
                InputAction action = map?.FindAction($"Hotbar{i + 1:00}", false);
                if (action == null) continue;
                int captured = i;
                action.performed += context => EmitHotbar(captured, context.control);
            }

            hotbarCycle ??= map?.FindAction("HotbarCycle", false);
            if (hotbarCycle != null)
            {
                hotbarCycle.performed += HandleHotbarCycle;
                hotbarCycle.canceled += HandleHotbarCycleCancelled;
            }
        }

        private void UnbindCallbacks()
        {
            // The router always owns its runtime asset (including a clone of any
            // configured project asset), so destroying it removes every callback.
        }

        private void Bind(string actionName, InventoryInputCommand command)
        {
            InputAction action = map?.FindAction(actionName, false);
            if (action == null) return;
            action.performed += context => Emit(command, context.control);
            action.started += context =>
            {
                UpdateDeviceMode(context.control);
                CommandStarted?.Invoke(command);
            };
            action.canceled += context => CommandReleased?.Invoke(command);
        }

        private void HandleHotbarCycle(InputAction.CallbackContext context)
        {
            float value = context.ReadValue<float>();
            heldHotbarDirection = value < -0.5f ? -1 : value > 0.5f ? 1 : 0;
            if (heldHotbarDirection == 0) return;
            Emit(heldHotbarDirection < 0 ? InventoryInputCommand.PreviousHotbar : InventoryInputCommand.NextHotbar, context.control);
            nextRepeatTime = Time.unscaledTime + repeatDelay;
        }

        private void HandleHotbarCycleCancelled(InputAction.CallbackContext context) => heldHotbarDirection = 0;

        private void HandleDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (map == null || !map.enabled) return;
            if (change != InputDeviceChange.Added &&
                change != InputDeviceChange.Reconnected &&
                change != InputDeviceChange.ConfigurationChanged)
                return;

            TrackFamily(device);
            // Re-enabling forces the Input System to resolve the new device before its first state event.
            // This keeps keyboard/gamepad hot-plug deterministic, including devices connected while the UI is open.
            map.Disable();
            map.Enable();
        }

        private void EmitHotbar(int index, InputControl control)
        {
            UpdateDeviceMode(control);
            HotbarSlotPerformed?.Invoke(index);
        }

        private void Emit(InventoryInputCommand command, InputControl control)
        {
            UpdateDeviceMode(control);
            CommandPerformed?.Invoke(command);
        }

        /// <summary>
        /// True while any gamepad button, key, or mouse button is held. Gameplay bridges wait for this to clear before
        /// handing input back, so the button that closed a screen (B, for example) is not also read by the character.
        /// </summary>
        public static bool AnyButtonHeld()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.anyKey.isPressed) return true;
            Mouse mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed)) return true;
            Gamepad pad = Gamepad.current;
            if (pad == null) return false;
            return pad.buttonSouth.isPressed || pad.buttonEast.isPressed || pad.buttonWest.isPressed || pad.buttonNorth.isPressed ||
                   pad.leftShoulder.isPressed || pad.rightShoulder.isPressed || pad.leftTrigger.isPressed || pad.rightTrigger.isPressed ||
                   pad.startButton.isPressed || pad.selectButton.isPressed || pad.leftStickButton.isPressed ||
                   pad.rightStickButton.isPressed || pad.dpad.up.isPressed || pad.dpad.down.isPressed ||
                   pad.dpad.left.isPressed || pad.dpad.right.isPressed;
        }

        // Sticks and mouse movement are not buttons, so onAnyButtonPress misses them.
        private void PollAnalogDevice()
        {
            if (DeviceMode != InventoryInputDeviceMode.Gamepad)
            {
                Gamepad pad = Gamepad.current;
                if (pad != null && (pad.leftStick.ReadValue().sqrMagnitude > StickActivation * StickActivation ||
                                    pad.rightStick.ReadValue().sqrMagnitude > StickActivation * StickActivation))
                {
                    TrackFamily(pad);
                    SetDeviceMode(InventoryInputDeviceMode.Gamepad);
                }
            }
            else
            {
                Mouse mouse = Mouse.current;
                if (mouse != null && mouse.delta.ReadValue().sqrMagnitude > MouseActivationPixels * MouseActivationPixels)
                    SetDeviceMode(InventoryInputDeviceMode.KeyboardMouse);
            }
        }

        private void TrackFamily(InputDevice device)
        {
            if (!(device is Gamepad)) return;
            ControlDeviceFamily family = ControlDeviceFamilyUtility.FamilyOf(device);
            if (family == GamepadFamily) return;
            GamepadFamily = family;
            GamepadFamilyChanged?.Invoke();
        }

        private void UpdateDeviceMode(InputControl control)
        {
            if (control == null) return;
            TrackFamily(control.device);
            SetDeviceMode(control.device is Gamepad ? InventoryInputDeviceMode.Gamepad : InventoryInputDeviceMode.KeyboardMouse);
        }

        private void SetDeviceMode(InventoryInputDeviceMode next)
        {
            if (next == DeviceMode) return;
            DeviceMode = next;
            DeviceModeChanged?.Invoke(next);
        }

        // ─── Saving (the shared controls file) ─────────────────────────────────────────────────────────────────

        private static ControlDevice ToDevice(InventoryInputDeviceMode mode) =>
            mode == InventoryInputDeviceMode.Gamepad ? ControlDevice.Gamepad : ControlDevice.KeyboardMouse;

        /// <summary>
        /// Reads this product's rebinds from the shared controls file. Saved by action, device and slot as paths, so
        /// they survive a restart even though a code-built map gets new binding ids every launch.
        /// </summary>
        private void LoadBindingOverrides()
        {
            if (!persistBindingOverrides || map == null) return;
            MigrateLegacyOverrides();
            foreach (ControlOverride entry in ControlSettingsStore.GetOverrides(StoreProvider))
            {
                if (!entry.TryGetDevice(out ControlDevice device)) continue;
                if (InventoryInputBindingCatalog.IsLocked(entry.action, device == ControlDevice.Gamepad
                        ? InventoryInputDeviceMode.Gamepad : InventoryInputDeviceMode.KeyboardMouse)) continue;
                InputAction action = map.FindAction(entry.action, false);
                int index = ControlDevices.BindingIndex(action, device, entry.slot);
                if (index >= 0) action.ApplyBindingOverride(index, entry.path ?? string.Empty);
            }
        }

        private void SaveBindingOverrides()
        {
            if (!persistBindingOverrides || map == null) return;
            var overrides = new List<ControlOverride>();
            foreach (InputAction action in map.actions)
                foreach (ControlDevice device in new[] { ControlDevice.KeyboardMouse, ControlDevice.Gamepad })
                {
                    List<int> slots = ControlDevices.Slots(action, device);
                    for (int slot = 0; slot < slots.Count; slot++)
                    {
                        string overridePath = action.bindings[slots[slot]].overridePath;
                        if (overridePath != null) overrides.Add(new ControlOverride(StoreProvider, action.name, device, slot, overridePath));
                    }
                }
            ControlSettingsStore.ReplaceProvider(StoreProvider, overrides);
        }

        /// <summary>
        /// Imports rebinds from where earlier versions kept them (PlayerPrefs, then settings.json, which used to win), once
        /// each. The old data is id-based, so each entry is matched by action name and control path instead.
        /// </summary>
        private void MigrateLegacyOverrides()
        {
            bool imported = false;
            if (!ControlSettingsStore.IsMigrated(MigratedPlayerPrefs))
            {
                string key = InventoryStorageEnvironment.PreferenceKey(OverridePreferenceKey);
                if (PlayerPrefs.HasKey(key))
                {
                    imported |= ApplyLegacyJson(PlayerPrefs.GetString(key));
                    PlayerPrefs.DeleteKey(key);
                    PlayerPrefs.Save();
                }
                ControlSettingsStore.MarkMigrated(MigratedPlayerPrefs);
            }
            if (!ControlSettingsStore.IsMigrated(MigratedSettings))
            {
                InventoryV3SettingsData settings = InventoryV3Settings.Load();
                if (!string.IsNullOrWhiteSpace(settings.inputBindingOverrides))
                {
                    imported |= ApplyLegacyJson(settings.inputBindingOverrides);
                    settings.inputBindingOverrides = string.Empty;
                    InventoryV3Settings.Save(settings);
                }
                ControlSettingsStore.MarkMigrated(MigratedSettings);
            }
            if (imported) SaveBindingOverrides();
        }

        /// <summary>
        /// Imports the rebinds an older save file carried, once, and only when nothing newer is saved. Called by the
        /// save coordinator when it loads a save.
        /// </summary>
        public bool ImportLegacySaveOverrides(string json)
        {
            if (!persistBindingOverrides || map == null || ControlSettingsStore.IsMigrated(MigratedSaveFile)) return false;
            bool imported = !ControlSettingsStore.HasOverrides(StoreProvider) && ApplyLegacyJson(json);
            ControlSettingsStore.MarkMigrated(MigratedSaveFile);
            if (!imported) return false;
            SaveBindingOverrides();
            BindingsChanged?.Invoke();
            return true;
        }

        [Serializable] private sealed class LegacyOverride { public string action; public string id; public string path; }
        [Serializable] private sealed class LegacyOverrides { public List<LegacyOverride> bindings = new List<LegacyOverride>(); }

        private bool ApplyLegacyJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return false;
            LegacyOverrides parsed;
            try { parsed = JsonUtility.FromJson<LegacyOverrides>(json); }
            catch (Exception exception)
            {
                Debug.LogWarning($"[Inventory V3] Older control rebinds couldn't be read and were skipped: {exception.Message}", this);
                return false;
            }
            bool any = false;
            foreach (LegacyOverride entry in parsed?.bindings ?? new List<LegacyOverride>())
            {
                if (entry == null || string.IsNullOrEmpty(entry.action) || string.IsNullOrEmpty(entry.path)) continue;
                string actionName = entry.action.Substring(entry.action.LastIndexOf('/') + 1);
                if (InventoryInputBindingCatalog.IsLocked(actionName, ModeOf(entry.path))) continue;
                InputAction action = map.FindAction(actionName, false);
                int index = ControlDevices.BindingIndex(action, ControlDevices.Of(entry.path), 0);
                if (index < 0) continue;
                action.ApplyBindingOverride(index, entry.path);
                any = true;
            }
            return any;
        }

#if UNITY_EDITOR
        public void EditorConfigure(InputActionAsset inputActions, string mapName = "InventoryV3")
        {
            actions = inputActions;
            actionMapName = mapName;
        }
#endif
    }
}
