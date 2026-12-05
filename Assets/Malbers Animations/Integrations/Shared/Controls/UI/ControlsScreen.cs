using System;
using System.Collections.Generic;
using System.Text;
using MalbersAnimations.ControlPrompts;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MalbersAnimations.Controls.UI
{
    /// <summary>
    /// The one Controls screen, shared by every Malbers product that has rebindable controls (CONTROL_REBINDING_PLAN
    /// 4.10). It lists every registered <see cref="IControlBindingProvider"/> in sections (Character, Inventory, Hotbar,
    /// QuestForge...), shows each control as its icon in the active pad's brand, and rebinds through the shared listener
    /// and clash rules. Built by code at runtime inside the host's canvas; the host passes its look (<see cref="ControlsStyle"/>),
    /// words (<see cref="IControlsText"/>) and commands (<see cref="Handle"/>).
    /// </summary>
    public sealed class ControlsScreen : MonoBehaviour
    {
        private enum Role { Window, Surface, Raised, Rule, Dim, Text, Muted, Accent, OnAccent, Destructive, KeyChip, PadChip }
        private enum ModalKind { None, Swap, ResetAll, Info }

        private sealed class RowView
        {
            public IControlBindingProvider Provider;
            public ControlBindingRow Row;
            public Button Button;
            public Image Background;
            public Image Bar;
            public TMP_Text Title;
            public TMP_Text Subtitle;
            public RectTransform Trailing;
        }

        // ─── Built parts ─────────────────────────────────────────────────────────────────────────────────────────
        private RectTransform window;
        private TMP_Text titleText;
        private TMP_Text subtitleText;
        private Button keysTab, padTab;
        private TMP_Text keysTabLabel, padTabLabel;
        private Image keysTabLine, padTabLine, keysTabBack, padTabBack;
        private ScrollRect scroll;
        private RectTransform listContent;
        private TMP_Text detailName, detailDescription, listeningText;
        private RectTransform facts;
        private Button rebindButton, resetButton, resetAllButton;
        private TMP_Text rebindLabel, resetLabel, resetAllLabel;
        private Image rebindImage, resetImage, resetAllImage;
        private RectTransform promptBar;
        private GameObject modalRoot;
        private TMP_Text modalEyebrow, modalTitle, modalText, modalConfirmLabel, modalCancelLabel;
        private Button modalConfirm, modalCancel;
        private Image modalConfirmImage;

        private readonly List<(Graphic graphic, Role role)> painted = new List<(Graphic, Role)>();
        private readonly List<TMP_Text> texts = new List<TMP_Text>();
        private readonly List<RowView> views = new List<RowView>();
        private readonly List<GameObject> headers = new List<GameObject>();

        // ─── State ───────────────────────────────────────────────────────────────────────────────────────────────
        private ControlsStyle style = ControlsStyle.Default;
        private IControlsText text = DefaultControlsText.Instance;
        private ControlDevice device = ControlDevice.KeyboardMouse;
        private int selected = -1;
        private string rowsSignature;
        private ControlRebindListener listener;
        private IControlBindingListening providerListener;
        private ModalKind modal;
        private IControlBindingProvider pendingProvider;
        private ControlBindingRow pendingRow;
        private string pendingPath;
        private ControlConflict pendingConflict;
        private InputActionMap builtInInput;

        /// <summary>The device whose icons the prompt bar shows (the one the player is using). Hosts keep it current.</summary>
        public ControlDevice PromptDevice { get; set; } = ControlDevice.KeyboardMouse;

        /// <summary>The control that runs one of the screen's commands, for its prompt bar. Null uses the built-in keys.</summary>
        public Func<ControlsCommand, ControlDevice, string> CommandPath { get; set; }

        /// <summary>When on, the screen reads its own locked keys (for a game's pause menu with no product input).</summary>
        public bool UseBuiltInInput { get; set; }

        public event Action Opened;
        public event Action Closed;

        /// <summary>Raised when any Controls screen opens or closes, for products that track open screens (QuestForge).</summary>
        public static event Action<ControlsScreen> AnyOpened;
        public static event Action<ControlsScreen> AnyClosed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AnyOpened = null;
            AnyClosed = null;
        }
        /// <summary>Raised after a rebind, reset or tab change, so hosts can refresh their own hints.</summary>
        public event Action Changed;

        public bool IsOpen => gameObject.activeSelf;
        public ControlDevice Device => device;
        public bool Listening => listener != null || (providerListener != null && providerListener.IsListening);
        public bool ModalOpen => modal != ModalKind.None;
        public bool ConflictOpen => modal == ModalKind.Swap;
        public ControlConflict PendingConflict => pendingConflict;
        public ControlsStyle Style => style;
        public IReadOnlyList<ControlBindingRow> VisibleRows
        {
            get
            {
                var rows = new List<ControlBindingRow>();
                foreach (RowView view in views) rows.Add(view.Row);
                return rows;
            }
        }
        public ControlBindingRow Selected => selected >= 0 && selected < views.Count ? views[selected].Row : null;
        public IControlBindingProvider SelectedProvider => selected >= 0 && selected < views.Count ? views[selected].Provider : null;
        public Selectable FirstSelectable => views.Count > 0 ? views[Mathf.Clamp(selected, 0, views.Count - 1)].Button : rebindButton;
        public GameObject WindowObject => window != null ? window.gameObject : gameObject;

        /// <summary>The trailing text of a row (its controls, and ● when changed), for tests and hosts.</summary>
        public string TrailingText(string providerId, string action)
        {
            foreach (RowView view in views)
                if (view.Provider.Id == providerId && view.Row.Action == action)
                {
                    var builder = new StringBuilder();
                    foreach (TMP_Text label in view.Trailing.GetComponentsInChildren<TMP_Text>(true)) builder.Append(label.text).Append(' ');
                    return builder.ToString().Trim();
                }
            return null;
        }

        /// <summary>True when the row's control on the current tab differs from its default.</summary>
        public bool IsChanged(IControlBindingProvider provider, ControlBindingRow row) => IsChanged(provider, row, device);

        // ─── Opening, closing, commands ──────────────────────────────────────────────────────────────────────────

        /// <summary>The screen's canvas sorting order while open: above every product's HUD and screens.</summary>
        public const int SortingOrder = 500;

        public void Open(ControlsOpenRequest request = default)
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            // Set on every open: Unity forgets a nested canvas's override while it's inactive.
            if (TryGetComponent(out Canvas ownCanvas))
            {
                ownCanvas.overrideSorting = true;
                ownCanvas.sortingOrder = SortingOrder;
            }
            device = request.Device ?? PromptDevice;
            rowsSignature = null;
            CloseModal();
            Refresh();
            int first = 0;
            if (!string.IsNullOrEmpty(request.ProviderId))
            {
                int found = views.FindIndex(view => view.Provider.Id == request.ProviderId);
                if (found >= 0) first = found;
            }
            Select(views.Count > 0 ? first : -1);
            if (UseBuiltInInput) EnableBuiltInInput(true);
            Opened?.Invoke();
            AnyOpened?.Invoke(this);
        }

        public void Close()
        {
            if (!IsOpen) return;
            CancelRebind();
            CloseModal();
            EnableBuiltInInput(false);
            gameObject.SetActive(false);
            Closed?.Invoke();
            AnyClosed?.Invoke(this);
        }

        /// <summary>
        /// One of the screen's commands, from the host's input. Returns true when the screen used it (the host then
        /// does nothing else with it). Confirm is left to the UI's own submit, which clicks the selected row or button.
        /// </summary>
        public bool Handle(ControlsCommand command)
        {
            if (!IsOpen) return false;
            // While listening, and just after, every press belongs to the rebind.
            if (Listening || ControlRebindListener.JustFinished) return true;
            if (ModalOpen)
            {
                if (command == ControlsCommand.Back) CloseModal();
                return command != ControlsCommand.Confirm;
            }
            switch (command)
            {
                case ControlsCommand.Back:
                    Close();
                    return true;
                case ControlsCommand.PreviousTab:
                case ControlsCommand.NextTab:
                    SetDevice(device == ControlDevice.Gamepad ? ControlDevice.KeyboardMouse : ControlDevice.Gamepad);
                    return true;
                case ControlsCommand.Reset:
                    ResetSelected();
                    return true;
                case ControlsCommand.ResetAll:
                    AskResetAll();
                    return true;
                default:
                    return false;
            }
        }

        public void SetDevice(ControlDevice value)
        {
            device = value;
            Refresh();
            Changed?.Invoke();
        }

        public void Select(int index)
        {
            if (views.Count == 0) { selected = -1; RefreshDetail(); return; }
            selected = Mathf.Clamp(index, 0, views.Count - 1);
            for (int i = 0; i < views.Count; i++) PaintRow(views[i], i == selected);
            EnsureVisible(selected);
            if (IsOpen && !ModalOpen && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != views[selected].Button.gameObject)
                EventSystem.current.SetSelectedGameObject(views[selected].Button.gameObject);
            RefreshDetail();
        }

        /// <summary>Selects a row by its product and action name.</summary>
        public bool Select(string providerId, string action)
        {
            int index = views.FindIndex(view => view.Row.Action == action && (providerId == null || view.Provider.Id == providerId));
            if (index < 0) return false;
            Select(index);
            return true;
        }

        // ─── Rebinding ───────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Waits for a new control for the selected row on the current tab.</summary>
        public bool StartRebind()
        {
            ControlBindingRow row = Selected;
            IControlBindingProvider provider = SelectedProvider;
            if (row == null || provider == null || Listening || ModalOpen || !row.CanRebind(device)) return false;
            if (provider is IControlBindingListening listening)
            {
                if (!listening.StartListening(row, device, CompleteRebind, HandleListenCancelled)) return false;
                providerListener = listening;
            }
            else
            {
                InputAction action = provider.GetAction(row);
                int index = provider.GetBindingIndex(row, device);
                listener = ControlRebindListener.Start(action, index, device, path =>
                {
                    listener = null;
                    CompleteRebind(path);
                }, () =>
                {
                    listener = null;
                    HandleListenCancelled();
                });
                if (listener == null) return false;
            }
            Refresh();
            return true;
        }

        public void CancelRebind()
        {
            if (listener != null) listener.Cancel();
            listener = null;
            if (providerListener != null && providerListener.IsListening) providerListener.CancelListening();
            providerListener = null;
        }

        private void HandleListenCancelled()
        {
            providerListener = null;
            Refresh();
        }

        /// <summary>
        /// Takes a control for the selected row: applies it when free; offers Swap when another row that acts at the same
        /// time uses it; explains when that row is locked. Called by listening, and usable directly.
        /// </summary>
        public void CompleteRebind(string path)
        {
            providerListener = null;
            ControlBindingRow row = Selected;
            IControlBindingProvider provider = SelectedProvider;
            if (row == null || provider == null || string.IsNullOrEmpty(path) || !row.CanRebind(device))
            {
                Refresh();
                return;
            }
            ControlConflict conflict = ControlConflicts.Find(provider, row, device, path);
            if (!conflict.Exists)
            {
                provider.Apply(row, device, path);
                Refresh();
                Changed?.Invoke();
                return;
            }
            pendingProvider = provider;
            pendingRow = row;
            pendingPath = path;
            pendingConflict = conflict;
            string name = ControlNames.ShortName(path);
            string other = RowLabel(conflict.Row) + (conflict.Provider != provider ? " (" + SectionLabel(conflict.Row.Section) + ")" : string.Empty);
            if (!conflict.Row.CanRebind(device))
            {
                ShowModal(ModalKind.Info, Format("controls.locked-title", "{0} is taken", name),
                    Format("controls.locked-text", "{0} always uses {1}, so it can't be swapped. Pick another button.", other, name),
                    Get("controls.ok", "OK"), null);
                return;
            }
            string mine = FirstPath(provider, row, device);
            ShowModal(ModalKind.Swap, Format("controls.conflict-title", "{0} is taken", name),
                Format("controls.conflict-text", "{0} already uses {1} {2}. Swap them?", other, name, WhenLabel(conflict.Row.Contexts & row.Contexts)) +
                (string.IsNullOrEmpty(mine) ? string.Empty : " " + Format("controls.conflict-gets", "{0} gets {1}.", RowLabel(conflict.Row), ControlNames.ShortName(mine))),
                Get("controls.swap", "Swap"), Get("controls.cancel", "Cancel"));
        }

        /// <summary>Confirms the open box: Swap, Reset all, or OK.</summary>
        public void ConfirmModal()
        {
            if (modal == ModalKind.Swap && pendingProvider != null && pendingRow != null)
            {
                string mine = FirstPath(pendingProvider, pendingRow, device);
                pendingProvider.Apply(pendingRow, device, pendingPath);
                if (!string.IsNullOrEmpty(mine)) pendingConflict.Provider.Apply(pendingConflict.Row, device, mine);
            }
            else if (modal == ModalKind.ResetAll)
            {
                ControlBindingProviders.ResetAll();
            }
            bool changed = modal == ModalKind.Swap || modal == ModalKind.ResetAll;
            CloseModal();
            Refresh();
            if (changed) Changed?.Invoke();
        }

        public void CloseModal()
        {
            modal = ModalKind.None;
            pendingProvider = null;
            pendingRow = null;
            pendingPath = null;
            pendingConflict = default;
            if (modalRoot != null && modalRoot.activeSelf)
            {
                modalRoot.SetActive(false);
                if (IsOpen && selected >= 0 && selected < views.Count && EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(views[selected].Button.gameObject);
            }
        }

        public void ResetSelected()
        {
            ControlBindingRow row = Selected;
            IControlBindingProvider provider = SelectedProvider;
            if (row == null || provider == null || !row.CanRebind(device)) return;
            provider.Reset(row, device);
            Refresh();
            Changed?.Invoke();
        }

        public void AskResetAll()
        {
            var sections = new List<string>();
            foreach (RowView view in views)
            {
                string label = SectionLabel(view.Row.Section);
                if (!sections.Contains(label)) sections.Add(label);
            }
            ShowModal(ModalKind.ResetAll, Get("controls.reset-all-title", "Reset all controls?"),
                Format("controls.reset-all-text", "Every button goes back to its default on keyboard and gamepad: {0}.", string.Join(", ", sections)),
                Get("controls.reset-all", "Reset all"), Get("controls.cancel", "Cancel"));
        }

        // ─── Refreshing ──────────────────────────────────────────────────────────────────────────────────────────

        public void ApplyStyle(ControlsStyle value, IControlsText words = null)
        {
            style = value ?? ControlsStyle.Default;
            if (words != null) text = words;
            foreach ((Graphic graphic, Role role) in painted)
                if (graphic != null) graphic.color = Colour(role);
            foreach (TMP_Text label in texts) if (label != null) ApplyFont(label);
            if (IsOpen) Refresh();
        }

        public void Refresh()
        {
            if (window == null) return;
            // Chips and labels are rebuilt on every refresh; forget the destroyed ones.
            painted.RemoveAll(entry => entry.graphic == null);
            texts.RemoveAll(label => label == null);
            titleText.text = Get("controls.title", "Controls");
            subtitleText.text = Get("controls.subtitle", "Change any button · changes save at once");
            keysTabLabel.text = Get("controls.tab-keyboard", "Keyboard and mouse");
            padTabLabel.text = Get("controls.tab-gamepad", "Gamepad");
            bool pad = device == ControlDevice.Gamepad;
            keysTabLine.enabled = !pad;
            padTabLine.enabled = pad;
            keysTabBack.color = Colour(!pad ? Role.Raised : Role.Surface);
            padTabBack.color = Colour(pad ? Role.Raised : Role.Surface);
            keysTabLabel.color = Colour(!pad ? Role.Text : Role.Muted);
            padTabLabel.color = Colour(pad ? Role.Text : Role.Muted);
            RebuildRowsIfNeeded();
            for (int i = 0; i < views.Count; i++) FillRow(views[i], i == selected);
            RefreshDetail();
            RefreshPromptBar();
        }

        private void OnEnable()
        {
            ControlBindingProviders.Changed += HandleProvidersChanged;
        }

        private void OnDisable()
        {
            ControlBindingProviders.Changed -= HandleProvidersChanged;
            CancelRebind();
            EnableBuiltInInput(false);
        }

        private void OnDestroy()
        {
            builtInInput?.Dispose();
            builtInInput = null;
        }

        private ControlDeviceFamily lastFamily;

        private void Update()
        {
            // Plugging in another brand of pad changes every icon at once.
            ControlDeviceFamily family = ControlNames.ActiveFamily;
            if (family != lastFamily)
            {
                lastFamily = family;
                if (IsOpen && !Listening) Refresh();
            }
        }

        private void HandleProvidersChanged()
        {
            if (IsOpen && !Listening) Refresh();
        }

        private void RebuildRowsIfNeeded()
        {
            var providers = ControlBindingProviders.All;
            var signature = new StringBuilder();
            foreach (IControlBindingProvider provider in providers)
            {
                if (!provider.IsAvailable) continue;
                foreach (ControlBindingRow row in provider.Rows)
                    if (!row.Hidden) signature.Append(provider.Id).Append('/').Append(row.Section).Append('/').Append(row.Action).Append(';');
            }
            string next = signature.ToString();
            if (next == rowsSignature && views.Count > 0) { RebindViewRows(providers); return; }
            rowsSignature = next;

            string selectedProvider = SelectedProvider?.Id, selectedAction = Selected?.Action;
            foreach (RowView view in views) Discard(view.Button.gameObject);
            foreach (GameObject header in headers) Discard(header);
            views.Clear();
            headers.Clear();

            // One header per section across every product (QuestForge's rows on the character join QuestForge's own).
            var ordered = new List<(int rank, int order, int index, IControlBindingProvider provider, ControlBindingRow row)>();
            int position = 0;
            foreach (IControlBindingProvider provider in providers)
            {
                if (!provider.IsAvailable) continue;
                foreach (ControlBindingRow row in provider.Rows)
                    if (!row.Hidden) ordered.Add((SectionRank(row.Section), provider.Order, position++, provider, row));
            }
            ordered.Sort((a, b) => a.rank != b.rank ? a.rank.CompareTo(b.rank) : a.index.CompareTo(b.index));
            string section = null;
            foreach ((int _, int _, int _, IControlBindingProvider provider, ControlBindingRow row) in ordered)
            {
                if (row.Section != section)
                {
                    section = row.Section;
                    headers.Add(BuildHeader(SectionLabel(section), provider.DisplayName));
                }
                views.Add(BuildRow(provider, row));
            }
            LinkNavigation();
            int restored = views.FindIndex(view => view.Provider.Id == selectedProvider && view.Row.Action == selectedAction);
            selected = restored >= 0 ? restored : (views.Count > 0 ? Mathf.Clamp(selected, 0, views.Count - 1) : -1);
        }

        // Rows are rebuilt by providers every so often; keep the views pointing at the current row objects.
        private void RebindViewRows(IReadOnlyList<IControlBindingProvider> providers)
        {
            foreach (RowView view in views)
                foreach (ControlBindingRow row in view.Provider.Rows)
                    if (row.Action == view.Row.Action && row.Section == view.Row.Section) { view.Row = row; break; }
        }

        private void FillRow(RowView view, bool isSelected)
        {
            ControlBindingRow row = view.Row;
            view.Title.text = RowLabel(row);
            view.Subtitle.text = row.IsOff ? Get("controls.off." + row.OffReason, row.OffReason)
                : WhenLabel(row.Contexts) + (row.ReadOnly ? " · " + Get("controls.read-only", "read only") : string.Empty);
            ClearChildren(view.Trailing);
            bool dim = row.IsOff || row.ReadOnly;
            if (Listening && isSelected)
            {
                AddLabel(view.Trailing, Get("controls.press", "Press a button…"), Role.Accent, style.RowSize - 3f);
            }
            else if (!row.IsOff)
            {
                if (row.IsLockedOn(device)) AddLock(view.Trailing);
                IReadOnlyList<string> paths = view.Provider.GetPaths(row, device);
                if (paths.Count == 0) AddLabel(view.Trailing, Get("controls.not-set", "Not set"), Role.Muted, style.RowSize - 4f);
                for (int i = 0; i < paths.Count && i < 4; i++) AddGlyph(view.Trailing, paths[i], 30f, dim);
                if (IsChanged(view.Provider, row, device)) AddLabel(view.Trailing, "●", Role.Accent, style.RowSize - 2f);
            }
            view.Title.color = Colour(dim ? Role.Muted : Role.Text);
            PaintRow(view, isSelected);
        }

        private void PaintRow(RowView view, bool isSelected)
        {
            bool listeningHere = isSelected && Listening;
            view.Background.color = Colour(isSelected ? Role.Raised : Role.Surface);
            view.Bar.enabled = isSelected || listeningHere;
        }

        private void RefreshDetail()
        {
            ControlBindingRow row = Selected;
            IControlBindingProvider provider = SelectedProvider;
            ClearChildren(facts);
            if (row == null || provider == null)
            {
                detailName.text = string.Empty;
                detailDescription.text = string.Empty;
                SetButton(rebindButton, rebindImage, rebindLabel, false, Get("controls.rebind", "Rebind"), Role.Accent);
                SetButton(resetButton, resetImage, resetLabel, false, Get("controls.reset", "Reset"), Role.Raised);
                listeningText.gameObject.SetActive(false);
                return;
            }
            detailName.text = RowLabel(row);
            detailDescription.text = row.IsOff ? Get("controls.off-text", "Switched off here: another control does this job.") + " (" + row.OffReason + ")"
                : string.IsNullOrEmpty(row.DescriptionKey) ? row.Description ?? string.Empty : Get(row.DescriptionKey, row.Description ?? string.Empty);
            AddFact(Get("controls.keyboard", "Keyboard"), provider, row, ControlDevice.KeyboardMouse);
            AddFact(Get("controls.gamepad", "Gamepad"), provider, row, ControlDevice.Gamepad);
            string fallback = provider.GetDefaultPath(row, device);
            RectTransform defaultValue = AddFactRow(Get("controls.default", "Default"));
            if (string.IsNullOrEmpty(fallback)) AddLabel(defaultValue, Get("controls.not-set", "Not set"), Role.Muted, style.RowSize - 3f);
            else AddGlyph(defaultValue, fallback, 26f, false);
            RectTransform used = AddFactRow(Get("controls.contexts", "Used in"));
            AddLabel(used, WhenLabel(row.Contexts), Role.Text, style.RowSize - 3f);
            AddLabel(AddFactRow(Get("controls.section", "Section")), SectionLabel(row.Section) + " · " + provider.DisplayName, Role.Muted, style.RowSize - 4f);

            bool locked = row.IsLockedOn(device);
            bool can = row.CanRebind(device) && !Listening;
            SetButton(rebindButton, rebindImage, rebindLabel, can,
                locked ? Get("controls.locked", "Locked") : row.ReadOnly ? Get("controls.read-only-button", "Read only")
                : row.IsOff ? Get("controls.off-button", "Switched off") : Get("controls.rebind", "Rebind"), Role.Accent);
            SetButton(resetButton, resetImage, resetLabel, can && IsChanged(provider, row, device) || (can && provider.GetPaths(row, device).Count > 1),
                Get("controls.reset", "Reset"), Role.Raised);
            resetAllLabel.text = Get("controls.reset-all", "Reset all");
            listeningText.gameObject.SetActive(Listening);
            listeningText.text = device == ControlDevice.Gamepad
                ? Format("controls.listening-pad", "Press a button · {0} cancels", ControlNames.ShortName("<Gamepad>/start"))
                : Get("controls.listening-keys", "Press a key or mouse button · Esc cancels");
        }

        private void RefreshPromptBar()
        {
            ClearChildren(promptBar);
            AddPrompt(ControlsCommand.Confirm, Get("controls.prompt-rebind", "Rebind"));
            AddPrompt(ControlsCommand.Reset, Get("controls.prompt-reset", "Reset"));
            AddPrompt(ControlsCommand.ResetAll, Get("controls.prompt-reset-all", "Reset all"));
            RectTransform tabs = PromptGroup();
            AddGlyph(tabs, PathFor(ControlsCommand.PreviousTab), 26f, false);
            AddGlyph(tabs, PathFor(ControlsCommand.NextTab), 26f, false);
            AddLabel(tabs, Get("controls.prompt-device", "Keyboard / gamepad"), Role.Muted, style.CaptionSize);
            AddPrompt(ControlsCommand.Back, Get("controls.prompt-back", "Back"));
        }

        private void AddPrompt(ControlsCommand command, string label)
        {
            RectTransform group = PromptGroup();
            AddGlyph(group, PathFor(command), 26f, false);
            AddLabel(group, label, Role.Muted, style.CaptionSize);
        }

        private string PathFor(ControlsCommand command)
        {
            string path = CommandPath?.Invoke(command, PromptDevice);
            return string.IsNullOrEmpty(path) ? BuiltInPath(command, PromptDevice) : path;
        }

        private static string BuiltInPath(ControlsCommand command, ControlDevice promptDevice)
        {
            bool pad = promptDevice == ControlDevice.Gamepad;
            switch (command)
            {
                case ControlsCommand.Back: return pad ? "<Gamepad>/buttonEast" : "<Keyboard>/escape";
                case ControlsCommand.PreviousTab: return pad ? "<Gamepad>/leftShoulder" : "<Keyboard>/q";
                case ControlsCommand.NextTab: return pad ? "<Gamepad>/rightShoulder" : "<Keyboard>/e";
                case ControlsCommand.Reset: return pad ? "<Gamepad>/buttonWest" : "<Keyboard>/leftShift";
                case ControlsCommand.ResetAll: return pad ? "<Gamepad>/buttonNorth" : "<Keyboard>/f";
                default: return pad ? "<Gamepad>/buttonSouth" : "<Keyboard>/enter";
            }
        }

        private void EnableBuiltInInput(bool on)
        {
            if (on)
            {
                if (builtInInput == null)
                {
                    builtInInput = new InputActionMap("Malbers Controls Screen");
                    AddBuiltIn(ControlsCommand.Back);
                    AddBuiltIn(ControlsCommand.PreviousTab);
                    AddBuiltIn(ControlsCommand.NextTab);
                    AddBuiltIn(ControlsCommand.Reset);
                    AddBuiltIn(ControlsCommand.ResetAll);
                }
                builtInInput.Enable();
            }
            else builtInInput?.Disable();
        }

        private void AddBuiltIn(ControlsCommand command)
        {
            InputAction action = builtInInput.AddAction(command.ToString(), InputActionType.Button);
            action.AddBinding(BuiltInPath(command, ControlDevice.KeyboardMouse));
            action.AddBinding(BuiltInPath(command, ControlDevice.Gamepad));
            action.performed += _ => Handle(command);
        }

        // ─── Words ───────────────────────────────────────────────────────────────────────────────────────────────

        private string Get(string key, string fallback) => text != null ? text.Get(key, fallback) : fallback;
        private string Format(string key, string fallback, params object[] args) => string.Format(Get(key, fallback), args);

        private string RowLabel(ControlBindingRow row) =>
            string.IsNullOrEmpty(row.LabelKey) ? row.Label ?? row.Action : Get(row.LabelKey, row.Label ?? row.Action);

        private static int SectionRank(string section)
        {
            switch (section)
            {
                case "character": return 0;
                case "inventory": return 1;
                case "hotbar": return 2;
                case "questforge": return 3;
                default: return 4;
            }
        }

        public string SectionLabel(string section)
        {
            switch (section)
            {
                case "character": return Get("controls.section-character", "Character");
                case "inventory": return Get("controls.section-inventory", "Inventory");
                case "hotbar": return Get("controls.section-hotbar", "Hotbar");
                case "questforge": return Get("controls.section-questforge", "QuestForge");
                default: return Get("controls.section-" + section, InputActionBindingProvider.Tidy(section));
            }
        }

        private string WhenLabel(ControlContext contexts)
        {
            var parts = new List<string>();
            if ((contexts & ControlContext.World) != 0) parts.Add(Get("controls.context-world", "World"));
            if ((contexts & ControlContext.Menus) != 0) parts.Add(Get("controls.context-menus", "Menus"));
            if ((contexts & ControlContext.Station) != 0) parts.Add(Get("controls.context-station", "Crafting"));
            if ((contexts & ControlContext.Dialogue) != 0) parts.Add(Get("controls.context-dialogue", "Dialogue"));
            if ((contexts & ControlContext.Journal) != 0) parts.Add(Get("controls.context-journal", "Journal"));
            if ((contexts & ControlContext.Map) != 0) parts.Add(Get("controls.context-map", "Map"));
            return string.Join(" · ", parts);
        }

        // ─── Helpers ─────────────────────────────────────────────────────────────────────────────────────────────

        private static bool IsChanged(IControlBindingProvider provider, ControlBindingRow row, ControlDevice onDevice)
        {
            if (row.ReadOnly || row.IsOff) return false;
            IReadOnlyList<string> paths = provider.GetPaths(row, onDevice);
            string fallback = provider.GetDefaultPath(row, onDevice) ?? string.Empty;
            string current = paths.Count > 0 ? paths[0] : string.Empty;
            return !string.Equals(current, fallback, StringComparison.OrdinalIgnoreCase);
        }

        private static string FirstPath(IControlBindingProvider provider, ControlBindingRow row, ControlDevice onDevice)
        {
            IReadOnlyList<string> paths = provider.GetPaths(row, onDevice);
            return paths.Count > 0 ? paths[0] : null;
        }

        private void EnsureVisible(int index)
        {
            if (scroll == null || index < 0 || index >= views.Count) return;
            Canvas.ForceUpdateCanvases();
            RectTransform item = (RectTransform)views[index].Button.transform;
            RectTransform viewport = scroll.viewport;
            float viewHeight = viewport.rect.height;
            float top = -item.anchoredPosition.y - item.rect.height * item.pivot.y - 40f;
            float bottom = top + item.rect.height + 80f;
            Vector2 position = listContent.anchoredPosition;
            if (top < position.y) position.y = Mathf.Max(0f, top);
            else if (bottom > position.y + viewHeight) position.y = bottom - viewHeight;
            listContent.anchoredPosition = position;
        }

        private void LinkNavigation()
        {
            for (int i = 0; i < views.Count; i++)
                views[i].Button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? views[i - 1].Button : null,
                    selectOnDown = i + 1 < views.Count ? views[i + 1].Button : null,
                    selectOnRight = rebindButton
                };
            Selectable back = views.Count > 0 ? views[Mathf.Clamp(selected, 0, views.Count - 1)].Button : null;
            rebindButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = resetButton, selectOnLeft = back };
            resetButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = rebindButton, selectOnRight = resetAllButton, selectOnLeft = back };
            resetAllButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = rebindButton, selectOnLeft = resetButton };
        }

        private void ShowModal(ModalKind kind, string title, string message, string confirm, string cancel)
        {
            modal = kind;
            modalEyebrow.text = Get("controls.title", "Controls").ToUpperInvariant();
            modalTitle.text = title;
            modalText.text = message;
            modalConfirmLabel.text = confirm;
            modalConfirmImage.color = Colour(kind == ModalKind.ResetAll ? Role.Destructive : Role.Accent);
            modalConfirmLabel.color = Colour(kind == ModalKind.ResetAll ? Role.Text : Role.OnAccent);
            modalCancel.gameObject.SetActive(cancel != null);
            if (cancel != null) modalCancelLabel.text = cancel;
            modalRoot.SetActive(true);
            modalRoot.transform.SetAsLastSibling();
            modalConfirm.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = cancel != null ? modalCancel : null };
            modalCancel.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = modalConfirm };
            // Reset all starts on Cancel, so a stray press never wipes everything.
            Selectable first = kind == ModalKind.ResetAll ? modalCancel : modalConfirm;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(first.gameObject);
        }

        private Color Colour(Role role)
        {
            switch (role)
            {
                case Role.Window: return style.Window;
                case Role.Surface: return style.Surface;
                case Role.Raised: return style.Raised;
                case Role.Rule: return style.Rule;
                case Role.Dim: return style.Dim;
                case Role.Muted: return style.Muted;
                case Role.Accent: return style.Accent;
                case Role.OnAccent: return style.OnAccent;
                case Role.Destructive: return style.Destructive;
                case Role.KeyChip: return style.Text;
                case Role.PadChip: return style.Raised;
                default: return style.Text;
            }
        }

        private void ApplyFont(TMP_Text label)
        {
            TMP_FontAsset font = style.Font != null ? style.Font : TMP_Settings.defaultFontAsset;
            if (font != null) label.font = font;
            label.fontStyle = style.Italic ? (label.fontStyle | FontStyles.Italic) : (label.fontStyle & ~FontStyles.Italic);
        }

        private T Paint<T>(T graphic, Role role) where T : Graphic
        {
            graphic.color = Colour(role);
            painted.Add((graphic, role));
            return graphic;
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent != null ? parent.gameObject.layer : 5;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private Image Panel(Transform parent, string name, Role role, bool raycast = false)
        {
            RectTransform rect = Rect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = raycast;
            if (style.Panel != null && role != Role.Dim && role != Role.Rule && role != Role.Accent)
            {
                image.sprite = style.Panel;
                image.type = Image.Type.Sliced;
            }
            return Paint(image, role);
        }

        private TMP_Text Label(Transform parent, string name, float size, Role role, TextAlignmentOptions alignment, bool bold = true)
        {
            RectTransform rect = Rect(name, parent);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.fontSize = size;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.verticalMapping = TextureMappingOptions.Character;
            label.raycastTarget = false;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            ApplyFont(label);
            texts.Add(label);
            Paint(label, role);
            return label;
        }

        private Button MakeButton(Transform parent, string name, Role role, out Image background, out TMP_Text caption, float size)
        {
            background = Panel(parent, name, role, true);
            var button = background.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            ColorBlock colours = button.colors;
            colours.normalColor = Color.white;
            colours.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colours.selectedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            colours.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colours.disabledColor = new Color(1f, 1f, 1f, 0.35f);
            button.colors = colours;
            caption = Label(background.transform, "Label", size, role == Role.Accent ? Role.OnAccent : Role.Text, TextAlignmentOptions.Center);
            Place(caption.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return button;
        }

        private void SetButton(Button button, Image background, TMP_Text caption, bool interactable, string label, Role role)
        {
            button.interactable = interactable;
            caption.text = label;
            background.color = Colour(role);
            caption.color = Colour(role == Role.Accent ? Role.OnAccent : Role.Text);
        }

        // Destroy at runtime, DestroyImmediate in the editor (the screen is also built by edit-mode tests and tools).
        private static void Discard(UnityEngine.Object target)
        {
            if (target == null) return;
            if (Application.isPlaying) Destroy(target); else DestroyImmediate(target);
        }

        private static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                Discard(child);
            }
        }

        private void AddLabel(Transform parent, string value, Role role, float size)
        {
            TMP_Text label = Label(parent, "Text", size, role, TextAlignmentOptions.MidlineRight);
            label.text = value;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            var layout = label.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = label.GetPreferredValues(value).x + 2f;
            layout.preferredHeight = size + 8f;
        }

        /// <summary>A control as its icon (from the prompt sets, in the active pad's brand), else a named chip.</summary>
        private void AddGlyph(Transform parent, string path, float size, bool dim)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (style.PromptSets != null && style.PromptSets.Count > 0 &&
                ControlPromptResolver.TryResolve(style.PromptSets, path, out Sprite sprite, out _) && sprite != null)
            {
                RectTransform iconRect = Rect("Icon", parent);
                var icon = iconRect.gameObject.AddComponent<Image>();
                icon.sprite = sprite;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                icon.color = dim ? new Color(1f, 1f, 1f, 0.45f) : Color.white;
                var iconLayout = iconRect.gameObject.AddComponent<LayoutElement>();
                iconLayout.preferredWidth = size;
                iconLayout.preferredHeight = size;
                // The row's layout sets widths only: size the rect itself too.
                iconRect.sizeDelta = new Vector2(size, size);
                // The name too, hidden, so tests and screen readers can read it.
                TMP_Text hidden = Label(iconRect, "Name", 1f, Role.Text, TextAlignmentOptions.Center);
                hidden.text = ControlNames.ShortName(path);
                hidden.enabled = false;
                return;
            }
            bool pad = ControlDevices.Of(path) == ControlDevice.Gamepad;
            Image chip = Panel(parent, "Chip", pad ? Role.PadChip : Role.KeyChip);
            if (style.Pill != null)
            {
                chip.sprite = style.Pill;
                chip.type = Image.Type.Sliced;
            }
            if (dim) chip.color = new Color(chip.color.r, chip.color.g, chip.color.b, 0.45f);
            TMP_Text name = Label(chip.transform, "Name", size * 0.5f, pad ? Role.Text : Role.Window, TextAlignmentOptions.Center);
            name.text = ControlNames.ShortName(path);
            name.fontStyle = FontStyles.Bold;
            Place(name.rectTransform, Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f));
            var chipLayout = chip.gameObject.AddComponent<LayoutElement>();
            chipLayout.preferredWidth = Mathf.Max(size, name.GetPreferredValues(name.text).x + 14f);
            chipLayout.preferredHeight = size * 0.9f;
            // The row's layout sets widths only: without this the chip keeps a 100-pixel height.
            chip.rectTransform.sizeDelta = new Vector2(chipLayout.preferredWidth, chipLayout.preferredHeight);
        }

        private static Sprite lockSprite;

        private void AddLock(Transform parent)
        {
            if (lockSprite == null)
            {
                const int w = 14, h = 18;
                var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, name = "Controls Lock" };
                var pixels = new Color32[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        bool body = y < 10 && x >= 1 && x <= 12;
                        float dx = x - 6.5f, dy = y - 10.5f, r = Mathf.Sqrt(dx * dx + dy * dy);
                        bool shackle = y >= 10 && r <= 5.5f && r >= 3.5f;
                        pixels[y * w + x] = body || shackle ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                    }
                texture.SetPixels32(pixels);
                texture.Apply();
                lockSprite = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            }
            RectTransform rect = Rect("Lock", parent);
            var image = Paint(rect.gameObject.AddComponent<Image>(), Role.Muted);
            image.sprite = lockSprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            var layout = rect.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = 14f;
            layout.preferredHeight = 18f;
            TMP_Text hidden = Label(rect, "Name", 1f, Role.Text, TextAlignmentOptions.Center);
            hidden.text = "locked";
            hidden.enabled = false;
        }

        private void AddFact(string label, IControlBindingProvider provider, ControlBindingRow row, ControlDevice onDevice)
        {
            RectTransform value = AddFactRow(label);
            if (row.IsOff) { AddLabel(value, row.OffReason, Role.Muted, style.RowSize - 4f); return; }
            if (row.IsLockedOn(onDevice)) AddLock(value);
            IReadOnlyList<string> paths = provider.GetPaths(row, onDevice);
            if (paths.Count == 0) AddLabel(value, Get("controls.not-set", "Not set"), Role.Muted, style.RowSize - 4f);
            foreach (string path in paths) AddGlyph(value, path, 26f, false);
            if (IsChanged(provider, row, onDevice)) AddLabel(value, "●", Role.Accent, style.RowSize - 3f);
        }

        private RectTransform AddFactRow(string label)
        {
            RectTransform row = Rect("Fact", facts);
            var layout = row.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = 44f;
            layout.minHeight = 44f;
            Image rule = Panel(row, "Rule", Role.Rule);
            Place(rule.rectTransform, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1f));
            TMP_Text name = Label(row, "Label", style.RowSize - 3f, Role.Muted, TextAlignmentOptions.MidlineLeft);
            name.text = label;
            Place(name.rectTransform, Vector2.zero, new Vector2(0.4f, 1f), Vector2.zero, Vector2.zero);
            RectTransform value = Rect("Value", row);
            Place(value, new Vector2(0.4f, 0f), Vector2.one, Vector2.zero, Vector2.zero);
            HorizontalLayoutGroup group = value.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.childAlignment = TextAnchor.MiddleRight;
            group.spacing = 8f;
            group.childControlWidth = true;
            group.childControlHeight = false;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = false;
            return value;
        }

        private RectTransform PromptGroup()
        {
            RectTransform group = Rect("Prompt", promptBar);
            HorizontalLayoutGroup layout = group.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            group.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            return group;
        }

        private GameObject BuildHeader(string section, string source)
        {
            RectTransform header = Rect("Section " + section, listContent);
            var layout = header.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = 34f;
            layout.minHeight = 34f;
            TMP_Text name = Label(header, "Name", style.EyebrowSize, Role.Muted, TextAlignmentOptions.BottomLeft);
            name.text = section.ToUpperInvariant();
            name.fontStyle = FontStyles.Bold;
            name.characterSpacing = 18f;
            Place(name.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 6f), Vector2.zero);
            TMP_Text from = Label(header, "Source", style.EyebrowSize + 1f, Role.Muted, TextAlignmentOptions.BottomRight, false);
            from.text = source;
            from.color = new Color(style.Muted.r, style.Muted.g, style.Muted.b, 0.7f);
            Place(from.rectTransform, Vector2.zero, Vector2.one, new Vector2(0f, 6f), new Vector2(-8f, 0f));
            return header.gameObject;
        }

        private RowView BuildRow(IControlBindingProvider provider, ControlBindingRow row)
        {
            var view = new RowView { Provider = provider, Row = row };
            Button button = MakeButton(listContent, "Row " + row.Action, Role.Surface, out Image background, out TMP_Text caption, 1f);
            Discard(caption.gameObject);
            texts.Remove(caption);
            view.Button = button;
            view.Background = background;
            var layout = button.gameObject.AddComponent<LayoutElement>();
            layout.preferredHeight = 58f;
            layout.minHeight = 58f;
            view.Bar = Panel(button.transform, "Selected", Role.Accent);
            Place(view.Bar.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(4f, 0f));
            view.Title = Label(button.transform, "Title", style.RowSize, Role.Text, TextAlignmentOptions.TopLeft);
            Place(view.Title.rectTransform, new Vector2(0f, 0.3f), new Vector2(0.62f, 1f), new Vector2(22f, 0f), new Vector2(0f, -4f));
            view.Subtitle = Label(button.transform, "When", style.RowSize - 6f, Role.Muted, TextAlignmentOptions.BottomLeft, false);
            Place(view.Subtitle.rectTransform, new Vector2(0f, 0f), new Vector2(0.62f, 0.45f), new Vector2(22f, 5f), Vector2.zero);
            view.Trailing = Rect("Controls", button.transform);
            Place(view.Trailing, new Vector2(0.45f, 0f), Vector2.one, Vector2.zero, new Vector2(-16f, 0f));
            HorizontalLayoutGroup trailing = view.Trailing.gameObject.AddComponent<HorizontalLayoutGroup>();
            trailing.childAlignment = TextAnchor.MiddleRight;
            trailing.spacing = 8f;
            trailing.childControlWidth = true;
            trailing.childControlHeight = false;
            trailing.childForceExpandWidth = false;
            trailing.childForceExpandHeight = false;
            int index = views.Count;
            button.onClick.AddListener(() =>
            {
                Select(index);
                StartRebind();
            });
            button.gameObject.AddComponent<ControlsRowSelect>().Selected = () => { if (selected != index) Select(index); };
            return view;
        }

        // ─── Building ────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Builds the screen inside <paramref name="parent"/> (a full-screen area of the host's canvas). It starts hidden.
        /// With no parent it makes its own overlay canvas, for a game's own menu.
        /// </summary>
        public static ControlsScreen Build(RectTransform parent, ControlsStyle style = null, IControlsText text = null)
        {
            if (parent == null)
            {
                var canvasObject = new GameObject("Malbers Controls Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                var canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 260;
                var scaler = canvasObject.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
                parent = (RectTransform)canvasObject.transform;
            }
            RectTransform root = Rect("Controls Screen", parent);
            Place(root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            // Its own sorting, so no product's HUD (a quest tracker, a prompt bar) draws over the open screen.
            root.gameObject.AddComponent<Canvas>();
            root.gameObject.AddComponent<GraphicRaycaster>();
            var screen = root.gameObject.AddComponent<ControlsScreen>();
            screen.style = style ?? ControlsStyle.Default;
            screen.text = text ?? DefaultControlsText.Instance;
            screen.BuildParts(root);
            root.gameObject.SetActive(false);
            return screen;
        }

        private void BuildParts(RectTransform root)
        {
            Image dim = Panel(root, "Dim", Role.Dim, true);
            Place(dim.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            Image windowImage = Panel(root, "Window", Role.Window, true);
            window = windowImage.rectTransform;
            window.anchorMin = window.anchorMax = new Vector2(0.5f, 0.5f);
            window.sizeDelta = new Vector2(1560f, 860f);
            Image top = Panel(window, "Top Rule", Role.Accent);
            Place(top.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -4f), Vector2.zero);

            titleText = Label(window, "Title", style.TitleSize, Role.Accent, TextAlignmentOptions.TopLeft);
            Place(titleText.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(34f, -82f), new Vector2(0f, -16f));
            subtitleText = Label(window, "Subtitle", style.RowSize - 2f, Role.Muted, TextAlignmentOptions.TopLeft, false);
            Place(subtitleText.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(34f, -104f), new Vector2(0f, -72f));

            RectTransform tabs = Rect("Tabs", window);
            Place(tabs, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-560f, -78f), new Vector2(-40f, -30f));
            HorizontalLayoutGroup tabLayout = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            tabLayout.spacing = 6f;
            tabLayout.childAlignment = TextAnchor.MiddleRight;
            tabLayout.childControlWidth = true;
            tabLayout.childForceExpandWidth = false;
            keysTab = MakeTab(tabs, "Keyboard Tab", out keysTabBack, out keysTabLabel, out keysTabLine);
            padTab = MakeTab(tabs, "Gamepad Tab", out padTabBack, out padTabLabel, out padTabLine);
            keysTab.onClick.AddListener(() => SetDevice(ControlDevice.KeyboardMouse));
            padTab.onClick.AddListener(() => SetDevice(ControlDevice.Gamepad));

            Image rule = Panel(window, "Rule", Role.Rule);
            Place(rule.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(34f, -109f), new Vector2(-40f, -108f));

            // The list.
            RectTransform listArea = Rect("Commands", window);
            Place(listArea, Vector2.zero, new Vector2(0f, 1f), new Vector2(34f, 84f), new Vector2(794f, -124f));
            scroll = listArea.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            RectTransform viewport = Rect("Viewport", listArea);
            Place(viewport, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image viewportHit = viewport.gameObject.AddComponent<Image>();
            viewportHit.color = new Color(0f, 0f, 0f, 0f);
            listContent = Rect("Content", viewport);
            listContent.anchorMin = new Vector2(0f, 1f);
            listContent.anchorMax = new Vector2(1f, 1f);
            listContent.pivot = new Vector2(0.5f, 1f);
            listContent.sizeDelta = Vector2.zero;
            VerticalLayoutGroup column = listContent.gameObject.AddComponent<VerticalLayoutGroup>();
            column.spacing = 6f;
            column.childControlHeight = true;
            column.childControlWidth = true;
            column.childForceExpandHeight = false;
            column.padding = new RectOffset(0, 12, 0, 12);
            listContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = listContent;

            // The detail panel.
            RectTransform detail = Rect("Detail", window);
            Place(detail, Vector2.zero, Vector2.one, new Vector2(834f, 84f), new Vector2(-40f, -124f));
            detailName = Label(detail, "Name", 38f, Role.Text, TextAlignmentOptions.TopLeft);
            Place(detailName.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -52f), Vector2.zero);
            detailDescription = Label(detail, "Description", style.RowSize, Role.Text, TextAlignmentOptions.TopLeft, false);
            detailDescription.textWrappingMode = TextWrappingModes.Normal;
            detailDescription.overflowMode = TextOverflowModes.Truncate;
            detailDescription.color = new Color(style.Text.r, style.Text.g, style.Text.b, 0.85f);
            Place(detailDescription.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -140f), new Vector2(0f, -60f));
            facts = Rect("Facts", detail);
            Place(facts, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -400f), new Vector2(0f, -150f));
            VerticalLayoutGroup factColumn = facts.gameObject.AddComponent<VerticalLayoutGroup>();
            factColumn.childControlHeight = true;
            factColumn.childControlWidth = true;
            factColumn.childForceExpandHeight = false;
            listeningText = Label(detail, "Listening", 22f, Role.Accent, TextAlignmentOptions.MidlineLeft);
            Place(listeningText.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 150f), new Vector2(0f, 196f));
            listeningText.gameObject.SetActive(false);

            rebindButton = MakeButton(detail, "Rebind", Role.Accent, out rebindImage, out rebindLabel, 20f);
            Place((RectTransform)rebindButton.transform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 74f), new Vector2(0f, 132f));
            resetButton = MakeButton(detail, "Reset", Role.Raised, out resetImage, out resetLabel, 19f);
            Place((RectTransform)resetButton.transform, Vector2.zero, new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(-5f, 62f));
            resetAllButton = MakeButton(detail, "Reset All", Role.Destructive, out resetAllImage, out resetAllLabel, 19f);
            resetAllImage.color = new Color(style.Destructive.r, style.Destructive.g, style.Destructive.b, 0.18f);
            painted.RemoveAll(entry => entry.graphic == resetAllImage);
            resetAllLabel.color = style.Destructive;
            Place((RectTransform)resetAllButton.transform, new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(5f, 6f), new Vector2(0f, 62f));
            rebindButton.onClick.AddListener(() => StartRebind());
            resetButton.onClick.AddListener(ResetSelected);
            resetAllButton.onClick.AddListener(AskResetAll);

            promptBar = Rect("Prompt Bar", window);
            Place(promptBar, Vector2.zero, new Vector2(1f, 0f), new Vector2(34f, 18f), new Vector2(-40f, 62f));
            HorizontalLayoutGroup prompts = promptBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            prompts.spacing = 26f;
            prompts.childAlignment = TextAnchor.MiddleLeft;
            prompts.childControlWidth = true;
            prompts.childControlHeight = false;
            prompts.childForceExpandWidth = false;

            // The confirm box.
            Image modalDim = Panel(root, "Modal", Role.Dim, true);
            Place(modalDim.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            modalRoot = modalDim.gameObject;
            Image modalPanel = Panel(modalDim.transform, "Panel", Role.Surface, true);
            modalPanel.rectTransform.anchorMin = modalPanel.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            modalPanel.rectTransform.sizeDelta = new Vector2(760f, 420f);
            Image modalRule = Panel(modalPanel.transform, "Top Rule", Role.Accent);
            Place(modalRule.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -4f), Vector2.zero);
            modalEyebrow = Label(modalPanel.transform, "Eyebrow", style.EyebrowSize, Role.Muted, TextAlignmentOptions.TopLeft);
            modalEyebrow.characterSpacing = 18f;
            Place(modalEyebrow.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(40f, -56f), new Vector2(-40f, -32f));
            modalTitle = Label(modalPanel.transform, "Title", 32f, Role.Text, TextAlignmentOptions.TopLeft);
            Place(modalTitle.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(40f, -110f), new Vector2(-40f, -58f));
            modalText = Label(modalPanel.transform, "Text", style.RowSize, Role.Text, TextAlignmentOptions.TopLeft, false);
            modalText.textWrappingMode = TextWrappingModes.Normal;
            Place(modalText.rectTransform, Vector2.zero, Vector2.one, new Vector2(40f, 120f), new Vector2(-40f, -130f));
            modalConfirm = MakeButton(modalPanel.transform, "Confirm", Role.Accent, out modalConfirmImage, out modalConfirmLabel, 20f);
            Place((RectTransform)modalConfirm.transform, Vector2.zero, new Vector2(0.5f, 0f), new Vector2(40f, 36f), new Vector2(-6f, 94f));
            modalCancel = MakeButton(modalPanel.transform, "Cancel", Role.Raised, out _, out modalCancelLabel, 20f);
            Place((RectTransform)modalCancel.transform, new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(6f, 36f), new Vector2(-40f, 94f));
            modalConfirm.onClick.AddListener(ConfirmModal);
            modalCancel.onClick.AddListener(CloseModal);
            modalRoot.SetActive(false);
            LinkNavigation();
        }

        private Button MakeTab(Transform parent, string name, out Image back, out TMP_Text label, out Image line)
        {
            Button tab = MakeButton(parent, name, Role.Surface, out back, out label, 18f);
            label.alignment = TextAlignmentOptions.Center;
            var layout = tab.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = 250f;
            layout.preferredHeight = 44f;
            tab.navigation = new Navigation { mode = Navigation.Mode.None };
            line = Panel(tab.transform, "Line", Role.Accent);
            Place(line.rectTransform, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 3f));
            return tab;
        }
    }

    /// <summary>Tells the screen when pad navigation selects a row.</summary>
    internal sealed class ControlsRowSelect : MonoBehaviour, ISelectHandler
    {
        public Action Selected;
        public void OnSelect(BaseEventData eventData) => Selected?.Invoke();
    }
}
