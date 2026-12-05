using MalbersAnimations.Controls;
using MalbersAnimations.Controls.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Inventory V3's host for the shared Controls screen (<see cref="ControlsScreen"/>, CONTROL_REBINDING_PLAN 4.10): one
    /// screen for every installed product's controls (Character, Inventory, Hotbar, QuestForge), with Rebind, Reset and
    /// Reset all, Swap for clashes across products, and locked Start, Select and Back. The screen is built at runtime
    /// inside this object's canvas and styled from the inventory theme; this component keeps the public API the
    /// inventory window, the standalone Controls panel and customers' code use.
    /// </summary>
    [InventoryDescription("Control rebinding panel, as a window layer or on its own")]
    [DisallowMultipleComponent]
    public sealed class InventoryControlsScreen : MonoBehaviour, IInventoryWindowLayer, IInventoryThemeScreen, IControlsScreenHost
    {
        [SerializeField] private InventoryUITheme theme;
        [SerializeField] private InventoryInputRouter input;
        [SerializeField] private InventoryUIFocusController focus;
        [SerializeField] private InventoryUIStateCoordinator uiState;
        [Tooltip("On when this panel is not a layer of an inventory window (a game's own menu): it then takes the router's commands itself and blocks gameplay while open.")]
        [SerializeField] private bool standalone;

        private ControlsScreen screen;
        private bool contextPushed;
        private bool ownsState;
        private bool commandsHooked;

        public bool IsOpen => screen != null && screen.IsOpen;
        /// <summary>The shared screen this host shows (built on first use).</summary>
        public ControlsScreen Screen => EnsureScreen();
        public InventoryInputDeviceMode Mode => screen != null && screen.Device == ControlDevice.Gamepad ? InventoryInputDeviceMode.Gamepad : InventoryInputDeviceMode.KeyboardMouse;
        public bool Listening => screen != null && screen.Listening;
        public bool ConflictOpen => screen != null && screen.ConflictOpen;
        public ControlConflict PendingConflict => screen != null ? screen.PendingConflict : default;
        public bool ModalOpen => screen != null && screen.ModalOpen;
        public bool Standalone => standalone;

        // ─── IControlsScreenHost: with several products, the inventory shows the one Controls screen ─────────────
        public int Priority => 100;
        public bool CanShowControls => isActiveAndEnabled;
        public bool ControlsOpen => IsOpen;
        public void CloseControls() => Close();

        public void Configure(InventoryUITheme uiTheme, InventoryInputRouter router, InventoryUIFocusController focusController, bool runsStandalone)
        {
            theme = uiTheme;
            input = router;
            focus = focusController;
            standalone = runsStandalone;
        }

        private void OnEnable()
        {
            ResolveServices();
            ControlsScreenHosts.Register(this);
            if (input != null)
            {
                input.DeviceModeChanged -= HandleDeviceModeChanged;
                input.DeviceModeChanged += HandleDeviceModeChanged;
                input.BindingsChanged -= HandleBindingsChanged;
                input.BindingsChanged += HandleBindingsChanged;
            }
        }

        private void OnDisable()
        {
            ControlsScreenHosts.Unregister(this);
            if (input != null)
            {
                input.DeviceModeChanged -= HandleDeviceModeChanged;
                input.BindingsChanged -= HandleBindingsChanged;
            }
            Close();
        }

        private void ResolveServices()
        {
            if (input == null) input = GetComponentInParent<InventoryInputRouter>(true);
            if (input == null) input = FindAnyObjectByType<InventoryInputRouter>();
            if (focus == null) focus = GetComponentInParent<InventoryUIFocusController>(true);
            if (focus == null && input != null) focus = input.GetComponent<InventoryUIFocusController>();
            if (uiState == null) uiState = GetComponentInParent<InventoryUIStateCoordinator>(true);
            if (uiState == null) uiState = FindAnyObjectByType<InventoryUIStateCoordinator>();
            if (theme == null) theme = InventoryThemeScope.CurrentTheme;
        }

        private ControlsScreen EnsureScreen()
        {
            if (screen != null) return screen;
            ResolveServices();
            screen = ControlsScreen.Build((RectTransform)transform, BuildStyle(theme), InventoryControlsText.Instance);
            screen.CommandPath = CommandPath;
            screen.UseBuiltInInput = input == null;
            screen.Opened += HandleOpened;
            screen.Closed += HandleClosed;
            return screen;
        }

        // ─── Opening and closing ─────────────────────────────────────────────────────────────────────────────────

        public void Open() => OpenControls(default);

        /// <summary>Opens the screen, starting at a product's section (for example "questforge") when asked.</summary>
        public bool OpenControls(ControlsOpenRequest request)
        {
            if (IsOpen) return true;
            EnsureScreen();
            ResolveServices();
            ControlDevice device = input != null && input.DeviceMode == InventoryInputDeviceMode.Gamepad ? ControlDevice.Gamepad : ControlDevice.KeyboardMouse;
            screen.PromptDevice = device;
            if (!request.Device.HasValue) request.Device = device;
            transform.SetAsLastSibling();
            screen.Open(request);
            return true;
        }

        public void Close()
        {
            if (screen != null && screen.IsOpen) screen.Close();
        }

        private void HandleOpened()
        {
            // From gameplay (no inventory window open), the screen is a screen of its own: gameplay waits for it.
            ownsState = uiState != null && uiState.CurrentState == InventoryUIScreenState.NothingOpen;
            if (ownsState) uiState.ForceState(InventoryUIScreenState.Controls);
            if ((standalone || ownsState) && input != null && !commandsHooked)
            {
                input.CommandPerformed += HandleOwnCommand;
                commandsHooked = true;
            }
            if (focus != null)
            {
                focus.PushContext(screen.gameObject, screen.FirstSelectable);
                contextPushed = true;
            }
        }

        private void HandleClosed()
        {
            if (commandsHooked && input != null) input.CommandPerformed -= HandleOwnCommand;
            commandsHooked = false;
            if (contextPushed) focus?.PopContext();
            contextPushed = false;
            if (ownsState && uiState != null && uiState.CurrentState == InventoryUIScreenState.Controls) uiState.CloseCurrent();
            ownsState = false;
        }

        private void HandleOwnCommand(InventoryInputCommand command)
        {
            if (!IsOpen) return;
            // Opened on its own, Open inventory (Start) closes it rather than opening the inventory behind it.
            if (command == InventoryInputCommand.ToggleInventory && ownsState && !Listening)
            {
                Close();
                return;
            }
            HandleCommand(command);
        }

        /// <summary>A router command while open. Returns true when the screen used it (Cancel backs out one layer).</summary>
        public bool HandleCommand(InventoryInputCommand command)
        {
            if (!IsOpen) return false;
            switch (command)
            {
                case InventoryInputCommand.Cancel: return screen.Handle(ControlsCommand.Back);
                case InventoryInputCommand.PreviousTab: return screen.Handle(ControlsCommand.PreviousTab);
                case InventoryInputCommand.NextTab: return screen.Handle(ControlsCommand.NextTab);
                case InventoryInputCommand.QuickTransfer: return screen.Handle(ControlsCommand.Reset);
                case InventoryInputCommand.FocusActions: return screen.Handle(ControlsCommand.ResetAll);
                case InventoryInputCommand.ToggleInventory: return Listening;
                case InventoryInputCommand.Submit: return screen.Handle(ControlsCommand.Confirm);
                default: return true;
            }
        }

        // ─── The screen's API, kept for the inventory window, tests and customers' code ─────────────────────────

        public void SetMode(InventoryInputDeviceMode value) =>
            EnsureScreen().SetDevice(value == InventoryInputDeviceMode.Gamepad ? ControlDevice.Gamepad : ControlDevice.KeyboardMouse);

        /// <summary>Selects a command by its action name (the inventory's first, then any product's).</summary>
        public bool Select(string actionName) =>
            EnsureScreen().Select(InventoryInputRouter.StoreProvider, actionName) || screen.Select(null, actionName);

        public bool StartRebind() => EnsureScreen().StartRebind();
        public void CompleteRebind(string controlPath) => EnsureScreen().CompleteRebind(controlPath);
        public void ConfirmModal() => screen?.ConfirmModal();
        public void CloseModal() => screen?.CloseModal();
        public void ResetSelected() => screen?.ResetSelected();
        public void AskResetAll() => screen?.AskResetAll();
        public void Refresh() => screen?.Refresh();

        /// <summary>Takes a new theme. An open screen recolours at once.</summary>
        public void ApplyTheme(InventoryUITheme value)
        {
            theme = value;
            if (screen != null) screen.ApplyStyle(BuildStyle(theme));
        }

        private void HandleDeviceModeChanged(InventoryInputDeviceMode mode)
        {
            if (screen == null) return;
            screen.PromptDevice = mode == InventoryInputDeviceMode.Gamepad ? ControlDevice.Gamepad : ControlDevice.KeyboardMouse;
            if (screen.IsOpen && !screen.Listening) screen.Refresh();
        }

        private void HandleBindingsChanged()
        {
            if (screen != null && screen.IsOpen && !screen.Listening) screen.Refresh();
        }

        /// <summary>The prompt bar shows the inventory's own buttons for the screen's commands, so it follows rebinds.</summary>
        private string CommandPath(ControlsCommand command, ControlDevice device)
        {
            if (input == null) return null;
            InventoryInputDeviceMode mode = device == ControlDevice.Gamepad ? InventoryInputDeviceMode.Gamepad : InventoryInputDeviceMode.KeyboardMouse;
            switch (command)
            {
                case ControlsCommand.Back: return input.GetBindingPath(InventoryInputCommand.Cancel, mode);
                case ControlsCommand.PreviousTab: return input.GetBindingPath(InventoryInputCommand.PreviousTab, mode);
                case ControlsCommand.NextTab: return input.GetBindingPath(InventoryInputCommand.NextTab, mode);
                case ControlsCommand.Reset: return input.GetBindingPath(InventoryInputCommand.QuickTransfer, mode);
                case ControlsCommand.ResetAll: return input.GetBindingPath(InventoryInputCommand.FocusActions, mode);
                default: return input.GetBindingPath(InventoryInputCommand.Submit, mode);
            }
        }

        /// <summary>The shared screen's look, from the inventory theme's roles, font, sprites and prompt sets.</summary>
        public static ControlsStyle BuildStyle(InventoryUITheme theme)
        {
            var style = new ControlsStyle
            {
                Window = InventoryUIKitPalette.Get(theme, InventoryThemeColor.Window),
                Surface = InventoryUIKitPalette.Get(theme, InventoryThemeColor.Surface),
                Raised = InventoryUIKitPalette.Get(theme, InventoryThemeColor.SurfaceRaised),
                Rule = InventoryUIKitPalette.Get(theme, InventoryThemeColor.Rule),
                Dim = InventoryUIKitPalette.Get(theme, InventoryThemeColor.Dim),
                Text = InventoryUIKitPalette.Get(theme, InventoryThemeColor.TextPrimary),
                Muted = InventoryUIKitPalette.Get(theme, InventoryThemeColor.TextSecondary),
                Accent = InventoryUIKitPalette.Get(theme, InventoryThemeColor.Accent),
                OnAccent = InventoryUIKitPalette.Get(theme, InventoryThemeColor.OnAccent),
                Gain = InventoryUIKitPalette.Get(theme, InventoryThemeColor.Gain),
                Loss = InventoryUIKitPalette.Get(theme, InventoryThemeColor.Loss),
                Info = InventoryUIKitPalette.Get(theme, InventoryThemeColor.Info),
                Destructive = InventoryUIKitPalette.Get(theme, InventoryThemeColor.Destructive)
            };
            if (theme != null)
            {
                style.Font = theme.FontAsset;
                style.TitleSize = Mathf.Min(theme.TypeScale.title, 40f);
                style.RowSize = Mathf.Clamp(theme.TypeScale.row - 4f, 16f, 24f);
                style.CaptionSize = theme.TypeScale.caption;
                style.EyebrowSize = Mathf.Clamp(theme.TypeScale.eyebrow - 5f, 10f, 16f);
                style.Pill = theme.Pill;
                if (theme.ControlPromptSets != null) style.PromptSets.AddRange(theme.ControlPromptSets);
            }
            return style;
        }

        /// <summary>A control path as players read it, such as "E" or "A" (in the active pad's brand).</summary>
        public static string Display(string controlPath) => string.IsNullOrEmpty(controlPath) ? "—" : ControlNames.ShortName(controlPath);

        // ─── Builder ─────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Adds the Controls host to <paramref name="layer"/>. It has no graphics of its own: the shared screen is built
        /// inside it the first time it opens.
        /// </summary>
        public static InventoryControlsScreen Build(RectTransform layer, InventoryUITheme theme)
        {
            var go = new GameObject("Controls", typeof(RectTransform));
            go.layer = layer != null ? layer.gameObject.layer : 5;
            var root = (RectTransform)go.transform;
            root.SetParent(layer, false);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;
            var screen = go.AddComponent<InventoryControlsScreen>();
            screen.theme = theme;
            return screen;
        }
    }

    /// <summary>The shared Controls screen's words, through the inventory's localization ("inventory-v3.controls.*").</summary>
    public sealed class InventoryControlsText : IControlsText
    {
        public static readonly InventoryControlsText Instance = new InventoryControlsText();
        public string Get(string key, string fallback) => InventoryLocalization.Get("inventory-v3." + key, fallback);
    }
}
