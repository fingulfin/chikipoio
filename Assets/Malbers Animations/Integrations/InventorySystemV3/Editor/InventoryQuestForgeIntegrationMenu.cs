using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    public static class InventoryQuestForgeIntegrationMenu
    {
        private const string Symbol = "MALBERS_QUESTFORGE";

        public static bool IsInstalled => AssetDatabase.FindAssets("QuestRewardBase t:MonoScript").Length > 0;

        public static bool IsEnabled
        {
            get
            {
                NamedBuildTarget target = NamedBuildTarget.FromBuildTargetGroup(EditorUserBuildSettings.selectedBuildTargetGroup);
                return PlayerSettings.GetScriptingDefineSymbols(target)
                    .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Contains(Symbol);
            }
        }

        [MenuItem("Tools/Malbers Animations/Inventory V3/Integrations/Enable QuestForge")]
        public static void Enable()
        {
            if (!IsInstalled)
            {
                Debug.LogError("[Inventory V3] QuestForge was not found; the integration symbol was not enabled.");
                return;
            }
            int changedTargets = SetForAllTargets(true);
            Debug.Log($"[Inventory V3] QuestForge integration enabled across build targets ({changedTargets} target group(s) changed).");
        }

        [MenuItem("Tools/Malbers Animations/Inventory V3/Integrations/Disable QuestForge")]
        public static void Disable()
        {
            int changedTargets = SetForAllTargets(false);
            Debug.Log($"[Inventory V3] QuestForge integration disabled across build targets ({changedTargets} target group(s) changed).");
        }

        public static bool ConfirmAndEnable()
        {
            if (!IsInstalled)
            {
                EditorUtility.DisplayDialog("QuestForge not detected",
                    "Install or restore QuestForge before enabling MALBERS_QUESTFORGE. Inventory V3 remains fully compilable with the optional integration disabled.", "OK");
                return false;
            }
            if (IsEnabled) return true;
            if (!EditorUtility.DisplayDialog("Enable Inventory V3 + QuestForge?",
                    "This adds MALBERS_QUESTFORGE to every valid installed build target and triggers a Unity script recompile.", "Enable and Recompile", "Cancel")) return false;
            Enable();
            return true;
        }

        public static bool ConfirmAndDisable()
        {
            if (!IsEnabled) return true;
            if (!EditorUtility.DisplayDialog("Disable Inventory V3 + QuestForge?",
                    "This removes MALBERS_QUESTFORGE from every valid installed build target and triggers a Unity script recompile. Inventory V3's dependency-free fallbacks remain available.", "Disable and Recompile", "Cancel")) return false;
            Disable();
            return true;
        }

        private static int SetForAllTargets(bool enabled)
        {
            int changedTargets = 0;
            foreach (BuildTargetGroup group in Enum.GetValues(typeof(BuildTargetGroup)))
            {
                if (group == BuildTargetGroup.Unknown || IsObsolete(group)) continue;

                NamedBuildTarget target;
                try { target = NamedBuildTarget.FromBuildTargetGroup(group); }
                catch { continue; }

                string current;
                try { current = PlayerSettings.GetScriptingDefineSymbols(target); }
                catch { continue; }

                string[] values = current.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                bool hasSymbol = values.Contains(Symbol);
                if (hasSymbol == enabled) continue;

                string updated = enabled
                    ? string.Join(";", values.Append(Symbol))
                    : string.Join(";", values.Where(value => value != Symbol));
                try
                {
                    PlayerSettings.SetScriptingDefineSymbols(target, updated);
                    changedTargets++;
                }
                catch
                {
                    // Platform support for this target group is not installed.
                }
            }

            return changedTargets;
        }

        private static bool IsObsolete(BuildTargetGroup group)
        {
            var field = typeof(BuildTargetGroup).GetField(group.ToString());
            return field != null && field.IsDefined(typeof(ObsoleteAttribute), false);
        }
    }
}
