using System;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A kind of ammo, such as Arrow, Bolt or Bullet. Ammo items say which kind they are, and ranged weapons say which
    /// kind they fire, so any arrows fit any bow. Made by the Helper's Ranged weapon and Ammo cards.
    /// </summary>
    [InventoryDescription("A kind of ammo (Arrow, Bolt, Bullet) shared by the ammo items and the weapons that fire them")]
    public sealed class InventoryAmmoType : ScriptableObject
    {
        [Tooltip("Stable identifier, saved with the player's chosen ammo. Never recycle an ID.")]
        [SerializeField] private string ammoTypeId;
        [SerializeField] private string displayName;
        [Tooltip("The plural shown to the player: \"No arrows\", \"Arrows (24)\". Empty uses the name.")]
        [SerializeField] private string pluralName;
        [SerializeField] private Sprite icon;

        public string AmmoTypeId => ammoTypeId;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        public string PluralName => string.IsNullOrWhiteSpace(pluralName) ? DisplayName : pluralName;
        public Sprite Icon => icon;

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(ammoTypeId)) ammoTypeId = Guid.NewGuid().ToString("N");
        }

        /// <summary>Sets its data. Used by the editor, demo tools, and tests.</summary>
        public void SetData(string id, string label, string plural = null, Sprite sprite = null)
        {
            ammoTypeId = string.IsNullOrWhiteSpace(id) ? Guid.NewGuid().ToString("N") : id;
            displayName = label;
            pluralName = plural;
            icon = sprite;
        }
    }
}
