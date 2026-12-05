using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// An enchantment an item can carry, one at a time: its bonus, whether it is permanent or has limited uses, which
    /// item categories accept it, what applying it costs, and the station type it needs.
    /// </summary>
    [CreateAssetMenu(fileName = "Inventory Enchantment", menuName = "Malbers/Inventory V3/Enchantment")]
    public sealed class InventoryEnchantmentDefinition : ScriptableObject
    {
        [SerializeField] private string enchantmentId;
        [SerializeField] private string displayName = "New Enchantment";
        [SerializeField] private Sprite icon;
        [SerializeField, TextArea(2, 4)] private string description;
        [Tooltip("Optional extra line at the bottom of its tooltip (mouse and keyboard), for example \"Quest item: keep this for the Smith\".")]
        [SerializeField, TextArea(1, 3)] private string tooltipNote;
        [SerializeField] private InventoryStatBlock stats = new InventoryStatBlock();
        [Tooltip("Permanent enchantments never run out. Otherwise the enchantment ends after Max Uses.")]
        [SerializeField] private bool permanent = true;
        [InventoryShowIf(nameof(permanent), InventoryShowWhen.NotSet)]
        [SerializeField, Min(1)] private int maxUses = 20;
        [Tooltip("Item categories that accept it. Empty accepts any enchantable item.")]
        [SerializeField] private List<InventoryItemCategory> validCategories = new List<InventoryItemCategory>();
        [SerializeField] private List<InventoryRecipeIngredient> materials = new List<InventoryRecipeIngredient>();
        [SerializeField] private List<InventoryCurrencyPrice> currencyCosts = new List<InventoryCurrencyPrice>();
        [Tooltip("Only stations of this type can apply it. Empty allows any station with the Enchant tab.")]
        [SerializeField] private InventoryStationType requiredStationType;

        [Header("Effects (optional)")]
        [Tooltip("Spawned on the item's world object while it is equipped, for example frost particles along a blade.")]
        [SerializeField] private GameObject equippedEffect;
        [Tooltip("Status effects hits with the enchanted item apply (for example Chilled).")]
        [SerializeField] private List<InventoryStatusEffectApplication> onHitEffects = new List<InventoryStatusEffectApplication>();
        [Tooltip("Status effects the wearer has while the enchanted item is equipped (for example Haste or Fortified).")]
        [SerializeField] private List<InventoryStatusEffectApplication> grantsWhileEquipped = new List<InventoryStatusEffectApplication>();
        [Tooltip("Resistances the wearer has while the enchanted item is equipped (for example Cold 60%).")]
        [SerializeField] private List<InventoryStatusResistance> statusResistances = new List<InventoryStatusResistance>();
        [Tooltip("When something happens (you hit, you are struck, you kill, your health is low, a hit would kill you), apply effects.")]
        [SerializeField] private List<InventoryStatusTrigger> triggers = new List<InventoryStatusTrigger>();
        [Tooltip("Extra damage against some targets (for example under 25% health, or Burning).")]
        [SerializeField] private List<InventoryBonusDamage> bonusDamage = new List<InventoryBonusDamage>();
        [Tooltip("The on-hit effects also jump to up to this many other targets near the one hit. 0 never chains.")]
        [SerializeField, Min(0)] private int chainTargets;
        [InventoryShowIf(nameof(chainTargets))]
        [SerializeField, Min(0.5f)] private float chainRadius = 5f;
        [Tooltip("Ranged weapons: projectiles each shot fires (1 is a normal shot). Odd numbers fan out evenly (3, 5, 7); an even number " +
                 "is rounded up. A shot still costs its normal ammo, and the extra projectiles can't be picked up again.")]
        [SerializeField, Min(1)] private int projectilesPerShot = 1;
        [Tooltip("Damage of each extra projectile, as a percent of the centre one.")]
        [SerializeField, Range(0f, 100f)] private float extraProjectileDamage = 60f;
        [Tooltip("Degrees between the centre projectile and the outermost ones.")]
        [SerializeField, Range(1f, 45f)] private float projectileSpread = 8f;

        [Tooltip("A spell it casts, for example a Cyclone flying out of every swing. When None, it casts nothing.")]
        [SerializeField] private InventoryEnchantmentSpell spell = new InventoryEnchantmentSpell();

        public string EnchantmentId => enchantmentId;
        public string DisplayName => displayName;
        public Sprite Icon => icon;
        public string Description => description;
        /// <summary>The designer's extra tooltip line, or empty.</summary>
        public string TooltipNote => tooltipNote ?? string.Empty;
        public InventoryStatBlock Stats => stats ?? (stats = new InventoryStatBlock());
        public bool Permanent => permanent;
        public int MaxUses => permanent ? 0 : Mathf.Max(1, maxUses);
        public IReadOnlyList<InventoryRecipeIngredient> Materials => materials;
        public IReadOnlyList<InventoryCurrencyPrice> CurrencyCosts => currencyCosts;
        public InventoryStationType RequiredStationType => requiredStationType;
        public GameObject EquippedEffect => equippedEffect;
        public IReadOnlyList<InventoryStatusEffectApplication> OnHitEffects => onHitEffects ?? (onHitEffects = new List<InventoryStatusEffectApplication>());
        public bool HasOnHitEffects => OnHitEffects.Any(value => value?.effect != null);
        public IReadOnlyList<InventoryStatusEffectApplication> GrantsWhileEquipped =>
            grantsWhileEquipped ?? (grantsWhileEquipped = new List<InventoryStatusEffectApplication>());
        public IReadOnlyList<InventoryStatusResistance> StatusResistances => statusResistances ?? (statusResistances = new List<InventoryStatusResistance>());
        public IReadOnlyList<InventoryStatusTrigger> Triggers => triggers ?? (triggers = new List<InventoryStatusTrigger>());
        public IReadOnlyList<InventoryBonusDamage> BonusDamage => bonusDamage ?? (bonusDamage = new List<InventoryBonusDamage>());
        public int ChainTargets => Mathf.Max(0, chainTargets);
        public float ChainRadius => Mathf.Max(0.5f, chainRadius);
        /// <summary>Projectiles each shot fires, rounded up to an odd number so they fan out evenly (1: a normal shot).</summary>
        public int ProjectilesPerShot => Multishot(projectilesPerShot);
        /// <summary>True when it makes a ranged weapon fire more than one projectile a shot.</summary>
        public bool IsMultishot => ProjectilesPerShot > 1;
        /// <summary>Damage of each extra projectile (0–1 of the centre one).</summary>
        public float ExtraProjectileDamage => Mathf.Clamp01(extraProjectileDamage / 100f);
        /// <summary>Degrees between the centre projectile and the outermost ones.</summary>
        public float ProjectileSpread => Mathf.Clamp(projectileSpread, 1f, 45f);
        /// <summary>The spell it casts (check <see cref="HasSpell"/>).</summary>
        public InventoryEnchantmentSpell Spell => spell ?? (spell = new InventoryEnchantmentSpell());
        /// <summary>True when it casts a spell.</summary>
        public bool HasSpell => Spell.IsSet;

        /// <summary>A projectile count rounded up to an odd number (an even count can't fan out evenly).</summary>
        public static int Multishot(int count) => count <= 1 ? 1 : count % 2 == 0 ? count + 1 : count;

        /// <summary>"Ranged: fires 3 projectiles a shot for one ammo. The extra ones deal 60% damage and can't be picked up." or empty.</summary>
        public string MultishotSentence => !IsMultishot ? string.Empty
            : InventoryLocalization.Format("inventory-v3.enchant.multishot", "Ranged: fires {0} projectiles a shot for one ammo. The extra ones deal {1}% damage and can't be picked up.",
                ProjectilesPerShot, Mathf.RoundToInt(ExtraProjectileDamage * 100f));

        /// <summary>True when hits with the enchanted item matter to it (on-hit effects, triggers, or bonus damage).</summary>
        public bool CaresAboutHits => HasOnHitEffects || BonusDamage.Count > 0 || Triggers.Any(value => value != null && value.HasEffects);

        /// <summary>True when it gives the wearer an effect or a resistance while the item is equipped.</summary>
        public bool HasSelfEffects => GrantsWhileEquipped.Any(value => value?.effect != null) ||
                                      StatusResistances.Any(value => value != null && (value.effect != null || !string.IsNullOrWhiteSpace(value.tag)));

        /// <summary>What the enchantment does besides its stats, in words ("Hits apply Chilled (100%). Grants Haste while equipped."), or empty.</summary>
        public string EffectSummary
        {
            get
            {
                var parts = new List<string>();
                if (IsMultishot) parts.Add(MultishotSentence);
                string hits = InventoryStatusEffectApplication.DescribeOnHit(OnHitEffects);
                if (!string.IsNullOrEmpty(hits)) parts.Add(hits);
                if (!string.IsNullOrEmpty(hits) && ChainTargets > 0)
                    parts.Add(InventoryLocalization.Format("inventory-v3.status.chain", "They also jump to up to {0} more within {1} m.", ChainTargets,
                        ChainRadius.ToString("0.#", System.Globalization.CultureInfo.CurrentCulture)));
                string bonus = InventoryBonusDamage.DescribeAll(BonusDamage);
                if (!string.IsNullOrEmpty(bonus)) parts.Add(bonus);
                string grants = InventoryStatusEffectApplication.DescribeGrants(GrantsWhileEquipped);
                if (!string.IsNullOrEmpty(grants)) parts.Add(grants);
                string when = InventoryStatusTrigger.DescribeAll(Triggers);
                if (!string.IsNullOrEmpty(when)) parts.Add(when);
                foreach (InventoryStatusResistance resistance in StatusResistances)
                    if (resistance != null && (resistance.effect != null || !string.IsNullOrWhiteSpace(resistance.tag))) parts.Add(resistance.Label);
                if (HasSpell) parts.Add(Spell.Describe());
                return string.Join(" ", parts);
            }
        }

        public bool Accepts(InventoryItemDefinition item) =>
            item != null && item.CanEnchant && (validCategories.Count == 0 || validCategories.Contains(item.Category)) &&
            (!IsMultishot || item.IsRangedWeapon) && // Multishot only means something on a weapon that fires
            Spell.Accepts(item); // spells by moment: swings and hits need a melee weapon, arrow hits a ranged one

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(enchantmentId)) enchantmentId = Guid.NewGuid().ToString("N");
        }

