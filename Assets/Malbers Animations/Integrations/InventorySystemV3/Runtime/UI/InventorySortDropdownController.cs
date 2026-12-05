using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    [DisallowMultipleComponent]
    public sealed class InventorySortDropdownController : MonoBehaviour
    {
        [SerializeField] private InventoryV3Controller inventory;
        [SerializeField] private Button toggleButton;
        [SerializeField] private GameObject menuRoot;
        [SerializeField] private Button[] optionButtons;
        [SerializeField] private InventorySortMode[] optionModes;

        private UnityAction toggleListener;
        private UnityAction[] optionListeners;
        private InventoryUIFocusController focusController;

        public bool IsOpen => menuRoot != null && menuRoot.activeSelf;
        /// <summary>The last sort applied from this menu.</summary>
        public InventorySortMode LastMode { get; private set; } = InventorySortMode.Manual;
        public event System.Action<InventorySortMode> Sorted;

        /// <summary>Wires the menu. Builders call this when they create it.</summary>
        public void Configure(InventoryV3Controller owner, Button toggle, GameObject menu, Button[] buttons, InventorySortMode[] modes)
        {
            inventory = owner;
            toggleButton = toggle;
            menuRoot = menu;
            optionButtons = buttons;
            optionModes = modes;
            optionListeners = null;
        }

        public void SetInventory(InventoryV3Controller owner) => inventory = owner;

        private void Awake()
        {
            focusController = GetComponentInParent<InventoryUIFocusController>();
            BuildListeners();
            Close();
        }

        private void OnEnable()
        {
            BuildListeners();
            toggleButton?.onClick.AddListener(toggleListener);
            if (inventory != null)
            {
                inventory.ActiveTabChanged += HandleTabChanged;
            }

            for (int i = 0; i < optionListeners.Length; i++)
            {
                optionButtons[i]?.onClick.AddListener(optionListeners[i]);
            }
        }

        private void OnDisable()
        {
            toggleButton?.onClick.RemoveListener(toggleListener);
            if (inventory != null)
            {
                inventory.ActiveTabChanged -= HandleTabChanged;
            }

            if (optionListeners != null && optionButtons != null)
            {
                int count = Mathf.Min(optionListeners.Length, optionButtons.Length);
                for (int i = 0; i < count; i++)
                {
                    optionButtons[i]?.onClick.RemoveListener(optionListeners[i]);
                }
            }

            Close();
        }

        public void Toggle()
        {
            if (menuRoot == null) return;
            bool opening = !menuRoot.activeSelf;
            menuRoot.SetActive(opening);
            // Trap controller focus inside the dropdown while open; restore the prior selection (the Sort button
            // or the grid slot) when it closes.
            if (opening) focusController?.PushContext(menuRoot, null);
            else focusController?.PopContext();
        }

        public void Close()
        {
            if (menuRoot == null) return;
            bool wasOpen = menuRoot.activeSelf;
            menuRoot.SetActive(false);
            if (wasOpen) focusController?.PopContext();
        }

        private void SelectOption(int index)
        {
            if (inventory == null || optionModes == null || index < 0 || index >= optionModes.Length)
            {
                return;
            }

            inventory.SortInventory(optionModes[index]);
            LastMode = optionModes[index];
            Sorted?.Invoke(LastMode);
            Close();
        }

        private void HandleTabChanged(InventoryTabCategory _)
        {
            Close();
        }

        private void BuildListeners()
        {
            toggleListener ??= Toggle;
            int count = Mathf.Min(optionButtons?.Length ?? 0, optionModes?.Length ?? 0);
            if (optionListeners != null && optionListeners.Length == count)
            {
                return;
            }

            optionListeners = new UnityAction[count];
            for (int i = 0; i < count; i++)
            {
                int captured = i;
                optionListeners[i] = () => SelectOption(captured);
            }
        }

#if UNITY_EDITOR
        public void EditorConfigure(
            InventoryV3Controller owner,
            Button toggle,
            GameObject menu,
            Button[] buttons,
            InventorySortMode[] modes)
        {
            inventory = owner;
            toggleButton = toggle;
            menuRoot = menu;
            optionButtons = buttons;
            optionModes = modes;
        }
#endif
    }
}
