// Last Change: 10/21/2026 2:14pm
#if UNITY_EDITOR
using MalbersAnimations.Scriptables;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.Controller
{
    /// <summary> Scene View Handles used by the States to edit their gizmo values (distances, pivots and radius) directly in the viewport </summary>
    public static class MStateHandles
    {
        private const string EditingKey = "MalbersAnimations.StateHandles.Editing";

        private static bool? editing;

        /// <summary> Global toggle to show the State Handles in the Scene View (stored on the Editor Prefs) </summary>
        public static bool Editing
        {
            get
            {
                editing ??= EditorPrefs.GetBool(EditingKey, false);
                return editing.Value;
            }
            set
            {
                editing = value;
                EditorPrefs.SetBool(EditingKey, value);
                SceneView.RepaintAll();
            }
        }

        /// <summary> True when a Handle changed a value during the last DrawStateHandles call </summary>
        public static bool Changed { get; private set; }

        /// <summary> Thickness of the lines drawn by the Handles </summary>
        public static float LineThickness = 2f;

        /// <summary> Key of the Local Point currently showing its Position Handle </summary>
        private static int selectedPoint;

        private static GUIStyle labelStyle;

        /// <summary> Style used for the value labels of the Handles </summary>
        private static GUIStyle LabelStyle => labelStyle ??= new GUIStyle(GUI.skin.box)
        {
            fontSize = 10,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(4, 4, 2, 2),
            normal = { textColor = Color.white }
        };

        /// <summary> Draws the Handles of a State using an animal as preview. Returns true if any value was changed </summary>
        public static bool DrawStateHandles(State state, MAnimal animal)
        {
            Changed = false;

            if (!Editing || Application.isPlaying) return false;
            if (state == null || animal == null || !state.HasHandles) return false;

            state.StateHandles(animal);

            return Changed;
        }

        /// <summary> Main Pivot (Chest, Hip or Height) in World Space, resolved from the pivot list so it also works in Edit Mode </summary>
        public static Vector3 MainPivot(MAnimal animal)
        {
            var t = animal.transform;
            var pivot = animal.pivots.Find(p => string.Equals(p.name, "CHEST", System.StringComparison.OrdinalIgnoreCase))
                     ?? animal.pivots.Find(p => string.Equals(p.name, "HIP", System.StringComparison.OrdinalIgnoreCase));

            return pivot != null ? pivot.World(t) : t.TransformPoint(new Vector3(0, animal.Height, 0));
        }

        /// <summary> World Space slider along a direction. Returns true when the handle moved the length </summary>
        public static bool Slider(Vector3 origin, Vector3 direction, ref float length, Color color, out int controlID, bool drawLine = true)
        {
            controlID = GUIUtility.GetControlID(FocusType.Passive);
            if (direction == Vector3.zero) return false;

            direction.Normalize();
            var tip = origin + direction * length;

            using (new Handles.DrawingScope(color))
            {
                if (drawLine) Handles.DrawLine(origin, tip, LineThickness);

                using var cc = new EditorGUI.ChangeCheckScope();
                var newTip = Handles.Slider(controlID, tip, direction, HandleUtility.GetHandleSize(tip) * 0.06f, Handles.DotHandleCap, 0f);

                if (cc.changed)
                {
                    length = Vector3.Dot(newTip - origin, direction);
                    return true;
                }
            }
            return false;
        }

        /// <summary> Slider Handle to edit a float distance. The world length is value * scale </summary>
        public static bool Distance(Object owner, Vector3 origin, Vector3 direction, ref float value, float scale, Color color, string label, float min = 0)
        {
            if (scale == 0) return false;

            var length = value * scale;
            var changed = Slider(origin, direction, ref length, color, out int id);

            if (changed)
            {
                Record(owner, label);
                value = Round(Mathf.Max(min, length / scale));
            }

            Label(id, origin + (scale * value * direction.normalized), label, value);
            return changed;
        }

        /// <summary> Slider Handle to edit a Float Reference distance. Edits the Variable asset when the reference is not using a constant </summary>
        public static bool Distance(Object owner, Vector3 origin, Vector3 direction, FloatReference value, float scale, Color color, string label, float min = 0)
        {
            var v = value.Value;

            if (value.UseMember) //Read only while using a member reference
            {
                Ray(origin, scale * v * direction.normalized, color);
                return false;
            }

            Object target = value.UseConstant || value.Variable == null ? owner : value.Variable;

            if (Distance(target, origin, direction, ref v, scale, color, label, min))
            {
                value.Value = v;
                return true;
            }
            return false;
        }

        /// <summary> Dot Handle for a local point (relative to the transform + local offset). Click the dot to show a Position Handle on it </summary>
        public static bool LocalPoint(Object owner, Transform transform, ref Vector3 localPoint, Color color, string label, Vector3 offset = default)
        {
            var world = transform.TransformPoint(offset + localPoint);
            var key = System.HashCode.Combine(OwnerID(owner), label);
            var size = HandleUtility.GetHandleSize(world);
            var selected = selectedPoint == key;

            using (new Handles.DrawingScope(selected ? Color.yellow : color))
            {
                if (Handles.Button(world, transform.rotation, size * 0.06f, size * 0.08f, Handles.SphereHandleCap))
                {
                    selectedPoint = selected ? 0 : key;
                    selected = !selected;
                }
            }

            if (selected || IsMouseNear(world)) DrawLabel(world, $"{label}: {localPoint}");

            if (!selected) return false;

            using var cc = new EditorGUI.ChangeCheckScope();
            var newWorld = Handles.PositionHandle(world, transform.rotation);

            if (cc.changed)
            {
                Record(owner, label);
                localPoint = Round(transform.InverseTransformPoint(newWorld) - offset);
                return true;
            }
            return false;
        }

        /// <summary> Dot Handle for a local Vector3 Reference point. Edits the Variable asset when the reference is not using a constant </summary>
        public static bool LocalPoint(Object owner, Transform transform, Vector3Reference point, Color color, string label, Vector3 offset = default)
        {
            var v = point.Value;

            if (point.UseMember) //Read only while using a member reference
            {
                var world = transform.TransformPoint(offset + v);

                if (Event.current.type == EventType.Repaint)
                    using (new Handles.DrawingScope(color))
                        Handles.SphereHandleCap(0, world, transform.rotation, HandleUtility.GetHandleSize(world) * 0.06f, EventType.Repaint);

                if (IsMouseNear(world)) DrawLabel(world, $"{label}: {v} (Member)");
                return false;
            }

            var useVariable = !point.UseConstant && point.Variable != null;

            if (LocalPoint(useVariable ? point.Variable : owner, transform, ref v, color, label, offset))
            {
                if (useVariable) point.Variable.Value = v;
                else point.ConstantValue = v;
                return true;
            }
            return false;
        }

        /// <summary> Radius Handle: draws the sphere outline and a slider along the axis to edit the radius. The world radius is value * scale </summary>
        public static bool Radius(Object owner, Vector3 center, Vector3 axis, ref float value, float scale, Color color, string label, float min = 0.001f)
        {
            if (scale == 0) return false;

            WireSphere(center, value * scale, color);

            var radius = value * scale;
            var changed = Slider(center, axis, ref radius, color, out int id, false);

            if (changed)
            {
                Record(owner, label);
                value = Round(Mathf.Max(min, radius / scale));
            }

            Label(id, center + (scale * value * axis.normalized), label, value);
            return changed;
        }

        /// <summary> Draws a sphere outline facing the Scene View camera (no editing) </summary>
        public static void WireSphere(Vector3 center, float radius, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;

            var cam = Camera.current;
            var normal = cam == null ? Vector3.up : (cam.orthographic ? cam.transform.forward : center - cam.transform.position);

            using (new Handles.DrawingScope(color))
                Handles.DrawWireDisc(center, normal, radius, LineThickness);
        }

        /// <summary> Draws a ray with the Handles line thickness (no editing) </summary>
        public static void Ray(Vector3 origin, Vector3 direction, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;

            using (new Handles.DrawingScope(color))
                Handles.DrawLine(origin, origin + direction, LineThickness);
        }

        /// <summary> Draws the value label of a slider while the mouse is hovering or dragging it </summary>
        public static void Label(int controlID, Vector3 position, string label, float value)
        {
            var hot = GUIUtility.hotControl;
            if (hot == controlID || (hot == 0 && HandleUtility.nearestControl == controlID))
                DrawLabel(position, $"{label}: {value:0.###}");
        }

        /// <summary> Draws a label in the Scene View without the Handles color tint </summary>
        public static void DrawLabel(Vector3 position, string text)
        {
            using (new Handles.DrawingScope(Color.white))
                Handles.Label(position, text, LabelStyle);
        }

        /// <summary> Records the owner for Undo and marks it dirty </summary>
        public static void Record(Object owner, string label)
        {
            if (owner == null) return;

            Undo.RecordObject(owner, $"State Handle [{label}]");
            EditorUtility.SetDirty(owner);
            Changed = true;
        }

        /// <summary> Is the mouse close to a world position in the Scene View </summary>
        private static bool IsMouseNear(Vector3 world, float pixels = 15f)
            => Vector2.Distance(HandleUtility.WorldToGUIPoint(world), Event.current.mousePosition) < pixels;

        /// <summary> Rounds a handle value to 3 decimals so the inspector shows clean numbers </summary>
        public static float Round(float value) => Mathf.Round(value * 1000f) / 1000f;

        /// <summary> Rounds each axis of a handle point to 3 decimals so the inspector shows clean numbers </summary>
        public static Vector3 Round(Vector3 value) => new(Round(value.x), Round(value.y), Round(value.z));

        /// <summary> Unique id of the owner object used to key the selected Local Point </summary>
        private static int OwnerID(Object owner)
        {
            if (owner == null) return 0;
#if UNITY_6000_4_OR_NEWER
            return owner.GetEntityId().GetHashCode();
#else
            return owner.GetInstanceID();
#endif
        }
    }
}
#endif
