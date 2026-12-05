using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryNotificationPlacement
    {
        TopLeft,
        TopCentre,
        TopRight,
        CentreLeft,
        Centre,
        CentreRight,
        BottomLeft,
        BottomCentre,
        BottomRight
    }

    public enum InventoryNotificationEnterAnimation
    {
        None,
        Fade,
        FlyFromLeft,
        FlyFromRight,
        FlyFromTop,
        FlyFromBottom
    }

    public enum InventoryNotificationExitAnimation
    {
        None,
        Fade
    }

    public enum InventoryFirstAcquisitionPolicy
    {
        Queue,
        ReplaceCurrent,
        IgnoreWhileOpen
    }

    [Serializable]
    public sealed class InventoryNotificationKindStyle
    {
        [SerializeField] private string symbol = "+";
        [Tooltip("The accent colour. Toasts drawn by the production UI use the theme's colour for this kind unless " +
                 "Override Theme Colour is on.")]
        [InventoryShowIf(nameof(overrideThemeColour))]
        [SerializeField] private Color accent = new Color(0.12f, 0.72f, 0.61f, 1f);
        [Tooltip("Use Accent instead of the theme's colour for this kind.")]
        [SerializeField] private bool overrideThemeColour;
        [SerializeField] private Sprite fallbackIcon;
        [SerializeField] private AudioClip sound;

        public string Symbol => string.IsNullOrEmpty(symbol) ? "+" : symbol;
        public Color Accent => accent;
        public bool OverridesThemeColour => overrideThemeColour;
        public void SetOverride(bool value, Color colour) { overrideThemeColour = value; accent = colour; }
        public Sprite FallbackIcon => fallbackIcon;
        public AudioClip Sound => sound;

        public InventoryNotificationKindStyle() { }
        public InventoryNotificationKindStyle(string value, Color color)
        {
            symbol = value;
            accent = color;
        }
    }

    [Serializable]
    public sealed class InventoryNotificationIdEvent : UnityEvent<string> { }

    [DefaultExecutionOrder(-200)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(InventoryNotificationPresenter))]
    [AddComponentMenu("Malbers Animations/Inventory V3/Inventory Notification Manager")]
    public sealed class InventoryNotificationManager : MonoBehaviour
    {
        [Header("System")]
        [Tooltip("Master switch for all regular and first-acquisition notifications published through this manager.")]
        [SerializeField] private bool notificationsEnabled = true;
        [Tooltip("Allows timed notifications in the screen-edge notification stack.")]
        [SerializeField] private bool regularNotificationsEnabled = true;
        [Tooltip("Shows the blocking item-discovery card the first time a stable item ID is acquired.")]
        [SerializeField] private bool firstAcquisitionNotificationsEnabled = true;

        [Header("Queue")]
        [Tooltip("Maximum notifications visible at once. The presenter grows its reusable row pool to match at runtime.")]
        [InventoryShowIf(nameof(regularNotificationsEnabled))]
        [SerializeField, Min(1)] private int maximumVisibleNotifications = 4;
        [Tooltip("Maximum messages waiting behind the visible stack. Set to zero to disable waiting and drop overflow immediately.")]
        [InventoryShowIf(nameof(regularNotificationsEnabled))]
        [SerializeField, Min(0)] private int maximumPendingNotifications = 32;
        [Tooltip("Chooses which pending message is discarded when the pending queue reaches its limit.")]
        [InventoryShowIf(nameof(regularNotificationsEnabled))]
        [InventoryShowIf(nameof(maximumPendingNotifications))]
        [SerializeField] private InventoryNotificationOverflowPolicy overflowPolicy = InventoryNotificationOverflowPolicy.DropOldestPending;
        [Tooltip("Combines matching messages arriving inside the coalescing window, useful for rapid item or currency pickups.")]
        [InventoryShowIf(nameof(regularNotificationsEnabled))]
        [SerializeField] private bool coalesceRepeatedNotifications = true;
        [Tooltip("Seconds during which a matching coalescing key updates the existing message instead of creating another row.")]
        [InventoryShowIf(nameof(regularNotificationsEnabled))]
        [InventoryShowIf(nameof(coalesceRepeatedNotifications))]
        [SerializeField, Min(0f)] private float coalesceWindow = 1.25f;

        [Header("Timing")]
        [Tooltip("Visible lifetime used when a notification request does not specify its own duration.")]
        [InventoryShowIf(nameof(regularNotificationsEnabled))]
        [SerializeField, Min(0.1f)] private float defaultDuration = 4f;
        [Tooltip("Keeps notifications and their animations running while gameplay time is paused.")]
        [InventoryShowIf(nameof(regularNotificationsEnabled))]
        [SerializeField] private bool useUnscaledTime = true;

        [Header("Placement")]
        [Tooltip("Screen region used by the regular notification stack. Placement is independent of animation direction.")]
        [InventoryShowIf(nameof(regularNotificationsEnabled))]
        [SerializeField] private InventoryNotificationPlacement placement = InventoryNotificationPlacement.TopRight;
        [Tooltip("Horizontal and vertical distance from the selected screen or safe-area edges.")]
        [InventoryShowIf(nameof(regularNotificationsEnabled))]
        [SerializeField] private Vector2 screenMargin = new Vector2(24f, 24f);
        [Tooltip("Vertical distance between visible notification cards.")]
        [InventoryShowIf(nameof(regularNotificationsEnabled))]
        [SerializeField, Min(0f)] private float rowSpacing = 8f;
        [Tooltip("Keeps the notification stack inside notches, rounded corners, and platform safe areas.")]
        [InventoryShowIf(nameof(regularNotificationsEnabled))]
        [SerializeField] private bool respectSafeArea = true;

        [Header("Motion")]
        [Tooltip("Animation used when a regular notification becomes visible.")]
        [InventoryShowIf(nameof(regularNotificationsEnabled))]
        [SerializeField] private InventoryNotificationEnterAnimation enterAnimation = InventoryNotificationEnterAnimation.FlyFromRight;
        [Tooltip("Animation used before a regular notification leaves the visible stack.")]
        [InventoryShowIf(nameof(regularNotificationsEnabled))]
        [SerializeField] private InventoryNotificationExitAnimation exitAnimation = InventoryNotificationExitAnimation.Fade;
        [Tooltip("Duration of the enter animation in seconds.")]
        [InventoryShowIf(nameof(regularNotificationsEnabled))]
        [SerializeField, Min(0f)] private float enterDuration = 0.25f;
        [Tooltip("Duration of the exit animation in seconds. Queue promotion waits for this transition.")]
        [InventoryShowIf(nameof(regularNotificationsEnabled))]
        [InventoryShowIf(nameof(exitAnimation), InventoryNotificationExitAnimation.None, Not = true)]
        [SerializeField, Min(0f)] private float exitDuration = 0.2f;
        [Tooltip("Pixel travel distance used by fly-in animations.")]
        [InventoryShowIf(nameof(regularNotificationsEnabled))]
        [InventoryShowIf(nameof(enterAnimation), InventoryNotificationEnterAnimation.FlyFromLeft, InventoryNotificationEnterAnimation.FlyFromRight, InventoryNotificationEnterAnimation.FlyFromTop, InventoryNotificationEnterAnimation.FlyFromBottom)]
        [InventoryShowIf(nameof(reducedMotion), false)]
        [SerializeField, Min(0f)] private float flyDistance = 220f;
        [Tooltip("Disables movement animations while retaining short fades for users who prefer reduced motion.")]
        [InventoryShowIf(nameof(regularNotificationsEnabled))]
        [SerializeField] private bool reducedMotion;

        [Header("Interaction")]
        [Tooltip("Adds an individual close action to each regular notification row.")]
        [InventoryShowIf(nameof(regularNotificationsEnabled))]
        [SerializeField] private bool allowManualDismiss = true;
        [Tooltip("Determines what happens when another new item arrives while the first-acquisition card is already open.")]
        [InventoryShowIf(nameof(firstAcquisitionNotificationsEnabled))]
        [SerializeField] private InventoryFirstAcquisitionPolicy firstAcquisitionPolicy = InventoryFirstAcquisitionPolicy.Queue;

        [Header("Automatic Inventory Messages")]
        [Tooltip("Publishes a regular item-acquired message when an InventoryV3Controller reports an addition that is not shown as a first acquisition.")]
        [SerializeField] private bool notifyWhenItemAdded = true;
        [Tooltip("Publishes a regular warning when a durable item reaches zero durability.")]
        [SerializeField] private bool notifyWhenItemBreaks = true;
        [Tooltip("Publishes a regular success message when the feature recipe book learns a recipe.")]
        [SerializeField] private bool notifyWhenRecipeLearned = true;
        [Tooltip("Tells the player when items leave the bag by selling, dropping, deleting or handing them in for a quest.")]
        [SerializeField] private bool notifyWhenItemRemoved;
        [Tooltip("Tells the player when the wallet gains or spends money (loading a save never counts).")]
        [SerializeField] private bool notifyWhenCurrencyChanges;
        [Tooltip("Shows one Quest notice listing a quest's rewards, instead of one Item Acquired notice per reward.")]
        [SerializeField] private bool notifyWhenQuestRewarded;
        [Tooltip("Tells the player when an item is equipped.")]
        [SerializeField] private bool notifyWhenEquipped;
        [Tooltip("Shows Crafted for items made at a station, instead of Item Acquired.")]
        [SerializeField] private bool notifyWhenCrafted;
        [Tooltip("Warns when the bag goes over the carry limit. A Malbers character's Malbers Encumbrance shows its own " +
                 "notice, so leave this off when you use it.")]
        [SerializeField] private bool notifyWhenOverweight;

        [Header("Categories")]
        [Tooltip("Look, sound, duration and on/off for each kind of notice (items, money, quests...). Empty: every notice " +
                 "looks like its kind (success, warning, error, information).")]
        [SerializeField] private InventoryNotificationStyles categoryStyles;

        [Header("Kind Presentation")]
        [SerializeField] private InventoryNotificationKindStyle successStyle =
            new InventoryNotificationKindStyle("+", new Color(0.12f, 0.72f, 0.61f, 1f));
        [SerializeField] private InventoryNotificationKindStyle warningStyle =
            new InventoryNotificationKindStyle("!", new Color(0.95f, 0.55f, 0.12f, 1f));
        [SerializeField] private InventoryNotificationKindStyle errorStyle =
            new InventoryNotificationKindStyle("X", new Color(0.82f, 0.24f, 0.22f, 1f));
        [SerializeField] private InventoryNotificationKindStyle informationStyle =
            new InventoryNotificationKindStyle("i", new Color(0.24f, 0.62f, 0.86f, 1f));

        [Header("Audio and Accessibility")]
        [Tooltip("Optional source used for kind-specific notification sounds. Leave empty for silent notifications.")]
        [SerializeField] private AudioSource audioSource;
        [Tooltip("Publishes notification title and body through the InventoryAccessibility announcement boundary.")]
        [SerializeField] private bool announceForAccessibility = true;

        [Header("Connections")]
        [Tooltip("Player inventory whose item-added and item-broken events can create automatic messages.")]
        [SerializeField] private InventoryV3Controller inventory;
        [Tooltip("Feature owner providing the recipe book and peripheral workflow publishers.")]
        [SerializeField] private InventoryFeatureShowcaseController featureState;
        [Tooltip("Technical view adapter. One-click setup assigns or creates it automatically.")]
        [SerializeField] private InventoryNotificationPresenter presenter;

        [Header("Events")]
        [Tooltip("Invoked once when a request is accepted. The string is the stable notification ID.")]
        [SerializeField] private InventoryNotificationIdEvent onPublished = new InventoryNotificationIdEvent();
        [Tooltip("Invoked when a message begins waiting behind the visible stack.")]
        [SerializeField] private InventoryNotificationIdEvent onQueued = new InventoryNotificationIdEvent();
        [Tooltip("Invoked once when a message becomes visible.")]
        [SerializeField] private InventoryNotificationIdEvent onOpened = new InventoryNotificationIdEvent();
        [Tooltip("Invoked when a visible message finishes closing.")]
        [SerializeField] private InventoryNotificationIdEvent onClosed = new InventoryNotificationIdEvent();
        [Tooltip("Invoked when queue overflow discards a message.")]
        [SerializeField] private InventoryNotificationIdEvent onDropped = new InventoryNotificationIdEvent();
        [SerializeField] private UnityEvent onFirstItemOpened = new UnityEvent();
        [SerializeField] private UnityEvent onFirstItemClosed = new UnityEvent();

        private InventoryNotificationFeed feed;
        private bool inventorySourceAttached;
        private bool recipeSourceAttached;
        private InventoryLoadoutController loadout;
        private InventoryCurrencyAccount wallet;
        private InventoryCurrencyLedger walletLedger;
        private readonly Dictionary<string, long> balances = new Dictionary<string, long>(StringComparer.Ordinal);
        private bool wasOverweight;

        public static InventoryNotificationManager Instance { get; private set; }
        public InventoryNotificationFeed Feed => EnsureFeed();
        public bool NotificationsEnabled => notificationsEnabled;
        public bool RegularNotificationsEnabled => notificationsEnabled && regularNotificationsEnabled;
        public bool FirstAcquisitionNotificationsEnabled => notificationsEnabled && firstAcquisitionNotificationsEnabled;
        public int MaximumVisibleNotifications => Mathf.Max(1, maximumVisibleNotifications);
        public float DefaultDuration => Mathf.Max(0.1f, defaultDuration);
        public bool UseUnscaledTime => useUnscaledTime;
        public InventoryNotificationPlacement Placement => placement;
        public Vector2 ScreenMargin => screenMargin;
        public float RowSpacing => Mathf.Max(0f, rowSpacing);
        public bool RespectSafeArea => respectSafeArea;
        public InventoryNotificationEnterAnimation EnterAnimation => reducedMotion ? InventoryNotificationEnterAnimation.Fade : enterAnimation;
        /// <summary>True when motion is reduced: other UI (a refused hotbar slot's shake) follows it too.</summary>
        public bool ReducedMotion => reducedMotion;
        public InventoryNotificationExitAnimation ExitAnimation => exitAnimation;
        public float EnterDuration => Mathf.Max(0f, enterDuration);
        public float ExitDuration => Mathf.Max(0f, exitDuration);
        public float FlyDistance => Mathf.Max(0f, flyDistance);
        public bool AllowManualDismiss => allowManualDismiss;
        public InventoryFirstAcquisitionPolicy FirstAcquisitionPolicy => firstAcquisitionPolicy;
        public InventoryNotificationStyles CategoryStyles => categoryStyles;

        public event Action<InventoryNotificationEntry> NotificationPublished;
        public event Action<InventoryNotificationEntry> NotificationOpened;
        public event Action<InventoryNotificationEntry> NotificationClosed;

        private void Awake()
        {
            if (Instance != null && Instance != this && Instance.isActiveAndEnabled)
            {
                // Two managers would both show every notice. The first one wins; this one switches itself off.
                Debug.LogWarning($"[Inventory V3] '{name}' has a second Inventory Notification Manager, so it was switched off. " +
                                 $"'{Instance.name}' shows the notifications. Keep one per scene.", this);
                enabled = false;
                return;
            }
            Instance = this;
            if (presenter == null) presenter = GetComponent<InventoryNotificationPresenter>();
            EnsureFeed();
        }

        private void OnEnable()
        {
            SubscribeFeed();
            AttachSources();
        }

        private void Start() => AttachSources();

        private void Update()
        {
            feed?.Tick(useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime);
            if (notifyWhenCurrencyChanges) AttachWallet();
        }

        private void OnDisable()
        {
            DetachSources();
            UnsubscribeFeed();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public InventoryNotificationHandle Notify(InventoryNotificationRequest request)
        {
            if (!RegularNotificationsEnabled || request == null || !isActiveAndEnabled) return default;
            InventoryNotificationCategoryStyle style = GetCategoryStyle(request.Category);
            if (style != null)
            {
                if (!style.Enabled) return default;
                if (request.Duration == null && style.Duration > 0f) request.Duration = style.Duration;
            }
            return EnsureFeed().Publish(request);
        }

        /// <summary>The style for a category, or null when none is set.</summary>
        public InventoryNotificationCategoryStyle GetCategoryStyle(InventoryNotificationCategory category) =>
            categoryStyles != null ? categoryStyles.Get(category) : null;

        /// <summary>Plays a category's sound (for popups that use a category's sound without a notification).</summary>
        public void PlayCategorySound(InventoryNotificationCategory category)
        {
            InventoryNotificationCategoryStyle style = GetCategoryStyle(category);
            if (style == null || !style.Enabled || style.Sound == null || audioSource == null) return;
            audioSource.PlayOneShot(style.Sound);
        }

        /// <summary>
        /// The accent colour for a notice when something overrides the theme's kind colour: its category style, or the
        /// kind's Override Theme Colour. False means use the theme's colour for the kind.
        /// </summary>
        public bool TryGetAccent(InventoryNotificationEntry entry, InventoryUITheme theme, out InventoryPaletteColor colour)
        {
            colour = default;
            if (entry == null) return false;
            InventoryNotificationCategoryStyle category = GetCategoryStyle(entry.Category);
            if (category != null && category.ColourSource == InventoryNotificationColourSource.ThemeRole)
            {
                colour = InventoryUIKitPalette.Role(theme, category.ThemeRole);
                return true;
            }
            if (category != null && category.ColourSource == InventoryNotificationColourSource.Custom)
            {
                colour = category.CustomColour;
                return true;
            }
            InventoryNotificationKindStyle kind = GetStyle(entry.Kind);
            if (kind != null && kind.OverridesThemeColour)
            {
                colour = kind.Accent;
                return true;
            }
            return false;
        }

        /// <summary>The icon shown when a notice has no item or icon of its own.</summary>
        public Sprite FallbackIcon(InventoryNotificationEntry entry)
        {
            Sprite icon = entry != null ? GetCategoryStyle(entry.Category)?.Icon : null;
            return icon != null ? icon : entry != null ? GetStyle(entry.Kind)?.FallbackIcon : null;
        }

        /// <summary>One Quest notice for a quest's rewards (when Notify When Quest Rewarded is on).</summary>
        public InventoryNotificationHandle NotifyQuestReward(string rewards)
        {
            if (!notifyWhenQuestRewarded || string.IsNullOrWhiteSpace(rewards)) return default;
            return Notify(new InventoryNotificationRequest(InventoryNotificationKind.Success,
                InventoryLocalization.Get("inventory-v3.notify.quest-reward", "QUEST REWARD"), rewards) { Category = InventoryNotificationCategory.Quest });
        }

        public InventoryNotificationHandle Notify(InventoryNotificationKind kind, string title, string body,
            Sprite icon = null, float? duration = null, string coalesceKey = null, int quantity = 0)
        {
            return Notify(new InventoryNotificationRequest(kind, title, body)
            {
                Icon = icon,
                Duration = duration,
                CoalesceKey = coalesceKey,
                Quantity = quantity
            });
        }

        public InventoryNotificationHandle NotifyItem(InventoryNotificationKind kind, string title,
            InventoryItemDefinition item, int quantity = 1, float? duration = null, string body = null,
            InventoryNotificationCategory category = InventoryNotificationCategory.General)
        {
            if (item == null)
                return Notify(new InventoryNotificationRequest(kind, title, body ?? string.Empty) { Duration = duration, Category = category });
            string itemName = string.IsNullOrWhiteSpace(item.DisplayName) ? item.name : item.DisplayName;
            return Notify(new InventoryNotificationRequest(kind, title, body ?? itemName)
            {
                Category = category,
                Item = item,
                Duration = duration,
                CoalesceKey = $"item:{kind}:{item.ItemId}",
                Quantity = Mathf.Max(0, quantity)
            });
        }

        public InventoryNotificationHandle OpenNotification(string title = "", string description = "",
            Sprite icon = null, InventoryNotificationKind kind = InventoryNotificationKind.Information,
            float? duration = null) => Notify(kind, title, description, icon, duration);

        public bool Dismiss(InventoryNotificationHandle handle) => feed != null && feed.Dismiss(handle);
        public bool Dismiss(string notificationId) => feed != null && feed.Dismiss(notificationId);
        public void ClearAll() => feed?.Clear();

        public InventoryNotificationKindStyle GetStyle(InventoryNotificationKind kind)
        {
            switch (kind)
            {
                case InventoryNotificationKind.Warning: return warningStyle;
                case InventoryNotificationKind.Error: return errorStyle;
                case InventoryNotificationKind.Information: return informationStyle;
                default: return successStyle;
            }
        }

        internal void RaiseFirstItemOpened() => onFirstItemOpened.Invoke();
        internal void RaiseFirstItemClosed() => onFirstItemClosed.Invoke();

        private InventoryNotificationFeed EnsureFeed()
        {
            if (feed != null) return feed;
            feed = new InventoryNotificationFeed(MaximumVisibleNotifications, Mathf.Max(0, maximumPendingNotifications),
                overflowPolicy, Mathf.Max(0.1f, defaultDuration), ExitAnimation == InventoryNotificationExitAnimation.None ? 0f : ExitDuration,
                coalesceRepeatedNotifications, Mathf.Max(0f, coalesceWindow));
            if (isActiveAndEnabled) SubscribeFeed();
            return feed;
        }

        private void SubscribeFeed()
        {
            if (feed == null) return;
            UnsubscribeFeed();
            feed.Published += HandlePublished;
            feed.Queued += HandleQueued;
            feed.Opened += HandleOpened;
            feed.Closed += HandleClosed;
            feed.Dropped += HandleDropped;
        }

        private void UnsubscribeFeed()
        {
            if (feed == null) return;
            feed.Published -= HandlePublished;
            feed.Queued -= HandleQueued;
            feed.Opened -= HandleOpened;
            feed.Closed -= HandleClosed;
            feed.Dropped -= HandleDropped;
        }

        private void AttachSources()
        {
            if (inventory == null) inventory = GetComponent<InventoryV3Controller>();
            if (featureState == null) featureState = GetComponent<InventoryFeatureShowcaseController>();
            if (presenter == null) presenter = GetComponent<InventoryNotificationPresenter>();
            if (!inventorySourceAttached && inventory != null)
            {
                inventory.ItemAdded += HandleItemAdded;
                inventory.ItemBroken += HandleItemBroken;
                inventory.ItemsChanged += HandleItemsChanged;
                loadout = inventory.GetComponent<InventoryLoadoutController>();
                if (loadout != null) loadout.OnItemEquipped.AddListener(HandleEquipped);
                wasOverweight = inventory.IsOverweight;
                inventorySourceAttached = true;
            }
            if (!recipeSourceAttached && featureState?.RecipeBook != null)
            {
                featureState.RecipeBook.Learned += HandleRecipeLearned;
                recipeSourceAttached = true;
            }
        }

        private void DetachSources()
        {
            if (inventorySourceAttached && inventory != null)
            {
                inventory.ItemAdded -= HandleItemAdded;
                inventory.ItemBroken -= HandleItemBroken;
                inventory.ItemsChanged -= HandleItemsChanged;
                if (loadout != null) loadout.OnItemEquipped.RemoveListener(HandleEquipped);
            }
            if (walletLedger != null) walletLedger.Changed -= HandleWalletChanged;
            wallet = null;
            walletLedger = null;
            if (recipeSourceAttached && featureState?.RecipeBook != null)
                featureState.RecipeBook.Learned -= HandleRecipeLearned;
            inventorySourceAttached = false;
            recipeSourceAttached = false;
        }

        private void HandleItemAdded(InventoryItemDefinition item, int quantity)
        {
            bool first = presenter != null && presenter.RegisterAcquisition(item, FirstAcquisitionNotificationsEnabled);
            if (first) return;
            InventoryChangeReason reason = InventoryChangeReasons.Current;
            if (reason == InventoryChangeReason.QuestReward && notifyWhenQuestRewarded) return; // the quest notice lists it
            if (reason == InventoryChangeReason.Use) return; // using an item shows one summary of what it gave
            if (reason == InventoryChangeReason.Craft && notifyWhenCrafted)
                NotifyItem(InventoryNotificationKind.Success, InventoryLocalization.Get("inventory-v3.notify.crafted", "CRAFTED"), item, quantity,
                    category: InventoryNotificationCategory.Crafting);
            else if (notifyWhenItemAdded)
                NotifyItem(InventoryNotificationKind.Success, InventoryLocalization.Get("inventory-v3.notify.item-acquired", "ITEM ACQUIRED"), item, quantity,
                    category: InventoryNotificationCategory.ItemAdded);
        }

        private void HandleItemsChanged(InventoryItemChange change)
        {
            if (notifyWhenItemRemoved && change.Item != null && change.Quantity < 0)
            {
                string title = RemovedTitle(change.Reason);
                if (title != null)
                    NotifyItem(InventoryNotificationKind.Information, title, change.Item, -change.Quantity, category: InventoryNotificationCategory.ItemRemoved);
            }
            if (inventory == null) return;
            bool over = inventory.IsOverweight;
            if (over && !wasOverweight && notifyWhenOverweight && change.Reason != InventoryChangeReason.Restore)
                Notify(new InventoryNotificationRequest(InventoryNotificationKind.Warning,
                    InventoryLocalization.Get("inventory-v3.weight.encumbered.title", "Over-encumbered"),
                    InventoryLocalization.Format("inventory-v3.weight.over.body", "You are carrying {0:0.#} of {1:0.#} kg.", inventory.CarryWeight, inventory.MaxCarryWeight))
                { Category = InventoryNotificationCategory.Weight, CoalesceKey = "weight:over" });
            wasOverweight = over;
        }

        private static string RemovedTitle(InventoryChangeReason reason)
        {
            switch (reason)
            {
                case InventoryChangeReason.Sell: return InventoryLocalization.Get("inventory-v3.notify.sold", "SOLD");
                case InventoryChangeReason.Drop: return InventoryLocalization.Get("inventory-v3.notify.dropped", "DROPPED");
                case InventoryChangeReason.Delete: return InventoryLocalization.Get("inventory-v3.notify.deleted", "DESTROYED");
                case InventoryChangeReason.QuestRemoval: return InventoryLocalization.Get("inventory-v3.notify.handed-in", "HANDED IN");
                default: return null; // using, crafting with, storing or moving items is not worth a notice
            }
        }

        private void HandleEquipped(InventoryItemDefinition item)
        {
            if (!notifyWhenEquipped || item == null || InventoryChangeReasons.Current == InventoryChangeReason.Restore) return;
            NotifyItem(InventoryNotificationKind.Information, InventoryLocalization.Get("inventory-v3.notify.equipped", "EQUIPPED"), item, 0,
                category: InventoryNotificationCategory.Equipment);
        }

        private void AttachWallet()
        {
            InventoryCurrencyAccount player = InventoryCurrencyAccount.Player;
            InventoryCurrencyLedger ledger = player != null ? player.Ledger : null;
            if (player == wallet && ledger == walletLedger) return;
            if (walletLedger != null) walletLedger.Changed -= HandleWalletChanged;
            wallet = player;
            walletLedger = ledger;
            if (walletLedger != null) walletLedger.Changed += HandleWalletChanged;
            CaptureBalances();
        }

        private void CaptureBalances()
        {
            balances.Clear();
            IReadOnlyDictionary<string, long> now = wallet != null ? wallet.CaptureBalances() : null;
            if (now != null) foreach (KeyValuePair<string, long> pair in now) balances[pair.Key] = pair.Value;
        }

        private void HandleWalletChanged()
        {
            var before = new Dictionary<string, long>(balances, StringComparer.Ordinal);
            CaptureBalances();
            InventoryChangeReason reason = InventoryChangeReasons.Current;
            if (!notifyWhenCurrencyChanges || reason == InventoryChangeReason.Restore) return;
            if (reason == InventoryChangeReason.QuestReward && notifyWhenQuestRewarded) return;
            if (reason == InventoryChangeReason.Use) return; // the use's summary lists money it gave or took
            foreach (InventoryCurrencyDefinition currency in wallet.Currencies)
            {
                if (currency == null) continue;
                before.TryGetValue(currency.CurrencyId, out long old);
                balances.TryGetValue(currency.CurrencyId, out long now);
                long delta = now - old;
                if (delta == 0) continue;
                bool gained = delta > 0;
                Notify(new InventoryNotificationRequest(gained ? InventoryNotificationKind.Success : InventoryNotificationKind.Information,
                    gained ? InventoryLocalization.Get("inventory-v3.notify.money-in", "MONEY RECEIVED") : InventoryLocalization.Get("inventory-v3.notify.money-out", "MONEY SPENT"),
                    currency.DisplayName)
                {
                    Category = gained ? InventoryNotificationCategory.CurrencyGained : InventoryNotificationCategory.CurrencySpent,
                    Icon = currency.Icon,
                    Quantity = (int)Math.Min(int.MaxValue, Math.Abs(delta)),
                    CoalesceKey = (gained ? "money-in:" : "money-out:") + currency.CurrencyId
                });
            }
        }

        private void HandleItemBroken(InventoryItemDefinition item)
        {
            if (notifyWhenItemBreaks) NotifyItem(InventoryNotificationKind.Warning, InventoryLocalization.Get("inventory-v3.notify.item-broken", "ITEM BROKEN"), item, 0,
                body: item != null ? InventoryLocalization.Format("inventory-v3.notify.item-broken.body", "{0} can no longer be used", item.DisplayName)
                    : InventoryLocalization.Get("inventory-v3.notify.item-broken.unknown", "A durable item broke"));
        }

        private void HandleRecipeLearned(InventoryRecipeDefinition recipe)
        {
            if (!notifyWhenRecipeLearned || recipe == null) return;
            Notify(InventoryNotificationKind.Success, InventoryLocalization.Get("inventory-v3.notify.recipe-learned", "RECIPE LEARNED"), recipe.DisplayName,
                coalesceKey: $"recipe:{recipe.RecipeId}");
        }

        private void HandlePublished(InventoryNotificationEntry entry)
        {
            onPublished.Invoke(entry.Id);
            NotificationPublished?.Invoke(entry);
        }

        private void HandleQueued(InventoryNotificationEntry entry) => onQueued.Invoke(entry.Id);

        private void HandleOpened(InventoryNotificationEntry entry)
        {
            onOpened.Invoke(entry.Id);
            NotificationOpened?.Invoke(entry);
            AudioClip sound = GetCategoryStyle(entry.Category)?.Sound;
            if (sound == null) sound = GetStyle(entry.Kind)?.Sound;
            if (audioSource != null && sound != null) audioSource.PlayOneShot(sound);
            if (announceForAccessibility)
                InventoryAccessibility.Announce("inventory.notification." + entry.Id, $"{entry.Title}. {entry.DisplayBody}");
        }

        private void HandleClosed(InventoryNotificationEntry entry)
        {
            onClosed.Invoke(entry.Id);
            NotificationClosed?.Invoke(entry);
        }

        private void HandleDropped(InventoryNotificationEntry entry) => onDropped.Invoke(entry.Id);

        private void OnValidate()
        {
            maximumVisibleNotifications = Mathf.Max(1, maximumVisibleNotifications);
            maximumPendingNotifications = Mathf.Max(0, maximumPendingNotifications);
            defaultDuration = Mathf.Max(0.1f, defaultDuration);
            coalesceWindow = Mathf.Max(0f, coalesceWindow);
            screenMargin.x = Mathf.Max(0f, screenMargin.x);
            screenMargin.y = Mathf.Max(0f, screenMargin.y);
            rowSpacing = Mathf.Max(0f, rowSpacing);
            enterDuration = Mathf.Max(0f, enterDuration);
            exitDuration = Mathf.Max(0f, exitDuration);
            flyDistance = Mathf.Max(0f, flyDistance);
            // Changed in the Inspector while playing: apply the queue settings now.
            if (Application.isPlaying && feed != null)
                feed.Configure(MaximumVisibleNotifications, maximumPendingNotifications, overflowPolicy, DefaultDuration,
                    ExitAnimation == InventoryNotificationExitAnimation.None ? 0f : ExitDuration, coalesceRepeatedNotifications, coalesceWindow);
        }

        /// <summary>Applies queue settings from code while running (the Inspector does this for you).</summary>
        public void SetQueue(int visible, int pending, float duration)
        {
            maximumVisibleNotifications = Mathf.Max(1, visible);
            maximumPendingNotifications = Mathf.Max(0, pending);
            defaultDuration = Mathf.Max(0.1f, duration);
            OnValidate();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

#if UNITY_EDITOR
        public void EditorConfigure(InventoryV3Controller playerInventory,
            InventoryFeatureShowcaseController features, InventoryNotificationPresenter view)
        {
            inventory = playerInventory;
            featureState = features;
            presenter = view;
        }

        /// <summary>One Click Setup: category styles plus the automatic notices a new game wants.</summary>
        public void EditorUseRecommendedNotices(InventoryNotificationStyles styles)
        {
            categoryStyles = styles;
            notifyWhenItemRemoved = true;
            notifyWhenCurrencyChanges = true;
            notifyWhenQuestRewarded = true;
            notifyWhenEquipped = true;
            notifyWhenCrafted = true;
        }

        public void EditorSetAutomaticNotices(bool removed, bool currency, bool quest, bool equipped, bool crafted, bool overweight)
        {
            notifyWhenItemRemoved = removed;
            notifyWhenCurrencyChanges = currency;
            notifyWhenQuestRewarded = quest;
            notifyWhenEquipped = equipped;
            notifyWhenCrafted = crafted;
            notifyWhenOverweight = overweight;
        }

        public void EditorSetCategoryStyles(InventoryNotificationStyles styles) => categoryStyles = styles;
#endif
    }
}
