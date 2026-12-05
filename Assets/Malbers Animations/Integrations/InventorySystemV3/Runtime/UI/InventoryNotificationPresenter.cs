using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Text = TMPro.TMP_Text;

namespace MalbersAnimations.InventorySystem.V3
{
    [System.Serializable]
    internal sealed class InventoryAcquisitionSaveData
    {
        public int schemaVersion = 1;
        public List<string> itemIds = new List<string>();
    }

    [DefaultExecutionOrder(400)]
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class InventoryNotificationPresenter : MonoBehaviour
    {
        [SerializeField, HideInInspector] private InventoryFeatureShowcaseController featureState;
        [SerializeField] private InventoryNotificationManager manager;
        [SerializeField] private InventoryV3Controller inventory;
        [SerializeField] private RectTransform notificationRoot;
        [SerializeField] private GameObject[] notificationRows;
        [InventoryShowIf(nameof(firstTimeModal), InventoryShowWhen.NotSet)]
        [SerializeField] private GameObject firstTimePanel;
        [InventoryShowIf(nameof(firstTimeModal), InventoryShowWhen.NotSet)]
        [SerializeField] private Text firstTimeTitle;
        [InventoryShowIf(nameof(firstTimeModal), InventoryShowWhen.NotSet)]
        [SerializeField] private Text firstTimeBody;
        [InventoryShowIf(nameof(firstTimeModal), InventoryShowWhen.NotSet)]
        [SerializeField] private Image firstTimeIcon;
        [InventoryShowIf(nameof(firstTimeModal), InventoryShowWhen.NotSet)]
        [SerializeField] private Button firstTimeClose;
        [SerializeField, HideInInspector] private UnityEvent onNotificationOpened = new UnityEvent();
        [SerializeField, HideInInspector] private UnityEvent onNotificationClosed = new UnityEvent();
        [SerializeField, HideInInspector] private UnityEvent onFirstItemOpened = new UnityEvent();
        [SerializeField, HideInInspector] private UnityEvent onFirstItemClosed = new UnityEvent();
        [SerializeField] private bool useCoordinatedPersistence = true;
        [Tooltip("Production UI first-time modal. When set, it replaces the panel fields above.")]
        [SerializeField] private InventoryKitModal firstTimeModal;
        [InventoryShowIf(nameof(firstTimeModal))]
        [SerializeField] private Image firstTimeModalIcon;
        [InventoryShowIf(nameof(firstTimeModal))]
        [SerializeField] private Text firstTimeModalTimer;

        private readonly HashSet<string> acquiredItems = new HashSet<string>();
        private readonly Queue<InventoryItemDefinition> pendingFirstAcquisitions = new Queue<InventoryItemDefinition>();
        private readonly List<GameObject> runtimeRows = new List<GameObject>();
        private readonly List<GameObject> generatedRows = new List<GameObject>();
        private readonly Dictionary<GameObject, string> rowEntryIds = new Dictionary<GameObject, string>();
        private readonly Dictionary<Button, UnityAction> dismissBindings = new Dictionary<Button, UnityAction>();
        private readonly Dictionary<RectTransform, Coroutine> enterRoutines = new Dictionary<RectTransform, Coroutine>();
        private string acquisitionPath;
        private InventoryUIStateCoordinator uiState;
        private InventoryUIFocusController focusController;
        private InventoryUIScreenState stateBeforeModal;
        private bool firstModalOpen;
        private Text firstTimeTimer;
        private float firstModalDuration;
        private float firstModalRemaining;
        private Vector2Int lastResolution;
        private Rect lastSafeArea;

        private InventoryNotificationFeed Feed => manager != null ? manager.Feed : featureState?.Notifications;

        private void OnEnable()
        {
            if (manager == null) manager = GetComponent<InventoryNotificationManager>();
            if (focusController == null) focusController = GetComponent<InventoryUIFocusController>();
            if (inventory == null) inventory = GetComponent<InventoryV3Controller>();
            acquisitionPath = Path.Combine(InventoryStorageEnvironment.PersistentRoot, "InventorySystemV3", "acquired-items.json");
            if (!useCoordinatedPersistence) LoadAcquisitions();
            uiState = GetComponent<InventoryUIStateCoordinator>();
            InventoryModalQueue.Released -= HandleModalReleased;
            InventoryModalQueue.Released += HandleModalReleased;
            EnsureRuntimeRows();
            SubscribeFeed();
            if (FirstTimeCloseButton != null) FirstTimeCloseButton.onClick.AddListener(CloseFirstTime);
            if (FirstTimeRoot != null) FirstTimeRoot.SetActive(false);
            ApplyLayout(true);
            Refresh();
        }

        private void Update()
        {
            RefreshTimers();
            TickFirstTimeTimer();
            if (lastResolution.x != Screen.width || lastResolution.y != Screen.height || lastSafeArea != Screen.safeArea)
                ApplyLayout(true);
        }

        private void TickFirstTimeTimer()
        {
            if (!firstModalOpen || firstModalDuration <= 0f) return;
            float delta = manager == null || manager.UseUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            firstModalRemaining -= delta;
            if (firstModalRemaining <= 0f)
            {
                firstModalRemaining = 0f;
                UpdateFirstTimeTimer();
                CloseFirstTime();
                return;
            }

            UpdateFirstTimeTimer();
        }

        private void UpdateFirstTimeTimer()
        {
            if (firstTimeTimer != null) firstTimeTimer.text = $"{Mathf.Max(0f, firstModalRemaining):0.0}s";
        }

        private void OnDisable()
        {
            InventoryModalQueue.Released -= HandleModalReleased;
            InventoryModalQueue.Release(uiState, this);
            UnsubscribeFeed();
            if (FirstTimeCloseButton != null) FirstTimeCloseButton.onClick.RemoveListener(CloseFirstTime);
            foreach (KeyValuePair<Button, UnityAction> binding in dismissBindings)
                if (binding.Key != null) binding.Key.onClick.RemoveListener(binding.Value);
            dismissBindings.Clear();
            if (uiState != null && uiState.CurrentState == InventoryUIScreenState.Modal)
                uiState.ForceState(stateBeforeModal);
            if (firstModalOpen) focusController?.PopContext();
            firstModalOpen = false;
            pendingFirstAcquisitions.Clear();
            enterRoutines.Clear();
            foreach (GameObject row in generatedRows)
            {
                if (row == null) continue;
                if (Application.isPlaying) Destroy(row);
                else DestroyImmediate(row);
            }
            generatedRows.Clear();
            runtimeRows.Clear();
            rowEntryIds.Clear();
        }

        public bool RegisterAcquisition(InventoryItemDefinition item, bool showFirstTime)
        {
            if (item == null || string.IsNullOrWhiteSpace(item.ItemId) || !acquiredItems.Add(item.ItemId)) return false;
            if (!useCoordinatedPersistence) SaveAcquisitions();
            if (!showFirstTime || FirstTimeRoot == null) return false;

            if (!firstModalOpen)
            {
                // One modal at a time: while an upgrade popup shows, the New item modal waits its turn.
                if (!InventoryModalQueue.TryAcquire(uiState, this))
                {
                    pendingFirstAcquisitions.Enqueue(item);
                    return true;
                }
                ShowFirstAcquisition(item);
                return true;
            }

            switch (manager != null ? manager.FirstAcquisitionPolicy : InventoryFirstAcquisitionPolicy.Queue)
            {
                case InventoryFirstAcquisitionPolicy.ReplaceCurrent:
                    manager?.RaiseFirstItemClosed();
                    onFirstItemClosed.Invoke();
                    ShowFirstAcquisition(item, false);
                    return true;
                case InventoryFirstAcquisitionPolicy.IgnoreWhileOpen:
                    return false;
                default:
                    pendingFirstAcquisitions.Enqueue(item);
                    return true;
            }
        }

        public void CloseFirstTime()
        {
            if (!firstModalOpen && (FirstTimeRoot == null || !FirstTimeRoot.activeSelf)) return;
            if (FirstTimeRoot != null) FirstTimeRoot.SetActive(false);
            firstModalOpen = false;
            manager?.RaiseFirstItemClosed();
            onFirstItemClosed.Invoke();
            if (pendingFirstAcquisitions.Count > 0)
            {
                ShowFirstAcquisition(pendingFirstAcquisitions.Dequeue(), false);
                return;
            }
            if (uiState != null && uiState.CurrentState == InventoryUIScreenState.Modal)
                uiState.ForceState(stateBeforeModal);
            focusController?.PopContext();
            InventoryModalQueue.Release(uiState, this);
        }

        private void HandleModalReleased(InventoryUIStateCoordinator coordinator)
        {
            if (firstModalOpen || pendingFirstAcquisitions.Count == 0 || coordinator != uiState) return;
            if (!InventoryModalQueue.TryAcquire(uiState, this)) return;
            ShowFirstAcquisition(pendingFirstAcquisitions.Dequeue());
        }

        public void ClearAcquisitionHistory()
        {
            acquiredItems.Clear();
            pendingFirstAcquisitions.Clear();
            if (!useCoordinatedPersistence) SaveAcquisitions();
        }

        public IEnumerable<string> CaptureAcquiredItemIds() => acquiredItems;

        public bool RestoreAcquiredItemIds(IEnumerable<string> itemIds)
        {
            acquiredItems.Clear();
            if (itemIds == null) return true;
            foreach (string itemId in itemIds)
            {
                if (string.IsNullOrWhiteSpace(itemId)) return false;
                acquiredItems.Add(itemId);
            }
            return true;
        }

        private float topInset;

        /// <summary>Extra space above top-anchored toasts, for another system's HUD in the same corner.</summary>
        public float TopInset
        {
            get => topInset;
            set
            {
                value = Mathf.Max(0f, value);
                if (Mathf.Approximately(value, topInset)) return;
                topInset = value;
                ApplyLayout(true);
            }
        }

        public void ApplyLayout(bool force = false)
        {
            if (notificationRoot == null || manager == null) return;
            if (!force && lastResolution.x == Screen.width && lastResolution.y == Screen.height && lastSafeArea == Screen.safeArea) return;
            lastResolution = new Vector2Int(Screen.width, Screen.height);
            lastSafeArea = Screen.safeArea;

            Rect safe = manager.RespectSafeArea && Screen.width > 0 && Screen.height > 0
                ? Screen.safeArea
                : new Rect(0f, 0f, Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
            float left = Screen.width > 0 ? safe.xMin / Screen.width : 0f;
            float right = Screen.width > 0 ? safe.xMax / Screen.width : 1f;
            float bottom = Screen.height > 0 ? safe.yMin / Screen.height : 0f;
            float top = Screen.height > 0 ? safe.yMax / Screen.height : 1f;
            Vector2 anchor;
            Vector2 pivot;
            Vector2 offset;
            ResolvePlacement(manager.Placement, left, right, bottom, top, manager.ScreenMargin, out anchor, out pivot, out offset);
            if (pivot.y >= 1f) offset.y -= topInset;
            notificationRoot.anchorMin = notificationRoot.anchorMax = anchor;
            notificationRoot.pivot = pivot;
            notificationRoot.anchoredPosition = offset;
            notificationRoot.sizeDelta = new Vector2(notificationRoot.sizeDelta.x > 0f ? notificationRoot.sizeDelta.x : 380f,
                manager.MaximumVisibleNotifications * 92f + Mathf.Max(0, manager.MaximumVisibleNotifications - 1) * manager.RowSpacing);
            VerticalLayoutGroup layout = notificationRoot.GetComponent<VerticalLayoutGroup>();
            if (layout != null)
            {
                layout.spacing = manager.RowSpacing;
                layout.childAlignment = ResolveAlignment(manager.Placement);
            }
        }

        private GameObject FirstTimeRoot => firstTimeModal != null ? firstTimeModal.gameObject : firstTimePanel;
        private Button FirstTimeCloseButton => firstTimeModal != null && firstTimeModal.confirm != null ? firstTimeModal.confirm.button : firstTimeClose;

        /// <summary>True while the first-time item modal is showing.</summary>
        public bool FirstTimeOpen => firstModalOpen;

        private void ShowFirstAcquisition(InventoryItemDefinition item, bool capturePreviousState = true)
        {
            if (item == null || FirstTimeRoot == null) return;
            if (firstTimeModal != null)
            {
                ShowFirstAcquisitionModal(item, capturePreviousState);
                return;
            }
            GameObject previousSelection = capturePreviousState && EventSystem.current != null
                ? EventSystem.current.currentSelectedGameObject
                : null;
            if (capturePreviousState)
                stateBeforeModal = uiState != null ? uiState.CurrentState : InventoryUIScreenState.NothingOpen;
            string itemName = string.IsNullOrWhiteSpace(item.DisplayName) ? item.name : item.DisplayName;
            if (firstTimeTitle != null)
                firstTimeTitle.text = InventoryLocalization.Format("inventory.notification.new_item", "NEW ITEM - {0}", itemName.ToUpperInvariant());
            if (firstTimeBody != null) firstTimeBody.text = item.Description;
            if (firstTimeIcon != null)
            {
                firstTimeIcon.sprite = item.Icon;
                firstTimeIcon.enabled = item.Icon != null;
                firstTimeIcon.preserveAspect = true;
            }
            firstTimeTimer = firstTimePanel.transform.Find("Timer")?.GetComponent<Text>();
            firstModalDuration = manager != null ? manager.DefaultDuration : 4f;
            firstModalRemaining = firstModalDuration;
            UpdateFirstTimeTimer();
            uiState?.ForceState(InventoryUIScreenState.Modal);
            firstTimePanel.SetActive(true);
            firstModalOpen = true;
            if (capturePreviousState) focusController?.PushContext(firstTimePanel, firstTimeClose, previousSelection);
            else focusController?.FocusInto(firstTimePanel);
            manager?.RaiseFirstItemOpened();
            onFirstItemOpened.Invoke();
            StartEnter(firstTimePanel.GetComponent<RectTransform>(), false);
        }

        private void ShowFirstAcquisitionModal(InventoryItemDefinition item, bool capturePreviousState)
        {
            GameObject previousSelection = capturePreviousState && EventSystem.current != null
                ? EventSystem.current.currentSelectedGameObject
                : null;
            if (capturePreviousState)
                stateBeforeModal = uiState != null ? uiState.CurrentState : InventoryUIScreenState.NothingOpen;
            string itemName = string.IsNullOrWhiteSpace(item.DisplayName) ? item.name : item.DisplayName;
            string detail = item.Description;
            if (InventoryKitSlotData.IsProtected(item))
                detail += "\n" + InventoryLocalization.Get("inventory-v3.details.protected", "Protected. It can’t be dropped, sold or deleted.");
            firstTimeModal.Show(itemName, detail);
            if (firstTimeModal.eyebrow != null)
                firstTimeModal.eyebrow.text = InventoryLocalization.Format("inventory-v3.first-time.eyebrow", "New item · {0}",
                    item.Rarity.ToString());
            if (firstTimeModalIcon != null)
            {
                firstTimeModalIcon.sprite = item.Icon;
                firstTimeModalIcon.enabled = item.Icon != null;
            }
            firstTimeTimer = firstTimeModalTimer;
            firstModalDuration = manager != null ? manager.DefaultDuration : 4f;
            firstModalRemaining = firstModalDuration;
            UpdateFirstTimeTimer();
            firstModalOpen = true;
            // Focus first, then the state: a state change re-focuses the top focus context (see the upgrade popup).
            if (capturePreviousState) focusController?.PushContext(firstTimeModal.panel.gameObject, FirstTimeCloseButton, previousSelection);
            else focusController?.FocusInto(firstTimeModal.panel.gameObject);
            uiState?.ForceState(InventoryUIScreenState.Modal);
            manager?.RaiseFirstItemOpened();
            onFirstItemOpened.Invoke();
        }

        /// <summary>Configures the production UI's toast rows, stack, and first-time modal.</summary>
        public void ConfigureKit(RectTransform root, GameObject[] rows, InventoryKitModal modal, Image modalIcon, Text modalTimer)
        {
            notificationRoot = root;
            notificationRows = rows;
            firstTimeModal = modal;
            firstTimeModalIcon = modalIcon;
            firstTimeModalTimer = modalTimer;
            firstTimePanel = null;
            firstTimeTitle = null;
            firstTimeBody = null;
            firstTimeIcon = null;
            firstTimeClose = null;
        }

        private void EnsureRuntimeRows()
        {
            runtimeRows.Clear();
            if (notificationRows != null)
                foreach (GameObject row in notificationRows) if (row != null) runtimeRows.Add(row);
            int required = manager != null ? manager.MaximumVisibleNotifications : runtimeRows.Count;
            GameObject template = runtimeRows.Count > 0 ? runtimeRows[0] : null;
            while (runtimeRows.Count < required && template != null && notificationRoot != null)
            {
                GameObject clone = Instantiate(template, notificationRoot, false);
                clone.name = $"Notification {runtimeRows.Count + 1}";
                clone.SetActive(false);
                runtimeRows.Add(clone);
                generatedRows.Add(clone);
            }
            for (int i = 0; i < runtimeRows.Count; i++)
            {
                if (i >= required) runtimeRows[i].SetActive(false);
                EnsureDismissButton(runtimeRows[i]);
            }
        }

        private void EnsureDismissButton(GameObject row)
        {
            if (row == null) return;
            Transform closeTransform = row.transform.Find("Close");
            Button button = closeTransform != null ? closeTransform.GetComponent<Button>() : null;
            if (button == null && firstTimeClose != null)
            {
                GameObject close = Instantiate(firstTimeClose.gameObject, row.transform, false);
                close.name = "Close";
                button = close.GetComponent<Button>();
                RectTransform rect = close.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
                rect.anchoredPosition = new Vector2(-8f, -8f);
                rect.sizeDelta = new Vector2(22f, 22f);
                Text label = close.GetComponentInChildren<Text>(true);
                if (label != null) label.text = "×";
            }
            if (button != null) button.gameObject.SetActive(manager == null || manager.AllowManualDismiss);
        }

        private void SubscribeFeed()
        {
            InventoryNotificationFeed source = Feed;
            if (source == null) return;
            source.Changed += Refresh;
            source.Opened += HandleNotificationOpened;
            source.Closing += HandleNotificationClosing;
            source.Closed += HandleNotificationClosed;
        }

        private void UnsubscribeFeed()
        {
            InventoryNotificationFeed source = Feed;
            if (source == null) return;
            source.Changed -= Refresh;
            source.Opened -= HandleNotificationOpened;
            source.Closing -= HandleNotificationClosing;
            source.Closed -= HandleNotificationClosed;
        }

        private void Refresh()
        {
            InventoryNotificationFeed source = Feed;
            if (source == null) return;
            if (runtimeRows.Count == 0) EnsureRuntimeRows();
            IReadOnlyList<InventoryNotificationEntry> entries = source.Entries;
            int maximum = manager != null ? manager.MaximumVisibleNotifications : runtimeRows.Count;
            for (int i = 0; i < runtimeRows.Count; i++)
            {
                GameObject row = runtimeRows[i];
                InventoryNotificationEntry entry = i < entries.Count && i < maximum ? entries[i] : null;
                if (row == null) continue;
                if (entry == null)
                {
                    row.SetActive(false);
                    rowEntryIds.Remove(row);
                    continue;
                }
                bool changedEntry = !rowEntryIds.TryGetValue(row, out string previousId) || previousId != entry.Id;
                rowEntryIds[row] = entry.Id;
                row.SetActive(true);
                RenderRow(row, entry);
                BindDismiss(row, entry);
                if (changedEntry) StartEnter(row.GetComponent<RectTransform>(), true);
            }
        }

        private void RenderRow(GameObject row, InventoryNotificationEntry entry)
        {
            if (row.TryGetComponent(out InventoryKitToast toast))
            {
                Sprite kitIcon = entry.Icon != null ? entry.Icon : entry.Item != null ? entry.Item.Icon : manager?.FallbackIcon(entry);
                toast.Bind(entry.Kind, kitIcon, entry.Title, entry.DisplayBody);
                if (manager != null && manager.TryGetAccent(entry, toast.theme, out InventoryPaletteColor kitAccent)) toast.SetAccent(kitAccent);
                toast.SetRemaining(entry.RemainingSeconds, entry.Duration);
                return;
            }

            foreach (Text label in row.GetComponentsInChildren<Text>(true))
            {
                if (label.name == "Title") label.text = entry.Title;
                else if (label.name == "Body") label.text = entry.DisplayBody;
                else if (label.name == "Timer") label.text = $"{entry.RemainingSeconds:0.0}s";
            }
            InventoryNotificationKindStyle style = manager?.GetStyle(entry.Kind);
            Color accentColour = manager != null && manager.TryGetAccent(entry, null, out InventoryPaletteColor custom) ? custom.Color
                : style != null ? style.Accent : Color.white;
            Text status = row.transform.Find("Icon")?.GetComponent<Text>();
            if (status != null)
            {
                status.text = style?.Symbol ?? "+";
                if (style != null) status.color = accentColour;
            }
            Image accent = row.transform.Find("Accent")?.GetComponent<Image>();
            if (accent != null && style != null) accent.color = accentColour;
            Image icon = (row.transform.Find("Item Icon") ?? row.transform.Find("Icon"))?.GetComponent<Image>();
            if (icon != null)
            {
                Sprite sprite = entry.Icon != null ? entry.Icon : entry.Item != null ? entry.Item.Icon : manager?.FallbackIcon(entry);
                icon.sprite = sprite;
                icon.enabled = sprite != null;
                icon.preserveAspect = true;
            }
        }

        private void RefreshTimers()
        {
            InventoryNotificationFeed source = Feed;
            if (source == null) return;
            IReadOnlyList<InventoryNotificationEntry> entries = source.Entries;
            for (int i = 0; i < runtimeRows.Count && i < entries.Count; i++)
            {
                if (runtimeRows[i] != null && runtimeRows[i].TryGetComponent(out InventoryKitToast toast))
                {
                    toast.SetRemaining(entries[i].RemainingSeconds, entries[i].Duration);
                    continue;
                }
                Text timer = runtimeRows[i]?.transform.Find("Timer")?.GetComponent<Text>();
                if (timer != null) timer.text = $"{entries[i].RemainingSeconds:0.0}s";
            }
        }

        private void BindDismiss(GameObject row, InventoryNotificationEntry entry)
        {
            Button button = row.transform.Find("Close")?.GetComponent<Button>();
            if (button == null) return;
            if (dismissBindings.TryGetValue(button, out UnityAction previous)) button.onClick.RemoveListener(previous);
            string id = entry.Id;
            UnityAction action = () => manager?.Dismiss(id);
            dismissBindings[button] = action;
            button.onClick.AddListener(action);
            button.gameObject.SetActive(manager == null || manager.AllowManualDismiss);
        }

        // Runs (at most) one enter animation per target. A row is a reused slot, so when notifications arrive in
        // quick succession the same RectTransform can be re-entered while its previous animation is still mid-slide;
        // starting a second coroutine then captured that mid-slide position as the "end" and stranded the row
        // off-screen. Stopping the running one first — and rebuilding the layout before capturing the end — keeps
        // every row settling at its real slot.
        private void StartEnter(RectTransform target, bool layoutManaged)
        {
            if (target == null) return;
            if (enterRoutines.TryGetValue(target, out Coroutine running) && running != null) StopCoroutine(running);
            enterRoutines[target] = StartCoroutine(AnimateEnter(target, layoutManaged));
        }

        private IEnumerator AnimateEnter(RectTransform target, bool layoutManaged)
        {
            if (target == null) yield break;
            // Settle the vertical layout first so the captured end is the row's true stacked slot, never a
            // half-finished slide position left by a previous animation or a concurrent reflow.
            if (layoutManaged && notificationRoot != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(notificationRoot);
            CanvasGroup group = target.GetComponent<CanvasGroup>();
            if (group == null) group = target.gameObject.AddComponent<CanvasGroup>();
            Vector2 end = target.anchoredPosition;
            InventoryNotificationEnterAnimation animation = manager != null ? manager.EnterAnimation : InventoryNotificationEnterAnimation.Fade;
            Vector2 start = end + GetFlyOffset(animation, manager != null ? manager.FlyDistance : 220f);
            float duration = manager != null ? manager.EnterDuration : 0.25f;
            group.alpha = animation == InventoryNotificationEnterAnimation.None ? 1f : 0f;
            if (start != end) target.anchoredPosition = start;
            if (duration <= 0f || animation == InventoryNotificationEnterAnimation.None || InventoryMotion.Reduced())
            {
                group.alpha = 1f;
                target.anchoredPosition = end;
                yield break;
            }
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                group.alpha = t;
                if (start != end) target.anchoredPosition = Vector2.LerpUnclamped(start, end, t);
                yield return null;
            }
            group.alpha = 1f;
            target.anchoredPosition = end;
        }

        private IEnumerator AnimateExit(RectTransform target)
        {
            if (target == null || manager == null || manager.ExitAnimation == InventoryNotificationExitAnimation.None) yield break;
            CanvasGroup group = target.GetComponent<CanvasGroup>();
            if (group == null) group = target.gameObject.AddComponent<CanvasGroup>();
            float duration = manager.ExitDuration;
            if (duration <= 0f || InventoryMotion.Reduced())
            {
                group.alpha = 0f;
                yield break;
            }
            float elapsed = 0f;
            float start = group.alpha;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(start, 0f, elapsed / duration);
                yield return null;
            }
            group.alpha = 0f;
        }

        private void HandleNotificationOpened(InventoryNotificationEntry entry) => onNotificationOpened.Invoke();

        private void HandleNotificationClosing(InventoryNotificationEntry entry)
        {
            GameObject row = FindRow(entry.Id);
            if (row != null) StartCoroutine(AnimateExit(row.GetComponent<RectTransform>()));
        }

        private void HandleNotificationClosed(InventoryNotificationEntry entry) => onNotificationClosed.Invoke();

        private GameObject FindRow(string entryId)
        {
            foreach (KeyValuePair<GameObject, string> pair in rowEntryIds)
                if (pair.Key != null && pair.Value == entryId) return pair.Key;
            return null;
        }

        private static Vector2 GetFlyOffset(InventoryNotificationEnterAnimation animation, float distance)
        {
            switch (animation)
            {
                case InventoryNotificationEnterAnimation.FlyFromLeft: return new Vector2(-distance, 0f);
                case InventoryNotificationEnterAnimation.FlyFromRight: return new Vector2(distance, 0f);
                case InventoryNotificationEnterAnimation.FlyFromTop: return new Vector2(0f, distance);
                case InventoryNotificationEnterAnimation.FlyFromBottom: return new Vector2(0f, -distance);
                default: return Vector2.zero;
            }
        }

        private static void ResolvePlacement(InventoryNotificationPlacement placement, float left, float right,
            float bottom, float top, Vector2 margin, out Vector2 anchor, out Vector2 pivot, out Vector2 offset)
        {
            bool isLeft = placement == InventoryNotificationPlacement.TopLeft || placement == InventoryNotificationPlacement.CentreLeft || placement == InventoryNotificationPlacement.BottomLeft;
            bool isRight = placement == InventoryNotificationPlacement.TopRight || placement == InventoryNotificationPlacement.CentreRight || placement == InventoryNotificationPlacement.BottomRight;
            bool isTop = placement == InventoryNotificationPlacement.TopLeft || placement == InventoryNotificationPlacement.TopCentre || placement == InventoryNotificationPlacement.TopRight;
            bool isBottom = placement == InventoryNotificationPlacement.BottomLeft || placement == InventoryNotificationPlacement.BottomCentre || placement == InventoryNotificationPlacement.BottomRight;
            float x = isLeft ? left : isRight ? right : (left + right) * 0.5f;
            // Kit toast rows are wider; the stack keeps its own width.
            float y = isBottom ? bottom : isTop ? top : (bottom + top) * 0.5f;
            anchor = new Vector2(x, y);
            pivot = new Vector2(isLeft ? 0f : isRight ? 1f : 0.5f, isBottom ? 0f : isTop ? 1f : 0.5f);
            offset = new Vector2(isLeft ? margin.x : isRight ? -margin.x : 0f, isBottom ? margin.y : isTop ? -margin.y : 0f);
        }

        private static TextAnchor ResolveAlignment(InventoryNotificationPlacement placement)
        {
            switch (placement)
            {
                case InventoryNotificationPlacement.TopLeft: return TextAnchor.UpperLeft;
                case InventoryNotificationPlacement.TopCentre: return TextAnchor.UpperCenter;
                case InventoryNotificationPlacement.TopRight: return TextAnchor.UpperRight;
                case InventoryNotificationPlacement.CentreLeft: return TextAnchor.MiddleLeft;
                case InventoryNotificationPlacement.Centre: return TextAnchor.MiddleCenter;
                case InventoryNotificationPlacement.CentreRight: return TextAnchor.MiddleRight;
                case InventoryNotificationPlacement.BottomLeft: return TextAnchor.LowerLeft;
                case InventoryNotificationPlacement.BottomCentre: return TextAnchor.LowerCenter;
                default: return TextAnchor.LowerRight;
            }
        }

        private void LoadAcquisitions()
        {
            acquiredItems.Clear();
            if (string.IsNullOrEmpty(acquisitionPath) || !File.Exists(acquisitionPath)) return;
            try
            {
                InventoryAcquisitionSaveData data = JsonUtility.FromJson<InventoryAcquisitionSaveData>(File.ReadAllText(acquisitionPath));
                if (data?.schemaVersion != 1 || data.itemIds == null) return;
                foreach (string id in data.itemIds) if (!string.IsNullOrWhiteSpace(id)) acquiredItems.Add(id);
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning($"[Inventory V3] Could not load acquired-item history: {exception.Message}", this);
            }
        }

        private void SaveAcquisitions()
        {
            if (string.IsNullOrEmpty(acquisitionPath)) return;
            var data = new InventoryAcquisitionSaveData { itemIds = new List<string>(acquiredItems) };
            AtomicJsonFile.WriteAllText(acquisitionPath, JsonUtility.ToJson(data, true));
        }

#if UNITY_EDITOR
        public void EditorConfigure(InventoryNotificationManager notificationManager,
            InventoryFeatureShowcaseController source, InventoryV3Controller playerInventory,
            RectTransform root, GameObject[] rows, GameObject modal, Text modalTitle,
            Text modalBody, Button modalClose, Image modalIcon = null)
        {
            manager = notificationManager;
            featureState = source;
            inventory = playerInventory;
            notificationRoot = root;
            notificationRows = rows;
            firstTimePanel = modal;
            firstTimeTitle = modalTitle;
            firstTimeBody = modalBody;
            firstTimeClose = modalClose;
            firstTimeIcon = modalIcon;
        }
#endif
    }
}
