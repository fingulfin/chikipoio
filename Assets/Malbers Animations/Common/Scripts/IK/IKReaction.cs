// Last Change: 10/30/2026 12:00pm
using MalbersAnimations.Reactions;
using MalbersAnimations.Scriptables;
using System;
using UnityEngine;

namespace MalbersAnimations.IK
{
    [System.Serializable, AddTypeMenu("Malbers/IK")]
    [HelpURL(ReactionDocs.Malbers + "ik")]
    public class IKReaction : Reaction
    {
        public override string DynamicName =>
            $"IK {ActionName} [{SetName}]{(SetScale ? $" x{Scale.Value}" : string.Empty)}{TargetsName}";

        /// <summary>Action part of the Dynamic Name</summary>
        private string ActionName => UseProfile ? (action == IKReactionType.Activate ? "Play Profile" : "Stop Profile") : action.ToString();

        /// <summary>IK Set or Profile part of the Dynamic Name</summary>
        private string SetName => UseProfile ? (Profile != null ? Profile.name : "None") : IKSet.Value;

        /// <summary>Targets part of the Dynamic Name</summary>
        private string TargetsName
        {
            get
            {
                if (targets != null && targets.Length > 0) return $" ({targetAction} {targets.Length})";
                return targetAction == IKReactionTargetType.RestoreTargets ? " (Restore All Targets)" : string.Empty;
            }
        }

        public override Type ReactionType => typeof(IIKSource);
        public enum IKReactionType { Activate, Deactivate }
        public enum IKReactionTargetType { SetTargets, ClearTargets, RestoreTargets }

        [Tooltip("Activate: enables the IK Set, or plays the IK Set Profile.\nDeactivate: disables the IK Set, or stops the IK Set Profile")]
        public IKReactionType action = IKReactionType.Activate;

        /// <summary>Play/Stop an IK Set Profile asset instead of an IK Set of the IK Manager</summary>
        [Tooltip("Play (Activate) or Stop (Deactivate) an IK Set Profile asset instead of an IK Set of the IK Manager.\n" +
            "Each character plays its own Runtime copy of the Profile, added to its IK Manager, and Stop removes that copy")]
        public bool UseProfile = false;

        [Hide(nameof(UseProfile), true)]
        public StringReference IKSet = new("IKSetName");

        /// <summary>IK Set Profile to Play or Stop on the character</summary>
        [Hide(nameof(UseProfile))]
        [Tooltip("IK Set Profile to Play or Stop on the character. The character's IK Set Remap is applied")]
        public IKSetProfile Profile;

        /// <summary>Change the Scale Multiplier of the IK Set when the Reaction is executed</summary>
        [Tooltip("Change the Scale Multiplier of the IK Set when the Reaction is executed")]
        public bool SetScale = false;

        /// <summary>New Scale Multiplier for the IK Set position offsets</summary>
        [Hide(nameof(SetScale))]
        [Tooltip("New Scale Multiplier for the IK Set position offsets. E.g. use the scale of a carried box so the hands adjust to its size")]
        public FloatReference Scale = new(1);

        [Tooltip("Set Targets: assign the Transforms below to their Global Targets.\nClear Targets: remove the Global Targets of the Tags below.\n" +
            "Restore Targets: return the Global Targets of the Tags below to their default (the Transforms are ignored). With no Tags, every Global Target is restored")]
        public IKReactionTargetType targetAction = IKReactionTargetType.SetTargets;

        [Tooltip("The targets to set for the IK Source. When Activate, or Set Targets is called")]
        public IDPair<IKTag, TransformReference>[] targets;

        protected override bool _TryReact(Component reactor)
        {
            if (reactor is not IKManager IK) return false; //If the source is null, return false (No Component to React_)

            if (UseProfile)
            {
                if (action == IKReactionType.Activate)
                {
                    var set = IK.Profile_Play(Profile);
                    if (SetScale) set?.SetScaleMultiplier(Scale); //Same frame as Play, before its first IK pass
                }
                else IK.Profile_Stop(Profile);
            }
            else
            {
                if (SetScale) IK.Set_ScaleMultiplier(IKSet, Scale); //Before activating, so the first IK frame already uses the new scale

                switch (action)
                {
                    case IKReactionType.Activate: IK.Set_Enable(IKSet); break;
                    case IKReactionType.Deactivate: IK.Set_Disable(IKSet); break;
                    default: break;
                }
            }

            if (targets == null || targets.Length == 0)
            {
                if (targetAction == IKReactionTargetType.RestoreTargets) IK.Targets_Restore_Global(); //No Tags: restore all of them
                return true; //If there are no targets to set, return true (Reaction is done)
            }

            switch (targetAction)
            {
                case IKReactionTargetType.SetTargets:

                    for (int i = 0; i < targets.Length; i++)
                    {
                        IK.Target_Add_Global(targets[i]);
                    }

                    break;
                case IKReactionTargetType.ClearTargets:
                    for (int i = 0; i < targets.Length; i++)
                    {
                        IK.Target_Remove_Global(targets[i]);
                    }
                    break;
                case IKReactionTargetType.RestoreTargets:
                    for (int i = 0; i < targets.Length; i++)
                    {
                        IK.Target_Restore_Global(targets[i]);
                    }
                    break;
                default:
                    break;
            }


            return true;
        }
    }
}
