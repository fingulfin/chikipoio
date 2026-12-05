using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Project-wide loot settings: the loot bag used when nothing else is set, rarity beacons, the drop burst, and hold to
    /// take all. One ships in a Resources folder, so loot works without any setup; assign your own copy on
    /// <see cref="Override"/> (or replace the shipped one) to change it.
    /// </summary>
    public sealed class InventoryLootSettings : ScriptableObject
    {
        public const string ResourcePath = "InventoryV3LootSettings";

        [Header("Bags")]
        [Tooltip("The bag loot drops into when a Loot Drop or spawner has no bag of its own.")]
        [SerializeField] private InventoryLootBag lootBagPrefab;
        [Tooltip("Other bag prefabs your spawners use, so dropped bags come back looking the same after a reload.")]
        [SerializeField] private List<InventoryLootBag> otherBagPrefabs = new List<InventoryLootBag>();
        [Tooltip("Used by random upgrades that pick \"any valid\" gem or enchantment. Empty: the scene's item stats rules.")]
        [SerializeField] private InventoryModificationCatalog modificationCatalog;

        [Header("Rarity beacons")]
        [SerializeField] private bool beacons = true;
        [InventoryShowIf(nameof(beacons))]
        [SerializeField] private bool uncommonGlow = true;
        [InventoryShowIf(nameof(beacons))]
        [SerializeField] private bool rareBeam = true;
        [InventoryShowIf(nameof(beacons))]
        [SerializeField] private bool epicBeam = true;
        [InventoryShowIf(nameof(beacons))]
        [SerializeField] private bool legendaryBeam = true;
        [Tooltip("How strong the glow and beam are. 1 is the default; 2 is twice as bright.")]
        [InventoryShowIf(nameof(beacons))]
        [SerializeField, Range(0.1f, 3f)] private float strength = 1f;
        [Tooltip("How wide the ground glow is compared with the item.")]
        [InventoryShowIf(nameof(beacons))]
        [SerializeField, Range(0.3f, 3f)] private float glowSize = 1f;
        [Tooltip("How thick the beam is.")]
        [InventoryShowIf(nameof(beacons))]
        [SerializeField, Range(0.3f, 3f)] private float beamWidth = 1f;
        [Tooltip("On: the colours of the active inventory theme's rarities. Off: the colours below.")]
        [InventoryShowIf(nameof(beacons))]
        [SerializeField] private bool useThemeColours = true;
        [InventoryShowIf(nameof(beacons))]
        [InventoryShowIf(nameof(useThemeColours), InventoryShowWhen.NotSet)]
        [InventoryShowIf(nameof(uncommonGlow))]
        [SerializeField] private Color uncommonColour = new Color(0.44f, 0.76f, 0.4f);
        [InventoryShowIf(nameof(beacons))]
        [InventoryShowIf(nameof(useThemeColours), InventoryShowWhen.NotSet)]
        [SerializeField] private Color rareColour = new Color(0.44f, 0.7f, 0.79f);
        [InventoryShowIf(nameof(beacons))]
        [InventoryShowIf(nameof(useThemeColours), InventoryShowWhen.NotSet)]
        [SerializeField] private Color epicColour = new Color(0.71f, 0.55f, 0.94f);
        [InventoryShowIf(nameof(beacons))]
        [InventoryShowIf(nameof(useThemeColours), InventoryShowWhen.NotSet)]
        [SerializeField] private Color legendaryColour = new Color(0.95f, 0.63f, 0.29f);
        [InventoryShowIf(nameof(beacons))]
        [SerializeField, Min(0.5f)] private float beamHeight = 2.6f;
        [InventoryShowIf(nameof(beacons))]
        [InventoryShowIf(nameof(legendaryBeam))]
        [SerializeField, Min(0.5f)] private float legendaryBeamHeight = 4.2f;
        [Tooltip("Played once when a Legendary item lands.")]
        [InventoryShowIf(nameof(beacons))]
        [SerializeField] private AudioClip legendarySound;
        [InventoryShowIf(nameof(beacons))]
        [InventoryShowIf(nameof(legendarySound))]
        [SerializeField, Range(0f, 1f)] private float legendaryVolume = 0.55f;
        [Tooltip("The most beacons shown at once. The nearest to the player win.")]
        [InventoryShowIf(nameof(beacons))]
        [SerializeField, Min(0)] private int maxBeacons = 16;
        [InventoryShowIf(nameof(beacons))]
        [SerializeField] private Material glowMaterial;
        [InventoryShowIf(nameof(beacons))]
        [SerializeField] private Material beamMaterial;

        [Header("World effects")]
        [Tooltip("Played where an item or currency is picked up, in the item's rarity colour. Empty plays nothing.")]
        [SerializeField] private GameObject pickupEffect;
        [Tooltip("Played where each piece of dropped loot lands. Empty plays nothing.")]
        [SerializeField] private GameObject landingEffect;
        [Tooltip("Played once where a Legendary item lands, with the Legendary sound. Empty plays nothing.")]
        [SerializeField] private GameObject legendaryEffect;
        [Tooltip("Looping glints around Epic and Legendary beacons, in the rarity colour. Empty shows none.")]
        [SerializeField] private GameObject beaconGlints;

        [Header("Drop burst")]
        [SerializeField, Min(0.05f)] private float burstDuration = 0.6f;
        [SerializeField, Min(0f)] private float arcHeight = 1.4f;
        [Tooltip("How far loot spreads when a Loot Drop or spawner doesn't say.")]
        [SerializeField, Min(0f)] private float scatterRadius = 1.5f;
        [Tooltip("What loot can land on.")]
        [SerializeField] private LayerMask groundLayers = 1;

        [Header("Hold to take all")]
        [Tooltip("How long interact is held on a bag or body to take everything. 0 turns hold to take all off.")]
        [SerializeField, Min(0f)] private float holdToTakeAll = 0.5f;

        private static InventoryLootSettings loaded;

        /// <summary>Set from code to use your own settings everywhere.</summary>
        public static InventoryLootSettings Override { get; set; }

        /// <summary>The settings in use: <see cref="Override"/>, else the shipped Resources asset, else defaults.</summary>
        public static InventoryLootSettings Active
        {
            get
            {
                if (Override != null) return Override;
                if (loaded == null) loaded = Resources.Load<InventoryLootSettings>(ResourcePath);
                if (loaded == null)
                {
                    loaded = CreateInstance<InventoryLootSettings>();
                    loaded.hideFlags = HideFlags.DontSave;
                }
                return loaded;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Override = null;
            loaded = null;
        }

        public InventoryLootBag LootBagPrefab => lootBagPrefab;
        public IReadOnlyList<InventoryLootBag> OtherBagPrefabs => otherBagPrefabs;
        public InventoryModificationCatalog ModificationCatalog => modificationCatalog;
        public bool Beacons => beacons;
        public float BeamHeight => beamHeight;
        public float Strength => strength;
        public float GlowSize => glowSize;
        public float BeamWidth => beamWidth;
        public bool UseThemeColours => useThemeColours;

        /// <summary>A rarity's beacon colour: the theme's, or the one set here when theme colours are off.</summary>
        public Color ColourFor(InventoryItemRarity rarity, InventoryUITheme theme)
        {
            if (useThemeColours) return InventoryUIKitPalette.Rarity(theme, rarity);
            switch (rarity)
            {
                case InventoryItemRarity.Uncommon: return uncommonColour;
                case InventoryItemRarity.Rare: return rareColour;
                case InventoryItemRarity.Epic: return epicColour;
                case InventoryItemRarity.Legendary: return legendaryColour;
                default: return Color.white;
            }
        }
        public float LegendaryBeamHeight => legendaryBeamHeight;
        public GameObject PickupEffect => pickupEffect;
        public GameObject LandingEffect => landingEffect;
        public GameObject LegendaryEffect => legendaryEffect;
        public GameObject BeaconGlints => beaconGlints;
        public AudioClip LegendarySound => legendarySound;
        public float LegendaryVolume => legendaryVolume;
        public int MaxBeacons => maxBeacons;
        public Material GlowMaterial => glowMaterial;
        public Material BeamMaterial => beamMaterial;
        public float BurstDuration => burstDuration;
        public float ArcHeight => arcHeight;
        public float ScatterRadius => scatterRadius;
        public LayerMask GroundLayers => groundLayers;
        public float HoldToTakeAll => holdToTakeAll;

        /// <summary>The beacon a rarity gets: none, a ground glow, or a glow and a beam.</summary>
        public InventoryLootBeaconStyle BeaconFor(InventoryItemRarity rarity)
        {
            if (!beacons) return InventoryLootBeaconStyle.None;
            switch (rarity)
            {
                case InventoryItemRarity.Uncommon: return uncommonGlow ? InventoryLootBeaconStyle.Glow : InventoryLootBeaconStyle.None;
                case InventoryItemRarity.Rare: return rareBeam ? InventoryLootBeaconStyle.Beam : InventoryLootBeaconStyle.Glow;
                case InventoryItemRarity.Epic: return epicBeam ? InventoryLootBeaconStyle.Beam : InventoryLootBeaconStyle.Glow;
                case InventoryItemRarity.Legendary: return legendaryBeam ? InventoryLootBeaconStyle.TallBeam : InventoryLootBeaconStyle.Glow;
                default: return InventoryLootBeaconStyle.None;
            }
        }

        /// <summary>A bag prefab's save key: "default" for the shipped bag, else the prefab's name.</summary>
        public string KeyFor(InventoryLootBag prefab) =>
            prefab == null || prefab == lootBagPrefab ? "default" : prefab.name;

        public InventoryLootBag PrefabFor(string key)
        {
            if (!string.IsNullOrEmpty(key) && key != "default")
                foreach (InventoryLootBag prefab in otherBagPrefabs)
                    if (prefab != null && prefab.name == key) return prefab;
            return lootBagPrefab;
        }

#if UNITY_EDITOR
        public void EditorConfigure(InventoryLootBag bag, InventoryModificationCatalog catalog, Material glow, Material beam, AudioClip legendary)
        {
            lootBagPrefab = bag;
            modificationCatalog = catalog;
            glowMaterial = glow;
            beamMaterial = beam;
            legendarySound = legendary;
        }

        public void EditorRegisterBagPrefab(InventoryLootBag prefab)
        {
            if (prefab != null && prefab != lootBagPrefab && !otherBagPrefabs.Contains(prefab)) otherBagPrefabs.Add(prefab);
        }
#endif
    }

    public enum InventoryLootBeaconStyle
    {
        None,
        Glow,
        Beam,
        TallBeam
    }
}
