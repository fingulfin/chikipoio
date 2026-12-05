#if MALBERS_QUESTFORGE
using System.Collections.Generic;
using MalbersAnimations.Controls;
using MalbersAnimations.Controls.EditorTools;
using MalbersAnimations.QuestForge;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Integrations.QuestForge
{
    /// <summary>
    /// QuestForge's rows in the shared controls report, through Inventory V3's link (CONTROL_REBINDING_PLAN R8). In edit
    /// mode it reads a hidden copy of QuestForge's router and changes nothing.
    /// </summary>
    [InitializeOnLoad]
    public sealed class QuestForgeControlsReportSource : IControlBindingsReportSource
    {
        private GameObject owner;
        private QuestForgeBindingLink link;

        static QuestForgeControlsReportSource() => ControlBindingsReport.AddSource(new QuestForgeControlsReportSource());

        // Newer QuestForge versions report their own commands; this is for older ones.
        private static readonly bool NativeQuestForge = typeof(QuestForgeInputRouter).GetProperty("BindingProvider") != null;

        public void BeginEditTime(List<IControlBindingProvider> providers)
        {
            if (NativeQuestForge || Object.FindAnyObjectByType<QuestForgeInputRouter>(FindObjectsInactive.Include) == null) return;
            owner = new GameObject("Controls report QuestForge router") { hideFlags = HideFlags.HideAndDontSave };
            var router = owner.AddComponent<QuestForgeInputRouter>();
            // Defaults only: never read, import or write anyone's saved rebinds.
            var serialized = new SerializedObject(router);
            SerializedProperty persist = serialized.FindProperty("persistBindingOverrides");
            if (persist != null)
            {
                persist.boolValue = false;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            router.EnsureInitialized();
            link = QuestForgeBindingLink.Create(router, false);
            if (link != null) providers.Add(link);
        }

        public void EndEditTime()
        {
            link?.Dispose();
            link = null;
            if (owner != null) Object.DestroyImmediate(owner);
            owner = null;
        }

        public void AddChecks(List<ControlBindingsCheck> checks, bool playing)
        {
            if (!NativeQuestForge && Object.FindAnyObjectByType<QuestForgeInputRouter>(FindObjectsInactive.Include) != null)
                checks.Add(ControlBindingsCheck.Pass("QuestForge's buttons are listed", "Its journal and map commands, and its rows on the character, under QuestForge."));
        }
    }
}
#endif
