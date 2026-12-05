using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// The player's own status effects on the HUD: a row of diamond chips with the time left, above the hotbar. It tells
    /// the player (a toast) when an effect starts and when it wears off, and lists every effect in words for the loadout
    /// screen. It finds the player's receiver on its own.
    /// </summary>
    [InventoryDescription("Shows the player's status effects as a row of chips")]
    [DisallowMultipleComponent]
    public sealed class InventoryStatusHud : MonoBehaviour, IInventoryThemeable
    {
        [SerializeField] private InventoryUITheme theme;
        [Tooltip("The player's receiver. Empty finds the receiver marked as the player.")]
        [SerializeField] private InventoryStatusReceiver receiver;
        [SerializeField] private InventoryNotificationManager notifications;
        [SerializeField] private RectTransform row;
        [SerializeField, Min(16f)] private float chipSize = 46f;
        [SerializeField, Min(1)] private int maxChips = 10;

        private readonly List<InventoryStatusChip> chips = new List<InventoryStatusChip>();
        private InventoryStatusReceiver bound;
        private int version = -1;
        // The shield bar is made the first time a shield is up, so canvases built before shields need no rebuild.
        private RectTransform shieldBar;
        private Image shieldFill;
        private TMPro.TMP_Text shieldLabel;
        private float shownShield = -1f;
        private readonly Dictionary<InventoryStatusReaction, float> toastedAt = new Dictionary<InventoryStatusReaction, float>();

        /// <summary>Damage the shield bar shows the player's shields can still absorb (0 when hidden).</summary>
        public float ShownShield => shieldBar != null && shieldBar.gameObject.activeSelf ? shownShield : 0f;

        public InventoryStatusReceiver Receiver => bound;
        public int ShownCount { get; private set; }
        public IReadOnlyList<InventoryStatusChip> Chips => chips;

        public void Configure(InventoryUITheme uiTheme, RectTransform chipRow, InventoryNotificationManager toasts)
        {
            theme = uiTheme;
            row = chipRow;
            notifications = toasts;
        }

        private void OnEnable()
        {
            // Mouse and keyboard players can rest the mouse on an effect for its tooltip while the cursor is free.
            if (Application.isPlaying && GetComponent<InventoryHudPointerSurface>() == null) gameObject.AddComponent<InventoryHudPointerSurface>();
        }

        private void OnDisable() => Bind(null);

        private void Update()
        {
            if (bound == null || !bound.isActiveAndEnabled) Bind(FindPlayer());
            if (bound == null) { if (ShownCount > 0) Rebuild(); return; }
            if (version != bound.Version) Rebuild();
            for (int i = 0; i < ShownCount; i++) chips[i].Tick();
            DrawShield();
        }

        private void DrawShield()
        {
            float points = bound != null ? bound.Totals.ShieldPoints : 0f;
            if (points <= 0f)
            {
                if (shieldBar != null && shieldBar.gameObject.activeSelf) shieldBar.gameObject.SetActive(false);
                shownShield = 0f;
                return;
            }
            if (shieldBar == null) BuildShieldBar();
            if (!shieldBar.gameObject.activeSelf) shieldBar.gameObject.SetActive(true);
            if (Mathf.Approximately(points, shownShield)) return;
            shownShield = points;
            float max = 0f;
            foreach (InventoryActiveStatusEffect effect in bound.ActiveEffects) max += effect.ShieldMax;
            shieldFill.fillAmount = max > 0f ? Mathf.Clamp01(points / max) : 1f;
            shieldLabel.text = InventoryLocalization.Format("inventory-v3.status.shield-left", "Shield {0}", Mathf.CeilToInt(points));
        }

        private void BuildShieldBar()
        {
            shieldBar = InventoryUIKit.Rect("Shield Bar", transform);
            shieldBar.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            InventoryUIKit.Place(shieldBar, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(0f, 6f), new Vector2(260f, 26f));
            RectTransform track = InventoryUIKit.Rect("Track", shieldBar);
            InventoryUIKit.Anchor(track, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 8f));
            InventoryUIKit.Img(track.gameObject, InventoryUIKitPalette.WithAlpha(InventoryUIKitPalette.Ink(theme), 0.85f));
            RectTransform fill = InventoryUIKit.Rect("Fill", track);
            InventoryUIKit.Stretch(fill);
            shieldFill = InventoryUIKit.Img(fill.gameObject, InventoryUIKitPalette.Info(theme));
            shieldFill.type = Image.Type.Filled;
            shieldFill.fillMethod = Image.FillMethod.Horizontal;
            shieldLabel = InventoryUIKit.Text(shieldBar, "Label", 15f, InventoryUIKitPalette.Info(theme), theme, TMPro.TextAlignmentOptions.BottomLeft, true);
            InventoryUIKit.Anchor(shieldLabel.rectTransform, new Vector2(0f, 0f), Vector2.one, new Vector2(0f, 10f), Vector2.zero);
            InventoryUIKit.Id(shieldBar, "hud.player-shield");
        }

        private void HandleReacted(InventoryStatusReaction reaction)
        {
            if (notifications == null || reaction == null) return;
            if (toastedAt.TryGetValue(reaction, out float at) && Time.unscaledTime - at < 5f) return;
            toastedAt[reaction] = Time.unscaledTime;
            notifications.Notify(InventoryNotificationKind.Warning, reaction.DisplayName,
                InventoryLocalization.Format("inventory-v3.status.reaction-toast", "{0} + {1}", reaction.HasLabel, reaction.ReceivesLabel),
                reaction.Icon, null, "reaction:" + reaction.ReactionId);
        }

        private InventoryStatusReceiver FindPlayer()
        {
            if (receiver != null) return receiver;
            IReadOnlyList<InventoryStatusReceiver> all = InventoryStatusReceiver.All;
            for (int i = 0; i < all.Count; i++) if (all[i] != null && all[i].IsPlayer) return all[i];
            return null;
        }

        private void Bind(InventoryStatusReceiver next)
        {
            if (next == bound) return;
            if (bound != null) { bound.Applied -= HandleApplied; bound.Expired -= HandleExpired; bound.Reacted -= HandleReacted; }
            bound = next;
            version = -1;
            if (bound != null) { bound.Applied += HandleApplied; bound.Expired += HandleExpired; bound.Reacted += HandleReacted; }
        }

        private void Rebuild()
        {
            version = bound != null ? bound.Version : -1;
            int shown = 0;
            if (bound != null)
            {
                IReadOnlyList<InventoryActiveStatusEffect> effects = bound.ActiveEffects;
                for (int i = 0; i < effects.Count && shown < maxChips; i++) ChipAt(shown++).Bind(effects[i]);
            }
            for (int i = shown; i < chips.Count; i++) chips[i].Bind(null);
            ShownCount = shown;
        }

        private InventoryStatusChip ChipAt(int index)
        {
            while (chips.Count <= index)
            {
                InventoryStatusChip chip = InventoryStatusChip.Build(row != null ? row : (RectTransform)transform, theme, chipSize, true, "Chip " + chips.Count);
                InventoryTooltipTrigger.Attach(chip.gameObject, InventoryTooltipKind.StatusEffect, () => chip.Effect);
                chips.Add(chip);
            }
            return chips[index];
        }

        private void HandleApplied(InventoryActiveStatusEffect effect)
        {
            if (notifications == null || !effect.Definition.NotifyPlayer || effect.IsPermanent) return;
            InventoryStatusEffectDefinition definition = effect.Definition;
            notifications.Notify(definition.IsBuff ? InventoryNotificationKind.Success : InventoryNotificationKind.Warning,
                definition.DisplayName, definition.DescribeEffects(effect.Duration), definition.Icon, null, "status:" + definition.EffectId);
        }

        private void HandleExpired(InventoryActiveStatusEffect effect)
        {
            if (notifications == null || !effect.Definition.NotifyPlayer) return;
            notifications.Notify(InventoryNotificationKind.Information,
                InventoryLocalization.Format("inventory-v3.status.wore-off", "{0} wore off", effect.Definition.DisplayName), string.Empty,
                effect.Definition.Icon, null, "status-end:" + effect.Definition.EffectId);
        }

        /// <summary>The player's effects in words, for the loadout summary: name, and what it does with the time left.</summary>
        public static IEnumerable<(string Name, string Detail, bool Buff)> Describe(InventoryStatusReceiver player)
        {
            if (player == null) yield break;
            foreach (InventoryActiveStatusEffect effect in player.ActiveEffects)
            {
                string left = effect.IsPermanent
                    ? InventoryLocalization.Get("inventory-v3.status.from-equipment", "from equipment")
                    : InventoryLocalization.Format("inventory-v3.status.left", "{0} left", InventoryStatusChip.Clock(Mathf.CeilToInt(effect.TimeLeft)));
                yield return (effect.Stacks > 1 ? effect.Definition.DisplayName + " ×" + effect.Stacks : effect.Definition.DisplayName, left, effect.Definition.IsBuff);
            }
        }

        /// <summary>Builds the HUD row above the hotbar's left end (inside <paramref name="parent"/>, the fading world HUD).</summary>
        /// <summary>Takes a new theme; later drawing uses it.</summary>
        public void ApplyTheme(InventoryUITheme value) => theme = value;

        public static InventoryStatusHud Build(RectTransform parent, InventoryUITheme theme, float hotbarWidth, float hotbarTop)
        {
            RectTransform root = InventoryUIKit.Rect("Player Status", parent);
            InventoryUIKit.Place(root, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(-hotbarWidth * 0.5f, hotbarTop + 12f), new Vector2(hotbarWidth, 70f));
            HorizontalLayoutGroup layout = InventoryUIKit.Row(root.gameObject, 10f, TextAnchor.LowerLeft);
            layout.childForceExpandWidth = false;
            layout.childControlWidth = layout.childControlHeight = true;
            var hud = root.gameObject.AddComponent<InventoryStatusHud>();
            hud.theme = theme;
            hud.row = root;
            InventoryUIKit.Id(root, "hud.player-status");
            return hud;
        }
    }
}
