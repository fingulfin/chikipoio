using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// HUD summary of timed crafting: one line per station with queued work, showing the order in progress and its time
    /// left, or how many finished items wait in the tray. It shows only while some queue has work, hides while an
    /// inventory screen is open, and never takes focus or blocks the pointer. It builds its own UI under this object.
    /// </summary>
    [InventoryDescription("HUD widget for the crafting queue")]
    [DisallowMultipleComponent]
    public sealed class InventoryStationQueueWidget : MonoBehaviour, IInventoryThemeable
    {
        [SerializeField] private InventoryWorkbench workbench;
        [SerializeField] private InventoryUIStateCoordinator uiState;
        [SerializeField] private InventoryUITheme theme;
        [Tooltip("Offset from the top-left corner.")]
        [SerializeField] private Vector2 offset = new Vector2(32f, -32f);
        [SerializeField, Min(160f)] private float width = 320f;
        [SerializeField] private bool hideWhileScreenOpen = true;
        [SerializeField, Min(0.05f)] private float refreshSeconds = 0.25f;

        private readonly List<Line> lines = new List<Line>();
        private readonly Dictionary<string, InventoryCraftingStation> stations = new Dictionary<string, InventoryCraftingStation>();
        private RectTransform panel;
        private float nextRefresh;

        public bool IsVisible => panel != null && panel.gameObject.activeSelf;
        public int ShownLineCount => lines.Count(line => line.Root.activeSelf);

        /// <summary>The text of a shown line (title and status), for tests and tooling.</summary>
        public string GetLineText(int index) =>
            index >= 0 && index < lines.Count && lines[index].Root.activeSelf ? lines[index].Title.text + " — " + lines[index].Status.text : string.Empty;

        public void Configure(InventoryWorkbench bench, InventoryUIStateCoordinator screens, InventoryUITheme value)
        {
            workbench = bench;
            uiState = screens;
            theme = value;
        }

        /// <summary>Takes a new theme. The panel is built at runtime from the theme, so it is rebuilt.</summary>
        public void ApplyTheme(InventoryUITheme value)
        {
            theme = value;
            if (panel == null) return;
            if (Application.isPlaying) Destroy(panel.gameObject);
            else DestroyImmediate(panel.gameObject);
            panel = null;
            lines.Clear();
            Refresh();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + refreshSeconds;
            Refresh();
        }

        /// <summary>Redraws from the workbench's queues now.</summary>
        public void Refresh()
        {
            if (workbench == null) return;
            bool screenOpen = hideWhileScreenOpen && uiState != null && uiState.BlocksGameplay;
            List<InventoryCraftQueue> busy = workbench.Queues.Where(queue => queue.HasWork)
                .OrderBy(queue => queue.StationId, System.StringComparer.Ordinal).ToList();
            if (busy.Count == 0 && panel == null) return;
            EnsureBuilt();
            panel.gameObject.SetActive(busy.Count > 0 && !screenOpen);
            for (int i = 0; i < busy.Count; i++)
            {
                InventoryCraftQueue queue = busy[i];
                Line line = i < lines.Count ? lines[i] : CreateLine();
                line.Root.SetActive(true);
                line.Title.text = StationName(queue.StationId);
                InventoryCraftJob job = queue.Jobs.Count > 0 ? queue.Jobs[0] : null;
                int tray = queue.TrayItemCount;
                if (job == null)
                {
                    line.Status.text = $"{tray} ready to collect";
                    line.Status.color = Gain;
                    line.Fill.anchorMax = new Vector2(1f, 1f);
                }
                else
                {
                    string ready = tray > 0 ? $" · {tray} ready" : string.Empty;
                    line.Status.text = queue.IsPaused
                        ? $"{job.Recipe.DisplayName} · tray full"
                        : $"{job.Recipe.DisplayName} {job.UnitsDone + 1}/{job.UnitsTotal} · {InventoryStationWindowController.Clock(job.SecondsRemaining)}{ready}";
                    line.Status.color = queue.IsPaused ? Loss : Muted;
                    line.Fill.anchorMax = new Vector2(job.UnitFraction, 1f);
                }
            }

            for (int i = busy.Count; i < lines.Count; i++) lines[i].Root.SetActive(false);
        }

        private string StationName(string stationId)
        {
            if (!stations.TryGetValue(stationId, out InventoryCraftingStation station) || station == null)
            {
                station = FindObjectsByType<InventoryCraftingStation>(FindObjectsInactive.Include)
                    .FirstOrDefault(value => value.StationId == stationId);
                if (station != null) stations[stationId] = station;
            }

            return station != null ? station.DisplayName : "Station";
        }

        private Color Muted => theme != null ? theme.TextSecondaryColor : Color.gray;
        private Color Gain => theme != null ? theme.GainColor : Color.green;
        private Color Loss => theme != null ? theme.LossColor : Color.red;

        private void EnsureBuilt()
        {
            if (panel != null) return;
            var go = new GameObject("Crafting Queues", typeof(RectTransform), typeof(Image), typeof(CanvasGroup),
                typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            go.layer = gameObject.layer;
            panel = (RectTransform)go.transform;
            panel.SetParent(transform, false);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0f, 1f);
            panel.anchoredPosition = offset;
            panel.sizeDelta = new Vector2(width, 0f);
            var group = go.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            var background = go.GetComponent<Image>();
            background.raycastTarget = false;
            Color window = theme != null ? theme.WindowColor : Color.black;
            background.color = new Color(window.r, window.g, window.b, 0.82f);
            var layout = go.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 12, 14);
            layout.spacing = 10f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            go.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            TMP_Text eyebrow = Text("Eyebrow", panel, theme != null ? theme.TypeScale.caption : 14f, FontStyles.Bold);
            eyebrow.text = "CRAFTING";
            eyebrow.characterSpacing = 18f;
            eyebrow.color = theme != null ? theme.AccentColor : Color.yellow;
        }

        private Line CreateLine()
        {
            var root = new GameObject("Station", typeof(RectTransform), typeof(VerticalLayoutGroup));
            root.layer = gameObject.layer;
            root.transform.SetParent(panel, false);
            var layout = root.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 3f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            TMP_Text title = Text("Title", root.transform, theme != null ? theme.TypeScale.row * 0.85f : 19f, FontStyles.Bold);
            title.color = theme != null ? theme.TextPrimaryColor : Color.white;
            TMP_Text status = Text("Status", root.transform, theme != null ? theme.TypeScale.caption : 14f, FontStyles.Normal);

            var track = new GameObject("Track", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            track.transform.SetParent(root.transform, false);
            track.GetComponent<LayoutElement>().preferredHeight = 4f;
            Image trackImage = track.GetComponent<Image>();
            trackImage.raycastTarget = false;
            trackImage.color = theme != null ? theme.RuleColor : new Color(1f, 1f, 1f, 0.12f);
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            var fillRect = (RectTransform)fill.transform;
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
            Image fillImage = fill.GetComponent<Image>();
            fillImage.raycastTarget = false;
            fillImage.color = theme != null ? theme.AccentColor : Color.yellow;

            var line = new Line(root, title, status, fillRect);
            lines.Add(line);
            return line;
        }

        private TMP_Text Text(string name, Transform parent, float size, FontStyles style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
            text.raycastTarget = false;
            text.fontSize = size;
            text.fontStyle = style;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            if (theme != null && theme.FontAsset != null) text.font = theme.FontAsset;
            return text;
        }

        private sealed class Line
        {
            public Line(GameObject root, TMP_Text title, TMP_Text status, RectTransform fill)
            {
                Root = root;
                Title = title;
                Status = status;
                Fill = fill;
            }

            public GameObject Root { get; }
            public TMP_Text Title { get; }
            public TMP_Text Status { get; }
            public RectTransform Fill { get; }
        }
    }
}
