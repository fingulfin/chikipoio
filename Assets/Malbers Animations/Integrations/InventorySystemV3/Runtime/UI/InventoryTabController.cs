using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Text = TMPro.TMP_Text;

namespace MalbersAnimations.InventorySystem.V3
{
    [DisallowMultipleComponent]
    public sealed class InventoryTabController : MonoBehaviour
    {
        [SerializeField] private InventoryV3Controller inventory;
        [SerializeField] private Button[] tabButtons = new Button[5];
        [SerializeField] private Text activeTabLabel;
        [InventoryShowIf(nameof(tintButtons))]
        [SerializeField] private Color normalColor = new Color32(31, 47, 60, 255);
        [InventoryShowIf(nameof(tintButtons))]
        [SerializeField] private Color selectedColor = new Color32(22, 111, 105, 255);
        [Tooltip("Off when the tabs draw their own selected state (the production UI's header tabs).")]
        [SerializeField] private bool tintButtons = true;

        private readonly UnityAction[] listeners = new UnityAction[5];
        private readonly Image[] activeIndicators = new Image[5];

        private void Awake()
        {
            InitializeListeners();
            InitializeIndicators();
        }

        private void InitializeListeners()
        {
            for (int i = 0; i < listeners.Length; i++)
            {
                if (listeners[i] != null) continue;
                int captured = i;
                listeners[i] = () => SelectTab(captured);
            }
        }

        private void OnEnable()
        {
            InitializeListeners();
            InitializeIndicators();
            if (inventory == null || tabButtons == null || tabButtons.Length != 5)
            {
                Debug.LogError("[Inventory V3] Tab controller is not configured.", this);
                enabled = false;
                return;
            }

            inventory.ActiveTabChanged += HandleTabChanged;
            for (int i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i] != null) tabButtons[i].onClick.AddListener(listeners[i]);
            }

            Refresh(inventory.ActiveTab);
        }

        private void OnDisable()
        {
            if (inventory != null)
            {
                inventory.ActiveTabChanged -= HandleTabChanged;
            }

            if (tabButtons == null)
            {
                return;
            }

            for (int i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i] != null && listeners[i] != null)
                    tabButtons[i].onClick.RemoveListener(listeners[i]);
            }
        }

        public void SelectTab(int index)
        {
            if (index < 0 || index >= 5)
            {
                return;
            }

            inventory.SetActiveTab((InventoryTabCategory)index);
            FocusFirstSlot();
        }

        public void SelectNextTab()
        {
            SelectTab(((int)inventory.ActiveTab + 1) % 5);
        }

        public void SelectPreviousTab()
        {
            SelectTab(((int)inventory.ActiveTab + 4) % 5);
        }

        private void HandleTabChanged(InventoryTabCategory tab)
        {
            Refresh(tab);
        }

        private void Refresh(InventoryTabCategory selected)
        {
            if (activeTabLabel != null)
            {
                activeTabLabel.text = InventoryTabCategoryRules.DisplayName(selected);
            }

            for (int i = 0; i < tabButtons.Length; i++)
            {
                Button button = tabButtons[i];
                if (button == null)
                {
                    continue;
                }

                if (tintButtons)
                {
                    ColorBlock colors = button.colors;
                    colors.normalColor = i == (int)selected ? selectedColor : normalColor;
                    colors.selectedColor = selectedColor;
                    button.colors = colors;
                }

                Image indicator = activeIndicators[i];
                if (indicator != null)
                {
                    indicator.gameObject.SetActive(i == (int)selected);
                }
            }
        }

        private void InitializeIndicators()
        {
            if (tabButtons == null)
            {
                return;
            }

            int count = Mathf.Min(tabButtons.Length, activeIndicators.Length);
            for (int i = 0; i < count; i++)
            {
                Button button = tabButtons[i];
                Transform indicator = button != null
                    ? button.transform.Find("Production Active Rail")
                    : null;
                activeIndicators[i] = indicator != null ? indicator.GetComponent<Image>() : null;
            }
        }

        private void FocusFirstSlot()
        {
            InventorySlotView view = inventory.GetVisibleSlotView(0);
            if (view != null && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(view.gameObject);
            }
        }

        /// <summary>Wires the tabs. Production UI header tabs draw their own selection, so they pass <paramref name="tint"/> false.</summary>
        public void Configure(InventoryV3Controller owner, Button[] buttons, Text label, bool tint)
        {
            inventory = owner;
            tabButtons = buttons;
            activeTabLabel = label;
            tintButtons = tint;
        }

#if UNITY_EDITOR
        public void EditorConfigure(InventoryV3Controller owner, Button[] buttons, Text label)
        {
            inventory = owner;
            tabButtons = buttons;
            activeTabLabel = label;
        }
#endif
    }
}
