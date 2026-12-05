using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryTrailNodeState
    {
        Reached,
        Next,
        Ahead
    }

    /// <summary>
    /// A horizontal row of diamond nodes joined by a path: reached nodes are checked and the walked path is solid;
    /// the next node is outlined with a halo; later nodes are dashed on a dotted path. Milestone nodes are drawn larger.
    /// Used for enhancement levels and other ordered progress.
    /// </summary>
    [InventoryDescription("Row of diamond nodes that shows progress and milestones")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class InventoryDiamondTrail : MonoBehaviour, IInventoryThemeable
    {
        [SerializeField] private InventoryUITheme theme;
        [SerializeField, Min(1)] private int nodeCount = 11;
        [Tooltip("Highest reached node index; -1 means none reached.")]
        [SerializeField] private int reached = -1;
        [SerializeField] private int[] milestones = Array.Empty<int>();
        [SerializeField, Min(1f)] private float nodeSize = 24f;
        [SerializeField, Min(1f)] private float emphasisSize = 34f;
        [SerializeField, Min(1f)] private float pathThickness = 3f;

        private readonly List<Image> nodes = new List<Image>();
        private readonly List<Image> halos = new List<Image>();
        private Image walked;
        private Image ahead;

        public int NodeCount => nodeCount;
        public int Reached => reached;

        public static InventoryTrailNodeState GetNodeState(int index, int reached) =>
            index <= reached ? InventoryTrailNodeState.Reached
            : index == reached + 1 ? InventoryTrailNodeState.Next
            : InventoryTrailNodeState.Ahead;

        public static bool IsMilestone(int index, IReadOnlyCollection<int> milestones)
        {
            if (milestones == null) return false;
            foreach (int milestone in milestones) if (milestone == index) return true;
            return false;
        }

        /// <summary>Horizontal centre of a node as a 0..1 fraction of the trail width.</summary>
        public static float NodePosition(int index, int count) => count <= 1 ? 0.5f : index / (float)(count - 1);

        public InventoryTrailNodeState GetState(int index) => GetNodeState(index, reached);
        public Image GetNode(int index) => index >= 0 && index < nodes.Count ? nodes[index] : null;

        public void Configure(InventoryUITheme value, int count, int reachedIndex, params int[] milestoneIndices)
        {
            theme = value;
            nodeCount = Mathf.Max(1, count);
            milestones = milestoneIndices ?? Array.Empty<int>();
            SetReached(reachedIndex);
        }

        public void ApplyTheme(InventoryUITheme value)
        {
            theme = value;
            if (walked != null) Style();
        }

        public void SetReached(int index)
        {
            reached = Mathf.Clamp(index, -1, nodeCount - 1);
            Rebuild();
        }

        private void OnEnable() => Rebuild();
        private void OnRectTransformDimensionsChange() { if (isActiveAndEnabled) Layout(); }

        private void Rebuild()
        {
            var rect = (RectTransform)transform;
            if (walked == null) walked = CreateImage("Walked Path", rect);
            if (ahead == null) ahead = CreateImage("Path Ahead", rect);
            while (nodes.Count < nodeCount)
            {
                halos.Add(CreateImage("Halo " + nodes.Count, rect));
                nodes.Add(CreateImage("Node " + nodes.Count, rect));
            }

            for (int i = 0; i < nodes.Count; i++)
            {
                bool used = i < nodeCount;
                nodes[i].gameObject.SetActive(used);
                halos[i].gameObject.SetActive(used && GetState(i) == InventoryTrailNodeState.Next);
            }

            Style();
            Layout();
        }

        private void Style()
        {
            Color accent = theme != null ? theme.AccentColor : Color.yellow;
            Color muted = theme != null ? theme.TextSecondaryColor : Color.gray;
            walked.sprite = null;
            walked.color = accent;
            ahead.sprite = theme != null && theme.DottedLine != null ? theme.DottedLine : null;
            ahead.type = ahead.sprite != null ? Image.Type.Tiled : Image.Type.Simple;
            ahead.color = new Color(muted.r, muted.g, muted.b, 0.8f);

            for (int i = 0; i < nodeCount; i++)
            {
                InventoryTrailNodeState state = GetState(i);
                Image node = nodes[i];
                node.sprite = theme == null ? null
                    : state == InventoryTrailNodeState.Reached ? theme.DiamondCheck
                    : state == InventoryTrailNodeState.Next ? theme.DiamondOutline
                    : theme.DiamondDashed;
                node.preserveAspect = true;
                node.color = state == InventoryTrailNodeState.Ahead ? new Color(muted.r, muted.g, muted.b, 0.75f) : accent;
                Image halo = halos[i];
                halo.sprite = theme != null ? theme.DiamondFilled : null;
                halo.color = new Color(accent.r, accent.g, accent.b, 0.16f);
            }
        }

        private void Layout()
        {
            if (walked == null) return;
            var rect = (RectTransform)transform;
            float width = rect.rect.width;
            float left = nodeSize * 0.5f, usable = Mathf.Max(0f, width - nodeSize);
            float walkedEnd = reached < 0 ? 0f : NodePosition(reached, nodeCount) * usable;
            Place(walked.rectTransform, left, walkedEnd, pathThickness);
            Place(ahead.rectTransform, left + walkedEnd, usable - walkedEnd, pathThickness);

            for (int i = 0; i < nodeCount; i++)
            {
                bool emphasis = IsMilestone(i, milestones) || GetState(i) == InventoryTrailNodeState.Next;
                float size = emphasis ? emphasisSize : nodeSize;
                float x = left + NodePosition(i, nodeCount) * usable;
                PlaceCentered(nodes[i].rectTransform, x, size);
                PlaceCentered(halos[i].rectTransform, x, emphasisSize * 1.35f);
            }
        }

        private static void Place(RectTransform target, float x, float width, float height)
        {
            target.anchorMin = target.anchorMax = new Vector2(0f, 0.5f);
            target.pivot = new Vector2(0f, 0.5f);
            target.anchoredPosition = new Vector2(x, 0f);
            target.sizeDelta = new Vector2(Mathf.Max(0f, width), height);
        }

        private static void PlaceCentered(RectTransform target, float x, float size)
        {
            target.anchorMin = target.anchorMax = new Vector2(0f, 0.5f);
            target.pivot = new Vector2(0.5f, 0.5f);
            target.anchoredPosition = new Vector2(x, 0f);
            target.sizeDelta = new Vector2(size, size);
        }

        private static Image CreateImage(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }
    }
}
