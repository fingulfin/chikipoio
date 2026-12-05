using System;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Allocation-free page calculations shared by all bounded inventory views.</summary>
    public sealed class InventoryPageModel
    {
        private int itemCount;
        private int pageIndex;

        public InventoryPageModel(int pageSize)
        {
            if (pageSize <= 0) throw new ArgumentOutOfRangeException(nameof(pageSize));
            PageSize = pageSize;
        }

        public int PageSize { get; }
        public int ItemCount => itemCount;
        public int PageIndex => pageIndex;
        public int PageCount => Math.Max(1, (itemCount + PageSize - 1) / PageSize);
        public int FirstSourceIndex => pageIndex * PageSize;
        public int VisibleCount => Math.Max(0, Math.Min(PageSize, itemCount - FirstSourceIndex));
        public bool CanMovePrevious => pageIndex > 0;
        public bool CanMoveNext => pageIndex + 1 < PageCount;

        public bool SetItemCount(int count)
        {
            int previousPage = pageIndex;
            itemCount = Math.Max(0, count);
            pageIndex = Math.Min(pageIndex, PageCount - 1);
            return previousPage != pageIndex;
        }

        public bool SetPage(int index)
        {
            int clamped = Math.Max(0, Math.Min(index, PageCount - 1));
            if (clamped == pageIndex) return false;
            pageIndex = clamped;
            return true;
        }

        public bool MovePrevious() => SetPage(pageIndex - 1);
        public bool MoveNext() => SetPage(pageIndex + 1);

        public int GetSourceIndex(int localIndex)
        {
            return localIndex >= 0 && localIndex < VisibleCount ? FirstSourceIndex + localIndex : -1;
        }
    }
}
