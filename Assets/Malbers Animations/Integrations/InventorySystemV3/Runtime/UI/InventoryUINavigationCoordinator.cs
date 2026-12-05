using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Rebuilds all currently active navigation groups as one graph. Refreshing is deferred until LateUpdate so
    /// several inventory, paging, or interactability changes in one frame produce only one rebuild.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InventoryUINavigationCoordinator : MonoBehaviour
    {
        private bool rebuildRequested = true;

        private void OnEnable() => RequestRebuild();

        private void LateUpdate()
        {
            if (rebuildRequested) RebuildNow();
        }

        private void OnRectTransformDimensionsChange() => RequestRebuild();

        public void RequestRebuild() => rebuildRequested = true;

        public void RebuildNow()
        {
            rebuildRequested = false;
            InventoryUINavigationGroup[] groups = GetComponentsInChildren<InventoryUINavigationGroup>(false);
            for (int i = 0; i < groups.Length; i++) groups[i].CollectItems();
            for (int i = 0; i < groups.Length; i++) groups[i].ApplyNavigation();
        }
    }
}
