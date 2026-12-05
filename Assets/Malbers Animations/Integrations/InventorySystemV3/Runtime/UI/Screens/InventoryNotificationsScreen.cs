using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Production UI (v2) notifications view (feature 9), a demo surface: the live notification feed with each entry's kind,
    /// text, and time left, and buttons that send a sample toast of each kind. Real toasts draw on the toast layer.
    /// </summary>
    [InventoryDescription("Demo list of recent notifications", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryNotificationsScreen : InventoryFeatureScreen
    {
        public const int NotificationsFeatureIndex = 9;

        [SerializeField] private RectTransform list;
        [SerializeField] private TMP_Text empty;
        [SerializeField] private List<InventoryKitButton> samples = new List<InventoryKitButton>();

        private readonly List<InventoryKitRow> rows = new List<InventoryKitRow>();

        public override int FeatureIndex => NotificationsFeatureIndex;
        public override Selectable FirstSelectable => samples.Count > 0 ? samples[0].button : null;
        public IReadOnlyList<InventoryKitRow> Rows => rows;
        public int VisibleCount { get; private set; }

        private static readonly InventoryNotificationKind[] SampleKinds =
        {
            InventoryNotificationKind.Success, InventoryNotificationKind.Information, InventoryNotificationKind.Warning, InventoryNotificationKind.Error
        };

        protected override void Awake()
        {
            base.Awake();
            for (int i = 0; i < samples.Count && i < SampleKinds.Length; i++)
            {
                InventoryNotificationKind kind = SampleKinds[i];
                samples[i].button.onClick.AddListener(() => SendSample(kind));
            }
        }

        public void SendSample(InventoryNotificationKind kind)
        {
            InventoryNotificationManager manager = features != null ? features.GetComponent<InventoryNotificationManager>() : null;
            if (manager != null) manager.Notify(kind, kind.ToString(), InventoryLocalization.Get("inventory-v3.notifications.sample", "Sample notification"));
            else features?.Notifications?.Push(kind, kind.ToString(), "Sample notification", 4f);
            Refresh();
        }

        private void Update() => Refresh();

        public override void Refresh()
        {
            InventoryNotificationFeed feed = features != null ? features.Notifications : null;
            IReadOnlyList<InventoryNotificationEntry> entries = feed != null ? feed.Entries : null;
            int count = entries != null ? entries.Count : 0;
            while (rows.Count < count)
            {
                InventoryKitRow row = InventoryUIKit.ListRow(list, theme, 76f, false, false, null, null, "notifications.row." + (rows.Count + 1), "Entry");
                // Rows are selectable with a pad (Up and Down move between them); Select dismisses the notice.
                row.button.navigation = new Navigation { mode = Navigation.Mode.Vertical };
                int index = rows.Count;
                row.button.onClick.AddListener(() => DismissRow(index));
                rows.Add(row);
            }
            VisibleCount = count;
            for (int i = 0; i < rows.Count; i++)
            {
                bool shown = i < count;
                rows[i].gameObject.SetActive(shown);
                if (!shown) continue;
                InventoryNotificationEntry entry = entries[i];
                InventoryNotificationManager manager = Manager;
                InventoryPaletteColor colour = manager != null && manager.TryGetAccent(entry, theme, out InventoryPaletteColor custom) ? custom : P.Kind(theme, entry.Kind);
                Sprite icon = entry.Icon != null ? entry.Icon : entry.Item != null ? entry.Item.Icon : manager?.FallbackIcon(entry);
                rows[i].Bind(icon, colour, entry.Title, entry.DisplayBody);
                rows[i].SetTrailing(entry.RemainingSeconds > 0f ? $"{entry.RemainingSeconds:0.0}s" : string.Empty, P.Muted(theme));
            }
            if (empty != null) empty.gameObject.SetActive(count == 0);
            KeepSelectionOnAVisibleRow(count);
        }

        private InventoryNotificationManager Manager => features != null ? features.GetComponent<InventoryNotificationManager>() : InventoryNotificationManager.Instance;

        /// <summary>Dismisses the notice shown in a row (what Select does on a row).</summary>
        public bool DismissRow(int index)
        {
            IReadOnlyList<InventoryNotificationEntry> entries = features != null ? features.Notifications?.Entries : null;
            if (entries == null || index < 0 || index >= entries.Count) return false;
            string id = entries[index].Id;
            InventoryNotificationManager manager = Manager;
            bool dismissed = manager != null ? manager.Dismiss(id) : features.Notifications.Dismiss(id);
            Refresh();
            return dismissed;
        }

        // A notice can expire while its row is selected; keep the pad's focus on something visible.
        private void KeepSelectionOnAVisibleRow(int count)
        {
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            GameObject selected = events != null ? events.currentSelectedGameObject : null;
            if (selected == null || selected.activeInHierarchy) return;
            int hidden = rows.FindIndex(row => row != null && row.gameObject == selected);
            if (hidden < 0) return;
            GameObject next = count > 0 ? rows[Mathf.Min(hidden, count - 1)].gameObject : FirstSelectable != null ? FirstSelectable.gameObject : null;
            events.SetSelectedGameObject(next);
        }

        public static InventoryNotificationsScreen Build(RectTransform layer, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Notifications", layer);
            InventoryKitWindow window = InventoryUIKit.Window(root, theme, "inventory-v3.notifications.title", "Notifications", new Vector2(1100f, 760f),
                "notifications.window");
            window.SetSubtitle(InventoryLocalization.Get("inventory-v3.notifications.subtitle", "Demo · the live feed"));
            var screen = root.gameObject.AddComponent<InventoryNotificationsScreen>();
            screen.window = window;

            RectTransform buttons = InventoryUIKit.Rect("Samples", window.body);
            InventoryUIKit.Anchor(buttons, new Vector2(0f, 1f), Vector2.one, new Vector2(34f, -76f), new Vector2(-34f, -20f));
            HorizontalLayoutGroup row = InventoryUIKit.Row(buttons.gameObject, 10f);
            row.childControlWidth = true;
            row.childForceExpandWidth = true;
            foreach (InventoryNotificationKind kind in SampleKinds)
            {
                InventoryKitButton sample = InventoryUIKit.Button(buttons, kind.ToString(), "inventory-v3.notifications.send-" + kind.ToString().ToLowerInvariant(),
                    kind.ToString(), InventoryKitButtonRole.Secondary, theme, -1f, 52f, "notifications.send." + kind.ToString().ToLowerInvariant(), 18f);
                sample.GetComponent<LayoutElement>().flexibleWidth = 1f;
                RectTransform accent = InventoryUIKit.Rect("Accent", sample.transform);
                InventoryUIKit.Anchor(accent, Vector2.zero, new Vector2(1f, 0f), new Vector2(8f, 0f), new Vector2(-8f, 3f));
                InventoryUIKit.Img(accent.gameObject, P.Kind(theme, kind));
                screen.samples.Add(sample);
            }

            RectTransform listArea = InventoryUIKit.Rect("List", window.body);
            InventoryUIKit.Anchor(listArea, Vector2.zero, Vector2.one, new Vector2(34f, 20f), new Vector2(-34f, -96f));
            ScrollRect scroll = InventoryUIKit.ScrollArea(listArea, "Scroll", theme, out RectTransform content);
            InventoryUIKit.Stretch((RectTransform)scroll.transform);
            InventoryUIKit.Column(content.gameObject, 8f);
            screen.list = content;
            screen.empty = InventoryUIKit.Label(listArea, "Empty", "inventory-v3.notifications.empty", "No notifications right now.", 22f, P.Muted(theme), theme,
                TextAlignmentOptions.Center);
            InventoryUIKit.Stretch(screen.empty.rectTransform);
            root.gameObject.SetActive(false);
            return screen;
        }
    }
}
