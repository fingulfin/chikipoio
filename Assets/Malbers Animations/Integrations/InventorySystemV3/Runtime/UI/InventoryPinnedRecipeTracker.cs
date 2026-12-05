using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// HUD list of the recipes pinned in the workbench's recipe book, with live material counts. Gathering pulses the
    /// recipe's counts, and a tick pops once every material is in hand. Moments queue while an inventory screen is open
    /// and play when the player returns, following the QuestForge tracker's rules (<see cref="InventoryTrackerBeatQueue"/>).
    /// The tracker never takes focus or blocks the pointer. It builds its own UI under this object.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InventoryPinnedRecipeTracker : MonoBehaviour, IInventoryThemeable
    {
        [SerializeField] private InventoryWorkbench workbench;
        [Tooltip("Keeps equipped instances out of the counts, as crafting does. Optional.")]
        [SerializeField] private InventoryLoadoutController loadout;
        [SerializeField] private InventoryUIStateCoordinator uiState;
        [SerializeField] private InventoryUITheme theme;

        [Header("Layout")]
        [Tooltip("Offset from the top-right corner. Push it down to sit under another HUD, such as the QuestForge tracker.")]
        [SerializeField] private Vector2 offset = new Vector2(-32f, -32f);
        [SerializeField, Min(160f)] private float width = 340f;
        [SerializeField, Min(1)] private int maximumShown = 3;
        [Tooltip("Hide while an inventory screen is open. Moments wait and play when it closes.")]
        [SerializeField] private bool hideWhileScreenOpen = true;

        [Header("Moments")]
        [SerializeField, Min(1)] private int maxQueuedBeats = InventoryTrackerBeatQueue.DefaultCapacity;
        [Tooltip("Seconds a completed recipe holds its tick before the next moment plays.")]
        [SerializeField, Min(0f)] private float completedHoldSeconds = 1.2f;
        [Tooltip("How much the recipe grows in the completion pop. The tick grows twice as much.")]
        [InventoryShowIf(nameof(reduceMotion), false)]
        [SerializeField, Min(1f)] private float completedPopScale = 1.15f;
        [InventoryShowIf(nameof(reduceMotion), false)]
        [SerializeField, Min(0.01f)] private float markSeconds = 0.25f;
        [InventoryShowIf(nameof(reduceMotion), false)]
        [SerializeField, Min(1f)] private float progressPulseScale = 1.06f;
        [InventoryShowIf(nameof(reduceMotion), false)]
        [SerializeField, Min(0.01f)] private float progressPulseSeconds = 0.2f;
        [Tooltip("Skip the pop and pulse scaling. Text, colour, and the tick still update.")]
        [SerializeField] private bool reduceMotion;

        private readonly List<Row> rows = new List<Row>();
        private readonly Dictionary<string, State> latest = new Dictionary<string, State>();
        private InventoryTrackerBeatQueue queue;
        private RectTransform panel;
        private float topInset;

        /// <summary>Extra space above the tracker, for another system's HUD in the same corner (see <see cref="InventoryHudLayout"/>).</summary>
        public float TopInset
        {
            get => topInset;
            set
            {
                topInset = Mathf.Max(0f, value);
                if (panel != null) panel.anchoredPosition = offset - new Vector2(0f, topInset);
            }
        }
        private TMP_Text eyebrow;
        private Coroutine player;
        private InventoryContainer boundInventory;
        private InventoryCurrencyLedger boundLedger;
        private InventoryRecipeBook boundBook;
        private bool built;

        /// <summary>Raised after a beat has finished playing.</summary>
        public event Action<InventoryTrackerBeat> BeatPlayed;

        public int QueuedBeats => queue != null ? queue.Count : 0;
        public bool IsPlaying => player != null;
        public bool IsVisible => panel != null && panel.gameObject.activeSelf;
        public float CompletedHoldSeconds { get => completedHoldSeconds; set => completedHoldSeconds = Mathf.Max(0f, value); }

        /// <summary>Tracked recipe IDs in display order.</summary>
        public IReadOnlyList<string> ShownRecipeIds
        {
            get
            {
                var ids = new List<string>(rows.Count);
                foreach (Row row in rows) ids.Add(row.RecipeId);
                return ids;
            }
        }

        /// <summary>The material text currently shown for a recipe (empty when it is not tracked).</summary>
        public string GetShownText(string recipeId) => Find(recipeId)?.ShownText ?? string.Empty;

        /// <summary>True when the recipe currently shows its completed tick.</summary>
        public bool IsShownReady(string recipeId) => Find(recipeId)?.ShownReady ?? false;

        public void Configure(InventoryWorkbench bench, InventoryLoadoutController loadoutController,
            InventoryUIStateCoordinator screens, InventoryUITheme value)
        {
            Unbind();
            workbench = bench;
            loadout = loadoutController;
            uiState = screens;
            theme = value;
            // Outside play mode this only stores references, so no runtime UI is saved into scenes or prefabs.
            if (isActiveAndEnabled && Application.isPlaying) Bind();
        }

        /// <summary>Material counts and completion for a recipe, as the tracker shows them.</summary>
        public static string Describe(InventoryCraftPreview preview, InventoryUITheme theme, out bool complete)
        {
            complete = preview != null;
            var text = new StringBuilder();
            if (preview == null) return string.Empty;
            string met = Hex(theme != null ? theme.GainColor : Color.green);
            string missing = Hex(theme != null ? theme.TextPrimaryColor : Color.white);
            foreach (InventoryIngredientStatus ingredient in preview.Ingredients)
            {
                bool done = ingredient.Have >= ingredient.Need;
                complete &= done;
                Line(text, ingredient.Item.DisplayName, Math.Min(ingredient.Have, ingredient.Need), ingredient.Need, done ? met : missing);
            }

            foreach (InventoryCurrencyCostStatus cost in preview.CurrencyCosts)
            {
                bool done = cost.Balance >= cost.Amount;
                complete &= done;
                Line(text, cost.Currency.DisplayName, Math.Min(cost.Balance, cost.Amount), cost.Amount, done ? met : missing);
            }

            return text.ToString();
        }

        private void OnEnable()
        {
            if (queue == null || queue.Capacity != maxQueuedBeats) queue = new InventoryTrackerBeatQueue(maxQueuedBeats);
            Bind();
        }

        // The inventory and wallet are created in their owners' Awake; bind again once everything is awake.
        private void Start() => Bind();

        private void OnDisable()
        {
            Unbind();
            if (player != null) StopCoroutine(player);
            player = null;
            foreach (Row row in rows) ClearPop(row);
        }

        private void Bind()
        {
            if (workbench == null) return;
            EnsureBuilt();
            Rebind(ref boundInventory, workbench.Inventory, value => value.Changed += Evaluate, value => value.Changed -= Evaluate);
            Rebind(ref boundLedger, workbench.Ledger, value => value.Changed += Evaluate, value => value.Changed -= Evaluate);
            Rebind(ref boundBook, workbench.RecipeBook, value => value.Changed += Evaluate, value => value.Changed -= Evaluate);
            if (uiState != null)
            {
                uiState.Changed -= HandleScreenChanged;
                uiState.Changed += HandleScreenChanged;
            }

            Evaluate();
        }

        private void Unbind()
        {
            Rebind(ref boundInventory, null, null, value => value.Changed -= Evaluate);
            Rebind(ref boundLedger, null, null, value => value.Changed -= Evaluate);
            Rebind(ref boundBook, null, null, value => value.Changed -= Evaluate);
            if (uiState != null) uiState.Changed -= HandleScreenChanged;
        }

        private static void Rebind<T>(ref T bound, T next, Action<T> subscribe, Action<T> unsubscribe) where T : class
        {
            if (ReferenceEquals(bound, next)) return;
            if (bound != null) unsubscribe(bound);
            bound = next;
            if (bound != null) subscribe?.Invoke(bound);
        }

        private void HandleScreenChanged(InventoryUIScreenState previous, InventoryUIScreenState current)
        {
            UpdateVisibility();
            StartPlaying();
        }

        /// <summary>Takes a new theme and recolours the panel and every pinned recipe, including its coloured counts.</summary>
        public void ApplyTheme(InventoryUITheme value)
        {
            theme = value;
            if (!built || panel == null) return;
            Image background = panel.GetComponent<Image>();
            if (background != null) background.color = theme != null ? WithAlpha(theme.WindowColor, 0.82f) : new Color(0f, 0f, 0f, 0.8f);
            if (eyebrow != null) eyebrow.color = theme != null ? theme.AccentColor : Color.yellow;
            if (theme == null) return;
            foreach (Row row in rows)
            {
                Transform title = row.Body.Find("Title");
                if (title != null && title.TryGetComponent(out TMP_Text titleText)) titleText.color = theme.TextPrimaryColor;
                row.Lines.color = theme.TextSecondaryColor;
                row.Status.color = theme.GainColor;
                string text = row.ShownText;
                bool complete = row.ShownReady;
                if (workbench != null && workbench.RecipeCatalog != null && workbench.RecipeCatalog.TryGet(row.RecipeId, out InventoryRecipeDefinition recipe) && recipe != null)
                {
                    // The counts carry their colours in rich text, so they are written again.
                    text = Describe(Preview(recipe), theme, out complete);
                    latest[row.RecipeId] = new State(text, complete);
                }
                Apply(row, text, complete);
            }
        }

        private bool ScreenOpen => uiState != null && uiState.BlocksGameplay;

        /// <summary>Re-reads pins and counts. Changes on tracked recipes queue beats; new pins show at once.</summary>
        public void Evaluate()
        {
            if (workbench == null || !built) return;
            List<InventoryRecipeDefinition> pinned = PinnedRecipes();
            SyncRows(pinned);
            foreach (InventoryRecipeDefinition recipe in pinned)
            {
                string text = Describe(Preview(recipe), theme, out bool complete);
                State previous = latest[recipe.RecipeId];
                if (text == previous.Text && complete == previous.Complete) continue;
                latest[recipe.RecipeId] = new State(text, complete);
                queue.Enqueue(new InventoryTrackerBeat
                {
                    Type = complete && !previous.Complete ? InventoryTrackerBeatType.Complete : InventoryTrackerBeatType.Progress,
                    Key = recipe.RecipeId,
                    Text = text
                });
            }

            UpdateVisibility();
            StartPlaying();
        }

        private List<InventoryRecipeDefinition> PinnedRecipes()
        {
            var result = new List<InventoryRecipeDefinition>();
            InventoryRecipeBook book = workbench.RecipeBook;
            InventoryRecipeCatalog catalog = workbench.RecipeCatalog;
            if (book == null || catalog == null) return result;
            foreach (string id in book.PinnedRecipeIds)
            {
                if (catalog.TryGet(id, out InventoryRecipeDefinition recipe) && recipe != null) result.Add(recipe);
            }

            result.Sort((a, b) => string.CompareOrdinal(Title(a), Title(b)));
            if (result.Count > maximumShown) result.RemoveRange(maximumShown, result.Count - maximumShown);
            return result;
        }

        private InventoryCraftPreview Preview(InventoryRecipeDefinition recipe)
        {
            EquipmentLoadout equipment = loadout != null ? loadout.Equipment : null;
            Predicate<string> reserved = equipment != null ? equipment.IsInstanceEquipped : (Predicate<string>)null;
            return workbench.Crafting.Preview(workbench.CreateRequest(recipe, 1, isInstanceReserved: reserved));
        }

        private void SyncRows(List<InventoryRecipeDefinition> pinned)
        {
            for (int i = rows.Count - 1; i >= 0; i--)
            {
                if (pinned.Exists(recipe => recipe.RecipeId == rows[i].RecipeId)) continue;
                queue.RemoveKey(rows[i].RecipeId);
                latest.Remove(rows[i].RecipeId);
                Destroy(rows[i].Root);
                rows.RemoveAt(i);
            }

            for (int i = 0; i < pinned.Count; i++)
            {
                InventoryRecipeDefinition recipe = pinned[i];
                Row row = Find(recipe.RecipeId);
                if (row == null)
                {
                    // A new pin shows its current state at once; only later changes are moments.
                    string text = Describe(Preview(recipe), theme, out bool complete);
                    row = CreateRow(recipe);
                    rows.Add(row);
                    latest[recipe.RecipeId] = new State(text, complete);
                    Apply(row, text, complete);
                }

                row.Root.transform.SetSiblingIndex(i + 1);
            }

            rows.Sort((a, b) => a.Root.transform.GetSiblingIndex().CompareTo(b.Root.transform.GetSiblingIndex()));
        }

        private void UpdateVisibility()
        {
            if (panel == null) return;
            panel.gameObject.SetActive(rows.Count > 0 && !(hideWhileScreenOpen && ScreenOpen));
        }

        private void StartPlaying()
        {
            if (player == null && queue != null && queue.Count > 0 && isActiveAndEnabled) player = StartCoroutine(PlayBeats());
        }

        private IEnumerator PlayBeats()
        {
            while (true)
            {
                while (hideWhileScreenOpen && ScreenOpen) yield return null;
                if (!queue.TryDequeue(out InventoryTrackerBeat beat)) break;
                Row row = Find(beat.Key);
                if (row == null) continue;
                if (beat.Type == InventoryTrackerBeatType.Complete) yield return PlayComplete(row, beat);
                else yield return PlayProgress(row, beat);
                BeatPlayed?.Invoke(beat);
            }

            player = null;
        }

        private IEnumerator PlayComplete(Row row, InventoryTrackerBeat beat)
        {
            Apply(row, beat.Text, true);
            if (!reduceMotion) yield return Pop(row, completedPopScale, completedPopScale + (completedPopScale - 1f), markSeconds);
            float held = 0f;
            while (held < completedHoldSeconds)
            {
                held += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private IEnumerator PlayProgress(Row row, InventoryTrackerBeat beat)
        {
            bool complete = latest.TryGetValue(beat.Key, out State state) && state.Complete && state.Text == beat.Text;
            Apply(row, beat.Text, complete);
            if (!reduceMotion) yield return Pop(row, progressPulseScale, 1f, progressPulseSeconds);
        }

        private IEnumerator Pop(Row row, float rowScale, float tickScale, float seconds)
        {
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / seconds);
                row.Body.localScale = Vector3.one * Punch(t, rowScale);
                row.Tick.rectTransform.localScale = Vector3.one * Punch(t, tickScale);
                yield return null;
            }

            ClearPop(row);
        }

        // Rises to the peak at the midpoint and settles back to 1.
        private static float Punch(float t, float peak) => 1f + (peak - 1f) * Mathf.Sin(t * Mathf.PI);

        private static void ClearPop(Row row)
        {
            if (row?.Body == null) return;
            row.Body.localScale = Vector3.one;
            row.Tick.rectTransform.localScale = Vector3.one;
        }

        private void Apply(Row row, string text, bool complete)
        {
            row.ShownText = text;
            row.ShownReady = complete;
            row.Lines.text = text;
            row.Status.gameObject.SetActive(complete);
            if (theme != null)
            {
                row.Tick.sprite = complete ? theme.DiamondCheck : theme.DiamondOutline;
                row.Tick.color = complete ? theme.GainColor : theme.TextSecondaryColor;
            }
        }

        private Row Find(string recipeId) => rows.Find(row => row.RecipeId == recipeId);

        private static string Title(InventoryRecipeDefinition recipe)
        {
            if (!string.IsNullOrWhiteSpace(recipe.DisplayName)) return recipe.DisplayName;
            return recipe.Output != null ? recipe.Output.DisplayName : recipe.name;
        }

        private static void Line(StringBuilder text, string name, long have, long need, string color)
        {
            if (text.Length > 0) text.Append('\n');
            text.Append(name).Append("  <color=#").Append(color).Append('>').Append(have).Append(" / ").Append(need).Append("</color>");
        }

        private static string Hex(Color color) => ColorUtility.ToHtmlStringRGB(color);

        // ─── UI ─────────────────────────────────────────────────────────────────────────────────────────────────

        private void EnsureBuilt()
        {
            if (built) return;
            built = true;
            var go = new GameObject("Pinned Recipes", typeof(RectTransform), typeof(Image), typeof(CanvasGroup),
                typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            go.layer = gameObject.layer;
            panel = (RectTransform)go.transform;
            panel.SetParent(transform, false);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1f, 1f);
            panel.anchoredPosition = offset - new Vector2(0f, topInset);
            panel.sizeDelta = new Vector2(width, 0f);

            var group = go.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            var background = go.GetComponent<Image>();
            background.raycastTarget = false;
            background.color = theme != null ? WithAlpha(theme.WindowColor, 0.82f) : new Color(0f, 0f, 0f, 0.8f);
            var layout = go.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(18, 18, 14, 16);
            layout.spacing = 12f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            go.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            eyebrow = Text("Eyebrow", panel, theme != null ? theme.TypeScale.caption : 14f, FontStyles.Bold);
            eyebrow.text = "PINNED RECIPES";
            eyebrow.characterSpacing = 18f;
            eyebrow.color = theme != null ? theme.AccentColor : Color.yellow;
            panel.gameObject.SetActive(false);
        }

        private Row CreateRow(InventoryRecipeDefinition recipe)
        {
            var root = new GameObject("Recipe " + recipe.RecipeId, typeof(RectTransform), typeof(HorizontalLayoutGroup));
            root.layer = gameObject.layer;
            root.transform.SetParent(panel, false);
            var layout = root.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            var tickObject = new GameObject("Tick", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            tickObject.transform.SetParent(root.transform, false);
            var tickLayout = tickObject.GetComponent<LayoutElement>();
            tickLayout.minWidth = tickLayout.preferredWidth = 18f;
            tickLayout.minHeight = tickLayout.preferredHeight = 18f;
            var tick = tickObject.GetComponent<Image>();
            tick.raycastTarget = false;
            tick.preserveAspect = true;

            var body = new GameObject("Body", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            body.transform.SetParent(root.transform, false);
            body.GetComponent<LayoutElement>().flexibleWidth = 1f;
            var bodyLayout = body.GetComponent<VerticalLayoutGroup>();
            bodyLayout.spacing = 2f;
            bodyLayout.childControlWidth = bodyLayout.childControlHeight = true;
            bodyLayout.childForceExpandWidth = true;
            bodyLayout.childForceExpandHeight = false;
            var bodyRect = (RectTransform)body.transform;
            bodyRect.pivot = new Vector2(0f, 0.5f);

            float row = theme != null ? theme.TypeScale.row : 22f;
            float caption = theme != null ? theme.TypeScale.caption : 15f;
            TMP_Text title = Text("Title", bodyRect, row, FontStyles.Bold);
            title.text = Title(recipe);
            title.color = theme != null ? theme.TextPrimaryColor : Color.white;
            TMP_Text lines = Text("Materials", bodyRect, caption, FontStyles.Normal);
            lines.color = theme != null ? theme.TextSecondaryColor : Color.gray;
            TMP_Text status = Text("Status", bodyRect, caption, FontStyles.Bold);
            status.text = "Ready to craft";
            status.color = theme != null ? theme.GainColor : Color.green;
            return new Row(recipe.RecipeId, root, bodyRect, tick, lines, status);
        }

        private TMP_Text Text(string name, Transform parent, float size, FontStyles style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
            text.raycastTarget = false;
            text.fontSize = size;
            text.fontStyle = style;
            text.richText = true;
            text.textWrappingMode = TextWrappingModes.Normal;
            if (theme != null && theme.FontAsset != null) text.font = theme.FontAsset;
            return text;
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        private readonly struct State
        {
            public State(string text, bool complete)
            {
                Text = text;
                Complete = complete;
            }

            public string Text { get; }
            public bool Complete { get; }
        }

        private sealed class Row
        {
            public Row(string recipeId, GameObject root, RectTransform body, Image tick, TMP_Text lines, TMP_Text status)
            {
                RecipeId = recipeId;
                Root = root;
                Body = body;
                Tick = tick;
                Lines = lines;
                Status = status;
            }

            public string RecipeId { get; }
            public GameObject Root { get; }
            public RectTransform Body { get; }
            public Image Tick { get; }
            public TMP_Text Lines { get; }
            public TMP_Text Status { get; }
            public string ShownText { get; set; }
            public bool ShownReady { get; set; }
        }
    }
}
