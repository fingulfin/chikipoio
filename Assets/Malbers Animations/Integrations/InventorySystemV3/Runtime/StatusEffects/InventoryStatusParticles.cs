using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Plays status effect bursts: a small pool per burst prefab (reused, never created and destroyed each time), the same
    /// burst on the same target at most once per <see cref="RepeatSeconds"/> (standing in a trap gives one burst, not one a
    /// second), and at most <see cref="MaxActive"/> at once (the oldest finishes early). Bursts follow the target they play
    /// on. With Reduce Motion they are smaller and shorter. One is created on first use; add one yourself to change the
    /// limits.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Malbers/Inventory V3/Status Effect Particles")]
    public sealed class InventoryStatusParticles : MonoBehaviour
    {
        [Tooltip("Seconds before the same burst can play again on the same target.")]
        [SerializeField, Min(0f)] private float repeatSeconds = 1.5f;
        [Tooltip("Most bursts playing at once in the scene. When full, the oldest finishes early.")]
        [SerializeField, Min(1)] private int maxActive = 12;
        [Tooltip("Longest a burst is kept before it goes back to the pool.")]
        [SerializeField, Min(0.5f)] private float maxBurstSeconds = 5f;

        private sealed class Playing
        {
            public GameObject Prefab;
            public GameObject Instance;
            public ParticleSystem[] Systems;
            public ParticleSystem.MinMaxGradient[] Colours;
            public bool Tinted;
            public float EndsAt;
        }

        private static InventoryStatusParticles instance;
        private readonly Dictionary<GameObject, Stack<Playing>> pools = new Dictionary<GameObject, Stack<Playing>>();
        private readonly List<Playing> active = new List<Playing>();
        private readonly Dictionary<long, float> lastPlayed = new Dictionary<long, float>();
        private readonly List<long> expired = new List<long>();

        public float RepeatSeconds { get => repeatSeconds; set => repeatSeconds = Mathf.Max(0f, value); }
        public int MaxActive { get => maxActive; set => maxActive = Mathf.Max(1, value); }
        /// <summary>Bursts playing now.</summary>
        public int ActiveCount => active.Count;
        /// <summary>Bursts played since this started (skipped repeats are not counted).</summary>
        public int PlayedCount { get; private set; }
        /// <summary>Burst objects created since this started; stops growing once the pools are warm.</summary>
        public int CreatedCount { get; private set; }
        /// <summary>Where the last burst played.</summary>
        public Vector3 LastPosition { get; private set; }

        /// <summary>The scene's particle player, created on first use.</summary>
        public static InventoryStatusParticles Instance
        {
            get
            {
                if (instance != null) return instance;
                instance = FindAnyObjectByType<InventoryStatusParticles>();
                if (instance == null && Application.isPlaying)
                    instance = new GameObject("Inventory V3 Status Particles").AddComponent<InventoryStatusParticles>();
                return instance;
            }
        }

        private void Awake()
        {
            if (instance == null) instance = this;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        /// <summary>
        /// Plays <paramref name="prefab"/> at <paramref name="position"/>, following <paramref name="target"/>. Returns false
        /// when the same burst played on the same target within <see cref="RepeatSeconds"/>.
        /// </summary>
        public bool Play(GameObject prefab, Transform target, Vector3 position, float scale = 1f) =>
            Play(prefab, target, position, scale, null, false);

        /// <summary>
        /// Plays <paramref name="prefab"/> like <see cref="Play(GameObject, Transform, Vector3, float)"/>, with every
        /// particle's start colour set to <paramref name="tint"/> when given (white parts take it exactly: a pickup takes
        /// the item's rarity colour). <paramref name="allowRepeat"/> skips the repeat window (each piece of loot landing
        /// gets its own puff); the most-at-once limit still holds.
        /// </summary>
        public bool Play(GameObject prefab, Transform target, Vector3 position, float scale, Color? tint, bool allowRepeat)
        {
            if (prefab == null) return false;
            float now = Time.time;
            if (!allowRepeat)
            {
                long key = ((long)prefab.GetEntityId().GetHashCode() << 32) ^ (uint)(target != null ? target.GetEntityId().GetHashCode() : 0);
                if (lastPlayed.TryGetValue(key, out float last) && now - last < repeatSeconds) return false;
                lastPlayed[key] = now;
            }
            if (active.Count >= maxActive) Return(0);

            Playing burst = Take(prefab);
            Tint(burst, tint);
            Transform view = burst.Instance.transform;
            view.SetParent(target != null ? target : transform, true);
            view.SetPositionAndRotation(position, Quaternion.identity);
            bool reduced = InventoryMotion.Reduced();
            view.localScale = Vector3.one * Mathf.Max(0.05f, scale) * (reduced ? 0.75f : 1f);
            burst.Instance.SetActive(true);
            float longest = 0f;
            foreach (ParticleSystem system in burst.Systems)
            {
                ParticleSystem.MainModule main = system.main;
                main.stopAction = ParticleSystemStopAction.None;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.simulationSpeed = reduced ? 1.5f : 1f;
                system.Clear(false);
                system.Play(false);
                longest = Mathf.Max(longest, (main.duration + main.startLifetime.constantMax) / main.simulationSpeed);
            }
            burst.EndsAt = now + Mathf.Min(maxBurstSeconds, longest + 0.1f);
            active.Add(burst);
            PlayedCount++;
            LastPosition = position;
            if (lastPlayed.Count > 256) ForgetOld(now);
            return true;
        }

        private Playing Take(GameObject prefab)
        {
            if (pools.TryGetValue(prefab, out Stack<Playing> pool))
                while (pool.Count > 0)
                {
                    Playing reused = pool.Pop();
                    if (reused.Instance != null) return reused;
                }
            GameObject made = Instantiate(prefab, transform);
            made.name = prefab.name;
            made.SetActive(false);
            CreatedCount++;
            ParticleSystem[] systems = made.GetComponentsInChildren<ParticleSystem>(true);
            var colours = new ParticleSystem.MinMaxGradient[systems.Length];
            for (int i = 0; i < systems.Length; i++) colours[i] = systems[i].main.startColor;
            return new Playing { Prefab = prefab, Instance = made, Systems = systems, Colours = colours };
        }

        // Sets (or restores) the start colours of a pooled burst.
        private static void Tint(Playing burst, Color? tint)
        {
            if (tint == null && !burst.Tinted) return;
            for (int i = 0; i < burst.Systems.Length; i++)
            {
                if (burst.Systems[i] == null) continue;
                ParticleSystem.MainModule main = burst.Systems[i].main;
                main.startColor = tint.HasValue ? new ParticleSystem.MinMaxGradient(tint.Value) : burst.Colours[i];
            }
            burst.Tinted = tint.HasValue;
        }

        private void Update()
        {
            float now = Time.time;
            for (int i = active.Count - 1; i >= 0; i--)
                if (active[i].Instance == null || now >= active[i].EndsAt) Return(i);
            bolts?.Update(now);
        }

        // ─── Bolts (Thunderstrike's chain, Tempest's strikes) ────────────────────────────────────────────────────

        /// <summary>The flash played at each end of a bolt, in Resources.</summary>
        public const string ArcFlashResource = "InventoryV3ArcFlash";
        /// <summary>The old chain arc's material in Resources (no longer used; bolts use <see cref="InventoryStatusBolts"/>'s materials).</summary>
        public const string ArcMaterialResource = "InventoryV3ChainArc";
        private InventoryStatusBolts bolts;

        /// <summary>The bolts this player draws.</summary>
        public InventoryStatusBolts Bolts => bolts ?? (bolts = new InventoryStatusBolts(this));

        /// <summary>Bolts showing (or about to strike) now.</summary>
        public int ArcCount => bolts != null ? bolts.Count : 0;

        /// <summary>Plays a lightning bolt from <paramref name="from"/> to <paramref name="to"/> (an effect jumping between targets).</summary>
        public void PlayArc(Vector3 from, Vector3 to, Color color) => PlayBolt(from, to, color, InventoryBoltStyle.Chain, 0f);

        /// <summary>Plays a chain bolt that strikes after <paramref name="delay"/> seconds (a chain reaching targets one after another).</summary>
        public void PlayArc(Vector3 from, Vector3 to, Color color, float delay) => PlayBolt(from, to, color, InventoryBoltStyle.Chain, delay);

        /// <summary>
        /// Plays a lightning bolt in <paramref name="style"/> (a chain jump, or a strike from the sky), after
        /// <paramref name="delay"/> seconds. A flash plays where it lands, on the side facing where it came from.
        /// </summary>
        public void PlayBolt(Vector3 from, Vector3 to, Color color, InventoryBoltStyle style, float delay = 0f) =>
            Bolts.Play(from, to, color, style, delay, maxActive);

        private void Return(int index)
        {
            Playing burst = active[index];
            active.RemoveAt(index);
            if (burst.Instance == null) return;
            foreach (ParticleSystem system in burst.Systems)
                if (system != null) system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            burst.Instance.SetActive(false);
            burst.Instance.transform.SetParent(transform, false);
            if (!pools.TryGetValue(burst.Prefab, out Stack<Playing> pool)) pools[burst.Prefab] = pool = new Stack<Playing>();
            pool.Push(burst);
        }

        private void ForgetOld(float now)
        {
            expired.Clear();
            foreach (KeyValuePair<long, float> pair in lastPlayed)
                if (now - pair.Value >= repeatSeconds) expired.Add(pair.Key);
            foreach (long key in expired) lastPlayed.Remove(key);
        }
    }
}
