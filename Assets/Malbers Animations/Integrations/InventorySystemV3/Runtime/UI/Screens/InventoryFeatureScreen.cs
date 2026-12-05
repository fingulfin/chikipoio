using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Base for a production UI (v2) screen that presents one showcase feature, such as the chest or the vendor. The
    /// <see cref="InventoryFeatureShowcaseController"/> still owns the feature's state and domain calls; a screen draws
    /// that state, forwards the player's choices back, and tells the showcase where controller focus starts.
    /// </summary>
    public abstract class InventoryFeatureScreen : MonoBehaviour, IInventoryThemeScreen
    {
        [SerializeField] protected InventoryFeatureShowcaseController features;
        [SerializeField] protected InventoryUITheme theme;
        [SerializeField] protected InventoryInputRouter input;
        [SerializeField] protected InventoryKitWindow window;

        /// <summary>The showcase feature index this screen presents (see the feature coverage index).</summary>
        public abstract int FeatureIndex { get; }

        public bool IsOpen => gameObject.activeSelf;
        public InventoryKitWindow Window => window;

        /// <summary>Wires references. Builders call this when they bake the screen.</summary>
        public void Configure(InventoryFeatureShowcaseController showcase, InventoryUITheme uiTheme, InventoryInputRouter router,
            InventoryKitWindow shell)
        {
            features = showcase;
            theme = uiTheme;
            input = router;
            window = shell;
        }

        /// <summary>The object whose subtree controller focus is trapped in while the screen is open.</summary>
        public virtual GameObject FocusRoot => window != null && window.window != null ? window.window.gameObject : gameObject;

        /// <summary>The control that receives focus when the screen opens, or null for the first navigable control.</summary>
        public virtual Selectable FirstSelectable => null;

        public virtual void Show()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            if (window != null && window.promptBar != null)
            {
                window.promptBar.Configure(theme, input);
                window.promptBar.SetEntries(Prompts());
            }
        }

        public virtual void Hide() => gameObject.SetActive(false);

        /// <summary>Backs out of an inner layer (a confirmation, a picker). Returns false when the screen itself should close.</summary>
        public virtual bool TryStepBack() => false;

        /// <summary>
        /// Offered each command except Cancel (see <see cref="TryStepBack"/>) while the screen is open. Return true to
        /// consume it.
        /// </summary>
        public virtual bool HandleCommand(InventoryInputCommand command) => false;

        /// <summary>Takes a new theme. An open screen redraws so its state colours follow at once.</summary>
        public virtual void ApplyTheme(InventoryUITheme value)
        {
            theme = value;
            if (Application.isPlaying && IsOpen && features != null) Refresh();
        }

        /// <summary>Redraws from the showcase's current state.</summary>
        public abstract void Refresh();

        /// <summary>Prompt bar entries for this screen.</summary>
        protected virtual IEnumerable<InventoryPromptEntry> Prompts()
        {
            yield return new InventoryPromptEntry("close", "Close", "Esc", "B", InventoryPromptGlyphStyle.FaceEast)
                .WithCommands(InventoryInputCommand.Cancel);
        }

        protected virtual void Awake()
        {
            if (window != null && window.closeButton != null && window.closeButton.button != null)
                window.closeButton.button.onClick.AddListener(() => features?.BackOrCloseFeature());
        }
    }
}
