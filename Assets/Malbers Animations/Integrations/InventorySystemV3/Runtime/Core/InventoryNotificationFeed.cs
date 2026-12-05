using System;
using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    public enum InventoryNotificationKind { Success, Warning, Error, Information }
    public enum InventoryNotificationOverflowPolicy { DropNewest, DropOldestPending }
    public enum InventoryNotificationState { Queued, Visible, Closing, Closed, Dropped }
    public enum InventoryNotificationCloseReason { Expired, Dismissed, Cleared, Overflow }

    public readonly struct InventoryNotificationHandle : IEquatable<InventoryNotificationHandle>
    {
        public InventoryNotificationHandle(string id) => Id = id ?? string.Empty;
        public string Id { get; }
        public bool IsValid => !string.IsNullOrWhiteSpace(Id);
        public bool Equals(InventoryNotificationHandle other) => string.Equals(Id, other.Id, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is InventoryNotificationHandle other && Equals(other);
        public override int GetHashCode() => Id == null ? 0 : StringComparer.Ordinal.GetHashCode(Id);
        public override string ToString() => Id ?? string.Empty;
    }

    public sealed class InventoryNotificationRequest
    {
        public InventoryNotificationRequest(InventoryNotificationKind kind, string title, string body)
        {
            Kind = kind;
            Title = title ?? string.Empty;
            Body = body ?? string.Empty;
        }

        public InventoryNotificationKind Kind { get; set; }
        /// <summary>What it is about; picks the category style (look, sound, duration, on/off).</summary>
        public InventoryNotificationCategory Category { get; set; }
        public string Title { get; set; }
        public string Body { get; set; }
        public float? Duration { get; set; }
        public Sprite Icon { get; set; }
        public InventoryItemDefinition Item { get; set; }
        public string CoalesceKey { get; set; }
        public int Quantity { get; set; }
    }

    public sealed class InventoryNotificationEntry
    {
        internal InventoryNotificationEntry(InventoryNotificationRequest request, float defaultDuration)
        {
            Id = Guid.NewGuid().ToString("N");
            Kind = request.Kind;
            Category = request.Category;
            Title = request.Title ?? string.Empty;
            Body = request.Body ?? string.Empty;
            Duration = Math.Max(0.1f, request.Duration ?? defaultDuration);
            RemainingSeconds = Duration;
            Icon = request.Icon;
            Item = request.Item;
            CoalesceKey = request.CoalesceKey ?? string.Empty;
            Quantity = Math.Max(0, request.Quantity);
            RepeatCount = 1;
            State = InventoryNotificationState.Queued;
        }

        public string Id { get; }
        public InventoryNotificationHandle Handle => new InventoryNotificationHandle(Id);
        public InventoryNotificationKind Kind { get; }
        public InventoryNotificationCategory Category { get; }
        public string Title { get; }
        public string Body { get; }
        public string DisplayBody => Quantity > 0 ? $"{Body} ×{Quantity}" : RepeatCount > 1 ? $"{Body} ×{RepeatCount}" : Body;
        public float Duration { get; }
        public float RemainingSeconds { get; internal set; }
        public Sprite Icon { get; }
        public InventoryItemDefinition Item { get; }
        public string CoalesceKey { get; }
        public int Quantity { get; private set; }
        public int RepeatCount { get; private set; }
        public InventoryNotificationState State { get; internal set; }
        public InventoryNotificationCloseReason CloseReason { get; internal set; }
        internal float ClosingSeconds { get; set; }
        internal float AgeSeconds { get; set; }

        internal void Coalesce(InventoryNotificationRequest request)
        {
            RepeatCount++;
            Quantity += Math.Max(0, request.Quantity);
            if (State == InventoryNotificationState.Visible) RemainingSeconds = Duration;
        }
    }

    public sealed class InventoryNotificationFeed
    {
        private readonly List<InventoryNotificationEntry> entries = new List<InventoryNotificationEntry>();
        private readonly Queue<InventoryNotificationEntry> queued = new Queue<InventoryNotificationEntry>();
        private int capacity;
        private int pendingCapacity;
        private InventoryNotificationOverflowPolicy overflowPolicy;
        private float defaultDuration;
        private float exitDuration;
        private bool coalesceRepeated;
        private float coalesceWindow;

        public InventoryNotificationFeed(int capacity = 4)
            : this(capacity, 32, InventoryNotificationOverflowPolicy.DropOldestPending, 4f, 0f, false, 1f) { }

        public InventoryNotificationFeed(int capacity, int pendingCapacity,
            InventoryNotificationOverflowPolicy overflowPolicy, float defaultDuration,
            float exitDuration, bool coalesceRepeated, float coalesceWindow)
        {
            this.capacity = Math.Max(1, capacity);
            this.pendingCapacity = Math.Max(0, pendingCapacity);
            this.overflowPolicy = overflowPolicy;
            this.defaultDuration = Math.Max(0.1f, defaultDuration);
            this.exitDuration = Math.Max(0f, exitDuration);
            this.coalesceRepeated = coalesceRepeated;
            this.coalesceWindow = Math.Max(0f, coalesceWindow);
        }

        public event Action Changed;
        public event Action<InventoryNotificationEntry> Published;
        public event Action<InventoryNotificationEntry> Queued;
        public event Action<InventoryNotificationEntry> Opened;
        public event Action<InventoryNotificationEntry> Coalesced;
        public event Action<InventoryNotificationEntry> Closing;
        public event Action<InventoryNotificationEntry> Closed;
        public event Action<InventoryNotificationEntry> Dropped;

        public IReadOnlyList<InventoryNotificationEntry> Entries => entries;
        public int Capacity => capacity;
        public int PendingCapacity => pendingCapacity;
        public int QueuedCount => queued.Count;

        public InventoryNotificationHandle Publish(InventoryNotificationRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (TryCoalesce(request, out InventoryNotificationEntry combined))
            {
                Coalesced?.Invoke(combined);
                Changed?.Invoke();
                return combined.Handle;
            }

            var entry = new InventoryNotificationEntry(request, defaultDuration);
            Published?.Invoke(entry);
            if (entries.Count < capacity)
            {
                Admit(entry);
                Changed?.Invoke();
                return entry.Handle;
            }

            if (pendingCapacity == 0 || (queued.Count >= pendingCapacity && overflowPolicy == InventoryNotificationOverflowPolicy.DropNewest))
            {
                Drop(entry);
                Changed?.Invoke();
                return entry.Handle;
            }

            if (queued.Count >= pendingCapacity) Drop(queued.Dequeue());
            entry.State = InventoryNotificationState.Queued;
            queued.Enqueue(entry);
            Queued?.Invoke(entry);
            Changed?.Invoke();
            return entry.Handle;
        }

        public InventoryNotificationHandle Push(InventoryNotificationKind kind, string title, string body,
            float duration = 4f, InventoryItemDefinition item = null) =>
            Publish(new InventoryNotificationRequest(kind, title, body) { Duration = duration, Item = item });

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            foreach (InventoryNotificationEntry entry in entries) entry.AgeSeconds += deltaTime;
            foreach (InventoryNotificationEntry entry in queued) entry.AgeSeconds += deltaTime;

            bool changed = false;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                InventoryNotificationEntry entry = entries[i];
                if (entry.State == InventoryNotificationState.Visible)
                {
                    entry.RemainingSeconds -= deltaTime;
                    if (entry.RemainingSeconds <= 0f)
                    {
                        BeginClosing(entry, InventoryNotificationCloseReason.Expired);
                        changed = true;
                        if (exitDuration > 0f) continue;
                        CompleteClose(entry, i);
                        continue;
                    }
                }
                if (entry.State != InventoryNotificationState.Closing) continue;
                entry.ClosingSeconds -= deltaTime;
                if (entry.ClosingSeconds > 0f) continue;
                CompleteClose(entry, i);
                changed = true;
            }

            if (PromotePending()) changed = true;
            if (changed) Changed?.Invoke();
        }

        public bool Dismiss(InventoryNotificationHandle handle) => Dismiss(handle.Id);

        public bool Dismiss(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            int activeIndex = entries.FindIndex(entry => string.Equals(entry.Id, id, StringComparison.Ordinal));
            if (activeIndex >= 0)
            {
                InventoryNotificationEntry entry = entries[activeIndex];
                if (entry.State == InventoryNotificationState.Closing) return false;
                BeginClosing(entry, InventoryNotificationCloseReason.Dismissed);
                if (exitDuration <= 0f)
                {
                    CompleteClose(entry, activeIndex);
                    PromotePending();
                }
                Changed?.Invoke();
                return true;
            }

            bool removed = false;
            int count = queued.Count;
            for (int i = 0; i < count; i++)
            {
                InventoryNotificationEntry entry = queued.Dequeue();
                if (!removed && string.Equals(entry.Id, id, StringComparison.Ordinal))
                {
                    entry.CloseReason = InventoryNotificationCloseReason.Dismissed;
                    entry.State = InventoryNotificationState.Dropped;
                    Dropped?.Invoke(entry);
                    removed = true;
                }
                else queued.Enqueue(entry);
            }
            if (removed) Changed?.Invoke();
            return removed;
        }

        public void Clear()
        {
            if (entries.Count == 0 && queued.Count == 0) return;
            foreach (InventoryNotificationEntry entry in entries)
            {
                entry.CloseReason = InventoryNotificationCloseReason.Cleared;
                entry.State = InventoryNotificationState.Closed;
                Closed?.Invoke(entry);
            }
            entries.Clear();
            while (queued.Count > 0)
            {
                InventoryNotificationEntry entry = queued.Dequeue();
                entry.CloseReason = InventoryNotificationCloseReason.Cleared;
                entry.State = InventoryNotificationState.Dropped;
                Dropped?.Invoke(entry);
            }
            Changed?.Invoke();
        }

        private bool TryCoalesce(InventoryNotificationRequest request, out InventoryNotificationEntry combined)
        {
            combined = null;
            if (!coalesceRepeated || string.IsNullOrWhiteSpace(request.CoalesceKey)) return false;
            combined = entries.Find(entry => entry.State == InventoryNotificationState.Visible &&
                entry.AgeSeconds <= coalesceWindow && string.Equals(entry.CoalesceKey, request.CoalesceKey, StringComparison.Ordinal));
            if (combined == null)
            {
                foreach (InventoryNotificationEntry entry in queued)
                {
                    if (entry.AgeSeconds <= coalesceWindow && string.Equals(entry.CoalesceKey, request.CoalesceKey, StringComparison.Ordinal))
                    {
                        combined = entry;
                        break;
                    }
                }
            }
            if (combined == null) return false;
            combined.Coalesce(request);
            return true;
        }

        private void Admit(InventoryNotificationEntry entry)
        {
            entry.State = InventoryNotificationState.Visible;
            entry.RemainingSeconds = entry.Duration;
            entry.ClosingSeconds = 0f;
            entries.Insert(0, entry);
            Opened?.Invoke(entry);
        }

        /// <summary>
        /// Changes the queue settings while running. More visible rows promote waiting messages straight away; fewer let
        /// the extra ones finish their time. The pending queue is trimmed to its new size.
        /// </summary>
        public void Configure(int visible, int pending, InventoryNotificationOverflowPolicy policy, float duration,
            float closing, bool coalesce, float window)
        {
            capacity = Math.Max(1, visible);
            pendingCapacity = Math.Max(0, pending);
            overflowPolicy = policy;
            defaultDuration = Math.Max(0.1f, duration);
            exitDuration = Math.Max(0f, closing);
            coalesceRepeated = coalesce;
            coalesceWindow = Math.Max(0f, window);
            while (queued.Count > pendingCapacity) Drop(queued.Dequeue());
            PromotePending();
            Changed?.Invoke();
        }

        private bool PromotePending()
        {
            bool promoted = false;
            while (entries.Count < capacity && queued.Count > 0)
            {
                Admit(queued.Dequeue());
                promoted = true;
            }
            return promoted;
        }

        private void BeginClosing(InventoryNotificationEntry entry, InventoryNotificationCloseReason reason)
        {
            entry.RemainingSeconds = 0f;
            entry.CloseReason = reason;
            entry.State = InventoryNotificationState.Closing;
            entry.ClosingSeconds = exitDuration;
            Closing?.Invoke(entry);
        }

        private void CompleteClose(InventoryNotificationEntry entry, int index)
        {
            entry.State = InventoryNotificationState.Closed;
            entries.RemoveAt(index);
            Closed?.Invoke(entry);
        }

        private void Drop(InventoryNotificationEntry entry)
        {
            entry.CloseReason = InventoryNotificationCloseReason.Overflow;
            entry.State = InventoryNotificationState.Dropped;
            Dropped?.Invoke(entry);
        }
    }
}
