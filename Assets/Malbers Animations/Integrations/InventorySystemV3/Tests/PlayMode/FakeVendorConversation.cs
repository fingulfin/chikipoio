using System;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>Stands in for another dialogue system (QuestForge) in the vendor conversation tests.</summary>
    public sealed class FakeVendorConversation : MonoBehaviour, IInventoryVendorConversation
    {
        public int Begun { get; private set; }
        public bool Accept = true;
        public Action<InventoryVendorChoice> Choose { get; private set; }

        public bool Begin(InventoryVendor vendor, Action<InventoryVendorChoice> choose)
        {
            if (!Accept) return false;
            Begun++;
            Choose = choose;
            return true;
        }
    }
}
