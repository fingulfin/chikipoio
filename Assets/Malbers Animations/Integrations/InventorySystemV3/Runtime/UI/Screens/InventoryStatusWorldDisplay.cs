using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Shows status effects over the targets that have them: a row of diamond chips above each one, nearest first, within
    /// range and on screen. It sits in the fading world HUD, so it hides while an inventory screen is open. The player's own
    /// effects are shown by <see cref="InventoryStatusHud"/> instead. Allocation-free per frame.
    /// </summary>
    [InventoryDescription("Status chips over nearby characters")]
    [DisallowMultipleComponent]
    public sealed class InventoryStatusWorldDisplay : MonoBehaviour, IInventoryThemeable
    {
        [SerializeField] private InventoryUITheme theme;
        [SerializeField] private Camera worldCamera;
        [Tooltip("Targets farther than this are not shown.")]
        [SerializeField, Min(1f)] private float range = 20f;
        [SerializeField, Min(1)] private int maxTargets = 8;
        [SerializeField, Min(1)] private int maxChipsPerTarget = 5;
        [SerializeField, Min(16f)] private float chipSize = 34f;

        private sealed class Strip
        {
            public RectTransform Root;
            public readonly List<InventoryStatusChip> Chips = new List<InventoryStatusChip>();
            public InventoryStatusReceiver Target;
            public int Version = -1;
        }

        private readonly List<Strip> strips = new List<Strip>();

        // Floating words over a target: reaction callouts ("Shatter!"), and what a guard did ("Absorbed 12", "Evaded").
        private sealed class Word
        {
            public TMPro.TMP_Text Text;
            public InventoryStatusReceiver Target;
            public float Started;
            public float Rise;
        }

        private const float WordSeconds = 1.2f;
        private readonly List<Word> words = new List<Word>();
        private readonly Stack<Word> spareWords = new Stack<Word>();
        private readonly Dictionary<InventoryStatusReceiver, float> lastWordAt = new Dictionary<InventoryStatusReceiver, float>();

        /// <summary>Floating words showing now (callouts and guard words).</summary>
        public int WordCount => words.Count;

        /// <summary>The text of the newest floating word, or empty.</summary>
        public string LastWord { get; private set; } = string.Empty;

        private void OnEnable()
        {
            InventoryStatusEffects.Reacted += HandleReacted;
            InventoryStatusEffects.Guarded += HandleGuarded;
        }

        private void OnDisable()
        {
            InventoryStatusEffects.Reacted -= HandleReacted;
            InventoryStatusEffects.Guarded -= HandleGuarded;
            for (int i = words.Count - 1; i >= 0; i--) ReturnWord(i);
        }

        private void HandleReacted(InventoryStatusReceiver target, InventoryStatusReaction reaction)
        {
            if (target == null || reaction == null) return;
            ShowWord(target, reaction.Callout, reaction.Color, 34f, true);
        }

        private void HandleGuarded(InventoryStatusReceiver target, InventoryGuardReport report)
        {
            if (target == null) return;
            Color info = InventoryUIKitPalette.Info(theme).Color;
            if (report.Evaded) ShowWord(target, InventoryLocalization.Get("inventory-v3.status.evaded", "Evaded"), info, 24f, false);
            else if (report.CheatedDeath) ShowWord(target, InventoryLocalization.Get("inventory-v3.status.cheated-death", "Saved!"), InventoryUIKitPalette.Accent(theme).Color, 30f, true);
            else if (report.Absorbed >= 0.5f)
                ShowWord(target, InventoryLocalization.Format("inventory-v3.status.absorbed", "Absorbed {0}", Mathf.RoundToInt(report.Absorbed)),
                    report.Shield != null ? report.Shield.Color : info, 22f, false);
        }

        /// <summary>Floats <paramref name="text"/> over <paramref name="target"/> for a moment. Important words always show; others at most one a second per target.</summary>
        public void ShowWord(InventoryStatusReceiver target, string text, Color color, float size, bool important)
        {
            if (!Application.isPlaying || target == null || string.IsNullOrEmpty(text)) return;
            if (!important && lastWordAt.TryGetValue(target, out float at) && Time.time - at < 0.4f) return;
            lastWordAt[target] = Time.time;
            if (words.Count >= 12) ReturnWord(0);
            Word word = spareWords.Count > 0 ? spareWords.Pop() : NewWord();
            word.Target = target;
            word.Started = Time.time;
            word.Rise = important ? 70f : 50f;
            word.Text.text = text;
            word.Text.fontSize = size;
            word.Text.color = color;
            word.Text.gameObject.SetActive(true);
            words.Add(word);
            LastWord = text;
        }

        private Word NewWord()
        {
            TMPro.TMP_Text label = InventoryUIKit.Text(transform, "Word", 24f, InventoryUIKitPalette.Text(theme), theme, TMPro.TextAlignmentOptions.Center, true);
            label.fontStyle = TMPro.FontStyles.Bold | TMPro.FontStyles.Italic;
            label.rectTransform.sizeDelta = new Vector2(420f, 50f);
            label.raycastTarget = false;
            label.outlineWidth = 0.18f;
            label.outlineColor = new Color32(11, 12, 15, 255);
            label.gameObject.SetActive(false);
            return new Word { Text = label };
        }

        private void UpdateWords(Camera cam)
        {
            float now = Time.time;
            for (int i = words.Count - 1; i >= 0; i--)
            {
                Word word = words[i];
                float t = (now - word.Started) / WordSeconds;
                if (t >= 1f || word.Target == null || cam == null) { ReturnWord(i); continue; }
                Vector3 screen = cam.WorldToScreenPoint(word.Target.StatusAnchorPosition);
                if (screen.z <= 0f) { word.Text.enabled = false; continue; }
                word.Text.enabled = true;
                float rise = InventoryMotion.Reduced() ? 0f : word.Rise * t;
                word.Text.rectTransform.position = new Vector3(screen.x, screen.y + 46f + rise, 0f);
                Color color = word.Text.color;
                color.a = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
                word.Text.color = color;
            }
        }

        private void ReturnWord(int index)
        {
            Word word = words[index];
            words.RemoveAt(index);
            if (word.Text == null) return;
            word.Text.gameObject.SetActive(false);
            word.Target = null;
            spareWords.Push(word);
        }
        private readonly List<InventoryStatusReceiver> candidates = new List<InventoryStatusReceiver>();
        private readonly List<float> distances = new List<float>();

        /// <summary>Targets currently showing a strip.</summary>
        public int ShownCount { get; private set; }

        public void Configure(InventoryUITheme uiTheme, Camera camera = null)
        {
            theme = uiTheme;
            worldCamera = camera;
        }

        /// <summary>The strip shown over a target, or null.</summary>
        public RectTransform StripFor(InventoryStatusReceiver target)
        {
            foreach (Strip strip in strips) if (strip.Target == target && strip.Root.gameObject.activeSelf) return strip.Root;
            return null;
        }

        /// <summary>Takes a new theme; later drawing uses it.</summary>
        public void ApplyTheme(InventoryUITheme value) => theme = value;

        private void LateUpdate()
        {
            Camera cam = worldCamera != null ? worldCamera : Camera.main;
            ShownCount = 0;
            if (cam != null) Collect(cam);
            for (int i = 0; i < candidates.Count && i < maxTargets; i++) Show(StripAt(i), candidates[i], cam);
            ShownCount = Mathf.Min(candidates.Count, maxTargets);
            for (int i = ShownCount; i < strips.Count; i++)
                if (strips[i].Root.gameObject.activeSelf) { strips[i].Root.gameObject.SetActive(false); strips[i].Target = null; }
            if (words.Count > 0) UpdateWords(cam);
        }

        // Nearest first, by insertion, so nothing is allocated.
        private void Collect(Camera cam)
        {
            candidates.Clear();
            distances.Clear();
            Vector3 origin = cam.transform.position;
            float rangeSqr = range * range;
            IReadOnlyList<InventoryStatusReceiver> all = InventoryStatusReceiver.All;
            for (int i = 0; i < all.Count; i++)
            {
                InventoryStatusReceiver receiver = all[i];
                if (receiver == null || !receiver.ShowStatus || !HasVisible(receiver)) continue;
                Vector3 anchor = receiver.StatusAnchorPosition;
                float distance = (anchor - origin).sqrMagnitude;
                if (distance > rangeSqr || cam.WorldToScreenPoint(anchor).z <= 0f) continue;
                int at = distances.Count;
                while (at > 0 && distances[at - 1] > distance) at--;
                distances.Insert(at, distance);
                candidates.Insert(at, receiver);
            }
        }

        private static bool HasVisible(InventoryStatusReceiver receiver)
        {
            IReadOnlyList<InventoryActiveStatusEffect> effects = receiver.ActiveEffects;
            for (int i = 0; i < effects.Count; i++) if (effects[i].Definition.ShowOnTargets) return true;
            return false;
        }

        private void Show(Strip strip, InventoryStatusReceiver target, Camera cam)
        {
            if (!strip.Root.gameObject.activeSelf) strip.Root.gameObject.SetActive(true);
            if (strip.Target != target || strip.Version != target.Version)
            {
                strip.Target = target;
                strip.Version = target.Version;
                int chip = 0;
                IReadOnlyList<InventoryActiveStatusEffect> effects = target.ActiveEffects;
                for (int i = 0; i < effects.Count && chip < maxChipsPerTarget; i++)
                    if (effects[i].Definition.ShowOnTargets) ChipAt(strip, chip++).Bind(effects[i]);
                for (int i = chip; i < strip.Chips.Count; i++) strip.Chips[i].Bind(null);
            }
            for (int i = 0; i < strip.Chips.Count; i++) if (strip.Chips[i].Effect != null) strip.Chips[i].Tick();
            Vector3 screen = cam.WorldToScreenPoint(target.StatusAnchorPosition);
            strip.Root.position = new Vector3(screen.x, screen.y, 0f);
        }

        private Strip StripAt(int index)
        {
            while (strips.Count <= index)
            {
                RectTransform root = InventoryUIKit.Rect("Status Strip " + strips.Count, transform);
                root.sizeDelta = new Vector2(maxChipsPerTarget * (chipSize + 4f), chipSize);
                root.pivot = new Vector2(0.5f, 0f);
                HorizontalLayoutGroup row = InventoryUIKit.Row(root.gameObject, 4f, TextAnchor.LowerCenter);
                row.childForceExpandWidth = false;
                row.childControlWidth = row.childControlHeight = true;
                root.gameObject.SetActive(false);
                strips.Add(new Strip { Root = root });
            }
            return strips[index];
        }

        private InventoryStatusChip ChipAt(Strip strip, int index)
        {
            while (strip.Chips.Count <= index)
                strip.Chips.Add(InventoryStatusChip.Build(strip.Root, theme, chipSize, false, "Chip " + strip.Chips.Count));
            return strip.Chips[index];
        }
    }
}
