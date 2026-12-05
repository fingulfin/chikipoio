using System;
using System.Collections.Generic;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>Something that shows upgrade reports, such as the upgrade popup.</summary>
    public interface IInventoryUpgradeReportHandler
    {
        /// <summary>True when this handler will show <paramref name="report"/> from <paramref name="feed"/>.</summary>
        bool Handles(InventoryUpgradeFeed feed, InventoryUpgradeReport report);
        void Show(InventoryUpgradeReport report);
    }

    /// <summary>
    /// Where upgrade results go: the station's Enhance, Enchant and Socket tabs, the upgrade item actions (scrolls,
    /// whetstones) and your own code publish an <see cref="InventoryUpgradeReport"/> here, and the upgrade popup shows it.
    /// One per player, from <see cref="InventoryV3Controller.UpgradeFeed"/>.
    /// </summary>
    public sealed class InventoryUpgradeFeed
    {
        private static readonly List<IInventoryUpgradeReportHandler> handlers = new List<IInventoryUpgradeReportHandler>();
        private static InventoryUpgradeFeed shared;

        public InventoryUpgradeFeed(InventoryV3Controller owner = null) => Owner = owner;

        /// <summary>The player this feed belongs to, or null for the shared feed.</summary>
        public InventoryV3Controller Owner { get; }

        /// <summary>Raised for every report published to this feed, shown or not.</summary>
        public event Action<InventoryUpgradeReport> Published;
        /// <summary>Raised for every report published to any feed.</summary>
        public static event Action<InventoryUpgradeFeed, InventoryUpgradeReport> AnyPublished;

        /// <summary>The player's feed, or a shared one when there is no player.</summary>
        public static InventoryUpgradeFeed For(InventoryV3Controller controller)
        {
            if (controller != null) return controller.UpgradeFeed;
            InventoryV3Controller player = InventoryV3Controller.Player;
            return player != null ? player.UpgradeFeed : shared ?? (shared = new InventoryUpgradeFeed());
        }

        public static void RegisterHandler(IInventoryUpgradeReportHandler handler)
        {
            if (handler != null && !handlers.Contains(handler)) handlers.Add(handler);
        }

        public static void UnregisterHandler(IInventoryUpgradeReportHandler handler) => handlers.Remove(handler);

        /// <summary>True when publishing <paramref name="report"/> would show it (a popup is listening and its kind is on).</summary>
        public bool WillShow(InventoryUpgradeReport report) => FindHandler(report) != null;

        /// <summary>
        /// Publishes <paramref name="report"/>. Returns true when it will be shown; when false, tell the player another way
        /// (the station sends a toast instead).
        /// </summary>
        public bool Publish(InventoryUpgradeReport report)
        {
            if (report == null) return false;
            Published?.Invoke(report);
            AnyPublished?.Invoke(this, report);
            IInventoryUpgradeReportHandler handler = FindHandler(report);
            if (handler == null) return false;
            handler.Show(report);
            return true;
        }

        private IInventoryUpgradeReportHandler FindHandler(InventoryUpgradeReport report)
        {
            if (report == null) return null;
            for (int i = handlers.Count - 1; i >= 0; i--)
            {
                IInventoryUpgradeReportHandler handler = handlers[i];
                if (handler == null || handler is UnityEngine.Object unityObject && unityObject == null)
                {
                    handlers.RemoveAt(i);
                    continue;
                }
            }
            foreach (IInventoryUpgradeReportHandler handler in handlers)
                if (handler.Handles(this, report)) return handler;
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            handlers.Clear();
            shared = null;
            AnyPublished = null;
        }
    }

    /// <summary>
    /// One modal at a time per screen: the first-time item modal and the upgrade popup take turns. A modal that can't
    /// open waits for <see cref="Released"/>.
    /// </summary>
    public static class InventoryModalQueue
    {
        private static readonly object NoCoordinator = new object();
        private static readonly Dictionary<object, object> holders = new Dictionary<object, object>();

        /// <summary>Raised when a modal closes and another may open.</summary>
        public static event Action<InventoryUIStateCoordinator> Released;

        private static object Key(InventoryUIStateCoordinator coordinator) => coordinator != null ? coordinator : NoCoordinator;

        public static bool IsHeld(InventoryUIStateCoordinator coordinator) =>
            holders.TryGetValue(Key(coordinator), out object holder) && holder != null && !(holder is UnityEngine.Object unity && unity == null);

        public static bool IsHeldBy(InventoryUIStateCoordinator coordinator, object owner) =>
            holders.TryGetValue(Key(coordinator), out object holder) && ReferenceEquals(holder, owner);

        /// <summary>Takes the screen for <paramref name="owner"/>. False when another modal has it.</summary>
        public static bool TryAcquire(InventoryUIStateCoordinator coordinator, object owner)
        {
            object key = Key(coordinator);
            if (IsHeld(coordinator) && !ReferenceEquals(holders[key], owner)) return false;
            holders[key] = owner;
            return true;
        }

        public static void Release(InventoryUIStateCoordinator coordinator, object owner)
        {
            object key = Key(coordinator);
            if (!holders.TryGetValue(key, out object holder) || !ReferenceEquals(holder, owner)) return;
            holders.Remove(key);
            Released?.Invoke(coordinator);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            holders.Clear();
            Released = null;
        }
    }
}
