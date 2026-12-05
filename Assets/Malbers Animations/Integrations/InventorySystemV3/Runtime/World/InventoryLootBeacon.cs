using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Rarity beacons over loot: Uncommon gets a soft ground glow, Rare and Epic a glow and a beam, Legendary a taller beam
    /// and a one-shot sound when it lands. Bags and bodies show their best item. Colours are the theme's rarity roles.
    /// Beacons are pooled and capped (Loot Settings > Max Beacons); the nearest to the player are shown.
    /// </summary>
    [InventoryDescription("Rarity glow and beams over loot, added at runtime and tuned in Loot Settings")]
    [DefaultExecutionOrder(100)]
    public sealed class InventoryLootBeacon : MonoBehaviour
    {
        private sealed class Source
        {
            public Component Owner;
            public InventoryItemRarity Rarity;
            public InventoryLootBeaconStyle Style;
            public Visual Visual;
            public float Phase;
        }

        private sealed class Visual
        {
            public GameObject Root;
            public Transform Glow;
            public MeshRenderer GlowRenderer;
            public LineRenderer Beam;
            public ParticleSystem[] Glints;
            public Color GlintColour;
        }

        private static readonly List<Source> sources = new List<Source>();
        private static InventoryLootBeacon instance;
        private readonly Stack<Visual> pool = new Stack<Visual>();
        private MaterialPropertyBlock block;
        private float nextSort;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            sources.Clear();
            instance = null;
        }

        /// <summary>How many things currently have a beacon shown (for tests and the cap).</summary>
        public static int VisibleCount
        {
            get
            {
                int count = 0;
                foreach (Source source in sources) if (source.Visual != null && source.Visual.Root.activeSelf) count++;
                return count;
            }
        }

        /// <summary>The beacon style currently tracked for an object (None when it has no beacon).</summary>
        public static InventoryLootBeaconStyle StyleOf(Component owner)
        {
            foreach (Source source in sources) if (source.Owner == owner) return source.Style;
            return InventoryLootBeaconStyle.None;
        }

        /// <summary>Gives a dropped loot item its beacon. <paramref name="playSound"/> plays the Legendary sound.</summary>
        public static void Track(InventoryWorldItem item, bool playSound)
        {
            if (item == null || item.Item == null || !Application.isPlaying) return;
            Add(item, item.Item.Rarity);
            if (playSound && item.Item.Rarity == InventoryItemRarity.Legendary) PlayLegendary(item.transform.position);
        }

        public static void Track(InventoryLootBag bag)
        {
            if (bag == null || !Application.isPlaying) return;
            Refresh(bag);
        }

        /// <summary>Updates a bag's beacon to its best item (or removes it when only currency or nothing is left).</summary>
        public static void Refresh(InventoryLootBag bag)
        {
            if (bag == null || !Application.isPlaying) return;
            InventoryItemRarity? best = bag.isActiveAndEnabled ? bag.Collection.BestRarity : null;
            if (best == null) { Untrack(bag); return; }
            Add(bag, best.Value);
        }

        public static void Untrack(Component owner)
        {
            for (int i = sources.Count - 1; i >= 0; i--)
            {
                if (sources[i].Owner != owner) continue;
                Release(sources[i]);
                sources.RemoveAt(i);
            }
        }

        private static void Add(Component owner, InventoryItemRarity rarity)
        {
            InventoryLootBeaconStyle style = InventoryLootSettings.Active.BeaconFor(rarity);
            Source existing = sources.Find(value => value.Owner == owner);
            if (style == InventoryLootBeaconStyle.None) { if (existing != null) Untrack(owner); return; }
            if (existing != null)
            {
                if (existing.Rarity != rarity || existing.Style != style) Release(existing);
                existing.Rarity = rarity;
                existing.Style = style;
            }
            else sources.Add(new Source { Owner = owner, Rarity = rarity, Style = style, Phase = Random.value * 6.28f });
            Ensure();
        }

        private static void Ensure()
        {
            if (instance != null) return;
            var host = new GameObject("Inventory Loot Beacons") { hideFlags = HideFlags.DontSave };
            instance = host.AddComponent<InventoryLootBeacon>();
        }

        private static void Release(Source source)
        {
            if (source.Visual == null) return;
            if (instance != null && source.Visual.Root != null)
            {
                source.Visual.Root.SetActive(false);
                instance.pool.Push(source.Visual);
            }
            source.Visual = null;
        }

        private static void PlayLegendary(Vector3 position)
        {
            InventoryLootSettings settings = InventoryLootSettings.Active;
            if (settings.Beacons && settings.LegendarySound != null)
                AudioSource.PlayClipAtPoint(settings.LegendarySound, position, settings.LegendaryVolume);
            if (settings.Beacons) InventoryWorldEffects.LegendaryDropped(position);
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            foreach (Source source in sources) source.Visual = null;
        }

        private void LateUpdate()
        {
            sources.RemoveAll(source => (source.Owner == null || !source.Owner.gameObject.activeInHierarchy) && Drop(source));
            if (sources.Count == 0) return;
            InventoryLootSettings settings = InventoryLootSettings.Active;
            if (Time.unscaledTime >= nextSort) { nextSort = Time.unscaledTime + 0.25f; AssignNearest(settings); }

            bool reduced = InventoryMotion.Reduced();
            InventoryUITheme theme = InventoryMotion.ActiveTheme;
            foreach (Source source in sources)
            {
                if (source.Visual == null) continue;
                Place(source, settings, theme, reduced);
            }
        }

        private bool Drop(Source source)
        {
            Release(source);
            return true;
        }

        private void AssignNearest(InventoryLootSettings settings)
        {
            Transform player = InventoryLootRuntime.PlayerTransform;
            Vector3 origin = player != null ? player.position : Vector3.zero;
            sources.Sort((a, b) =>
                (a.Owner.transform.position - origin).sqrMagnitude.CompareTo((b.Owner.transform.position - origin).sqrMagnitude));
            int max = settings.MaxBeacons;
            for (int i = 0; i < sources.Count; i++)
            {
                if (i < max && sources[i].Visual == null) sources[i].Visual = Take(settings);
                else if (i >= max) Release(sources[i]);
            }
        }

        private Visual Take(InventoryLootSettings settings)
        {
            Visual visual = pool.Count > 0 ? pool.Pop() : Build(settings);
            visual.Root.SetActive(true);
            return visual;
        }

        private Visual Build(InventoryLootSettings settings)
        {
            var root = new GameObject("Beacon");
            root.transform.SetParent(transform, false);
            var visual = new Visual { Root = root };

            var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            glow.name = "Glow";
            Destroy(glow.GetComponent<Collider>());
            glow.transform.SetParent(root.transform, false);
            glow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            visual.Glow = glow.transform;
            visual.GlowRenderer = glow.GetComponent<MeshRenderer>();
            visual.GlowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            visual.GlowRenderer.receiveShadows = false;
            if (settings.GlowMaterial != null) visual.GlowRenderer.sharedMaterial = settings.GlowMaterial;
            else visual.GlowRenderer.enabled = false;

            var beamObject = new GameObject("Beam");
            beamObject.transform.SetParent(root.transform, false);
            LineRenderer beam = beamObject.AddComponent<LineRenderer>();
            beam.useWorldSpace = true;
            beam.positionCount = 2;
            beam.numCapVertices = 0;
            beam.alignment = LineAlignment.View;
            beam.textureMode = LineTextureMode.Stretch;
            beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beam.receiveShadows = false;
            beam.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.35f));
            if (settings.BeamMaterial != null) beam.sharedMaterial = settings.BeamMaterial;
            else beam.enabled = false;
            visual.Beam = beam;

            if (settings.BeaconGlints != null)
            {
                GameObject glints = Instantiate(settings.BeaconGlints, root.transform);
                glints.name = "Glints";
                visual.Glints = glints.GetComponentsInChildren<ParticleSystem>(true);
                glints.SetActive(false);
            }
            return visual;
        }

        private void Place(Source source, InventoryLootSettings settings, InventoryUITheme theme, bool reduced)
        {
            Transform owner = source.Owner.transform;
            Bounds bounds = BoundsOf(source.Owner);
            float groundY = bounds.min.y + 0.02f;
            Vector3 foot = new Vector3(bounds.center.x, groundY, bounds.center.z);
            float size = Mathf.Clamp(Mathf.Max(bounds.size.x, bounds.size.z) * 2.2f, 0.9f, 4.5f) * settings.GlowSize;
            float strength = settings.Strength;

            Color color = settings.ColourFor(source.Rarity, theme);
            float pulse = reduced ? 1f : 0.78f + 0.22f * Mathf.Sin(Time.time * 2.6f + source.Phase);
            if (block == null) block = new MaterialPropertyBlock();

            Visual visual = source.Visual;
            visual.Glow.position = foot;
            visual.Glow.localScale = new Vector3(size, size, 1f);
            Color glowColor = color;
            glowColor.a = Mathf.Clamp01(0.85f * pulse * strength);
            if (strength > 1f) glowColor = Color.Lerp(glowColor, new Color(1f, 1f, 1f, glowColor.a), Mathf.Clamp01((strength - 1f) * 0.25f));
            block.Clear();
            block.SetColor(BaseColor, glowColor);
            block.SetColor(ColorId, glowColor);
            visual.GlowRenderer.SetPropertyBlock(block);

            bool beam = source.Style == InventoryLootBeaconStyle.Beam || source.Style == InventoryLootBeaconStyle.TallBeam;
            visual.Beam.gameObject.SetActive(beam && settings.BeamMaterial != null);
            Glints(visual, source.Rarity >= InventoryItemRarity.Epic && beam && !reduced, foot, color);
            if (!beam) return;
            float height = source.Style == InventoryLootBeaconStyle.TallBeam ? settings.LegendaryBeamHeight : settings.BeamHeight;
            visual.Beam.SetPosition(0, foot);
            visual.Beam.SetPosition(1, foot + Vector3.up * height);
            visual.Beam.widthMultiplier = (source.Style == InventoryLootBeaconStyle.TallBeam ? 0.34f : 0.26f) * settings.BeamWidth;
            Color bottom = color;
            bottom.a = Mathf.Clamp01(0.9f * pulse * strength);
            // Above full opacity, strength brightens the colour instead.
            if (strength > 1f) bottom = Color.Lerp(bottom, Color.white, Mathf.Clamp01((strength - 1f) * 0.25f));
            Color top = color;
            top.a = 0f;
            visual.Beam.startColor = bottom;
            visual.Beam.endColor = top;
        }

        // Epic and Legendary beacons: glints rising in the rarity colour (none with reduced motion).
        private static void Glints(Visual visual, bool show, Vector3 foot, Color colour)
        {
            if (visual.Glints == null || visual.Glints.Length == 0) return;
            GameObject host = visual.Glints[0].gameObject;
            if (host.activeSelf != show) host.SetActive(show);
            if (!show) return;
            host.transform.position = foot;
            if (visual.GlintColour == colour) return;
            visual.GlintColour = colour;
            colour.a = 1f;
            foreach (ParticleSystem system in visual.Glints)
            {
                ParticleSystem.MainModule main = system.main;
                main.startColor = colour;
            }
        }

        private static Bounds BoundsOf(Component owner)
        {
            Renderer[] renderers = owner.GetComponentsInChildren<Renderer>();
            bool found = false;
            var bounds = new Bounds(owner.transform.position, Vector3.one * 0.4f);
            foreach (Renderer renderer in renderers)
            {
                if (renderer is LineRenderer || renderer is ParticleSystemRenderer || !renderer.enabled) continue;
                if (!found) { bounds = renderer.bounds; found = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            // A body's loot sits on a child of the creature; measure the creature.
            if (owner is InventoryLootBag bag && bag.IsBody && owner.transform.parent != null)
            {
                Renderer[] body = owner.transform.parent.GetComponentsInChildren<Renderer>();
                foreach (Renderer renderer in body)
                {
                    if (renderer is LineRenderer || renderer is ParticleSystemRenderer || !renderer.enabled) continue;
                    if (!found) { bounds = renderer.bounds; found = true; }
                    else bounds.Encapsulate(renderer.bounds);
                }
            }
            return bounds;
        }
    }
}
