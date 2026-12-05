// Last Change: 11/9/2026 1:35pm
#if UNITY_EDITOR
using MalbersAnimations.Controller;
using MalbersAnimations.Utilities;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MalbersAnimations
{
    /// <summary> Finds and fixes the setups that make many Animals expensive (moving compound colliders, step triggers, debug gizmos) and the project Physics/Time settings </summary>
    public static class AnimalPerformance
    {
        public const string kTag = "[Animal Performance]";

        /// <summary> Recommended upper limit for Time ▸ Maximum Allowed Timestep </summary>
        public const float RecommendedMaxTimestep = 0.1f;

        /// <summary> Smallest world radius of a Trigger Proxy sensor switched to Interval Query (interaction and pick up areas are smaller) </summary>
        public const float SensorMinRadius = 3f;

        #region Options + Report
        /// <summary> Which fixes are applied to the Animals </summary>
        [System.Serializable]
        public class Options
        {
            [Tooltip("Give every TRIGGER that follows an animated bone (step trackers, hand/foot triggers) its own kinematic Rigidbody, so it stops being a moving shape of the Animal's main Rigidbody.\nSolid bone colliders are left on the main body: as separate bodies they would push the Animal's own capsule and launch it")]
            public bool BoneColliders = true;
            [Tooltip("Move the Step Trigger colliders (feet/hands) to a layer that does not collide with the Animal layer, so they stop generating trigger events against the Animal's own body and other Animals")]
            public bool StepTriggers = true;
            [Tooltip("Turn off the MAnimal Debug Gizmos. With the MALBERS_DEBUG define every Animal draws its ground/fall casts every physics step in the Editor")]
            public bool DebugGizmos = true;
            [Tooltip("Animator Culling Mode [Always Animate] → [Cull Update Transforms]. Off-screen Animals keep their root motion but skip writing bone transforms and IK")]
            public bool AnimatorCulling = true;
            [Tooltip("Skinned Mesh Renderers with [Update When Offscreen] → off. Off-screen meshes are not skinned")]
            public bool OffscreenSkinning = true;
            [Tooltip("Give every Trigger Proxy collider on the Animal that stays a physics trigger (Interaction areas, sensors left on Physics Trigger…) its own kinematic Rigidbody.\nAs shapes of the moving main Rigidbody, large triggers are re-inserted in the broadphase every physics step. Sensors switched to Interval Query turn their collider off and need no body")]
            public bool ProxyTriggers = true;
            [Tooltip("Large Trigger Proxy sensors (radius of " + nameof(SensorMinRadius) + " m or more: Enemy Search, Lock On Target…) → Detection [Interval Query].\n" +
                "The collider stops being a physics trigger and the area is checked a few times per second (Tags lists first when Tags are set). " +
                "Enter/Exit can arrive up to one interval late. Skipped when another script on the GameObject uses Unity's OnTrigger messages, and never applied to attack or item triggers")]
            public bool ProxyQueries = true;
            [Tooltip("OPTIONAL. Animator Update Mode [Animate Physics] → [Normal].\nIn Animate Physics the Animator and the Animal logic run once per physics step: with many Animals at low frame rates that is several times per frame.\nNormal runs them once per frame. It changes how the Animal moves (transform driven), so test it in your game before shipping")]
            public bool AnimatorNormal = false;
            [Tooltip("Layer for the Step Triggers. [Auto] picks, per Animal, a layer that hits its Ground Layers but not the Animal's own layer (BodyPart when possible)")]
            public int StepLayer = -1;
        }

        /// <summary> Performance issues found on one Animal </summary>
        public class Report
        {
            /// <summary> Animal analysed (lives in a prefab asset or in a scene) </summary>
            public MAnimal Animal;
            /// <summary> Prefab asset path, empty for scene objects </summary>
            public string AssetPath = string.Empty;
            /// <summary> Trigger colliders that follow animated bones while attached to the main Rigidbody </summary>
            public List<Collider> BoneColliders = new();
            /// <summary> Step Trigger colliders on a layer that collides with the Animal layer </summary>
            public List<Collider> StepTriggers = new();
            /// <summary> MAnimal Debug Gizmos is on </summary>
            public bool DebugGizmos;
            /// <summary> Animator Culling Mode is Always Animate </summary>
            public bool AlwaysAnimate;
            /// <summary> Skinned Mesh Renderers that update when off-screen </summary>
            public int OffscreenSkins;
            /// <summary> Trigger Proxy colliders attached to the main Rigidbody </summary>
            public List<Collider> ProxyTriggers = new();
            /// <summary> Large Trigger Proxy sensors still using the physics trigger </summary>
            public List<TriggerProxy> ProxyQueries = new();
            /// <summary> Animator Update Mode is Animate Physics </summary>
            public bool AnimatePhysics;
            /// <summary> Layer suggested for the Step Triggers (-1 = none found) </summary>
            public int SuggestedStepLayer = -1;
            /// <summary> Prefab variant depth, bases are fixed before their variants </summary>
            public int VariantDepth;

            /// <summary> Is the Animal inside a prefab asset </summary>
            public bool IsAsset => !string.IsNullOrEmpty(AssetPath);

            /// <summary> Proxy colliders that still need a kinematic body. Sensors switched to Interval Query turn their collider off, so they need none </summary>
            public List<Collider> ProxyBodies(Options o) => WithoutQuerySensors(ProxyTriggers, o);

            /// <summary> Bone trigger colliders that still need a kinematic body (a sensor on a bone switched to Interval Query needs none) </summary>
            public List<Collider> BoneBodies(Options o) => WithoutQuerySensors(BoneColliders, o);

            /// <summary> Removes the colliders of sensors that the Interval Query fix will switch </summary>
            private List<Collider> WithoutQuerySensors(List<Collider> list, Options o)
            {
                if (!o.ProxyQueries || ProxyQueries.Count == 0) return list;
                return list.Where(c => !ProxyQueries.Any(q => q != null && q.gameObject == c.gameObject)).ToList();
            }

            /// <summary> Number of issues the given options would fix </summary>
            public int Count(Options o) =>
                (o.BoneColliders ? BoneBodies(o).Count : 0) +
                (o.StepTriggers ? StepTriggers.Count : 0) +
                (o.DebugGizmos && DebugGizmos ? 1 : 0) +
                (o.AnimatorCulling && AlwaysAnimate ? 1 : 0) +
                (o.OffscreenSkinning ? OffscreenSkins : 0) +
                (o.ProxyTriggers ? ProxyBodies(o).Count : 0) +
                (o.ProxyQueries ? ProxyQueries.Count : 0) +
                (o.AnimatorNormal && AnimatePhysics ? 1 : 0);

            /// <summary> Short description of the issues found </summary>
            public string Summary(Options o)
            {
                var parts = new List<string>();
                int boneBodies = o.BoneColliders ? BoneBodies(o).Count : 0;
                if (boneBodies > 0) parts.Add($"Bone Triggers {boneBodies}");
                if (o.StepTriggers && StepTriggers.Count > 0) parts.Add($"Step Triggers {StepTriggers.Count}");
                if (o.DebugGizmos && DebugGizmos) parts.Add("Debug Gizmos");
                if (o.AnimatorCulling && AlwaysAnimate) parts.Add("Always Animate");
                if (o.OffscreenSkinning && OffscreenSkins > 0) parts.Add($"Offscreen Skin {OffscreenSkins}");
                int bodies = o.ProxyTriggers ? ProxyBodies(o).Count : 0;
                if (bodies > 0) parts.Add($"Proxy Triggers {bodies}");
                if (o.ProxyQueries && ProxyQueries.Count > 0) parts.Add($"Proxy Sensors {ProxyQueries.Count}");
                if (o.AnimatorNormal && AnimatePhysics) parts.Add("Animate Physics");
                return parts.Count == 0 ? "Optimized" : string.Join(" · ", parts);
            }
        }
        #endregion

        #region Analyze
        /// <summary> Analyse one Animal (prefab asset, prefab contents or scene object) </summary>
        public static Report Analyze(MAnimal animal, string assetPath = "")
        {
            var r = new Report { Animal = animal, AssetPath = assetPath ?? string.Empty };
            var root = animal.transform;
            var mainRB = animal.GetComponent<Rigidbody>();

            //Every bone used by a skinned mesh of this animal: the Animator moves them every update
            var bones = new HashSet<Transform>();
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.GetComponentInParent<MAnimal>(true) != animal) continue;
                if (smr.rootBone) bones.Add(smr.rootBone);
                foreach (var b in smr.bones) if (b) bones.Add(b);
                if (smr.updateWhenOffscreen) r.OffscreenSkins++;
            }

            if (mainRB != null)
            {
                var listed = new HashSet<GameObject>();   //One body per GameObject: list each GameObject once so Count matches what Apply adds

                foreach (var col in root.GetComponentsInChildren<Collider>(true))
                {
                    if (col.transform == root || !col.isTrigger) continue;           //Solid bone colliders stay on the main body (separate bodies would push the Animal)
                    if (listed.Contains(col.gameObject)) continue;
                    if (!AllTriggers(col.gameObject)) continue;                       //A body on this GameObject would also take solid colliders (its own or its children's)
                    if (col.GetComponentInParent<MAnimal>(true) != animal) continue;  //Belongs to a nested animal (e.g. a rider)
                    if (FirstBodyUp(col.transform, root) != mainRB) continue;        //Already has its own body

                    if (MovesWithBones(col.transform, root, bones)) { r.BoneColliders.Add(col); listed.Add(col.gameObject); }
                    else if (IsSensorProxy(col)) { r.ProxyTriggers.Add(col); listed.Add(col.gameObject); }
                }
            }

            foreach (var proxy in root.GetComponentsInChildren<TriggerProxy>(true))
            {
                if (proxy.GetComponentInParent<MAnimal>(true) != animal) continue;
                if (IsQuerySensor(proxy)) r.ProxyQueries.Add(proxy);
            }

            var animalLayer = root.gameObject.layer;
            int ground = animal.GroundLayer;
            foreach (var step in root.GetComponentsInChildren<StepTrigger>(true))
            {
                if (step.GetComponentInParent<MAnimal>(true) != animal) continue;
                foreach (var col in step.GetComponents<Collider>())
                {
                    int layer = col.gameObject.layer;
                    //Touches the Animal's own body, or can not touch one of its Ground layers (no steps on that ground)
                    if (!Physics.GetIgnoreLayerCollision(layer, animalLayer) || MissesGround(layer, ground)) r.StepTriggers.Add(col);
                }
            }

            var so = new SerializedObject(animal);
            var gizmos = so.FindProperty("debugGizmos");
            r.DebugGizmos = gizmos != null && gizmos.boolValue;

            var anim = animal.GetComponent<Animator>();
            r.AlwaysAnimate = anim != null && anim.cullingMode == AnimatorCullingMode.AlwaysAnimate;
            r.AnimatePhysics = anim != null && anim.updateMode == AnimatorUpdateMode.Fixed;

            r.SuggestedStepLayer = SuggestStepLayer(animal);
            r.VariantDepth = VariantDepth(root.gameObject);
            return r;
        }

        /// <summary> Would a Rigidbody on this GameObject take only triggers: every collider on it, and on children that have no body of their own, is a trigger </summary>
        private static bool AllTriggers(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger || HasBodyBelow(c.transform, go.transform)) continue;
                return false;   //a solid collider would move to the new body and push the Animal's own capsule (launches it)
            }
            return true;
        }

        /// <summary> Is there a Rigidbody between the transform and [top] (top excluded) </summary>
        private static bool HasBodyBelow(Transform t, Transform top)
        {
            for (var x = t; x != null && x != top; x = x.parent)
                if (x.TryGetComponent<Rigidbody>(out _)) return true;
            return false;
        }

        /// <summary> Does the layer ignore any of the Ground layers </summary>
        private static bool MissesGround(int layer, int ground)
        {
            for (int g = 0; g < 32; g++)
                if ((ground & (1 << g)) != 0 && Physics.GetIgnoreLayerCollision(layer, g)) return true;
            return false;
        }

        /// <summary> Is the collider a Trigger Proxy sensor (it filters its own Animal out, so a separate body is safe). Attack triggers and Proxies already in Interval Query (collider off) are left alone </summary>
        private static bool IsSensorProxy(Collider col) =>
            col.TryGetComponent<TriggerProxy>(out var proxy) && !col.TryGetComponent<MAttackTrigger>(out _) &&
            !(proxy.Detection == TriggerProxyDetection.IntervalQuery && TriggerProxy.QueryShapeSupported(col));

        /// <summary> Is the Proxy a large sensor still using the physics trigger, that can safely switch to Interval Query </summary>
        public static bool IsQuerySensor(TriggerProxy proxy)
        {
            var col = proxy.ownCollider != null ? proxy.ownCollider : proxy.GetComponent<Collider>();
            if (col == null || !TriggerProxy.QueryShapeSupported(col)) return false;
            if (proxy.Detection != TriggerProxyDetection.PhysicsTrigger) return false;
            if (proxy.TryGetComponent<MAttackTrigger>(out _)) return false;                     //hit detection must stay exact
            if (proxy.GetComponentInParent<MalbersAnimations.Items.SuperItem>(true) != null) return false;              //item hit/interaction triggers
            if (WorldRadius(col) < SensorMinRadius) return false;                               //interaction / pick up areas

            //Another script on the GameObject listens to Unity's trigger messages: a disabled collider would silence it
            foreach (var mb in proxy.GetComponents<MonoBehaviour>())
                if (mb != null && mb != proxy && UsesTriggerMessages(mb.GetType())) return false;

            return true;
        }

        /// <summary> Does the type declare an OnTriggerEnter/Stay/Exit message </summary>
        private static bool UsesTriggerMessages(System.Type type)
        {
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            return type.GetMethod("OnTriggerEnter", flags) != null || type.GetMethod("OnTriggerStay", flags) != null || type.GetMethod("OnTriggerExit", flags) != null;
        }

        /// <summary> Radius of a sphere that contains the collider shape, in world units </summary>
        private static float WorldRadius(Collider col)
        {
            var s = col.transform.lossyScale;
            float max = Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));
            return col switch
            {
                SphereCollider sphere => sphere.radius * max,
                BoxCollider box => Vector3.Scale(box.size * 0.5f, new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z))).magnitude,
                CapsuleCollider capsule => Mathf.Max(capsule.radius, capsule.height * 0.5f) * max,
                _ => 0f,
            };
        }

        /// <summary> First Rigidbody found walking up from a transform to the animal root (inclusive) </summary>
        private static Rigidbody FirstBodyUp(Transform t, Transform root)
        {
            for (var x = t; x != null; x = x.parent)
            {
                if (x.TryGetComponent<Rigidbody>(out var rb)) return rb;
                if (x == root) break;
            }
            return null;
        }

        /// <summary> Does the transform follow an animated bone, now or after a ReParent moves it at runtime </summary>
        private static bool MovesWithBones(Transform t, Transform root, HashSet<Transform> bones)
        {
            for (var x = t; x != null && x != root; x = x.parent)
            {
                if (bones.Contains(x)) return true;

                if (x.TryGetComponent<ReParent>(out var rp))
                {
                    if (rp.newParent != null && IsBoneOrUnderBone(rp.newParent, root, bones)) return true;
                    if (!string.IsNullOrEmpty(rp.NewParentName) && bones.Any(b => b.name == rp.NewParentName)) return true;
                }

                //Step Triggers move themselves onto their [parent] bone in Awake
                if (x.TryGetComponent<StepTrigger>(out var step) && step.parent != null && IsBoneOrUnderBone(step.parent, root, bones)) return true;
            }
            return false;
        }

        /// <summary> Is the transform a bone or a child of a bone </summary>
        private static bool IsBoneOrUnderBone(Transform t, Transform root, HashSet<Transform> bones)
        {
            for (var x = t; x != null && x != root; x = x.parent)
                if (bones.Contains(x)) return true;
            return false;
        }

        /// <summary> Layer that collides with every Ground layer of the animal but not with the animal's own layer (prefers BodyPart). -1 when none exists </summary>
        public static int SuggestStepLayer(MAnimal animal)
        {
            int animalLayer = animal.gameObject.layer;
            int ground = animal.GroundLayer;
            var candidates = new List<int>();

            for (int i = 0; i < 32; i++)
            {
                if (string.IsNullOrEmpty(LayerMask.LayerToName(i)) || i == animalLayer) continue;
                if ((ground & (1 << i)) != 0) continue;                              //Never a ground layer itself
                if (!Physics.GetIgnoreLayerCollision(i, animalLayer)) continue;       //Must not touch the animal

                bool hitsGround = true;
                for (int g = 0; g < 32 && hitsGround; g++)
                    if ((ground & (1 << g)) != 0 && Physics.GetIgnoreLayerCollision(i, g)) hitsGround = false;

                if (hitsGround) candidates.Add(i);
            }

            int bodyPart = LayerMask.NameToLayer("BodyPart");
            if (candidates.Contains(bodyPart)) return bodyPart;
            return candidates.Count > 0 ? candidates[0] : -1;
        }

        /// <summary> How many prefab variants deep the object is (0 = not a variant) </summary>
        private static int VariantDepth(GameObject go)
        {
            int depth = 0;
            Object source = PrefabUtility.GetCorrespondingObjectFromSource(go);
            while (source != null && depth < 32)
            {
                depth++;
                source = PrefabUtility.GetCorrespondingObjectFromSource(source);
            }
            return depth;
        }
        #endregion

        #region Scan
        /// <summary> Analyse every prefab asset under Assets/ that contains an MAnimal </summary>
        public static List<Report> ScanProject()
        {
            var list = new List<Report>();
            var paths = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).ToArray();

            try
            {
                for (int i = 0; i < paths.Length; i++)
                {
                    if (i % 20 == 0 && EditorUtility.DisplayCancelableProgressBar("Animal Performance", $"Scanning {paths[i]}", (float)i / paths.Length)) break;
                    list.AddRange(ScanAsset(paths[i]));
                }
            }
            finally { EditorUtility.ClearProgressBar(); }

            return list;
        }

        /// <summary> Analyse the Animals of one prefab asset </summary>
        public static List<Report> ScanAsset(string path)
        {
            var list = new List<Report>();
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) return list;

            foreach (var animal in go.GetComponentsInChildren<MAnimal>(true))
                list.Add(Analyze(animal, path));
            return list;
        }

        /// <summary> Analyse the selected objects: prefab assets and folders in the Project window, and GameObjects in the scene </summary>
        public static List<Report> ScanSelection()
        {
            var list = new List<Report>();
            var assets = new HashSet<string>();

            //Selected folders: every prefab inside them (e.g. select a character's folder to optimize only that one)
            //Selection.objects, not Selection.assetGUIDs: the GUIDs also follow the Project window's folder tree, not only what is selected
            foreach (var obj in Selection.objects)
            {
                if (obj == null || !EditorUtility.IsPersistent(obj)) continue;
                var folder = AssetDatabase.GetAssetPath(obj);
                if (!AssetDatabase.IsValidFolder(folder)) continue;

                foreach (var path in AssetDatabase.FindAssets("t:Prefab", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath))
                    if (assets.Add(path)) list.AddRange(ScanAsset(path));
            }

            foreach (var go in Selection.gameObjects)
            {
                if (EditorUtility.IsPersistent(go))
                {
                    var path = AssetDatabase.GetAssetPath(go);
                    if (assets.Add(path)) list.AddRange(ScanAsset(path));
                }
                else
                {
                    foreach (var animal in go.GetComponentsInChildren<MAnimal>(true))
                        if (!list.Any(r => r.Animal == animal)) list.Add(Analyze(animal));
                }
            }
            return list;
        }
        #endregion

        #region Fix
        /// <summary> Fix a list of reports. Prefab bases are fixed before their variants. Returns the number of fixes applied </summary>
        public static int Fix(IEnumerable<Report> reports, Options o)
        {
            int fixes = 0;
            var ordered = reports.Where(r => r.Count(o) > 0).OrderBy(r => r.VariantDepth).ToList();
            var assets = OrderByDependencies(ordered.Where(r => r.IsAsset).Select(r => r.AssetPath).Distinct().ToList());
            var sceneOnes = ordered.Where(r => !r.IsAsset && r.Animal != null).ToList();

            try
            {
                for (int i = 0; i < assets.Count; i++)
                {
                    EditorUtility.DisplayProgressBar("Animal Performance", $"Fixing {assets[i]}", (float)i / Mathf.Max(1, assets.Count));
                    fixes += FixAsset(assets[i], o);
                }
            }
            finally { EditorUtility.ClearProgressBar(); }

            foreach (var r in sceneOnes) fixes += FixInScene(r.Animal, o);

            Debug.Log($"{kTag} Applied {fixes} fix(es) on {assets.Count} prefab(s) and {sceneOnes.Count} scene Animal(s).");
            return fixes;
        }

        /// <summary> Orders prefab paths so every prefab comes after the prefabs it uses (variant bases and nested prefabs), so each fix lands at its source first </summary>
        private static List<string> OrderByDependencies(List<string> paths)
        {
            var set = new HashSet<string>(paths);
            var done = new HashSet<string>();
            var result = new List<string>(paths.Count);

            void Visit(string path)
            {
                if (!done.Add(path)) return;
                foreach (var dep in AssetDatabase.GetDependencies(path, true))
                    if (dep != path && set.Contains(dep)) Visit(dep);
                result.Add(path);
            }

            foreach (var p in paths) Visit(p);
            return result;
        }

        /// <summary> Open a prefab asset, re-analyse it (its base may already be fixed) and save the fixes </summary>
        public static int FixAsset(string path, Options o)
        {
            var contents = PrefabUtility.LoadPrefabContents(path);
            if (contents == null) return 0;

            int fixes = 0;
            try
            {
                foreach (var animal in contents.GetComponentsInChildren<MAnimal>(true))
                    fixes += Apply(Analyze(animal, path), o, false);

                if (fixes > 0)
                {
                    PrefabUtility.SaveAsPrefabAsset(contents, path, out bool saved);
                    if (!saved) { Debug.LogWarning($"{kTag} Could not save [{path}] (missing scripts?). Nothing changed on it."); fixes = 0; }
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }

            return fixes;
        }

        /// <summary> Fix an Animal that lives in a scene (Undo supported) </summary>
        public static int FixInScene(MAnimal animal, Options o)
        {
            int fixes = Apply(Analyze(animal), o, true);
            if (fixes > 0) EditorSceneManager.MarkSceneDirty(animal.gameObject.scene);
            return fixes;
        }

        /// <summary> Apply the fixes of a report to its (writable) Animal </summary>
        private static int Apply(Report r, Options o, bool undo)
        {
            int fixes = 0;
            var animal = r.Animal;

            if (o.BoneColliders) fixes += AddKinematicBodies(r.BoneBodies(o), undo);
            if (o.ProxyTriggers) fixes += AddKinematicBodies(r.ProxyBodies(o), undo);

            if (o.ProxyQueries)
            {
                foreach (var proxy in r.ProxyQueries)
                {
                    var so = new SerializedObject(proxy);
                    so.FindProperty("detection").enumValueIndex = (int)TriggerProxyDetection.IntervalQuery;
                    if (undo) so.ApplyModifiedProperties(); else so.ApplyModifiedPropertiesWithoutUndo();
                    fixes++;
                }
            }

            if (o.AnimatorNormal && r.AnimatePhysics && animal.TryGetComponent<Animator>(out var animator))
            {
                if (undo) Undo.RecordObject(animator, "Animator Update Mode");
                animator.updateMode = AnimatorUpdateMode.Normal;
                fixes++;
            }

            if (o.StepTriggers)
            {
                int layer = o.StepLayer >= 0 ? o.StepLayer : r.SuggestedStepLayer;
                if (layer >= 0)
                {
                    foreach (var col in r.StepTriggers)
                    {
                        if (undo) Undo.RecordObject(col.gameObject, "Step Trigger Layer");
                        col.gameObject.layer = layer;
                        fixes++;
                    }
                }
                else if (r.StepTriggers.Count > 0)
                    Debug.LogWarning($"{kTag} [{animal.name}] No layer avoids the Animal layer while hitting its Ground layers. Set the Step Trigger Layer manually.", animal);
            }

            if (o.DebugGizmos && r.DebugGizmos)
            {
                var so = new SerializedObject(animal);
                so.FindProperty("debugGizmos").boolValue = false;
                if (undo) so.ApplyModifiedProperties(); else so.ApplyModifiedPropertiesWithoutUndo();
                fixes++;
            }

            if (o.AnimatorCulling && r.AlwaysAnimate && animal.TryGetComponent<Animator>(out var anim))
            {
                if (undo) Undo.RecordObject(anim, "Animator Culling");
                anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                fixes++;
            }

            if (o.OffscreenSkinning && r.OffscreenSkins > 0)
            {
                foreach (var smr in animal.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!smr.updateWhenOffscreen || smr.GetComponentInParent<MAnimal>(true) != animal) continue;
                    if (undo) Undo.RecordObject(smr, "Update When Offscreen");
                    smr.updateWhenOffscreen = false;
                    fixes++;
                }
            }

            return fixes;
        }

        /// <summary> Give each trigger-only GameObject its own kinematic Rigidbody. Returns how many bodies were added </summary>
        private static int AddKinematicBodies(List<Collider> colliders, bool undo)
        {
            int added = 0;
            foreach (var col in colliders)
            {
                var go = col.gameObject;
                if (go.TryGetComponent<Rigidbody>(out _)) continue;   //Two colliders on the same GameObject share one body
                if (!AllTriggers(go)) continue;                       //Never detach a solid collider from the main body

                var rb = undo ? Undo.AddComponent<Rigidbody>(go) : go.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;
                rb.interpolation = RigidbodyInterpolation.None;
                rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
                added++;
            }
            return added;
        }
        #endregion

        #region Project Settings
        /// <summary> Physics settings asset (DynamicsManager) </summary>
        private static SerializedObject PhysicsSettings => new(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0]);
        /// <summary> Time settings asset (TimeManager) </summary>
        private static SerializedObject TimeSettings => new(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset")[0]);

        /// <summary> Physics ▸ Auto Sync Transforms </summary>
        public static bool AutoSyncTransforms { get => GetBool(PhysicsSettings, "m_AutoSyncTransforms"); set => SetBool(PhysicsSettings, "m_AutoSyncTransforms", value); }
        /// <summary> Physics ▸ Reuse Collision Callbacks </summary>
        public static bool ReuseCollisionCallbacks { get => GetBool(PhysicsSettings, "m_ReuseCollisionCallbacks"); set => SetBool(PhysicsSettings, "m_ReuseCollisionCallbacks", value); }
        /// <summary> Physics ▸ Generate OnTriggerStay Events </summary>
        public static bool TriggerStayEvents { get => GetBool(PhysicsSettings, "m_GenerateOnTriggerStayEvents"); set => SetBool(PhysicsSettings, "m_GenerateOnTriggerStayEvents", value); }

        /// <summary> Time ▸ Maximum Allowed Timestep </summary>
        public static float MaxTimestep
        {
            get { var p = TimeSettings.FindProperty("Maximum Allowed Timestep"); return p != null ? p.floatValue : Time.maximumDeltaTime; }
            set
            {
                var so = TimeSettings;
                var p = so.FindProperty("Maximum Allowed Timestep");
                if (p == null) return;
                p.floatValue = value;
                so.ApplyModifiedProperties();
                AssetDatabase.SaveAssets();
            }
        }

        /// <summary> Is the MALBERS_DEBUG define on for the selected build target </summary>
        public static bool MalbersDebugDefine =>
            PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.FromBuildTargetGroup(EditorUserBuildSettings.selectedBuildTargetGroup))
            .Split(';').Contains("MALBERS_DEBUG");

        /// <summary> Layer used for the Step Triggers (-1 when the project has no BodyPart layer) </summary>
        public static int StepTriggerLayer => LayerMask.NameToLayer("BodyPart");

        /// <summary> Layers a Step Trigger needs to touch: the usual ground layers (Default, Ground, Terrain) </summary>
        public static int StepGroundMask
        {
            get
            {
                int mask = 0;
                foreach (var n in new[] { "Default", "Ground", "Terrain" })
                {
                    int l = LayerMask.NameToLayer(n);
                    if (l >= 0) mask |= 1 << l;
                }
                return mask;
            }
        }

        /// <summary> Does the Step Trigger layer collide only with the ground layers (not with Animals, other triggers or itself) </summary>
        public static bool StepLayerIsolated
        {
            get
            {
                int step = StepTriggerLayer;
                if (step < 0) return true;
                int ground = StepGroundMask;
                for (int i = 0; i < 32; i++)
                {
                    if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) continue;
                    bool collides = !Physics.GetIgnoreLayerCollision(step, i);
                    if (collides != ((ground & (1 << i)) != 0)) return false;
                }
                return true;
            }
        }

        /// <summary> Unity's default Maximum Allowed Timestep </summary>
        public const float DefaultMaxTimestep = 1f / 3f;

        /// <summary> EditorPrefs key (per project) that stores the value a Fix replaced, so Revert can put it back </summary>
        private static string PreviousKey(string setting) => $"Malbers.Performance.{PlayerSettings.productGUID}.{setting}";

        /// <summary> Sets the recommended Maximum Allowed Timestep, remembering the current one for Revert </summary>
        public static void FixMaxTimestep()
        {
            if (MaxTimestep <= RecommendedMaxTimestep) return;
            EditorPrefs.SetFloat(PreviousKey("MaxTimestep"), MaxTimestep);
            MaxTimestep = RecommendedMaxTimestep;
        }

        /// <summary> Puts back the Maximum Allowed Timestep the Fix replaced (Unity's default when none was stored) </summary>
        public static void RevertMaxTimestep()
        {
            var key = PreviousKey("MaxTimestep");
            MaxTimestep = EditorPrefs.GetFloat(key, DefaultMaxTimestep);
            EditorPrefs.DeleteKey(key);
        }

        /// <summary> Undo [IsolateStepLayer]: puts back the Step Trigger layer's previous collision row (collides with every layer when none was stored) </summary>
        public static void RestoreStepLayer()
        {
            int step = StepTriggerLayer;
            if (step < 0) return;

            var key = PreviousKey("StepLayerRow");
            int row = EditorPrefs.GetInt(key, ~0);
            for (int i = 0; i < 32; i++)
                Physics.IgnoreLayerCollision(step, i, (row & (1 << i)) == 0);
            EditorPrefs.DeleteKey(key);
            AssetDatabase.SaveAssets();
        }

        /// <summary> Make the Step Trigger layer collide only with the ground layers. A 10 m search trigger overlaps dozens of feet otherwise </summary>
        public static void IsolateStepLayer()
        {
            int step = StepTriggerLayer;
            if (step < 0 || StepLayerIsolated) return;

            //Remember the current row so Revert restores the user's own matrix, not a guess
            int row = 0;
            for (int i = 0; i < 32; i++)
                if (!Physics.GetIgnoreLayerCollision(step, i)) row |= 1 << i;
            EditorPrefs.SetInt(PreviousKey("StepLayerRow"), row);

            int ground = StepGroundMask;
            for (int i = 0; i < 32; i++)
                Physics.IgnoreLayerCollision(step, i, (ground & (1 << i)) == 0);
            AssetDatabase.SaveAssets();
        }

        /// <summary> Apply the recommended Physics and Time settings (the MALBERS_DEBUG define and OnTriggerStay events are left as they are) </summary>
        public static void ApplyRecommendedSettings()
        {
            AutoSyncTransforms = false;
            ReuseCollisionCallbacks = true;
            FixMaxTimestep();
            IsolateStepLayer();
            Debug.Log($"{kTag} Project settings: Auto Sync Transforms [Off], Reuse Collision Callbacks [On], Maximum Allowed Timestep [{MaxTimestep}], Step Trigger layer collides only with the ground layers");
        }

        /// <summary> Read a bool from a settings asset </summary>
        private static bool GetBool(SerializedObject so, string prop)
        {
            var p = so.FindProperty(prop);
            return p != null && p.boolValue;
        }

        /// <summary> Write a bool to a settings asset and save it </summary>
        private static void SetBool(SerializedObject so, string prop, bool value)
        {
            var p = so.FindProperty(prop);
            if (p == null) return;
            p.boolValue = value;
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
        }
        #endregion
    }

    /// <summary> Window to check and apply the Animal performance settings on the project and on any Animal prefab </summary>
    public class AnimalPerformanceWindow : EditorWindow
    {
        [SerializeField] private bool showSettings = true;
        [SerializeField] private bool showAnimals = true;
        [SerializeField] private int scope;
        [SerializeField] private bool onlyIssues = true;
        [SerializeField] private AnimalPerformance.Options options = new();

        private List<AnimalPerformance.Report> reports;
        private Vector2 scroll;

        private static readonly string[] Scopes = { "Selection", "Project Prefabs" };

        /// <summary> Open the Animal Performance window </summary>
        [MenuItem("Tools/Malbers Animations/Performance Optimizer", false, 600)]
        public static void ShowWindow()
        {
            var w = GetWindow<AnimalPerformanceWindow>();
            w.titleContent = new GUIContent("Animal Performance", EditorGUIUtility.IconContent("d_Profiler.CPU").image);
            w.minSize = new Vector2(440, 420);
        }

        /// <summary> Draw the window </summary>
        private void OnGUI()
        {
            using (var s = new GUILayout.ScrollViewScope(scroll))
            {
                scroll = s.scrollPosition;
                DrawProjectSettings();
                DrawAnimals();
            }
        }

        #region Project Settings GUI
        /// <summary> Physics, Time and Define settings section </summary>
        private void DrawProjectSettings()
        {
            using (new GUILayout.VerticalScope(EditorStyles.helpBox))
            {
                showSettings = MalbersEditor.Foldout(showSettings, "Project Settings");
                if (!showSettings) return;

                SettingRow("Auto Sync Transforms",
                    "Physics ▸ Auto Sync Transforms. When On, EVERY raycast first syncs every moved Transform into physics. With many animated characters a single camera collision cast can cost several milliseconds.\nRecommended: Off (the physics step still syncs on its own).",
                    AnimalPerformance.AutoSyncTransforms ? "On" : "Off", !AnimalPerformance.AutoSyncTransforms,
                    () => AnimalPerformance.AutoSyncTransforms = false,
                    () => AnimalPerformance.AutoSyncTransforms = true);

                SettingRow("Reuse Collision Callbacks",
                    "Physics ▸ Reuse Collision Callbacks. Reuses the Collision object passed to OnCollision* instead of allocating one per callback.\nRecommended: On (scripts must not keep the Collision object after the callback).",
                    AnimalPerformance.ReuseCollisionCallbacks ? "On" : "Off", AnimalPerformance.ReuseCollisionCallbacks,
                    () => AnimalPerformance.ReuseCollisionCallbacks = true,
                    () => AnimalPerformance.ReuseCollisionCallbacks = false);

                var maxStep = AnimalPerformance.MaxTimestep;
                SettingRow("Maximum Allowed Timestep",
                    $"Time ▸ Maximum Allowed Timestep. How much time FixedUpdate may catch up in one frame. At 0.333 a slow frame runs up to 17 physics steps and the next frame is slower still (spiral of death).\nRecommended: {AnimalPerformance.RecommendedMaxTimestep} or lower.",
                    maxStep.ToString("0.###"), maxStep <= AnimalPerformance.RecommendedMaxTimestep + 0.0001f,
                    AnimalPerformance.FixMaxTimestep,
                    AnimalPerformance.RevertMaxTimestep);

                bool hasStepLayer = AnimalPerformance.StepTriggerLayer >= 0;
                SettingRow("Step Trigger Layer [BodyPart]",
                    "Layer Collision Matrix row of the BodyPart layer, used by the foot/hand Step Triggers.\nIt should touch only the ground layers (Default, Ground, Terrain). Otherwise every foot overlaps the large search/lock-on triggers (10-20 m) of every nearby Animal and the trigger events cost milliseconds.",
                    !hasStepLayer ? "Missing" : AnimalPerformance.StepLayerIsolated ? "Ground" : "Shared", !hasStepLayer || AnimalPerformance.StepLayerIsolated,
                    AnimalPerformance.IsolateStepLayer,
                    hasStepLayer ? AnimalPerformance.RestoreStepLayer : null);

                SettingRow("OnTriggerStay Events (optional)",
                    "Physics ▸ Generate OnTriggerStay Events. Every overlapping trigger pair sends a message every physics step.\nOff is faster, but scripts that use OnTriggerStay stop receiving it. Not part of [Apply Recommended].",
                    AnimalPerformance.TriggerStayEvents ? "On" : "Off", !AnimalPerformance.TriggerStayEvents,
                    () => AnimalPerformance.TriggerStayEvents = false,
                    () => AnimalPerformance.TriggerStayEvents = true);

                var debugDefine = AnimalPerformance.MalbersDebugDefine;
                SettingRow("MALBERS_DEBUG Define (optional)",
                    "Scripting Define that compiles the Malbers debug drawing (gizmo lines, spheres, capsules) into the Editor. It has no cost in builds.\nOff makes the Editor faster with many Animals. Changing it recompiles the scripts. Not part of [Apply Recommended].",
                    debugDefine ? "On" : "Off", !debugDefine,
                    () => MalbersDefineSymbol.DebugGizmosOff(),
                    () => MalbersDefineSymbol.DebugGizmosOn());

                if (GUILayout.Button(new GUIContent("Apply Recommended", "Auto Sync Transforms Off, Reuse Collision Callbacks On, Maximum Allowed Timestep ≤ 0.1, Step Trigger layer touches only the ground")))
                    AnimalPerformance.ApplyRecommendedSettings();
            }
        }

        /// <summary> One project setting: name, current value, status icon, a Fix button and a Revert button that undoes it </summary>
        private static void SettingRow(string label, string tooltip, string value, bool ok, System.Action fix, System.Action revert)
        {
            using (new GUILayout.HorizontalScope())
            {
                var icon = EditorGUIUtility.IconContent(ok ? "TestPassed" : "console.warnicon.sml");
                GUILayout.Label(icon, GUILayout.Width(20), GUILayout.Height(18));
                EditorGUILayout.LabelField(new GUIContent(label, tooltip), GUILayout.MinWidth(160));
                GUILayout.Label(value, EditorStyles.boldLabel, GUILayout.Width(50));

                using (new EditorGUI.DisabledGroupScope(ok))
                    if (GUILayout.Button(new GUIContent("Fix", "Apply the recommended value"), GUILayout.Width(50))) { fix(); GUIUtility.ExitGUI(); }

                using (new EditorGUI.DisabledGroupScope(!ok || revert == null))
                    if (GUILayout.Button(new GUIContent("Revert", "Go back to the value the Fix replaced (Unity's default when it was not changed from this window), e.g. when your own scripts need it"), GUILayout.Width(55))) { revert(); GUIUtility.ExitGUI(); }
            }
        }
        #endregion

        #region Animals GUI
        /// <summary> Animals scan / fix section </summary>
        private void DrawAnimals()
        {
            using (new GUILayout.VerticalScope(EditorStyles.helpBox))
            {
                showAnimals = MalbersEditor.Foldout(showAnimals, "Animals");
                if (!showAnimals) return;

                scope = GUILayout.Toolbar(scope, new[]
                {
                    new GUIContent(Scopes[0], "Prefab assets and folders selected in the Project window (fixed at the source) and Animals selected in the open scene (fixed in place, with Undo)"),
                    new GUIContent(Scopes[1], "Every prefab under Assets/ that has an MAnimal. Base prefabs are fixed before their variants"),
                });

                using (new GUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    options.BoneColliders = Toggle(options.BoneColliders, nameof(AnimalPerformance.Options.BoneColliders), "Bone Triggers → Kinematic Bodies");
                    options.StepTriggers = Toggle(options.StepTriggers, nameof(AnimalPerformance.Options.StepTriggers), "Step Triggers → Own Layer");

                    if (options.StepTriggers)
                    {
                        using (new GUILayout.HorizontalScope())
                        {
                            EditorGUI.indentLevel++;
                            bool auto = options.StepLayer < 0;
                            var tip = Tip(nameof(AnimalPerformance.Options.StepLayer));
                            auto = EditorGUILayout.ToggleLeft(new GUIContent("Auto Layer", tip), auto, GUILayout.Width(100));
                            if (auto) options.StepLayer = -1;
                            else
                            {
                                if (options.StepLayer < 0) options.StepLayer = Mathf.Max(0, LayerMask.NameToLayer("BodyPart"));
                                options.StepLayer = EditorGUILayout.LayerField(options.StepLayer);
                            }
                            EditorGUI.indentLevel--;
                        }
                    }

                    options.DebugGizmos = Toggle(options.DebugGizmos, nameof(AnimalPerformance.Options.DebugGizmos), "Debug Gizmos → Off");
                    options.AnimatorCulling = Toggle(options.AnimatorCulling, nameof(AnimalPerformance.Options.AnimatorCulling), "Animator → Cull Update Transforms");
                    options.OffscreenSkinning = Toggle(options.OffscreenSkinning, nameof(AnimalPerformance.Options.OffscreenSkinning), "Skinned Mesh → No Offscreen Update");
                    options.ProxyTriggers = Toggle(options.ProxyTriggers, nameof(AnimalPerformance.Options.ProxyTriggers), "Proxy Triggers → Kinematic Bodies");
                    options.ProxyQueries = Toggle(options.ProxyQueries, nameof(AnimalPerformance.Options.ProxyQueries), "Proxy Sensors → Interval Query");
                    options.AnimatorNormal = Toggle(options.AnimatorNormal, nameof(AnimalPerformance.Options.AnimatorNormal), "Animator → Normal Update (optional)");
                }

                using (new GUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Scan")) { Scan(); GUIUtility.ExitGUI(); }
                    onlyIssues = GUILayout.Toggle(onlyIssues, new GUIContent("Only Issues", "Hide Animals that are already optimized"), "Button", GUILayout.Width(90));
                }

                if (reports == null) return;

                var withIssues = reports.Where(r => r.Animal != null && r.Count(options) > 0).ToList();
                EditorGUILayout.LabelField($"Animals: {reports.Count}   With issues: {withIssues.Count}", EditorStyles.miniBoldLabel);

                foreach (var r in reports)
                {
                    if (r.Animal == null) continue;
                    int count = r.Count(options);
                    if (onlyIssues && count == 0) continue;
                    DrawReport(r, count);
                }

                using (new EditorGUI.DisabledGroupScope(withIssues.Count == 0 || Playing))
                {
                    if (GUILayout.Button(new GUIContent($"Fix All ({withIssues.Count})", Playing ? PlayingTip : "Apply the checked fixes to every Animal listed"), GUILayout.Height(24)))
                        FixReports(withIssues);
                }
            }
        }

        /// <summary> One Animal row: object, issue summary and Fix button </summary>
        private void DrawReport(AnimalPerformance.Report r, int count)
        {
            using (new GUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                var icon = EditorGUIUtility.IconContent(count == 0 ? "TestPassed" : "console.warnicon.sml");
                GUILayout.Label(icon, GUILayout.Width(20), GUILayout.Height(18));

                Object shown = r.IsAsset ? AssetDatabase.LoadAssetAtPath<GameObject>(r.AssetPath) : r.Animal.gameObject;
                using (new EditorGUI.DisabledGroupScope(true))
                    EditorGUILayout.ObjectField(shown, typeof(GameObject), !r.IsAsset, GUILayout.MinWidth(140));

                var summary = r.Summary(options);
                GUILayout.Label(new GUIContent(summary, $"{summary}\n{(r.IsAsset ? r.AssetPath : "Scene object")}"), EditorStyles.wordWrappedMiniLabel, GUILayout.MinWidth(120));

                using (new EditorGUI.DisabledGroupScope(count == 0 || Playing))
                    if (GUILayout.Button(new GUIContent("Fix", Playing ? PlayingTip : "Apply the checked fixes to this Animal"), GUILayout.Width(40))) FixReports(new List<AnimalPerformance.Report> { r });
            }
        }

        /// <summary> True in (or entering) Play Mode, where scene fixes would be lost and prefab saves would fight the running instances </summary>
        private static bool Playing => EditorApplication.isPlayingOrWillChangePlaymode;

        /// <summary> Tooltip of the Fix buttons while playing </summary>
        private const string PlayingTip = "Exit Play Mode to apply fixes";

        /// <summary> Toggle with the tooltip of an Options field </summary>
        private bool Toggle(bool value, string field, string label) => EditorGUILayout.ToggleLeft(new GUIContent(label, Tip(field)), value);

        /// <summary> Tooltip text of an Options field </summary>
        private static string Tip(string field)
        {
            var f = typeof(AnimalPerformance.Options).GetField(field);
            var t = f?.GetCustomAttributes(typeof(TooltipAttribute), false).FirstOrDefault() as TooltipAttribute;
            return t?.tooltip ?? string.Empty;
        }

        /// <summary> Run the scan for the current scope </summary>
        private void Scan()
        {
            reports = scope == 0 ? AnimalPerformance.ScanSelection() : AnimalPerformance.ScanProject();
            reports = reports.OrderByDescending(r => r.Count(options)).ThenBy(r => r.Animal.name).ToList();
        }

        /// <summary> Confirm and fix the given reports, then scan again </summary>
        private void FixReports(List<AnimalPerformance.Report> list)
        {
            int assets = list.Where(r => r.IsAsset).Select(r => r.AssetPath).Distinct().Count();

            if (assets > 0 && !EditorUtility.DisplayDialog("Animal Performance",
                $"Fix {list.Count} Animal(s) in {assets} prefab asset(s)?\n\nPrefab assets are saved directly and cannot be undone. Back up assets that are not under version control.",
                "Fix", "Cancel")) return;

            AnimalPerformance.Fix(list, options);
            Scan();
            GUIUtility.ExitGUI();   //progress bars, dialogs and saves ran inside OnGUI: skip the rest of this layout pass
        }
        #endregion
    }
}
#endif
