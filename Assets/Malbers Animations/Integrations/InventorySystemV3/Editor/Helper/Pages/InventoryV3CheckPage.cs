using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine.UIElements;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// V3 Check: is the project ready for Inventory V3? Project settings it needs, that it stands alone (nothing uses
    /// Inventory V2), and the optional QuestForge integration.
    /// </summary>
    public sealed class InventoryV3CheckPage : InventoryV3HelperPage
    {
        public const string PageId = "v3-check";

        private InventoryV3HelperSection body;
        private List<InventoryV3IndependenceCheck.Finding> findings;

        public override string Id => PageId;
        public override string Title => "V3 Check";
        public override string Icon => "check";
        public override InventoryV3HelperGroup Group => InventoryV3HelperGroup.CheckAndTest;

        protected override void BuildPage()
        {
            Content.Add(Header("V3 Check", "What Inventory V3 needs from the project, and proof it doesn't lean on Inventory V2 or anything else it doesn't ship with.", out VisualElement actions));
            actions.Add(InventoryV3HelperUI.Btn("Refresh", () => Frame.RefreshNow(), icon: "refresh"));
            body = Section(FillBody);
        }

        public override void Refresh() => body.Rebuild();

        public override void UpdateBadge(InventoryV3SceneReport status)
        {
            Badge = InventoryV3Requirements.Check().Count(value => !value.Met);
            BadgeIsError = false;
        }

        private void FillBody(VisualElement host)
        {
            VisualElement setup = InventoryV3HelperUI.Panel("Project settings", out Label setupMeta);
            List<InventoryV3Requirement> requirements = InventoryV3Requirements.Check();
            setupMeta.text = requirements.All(value => value.Met) ? "All set" : $"{requirements.Count(value => !value.Met)} to fix";
            foreach (InventoryV3Requirement requirement in requirements)
            {
                InventoryV3Requirement captured = requirement;
                setup.Add(captured.Met
                    ? InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, captured.Name, "Ready.")
                    : InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Warn, captured.Name, captured.Detail, null,
                        InventoryV3HelperUI.Btn(captured.FixLabel, () => { captured.Fix(); Frame.RefreshNow(); }, InventoryV3HelperButton.Primary)));
            }
            InventoryV3HelperUI.MarkFirst(setup);
            host.Add(setup);

            VisualElement alone = InventoryV3HelperUI.Panel("Stands alone", out Label aloneMeta);
            if (findings == null)
            {
                aloneMeta.text = "Not checked yet";
                alone.Add(InventoryV3HelperUI.Note("Scans every V3 script, scene, prefab and asset for references outside V3 and the modules it ships with (Animal Controller, Control Prompts). Takes a few seconds."));
            }
            else if (findings.Count == 0)
            {
                aloneMeta.text = "Passed";
                alone.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, "Nothing depends on Inventory V2 or other outside content",
                    "V3 works in a project that has only Animal Controller, the Input System and TextMesh Pro."));
            }
            else
            {
                aloneMeta.text = $"{findings.Count} found";
                foreach (InventoryV3IndependenceCheck.Finding finding in findings.Take(30))
                    alone.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Error, ObjectNames.NicifyVariableName(finding.Problem.ToString()),
                        $"{finding.Source} → {finding.Dependency}"));
                if (findings.Count > 30) alone.Add(InventoryV3HelperUI.Note($"…and {findings.Count - 30} more (the full list is in the Console after checking)."));
            }
            alone.Add(InventoryV3HelperUI.Btn(findings == null ? "Check now" : "Check again", () =>
            {
                findings = InventoryV3IndependenceCheck.Run();
                if (findings.Count > 0) InventoryV3IndependenceCheck.RunAndLog();
                body.Rebuild();
            }, findings == null ? InventoryV3HelperButton.Primary : InventoryV3HelperButton.Secondary, icon: "search"));
            InventoryV3HelperUI.MarkFirst(alone);
            host.Add(alone);

            VisualElement quests = InventoryV3HelperUI.Panel("QuestForge (optional)", out Label questMeta);
            bool installed = InventoryQuestForgeIntegrationMenu.IsInstalled;
            bool enabled = InventoryQuestForgeIntegrationMenu.IsEnabled;
            questMeta.text = !installed ? "Not installed" : enabled ? "On" : "Off";
            if (!installed && !enabled)
                quests.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Info, "QuestForge isn't in this project",
                    "Nothing to do: V3 works without it. Install QuestForge for quest rewards, turn-ins and item objectives."));
            else if (!installed)
                quests.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Error, "The integration is on but QuestForge is missing",
                    "The project won't compile like this.", null,
                    InventoryV3HelperUI.Btn("Repair", () => { InventoryQuestForgeDefineGuard.Repair(true); Frame.RefreshNow(); }, InventoryV3HelperButton.Primary)));
            else if (!enabled)
                quests.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Info, "QuestForge is installed; the integration is off",
                    "Turn it on for quest rewards, turn-ins, Has Items / Has Currency / Is Equipped objectives and shared saves.", null,
                    InventoryV3HelperUI.Btn("Turn on", () => { InventoryQuestForgeIntegrationMenu.ConfirmAndEnable(); Frame.RefreshNow(); }, InventoryV3HelperButton.Primary)));
            else
                quests.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, "QuestForge integration is on",
                    "Add Inventory V3 objectives from a quest's ⋮ menu. Quest rewards and deliveries are on Create > Settings & Catalogs.", null,
                    InventoryV3HelperUI.Btn("Turn off", () => { InventoryQuestForgeIntegrationMenu.ConfirmAndDisable(); Frame.RefreshNow(); }, InventoryV3HelperButton.Link)));
            InventoryV3HelperUI.MarkFirst(quests);
            host.Add(quests);
        }
    }
}
