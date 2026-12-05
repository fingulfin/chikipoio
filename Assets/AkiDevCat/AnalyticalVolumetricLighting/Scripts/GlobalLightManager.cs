using System.Collections;
using System.Collections.Generic;
using AkiDevCat.AVL.Components;
using UnityEngine;
using UnityEngine.Events;

namespace AkiDevCat.AVL
{
    public static class GlobalLightManager
    {
        public static readonly UnityEvent<VolumetricLight> OnActiveLightAdded = new();
        public static readonly UnityEvent<VolumetricLight> OnActiveLightRemoved = new();
        
        private static readonly Dictionary<EntityId, VolumetricLight> ActiveLights = new();

        internal static IEnumerable<KeyValuePair<EntityId, VolumetricLight>> AsEnumerable() => ActiveLights;

        internal static bool AddActiveLight(VolumetricLight light)
        {
            if (ActiveLights.TryAdd(light.GetEntityId(), light))
            {
                OnActiveLightAdded.Invoke(light);
                return true;
            }

            return false;
        }
        
        internal static bool RemoveActiveLight(VolumetricLight light)
        {
            if (ActiveLights.Remove(light.GetEntityId()))
            {
                OnActiveLightRemoved.Invoke(light);
                return true;
            }

            return false;
        }

        internal static VolumetricLight GetActiveLight(EntityId entityID)
        {
            if (ActiveLights.TryGetValue(entityID, out var result))
            {
                return result;
            }

            return null;
        }
    }
}