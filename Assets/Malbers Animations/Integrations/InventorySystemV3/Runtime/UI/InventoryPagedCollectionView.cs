using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Text = TMPro.TMP_Text;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Reuses a fixed row pool while exposing an arbitrary data set through paging.
    /// Rows are cloned only when the configured scene pool is smaller than the page size.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InventoryPagedCollectionView : MonoBehaviour
    {
        [SerializeField, Min(1)] private int pageSize = 8;
        [SerializeField] private GameObject rowTemplate;
        [SerializeField] private List<GameObject> rowPool = new List<GameObject>();
        [SerializeField] private Button previousButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Text pageLabel;

        private InventoryPageModel page;
        private Action pageChanged;
        private bool initialized;

        public int PageSize => Mathf.Max(1, pageSize);
        public int VisibleCount => page?.VisibleCount ?? 0;
        public int PageIndex => page?.PageIndex ?? 0;
        public int PageCount => page?.PageCount ?? 1;

        public void Initialize(Action onPageChanged)
        {
            if (initialized) return;
            page = new InventoryPageModel(PageSize);
            pageChanged = onPageChanged;
            EnsurePool();
            if (previousButton != null) previousButton.onClick.AddListener(PreviousPage);
            if (nextButton != null) nextButton.onClick.AddListener(NextPage);
            initialized = true;
            RefreshChrome();
        }

        private void OnDestroy()
        {
            if (previousButton != null) previousButton.onClick.RemoveListener(PreviousPage);
            if (nextButton != null) nextButton.onClick.RemoveListener(NextPage);
        }

        public void SetItemCount(int count)
        {
            EnsureInitialized();
            page.SetItemCount(count);
            for (int i = 0; i < rowPool.Count; i++)
            {
                if (rowPool[i] != null) rowPool[i].SetActive(i < page.VisibleCount);
            }
            RefreshChrome();
        }

        public int GetSourceIndex(int localIndex)
        {
            EnsureInitialized();
            return page.GetSourceIndex(localIndex);
        }

        public Transform GetRow(int localIndex)
        {
            return localIndex >= 0 && localIndex < rowPool.Count && rowPool[localIndex] != null
                ? rowPool[localIndex].transform
                : null;
        }

        public void ShowSourceIndex(int sourceIndex)
        {
            EnsureInitialized();
            if (sourceIndex < 0) return;
            if (page.SetPage(sourceIndex / page.PageSize)) pageChanged?.Invoke();
            RefreshChrome();
        }

        /// <summary>Pages the collection: negative steps back, positive steps forward. Returns true if the page changed.
        /// Lets external input (e.g. controller triggers) drive the same paging as the on-screen pager buttons.</summary>
        public bool StepPage(int direction)
        {
            EnsureInitialized();
            bool moved = direction < 0 ? page.MovePrevious() : page.MoveNext();
            if (moved) pageChanged?.Invoke();
            RefreshChrome();
            return moved;
        }

        private void PreviousPage()
        {
            if (page.MovePrevious()) pageChanged?.Invoke();
            RefreshChrome();
        }

        private void NextPage()
        {
            if (page.MoveNext()) pageChanged?.Invoke();
            RefreshChrome();
        }

        private void EnsureInitialized()
        {
            if (!initialized) Initialize(null);
        }

        private void EnsurePool()
        {
            rowPool.RemoveAll(row => row == null);
            if (rowTemplate == null && rowPool.Count > 0) rowTemplate = rowPool[0];
            while (rowPool.Count < PageSize && rowTemplate != null)
            {
                GameObject row = Instantiate(rowTemplate, transform, false);
                row.name = $"{rowTemplate.name} {rowPool.Count + 1}";
                rowPool.Add(row);
            }
        }

        private void RefreshChrome()
        {
            if (pageLabel != null && pageLabel.transform.parent != null)
                pageLabel.transform.parent.gameObject.SetActive(page != null && page.PageCount > 1);
            if (previousButton != null) previousButton.interactable = page != null && page.CanMovePrevious;
            if (nextButton != null) nextButton.interactable = page != null && page.CanMoveNext;
            if (pageLabel != null) pageLabel.text = page != null ? $"{page.PageIndex + 1} / {page.PageCount}" : "1 / 1";
            GetComponentInParent<InventoryUINavigationCoordinator>()?.RequestRebuild();
        }

#if UNITY_EDITOR
        public void EditorConfigure(
            int visibleRows,
            GameObject template,
            IEnumerable<GameObject> rows,
            Button previous,
            Button next,
            Text label)
        {
            pageSize = Mathf.Max(1, visibleRows);
            rowTemplate = template;
            rowPool = rows != null ? new List<GameObject>(rows) : new List<GameObject>();
            previousButton = previous;
            nextButton = next;
            pageLabel = label;
        }
#endif
    }
}
