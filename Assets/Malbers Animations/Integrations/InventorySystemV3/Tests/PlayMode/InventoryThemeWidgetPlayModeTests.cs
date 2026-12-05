using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Runtime behaviour of the themed widgets on a disposable canvas.</summary>
    public sealed class InventoryThemeWidgetPlayModeTests
    {
        private readonly List<Object> created = new List<Object>();
        private InventoryUITheme theme;
        private RectTransform canvas;

        [SetUp]
        public void SetUp()
        {
            theme = Track(ScriptableObject.CreateInstance<InventoryUITheme>());
            var canvasObject = Track(new GameObject("Theme Widget Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler)));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvas = (RectTransform)canvasObject.transform;
            var eventSystem = Track(new GameObject("Theme Widget EventSystem", typeof(EventSystem)));
            EventSystem.current = eventSystem.GetComponent<EventSystem>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object value in created) if (value != null) Object.Destroy(value);
            created.Clear();
        }

        [UnityTest]
        public IEnumerator FocusFrame_OutlinesTheSelectedControlInsideItsScopeOnly()
        {
            RectTransform scope = CreateRect("Scope", canvas, new Vector2(600f, 400f));
            RectTransform row = CreateRect("Row", scope, new Vector2(200f, 60f));
            row.anchoredPosition = new Vector2(40f, -20f);
            row.gameObject.AddComponent<Image>();
            Selectable inside = row.gameObject.AddComponent<Button>();
            RectTransform elsewhere = CreateRect("Elsewhere", canvas, new Vector2(80f, 40f));
            elsewhere.gameObject.AddComponent<Image>();
            Selectable outside = elsewhere.gameObject.AddComponent<Button>();

            var frame = scope.gameObject.AddComponent<InventoryFocusFrame>();
            frame.Configure(theme, null, keyboardAndMouse: true);

            EventSystem.current.SetSelectedGameObject(inside.gameObject);
            yield return null;
            Assert.That(frame.IsVisible, Is.True);
            Assert.That(frame.Target, Is.SameAs(inside.gameObject));
            RectTransform outline = (RectTransform)scope.Find("Focus Frame");
            Assert.That(outline.GetSiblingIndex(), Is.EqualTo(scope.childCount - 1), "The frame draws above the rows.");
            float padding = theme.FocusFramePadding * 2f;
            Assert.That(outline.rect.width, Is.EqualTo(200f + padding).Within(0.5f));
            Assert.That(outline.rect.height, Is.EqualTo(60f + padding).Within(0.5f));
            Assert.That(outline.anchoredPosition, Is.EqualTo(row.anchoredPosition).Using(Vector2EqualityComparer(0.5f)));
            Assert.That(outline.GetComponent<Image>().raycastTarget, Is.False);

            EventSystem.current.SetSelectedGameObject(outside.gameObject);
            yield return null;
            Assert.That(frame.IsVisible, Is.False, "Selections outside the scope are not outlined.");

            frame.Configure(theme, null, keyboardAndMouse: false);
            EventSystem.current.SetSelectedGameObject(inside.gameObject);
            yield return null;
            Assert.That(frame.IsVisible, Is.False, "Without a gamepad the frame stays hidden by default.");
        }

        [UnityTest]
        public IEnumerator HoldButton_CompletesAfterTheDurationAndCancelsWhenReleased()
        {
            RectTransform rect = CreateRect("Hold", canvas, new Vector2(300f, 60f));
            rect.gameObject.AddComponent<Image>();
            Image fill = CreateRect("Fill", rect, new Vector2(300f, 60f)).gameObject.AddComponent<Image>();
            var button = rect.gameObject.AddComponent<InventoryHoldButton>();
            button.Configure(fill, 0.2f);
            int completed = 0;
            button.HoldCompleted += () => completed++;

            button.BeginHold();
            yield return null;
            button.CancelHold();
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(completed, Is.Zero, "Releasing early never confirms.");
            Assert.That(fill.fillAmount, Is.Zero);

            button.BeginHold();
            float until = Time.unscaledTime + 1f;
            while (completed == 0 && Time.unscaledTime < until) yield return null;
            Assert.That(completed, Is.EqualTo(1));
            Assert.That(button.IsHolding, Is.False);

            button.interactable = false;
            button.BeginHold();
            Assert.That(button.IsHolding, Is.False, "A disabled button cannot be held.");
        }

        [UnityTest]
        public IEnumerator PromptBar_BuildsOneRowPerVisibleEntry()
        {
            RectTransform rect = CreateRect("Prompts", canvas, new Vector2(900f, 44f));
            var bar = rect.gameObject.AddComponent<InventoryPromptBar>();
            bar.Configure(theme, null);
            bar.SetEntries(new[]
            {
                new InventoryPromptEntry("craft", "Hold to craft", "Enter", "A"),
                new InventoryPromptEntry("pin", "Pin", "T", "Y", InventoryPromptGlyphStyle.FaceNorth),
                new InventoryPromptEntry("close", "Close", "Esc", "B", InventoryPromptGlyphStyle.FaceEast)
            });
            yield return null;

            Assert.That(bar.VisibleRowCount, Is.EqualTo(3));
            Assert.That(bar.GetGlyphText(0), Is.EqualTo("Enter"), "Keyboard glyphs show without a gamepad.");
            Assert.That(bar.SetVisible("pin", false), Is.True);
            Assert.That(bar.VisibleRowCount, Is.EqualTo(2));
            Assert.That(bar.SetVisible("missing", false), Is.False);
        }

        [UnityTest]
        public IEnumerator DiamondTrail_LaysOutNodesAndHighlightsTheNextLevel()
        {
            RectTransform rect = CreateRect("Trail", canvas, new Vector2(1000f, 64f));
            var trail = rect.gameObject.AddComponent<InventoryDiamondTrail>();
            trail.Configure(theme, 11, 2, 3, 6, 9);
            yield return null;

            Assert.That(trail.GetState(2), Is.EqualTo(InventoryTrailNodeState.Reached));
            Assert.That(trail.GetState(3), Is.EqualTo(InventoryTrailNodeState.Next));
            Assert.That(trail.GetNode(3).rectTransform.sizeDelta.x, Is.GreaterThan(trail.GetNode(4).rectTransform.sizeDelta.x),
                "The next level is emphasised.");
            Assert.That(trail.GetNode(10).rectTransform.anchoredPosition.x, Is.GreaterThan(trail.GetNode(0).rectTransform.anchoredPosition.x));

            trail.SetReached(5);
            yield return null;
            Assert.That(trail.GetState(5), Is.EqualTo(InventoryTrailNodeState.Reached));
            Assert.That(trail.GetState(6), Is.EqualTo(InventoryTrailNodeState.Next));
        }

        private RectTransform CreateRect(string name, Transform parent, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = size;
            return rect;
        }

        private T Track<T>(T value) where T : Object
        {
            created.Add(value);
            return value;
        }

        private static IEqualityComparer<Vector2> Vector2EqualityComparer(float tolerance) => new Vector2Comparer(tolerance);

        private sealed class Vector2Comparer : IEqualityComparer<Vector2>
        {
            private readonly float tolerance;
            public Vector2Comparer(float tolerance) => this.tolerance = tolerance;
            public bool Equals(Vector2 a, Vector2 b) => Mathf.Abs(a.x - b.x) <= tolerance && Mathf.Abs(a.y - b.y) <= tolerance;
            public int GetHashCode(Vector2 value) => 0;
        }
    }
}
