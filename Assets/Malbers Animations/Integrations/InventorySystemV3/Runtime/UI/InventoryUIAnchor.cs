using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Stable identity for a piece of runtime UI. Tools, tests, and integrations find UI by this ID instead of by hierarchy
    /// path, so layouts can change without breaking them. IDs are listed in <see cref="InventoryUIIds"/>.
    /// </summary>
    [InventoryDescription("Named point other systems use to find this UI")]
    [DisallowMultipleComponent]
    public sealed class InventoryUIAnchor : MonoBehaviour
    {
        [SerializeField] private string id;

        public string Id => id;

        public void SetId(string value) => id = value;

        /// <summary>Returns the anchor with <paramref name="anchorId"/> under <paramref name="root"/>, including inactive objects.</summary>
        public static InventoryUIAnchor Find(Transform root, string anchorId)
        {
            if (root == null || string.IsNullOrEmpty(anchorId)) return null;
            foreach (InventoryUIAnchor anchor in root.GetComponentsInChildren<InventoryUIAnchor>(true))
                if (anchor.id == anchorId) return anchor;
            return null;
        }

        /// <summary>Returns a component on the anchored object, or null.</summary>
        public static T Find<T>(Transform root, string anchorId) where T : Component
        {
            InventoryUIAnchor anchor = Find(root, anchorId);
            return anchor != null ? anchor.GetComponent<T>() : null;
        }

        /// <summary>Returns the anchor with <paramref name="anchorId"/> in any loaded scene, including inactive objects.</summary>
        public static InventoryUIAnchor FindInScene(string anchorId)
        {
            if (string.IsNullOrEmpty(anchorId)) return null;
            foreach (InventoryUIAnchor anchor in FindObjectsByType<InventoryUIAnchor>(FindObjectsInactive.Include))
                if (anchor.id == anchorId) return anchor;
            return null;
        }

        /// <summary>Every anchor ID under <paramref name="root"/>, for validation.</summary>
        public static IEnumerable<string> IdsUnder(Transform root)
        {
            if (root == null) yield break;
            foreach (InventoryUIAnchor anchor in root.GetComponentsInChildren<InventoryUIAnchor>(true)) yield return anchor.id;
        }
    }
}
