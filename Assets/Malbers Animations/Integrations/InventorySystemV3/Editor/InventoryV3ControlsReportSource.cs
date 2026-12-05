using System.Collections.Generic;
using System.Linq;
using MalbersAnimations.ControlPrompts;
using MalbersAnimations.Controls;
using MalbersAnimations.Controls.EditorTools;
using MalbersAnimations.Controls.Malbers;
using MalbersAnimations.InventorySystem.V3.Integrations;
using MalbersAnimations.InventorySystem.V3.Malbers;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Inventory V3's part of the shared controls report (the Helper's Controls page): the inventory's commands, the
    /// player character's buttons with V3's clash layout, and the checks from CONTROL_REBINDING_PLAN RB-D17. In edit mode
    /// it builds short-lived copies that never read or write anyone's saved rebinds.
    /// </summary>
    [InitializeOnLoad]
    public sealed class InventoryV3ControlsReportSource : IControlBindingsReportSource
    {
        private static readonly object LayoutOwner = new object();
        private readonly List<GameObject> temporary = new List<GameObject>();
        private readonly List<InputActionBindingProvider> characters = new List<InputActionBindingProvider>();
        private InventoryRouterBindingProvider inventory;

        static InventoryV3ControlsReportSource() => ControlBindingsReport.AddSource(new InventoryV3ControlsReportSource());

        public void BeginEditTime(List<IControlBindingProvider> providers)
        {
            InventoryInputRouter sceneRouter = Object.FindAnyObjectByType<InventoryInputRouter>(FindObjectsInactive.Include);
            if (sceneRouter != null)
            {
                // A hidden copy with the scene router's asset and map, and saving off: the table shows the defaults.
                var owner = new GameObject("Controls report router") { hideFlags = HideFlags.HideAndDontSave };
                temporary.Add(owner);
                var router = owner.AddComponent<InventoryInputRouter>();
                var source = new SerializedObject(sceneRouter);
                var copy = new SerializedObject(router);
                copy.FindProperty("actions").objectReferenceValue = source.FindProperty("actions").objectReferenceValue;
                copy.FindProperty("actionMapName").stringValue = source.FindProperty("actionMapName").stringValue;
                copy.FindProperty("persistBindingOverrides").boolValue = false;
                copy.ApplyModifiedPropertiesWithoutUndo();
                router.EnsureInitialized();
                inventory = new InventoryRouterBindingProvider(router) { HideInteract = CharacterInteracts() };
                providers.Add(inventory);
            }

            InputActionBindingProvider character = MakeCharacter();
            if (character != null)
            {
                characters.Add(character);
                ControlLayouts.Set(LayoutOwner, MalbersInventoryControlLayout.RulesFor(character, HotbarOwnsDpadInScene()));
                character.Load(false);
                providers.Add(character);
            }
        }

        public void EndEditTime()
        {
            ControlLayouts.Remove(LayoutOwner);
            foreach (InputActionBindingProvider character in characters) character.Dispose();
            characters.Clear();
            inventory?.Dispose();
            inventory = null;
            foreach (GameObject owner in temporary) if (owner != null) Object.DestroyImmediate(owner);
            temporary.Clear();
        }

        public void AddChecks(List<ControlBindingsCheck> checks, bool playing)
        {
            InventoryInputRouter router = Object.FindAnyObjectByType<InventoryInputRouter>(FindObjectsInactive.Include);
            if (router == null) return;

            // The inventory's own buttons live in the InventoryV3 map of V3's asset.
            var serialized = new SerializedObject(router);
            var asset = serialized.FindProperty("actions").objectReferenceValue as InputActionAsset;
            string map = serialized.FindProperty("actionMapName").stringValue;
            if (asset == null || asset.FindActionMap(map, false) == null)
                checks.Add(ControlBindingsCheck.Info("The inventory uses its built-in buttons",
                        asset == null ? "The input router has no input asset, so its defaults come from code (they're the same buttons)."
                            : $"'{asset.name}' has no '{map}' map, so the router uses its built-in buttons.")
                    .WithFix("Use V3's asset", () => AssignV3Asset(router)));
            else checks.Add(ControlBindingsCheck.Pass("Inventory buttons come from the " + map + " map", asset.name));

            // One Interact, rebindable on the Controls screen.
            MalbersInteractionInputBridge bridge = Object.FindAnyObjectByType<MalbersInteractionInputBridge>(FindObjectsInactive.Include);
            PlayerInput player = FindPlayerInput(bridge);
            if (bridge != null && player == null)
                checks.Add(new ControlBindingsCheck
                {
                    State = ControlCheckState.Warning,
                    Label = "Interact can't be rebound",
                    Detail = "The character's input isn't a PlayerInput (for example the older Malbers Input), so players can't change its buttons from the inventory. Its buttons still work. Use MInputLink with a PlayerInput to allow it.",
                    Context = bridge
                });
            else if (bridge != null) checks.Add(ControlBindingsCheck.Pass("Interact can be rebound", "The character's own Interact, which also drives the world prompts and hold to take all."));

            if (player == null)
                checks.Add(ControlBindingsCheck.Info("No Character section",
                    "No player with a PlayerInput was found (tag it Player, or give it an MInputLink), so the Controls screen lists only the inventory's buttons."));
            else checks.Add(ControlBindingsCheck.Pass("Character section", player.gameObject.name + " (" + (player.actions != null ? player.actions.name : "no asset") + ")"));

            // Icons for every control a player can pick, in each pad brand.
            InventoryUITheme theme = InventoryThemeScope.CurrentTheme != null ? InventoryThemeScope.CurrentTheme
                : AssetDatabase.LoadAssetAtPath<InventoryUITheme>(InventoryV3QuestForgeThemeAssets.ThemePath);
            IReadOnlyList<ControlPromptSet> sets = theme != null ? theme.ControlPromptSets : null;
            var families = sets != null ? sets.Where(set => set != null).Select(set => set.gamepadFamily).ToList() : new List<ControlDeviceFamily>();
            bool brands = families.Contains(ControlDeviceFamily.XboxGamepad) && families.Contains(ControlDeviceFamily.PlayStationGamepad) &&
                          families.Contains(ControlDeviceFamily.SwitchGamepad);
            bool complete = sets != null && sets.Where(set => set != null && set.gamepadFamily != ControlDeviceFamily.Keyboard)
                .All(set => InventoryV3ControlPromptAssets.PickableGamepadControls.All(set.Contains));
            if (!brands || !complete)
                checks.Add(ControlBindingsCheck.Warning("Some controls have no prompt entry",
                        "Every pad brand (Xbox, PlayStation, Switch) should list every button a player can pick, so prompts never show a stale button.")
                    .WithFix("Rebuild the prompt sets", () => InventoryV3ControlPromptAssets.EnsureAll()));
            else
            {
                bool art = sets.Where(set => set != null && (set.gamepadFamily == ControlDeviceFamily.PlayStationGamepad || set.gamepadFamily == ControlDeviceFamily.SwitchGamepad))
                    .All(set => InventoryV3ControlPromptAssets.PickableGamepadControls.Take(12).All(control => set.GetSprite(control) != null));
                checks.Add(art ? ControlBindingsCheck.Pass("Every control has an icon", "Xbox, PlayStation, Switch, generic and keyboard sets.")
                    : ControlBindingsCheck.Info("PlayStation and Switch show button names", "Their sets list every button with its name (✕ ○ □ △, B A Y X); add icons to them to show pictures."));
            }
        }

        // ─── Helpers ─────────────────────────────────────────────────────────────────────────────────────────────

        private static bool CharacterInteracts() => Object.FindAnyObjectByType<MalbersInteractionInputBridge>(FindObjectsInactive.Include) is MalbersInteractionInputBridge bridge &&
                                                   FindPlayerInput(bridge) != null;

        private static PlayerInput FindPlayerInput(MalbersInteractionInputBridge bridge)
        {
            if (bridge != null && bridge.InputSource != null)
            {
                PlayerInput input = bridge.InputSource.GetComponentInParent<PlayerInput>(true);
                if (input == null) input = bridge.InputSource.GetComponentInChildren<PlayerInput>(true);
                if (input != null) return input;
            }
            foreach (PlayerInput candidate in Object.FindObjectsByType<PlayerInput>(FindObjectsInactive.Include))
                if (candidate.CompareTag("Player")) return candidate;
            return null;
        }

        private static InputActionBindingProvider MakeCharacter()
        {
            MalbersInteractionInputBridge bridge = Object.FindAnyObjectByType<MalbersInteractionInputBridge>(FindObjectsInactive.Include);
            PlayerInput player = FindPlayerInput(bridge);
            if (player == null || player.actions == null) return null;
            // A Malbers character lists every row it has here (in play only rows something listens to are listed).
            return MalbersCharacterBindingProvider.CreateFor(player.gameObject, true) ?? new PlayerInputBindingProvider(player);
        }

        private static bool HotbarOwnsDpadInScene()
        {
            bool without = false, with = false;
            foreach (MalbersSuperItemBridge bridge in Object.FindObjectsByType<MalbersSuperItemBridge>(FindObjectsInactive.Exclude))
            {
                if (!bridge.enabled) continue;
                if (bridge.UsesHolsters) with = true;
                else without = true;
            }
            foreach (MalbersEquipmentBridge bridge in Object.FindObjectsByType<MalbersEquipmentBridge>(FindObjectsInactive.Exclude))
                if (bridge.enabled && bridge.ManagesHolsteredWeapons) with = true;
            return without && !with;
        }

        private static void AssignV3Asset(InventoryInputRouter router)
        {
            var serialized = new SerializedObject(router);
            Undo.RecordObject(router, "Use V3's input asset");
            serialized.FindProperty("actions").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Object>(InventoryV3ControllerSetupPlanner.UiActionAssetPath);
            serialized.FindProperty("actionMapName").stringValue = "InventoryV3";
            serialized.ApplyModifiedProperties();
        }
    }
}
