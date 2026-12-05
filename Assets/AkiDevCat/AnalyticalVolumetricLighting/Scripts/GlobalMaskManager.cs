using AkiDevCat.AVL.Components;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace AkiDevCat.AVL
{
    public static class GlobalMaskManager
    {
        public static readonly UnityEvent<VolumetricLightMask> OnActiveMaskAdded = new();
        public static readonly UnityEvent<VolumetricLightMask> OnActiveMaskRemoved = new();
        
        private static readonly Dictionary<EntityId, VolumetricLightMask> ActiveMasks = new();

        internal static bool AddActiveMask(VolumetricLightMask mask)
        {
            if (ActiveMasks.TryAdd(mask.GetEntityId(), mask))
            {
                OnActiveMaskAdded.Invoke(mask);
                return true;
            }

            return false;
        }
        
        internal static bool RemoveActiveMask(VolumetricLightMask mask)
        {
            if (ActiveMasks.Remove(mask.GetEntityId()))
            {
                OnActiveMaskRemoved.Invoke(mask);
                return true;
            }

            return false;
        }

        internal static VolumetricLightMask GetActiveMask(EntityId entityID)
        {
            if (ActiveMasks.TryGetValue(entityID, out var result))
            {
                return result;
            }

            return null;
        }
    }
}