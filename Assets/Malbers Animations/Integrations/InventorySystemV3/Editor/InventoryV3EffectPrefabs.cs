using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// The shipped particle effects the status effects and enchantments use: auras on a blade or body, bursts when an
    /// effect lands (a small variant for effects that only change the player), the poison cloud and the world effects.
    /// Each style is the effect's data (colours, family, how its pieces move) and where its prefabs live. The prefabs,
    /// textures (Art/Particles/Polished) and materials (Data/Materials/Polished) ship ready-made; a missing one is restored
    /// by re-importing Inventory V3. Bloom-Ready Effects makes the hot cores and glows shine under a Bloom post-process.
    /// </summary>
    public static class InventoryV3EffectPrefabs
    {
        private static readonly string Root = InventoryV3QuestForgeThemeAssets.Root;
        public static readonly string MaterialFolder = Root + "/Data/Materials";
        public static readonly string TextureFolder = Root + "/Art/Particles";
        public static readonly string Folder = Root + "/Prefabs/Effects";

        /// <summary>How a burst throws its particles.</summary>
        public enum BurstShape { Sphere, Ring, Rise, Fall, Hands, Spiral, Expand }

        /// <summary>How one family of effects looks: its colours, its particle shape, and how its particles move.</summary>
        public sealed class Style
        {
            public string Name;
            public Color A, B;
            public float Gravity = -0.04f;      // negative drifts up (frost, magic); positive falls (blood)
            public float Rate = 110f;
            public Vector2 Size = new Vector2(0.025f, 0.075f);
            public Vector2 Speed = new Vector2(0.02f, 0.14f);
            public float SparkleRate = 30f;
            public float MistRate = 22f;
            public float MistAlpha = 0.4f;
            public float Noise = 0.12f;
            public int BurstCount = 30;
            public float BurstGravity = 0.4f;
            // Shapes and blending (Art/Particles). Null uses the soft dot.
            public string Texture;
            public Vector2Int Tiles = Vector2Int.one;
            public bool Animate;                // play the tiles as a flipbook (else each particle picks one)
            public bool AlphaBlend;             // solid things (smoke, rock, leaves) instead of glowing light
            public string SparkTexture = "Particle_Spark";
            public string MistTexture;
            public Vector2Int MistTiles = Vector2Int.one;
            public bool MistAlphaBlend;
            public Vector2 BurstSize = new Vector2(0.03f, 0.08f);
            public Vector2 BurstSpeed = new Vector2(1f, 3f);
            public BurstShape Shape = BurstShape.Sphere;
            /// <summary>Only a burst is built (no looping aura).</summary>
            public bool BurstOnly;
            // The toon look (Art/Particles/Toon): which recipe of layers, the main shape, and optional extras.
            public ToonFamily Family = ToonFamily.Arcane;
            public string ToonShape;
            /// <summary>Flat colour bands for fire-like puffs, hottest first. Null uses colours A and B.</summary>
            public Color[] ToonRamp;
            public float ToonScale = 1f;
            /// <summary>A second shape some styles add (Reborn's feathers).</summary>
            public string ToonAccent;
            /// <summary>The fire family's smoke colour. Clear uses dark grey.</summary>
            public Color ToonSmoke;
            /// <summary>A fixed emitter box (the campfire, beacon glints) instead of one fitted to what it sits on.</summary>
            public Vector3 EmitBox;
        }

        /// <summary>Which toon recipe a style uses: its layers, flash and shockwave.</summary>
        public enum ToonFamily { Fire, Ice, Cloud, Liquid, Electric, Arcane, Boon, Guard, Impact }

        private const string Smoke2x2 = "SmokeCloud_Particle";

        // Toon colour bands, hottest first (declared before the styles that use them).
        private static readonly Color[] FireRamp =
            { new Color(1f, 0.97f, 0.72f), new Color(1f, 0.8f, 0.18f), new Color(1f, 0.45f, 0.08f), new Color(0.78f, 0.14f, 0.07f) };
        private static readonly Color[] RageRamp =
            { new Color(1f, 0.85f, 0.6f), new Color(1f, 0.45f, 0.25f), new Color(0.85f, 0.12f, 0.1f), new Color(0.45f, 0.05f, 0.08f) };
        private static readonly Color[] RebornRamp =
            { new Color(1f, 1f, 0.85f), new Color(1f, 0.85f, 0.35f), new Color(1f, 0.55f, 0.15f), new Color(0.9f, 0.3f, 0.1f) };
        private static readonly Color[] HolyRamp = { new Color(1f, 1f, 0.9f), new Color(1f, 0.92f, 0.6f), new Color(1f, 0.8f, 0.35f) };
        private static readonly Color[] DoomRamp = { new Color(0.75f, 0.5f, 1f), new Color(0.5f, 0.25f, 0.8f), new Color(0.25f, 0.08f, 0.4f) };

        public static readonly Style Frost = new Style
        {
            Name = "Frost", A = new Color(0.72f, 0.9f, 1f), B = new Color(0.42f, 0.72f, 1f), Texture = "Particle_Snowflake",
            Size = new Vector2(0.04f, 0.1f), BurstSize = new Vector2(0.06f, 0.14f),
            Family = ToonFamily.Ice, ToonShape = "Toon_Snowflake"
        };
        public static readonly Style Fire = new Style
        {
            Name = "Fire", A = new Color(1f, 0.78f, 0.3f), B = new Color(1f, 0.35f, 0.1f), Gravity = -0.35f, Rate = 90f,
            Speed = new Vector2(0.1f, 0.35f), SparkleRate = 18f, MistAlpha = 0.28f, BurstGravity = -0.2f,
            Texture = "Particle_Fire_4x4", Tiles = new Vector2Int(4, 4), Animate = true,
            Size = new Vector2(0.08f, 0.18f), BurstSize = new Vector2(0.12f, 0.26f), Shape = BurstShape.Rise,
            Family = ToonFamily.Fire, ToonShape = "Toon_Puff_2x2", ToonRamp = FireRamp
        };
        public static readonly Style Poison = new Style
        {
            Name = "Poison", A = new Color(0.62f, 0.95f, 0.35f), B = new Color(0.3f, 0.7f, 0.2f), Gravity = -0.08f, Rate = 45f,
            Size = new Vector2(0.04f, 0.1f), SparkleRate = 8f, MistAlpha = 0.45f, MistRate = 28f, Texture = "Particle_Droplet",
            BurstSize = new Vector2(0.05f, 0.11f),
            Family = ToonFamily.Liquid, ToonShape = "Toon_Droplet"
        };
        public static readonly Style Shock = new Style
        {
            Name = "Shock", A = new Color(1f, 0.96f, 0.55f), B = new Color(0.6f, 0.8f, 1f), Gravity = 0f, Rate = 70f,
            Speed = new Vector2(0.3f, 0.9f), SparkleRate = 60f, MistAlpha = 0.15f, Noise = 0.6f, BurstCount = 45, BurstGravity = 0f,
            Texture = "Particle_Spark", Size = new Vector2(0.04f, 0.1f), BurstSize = new Vector2(0.06f, 0.14f),
            Family = ToonFamily.Electric, ToonShape = "Toon_Bolt"
        };
        public static readonly Style Blood = new Style
        {
            Name = "Blood", A = new Color(0.8f, 0.08f, 0.1f), B = new Color(0.45f, 0.02f, 0.05f), Gravity = 1f, Rate = 20f,
            Size = new Vector2(0.03f, 0.06f), SparkleRate = 0f, MistAlpha = 0f, MistRate = 0f, BurstCount = 24, BurstGravity = 1.2f,
            Texture = "Particle_Droplet", AlphaBlend = true, BurstSize = new Vector2(0.04f, 0.09f),
            Family = ToonFamily.Liquid, ToonShape = "Toon_Droplet"
        };
        public static readonly Style Curse = new Style
        {
            Name = "Curse", A = new Color(0.75f, 0.5f, 1f), B = new Color(0.4f, 0.2f, 0.7f), Gravity = -0.05f, Rate = 40f,
            SparkleRate = 10f, MistAlpha = 0.35f, Texture = "Particle_Wisp", Size = new Vector2(0.06f, 0.14f),
            BurstSize = new Vector2(0.1f, 0.2f), Shape = BurstShape.Spiral, BurstSpeed = new Vector2(0.4f, 1f),
            Family = ToonFamily.Arcane, ToonShape = "Toon_Swirl"
        };
        public static readonly Style Haste = new Style
        {
            Name = "Haste", A = new Color(0.55f, 0.95f, 1f), B = new Color(0.9f, 1f, 1f), Gravity = -0.1f, Rate = 40f,
            Speed = new Vector2(0.2f, 0.5f), SparkleRate = 25f, MistAlpha = 0f, MistRate = 0f, BurstSpeed = new Vector2(2.5f, 4.5f), BurstSize = new Vector2(0.06f, 0.12f), BurstCount = 36,
            Family = ToonFamily.Boon, ToonShape = "Toon_Dot"
        };
        public static readonly Style Regeneration = new Style
        {
            Name = "Regen", A = new Color(0.55f, 1f, 0.6f), B = new Color(0.9f, 1f, 0.6f), Gravity = -0.2f, Rate = 30f,
            Speed = new Vector2(0.05f, 0.2f), SparkleRate = 15f, MistAlpha = 0.15f, Texture = "Particle_Leaf", AlphaBlend = true,
            Size = new Vector2(0.05f, 0.1f), BurstSize = new Vector2(0.07f, 0.13f), Shape = BurstShape.Rise, BurstSpeed = new Vector2(0.4f, 1.2f),
            Family = ToonFamily.Boon, ToonShape = "Toon_Leaf"
        };

        // Styles for the later effects.
        public static readonly Style Rage = new Style
        {
            Name = "Rage", A = new Color(1f, 0.45f, 0.25f), B = new Color(0.85f, 0.12f, 0.1f), Gravity = -0.25f, Rate = 60f,
            Speed = new Vector2(0.08f, 0.3f), SparkleRate = 12f, MistAlpha = 0.2f, BurstGravity = -0.3f,
            Texture = "Particle_Fire_4x4", Tiles = new Vector2Int(4, 4), Animate = true,
            Size = new Vector2(0.07f, 0.15f), BurstSize = new Vector2(0.1f, 0.22f), Shape = BurstShape.Rise,
            Family = ToonFamily.Fire, ToonShape = "Toon_Puff_2x2", ToonRamp = RageRamp, ToonSmoke = new Color(0.2f, 0.12f, 0.14f)
        };
        public static readonly Style Stone = new Style
        {
            Name = "Stone", A = new Color(0.72f, 0.7f, 0.66f), B = new Color(0.48f, 0.46f, 0.44f), Gravity = 0.6f, Rate = 35f,
            Size = new Vector2(0.03f, 0.07f), SparkleRate = 0f, MistAlpha = 0.3f, MistRate = 16f, BurstCount = 36, BurstGravity = 1f,
            Texture = "Particle_RockChips_2x2", Tiles = new Vector2Int(2, 2), AlphaBlend = true, BurstSize = new Vector2(0.05f, 0.1f),
            MistTexture = Smoke2x2, MistTiles = new Vector2Int(2, 2), MistAlphaBlend = true,
            Family = ToonFamily.Guard, ToonShape = "Toon_Rock_2x2"
        };
        public static readonly Style Guard = new Style
        {
            Name = "Guard", A = new Color(0.82f, 0.9f, 1f), B = new Color(0.62f, 0.72f, 0.86f), Gravity = -0.05f, Rate = 30f,
            SparkleRate = 28f, MistAlpha = 0.1f, Texture = "Particle_Spark", Size = new Vector2(0.04f, 0.09f),
            BurstSize = new Vector2(0.05f, 0.1f), Shape = BurstShape.Ring, BurstSpeed = new Vector2(1.6f, 1.8f),
            Family = ToonFamily.Guard, ToonShape = "Toon_Star"
        };
        public static readonly Style Dust = new Style
        {
            Name = "Dust", A = new Color(0.72f, 0.66f, 0.58f), B = new Color(0.5f, 0.46f, 0.42f), Gravity = 0.15f, Rate = 25f,
            Speed = new Vector2(0.01f, 0.06f), SparkleRate = 0f, MistAlpha = 0.35f, Texture = Smoke2x2, Tiles = new Vector2Int(2, 2),
            AlphaBlend = true, Size = new Vector2(0.12f, 0.25f), BurstSize = new Vector2(0.18f, 0.35f), BurstCount = 16,
            BurstSpeed = new Vector2(0.3f, 0.9f), MistTexture = Smoke2x2, MistTiles = new Vector2Int(2, 2), MistAlphaBlend = true,
            Family = ToonFamily.Cloud, ToonShape = "Toon_Puff_2x2"
        };
        public static readonly Style Luck = new Style
        {
            Name = "Luck", A = new Color(0.55f, 1f, 0.5f), B = new Color(1f, 0.9f, 0.45f), Gravity = -0.12f, Rate = 25f,
            SparkleRate = 40f, MistAlpha = 0f, MistRate = 0f, Texture = "Particle_Clover", AlphaBlend = true, SparkTexture = "Particle_Glint",
            Size = new Vector2(0.06f, 0.12f), BurstSize = new Vector2(0.11f, 0.19f), Shape = BurstShape.Rise, BurstSpeed = new Vector2(0.6f, 1.6f),
            Family = ToonFamily.Boon, ToonShape = "Toon_Clover"
        };
        public static readonly Style Mind = new Style
        {
            Name = "Mind", A = new Color(0.85f, 0.6f, 1f), B = new Color(0.55f, 0.85f, 1f), Gravity = -0.06f, Rate = 35f,
            SparkleRate = 20f, MistAlpha = 0.25f, Noise = 0.45f, Texture = "Particle_Swirl", Size = new Vector2(0.06f, 0.13f),
            BurstSize = new Vector2(0.1f, 0.2f), Shape = BurstShape.Spiral, BurstSpeed = new Vector2(0.4f, 1f),
            Family = ToonFamily.Arcane, ToonShape = "Toon_Swirl"
        };
        public static readonly Style Smoke = new Style
        {
            Name = "Smoke", A = new Color(0.36f, 0.36f, 0.4f), B = new Color(0.18f, 0.18f, 0.2f), Gravity = -0.1f, Rate = 20f,
            Size = new Vector2(0.15f, 0.3f), SparkleRate = 0f, MistAlpha = 0.6f, MistRate = 34f, BurstCount = 30, BurstGravity = -0.1f,
            Texture = Smoke2x2, Tiles = new Vector2Int(2, 2), AlphaBlend = true, BurstSize = new Vector2(0.25f, 0.5f),
            BurstSpeed = new Vector2(0.4f, 1.2f), MistTexture = Smoke2x2, MistTiles = new Vector2Int(2, 2), MistAlphaBlend = true,
            Family = ToonFamily.Cloud, ToonShape = "Toon_Puff_2x2"
        };

        // Bursts only (the effects that use them have no looping aura, or reuse another style's).
        public static readonly Style Ice = new Style
        {
            Name = "Ice", A = new Color(0.85f, 0.97f, 1f), B = new Color(0.55f, 0.82f, 1f), Texture = "Particle_IceShard",
            Size = new Vector2(0.05f, 0.11f), BurstSize = new Vector2(0.08f, 0.16f), BurstCount = 24, BurstGravity = 0.8f,
            Family = ToonFamily.Ice, ToonShape = "Toon_Shard_2x2"
        };
        public static readonly Style Nourish = new Style
        {
            Name = "Nourish", A = new Color(1f, 0.82f, 0.4f), B = new Color(1f, 0.94f, 0.7f), Gravity = -0.2f, SparkleRate = 20f,
            MistAlpha = 0.1f, BurstCount = 24, BurstSize = new Vector2(0.06f, 0.11f), Shape = BurstShape.Rise, BurstSpeed = new Vector2(0.4f, 1.1f),
            Family = ToonFamily.Boon, ToonShape = "Toon_Star5"
        };
        public static readonly Style Drip = new Style
        {
            Name = "Drip", A = new Color(0.62f, 0.95f, 0.35f), B = new Color(0.3f, 0.7f, 0.2f), SparkleRate = 0f, MistAlpha = 0f,
            Texture = "Particle_Droplet", BurstCount = 18, BurstGravity = 1.4f, BurstSize = new Vector2(0.07f, 0.12f),
            Shape = BurstShape.Fall, BurstSpeed = new Vector2(0.2f, 0.6f),
            Family = ToonFamily.Liquid, ToonShape = "Toon_Droplet"
        };
        public static readonly Style Coin = new Style
        {
            Name = "Coin", A = new Color(0.95f, 0.97f, 1f), B = new Color(0.68f, 0.72f, 0.78f), SparkleRate = 30f, MistAlpha = 0f,
            Texture = "Particle_Coin", AlphaBlend = true, SparkTexture = "Particle_Glint", BurstCount = 12, BurstGravity = 1.2f,
            BurstSize = new Vector2(0.11f, 0.17f), Shape = BurstShape.Rise, BurstSpeed = new Vector2(1.2f, 2f),
            Family = ToonFamily.Boon, ToonShape = "Toon_Coin"
        };
        public static readonly Style Knowledge = new Style
        {
            Name = "Knowledge", A = new Color(0.48f, 0.72f, 1f), B = new Color(0.84f, 0.92f, 1f), SparkleRate = 20f, MistAlpha = 0f,
            Texture = "Particle_Glint", BurstCount = 22, BurstGravity = -0.3f, BurstSize = new Vector2(0.1f, 0.17f),
            Shape = BurstShape.Spiral, BurstSpeed = new Vector2(0.3f, 0.6f),
            Family = ToonFamily.Arcane, ToonShape = "Toon_Star5"
        };
        public static readonly Style Sound = new Style
        {
            Name = "Sound", A = new Color(0.76f, 0.8f, 0.86f), B = new Color(0.52f, 0.57f, 0.65f), SparkleRate = 0f, MistAlpha = 0f,
            Texture = "Particle_Ring", BurstCount = 3, BurstGravity = 0f, BurstSize = new Vector2(0.2f, 0.2f), Shape = BurstShape.Expand,
            Family = ToonFamily.Guard, ToonShape = "Toon_Ring"
        };
        public static readonly Style Clumsy = new Style
        {
            Name = "Clumsy", A = new Color(1f, 0.82f, 0.4f), B = new Color(0.96f, 0.65f, 0.14f), SparkleRate = 0f, MistAlpha = 0f,
            Texture = "Particle_Spark", BurstCount = 16, BurstGravity = 1.2f, BurstSize = new Vector2(0.07f, 0.13f),
            Shape = BurstShape.Hands, BurstSpeed = new Vector2(0.8f, 1.8f),
            Family = ToonFamily.Guard, ToonShape = "Toon_Star5"
        };
        public static readonly Style Hush = new Style
        {
            Name = "Hush", A = new Color(0.78f, 0.84f, 1f), B = new Color(0.56f, 0.64f, 0.88f), SparkleRate = 0f, MistAlpha = 0f,
            Texture = Smoke2x2, Tiles = new Vector2Int(2, 2), AlphaBlend = true, BurstCount = 10, BurstGravity = -0.15f,
            BurstSize = new Vector2(0.2f, 0.35f), BurstSpeed = new Vector2(0.2f, 0.6f),
            Family = ToonFamily.Cloud, ToonShape = "Toon_Puff_2x2"
        };

        /// <summary>Every style, for rebuilding.</summary>

        // ─── Addendum C styles ───
        public static readonly Style Rot = new Style
        {
            Name = "Rot", A = new Color(0.66f, 0.64f, 0.28f), B = new Color(0.42f, 0.36f, 0.16f), Gravity = 0.6f, Rate = 22f, SparkleRate = 0f,
            MistAlpha = 0.2f, Texture = "Particle_Droplet", AlphaBlend = true, BurstGravity = 1f, Shape = BurstShape.Fall,
            Size = new Vector2(0.03f, 0.07f), BurstSize = new Vector2(0.05f, 0.1f),
            Family = ToonFamily.Liquid, ToonShape = "Toon_Droplet"
        };
        public static readonly Style Doom = new Style
        {
            Name = "Doom", A = new Color(0.62f, 0.36f, 0.9f), B = new Color(0.26f, 0.08f, 0.42f), Gravity = -0.05f, Rate = 14f, SparkleRate = 6f,
            MistAlpha = 0.4f, Texture = "Particle_Skull", Size = new Vector2(0.08f, 0.14f), BurstSize = new Vector2(0.12f, 0.22f), BurstCount = 26,
            Shape = BurstShape.Spiral, BurstSpeed = new Vector2(0.5f, 1.2f),
            Family = ToonFamily.Arcane, ToonShape = "Toon_Skull", ToonRamp = DoomRamp
        };
        public static readonly Style Exposed = new Style
        {
            Name = "Exposed", A = new Color(1f, 0.72f, 0.3f), B = new Color(0.96f, 0.36f, 0.2f), Gravity = 0f, Rate = 4f, SparkleRate = 0f,
            MistAlpha = 0f, MistRate = 0f, Noise = 0f, Texture = "Particle_Ring", Size = new Vector2(0.3f, 0.4f), BurstCount = 3,
            BurstSize = new Vector2(0.25f, 0.3f), Shape = BurstShape.Expand,
            Family = ToonFamily.Guard, ToonShape = "Toon_Ring"
        };
        public static readonly Style Plague = new Style
        {
            Name = "Plague", A = new Color(0.5f, 0.66f, 0.24f), B = new Color(0.16f, 0.24f, 0.08f), Gravity = -0.06f, Rate = 18f, SparkleRate = 4f,
            MistAlpha = 0.4f, MistRate = 20f, Texture = "Particle_Skull", MistTexture = Smoke2x2, MistTiles = new Vector2Int(2, 2), MistAlphaBlend = true,
            Size = new Vector2(0.06f, 0.11f), BurstSize = new Vector2(0.1f, 0.18f), BurstCount = 22,
            Family = ToonFamily.Arcane, ToonShape = "Toon_Skull"
        };
        public static readonly Style Wet = new Style
        {
            Name = "Wet", A = new Color(0.5f, 0.76f, 1f), B = new Color(0.24f, 0.5f, 0.92f), Gravity = 1f, Rate = 30f, SparkleRate = 0f, MistAlpha = 0f,
            MistRate = 0f, Texture = "Particle_Droplet", Size = new Vector2(0.03f, 0.06f), BurstSize = new Vector2(0.05f, 0.09f), BurstGravity = 1.4f,
            Shape = BurstShape.Fall, BurstCount = 36,
            Family = ToonFamily.Liquid, ToonShape = "Toon_Droplet"
        };
        public static readonly Style Electrocute = new Style
        {
            Name = "Electrocute", A = new Color(1f, 0.96f, 0.5f), B = new Color(0.6f, 0.82f, 1f), Gravity = 0f, Rate = 50f, Speed = new Vector2(0.4f, 1.1f),
            SparkleRate = 80f, MistAlpha = 0.15f, Noise = 0.9f, BurstCount = 36, BurstGravity = 0f, Texture = "Particle_Bolt",
            Size = new Vector2(0.06f, 0.14f), BurstSize = new Vector2(0.12f, 0.24f), BurstSpeed = new Vector2(2f, 4.5f),
            Family = ToonFamily.Electric, ToonShape = "Toon_Bolt"
        };
        public static readonly Style Shield = new Style
        {
            Name = "Shield", A = new Color(0.62f, 0.82f, 1f), B = new Color(0.36f, 0.56f, 0.92f), Gravity = 0f, Rate = 24f, Speed = new Vector2(0f, 0.05f),
            SparkleRate = 10f, MistAlpha = 0f, MistRate = 0f, Noise = 0.05f, Texture = "Particle_Hex", Size = new Vector2(0.07f, 0.13f),
            BurstSize = new Vector2(0.08f, 0.16f), BurstCount = 30, BurstGravity = 0.6f, Shape = BurstShape.Sphere, BurstSpeed = new Vector2(1.5f, 3f),
            Family = ToonFamily.Guard, ToonShape = "Toon_Hex"
        };
        public static readonly Style Ward = new Style
        {
            Name = "Ward", A = new Color(0.72f, 0.86f, 1f), B = new Color(0.5f, 0.66f, 0.96f), Gravity = 0f, Rate = 10f, Speed = new Vector2(0f, 0.04f),
            SparkleRate = 4f, MistAlpha = 0f, MistRate = 0f, Noise = 0.05f, Texture = "Particle_Hex", Size = new Vector2(0.06f, 0.1f),
            BurstSize = new Vector2(0.07f, 0.12f), BurstCount = 18, Shape = BurstShape.Ring,
            Family = ToonFamily.Guard, ToonShape = "Toon_Hex"
        };
        public static readonly Style IronSkin = new Style
        {
            Name = "IronSkin", A = new Color(0.82f, 0.84f, 0.88f), B = new Color(0.5f, 0.52f, 0.58f), Gravity = 0f, Rate = 16f, SparkleRate = 8f,
            MistAlpha = 0f, MistRate = 0f, Texture = "Particle_Hex", AlphaBlend = true, Size = new Vector2(0.06f, 0.11f),
            BurstSize = new Vector2(0.07f, 0.13f), BurstCount = 30, BurstGravity = 1f, Shape = BurstShape.Ring,
            Family = ToonFamily.Guard, ToonShape = "Toon_Hex"
        };
        public static readonly Style Reborn = new Style
        {
            Name = "Reborn", A = new Color(1f, 0.74f, 0.32f), B = new Color(1f, 0.36f, 0.1f), Gravity = -0.3f, Rate = 50f, Speed = new Vector2(0.1f, 0.4f),
            SparkleRate = 24f, MistAlpha = 0.2f, BurstGravity = -0.4f, Texture = "Particle_Fire_4x4", Tiles = new Vector2Int(4, 4), Animate = true,
            Size = new Vector2(0.08f, 0.18f), BurstSize = new Vector2(0.16f, 0.34f), BurstCount = 56, Shape = BurstShape.Rise,
            BurstSpeed = new Vector2(1.5f, 4f),
            Family = ToonFamily.Fire, ToonShape = "Toon_Puff_2x2", ToonRamp = RebornRamp, ToonAccent = "Toon_Feather"
        };
        public static readonly Style Vigour = new Style
        {
            Name = "Vigour", A = new Color(1f, 0.5f, 0.5f), B = new Color(1f, 0.78f, 0.6f), Gravity = -0.2f, Rate = 14f, SparkleRate = 10f,
            MistAlpha = 0.1f, Texture = "Particle_Heart", Size = new Vector2(0.05f, 0.09f), BurstSize = new Vector2(0.07f, 0.12f), Shape = BurstShape.Rise,
            BurstSpeed = new Vector2(0.5f, 1.4f),
            Family = ToonFamily.Boon, ToonShape = "Toon_Heart"
        };
        public static readonly Style Unstoppable = new Style
        {
            Name = "Unstoppable", A = new Color(1f, 0.86f, 0.36f), B = new Color(1f, 0.6f, 0.16f), Gravity = -0.1f, Rate = 36f, SparkleRate = 30f,
            MistAlpha = 0.15f, Texture = "Particle_Spark", BurstCount = 50, BurstGravity = 0f, BurstSpeed = new Vector2(3f, 6f),
            BurstSize = new Vector2(0.08f, 0.16f),
            Family = ToonFamily.Guard, ToonShape = "Toon_Star"
        };
        public static readonly Style Holy = new Style
        {
            Name = "Holy", A = new Color(1f, 0.95f, 0.75f), B = new Color(1f, 1f, 1f), Gravity = -0.2f, Rate = 26f, SparkleRate = 20f, MistAlpha = 0.12f,
            Texture = "Particle_Glint", Size = new Vector2(0.05f, 0.1f), BurstSize = new Vector2(0.08f, 0.14f), Shape = BurstShape.Rise,
            BurstSpeed = new Vector2(0.6f, 1.6f),
            Family = ToonFamily.Arcane, ToonShape = "Toon_Star", ToonRamp = HolyRamp
        };
        public static readonly Style Fireward = new Style
        {
            Name = "Fireward", A = new Color(1f, 0.62f, 0.36f), B = new Color(0.5f, 0.76f, 1f), Gravity = 0f, Rate = 5f, SparkleRate = 6f, MistAlpha = 0f,
            MistRate = 0f, Noise = 0f, Texture = "Particle_Ring", Size = new Vector2(0.3f, 0.4f), BurstCount = 4, BurstSize = new Vector2(0.25f, 0.3f),
            Shape = BurstShape.Expand,
            Family = ToonFamily.Guard, ToonShape = "Toon_Ring"
        };
        public static readonly Style Evasive = new Style
        {
            Name = "Evasive", A = new Color(0.78f, 0.96f, 0.92f), B = new Color(1f, 1f, 1f), Gravity = 0.08f, Rate = 10f, SparkleRate = 4f, MistAlpha = 0f,
            MistRate = 0f, Texture = "Particle_Feather", AlphaBlend = true, Size = new Vector2(0.06f, 0.12f), BurstSize = new Vector2(0.08f, 0.15f),
            BurstCount = 14, BurstGravity = 0.2f, BurstSpeed = new Vector2(0.6f, 1.6f),
            Family = ToonFamily.Boon, ToonShape = "Toon_Feather"
        };
        public static readonly Style Riposte = new Style
        {
            Name = "Riposte", A = new Color(0.94f, 0.96f, 1f), B = new Color(0.72f, 0.78f, 0.88f), Gravity = 0f, Rate = 18f, SparkleRate = 30f, MistAlpha = 0f,
            MistRate = 0f, Texture = "Particle_Glint", Size = new Vector2(0.05f, 0.1f), BurstSize = new Vector2(0.08f, 0.14f), Shape = BurstShape.Hands,
            BurstCount = 24,
            Family = ToonFamily.Guard, ToonShape = "Toon_Star"
        };
        public static readonly Style Vampiric = new Style
        {
            Name = "Vampiric", A = new Color(0.9f, 0.12f, 0.22f), B = new Color(0.46f, 0.02f, 0.08f), Gravity = -0.1f, Rate = 22f, SparkleRate = 6f,
            MistAlpha = 0.25f, Texture = "Particle_Heart", Size = new Vector2(0.04f, 0.08f), BurstSize = new Vector2(0.06f, 0.11f), Shape = BurstShape.Spiral,
            BurstSpeed = new Vector2(0.4f, 1f),
            Family = ToonFamily.Arcane, ToonShape = "Toon_Heart"
        };
        public static readonly Style Steam = new Style
        {
            Name = "Steam", A = new Color(0.96f, 0.98f, 1f), B = new Color(0.8f, 0.85f, 0.9f), Gravity = -0.3f, Rate = 0f, SparkleRate = 0f, MistAlpha = 0f,
            MistRate = 0f, Texture = Smoke2x2, Tiles = new Vector2Int(2, 2), AlphaBlend = true, BurstCount = 16, BurstGravity = -0.4f,
            BurstSize = new Vector2(0.35f, 0.7f), BurstSpeed = new Vector2(0.4f, 1.2f), Shape = BurstShape.Rise, BurstOnly = true,
            Family = ToonFamily.Cloud, ToonShape = "Toon_Puff_2x2"
        };
        public static readonly Style Shatter = new Style
        {
            Name = "Shatter", A = new Color(0.88f, 0.98f, 1f), B = new Color(0.55f, 0.82f, 1f), Texture = "Particle_IceShard", Rate = 0f, SparkleRate = 20f,
            MistAlpha = 0.2f, BurstCount = 64, BurstGravity = 1f, BurstSize = new Vector2(0.1f, 0.22f), BurstSpeed = new Vector2(2.5f, 5.5f), BurstOnly = true,
            Family = ToonFamily.Ice, ToonShape = "Toon_Shard_2x2"
        };
        public static readonly Style Strike = new Style
        {
            Name = "Strike", A = new Color(1f, 0.92f, 0.7f), B = new Color(1f, 0.6f, 0.3f), Texture = "Particle_Spark", Rate = 0f, SparkleRate = 10f,
            MistAlpha = 0f, BurstCount = 14, BurstGravity = 0f, BurstSize = new Vector2(0.06f, 0.12f), BurstSpeed = new Vector2(2f, 4f), BurstOnly = true,
            Family = ToonFamily.Impact, ToonShape = "Toon_Dot"
        };

        public static readonly Style[] All =
        {
            Frost, Fire, Poison, Shock, Blood, Curse, Haste, Regeneration, Rage, Stone, Guard, Dust, Luck, Mind, Smoke,
            Ice, Nourish, Drip, Coin, Knowledge, Sound, Clumsy, Hush,
            Rot, Doom, Exposed, Plague, Wet, Electrocute, Shield, Ward, IronSkin, Reborn, Vigour, Unstoppable, Holy, Fireward, Evasive,
            Riposte, Vampiric, Steam, Shatter, Strike
        };

        // ─── World effects (not status effects): pickups, landing loot, Legendary drops, beacon glints, the campfire ─

        public static readonly Style Pickup = new Style
        {
            Name = "Pickup", A = Color.white, B = Color.white, Texture = "Particle_Glint", Rate = 0f, SparkleRate = 0f, MistAlpha = 0f,
            BurstCount = 8, BurstGravity = 0f, BurstSize = new Vector2(0.08f, 0.14f), BurstSpeed = new Vector2(1f, 2f), BurstOnly = true,
            Family = ToonFamily.Boon, ToonShape = "Toon_Star"
        };
        public static readonly Style LootLand = new Style
        {
            Name = "LootLand", A = new Color(0.86f, 0.82f, 0.74f), B = new Color(0.7f, 0.66f, 0.6f), Texture = Smoke2x2, Tiles = new Vector2Int(2, 2),
            AlphaBlend = true, Rate = 0f, SparkleRate = 0f, MistAlpha = 0f, BurstCount = 3, BurstGravity = -0.05f, BurstSize = new Vector2(0.15f, 0.25f),
            BurstSpeed = new Vector2(0.4f, 0.8f), Shape = BurstShape.Ring, BurstOnly = true, Family = ToonFamily.Cloud, ToonShape = "Toon_Puff_2x2"
        };
        public static readonly Style LegendaryDrop = new Style
        {
            Name = "LegendaryDrop", A = Color.white, B = Color.white, Texture = "Particle_Glint", Rate = 0f, SparkleRate = 20f, MistAlpha = 0f,
            BurstCount = 16, BurstGravity = -0.2f, BurstSize = new Vector2(0.1f, 0.18f), BurstSpeed = new Vector2(1f, 2.5f), Shape = BurstShape.Rise,
            BurstOnly = true, Family = ToonFamily.Arcane, ToonShape = "Toon_Star"
        };
        public static readonly Style BeaconGlints = new Style
        {
            Name = "BeaconGlints", A = Color.white, B = Color.white, Texture = "Particle_Glint", Rate = 4f, Size = new Vector2(0.06f, 0.12f),
            Speed = new Vector2(0.1f, 0.3f), Gravity = -0.1f, SparkleRate = 0f, MistRate = 0f, MistAlpha = 0f, Noise = 0f,
            EmitBox = new Vector3(0.7f, 0.05f, 0.7f), Family = ToonFamily.Arcane, ToonShape = "Toon_Star"
        };
        public static readonly Style Campfire = new Style
        {
            Name = "Campfire", A = new Color(1f, 0.78f, 0.3f), B = new Color(1f, 0.35f, 0.1f), Gravity = -0.35f, Rate = 60f,
            Speed = new Vector2(0.1f, 0.35f), SparkleRate = 18f, MistAlpha = 0.28f, Texture = "Particle_Fire_4x4", Tiles = new Vector2Int(4, 4),
            Animate = true, Size = new Vector2(0.12f, 0.25f), EmitBox = new Vector3(0.4f, 0.25f, 0.4f),
            Family = ToonFamily.Fire, ToonShape = "Toon_Puff_2x2", ToonRamp = FireRamp, ToonScale = 1.2f
        };

        /// <summary>The world effects, built with the status effects in the same look.</summary>
        public static readonly Style[] World = { Pickup, LootLand, LegendaryDrop, BeaconGlints, Campfire };

        public static string AuraPath(Style style) => style == Frost ? Folder + "/FrostAura.prefab" : $"{Folder}/{style.Name}Aura.prefab";
        public static string BurstPath(Style style, bool small = false) =>
            (style == Frost ? Folder + "/FrostHitBurst" : $"{Folder}/{style.Name}Burst") + (small ? "Small" : string.Empty) + ".prefab";
        public static string PoisonCloudPath => Folder + "/PoisonCloud.prefab";

        /// <summary>A style's shipped aura. Null (with a warning) when its file is missing: re-import Inventory V3 to restore it.</summary>
        public static GameObject Aura(Style style) => Load(AuraPath(style));
        /// <summary>A style's shipped burst (the small one for effects that only change the player).</summary>
        public static GameObject Burst(Style style, bool small = false) => Load(BurstPath(style, small));
        /// <summary>The poison trap's shipped cloud.</summary>
        public static GameObject PoisonCloud() => Load(PoisonCloudPath);

        /// <summary>True when a style has a looping aura (some styles are bursts only).</summary>
        public static bool HasAura(Style style) =>
            style.Rate > 0f && !style.BurstOnly && style != Ice && style != Nourish && style != Drip && style != Coin && style != Knowledge &&
            style != Sound && style != Clumsy && style != Hush;

        /// <summary>Every shipped status and world effect prefab's path.</summary>
        public static IEnumerable<string> ShippedPaths()
        {
            foreach (Style style in All)
            {
                if (HasAura(style)) yield return AuraPath(style);
                yield return BurstPath(style);
                yield return BurstPath(style, true);
            }
            foreach (Style style in World) yield return style.BurstOnly ? BurstPath(style) : AuraPath(style);
            yield return PoisonCloudPath;
        }

        /// <summary>The most particles a shipped burst has, and the most a shipped aura keeps alive at once.</summary>
        public const int BurstBudget = 72, AuraBudget = 45;

        /// <summary>
        /// About how many particles <paramref name="prefab"/> has at once: a burst's burst counts, or a looping effect's
        /// rate × lifetime (capped by Max Particles). <paramref name="loops"/> says which it is.
        /// </summary>
        public static int EstimateParticles(GameObject prefab, out bool loops)
        {
            loops = false;
            float alive = 0f;
            if (prefab == null) return 0;
            foreach (ParticleSystem system in prefab.GetComponentsInChildren<ParticleSystem>(true))
            {
                ParticleSystem.MainModule main = system.main;
                loops |= main.loop;
                if (main.loop) alive += Mathf.Min(main.maxParticles, system.emission.rateOverTime.constantMax * main.startLifetime.constantMax);
                else
                {
                    var bursts = new ParticleSystem.Burst[system.emission.burstCount];
                    system.emission.GetBursts(bursts);
                    foreach (ParticleSystem.Burst burst in bursts) alive += burst.count.constantMax;
                }
            }
            return Mathf.RoundToInt(alive);
        }

        private static GameObject Load(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) Debug.LogWarning($"[Inventory V3] A shipped effect is missing: {path}. Re-import Inventory V3 to restore it.");
            return prefab;
        }

        // ─── Bloom-ready ────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>The shipped effects' materials.</summary>
        public static readonly string PolishedMaterialFolder = Root + "/Data/Materials/Polished";
        private const float BloomBoost = 2.5f;
        private const string BloomMenu = "Tools/Malbers Animations/Inventory V3/Status Effects/Bloom-Ready Effects";

        /// <summary>
        /// True when the effects' hot cores, glows and bolts are brighter than white, so a Bloom post-process makes them
        /// shine. Off by default: without Bloom the effects look the same either way, apart from slightly hotter cores.
        /// </summary>
        public static bool BloomReady
        {
            get
            {
                foreach (Material material in BloomMaterials())
                    return material.HasProperty("_BaseColor") && material.GetColor("_BaseColor").maxColorComponent > 1.01f;
                return false;
            }
        }

        /// <summary>Turns Bloom-ready on or off. Returns how many materials changed.</summary>
        public static int SetBloomReady(bool on)
        {
            int changed = 0;
            foreach (Material material in BloomMaterials())
            {
                if (!material.HasProperty("_BaseColor")) continue;
                material.SetColor("_BaseColor", on ? new Color(BloomBoost, BloomBoost, BloomBoost, 1f) : Color.white);
                EditorUtility.SetDirty(material);
                changed++;
            }
            AssetDatabase.SaveAssets();
            return changed;
        }

        // The white-hot cores, the glows and halos, and the bolts' lines.
        private static IEnumerable<Material> BloomMaterials()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { PolishedMaterialFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(path);
                if (name.Contains("_Core") || name.StartsWith("Polished_Glow_", System.StringComparison.Ordinal))
                    yield return AssetDatabase.LoadAssetAtPath<Material>(path);
            }
            foreach (string bolt in new[] { InventoryStatusBolts.GlowMaterialResource, InventoryStatusBolts.LineMaterialResource })
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Resources/{bolt}.mat");
                if (material != null) yield return material;
            }
        }

        [MenuItem(BloomMenu, priority = 45)]
        private static void ToggleBloom() => Debug.Log($"[Inventory V3] Bloom-ready effects {(BloomReady ? "off" : "on")}: {SetBloomReady(!BloomReady)} materials.");

        [MenuItem(BloomMenu, true)]
        private static bool ToggleBloomCheck()
        {
            UnityEditor.Menu.SetChecked(BloomMenu, BloomReady);
            return true;
        }
    }
}
