using System.Collections.Generic;
using MalbersAnimations.Controls;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MalbersAnimations.InventorySystem.V3.Malbers
{
    /// <summary>
    /// Inventory V3's clash layout for a Malbers character (CONTROL_REBINDING_PLAN 4.6, mockup plate 07). While V3
    /// manages the character's weapons and nothing uses Malbers holsters, the hotbar owns the D-pad and the holster
    /// buttons are switched off. The speed keys move off the hotbar's 1 and 2, and QuestForge's journal and map rows move
    /// off the D-pad. Each rule applies only where that clash really exists, and removing V3 puts everything back.
    /// While V3 presents the character's weapons, the gamepad triggers follow the usual layout: the left trigger aims
    /// (a bow) or blocks, the right trigger attacks or fires. Malbers' own input asset has them the other way round
    /// (Action1, the attack, on the left trigger); the mouse is unchanged.
    /// </summary>
    public static class MalbersInventoryControlLayout
    {
        public const string HandledByHotbar = "Handled by the hotbar";

        private static readonly object Owner = new object();
        private static readonly HashSet<Object> managersWithoutHolsters = new HashSet<Object>();
        private static readonly HashSet<Object> managersWithHolsters = new HashSet<Object>();
        private static bool hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            managersWithoutHolsters.Clear();
            managersWithHolsters.Clear();
            hooked = false;
        }

        /// <summary>Called by the weapon bridges as they start and stop presenting the loadout on the character.</summary>
        public static void SetManagesWeapons(Object bridge, bool manages, bool usesHolsters)
        {
            if (bridge == null) return;
            managersWithoutHolsters.Remove(bridge);
            managersWithHolsters.Remove(bridge);
            if (manages) (usesHolsters ? managersWithHolsters : managersWithoutHolsters).Add(bridge);
            Update();
        }

        /// <summary>True while the hotbar owns the D-pad (holster buttons switched off).</summary>
        public static bool HotbarOwnsTheDpad
        {
            get
            {
                managersWithoutHolsters.RemoveWhere(bridge => bridge == null);
                managersWithHolsters.RemoveWhere(bridge => bridge == null);
                return managersWithoutHolsters.Count > 0 && managersWithHolsters.Count == 0;
            }
        }

        /// <summary>True while a V3 weapon bridge presents the character's weapons.</summary>
        public static bool ManagesWeapons
        {
            get
            {
                managersWithoutHolsters.RemoveWhere(bridge => bridge == null);
                managersWithHolsters.RemoveWhere(bridge => bridge == null);
                return managersWithoutHolsters.Count + managersWithHolsters.Count > 0;
            }
        }

        /// <summary>Works out the rules again (the character or the weapon bridges changed).</summary>
        public static void Update()
        {
            if (!hooked)
            {
                hooked = true;
                ControlCharacter.Changed += Update;
            }
            ControlLayouts.Set(Owner, RulesFor(ControlCharacter.Current, HotbarOwnsTheDpad, ManagesWeapons));
        }

        /// <summary>The layout's rules for a character, given whether the hotbar owns the D-pad (the Helper uses this too).</summary>
        public static List<ControlLayoutRule> RulesFor(InputActionBindingProvider character, bool hotbarOwnsDpad) =>
            RulesFor(character, hotbarOwnsDpad, true);

        /// <summary>The layout's rules; <paramref name="managesWeapons"/> adds the trigger layout (aim or block left, attack or fire right).</summary>
        public static List<ControlLayoutRule> RulesFor(InputActionBindingProvider character, bool hotbarOwnsDpad, bool managesWeapons)
        {
            var rules = new List<ControlLayoutRule>();
            if (character != null && character.IsAvailable)
            {
                string id = character.Id;
                if (hotbarOwnsDpad)
                    foreach (string holster in new[] { "Holster1", "Holster2", "Holster3" })
                        if (character.FindAction(holster) != null) rules.Add(ControlLayoutRule.Off(id, holster, HandledByHotbar));
                // The hotbar uses keys 1 to 0: speed down and up move to Z and V when they sit on 1 and 2.
                AddWhen(rules, character, "SpeedDown", ControlDevice.KeyboardMouse, "<Keyboard>/1", "<Keyboard>/z");
                AddWhen(rules, character, "SpeedUp", ControlDevice.KeyboardMouse, "<Keyboard>/2", "<Keyboard>/v");
                // QuestForge's rows on the character: the D-pad is the hotbar's and Swap Hands'.
                AddWhen(rules, character, "OpenJournal", ControlDevice.Gamepad, "<Gamepad>/dpad/right", "<Gamepad>/select");
                AddWhen(rules, character, "OpenMap", ControlDevice.Gamepad, "<Gamepad>/dpad/up", string.Empty);
                // Aim (or block) on the left trigger, attack (or fire) on the right, as in most games.
                if (managesWeapons)
                {
                    AddWhen(rules, character, "Action1", ControlDevice.Gamepad, "<Gamepad>/leftTrigger", "<Gamepad>/rightTrigger");
                    AddWhen(rules, character, "Action2", ControlDevice.Gamepad, "<Gamepad>/rightTrigger", "<Gamepad>/leftTrigger");
                }
            }
            return rules;
        }

        private static void AddWhen(List<ControlLayoutRule> rules, InputActionBindingProvider character, string action, ControlDevice device,
            string whenDefault, string path)
        {
            InputAction found = character.FindAction(action);
            int index = ControlDevices.BindingIndex(found, device, 0);
            if (index < 0 || !string.Equals(found.bindings[index].path, whenDefault, System.StringComparison.OrdinalIgnoreCase)) return;
            rules.Add(ControlLayoutRule.Default(character.Id, action, device, path));
        }
    }
}
