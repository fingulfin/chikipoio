using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Production UI (v2) interaction-lock modal (feature 13): "Inventory unavailable" with the reason, focus trapped on
    /// OK. OK clears the lock and closes. While the lock holds, B cannot back out.
    /// </summary>
    [InventoryDescription("Tells the player the inventory is locked", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryLockScreen : InventoryFeatureScreen
    {
        public const int LockFeatureIndex = 13;

        [SerializeField] private InventoryKitModal modal;

        public override int FeatureIndex => LockFeatureIndex;
        public override GameObject FocusRoot => modal != null ? modal.panel.gameObject : gameObject;
        public override Selectable FirstSelectable => modal != null ? modal.confirm.button : null;

        protected override void Awake()
        {
            base.Awake();
            if (modal != null) modal.confirm.button.onClick.AddListener(() =>
            {
                features?.SetInventoryLocked(false);
                features?.CloseFeatures();
            });
        }

        public override void Show()
        {
            base.Show();
            Refresh();
        }

        public override void Hide()
        {
            if (modal != null) modal.Hide();
            base.Hide();
        }

        public override void Refresh()
        {
            if (modal == null || features == null) return;
            bool locked = features.InteractionLock != null && features.InteractionLock.IsLocked;
            modal.Show(
                locked ? InventoryLocalization.Get("inventory-v3.lock.title", "Inventory unavailable")
                       : InventoryLocalization.Get("inventory-v3.lock.available", "Inventory available"),
                locked ? features.InteractionLock.Reason
                       : InventoryLocalization.Get("inventory-v3.lock.available-text", "Inventory access is available."));
            modal.confirm.SetLabel(InventoryLocalization.Get("inventory-v3.lock.ok", "OK"));
        }

        protected override IEnumerable<InventoryPromptEntry> Prompts()
        {
            yield return new InventoryPromptEntry("ok", "OK", "Enter", "A", InventoryPromptGlyphStyle.FaceSouth)
                .WithCommands(InventoryInputCommand.Submit);
        }

        public static InventoryLockScreen Build(RectTransform layer, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Interaction Lock", layer);
            InventoryUIKit.Stretch(root);
            InventoryKitModal modal = InventoryUIKit.Modal(root, "Modal", theme, 680f, 420f, "inventory-v3.lock.eyebrow",
                "Interaction lock", "inventory-v3.lock.ok", "OK", null, "Cancel", "lock.modal");
            modal.cancel.gameObject.SetActive(false);
            InventoryUIKit.Id(modal.confirm, "lock.ok");
            var screen = root.gameObject.AddComponent<InventoryLockScreen>();
            screen.modal = modal;
            root.gameObject.SetActive(false);
            return screen;
        }
    }
}
