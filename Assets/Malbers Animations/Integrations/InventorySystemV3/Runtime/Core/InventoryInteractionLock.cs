using System;

namespace MalbersAnimations.InventorySystem.V3
{
    public sealed class InventoryInteractionLock
    {
        public event Action Changed;

        public bool IsLocked { get; private set; }
        public string Reason { get; private set; } = string.Empty;

        public bool Lock(string reason)
        {
            if (IsLocked)
            {
                return false;
            }

            IsLocked = true;
            Reason = string.IsNullOrWhiteSpace(reason)
                ? "Inventory is unavailable during the current interaction."
                : reason;
            Changed?.Invoke();
            return true;
        }

        public bool Unlock()
        {
            if (!IsLocked)
            {
                return false;
            }

            IsLocked = false;
            Reason = string.Empty;
            Changed?.Invoke();
            return true;
        }
    }
}
