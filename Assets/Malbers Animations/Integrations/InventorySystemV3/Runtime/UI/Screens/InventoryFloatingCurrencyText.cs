using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Optional HUD effect: "+25 Gold" rises from a currency pickup where it was collected, then fades. The toast and the
    /// wallet chip still report the gain; this only shows where it came from. Uses a small pool and never takes input.
    /// </summary>
    [InventoryDescription("Floats the money gained or spent above the world")]
    [DisallowMultipleComponent]
    public sealed class InventoryFloatingCurrencyText : MonoBehaviour, IInventoryThemeable
    {
        [SerializeField] private Camera worldCamera;
        [SerializeField] private InventoryUITheme theme;
        [SerializeField] private Vector3 worldOffset = new Vector3(0f, 1.2f, 0f);
        [SerializeField, Min(0.2f)] private float lifetime = 1.4f;
        [SerializeField, Min(0f)] private float rise = 70f;
        [SerializeField, Min(1)] private int poolSize = 6;
        [SerializeField, Min(8f)] private float fontSize = 30f;

        private sealed class Entry
        {
            public TMP_Text Text;
            public Vector3 World;
            public float Age;
        }

        private readonly List<Entry> entries = new List<Entry>();
        private readonly List<Entry> live = new List<Entry>();

        /// <summary>Texts currently rising.</summary>
        public int ActiveCount => live.Count;

        /// <summary>The text of the most recent gain, for tests and accessibility.</summary>
        public string LastText { get; private set; } = string.Empty;

        public void Configure(InventoryUITheme uiTheme, Camera camera = null)
        {
            theme = uiTheme;
            worldCamera = camera;
        }

        /// <summary>Takes a new theme; later drawing uses it.</summary>
        public void ApplyTheme(InventoryUITheme value) => theme = value;

        private void OnEnable() => InventoryCurrencyPickup.AnyCollected += HandleCollected;

        private void OnDisable()
        {
            InventoryCurrencyPickup.AnyCollected -= HandleCollected;
            foreach (Entry entry in live) entry.Text.gameObject.SetActive(false);
            live.Clear();
        }

        private void HandleCollected(InventoryCurrencyPickup pickup)
        {
            if (pickup == null || pickup.Currency == null) return;
            Show(pickup.transform.position, pickup.Currency, pickup.Amount);
        }

        /// <summary>Shows a gain rising from <paramref name="world"/>.</summary>
        public void Show(Vector3 world, InventoryCurrencyDefinition currency, long amount)
        {
            Entry entry = Acquire();
            if (entry == null) return;
            string name = currency != null ? currency.DisplayName : string.Empty;
            LastText = InventoryLocalization.Format("inventory-v3.hud.currency-gain", "+{0:N0} {1}", amount, name);
            entry.Text.text = LastText;
            entry.World = world + worldOffset;
            entry.Age = 0f;
            entry.Text.gameObject.SetActive(true);
            live.Add(entry);
            Place(entry);
        }

        private Entry Acquire()
        {
            foreach (Entry entry in entries)
                if (!live.Contains(entry)) return entry;
            if (entries.Count >= poolSize)
            {
                // Reuse the oldest.
                Entry oldest = live[0];
                live.RemoveAt(0);
                return oldest;
            }
            TMP_Text text = InventoryUIKit.Text(transform, "Gain " + entries.Count, fontSize, InventoryUIKitPalette.Accent(theme), theme,
                TextAlignmentOptions.Center, true);
            ((RectTransform)text.transform).sizeDelta = new Vector2(360f, fontSize * 1.4f);
            text.gameObject.SetActive(false);
            var created = new Entry { Text = text };
            entries.Add(created);
            return created;
        }

        private void LateUpdate()
        {
            if (live.Count == 0) return;
            float delta = Time.unscaledDeltaTime;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                Entry entry = live[i];
                entry.Age += delta;
                if (entry.Age >= lifetime)
                {
                    entry.Text.gameObject.SetActive(false);
                    live.RemoveAt(i);
                    continue;
                }
                Place(entry);
            }
        }

        private void Place(Entry entry)
        {
            Camera cam = worldCamera != null ? worldCamera : Camera.main;
            float t = Mathf.Clamp01(entry.Age / lifetime);
            bool reduced = InventoryMotion.Reduced(theme);
            if (cam != null)
            {
                Vector3 screen = cam.WorldToScreenPoint(entry.World);
                bool visible = screen.z > 0f;
                entry.Text.enabled = visible;
                float lift = reduced ? 0f : rise * t;
                entry.Text.rectTransform.position = new Vector3(screen.x, screen.y + lift, 0f);
            }
            Color color = entry.Text.color;
            // Holds, then fades over the last third; reduced motion keeps it still and just ends it.
            color.a = reduced ? 1f : t < 0.66f ? 1f : Mathf.InverseLerp(1f, 0.66f, t);
            entry.Text.color = color;
        }
    }
}
