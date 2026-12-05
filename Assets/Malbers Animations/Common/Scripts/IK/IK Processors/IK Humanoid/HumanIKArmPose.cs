// Last Change: 11/2/2026 11:07am
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace MalbersAnimations.IK
{
    /// <summary>Poses one humanoid arm (Upper Arm, Lower Arm, Hand) and its fingers. Every part is optional and is posed with Scene view handles</summary>
    [System.Serializable]
    [AddTypeMenu("Humanoid/IK Arm and Fingers Pose")]
    public class HumanIKArmPose : IKProcessor
    {
        // The pose is written in LateUpdate, straight to the Transforms. Animator.SetBoneLocalRotation is not exact on
        // the limbs (the humanoid twist redistribution re-solves Upper/Lower Arm and Hand, see HumanIKBoneRotation),
        // and an IK Pass write runs once per IK-Pass layer. A Transform write after the Animator lands exactly once.

        public enum ArmSide { Left, Right }

        public enum PoseType
        {
            [InspectorName("Additive (Offset on top of the Animation)")]
            Additive,
            [InspectorName("Override (Local Rotation)")]
            Override,
        }

        public enum FollowType
        {
            Parent,
            [InspectorName("Human Bone")]
            HumanBone,
            [InspectorName("IK Tag")]
            Tag,
        }

        /// <summary>Rotations of the three bones of one finger</summary>
        [System.Serializable]
        public class FingerPose
        {
            [Tooltip("Pose this finger")]
            public bool Active = true;
            public Vector3 Proximal;
            public Vector3 Intermediate;
            public Vector3 Distal;

            /// <summary>Rotation of a finger bone. 0: Proximal, 1: Intermediate, 2: Distal</summary>
            public Vector3 Get(int bone) => bone switch { 0 => Proximal, 1 => Intermediate, _ => Distal };

            /// <summary>Sets the rotation of a finger bone. 0: Proximal, 1: Intermediate, 2: Distal</summary>
            public void Set(int bone, Vector3 value)
            {
                if (bone == 0) Proximal = value;
                else if (bone == 1) Intermediate = value;
                else Distal = value;
            }
        }

        [Tooltip("Arm to pose")]
        public ArmSide Side = ArmSide.Left;

        [Tooltip("Additive: the rotations are added to the animated pose (zero = no change).\nOverride: the rotations replace the animated local rotation of the bone")]
        public PoseType Pose = PoseType.Additive;

        [Tooltip("Pose the Upper Arm")]
        public bool UpperArm = true;
        [Hide(nameof(UpperArm))] public Vector3 UpperArmRotation;

        [Tooltip("Override: rotation the Upper Arm pose is relative to.\nParent: the Shoulder (Clavicle).\nHuman Bone / IK Tag: another bone (e.g. the Hips/CG), so the arm ignores the Shoulder and Spine motion." +
            "\nChanging it converts the stored Upper Arm pose so the arm stays where it is")]
        [Hide(nameof(Pose), (int)PoseType.Override)] public FollowType UpperArmFollow = FollowType.Parent;
        [Tooltip("Humanoid bone the Upper Arm pose follows")]
        [Hide(nameof(UpperArmFollow), (int)FollowType.HumanBone)] public HumanBodyBones FollowBone = HumanBodyBones.Hips;
        [Tooltip("Global Target of the IK Manager the Upper Arm pose follows")]
        [Hide(nameof(UpperArmFollow), (int)FollowType.Tag)] public IKTag FollowTag;

        //Follow setting the stored [UpperArmRotation] is relative to. When it differs from the current one, the pose is
        //converted (SyncFollow) so changing the reference keeps the arm where it is.
        [SerializeField, HideInInspector] private FollowType m_AppliedFollow = FollowType.Parent;
        [SerializeField, HideInInspector] private HumanBodyBones m_AppliedBone = HumanBodyBones.Hips;
        [SerializeField, HideInInspector] private IKTag m_AppliedTag;

        [Tooltip("Pose the Lower Arm (Forearm)")]
        public bool LowerArm = true;
        [Hide(nameof(LowerArm))] public Vector3 LowerArmRotation;

        [Tooltip("Pose the Hand")]
        public bool Hand = true;
        [Hide(nameof(Hand))] public Vector3 HandRotation;

        [Tooltip("Pose the Fingers. Each finger can be turned off on its own")]
        public bool Fingers = true;
        [Hide(nameof(Fingers))] public FingerPose Thumb = new();
        [Hide(nameof(Fingers))] public FingerPose Index = new();
        [Hide(nameof(Fingers))] public FingerPose Middle = new();
        [Hide(nameof(Fingers))] public FingerPose Ring = new();
        [Hide(nameof(Fingers))] public FingerPose Little = new();

        [Tooltip("Size multiplier of the bone spheres in the Scene view")]
        [Range(0.1f, 5f)] public float GizmoSize = 1f;

        [Tooltip("Size multiplier of the rotation handle in the Scene view")]
        [Range(0.1f, 5f)] public float HandleSize = 1f;

        public override bool RequireTargets => false;

        /// <summary>Upper Arm, Lower Arm, Hand, then 5 fingers x 3 bones</summary>
        private const int SlotCount = 18;

        /// <summary>First finger slot</summary>
        private const int FingerSlot = 3;

        /// <summary>Bone of every slot, resolved from the Avatar</summary>
        private Transform[] Bones;

        /// <summary>Animated local rotation of every slot, read before the pose is written</summary>
        private Quaternion[] Animated;

        /// <summary>Local rotation this Processor wrote on every slot on its last pass</summary>
        private Quaternion[] Written;

        /// <summary>True when the slot was written at least once since the bones were resolved</summary>
        private bool[] Wrote;

        /// <summary>Side the bones were resolved for, so changing [Side] at runtime re-resolves them</summary>
        private ArmSide ResolvedSide;

        /// <summary>Tick the pose was last written on</summary>
        private double CacheTick = -1;

        public override void Start(IKSet IKSet, Animator anim, int index)
        {
            ResolveBones(anim);
            CacheTick = -1; //A new character: the pose cached from the previous one is meaningless
        }

        /// <summary>Finds the Avatar bone of every slot for the current [Side]</summary>
        private void ResolveBones(Animator anim)
        {
            Bones ??= new Transform[SlotCount];
            Animated ??= new Quaternion[SlotCount];
            Written ??= new Quaternion[SlotCount];
            Wrote ??= new bool[SlotCount];

            var human = anim != null && anim.isHuman;

            for (int i = 0; i < SlotCount; i++)
            {
                Bones[i] = human ? anim.GetBoneTransform(BoneID(i)) : null;
                Wrote[i] = false;
            }

            ResolvedSide = Side;
            Bone = Bones[0];
        }

        public override void LateUpdate(IKSet set, Animator anim, int index, float weight)
        {
            if (Bones == null || ResolvedSide != Side) ResolveBones(anim);

            SyncFollow(set, anim);

            for (int i = 0; i < SlotCount; i++)
            {
                var bone = Bones[i];
                if (bone == null || !IsSlotActive(i)) continue;

                var live = bone.localRotation;

                //When the bone still holds what this Processor wrote, the Animator did not run on it since (culled, or no
                //Animator step this frame): keep the cached animated rotation instead of posing on top of the pose.
                if (!(Wrote[i] && live == Written[i])) Animated[i] = live;

                var pose = Quaternion.Euler(GetRotation(i));

                Quaternion target;

                if (Pose == PoseType.Additive)
                    target = Animated[i] * pose;
                else if (i == 0 && UpperArmFollow != FollowType.Parent)
                    target = Quaternion.Inverse(bone.parent.rotation) * GetPoseFrame(set, anim, 0, bone) * pose; //Pose relative to the follow reference, back to local
                else
                    target = pose;

                var result = weight >= 1 ? target : Quaternion.Slerp(Animated[i], target, weight);

                bone.localRotation = result;
                Written[i] = result;
                Wrote[i] = true;
            }

            CacheTick = set.CurrentTick;
        }

        /// <summary>World rotation the Override pose of a slot is relative to: the Upper Arm follow reference, else the bone's parent</summary>
        private Quaternion GetPoseFrame(IKSet set, Animator anim, int slot, Transform bone) =>
            slot == 0 ? GetFollowFrame(set, anim, bone, UpperArmFollow, FollowBone, FollowTag) : bone.parent.rotation;

        /// <summary>World rotation of a follow setting: the reference, or the Upper Arm parent when it is [Parent] or cannot be found</summary>
        private static Quaternion GetFollowFrame(IKSet set, Animator anim, Transform upperArm, FollowType type, HumanBodyBones bone, IKTag tag)
        {
            var follow = type switch
            {
                FollowType.HumanBone => anim != null && anim.isHuman && bone < HumanBodyBones.LastBone ? anim.GetBoneTransform(bone) : null,
                FollowType.Tag => FindGlobalTarget(set, tag),
                _ => null,
            };

            return follow != null && follow != upperArm ? follow.rotation : upperArm.parent.rotation;
        }

        /// <summary>Global Target of the IK Manager with a Tag. Falls back to the list, the dictionary is only filled in Play Mode</summary>
        private static Transform FindGlobalTarget(IKSet set, IKTag tag)
        {
            var owner = set?.Owner;
            if (owner == null || tag == null) return null;

            var target = owner.GetTargetByTag(tag);
            if (target != null) return target;

            foreach (var pair in owner.GlobalTargets)
                if (pair != null && pair.ID == tag && pair.Value != null) return pair.Value.Value;

            return null;
        }

        /// <summary>Converts the stored Upper Arm pose when the follow reference changed, so the arm keeps its world rotation</summary>
        private void SyncFollow(IKSet set, Animator anim)
        {
            if (m_AppliedFollow == UpperArmFollow && m_AppliedBone == FollowBone && m_AppliedTag == FollowTag) return;

            //Additive ignores the reference, so there is nothing to convert
            if (Pose == PoseType.Override)
            {
                var upper = anim != null && anim.isHuman ? anim.GetBoneTransform(BoneID(0)) : null;
                if (upper == null || upper.parent == null) return; //Nothing to measure against yet: try again later

                var oldFrame = GetFollowFrame(set, anim, upper, m_AppliedFollow, m_AppliedBone, m_AppliedTag);
                var newFrame = GetFollowFrame(set, anim, upper, UpperArmFollow, FollowBone, FollowTag);

                UpperArmRotation = (Quaternion.Inverse(newFrame) * oldFrame * Quaternion.Euler(UpperArmRotation)).eulerAngles;
            }

            m_AppliedFollow = UpperArmFollow;
            m_AppliedBone = FollowBone;
            m_AppliedTag = FollowTag;
        }

        internal override void OnValidate(IKManager manager, IKSet set)
        {
            base.OnValidate(manager, set);

            if (manager == null) return;
            set.Owner ??= manager; //Tag lookups need the Owner (Initialize only runs in Play Mode)
            SyncFollow(set, manager.animator);
        }

        /// <summary>Avatar bone of a slot for the current [Side]</summary>
        private HumanBodyBones BoneID(int slot)
        {
            var left = Side == ArmSide.Left;

            return slot switch
            {
                0 => left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm,
                1 => left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm,
                2 => left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand,
                //HumanBodyBones lists the fingers Thumb..Little, each one Proximal, Intermediate, Distal: the same order as the slots
                _ => (HumanBodyBones)((int)(left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal) + slot - FingerSlot),
            };
        }

        /// <summary>Finger pose of a finger index (0 Thumb .. 4 Little)</summary>
        private FingerPose GetFinger(int finger) => finger switch { 0 => Thumb, 1 => Index, 2 => Middle, 3 => Ring, _ => Little };

        /// <summary>True when the slot is turned on in the inspector</summary>
        private bool IsSlotActive(int slot) => slot switch
        {
            0 => UpperArm,
            1 => LowerArm,
            2 => Hand,
            _ => Fingers && GetFinger((slot - FingerSlot) / 3).Active,
        };

        /// <summary>Pose rotation stored for a slot</summary>
        private Vector3 GetRotation(int slot) => slot switch
        {
            0 => UpperArmRotation,
            1 => LowerArmRotation,
            2 => HandRotation,
            _ => GetFinger((slot - FingerSlot) / 3).Get((slot - FingerSlot) % 3),
        };

        /// <summary>Stores the pose rotation of a slot</summary>
        private void SetRotation(int slot, Vector3 value)
        {
            if (slot == 0) UpperArmRotation = value;
            else if (slot == 1) LowerArmRotation = value;
            else if (slot == 2) HandRotation = value;
            else GetFinger((slot - FingerSlot) / 3).Set((slot - FingerSlot) % 3, value);
        }

        /// <summary>Slot of the parent bone in the chain, -1 for the Upper Arm. Every finger hangs from the Hand</summary>
        private static int ParentSlot(int slot)
        {
            if (slot < FingerSlot) return slot - 1;
            return (slot - FingerSlot) % 3 == 0 ? 2 : slot - 1;
        }

        public override void Verify(IKManager manager, IKSet set, Animator animator, int index)
        {
            if (animator == null || !animator.isHuman)
            {
                Debug.LogWarning($"<B>[IK Processor: {name}].</B> Needs a Humanoid Avatar on the Animator", animator);
                return;
            }

            var missing = string.Empty;

            for (int i = 0; i < SlotCount; i++)
            {
                if (IsSlotActive(i) && animator.GetBoneTransform(BoneID(i)) == null)
                    missing += $" [{BoneID(i)}]";
            }

            if (missing.Length > 0)
            {
                Debug.LogWarning($"<B>[IK Processor: {name}].</B> The Avatar does not have these bones:{missing}. Turn them off on the Processor", animator);
                return;
            }

            Debug.Log($"<B>[IK Processor: {name}]</B>  <color=yellow>[OK]</color>");
        }


#if UNITY_EDITOR
        // Click a bone sphere to select it, then rotate it with the handle. The handle shows Base * Pose, the world rotation
        // this Processor drives the bone to, and a drag is turned back into Pose = Inv(Base) * handle. The parent is read
        // live (its final pose, it may be posed by this same Processor) and the bone's own rotation is the animated one
        // cached by LateUpdate, never the live one, which already carries the pose.

        /// <summary>Slot selected in the Scene view</summary>
        [System.NonSerialized] private int m_Selected = -1;

        /// <summary>World rotation the bone was being driven to when the current handle drag started</summary>
        private Quaternion m_RotateStartWorld = Quaternion.identity;

        /// <summary>Rotation fed to Handles.RotationHandle: the gizmo frame while idle, the handle's own last result during a drag</summary>
        private Quaternion m_HandleRot = Quaternion.identity;

        private static readonly GUIContent s_CopyPose = new("Copy Scene Pose", "Stores the rotations the active bones have right now in the Scene into the pose." +
            "\nOverride: the bone rotations relative to their parent (or to the Upper Arm Follow reference).\nAdditive: the difference from the animated pose (Play Mode only)");
        private static readonly GUIContent s_ResetBone = new("Reset Bone", "Override: copies the animated rotation into the selected bone.\nAdditive: clears its offset");
        private static readonly GUIContent s_ResetAll = new("Reset All", "[Reset Bone] on every active bone");

        private static readonly Color s_ChainColor = new(0f, 1f, 1f, 0.6f);
        private static readonly Color s_ActiveColor = new(0f, 1f, 1f, 0.9f);
        private static readonly Color s_SelectedColor = Color.yellow;
        private static readonly Color s_InactiveColor = new(0.5f, 0.5f, 0.5f, 0.6f);

        /// <summary>Animated local rotation of a slot: the one cached by this tick's LateUpdate, or the live one when the Processor did not run</summary>
        private Quaternion GetAnimatedLocal(IKSet set, Animator animator, int slot)
        {
            var tick = set.CurrentTick;
            var fresh = animator.updateMode == UnityVersionCompat.AnimatorFixed ? CacheTick == tick : tick - CacheTick <= 1;
            return fresh && Wrote[slot] ? Animated[slot] : Bones[slot].localRotation;
        }

        /// <summary>World rotation that, multiplied by the slot pose, is the rotation this Processor drives the bone to</summary>
        private Quaternion GetHandleBase(IKSet set, Animator animator, int slot)
        {
            var bone = Bones[slot];
            return Pose == PoseType.Additive ? bone.parent.rotation * GetAnimatedLocal(set, animator, slot) : GetPoseFrame(set, animator, slot, bone);
        }

        internal override void OnSceneGUI(IKSet set, Animator animator, UnityEngine.Object Target, int index)
        {
            if (!set.Gizmos || animator == null || !animator.isHuman) return;

            SyncFollow(set, animator); //IK Set Profile assets get no OnValidate from an IK Manager

            var playing = Application.isPlaying && Bones != null;

            if (playing && (m_Selected < 0 || !IsSlotActive(m_Selected) || Bones[m_Selected] == null))
            {
                m_Selected = -1;
                for (int i = 0; i < SlotCount && m_Selected < 0; i++)
                    if (IsSlotActive(i) && Bones[i] != null) m_Selected = i;
            }

            var gizmoSize = GizmoSize > 0 ? GizmoSize : 1f; //Processors saved before the size options existed come in as 0

            //Chain and bone spheres. Outside Play Mode the bones are only drawn: the pose is applied by the running IK Manager
            for (int i = 0; i < SlotCount; i++)
            {
                var bone = GetSlotBone(animator, i, playing);
                if (bone == null) continue;

                var parentSlot = ParentSlot(i);
                if (parentSlot >= 0)
                {
                    var parent = GetSlotBone(animator, parentSlot, playing);
                    if (parent != null)
                    {
                        Handles.color = s_ChainColor;
                        Handles.DrawLine(parent.position, bone.position);
                    }
                }

                var active = IsSlotActive(i);
                var size = HandleUtility.GetHandleSize(bone.position) * (i < FingerSlot ? 0.08f : 0.05f) * gizmoSize;

                if (playing && active)
                {
                    Handles.color = i == m_Selected ? s_SelectedColor : s_ActiveColor;
                    if (Handles.Button(bone.position, Quaternion.identity, size, size, Handles.SphereHandleCap)) m_Selected = i;
                }
                else
                {
                    Handles.color = active ? s_ActiveColor : s_InactiveColor;
                    Handles.SphereHandleCap(0, bone.position, Quaternion.identity, size * 0.7f, EventType.Repaint);
                }
            }

            if (!playing || m_Selected < 0 || Bones[m_Selected].parent == null)
            {
                DrawScenePanel(set, animator, Target, playing);
                return;
            }

            var selected = Bones[m_Selected];
            var Base = GetHandleBase(set, animator, m_Selected);
            var currentWorld = Base * Quaternion.Euler(GetRotation(m_Selected)); //Rotation this Processor drives the bone to

            // Handles.RotationHandle: the axis rings return the TOTAL rotation since the drag began, the center free-rotate
            // returns the INCREMENT since the last event. Feeding the handle its own previous result during a drag makes both
            // accumulate into "total since the drag began", applied to the rotation captured at drag start (see HumanIKBoneRotation).
            var local = Tools.pivotRotation == PivotRotation.Local;

            if (GUIUtility.hotControl == 0)
            {
                m_RotateStartWorld = currentWorld;
                m_HandleRot = local ? currentWorld : Quaternion.identity; //Gizmo frame: driven rotation in Local, world axes in Global
            }

            //Uniform scale only, no rotation: the handle grows with [HandleSize] and its rotations stay in world space
            var handleScale = Vector3.one * (HandleSize > 0 ? HandleSize : 1f);

            using (var cc = new EditorGUI.ChangeCheckScope())
            using (new Handles.DrawingScope(Matrix4x4.TRS(selected.position, Quaternion.identity, handleScale)))
            {
                var NewRotation = Handles.RotationHandle(m_HandleRot, Vector3.zero);

                if (cc.changed)
                {
                    m_HandleRot = NewRotation;

                    Undo.RecordObject(Target, "Pose Arm");
                    var delta = local ? NewRotation * Quaternion.Inverse(m_RotateStartWorld) : NewRotation; //World-space total since drag start
                    var newWorld = delta * m_RotateStartWorld;
                    SetRotation(m_Selected, (Quaternion.Inverse(Base) * newWorld).eulerAngles);
                    EditorUtility.SetDirty(Target);
                }
            }

            DrawScenePanel(set, animator, Target, playing);
        }

        /// <summary>Bone of a slot: the resolved one in Play Mode, looked up on the Avatar outside it</summary>
        private Transform GetSlotBone(Animator animator, int slot, bool playing) => playing ? Bones[slot] : animator.GetBoneTransform(BoneID(slot));

        /// <summary>Scene view panel with the selected bone, the Copy Scene Pose and the Reset buttons</summary>
        private void DrawScenePanel(IKSet set, Animator animator, UnityEngine.Object Target, bool playing)
        {
            var cam = Camera.current;
            if (cam == null) return;

            var height = cam.pixelRect.height / EditorGUIUtility.pixelsPerPoint;
            var selected = playing && m_Selected >= 0;

            Handles.BeginGUI();
            using (new GUILayout.AreaScope(new Rect(10, height - 58, 320, 48), GUIContent.none, EditorStyles.helpBox))
            {
                GUILayout.Label(selected ? $"Arm Pose: {ObjectNames.NicifyVariableName(BoneID(m_Selected).ToString())}" : "Arm Pose", EditorStyles.boldLabel);

                using (new GUILayout.HorizontalScope())
                {
                    //Additive needs the animated pose to measure the difference from, and that only exists while the IK Manager runs
                    using (new EditorGUI.DisabledScope(!playing && Pose == PoseType.Additive))
                    {
                        if (GUILayout.Button(s_CopyPose, selected ? EditorStyles.miniButtonLeft : EditorStyles.miniButton))
                            CopyScenePose(set, animator, Target, playing);
                    }

                    if (selected)
                    {
                        if (GUILayout.Button(s_ResetBone, EditorStyles.miniButtonMid)) ResetSlots(set, animator, Target, m_Selected, m_Selected + 1);
                        if (GUILayout.Button(s_ResetAll, EditorStyles.miniButtonRight)) ResetSlots(set, animator, Target, 0, SlotCount);
                    }
                }
            }
            Handles.EndGUI();
        }

        /// <summary>Stores the current Scene rotation of every active bone into the pose</summary>
        private void CopyScenePose(IKSet set, Animator animator, UnityEngine.Object Target, bool playing)
        {
            Undo.RecordObject(Target, "Copy Scene Arm Pose");

            for (int i = 0; i < SlotCount; i++)
            {
                var bone = GetSlotBone(animator, i, playing);
                if (!IsSlotActive(i) || bone == null) continue;

                //Override: the world rotation measured from the pose frame (the parent, or the Upper Arm follow reference).
                //Additive is only reachable while playing (the button is disabled otherwise): pose = Inv(animated) * live
                var pose = Pose == PoseType.Override
                    ? Quaternion.Inverse(GetPoseFrame(set, animator, i, bone)) * bone.rotation
                    : Quaternion.Inverse(GetAnimatedLocal(set, animator, i)) * bone.localRotation;

                SetRotation(i, pose.eulerAngles);
            }

            EditorUtility.SetDirty(Target);
        }

        /// <summary>Override: copies the animated rotation into the slots. Additive: clears their offset</summary>
        private void ResetSlots(IKSet set, Animator animator, UnityEngine.Object Target, int from, int to)
        {
            Undo.RecordObject(Target, "Reset Arm Pose");

            for (int i = from; i < to; i++)
            {
                var bone = Bones[i];
                if (!IsSlotActive(i) || bone == null) continue;

                //Override: the animated world rotation measured from the pose frame (the parent, or the Upper Arm follow reference)
                var animatedWorld = bone.parent.rotation * GetAnimatedLocal(set, animator, i);
                SetRotation(i, Pose == PoseType.Override ? (Quaternion.Inverse(GetPoseFrame(set, animator, i, bone)) * animatedWorld).eulerAngles : Vector3.zero);
            }

            EditorUtility.SetDirty(Target);
        }
#endif
    }
}
