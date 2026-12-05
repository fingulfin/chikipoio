// Last Change: 11/9/2026 1:50pm
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace MalbersAnimations.Utilities
{
    /// <summary>Runs the area checks of every Trigger Proxy in Interval Query mode from one Update, spread across frames</summary>
    [AddComponentMenu("")]
    public sealed class TriggerProxyQueries : MonoBehaviour
    {
        /// <summary>Reach of a tagged character, cached for the Tags query path</summary>
        public sealed class TaggedColliders
        {
            /// <summary>Root of the character (its IObjectCore, or the tagged GameObject itself)</summary>
            public GameObject Root;
            /// <summary>Transform of the Root (cached to skip a native call per read)</summary>
            public Transform RootTransform;
            /// <summary>Distance from the Root position that contains every collider, plus slack for animation</summary>
            public float Reach;
            /// <summary>Time the entry was built</summary>
            public float Time;
        }

        /// <summary>Positions and reach of every character holding a Tag, gathered once per frame and shared by every Proxy that checks that Tag</summary>
        public sealed class TagSnapshot
        {
            /// <summary>Frame the snapshot was gathered on</summary>
            public int Frame = -1;
            /// <summary>Valid entries in the arrays</summary>
            public int Count;
            /// <summary>Root position of each tagged character</summary>
            public Vector3[] Positions = new Vector3[16];
            /// <summary>Reach of each tagged character (see TaggedColliders.Reach)</summary>
            public float[] Reach = new float[16];
        }

        /// <summary>Seconds a tagged character's collider list is reused before it is gathered again</summary>
        public const float TaggedRefresh = 2f;

        private static readonly Dictionary<Tag, TagSnapshot> s_Snapshots = new();

        private static TriggerProxyQueries s_Runner;
        private static readonly List<TriggerProxy> s_Proxies = new();
        private static TriggerProxy[] s_Snapshot = new TriggerProxy[16];
        private static readonly Dictionary<GameObject, TaggedColliders> s_Tagged = new();
        private static readonly List<GameObject> s_Stale = new();
        private static float s_NextPurge;

        private static readonly ProfilerMarker k_Marker = new("TriggerProxy.Query");

        /// <summary>Number of Trigger Proxies currently checked by queries</summary>
        public static int Count => s_Proxies.Count;

        /// <summary>Clears the static state when Domain Reload is off</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_Runner = null;
            s_Proxies.Clear();
            s_Tagged.Clear();
            s_Snapshots.Clear();
            s_NextPurge = 0;
        }

        /// <summary>Returns this frame's positions and reach of every active character holding the Tag. The first Proxy asking in a frame gathers them; the rest read plain arrays</summary>
        internal static TagSnapshot GetSnapshot(Tag tag)
        {
            if (!s_Snapshots.TryGetValue(tag, out var snap))
            {
                snap = new TagSnapshot();
                s_Snapshots[tag] = snap;
            }

            int frame = UnityEngine.Time.frameCount;
            if (snap.Frame == frame) return snap;

            snap.Frame = frame;
            snap.Count = 0;

            var set = tag.gameObjects;
            if (set == null || set.Count == 0) return snap;

            if (snap.Positions.Length < set.Count)
            {
                int size = Mathf.NextPowerOfTwo(set.Count);
                snap.Positions = new Vector3[size];
                snap.Reach = new float[size];
            }

            foreach (var holder in set)
            {
                if (holder == null || !holder.activeInHierarchy) continue;

                var entry = GetTaggedColliders(holder);
                if (entry.Root == null) continue;

                snap.Positions[snap.Count] = entry.RootTransform.position;
                snap.Reach[snap.Count] = entry.Reach;
                snap.Count++;
            }
            return snap;
        }

        /// <summary>Adds a Proxy to the scheduler. Its first check runs on the next frame</summary>
        internal static void Register(TriggerProxy proxy)
        {
            if (proxy.queryIndex < 0)
            {
                proxy.queryIndex = s_Proxies.Count;
                s_Proxies.Add(proxy);
                proxy.nextQueryTime = 0f;    //0 = first check on the next frame, then spread (see Update)
            }

            //Checked even for registered Proxies: if the runner was destroyed, the next enable brings it back
            if (s_Runner == null && Application.isPlaying && !s_Quitting)
            {
                var go = new GameObject("[Malbers Trigger Proxy Queries]");
                DontDestroyOnLoad(go);
                s_Runner = go.AddComponent<TriggerProxyQueries>();
            }
        }

        /// <summary>True once the application is quitting: no runner is created during teardown</summary>
        private static bool s_Quitting;

        /// <summary>Hooks the quitting flag when Play starts</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void HookQuitting()
        {
            s_Quitting = false;
            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
        }

        /// <summary>Marks the application as quitting</summary>
        private static void OnQuitting() => s_Quitting = true;

        /// <summary>Removes a Proxy from the scheduler (O(1) swap remove)</summary>
        internal static void Unregister(TriggerProxy proxy)
        {
            int i = proxy.queryIndex;
            if (i < 0) return;
            proxy.queryIndex = -1;

            int last = s_Proxies.Count - 1;
            if (i < last)
            {
                var moved = s_Proxies[last];
                s_Proxies[i] = moved;
                moved.queryIndex = i;
            }
            s_Proxies.RemoveAt(last);
        }

        /// <summary>Returns the cached reach of the character a tagged GameObject belongs to, measured again every TaggedRefresh seconds</summary>
        internal static TaggedColliders GetTaggedColliders(GameObject holder)
        {
            float now = UnityEngine.Time.time;

            if (s_Tagged.TryGetValue(holder, out var entry) && entry.Root != null && now - entry.Time < TaggedRefresh)
                return entry;

            entry ??= new TaggedColliders();

            //Without an IObjectCore use the top of the hierarchy: the Tag test also accepts colliders on parents of the tagged object
            var core = holder.GetComponentInParent<IObjectCore>(true);
            entry.Root = core != null ? core.transform.gameObject : holder.transform.root.gameObject;
            entry.RootTransform = entry.Root.transform;
            var pos = entry.RootTransform.position;
            float reach = 0f;
            foreach (var col in entry.Root.GetComponentsInChildren<Collider>(true))
            {
                if (col == null) continue;

                if (col.enabled && col.gameObject.activeInHierarchy)
                {
                    var b = col.bounds;
                    reach = Mathf.Max(reach, Vector3.Distance(pos, b.center) + b.extents.magnitude);
                }
                else //Off right now (spawn, ragdoll...): its bounds are empty, so count its position so turning it on later is still in reach
                    reach = Mathf.Max(reach, Vector3.Distance(pos, col.transform.position));
            }
            entry.Reach = reach + 1f;                                       //slack for animation between refreshes
            entry.Time = now - Random.value * TaggedRefresh * 0.5f;         //spread the refreshes so they do not all land on one frame

            s_Tagged[holder] = entry;
            return entry;
        }

        /// <summary>Runs the checks that are due, then purges cache entries of characters that are gone</summary>
        private void Update()
        {
            int n = s_Proxies.Count;

            if (n > 0)
            {
                if (s_Snapshot.Length < n) s_Snapshot = new TriggerProxy[Mathf.NextPowerOfTwo(n)];
                s_Proxies.CopyTo(s_Snapshot);       //a listener can enable/disable Proxies while we iterate
                float now = Time.time;

                for (int i = 0; i < n; i++)
                {
                    var proxy = s_Snapshot[i];
                    s_Snapshot[i] = null;
                    if (proxy == null || proxy.queryIndex < 0 || now < proxy.nextQueryTime) continue;

                    //Proxies enabled on the same frame (a scene load) check together once, then their next checks are spread over a whole
                    //interval; after that a little jitter keeps them from lining up again
                    bool first = proxy.nextQueryTime == 0f;
                    proxy.nextQueryTime = now + proxy.queryInterval * (first ? Random.Range(0.05f, 1f) : Random.Range(0.85f, 1.15f));

                    k_Marker.Begin(proxy);
                    try { proxy.RunQuery(); }
                    catch (System.Exception e) { Debug.LogException(e, proxy); }
                    finally { k_Marker.End(); }
                }
            }

            PurgeTagged();
        }

        /// <summary>Drops cached tagged characters that were destroyed or not used for a while</summary>
        private static void PurgeTagged()
        {
            float now = Time.time;
            if (now < s_NextPurge || s_Tagged.Count == 0) return;
            s_NextPurge = now + 10f;

            s_Stale.Clear();
            foreach (var pair in s_Tagged)
                if (pair.Key == null || now - pair.Value.Time > TaggedRefresh * 4f) s_Stale.Add(pair.Key);

            foreach (var key in s_Stale) s_Tagged.Remove(key);
            s_Stale.Clear();
        }

        /// <summary>Lets the runner be created again if it gets destroyed</summary>
        private void OnDestroy()
        {
            if (s_Runner == this) s_Runner = null;
        }
    }
}
