using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// One status effect as a diamond chip: the effect icon in its colour, a diamond ring that drains as the effect runs
    /// out, a stack count, and (on the HUD) the time left. Built by <see cref="Build"/>; updated without allocating.
    /// </summary>
    [InventoryDescription("One status effect as a diamond chip with a draining ring", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryStatusChip : MonoBehaviour, IInventoryThemeable
    {
        public Image frame;
        public Image edge;
        public Image ring;
        public Image icon;
        public TMP_Text stacks;
        public TMP_Text timer;
        public InventoryUITheme theme;

        private InventoryActiveStatusEffect bound;
        private int shownSeconds = -1;
        private int shownStacks = -1;

        public InventoryActiveStatusEffect Effect => bound;

        /// <summary>Shows <paramref name="effect"/>; null hides the chip.</summary>
        public void Bind(InventoryActiveStatusEffect effect)
        {
            bound = effect;
            gameObject.SetActive(effect != null);
            if (effect == null) return;
            InventoryStatusEffectDefinition definition = effect.Definition;
            Color tint = definition.Color;
            icon.sprite = definition.Icon;
            icon.enabled = icon.sprite != null;
            // Effect colours belong to the effect, not the theme.
            InventoryUIKit.SetColor(icon, tint);
            InventoryUIKit.SetColor(ring, tint);
            InventoryUIKit.SetColor(edge, P.WithAlpha(definition.IsBuff ? P.Gain(theme) : P.Loss(theme), 0.55f));
            shownSeconds = shownStacks = -1;
            Tick();
        }

        /// <summary>Updates the ring, the stack count, and the timer. Text only changes when the number does.</summary>
        public void Tick()
        {
            if (bound == null) return;
            ring.fillAmount = bound.Remaining01;
            // A shield shows the damage it can still absorb; anything else its stacks.
            bool shield = bound.ShieldMax > 0f;
            int value = shield ? -10 - Mathf.CeilToInt(bound.ShieldLeft) : bound.Stacks;
            if (value != shownStacks)
            {
                shownStacks = value;
                stacks.text = shield ? Mathf.CeilToInt(bound.ShieldLeft).ToString() : shownStacks > 1 ? StackText(shownStacks) : string.Empty;
            }
            if (timer == null) return;
            int seconds = bound.IsPermanent ? -2 : Mathf.CeilToInt(bound.TimeLeft);
            if (seconds == shownSeconds) return;
            shownSeconds = seconds;
            timer.text = seconds < 0 ? string.Empty : Clock(seconds);
        }

        private static readonly string[] StackTexts = { "", "", "×2", "×3", "×4", "×5", "×6", "×7", "×8", "×9" };
        private static string StackText(int count) => count < StackTexts.Length ? StackTexts[count] : "×" + count;

        /// <summary>"45s" or "4:59".</summary>
        public static string Clock(int seconds) => seconds < 60 ? seconds + "s" : seconds / 60 + ":" + (seconds % 60).ToString("00");

        /// <summary>A chip of <paramref name="size"/> units; <paramref name="withTimer"/> adds the time left underneath.</summary>
        /// <summary>Takes a new theme; later drawing uses it.</summary>
        public void ApplyTheme(InventoryUITheme value) => theme = value;

        public static InventoryStatusChip Build(Transform parent, InventoryUITheme theme, float size, bool withTimer, string name = "Status Chip")
        {
            RectTransform root = InventoryUIKit.Rect(name, parent);
            InventoryUIKit.Fixed(root.gameObject, size, withTimer ? size + 20f : size);
            var chip = root.gameObject.AddComponent<InventoryStatusChip>();
            chip.theme = theme;

            RectTransform diamond = InventoryUIKit.Rect("Diamond", root);
            InventoryUIKit.Place(diamond, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(size, size));
            chip.frame = InventoryUIKit.Img(diamond.gameObject, P.WithAlpha(P.Ink(theme), 0.9f));
            chip.frame.sprite = InventoryUIKit.Diamond(theme, InventoryThemeShape.DiamondFilled);
            chip.frame.preserveAspect = true;

            RectTransform edgeRect = InventoryUIKit.Rect("Edge", diamond);
            InventoryUIKit.Stretch(edgeRect);
            chip.edge = InventoryUIKit.Img(edgeRect.gameObject, P.Loss(theme));
            chip.edge.sprite = InventoryUIKit.Diamond(theme, InventoryThemeShape.DiamondOutline);
            chip.edge.preserveAspect = true;

            RectTransform ringRect = InventoryUIKit.Rect("Ring", diamond);
            InventoryUIKit.Stretch(ringRect);
            chip.ring = InventoryUIKit.Img(ringRect.gameObject, P.Accent(theme));
            chip.ring.sprite = InventoryUIKit.Diamond(theme, InventoryThemeShape.DiamondOutline);
            chip.ring.preserveAspect = true;
            chip.ring.type = Image.Type.Filled;
            chip.ring.fillMethod = Image.FillMethod.Radial360;
            chip.ring.fillOrigin = (int)Image.Origin360.Top;
            chip.ring.fillClockwise = false;

            RectTransform iconRect = InventoryUIKit.Rect("Icon", diamond);
            InventoryUIKit.Place(iconRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.5f, size * 0.5f));
            chip.icon = InventoryUIKit.Img(iconRect.gameObject, P.Text(theme));
            chip.icon.preserveAspect = true;

            chip.stacks = InventoryUIKit.Text(diamond, "Stacks", Mathf.Max(11f, size * 0.3f), P.Text(theme), theme, TextAlignmentOptions.BottomRight, true);
            InventoryUIKit.Anchor(chip.stacks.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(2f, 0f));

            if (withTimer)
            {
                chip.timer = InventoryUIKit.Text(root, "Timer", 15f, P.Text(theme, 0.85f), theme, TextAlignmentOptions.Center, true);
                InventoryUIKit.Anchor(chip.timer.rectTransform, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 20f));
            }

            root.gameObject.SetActive(false);
            return chip;
        }
    }
}
