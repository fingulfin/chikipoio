using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>How a bolt is drawn: a chain jump between targets, or a strike from the sky.</summary>
    public enum InventoryBoltStyle { Chain, Sky }

    /// <summary>
    /// Lightning bolts for status effects and spells (a chain jumping between targets, Tempest's strikes): three lines (a
    /// wide soft glow, a coloured body and a thin white-hot core) on a jagged fractal path with forks, thick at the source
    /// and thin at the tip. A bolt is full bright at once, jumps between a few held shapes, then fades quickly; a small
    /// flash plays at each end. Bolts are pooled and make no garbage while they play. With Reduce Motion a bolt holds one
    /// shape. Owned by <see cref="InventoryStatusParticles"/>: use its PlayArc and PlayBolt.
    /// </summary>
    public sealed class InventoryStatusBolts
    {
        /// <summary>The bolts' glow and line materials, in Resources (shipped).</summary>
        public const string GlowMaterialResource = "InventoryV3BoltGlow", LineMaterialResource = "InventoryV3BoltLine";

        private const int Depth = 5, Points = (1 << Depth) + 1, BranchDepth = 4, BranchPoints = (1 << BranchDepth) + 1;
        private const int MaxBranches = 4;
        private const float Hold = 0.07f;

        private sealed class Settings
        {
            public float Duration, Jag, Taper, BranchLength, GlowWidth, BodyWidth, CoreWidth;
            public int Branches;
            public AnimationCurve Main, Branch;
        }

        private static readonly Settings Chain = Make(0.42f, 0.2f, 0.35f, 3, 0.35f, 0.6f, 0.13f, 0.05f);
        private static readonly Settings Sky = Make(0.5f, 0.12f, 0.6f, 4, 0.25f, 0.9f, 0.18f, 0.07f);

        private static Settings Make(float duration, float jag, float taper, int branches, float branchLength, float glow, float body, float core) => new Settings
        {
            Duration = duration, Jag = jag, Taper = taper, Branches = branches, BranchLength = branchLength,
            GlowWidth = glow, BodyWidth = body, CoreWidth = core,
            Main = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.85f, Mathf.Lerp(1f, taper, 0.8f)), new Keyframe(1f, taper)),
            Branch = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.85f, 0.2f), new Keyframe(1f, 0f)),
        };

        private sealed class Bolt
        {
            public GameObject Root;
            public LineRenderer[] Lines; // glow, body, core for the bolt, then for each fork
            public Vector3[] Path = new Vector3[Points];
            public Vector3[] Fork = new Vector3[BranchPoints];
            public Vector3 From, To;
            public Color Colour;
            public Settings Settings;
            public InventoryBoltStyle Style;
            public float Starts;
            public int Seed, Shape = -1;
            public bool Struck;
        }

        private readonly InventoryStatusParticles owner;
        private readonly List<Bolt> bolts = new List<Bolt>();
        private readonly Stack<Bolt> pool = new Stack<Bolt>();
        private Material glowMaterial, lineMaterial;
        private GameObject flash;
        private bool loaded;
        private int seeds = 1;

        public InventoryStatusBolts(InventoryStatusParticles owner) => this.owner = owner;

        /// <summary>Bolts showing (or waiting to strike) now.</summary>
        public int Count => bolts.Count;

        /// <summary>The flash played at each end, from Resources (null when missing).</summary>
        public GameObject Flash { get { Load(); return flash; } }

        /// <summary>Plays a bolt from <paramref name="from"/> to <paramref name="to"/>, striking after <paramref name="delay"/> seconds.</summary>
        public void Play(Vector3 from, Vector3 to, Color colour, InventoryBoltStyle style, float delay, int limit)
        {
            Load();
            if (bolts.Count >= limit) Return(0);
            Bolt bolt = pool.Count > 0 ? pool.Pop() : New();
            bolt.From = from;
            bolt.To = to;
            bolt.Colour = colour;
            bolt.Style = style;
            bolt.Starts = Time.time + Mathf.Max(0f, delay);
            bolt.Seed = seeds = seeds * 1103515245 + 12345;
            bolt.Shape = -1;
            bolt.Struck = false;
            if (bolt.Settings != (style == InventoryBoltStyle.Sky ? Sky : Chain))
            {
                bolt.Settings = style == InventoryBoltStyle.Sky ? Sky : Chain;
                for (int i = 0; i < bolt.Lines.Length; i++) bolt.Lines[i].widthCurve = i < 3 ? bolt.Settings.Main : bolt.Settings.Branch;
            }
            bolt.Root.SetActive(true);
            Hide(bolt, 0);
            bolts.Add(bolt);
        }

        /// <summary>Moves every bolt on: called by the particle player each frame.</summary>
        public void Update(float now)
        {
            bool reduced = InventoryMotion.Reduced();
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                Bolt bolt = bolts[i];
                if (bolt.Root == null) { bolts.RemoveAt(i); continue; }
                float t = now - bolt.Starts;
                if (t < 0f) continue;
                if (t > bolt.Settings.Duration) { Return(i); continue; }
                if (!bolt.Struck)
                {
                    bolt.Struck = true;
                    Strike(bolt);
                }
                int shape = reduced ? 0 : Mathf.FloorToInt(t / Hold);
                Pose(bolt, t, shape);
            }
        }

        // The flashes at each end: on the surface of what it hits, facing where the bolt came from.
        private void Strike(Bolt bolt)
        {
            if (flash == null) return;
            Vector3 toward = bolt.From - bolt.To;
            float length = toward.magnitude;
            Vector3 end = length > 0.01f ? bolt.To + toward / length * Mathf.Min(0.35f, length * 0.3f) : bolt.To;
            if (bolt.Style == InventoryBoltStyle.Chain) owner.Play(flash, null, bolt.From - toward / Mathf.Max(0.01f, length) * Mathf.Min(0.35f, length * 0.3f), 1f, bolt.Colour, true);
            owner.Play(flash, null, end, bolt.Style == InventoryBoltStyle.Sky ? 1.4f : 1f, bolt.Colour, true);
        }

        private void Pose(Bolt bolt, float t, int shape)
        {
            Settings s = bolt.Settings;
            var random = new Random((uint)(bolt.Seed * 7919 + shape * 104729));
            // Instantly full bright, held, then a quick fade; now and then a held shape dims (the flicker).
            float strength = t < s.Duration * 0.5f ? 1f : 1f - (t - s.Duration * 0.5f) / (s.Duration * 0.5f);
            if (shape > 0 && random.Next() < 0.3f) strength *= 0.65f;
            strength = Mathf.Clamp01(strength);

            Fractal(bolt.From, bolt.To, s.Jag, bolt.Path, Points, ref random); // every frame: the forks draw from the same random
            Draw(bolt, 0, bolt.Path, Points, strength, 1f);

            int used = 3;
            Vector3 along = (bolt.To - bolt.From).normalized;
            float total = (bolt.To - bolt.From).magnitude;
            for (int b = 0; b < s.Branches; b++)
            {
                // A fork peels off the middle of the bolt at an angle and fades faster.
                int at = Mathf.Clamp(Mathf.RoundToInt(Points * (0.2f + 0.55f * random.Next())), 1, Points - 2);
                Vector3 start = bolt.Path[at];
                Vector3 side = Perpendicular(along, ref random);
                float angle = Mathf.Lerp(25f, 50f, random.Next()) * Mathf.Deg2Rad;
                Vector3 direction = (along * Mathf.Cos(angle) + side * Mathf.Sin(angle)).normalized;
                float length = total * s.BranchLength * Mathf.Lerp(0.55f, 1f, random.Next());
                Fractal(start, start + direction * length, s.Jag * 1.3f, bolt.Fork, BranchPoints, ref random);
                float forkStrength = strength * Mathf.Clamp01(1.2f - t / s.Duration * 1.4f);
                Draw(bolt, used, bolt.Fork, BranchPoints, forkStrength, 0.55f);
                used += 3;
            }
            bolt.Shape = shape;
            Hide(bolt, used);
        }

        private void Draw(Bolt bolt, int first, Vector3[] points, int count, float strength, float scale)
        {
            Settings s = bolt.Settings;
            Color c = bolt.Colour;
            Color body = Color.Lerp(new Color(c.r, c.g, c.b, 1f), Color.white, 0.25f);
            Set(bolt.Lines[first], points, count, s.GlowWidth * scale * Mathf.Lerp(0.5f, 1f, strength), new Color(c.r, c.g, c.b, 0.6f * strength));
            Set(bolt.Lines[first + 1], points, count, s.BodyWidth * scale * Mathf.Lerp(0.3f, 1f, strength), strength > 0.05f ? body : Color.clear);
            Set(bolt.Lines[first + 2], points, count, s.CoreWidth * scale * strength, Color.white);
        }

        private static void Set(LineRenderer line, Vector3[] points, int count, float width, Color colour)
        {
            line.enabled = width > 0.002f && colour.a > 0.01f;
            if (!line.enabled) return;
            line.positionCount = count;
            line.SetPositions(points);
            line.widthMultiplier = width;
            line.startColor = line.endColor = colour;
        }

        // Midpoint displacement: each level pushes the middles sideways by half as much as the level before.
        private static void Fractal(Vector3 a, Vector3 b, float jag, Vector3[] into, int count, ref Random random)
        {
            into[0] = a;
            into[count - 1] = b;
            Vector3 along = (b - a).normalized;
            float offset = (b - a).magnitude * jag;
            for (int step = count - 1; step > 1; step /= 2)
            {
                int half = step / 2;
                for (int i = half; i < count - 1; i += step)
                    into[i] = (into[i - half] + into[i + half]) * 0.5f + Perpendicular(along, ref random) * (offset * (random.Next() * 2f - 1f));
                offset *= 0.5f;
            }
        }

        private static Vector3 Perpendicular(Vector3 along, ref Random random)
        {
            Vector3 a = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 c = Vector3.Cross(along, a).normalized;
            float angle = random.Next() * Mathf.PI * 2f;
            return a * Mathf.Cos(angle) + c * (Mathf.Sin(angle) * 0.6f);
        }

        // A small seeded random (xorshift): the same seed and shape always make the same bolt, and nothing is allocated.
        private struct Random
        {
            private uint state;
            public Random(uint seed) { state = seed == 0 ? 0x9E3779B9u : seed; Next(); }
            public float Next()
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return (state & 0xFFFFFF) / 16777216f;
            }
        }

        private void Load()
        {
            if (loaded) return;
            loaded = true;
            glowMaterial = Resources.Load<Material>(GlowMaterialResource);
            lineMaterial = Resources.Load<Material>(LineMaterialResource);
            flash = Resources.Load<GameObject>(InventoryStatusParticles.ArcFlashResource);
            if (lineMaterial == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader != null) lineMaterial = new Material(shader) { name = "Inventory V3 Bolt" };
            }
            if (glowMaterial == null) glowMaterial = lineMaterial;
        }

        private Bolt New()
        {
            var root = new GameObject("Bolt");
            root.transform.SetParent(owner.transform, false);
            var lines = new LineRenderer[3 * (1 + MaxBranches)];
            for (int i = 0; i < lines.Length; i++)
            {
                var line = new GameObject(i < 3 ? "Bolt " + i : "Fork " + i).AddComponent<LineRenderer>();
                line.transform.SetParent(root.transform, false);
                line.useWorldSpace = true;
                line.numCapVertices = 2;
                line.numCornerVertices = 2;
                line.textureMode = LineTextureMode.Stretch;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.sharedMaterial = i % 3 == 0 ? glowMaterial : lineMaterial;
                line.enabled = false;
                lines[i] = line;
            }
            root.SetActive(false);
            return new Bolt { Root = root, Lines = lines };
        }

        private static void Hide(Bolt bolt, int first)
        {
            for (int i = first; i < bolt.Lines.Length; i++) bolt.Lines[i].enabled = false;
        }

        private void Return(int index)
        {
            Bolt bolt = bolts[index];
            bolts.RemoveAt(index);
            if (bolt.Root == null) return;
            bolt.Root.SetActive(false);
            pool.Push(bolt);
        }
    }
}
