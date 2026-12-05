using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using MalbersAnimations.InputSystem;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace MalbersAnimations.Controls.Malbers
{
    /// <summary>
    /// The Character section for a Malbers character (MInputLink + PlayerInput). It lists only the buttons the character
    /// really uses: actions that at least one MInputLink row points to, where something listens to that row. Each is
    /// named after its rows ("Light attack · Heavy attack" for the one action both attacks use), not the action.
    /// </summary>
    public sealed class MalbersCharacterBindingProvider : PlayerInputBindingProvider
    {
        private static bool registered;

        public MalbersCharacterBindingProvider(MInputLink link)
            : base(link != null ? link.playerInput : null)
        {
            Link = link;
            DisplayName = link != null ? link.gameObject.name : "Character";
        }

        public MInputLink Link { get; }

        /// <summary>Lists every row, whether or not anything listens to it yet (the Helper's edit-time report).</summary>
        public bool IncludeUnlistened { get; set; }

        /// <summary>A provider for a Malbers character (MInputLink + PlayerInput), or null when it isn't one.</summary>
        public static InputActionBindingProvider CreateFor(GameObject player, bool includeUnlistened = false)
        {
            if (player == null) return null;
            var made = Create(player) as MalbersCharacterBindingProvider;
            if (made != null) made.IncludeUnlistened = includeUnlistened;
            return made;
        }

        public override bool IsAvailable => base.IsAvailable && Link != null;

        /// <summary>Lets <see cref="ControlCharacter"/> make this provider for Malbers characters. Safe to call often.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void EnsureRegistered()
        {
            if (registered) return;
            registered = true;
            ControlCharacter.AddFactory(100, Create);
        }

        private static InputActionBindingProvider Create(GameObject player)
        {
            MInputLink link = player.GetComponentInParent<MInputLink>();
            if (link == null) link = player.GetComponentInChildren<MInputLink>();
            return link != null && link.playerInput != null && link.playerInput.actions != null ? new MalbersCharacterBindingProvider(link) : null;
        }

        protected override List<ControlBindingRow> BuildRows()
        {
            var result = new List<ControlBindingRow>();
            MInputActionMap map = ActiveLinkMap();
            InputActionAsset actions = Player != null ? Player.actions : null;
            if (map == null || map.buttons == null || actions == null) return base.BuildRows();

            var order = new List<InputAction>();
            var names = new Dictionary<InputAction, List<string>>();
            foreach (MInputAction button in map.buttons)
            {
                InputAction action = Resolve(button, actions);
                if (action == null || action.type != InputActionType.Button || (!IncludeUnlistened && !HasListeners(button))) continue;
                if (!names.TryGetValue(action, out List<string> list))
                {
                    list = new List<string>();
                    names[action] = list;
                    order.Add(action);
                }
                string rowName = button.name != null ? button.name.Trim() : string.Empty;
                if (rowName.Length > 0 && !list.Contains(rowName)) list.Add(rowName);
            }

            foreach (InputAction action in order)
            {
                List<string> rowNames = names[action];
                // Prefer the rows' own names; one named exactly like the action adds nothing next to them.
                if (rowNames.Count > 1) rowNames.RemoveAll(name => string.Equals(name, action.name, StringComparison.OrdinalIgnoreCase));
                var labels = new List<string>();
                foreach (string name in rowNames) labels.Add(Tidy(name));
                ControlBindingRow row = ButtonRow(action, string.Join(" · ", labels));
                if (rowNames.Exists(IsMenuName))
                {
                    row.IsMenuButton = true;
                    int start = ControlDevices.BindingIndex(action, ControlDevice.Gamepad, 0);
                    if (start >= 0 && string.Equals(action.bindings[start].path, "<Gamepad>/start", StringComparison.OrdinalIgnoreCase))
                        row.Locked |= ControlDeviceMask.Gamepad;
                }
                result.Add(row);
            }

            // Move and Look (sticks) are shown, read-only.
            InputActionMap playerMap = ActiveMap;
            if (playerMap != null)
                foreach (InputAction action in playerMap.actions)
                    if (IsStick(action)) result.Add(ReadOnlyRow(action));
            return result;
        }

        private MInputActionMap ActiveLinkMap()
        {
            if (Link == null) return null;
            if (Link.ActiveMActionMap != null) return Link.ActiveMActionMap;
            if (Link.m_MapButtons == null || Link.m_MapButtons.Count == 0) return null;
            InputActionMap current = ActiveMap;
            if (current != null)
                foreach (MInputActionMap candidate in Link.m_MapButtons)
                    if (candidate != null && candidate.ActionMap != null && candidate.ActionMap.name == current.name) return candidate;
            return Link.m_MapButtons[0];
        }

        private static InputAction Resolve(MInputAction button, InputActionAsset actions)
        {
            if (button == null) return null;
            if (button.reference != null && button.reference.action != null)
            {
                InputAction byId = actions.FindAction(button.reference.action.id);
                if (byId != null) return byId;
                InputAction byName = actions.FindAction(button.reference.action.name, false);
                if (byName != null) return byName;
            }
            return button.Action;
        }

        private static readonly FieldInfo CallsField = typeof(UnityEventBase).GetField("m_Calls", BindingFlags.Instance | BindingFlags.NonPublic);
        private static FieldInfo runtimeCallsField;

        /// <summary>True when anything listens to the row: an inspector event, or something connected at runtime.</summary>
        private static bool HasListeners(MInputAction button)
        {
            foreach (UnityEventBase unityEvent in new UnityEventBase[]
                     {
                         button.OnInputChanged, button.OnInputDown, button.OnInputUp, button.OnInputPressed, button.OnLongPress, button.OnDoubleTap
                     })
            {
                if (unityEvent == null) continue;
                if (unityEvent.GetPersistentEventCount() > 0) return true;
                if (RuntimeListenerCount(unityEvent) > 0) return true;
            }
            return false;
        }

        private static int RuntimeListenerCount(UnityEventBase unityEvent)
        {
            try
            {
                object calls = CallsField?.GetValue(unityEvent);
                if (calls == null) return 0;
                runtimeCallsField ??= calls.GetType().GetField("m_RuntimeCalls", BindingFlags.Instance | BindingFlags.NonPublic);
                return runtimeCallsField?.GetValue(calls) is ICollection list ? list.Count : 0;
            }
            catch (Exception)
            {
                // Unknown Unity internals: treat the row as used rather than hide a real button.
                return 1;
            }
        }
    }
}
