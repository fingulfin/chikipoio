using System.Collections.Generic;
using TMPro;
using UnityEngine;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A pooled list of label-and-value rows with rule dividers. Used for details summaries, stat breakdowns, and compare
    /// diffs. Rows are created on demand and reused.
    /// </summary>
    [InventoryDescription("Label and value list for item facts and totals", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryKitFacts : MonoBehaviour, IInventoryThemeable
    {
        public RectTransform content;
        public float rowHeight = 40f;
        public float fontSize = 19f;
        public List<TMP_Text> labels = new List<TMP_Text>();
        public List<TMP_Text> values = new List<TMP_Text>();
        public List<GameObject> rows = new List<GameObject>();
        public InventoryUITheme theme;

        private int used;
        private readonly List<object> tooltipSubjects = new List<object>();
        private readonly List<InventoryTooltipKind> tooltipKinds = new List<InventoryTooltipKind>();

        public void ApplyTheme(InventoryUITheme value) => theme = value;

        public void Begin() => used = 0;

        public void Add(string label, string value, InventoryPaletteColor? valueColor = null, bool emphasise = false)
        {
            if (used >= rows.Count) CreateRow();
            GameObject row = rows[used];
            row.SetActive(true);
            labels[used].text = label;
            InventoryUIKit.SetColor(labels[used], emphasise ? P.Text(theme) : P.Muted(theme));
            values[used].text = value;
            InventoryUIKit.SetColor(values[used], valueColor.HasValue ? valueColor.Value : P.Text(theme));
            values[used].fontStyle = emphasise ? FontStyles.Bold | FontStyles.Italic : FontStyles.Bold | FontStyles.Italic;
            while (tooltipSubjects.Count <= used) { tooltipSubjects.Add(null); tooltipKinds.Add(InventoryTooltipKind.Simple); }
            tooltipSubjects[used] = null;
            used++;
        }

        /// <summary>Gives the row just added a tooltip of <paramref name="kind"/> about <paramref name="subject"/>.</summary>
        public void SetTooltip(InventoryTooltipKind kind, object subject)
        {
            int index = used - 1;
            if (index < 0 || subject == null) return;
            tooltipSubjects[index] = subject;
            tooltipKinds[index] = kind;
            InventoryTooltipTrigger trigger = rows[index].GetComponent<InventoryTooltipTrigger>();
            if (trigger == null) trigger = InventoryTooltipTrigger.Attach(rows[index], kind, () => index < used ? tooltipSubjects[index] : null);
            else if (trigger.Kind != kind) trigger.Configure(kind, () => index < used ? tooltipSubjects[index] : null);
            else trigger.Refresh();
        }

        public void End()
        {
            for (int i = used; i < rows.Count; i++) rows[i].SetActive(false);
        }

        public int Count => used;

        private void CreateRow()
        {
            RectTransform row = InventoryUIKit.Rect("Fact", content != null ? content : (RectTransform)transform);
            InventoryUIKit.Fixed(row.gameObject, -1f, rowHeight);
            InventoryUIKit.Rule(row, theme, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1f));
            TMP_Text label = InventoryUIKit.Text(row, "Label", fontSize, P.Muted(theme), theme);
            InventoryUIKit.Anchor(label.rectTransform, Vector2.zero, new Vector2(0.55f, 1f), Vector2.zero, Vector2.zero);
            TMP_Text value = InventoryUIKit.Text(row, "Value", fontSize, P.Text(theme), theme, TextAlignmentOptions.MidlineRight, true);
            InventoryUIKit.Anchor(value.rectTransform, new Vector2(0.3f, 0f), Vector2.one, Vector2.zero, Vector2.zero);
            value.richText = true;
            rows.Add(row.gameObject);
            labels.Add(label);
            values.Add(value);
        }
    }
}
