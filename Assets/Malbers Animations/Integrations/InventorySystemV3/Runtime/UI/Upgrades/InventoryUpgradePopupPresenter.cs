using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace MalbersAnimations.InventorySystem.V3
{
    [Serializable]
    public sealed class InventoryUpgradeReportEvent : UnityEvent<InventoryUpgradeReport>
    {
    }

    /// <summary>
    /// Shows a popup each time an item is enhanced, enchanted or has a gem or rune socketed, and waits for Dismiss. Results
    /// arrive through <see cref="InventoryUpgradeFeed"/>; several in a row queue up. It opens over whatever is open (the
    /// station stays open underneath), takes Submit and Cancel while it shows, and ignores them for a moment after it
    /// opens so a held button can't skip it. Switches live in the theme's Popups tab. Lives on the inventory canvas and
    /// builds its panel on the Modal Layer itself.
    /// </summary>
    [InventoryDescription("Shows a popup when an item is enhanced, enchanted or socketed", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryUpgradePopupPresenter : MonoBehaviour, IInventoryThemeable, IInventoryUpgradeReportHandler
    {
        public const string ModalLayerName = "Modal Layer";

        [Tooltip("The layer the popup draws on. Found by name (Modal Layer) when empty.")]
        [SerializeField] private RectTransform layer;
        [SerializeField] private InventoryUITheme theme;
        [SerializeField] private InventoryInputRouter input;
        [Tooltip("Plays the Upgrades category sound when a popup opens. Optional.")]
        [SerializeField] private InventoryNotificationManager notifications;
        [Tooltip("Only show results for this player. Empty shows results from any player.")]
        [SerializeField] private InventoryV3Controller player;
        [SerializeField] private InventoryUpgradeReportEvent onShown = new InventoryUpgradeReportEvent();
        [SerializeField] private InventoryUpgradeReportEvent onDismissed = new InventoryUpgradeReportEvent();

        private readonly List<InventoryUpgradeReport> queue = new List<InventoryUpgradeReport>();
        private InventoryUpgradePopupView view;
        private InventoryUIStateCoordinator uiState;
        private InventoryUIFocusController focus;
        private InventoryUIScreenState stateBefore;
        private InventoryUpgradeReport current;
        private float openedAt;
        private int shownInRun;
        private bool holdsScreen;
        private int handledFrame = -1;

        public bool IsOpen => current != null;
        /// <summary>
        /// True while it shows, and for the rest of the frame in which it handled Submit or Cancel, so other screens don't
        /// act on the same press (Cancel closing the popup must not also back out of the station underneath).
        /// </summary>
        public bool OwnsInput => current != null || handledFrame == Time.frameCount;
        public InventoryUpgradeReport Current => current;
        public int Pending => queue.Count;
        public InventoryUpgradePopupView View => view;
        public InventoryUITheme Theme => theme;
        public RectTransform Layer => layer;
        /// <summary>True while the popup ignores Submit and Cancel just after opening.</summary>
        public bool InputLocked => IsOpen && Time.unscaledTime - openedAt < InputLockSeconds;
        private float InputLockSeconds => theme != null ? theme.UpgradePopupInputLock : 0.3f;

        public event Action<InventoryUpgradeReport> Shown;
        public event Action<InventoryUpgradeReport> Dismissed;

        public void Configure(RectTransform modalLayer, InventoryUITheme uiTheme, InventoryInputRouter router, InventoryNotificationManager manager)
        {
            layer = modalLayer;
            theme = uiTheme;
            input = router;
            notifications = manager;
        }

        public void ApplyTheme(InventoryUITheme value)
        {
            theme = value;
            if (view != null) view.ApplyTheme(value);
            if (current != null) Bind();
        }

        private void OnEnable()
        {
            if (uiState == null) uiState = GetComponent<InventoryUIStateCoordinator>();
            if (focus == null) focus = GetComponent<InventoryUIFocusController>();
            if (input == null) input = GetComponent<InventoryInputRouter>();
            if (notifications == null) notifications = GetComponent<InventoryNotificationManager>();
            if (theme == null) theme = GetComponent<InventoryThemeScope>()?.Theme ?? GetComponent<InventoryV3Controller>()?.Theme;
            InventoryUpgradeFeed.RegisterHandler(this);
            InventoryModalQueue.Released += HandleModalReleased;
            if (input != null) input.CommandPerformed += HandleCommand;
            if (uiState != null) uiState.CloseRequested += CloseAll;
        }

        private void OnDisable()
        {
            InventoryUpgradeFeed.UnregisterHandler(this);
            InventoryModalQueue.Released -= HandleModalReleased;
            if (input != null) input.CommandPerformed -= HandleCommand;
            if (uiState != null) uiState.CloseRequested -= CloseAll;
            CloseAll();
        }

        // ─── Feed ───────────────────────────────────────────────────────────────────────────────────────────────

        public bool Handles(InventoryUpgradeFeed feed, InventoryUpgradeReport report)
        {
            if (!isActiveAndEnabled || report == null) return false;
            if (player != null && feed != null && feed.Owner != null && feed.Owner != player) return false;
            if (theme != null && !theme.ShowsUpgradePopup(report)) return false;
            return layer != null || FindLayer() != null;
        }

        public void Show(InventoryUpgradeReport report)
        {
            if (report == null) return;
            queue.Add(report);
            int max = theme != null ? theme.UpgradePopupMaxQueue : 8;
            while (queue.Count > max)
            {
                // Drop the oldest result that isn't a failure: a failure must always be seen.
                int drop = queue.FindIndex(value => !value.IsFailure);
                queue.RemoveAt(drop >= 0 ? drop : 0);
            }
            if (current == null) TryOpenNext();
        }

        // ─── Open and close ─────────────────────────────────────────────────────────────────────────────────────

        private void TryOpenNext()
        {
            if (current != null || queue.Count == 0) return;
            if (!holdsScreen)
            {
                if (!InventoryModalQueue.TryAcquire(uiState, this)) return; // the New item modal is open; wait for it
                if (!EnsureView())
                {
                    InventoryModalQueue.Release(uiState, this);
                    queue.Clear();
                    return;
                }
                holdsScreen = true;
                shownInRun = 0;
                stateBefore = uiState != null ? uiState.CurrentState : InventoryUIScreenState.NothingOpen;
                GameObject previous = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
                current = queue[0];
                queue.RemoveAt(0);
                shownInRun++;
                Bind();
                // Focus first, then the state: a state change re-focuses the top focus context, which must already be
                // the popup's (otherwise the station's first row is selected, and with it a different item).
                if (focus != null) focus.PushContext(view.panel.gameObject, view.dismiss.button, previous);
                else if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(view.dismiss.button.gameObject);
                uiState?.ForceState(InventoryUIScreenState.Modal);
            }
            else
            {
                current = queue[0];
                queue.RemoveAt(0);
                shownInRun++;
                Bind();
                if (focus != null) focus.FocusInto(view.panel.gameObject);
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(view.dismiss.button.gameObject);
            }

            openedAt = Time.unscaledTime;
            view.SetLocked(InputLockSeconds > 0f);
            if (notifications != null) notifications.PlayCategorySound(InventoryNotificationCategory.Upgrades);
            InventoryAccessibility.Announce("inventory.upgrade-popup", AnnouncementFor(current));
            onShown.Invoke(current);
            Shown?.Invoke(current);
        }

        private void Bind() => view.Bind(current, shownInRun, shownInRun + queue.Count);

        /// <summary>Closes the showing popup (after the input lock) and shows the next one, if any.</summary>
        public bool Dismiss() => Dismiss(false);

        /// <summary>Closes the showing popup; <paramref name="force"/> ignores the input lock.</summary>
        public bool Dismiss(bool force)
        {
            if (current == null || !force && InputLocked) return false;
            handledFrame = Time.frameCount;
            InventoryUpgradeReport closed = current;
            current = null;
            onDismissed.Invoke(closed);
            Dismissed?.Invoke(closed);
            if (queue.Count > 0)
            {
                TryOpenNext();
                return true;
            }

            view.Hide();
            ReleaseScreen(true);
            return true;
        }

        /// <summary>Closes the popup and drops anything queued (used when every screen closes).</summary>
        public void CloseAll()
        {
            queue.Clear();
            if (current == null && !holdsScreen) return;
            InventoryUpgradeReport closed = current;
            current = null;
            if (view != null) view.Hide();
            if (closed != null)
            {
                onDismissed.Invoke(closed);
                Dismissed?.Invoke(closed);
            }
            ReleaseScreen(true);
        }

        private void ReleaseScreen(bool restoreState)
        {
            if (!holdsScreen) return;
            holdsScreen = false;
            if (restoreState && uiState != null && uiState.CurrentState == InventoryUIScreenState.Modal) uiState.ForceState(stateBefore);
            focus?.PopContext();
            InventoryModalQueue.Release(uiState, this);
        }

        private void HandleModalReleased(InventoryUIStateCoordinator coordinator)
        {
            if (current == null && queue.Count > 0 && coordinator == uiState) TryOpenNext();
        }

        private void HandleCommand(InventoryInputCommand command)
        {
            if (current == null) return;
            if (command != InventoryInputCommand.Submit && command != InventoryInputCommand.Cancel) return;
            handledFrame = Time.frameCount;
            Dismiss();
        }

        private void Update()
        {
            if (current == null) return;
            view.SetLocked(InputLocked);
            float autoClose = theme != null ? theme.UpgradePopupAutoClose : 0f;
            if (autoClose > 0f && Time.unscaledTime - openedAt >= autoClose) Dismiss(true);
        }

        // ─── View ───────────────────────────────────────────────────────────────────────────────────────────────

        private bool EnsureView()
        {
            if (view != null) return true;
            if (layer == null) layer = FindLayer();
            if (layer == null) return false;
            view = layer.GetComponentInChildren<InventoryUpgradePopupView>(true);
            if (view == null) view = InventoryUpgradePopupView.Build(layer, theme);
            else view.ApplyTheme(theme);
            if (view.prompts != null) view.prompts.Configure(theme, input);
            view.dismiss.button.onClick.AddListener(() => Dismiss());
            view.dimButton.onClick.AddListener(() => Dismiss());
            return true;
        }

        private RectTransform FindLayer()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) canvas = GetComponentInChildren<Canvas>(true);
            if (canvas == null) return null;
            Transform parent = canvas.transform;
            Transform safe = parent.Find("Safe Area");
            if (safe != null) parent = safe;
            Transform found = parent.Find(ModalLayerName);
            return found != null ? (RectTransform)found : (RectTransform)parent;
        }

        private static string AnnouncementFor(InventoryUpgradeReport report)
        {
            string head = InventoryUpgradePopupView.EyebrowText(report);
            return $"{head}. {report.DisplayNameAfter}";
        }
    }
}
