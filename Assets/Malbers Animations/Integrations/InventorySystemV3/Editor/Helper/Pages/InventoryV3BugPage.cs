using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Got a Bug?: the user's setup filled in for them, what they were trying to do, a copy of the Console, and one button
    /// that copies it all, ready to paste into a post on the Malbers Discord forum.
    /// </summary>
    public sealed class InventoryV3BugPage : InventoryV3HelperPage
    {
        public const string PageId = "bug";

        private InventoryV3HelperSection setup;
        private VisualElement consoleHost;
        private Label lengthHint;
        private Button shortButton;
        private List<InventoryV3BugReport.SetupLine> lines;

        public override string Id => PageId;
        public override string Title => "Got a Bug?";
        public override string Icon => "alert";
        public override InventoryV3HelperGroup Group => InventoryV3HelperGroup.Help;

        public override IEnumerable<InventoryV3HelperCommand> Commands
        {
            get
            {
                yield return new InventoryV3HelperCommand("THINGS TO DO", "Report a bug", Title, Icon, () => Frame.Select(PageId), "bug problem error broken discord support help");
            }
        }

        protected override void BuildPage()
        {
            Content.Add(Header("Got a Bug?", "Sorry about that! Tell us what happened and we'll take a look. This page fills in your setup and copies the Console for you, then puts it all on the clipboard, ready to paste into the Malbers Discord.", out VisualElement actions));
            actions.Add(InventoryV3HelperUI.Btn("Copy report", CopyReport, InventoryV3HelperButton.Primary, tooltip: "Copies everything on this page, ready to paste into Discord.", icon: "copy"));
            actions.Add(InventoryV3HelperUI.Btn("Start over", StartOver, tooltip: "Clears your answers and the Console copy.", icon: "refresh"));

            setup = Section(FillSetup);
            Content.Add(BuildQuestions());
            consoleHost = new VisualElement { style = { flexShrink = 0 } };
            Content.Add(consoleHost);
            FillConsole();
            Content.Add(BuildPost());
        }

        public override void Refresh()
        {
            lines = null;
            setup.Rebuild();
            UpdateLength();
        }

        /// <summary>The setup list, worked out once per refresh (the report is re-measured on every keystroke).</summary>
        private List<InventoryV3BugReport.SetupLine> SetupLines() => lines ?? (lines = InventoryV3BugReport.Setup(Status));

        // ---------------------------------------------------------------------------------------------------------
        // Your setup
        // ---------------------------------------------------------------------------------------------------------

        private void FillSetup(VisualElement host)
        {
            VisualElement panel = InventoryV3HelperUI.Panel("Your setup", "filled in for you");
            panel.Add(InventoryV3HelperUI.Note("We need these to reproduce the bug. They go in the report as they are; nothing is sent anywhere."));
            foreach (InventoryV3BugReport.SetupLine line in SetupLines())
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Info, line.Label, line.Value));
            InventoryV3HelperUI.MarkFirst(panel);
            host.Add(panel);
        }

        // ---------------------------------------------------------------------------------------------------------
        // What happened
        // ---------------------------------------------------------------------------------------------------------

        private VisualElement BuildQuestions()
        {
            VisualElement panel = InventoryV3HelperUI.Panel("What happened?");
            panel.Add(InventoryV3HelperUI.Note("A sentence or two is plenty. The more exact, the faster we can find it."));

            panel.Add(InventoryV3HelperUI.Field("What were you trying to do?", Answer(InventoryV3BugReport.Answers.Trying, value => InventoryV3BugReport.Answers.Trying = value)));
            panel.Add(InventoryV3HelperUI.Hint("For example: “Equipping a sword from the hotbar while riding the horse.”"));
            panel.Add(InventoryV3HelperUI.Field("What happened instead?", Answer(InventoryV3BugReport.Answers.Happened, value => InventoryV3BugReport.Answers.Happened = value)));
            panel.Add(InventoryV3HelperUI.Hint("For example: “The sword appeared in the bag and the hotbar slot went empty.”"));

            VisualElement often = InventoryV3HelperUI.Box("hlp-field");
            often.Add(InventoryV3HelperUI.Text("How often?", "hlp-field-label"));
            VisualElement segments = InventoryV3HelperUI.Segments(InventoryV3BugReport.HowOften, InventoryV3BugReport.Answers.Often, index =>
            {
                InventoryV3BugReport.Answers.Often = index;
                UpdateLength();
            });
            segments.style.marginBottom = 0;
            often.Add(segments);
            panel.Add(often);
            return panel;
        }

        private TextField Answer(string value, Action<string> store)
        {
            var field = new TextField { multiline = true, value = value };
            field.AddToClassList("hlp-bug-answer");
            field.RegisterValueChangedCallback(change =>
            {
                store(change.newValue);
                UpdateLength();
            });
            return field;
        }

        // ---------------------------------------------------------------------------------------------------------
        // Console
        // ---------------------------------------------------------------------------------------------------------

        private void FillConsole()
        {
            consoleHost.Clear();
            VisualElement panel = InventoryV3HelperUI.Panel("Console", out Label meta);
            panel.Add(InventoryV3HelperUI.Note("Errors and warnings show us exactly where things went wrong. Make the bug happen, then press Copy console."));

            var bar = InventoryV3HelperUI.Box("hlp-bug-bar");
            bar.Add(InventoryV3HelperUI.Btn("Copy console", CopyConsole, InventoryV3HelperButton.Primary,
                tooltip: "Copies the Console's errors and warnings into this report (and onto the clipboard).", icon: "copy"));
            var logs = new Toggle("Include normal logs") { value = InventoryV3BugReport.Answers.IncludeLogs, tooltip = "Also copy Debug.Log messages. Usually only errors and warnings are needed." };
            logs.AddToClassList("hlp-bug-toggle");
            logs.RegisterValueChangedCallback(change => InventoryV3BugReport.Answers.IncludeLogs = change.newValue);
            bar.Add(logs);
            bar.Add(InventoryV3HelperUI.Box("hlp-grow"));
            bar.Add(InventoryV3HelperUI.Btn("Open Console", () => EditorApplication.ExecuteMenuItem("Window/General/Console"), InventoryV3HelperButton.Link));
            panel.Add(bar);

            string copied = InventoryV3BugReport.Answers.Console;
            if (string.IsNullOrEmpty(copied))
            {
                meta.text = "not copied yet";
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Info, "Nothing copied yet", "The report says the Console wasn't copied."));
            }
            else
            {
                meta.text = InventoryV3BugReport.Answers.ConsoleSummary;
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, "Console copied into the report", InventoryV3BugReport.Answers.ConsoleSummary, null,
                    InventoryV3HelperUI.Btn("Remove", () =>
                    {
                        InventoryV3BugReport.Answers.Console = InventoryV3BugReport.Answers.ConsoleSummary = string.Empty;
                        FillConsole();
                        UpdateLength();
                    }, InventoryV3HelperButton.Link)));
                var preview = new TextField { multiline = true, value = copied, isReadOnly = true };
                preview.AddToClassList("hlp-bug-console");
                panel.Add(preview);
            }
            InventoryV3HelperUI.MarkFirst(panel);
            consoleHost.Add(panel);
        }

        private void CopyConsole()
        {
            InventoryV3BugReport.ConsoleCopy copy = InventoryV3BugReport.CopyConsole(InventoryV3BugReport.Answers.IncludeLogs);
            InventoryV3BugReport.Answers.Console = string.IsNullOrEmpty(copy.Text) ? "(The Console was empty.)" : copy.Text;
            InventoryV3BugReport.Answers.ConsoleSummary = copy.Summary;
            EditorGUIUtility.systemCopyBuffer = InventoryV3BugReport.Answers.Console;
            FillConsole();
            UpdateLength();
            Notify("Console copied");
        }

        // ---------------------------------------------------------------------------------------------------------
        // Post it
        // ---------------------------------------------------------------------------------------------------------

        private VisualElement BuildPost()
        {
            VisualElement panel = InventoryV3HelperUI.Panel("Post it on the Malbers Discord", out Label meta);
            meta.text = "Discord forum";
            panel.Add(InventoryV3HelperUI.Step("1. Copy your report", "Your answers, your setup and the Console, formatted for Discord.", "Copy report", CopyReport, true));
            panel.Add(InventoryV3HelperUI.Step("2. Open the Malbers Discord", "Join the server first if you haven't yet.", "Open Discord", () => Application.OpenURL(InventoryV3BugReport.DiscordInvite), false));
            panel.Add(InventoryV3HelperUI.Step("3. Go to the Inventory V3 forum and press New Post",
                "Start the title with [Inventory V3] and say what broke in a few words.", "Copy title",
                () => { EditorGUIUtility.systemCopyBuffer = InventoryV3BugReport.Title(); Notify("Title copied"); }, false));
            panel.Add(InventoryV3HelperUI.Step("4. Paste the report (Ctrl+V) and post it",
                "Add a screenshot or a short video if you can: it helps us find the bug much faster.", null, null, false));
            InventoryV3HelperUI.MarkFirst(panel, "hlp-step", "hlp-step--first");

            lengthHint = InventoryV3HelperUI.Text(string.Empty, "hlp-panel-note");
            lengthHint.style.marginTop = 8;
            panel.Add(lengthHint);
            var bar = InventoryV3HelperUI.Box("hlp-bug-bar");
            bar.Add(InventoryV3HelperUI.Btn("Save as file…", SaveReport, tooltip: "Saves the full report as a .txt file you can attach to the post.", icon: "save"));
            shortButton = InventoryV3HelperUI.Btn("Copy without console", CopyShortReport, InventoryV3HelperButton.Link,
                tooltip: "Copies the report without the Console, for when the file is attached.");
            bar.Add(shortButton);
            panel.Add(bar);
            UpdateLength();
            return panel;
        }

        private void UpdateLength()
        {
            if (lengthHint == null) return;
            int length = InventoryV3BugReport.Compose(SetupLines()).Length;
            bool tooLong = length > InventoryV3BugReport.DiscordLimit;
            lengthHint.text = tooLong
                ? $"The report is {length:N0} characters, more than one Discord message holds ({InventoryV3BugReport.DiscordLimit:N0}). Save it as a file and attach it to your post, then paste the short version with Copy without console."
                : $"The report is {length:N0} of the {InventoryV3BugReport.DiscordLimit:N0} characters a Discord message holds.";
            lengthHint.EnableInClassList("hlp-bug-warn", tooLong);
            shortButton.style.display = tooLong ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private bool ReadyToCopy()
        {
            if (!string.IsNullOrWhiteSpace(InventoryV3BugReport.Answers.Trying)) return true;
            return EditorUtility.DisplayDialog("Got a Bug?", "You haven't said what you were trying to do. It's the most useful part of the report.\n\nCopy it anyway?", "Copy anyway", "Go back");
        }

        private void CopyReport()
        {
            if (!ReadyToCopy()) return;
            string report = InventoryV3BugReport.Compose(SetupLines());
            EditorGUIUtility.systemCopyBuffer = report;
            Notify(report.Length > InventoryV3BugReport.DiscordLimit ? "Copied — too long for one message, see below" : "Report copied — paste it into Discord");
        }

        private void CopyShortReport()
        {
            if (!ReadyToCopy()) return;
            EditorGUIUtility.systemCopyBuffer = InventoryV3BugReport.Compose(SetupLines(), withConsole: false) + "\n\n**Console:** in the attached file";
            Notify("Copied without the Console");
        }

        private void SaveReport()
        {
            string folder = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string path = EditorUtility.SaveFilePanel("Save bug report", folder, $"InventoryV3 bug report {DateTime.Now:yyyy-MM-dd HHmm}", "txt");
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                File.WriteAllText(path, InventoryV3BugReport.Compose(SetupLines()));
                EditorUtility.RevealInFinder(path);
            }
            catch (Exception exception)
            {
                EditorUtility.DisplayDialog("Got a Bug?", "Couldn't save the report: " + exception.Message, "OK");
            }
        }

        private void StartOver()
        {
            if (!EditorUtility.DisplayDialog("Got a Bug?", "Clear your answers and the Console copy?", "Clear", "Cancel")) return;
            InventoryV3BugReport.Answers.Clear();
            Content.Clear();
            BuildPage();
            Refresh();
        }

        private static void Notify(string message)
        {
            EditorWindow window = EditorWindow.focusedWindow;
            if (window != null) window.ShowNotification(new GUIContent(message), 1.5);
        }
    }
}
