#if MALBERS_QUESTFORGE
using MalbersAnimations.QuestForge;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.QuestForge
{
    /// <summary>
    /// Makes Inventory V3 and QuestForge share one screen stack without either product editing the other.
    /// While any Inventory V3 screen is open, QuestForge sees <see cref="QuestForgeUIScreen.Custom"/> on top of its
    /// stack, so its screens ignore commands meant for the inventory, its gameplay input blocker applies, and its
    /// screens that refuse to open over a gameplay-blocking screen stay closed. In the other direction, Inventory V3
    /// screens do not open from gameplay while a gameplay-blocking QuestForge screen is open, and they close when a
    /// QuestForge screen (dialogue, for example) opens over them, leaving the cursor and character lock to QuestForge.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Malbers/Inventory V3/Integrations/QuestForge Screen Bridge")]
    public sealed class InventoryQuestForgeScreenBridge : MonoBehaviour, IInventoryScreenGate
    {
        [Tooltip("Inventory V3 screen state. Empty uses the one on this object, then the first in the scene.")]
        [SerializeField] private InventoryUIStateCoordinator inventory;
        [Tooltip("QuestForge screen state. Empty uses QuestForgeUIStateCoordinator.Instance when it exists.")]
        [SerializeField] private QuestForgeUIStateCoordinator questForge;
        [Tooltip("Report open inventory screens to QuestForge as gameplay-blocking, so QuestForge's gameplay input blocker " +
                 "and its open-over-gameplay checks treat them like its own menus.")]
        [SerializeField] private bool blocksGameplay = true;
        [Tooltip("Close Inventory V3 screens when a QuestForge screen opens over them.")]
        [SerializeField] private bool closeWhenQuestForgeOpens = true;
        [Tooltip("Register this subtree as QuestForge's focus context for Custom, so QuestForge's focus restore stays " +
                 "inside Inventory V3. Empty uses the inventory state's object.")]
        [InventoryShowIf(nameof(registerFocusContext))]
        [SerializeField] private GameObject focusRoot;
        [SerializeField] private bool registerFocusContext = true;

        private QuestForgeUIStateCoordinator boundQuestForge;
        private InventoryUIStateCoordinator boundInventory;
        private bool syncing;

        /// <summary>True while this bridge holds a Custom screen on QuestForge's stack.</summary>
        public bool HoldsQuestForgeScreen { get; private set; }
        public InventoryUIStateCoordinator Inventory => inventory;
        public QuestForgeUIStateCoordinator QuestForge => ResolveQuestForge();

        private void OnEnable()
        {
            if (inventory == null) inventory = GetComponent<InventoryUIStateCoordinator>();
            if (inventory == null) inventory = FindAnyObjectByType<InventoryUIStateCoordinator>();
            Bind();
        }

        // QuestForge's coordinator may wake after this component.
        private void Start() => Bind();

        private void OnDisable()
        {
            ReleaseQuestForgeScreen();
            if (boundInventory != null)
            {
                boundInventory.Changed -= HandleInventoryChanged;
                boundInventory.UnregisterGate(this);
                boundInventory = null;
            }

            if (boundQuestForge != null) boundQuestForge.Changed -= HandleQuestForgeChanged;
            boundQuestForge = null;
        }

        /// <summary>Refuses to open inventory screens from gameplay while a gameplay-blocking QuestForge screen is open.</summary>
        public bool AllowsOpening(InventoryUIScreenState state)
        {
            QuestForgeUIStateCoordinator screens = ResolveQuestForge();
            if (screens == null || screens.CurrentState == QuestForgeUIScreen.NothingOpen) return true;
            if (HoldsQuestForgeScreen && screens.CurrentState == QuestForgeUIScreen.Custom) return true;
            return !screens.BlocksGameplay;
        }

        /// <summary>True while a gameplay-blocking QuestForge screen other than the inventory's own is open.</summary>
        public bool HoldsGameplay
        {
            get
            {
                // Release the inventory's frame first when it has just closed, so only QuestForge's own screens count.
                Sync();
                QuestForgeUIStateCoordinator screens = ResolveQuestForge();
                return screens != null && !HoldsQuestForgeScreen && screens.BlocksGameplay;
            }
        }

        private QuestForgeUIStateCoordinator ResolveQuestForge()
        {
            if (questForge == null) questForge = QuestForgeUIStateCoordinator.Instance;
            if (questForge != boundQuestForge && isActiveAndEnabled) Bind();
            return questForge;
        }

        private void Bind()
        {
            if (inventory != null && boundInventory != inventory)
            {
                if (boundInventory != null)
                {
                    boundInventory.Changed -= HandleInventoryChanged;
                    boundInventory.UnregisterGate(this);
                }

                boundInventory = inventory;
                boundInventory.Changed += HandleInventoryChanged;
                boundInventory.RegisterGate(this);
            }

            if (questForge == null) questForge = QuestForgeUIStateCoordinator.Instance;
            if (questForge != boundQuestForge)
            {
                if (boundQuestForge != null) boundQuestForge.Changed -= HandleQuestForgeChanged;
                HoldsQuestForgeScreen = false;
                boundQuestForge = questForge;
                if (boundQuestForge != null)
                {
                    boundQuestForge.Changed += HandleQuestForgeChanged;
                    RegisterFocusContext();
                }
            }

            Sync();
        }

        private void RegisterFocusContext()
        {
            if (!registerFocusContext) return;
            QuestForgeUIFocusController focus = FindAnyObjectByType<QuestForgeUIFocusController>();
            GameObject root = focusRoot != null ? focusRoot : inventory != null ? inventory.gameObject : null;
            if (focus != null && root != null) focus.RegisterContext(QuestForgeUIScreen.Custom, root);
        }

        private void HandleInventoryChanged(InventoryUIScreenState previous, InventoryUIScreenState current) => Sync();

        private void Sync()
        {
            if (boundQuestForge == null || inventory == null || syncing) return;
            bool open = inventory.CurrentState != InventoryUIScreenState.NothingOpen;
            if (open && !HoldsQuestForgeScreen)
            {
                syncing = true;
                HoldsQuestForgeScreen = true;
                try { boundQuestForge.Open(QuestForgeUIScreen.Custom, blocksGameplay); }
                finally { syncing = false; }
            }
            else if (!open) ReleaseQuestForgeScreen();
        }

        private void ReleaseQuestForgeScreen()
        {
            if (!HoldsQuestForgeScreen) return;
            HoldsQuestForgeScreen = false;
            if (boundQuestForge == null) return;
            syncing = true;
            try { boundQuestForge.Close(QuestForgeUIScreen.Custom); }
            finally { syncing = false; }
        }

        private void HandleQuestForgeChanged(QuestForgeUIScreen previous, QuestForgeUIScreen current)
        {
            if (syncing || !HoldsQuestForgeScreen || current == QuestForgeUIScreen.Custom) return;
            // The shared Controls screen tells QuestForge it's open; it's the inventory's own screen, not one to hand over to.
            if (current == QuestForgeUIScreen.Controls && MalbersAnimations.Controls.UI.ControlsScreenHosts.AnyOpen) return;

            // QuestForge cleared its whole stack (CloseAll): our frame is gone with it.
            if (!boundQuestForge.IsOpen(QuestForgeUIScreen.Custom)) HoldsQuestForgeScreen = false;
            if (!closeWhenQuestForgeOpens || inventory == null) return;

            // A QuestForge screen now sits above the inventory, or QuestForge reset its UI. Hand over by closing.
            inventory.RequestCloseAll();
        }

#if UNITY_EDITOR
        public void EditorConfigure(InventoryUIStateCoordinator inventoryState, GameObject inventoryFocusRoot)
        {
            inventory = inventoryState;
            focusRoot = inventoryFocusRoot;
            blocksGameplay = true;
            closeWhenQuestForgeOpens = true;
            registerFocusContext = true;
        }
#endif
    }
}
#endif
