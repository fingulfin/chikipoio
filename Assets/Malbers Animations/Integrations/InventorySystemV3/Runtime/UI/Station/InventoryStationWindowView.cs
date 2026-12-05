using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// References to the parts of the generated station window. <see cref="InventoryStationWindowBuilder"/> creates the
    /// hierarchy (in the editor for the production prefab, or at runtime when the window has not been baked).
    /// </summary>
    [InventoryDescription("Parts of the generated station window", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryStationWindowView : MonoBehaviour, IInventoryThemeable
    {
        public InventoryUITheme theme;

        public void ApplyTheme(InventoryUITheme value) => theme = value;

        [Header("Header")]
        public RectTransform window;
        public TMP_Text title;
        public TMP_Text subtitle;
        public RectTransform tabsRoot;
        public TMP_Text balance;
        public Button closeButton;

        [Header("List")]
        public Button[] filterChips;
        public ScrollRect listScroll;
        public RectTransform listContent;
        public TMP_Text listEmpty;

        [Header("Queue")]
        public RectTransform queueRoot;
        public TMP_Text queueTitle;
        public Button collectButton;
        public TMP_Text collectLabel;
        public RectTransform queueRowsRoot;
        public TMP_Text queueEmpty;
        public InventoryUINavigationGroup queueGroup;

        [Header("Detail")]
        public TMP_Text meta;
        public Button pinChip;
        public TMP_Text pinChipLabel;
        public Image pinChipDiamond;
        public Image accentBar;
        public Image iconFrame;
        public Image icon;
        public TMP_Text detailTitle;
        public TMP_Text description;
        public TMP_Text ingredientsLabel;
        public RectTransform ingredientsRoot;
        public TMP_Text outputsLabel;
        public RectTransform outputsRoot;
        public TMP_Text facts;
        public GameObject reasonBox;
        public TMP_Text reasonText;

        [Header("Minigame")]
        public GameObject minigameRoot;
        public RectTransform minigameTrack;
        public RectTransform perfectZone;
        public RectTransform marker;
        public TMP_Text minigameHint;

        [Header("Footer")]
        public Button quantityMinus;
        public Button quantityPlus;
        public Button quantityMax;
        public TMP_Text quantityValue;
        public TMP_Text costText;
        public InventoryHoldButton craftButton;
        public TMP_Text craftLabel;

        [Header("Navigation")]
        public InventoryPromptBar promptBar;
        public InventoryFocusFrame focusFrame;
        public InventoryUINavigationGroup chipsGroup;
        public InventoryUINavigationGroup listGroup;
        public InventoryUINavigationGroup footerGroup;

        public bool IsBuilt => window != null && listContent != null && craftButton != null;
    }
}