#if UNITY_EDITOR
        public void EditorSetData(string id, string title, string text, InventoryStatBlock bonus, bool isPermanent, int uses,
            IEnumerable<InventoryItemCategory> categories = null, IEnumerable<InventoryRecipeIngredient> ingredients = null,
            IEnumerable<InventoryCurrencyPrice> costs = null, InventoryStationType station = null, Sprite sprite = null)
        {
            enchantmentId = id;
            displayName = title;
            description = text;
            stats = bonus ?? new InventoryStatBlock();
            permanent = isPermanent;
            maxUses = Mathf.Max(1, uses);
            validCategories = new List<InventoryItemCategory>(categories ?? Enumerable.Empty<InventoryItemCategory>());
            materials = new List<InventoryRecipeIngredient>(ingredients ?? Enumerable.Empty<InventoryRecipeIngredient>());
            currencyCosts = new List<InventoryCurrencyPrice>(costs ?? Enumerable.Empty<InventoryCurrencyPrice>());
            requiredStationType = station;
            icon = sprite;
        }

        public void EditorSetEffects(GameObject equipped, IEnumerable<InventoryStatusEffectApplication> onHit)
        {
            equippedEffect = equipped;
            onHitEffects = new List<InventoryStatusEffectApplication>(onHit ?? Enumerable.Empty<InventoryStatusEffectApplication>());
        }

        /// <summary>Sets the triggers, bonus damage rules, and chain.</summary>
        public void EditorSetTriggers(IEnumerable<InventoryStatusTrigger> values, IEnumerable<InventoryBonusDamage> bonus = null, int chain = 0, float radius = 5f)
        {
            triggers = new List<InventoryStatusTrigger>(values ?? Enumerable.Empty<InventoryStatusTrigger>());
            bonusDamage = new List<InventoryBonusDamage>(bonus ?? Enumerable.Empty<InventoryBonusDamage>());
            chainTargets = Mathf.Max(0, chain);
            chainRadius = Mathf.Max(0.5f, radius);
        }

        /// <summary>Sets Multishot: projectiles a shot, the extra ones' damage (percent), and the spread (degrees).</summary>
        public void EditorSetMultishot(int count, float extraDamagePercent = 60f, float spread = 8f)
        {
            projectilesPerShot = Mathf.Max(1, count);
            extraProjectileDamage = Mathf.Clamp(extraDamagePercent, 0f, 100f);
            projectileSpread = Mathf.Clamp(spread, 1f, 45f);
        }

        /// <summary>Sets what the wearer gets while the enchanted item is equipped.</summary>
        public void EditorSetSelfEffects(IEnumerable<InventoryStatusEffectApplication> grants, IEnumerable<InventoryStatusResistance> resistances)
        {
            grantsWhileEquipped = new List<InventoryStatusEffectApplication>(grants ?? Enumerable.Empty<InventoryStatusEffectApplication>());
            statusResistances = new List<InventoryStatusResistance>(resistances ?? Enumerable.Empty<InventoryStatusResistance>());
        }
#endif
    }
}
