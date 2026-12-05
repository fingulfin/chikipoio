using UnityEngine;
using UnityEngine.UI;
using Text = TMPro.TMP_Text;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Reusable pooled label shown over a nearby world item pickup: icon, rarity-coloured name,
    /// quantity, and — only on the active (nearest) pickup — a device-aware button prompt. The label
    /// owns its own fade/scale animation (driven each frame by the controller) so pickups can appear,
    /// emphasise, and dismiss smoothly. It is purely presentational and never touches inventory state.
    /// </summary>
    [InventoryDescription("World label for an item: icon, name, quantity and prompt", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryWorldPromptLabel : MonoBehaviour
    {
        [SerializeField] private RectTransform root;
        [SerializeField] private Image icon;
        [SerializeField] private Text label;
        [SerializeField] private Text quantity;
        [SerializeField] private GameObject promptBadge;
        [InventoryShowIf(nameof(promptBadge))]
        [SerializeField] private Text promptGlyph;
        [SerializeField] private Image stripe;
        [SerializeField] private Text facts;

        private CanvasGroup group;
        private float currentAlpha;
        private float targetAlpha;
        private float currentScale = 1f;
        private float targetScale = 1f;
        private bool closing;
        private InventoryItemDefinition boundItem;
        private int boundAmount = -1;
        private int boundDurability = -1;

        public RectTransform Root => root != null ? root : (RectTransform)transform;
        public bool IsClosing => closing;
        public string FactsText => facts != null ? facts.text : string.Empty;

        private void EnsureGroup()
        {
            if (group != null) return;
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
        }

        private Image promptIcon;

        /// <summary>The controller or key icon shown instead of the glyph text, if any.</summary>
        public Sprite PromptIcon => promptIcon != null && promptIcon.gameObject.activeSelf ? promptIcon.sprite : null;

        /// <summary>Shows the interact button's icon on the badge (null: the glyph text instead).</summary>
        public void SetPromptIcon(Sprite sprite)
        {
            if (promptBadge == null) return;
            if (sprite != null && promptIcon == null)
            {
                var go = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                var rect = (RectTransform)go.transform;
                rect.SetParent(promptBadge.transform, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                RectTransform badge = (RectTransform)promptBadge.transform;
                float size = Mathf.Max(badge.rect.height, 24f) * 1.35f;
                rect.sizeDelta = new Vector2(size, size);
                promptIcon = go.GetComponent<Image>();
                promptIcon.preserveAspect = true;
                promptIcon.raycastTarget = false;
            }
            bool hasIcon = sprite != null;
            if (promptIcon != null)
            {
                promptIcon.gameObject.SetActive(hasIcon);
                if (hasIcon) promptIcon.sprite = sprite;
            }
            Image chip = promptBadge.GetComponent<Image>();
            if (chip != null) chip.enabled = !hasIcon;
            if (promptGlyph != null) promptGlyph.enabled = !hasIcon;
        }

        public void Bind(InventoryItemDefinition item, int amount, bool active, string glyph, Color nameColor) =>
            Bind(item, amount, active, glyph, nameColor, -1);

        /// <summary>Binds the label; a <paramref name="durability"/> below zero hides the durability fact.</summary>
        public void Bind(InventoryItemDefinition item, int amount, bool active, string glyph, Color nameColor, int durability)
        {
            if (item == null) return;
            if (promptBadge != null) promptBadge.SetActive(active);
            if (active && promptGlyph != null) promptGlyph.text = glyph;
            if (stripe != null) stripe.color = nameColor;
            else if (label != null) label.color = nameColor;
            // Text is rebuilt only when the pickup changes, so a standing label costs nothing per scan.
            if (item == boundItem && amount == boundAmount && durability == boundDurability) return;
            boundItem = item;
            boundAmount = amount;
            boundDurability = durability;
            if (icon != null)
            {
                icon.sprite = item.Icon;
                icon.enabled = item.Icon != null;
                icon.preserveAspect = true;
            }
            if (label != null)
            {
                label.text = string.IsNullOrWhiteSpace(item.DisplayName) ? item.name : item.DisplayName;
            }
            if (facts != null) facts.text = Facts(item, amount, durability);
            if (quantity != null) quantity.text = amount > 1 ? $"×{amount}" : string.Empty;
        }

        /// <summary>"Rare · Weapon · 4 kg · 72 / 100": rarity, category, weight of the stack, and durability when it has one.</summary>
        public static string Facts(InventoryItemDefinition item, int amount, int durability)
        {
            if (item == null) return string.Empty;
            string category = System.Text.RegularExpressions.Regex.Replace(item.Category.ToString(), "(\\B[A-Z])", " $1");
            string text = InventoryLocalization.Format("inventory-v3.pickup.facts", "{0} · {1} · {2:0.#} kg",
                item.Rarity, category, item.Weight * Mathf.Max(1, amount));
            if (item.UsesDurability && durability >= 0)
                text += InventoryLocalization.Format("inventory-v3.pickup.durability", " · {0} / {1}", durability, item.MaxDurability);
            return text;
        }

        /// <summary>Reactivate the label for a newly nearby pickup and start its appear animation.</summary>
        public void Appear(float scale)
        {
            EnsureGroup();
            closing = false;
            targetAlpha = 1f;
            currentAlpha = 0f;
            targetScale = scale;
            currentScale = scale * 0.8f;
            gameObject.SetActive(true);
            ApplyVisual();
        }

        public void SetTargets(float alpha, float scale)
        {
            targetAlpha = alpha;
            targetScale = scale;
        }

        public void BeginClose()
        {
            closing = true;
            targetAlpha = 0f;
        }

        public void SetScreenPosition(Vector3 screenPosition)
        {
            Root.position = new Vector3(screenPosition.x, screenPosition.y, 0f);
        }

        /// <summary>
        /// Advance the fade/scale animation. Returns false once a closing label has fully faded, so the
        /// controller can retire it back to the pool.
        /// </summary>
        public bool Animate(float deltaTime, bool reducedMotion, float speed)
        {
            EnsureGroup();
            if (reducedMotion || speed <= 0f)
            {
                currentAlpha = targetAlpha;
                currentScale = targetScale;
            }
            else
            {
                currentAlpha = Mathf.MoveTowards(currentAlpha, targetAlpha, speed * deltaTime);
                currentScale = Mathf.MoveTowards(currentScale, targetScale, speed * deltaTime);
            }

            ApplyVisual();

            if (closing && currentAlpha <= 0.02f)
            {
                closing = false;
                gameObject.SetActive(false);
                return false;
            }

            return true;
        }

        public void HideImmediate()
        {
            EnsureGroup();
            closing = false;
            currentAlpha = 0f;
            targetAlpha = 0f;
            group.alpha = 0f;
            gameObject.SetActive(false);
        }

        private void ApplyVisual()
        {
            if (group != null) group.alpha = currentAlpha;
            Root.localScale = new Vector3(currentScale, currentScale, 1f);
        }

        /// <summary>Configures a production UI label card.</summary>
        public void Configure(RectTransform labelRoot, Image itemIcon, Text nameText, Text quantityText, GameObject badge,
            Text glyphText, Image rarityStripe, Text factsText)
        {
            root = labelRoot;
            icon = itemIcon;
            label = nameText;
            quantity = quantityText;
            promptBadge = badge;
            promptGlyph = glyphText;
            stripe = rarityStripe;
            facts = factsText;
        }

#if UNITY_EDITOR
        public void EditorConfigure(RectTransform labelRoot, Image itemIcon, Text nameText,
            Text quantityText, GameObject badge, Text glyphText)
        {
            root = labelRoot;
            icon = itemIcon;
            label = nameText;
            quantity = quantityText;
            promptBadge = badge;
            promptGlyph = glyphText;
        }
#endif
    }
}
