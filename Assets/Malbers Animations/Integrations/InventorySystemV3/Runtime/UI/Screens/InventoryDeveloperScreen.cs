using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Production UI (v2) developer save and load panel (feature 11), demo only: the world snapshot's sections with their
    /// counts (from the last save or load, or a preview of what a save would write), an Encrypt toggle when a key
    /// provider is set, the status line, and Save world and Load world.
    /// </summary>
    [InventoryDescription("Demo panel: save, load, encryption and theme cycling")]
    [DisallowMultipleComponent]
    public sealed class InventoryDeveloperScreen : InventoryFeatureScreen
    {
        public const int DeveloperFeatureIndex = 11;

        [SerializeField] private RectTransform panel;
        [SerializeField] private TMP_Text fileName;
        [SerializeField] private InventoryKitFacts sections;
        [SerializeField] private InventoryKitButton encrypt;
        [SerializeField] private TMP_Text status;
        [SerializeField] private InventoryKitButton save;
        [SerializeField] private InventoryKitButton load;
        [SerializeField] private InventoryPromptBar prompts;
        [SerializeField] private InventoryKitButton themeButton;
        [Tooltip("Themes the demo's Theme button cycles through. The first is the one the UI ships with.")]
        [InventoryShowIf(nameof(themeButton))]
        [SerializeField] private List<InventoryUITheme> demoThemes = new List<InventoryUITheme>();

        public override int FeatureIndex => DeveloperFeatureIndex;
        public override GameObject FocusRoot => panel != null ? panel.gameObject : gameObject;
        public override Selectable FirstSelectable => save != null ? save.button : null;
        public InventoryKitFacts Sections => sections;
        public string Status => status != null ? status.text : string.Empty;
        /// <summary>The counts shown, by section label.</summary>
        public IReadOnlyList<KeyValuePair<string, string>> Counts { get; private set; } = Array.Empty<KeyValuePair<string, string>>();

        private InventoryPersistenceCoordinator Coordinator => features != null ? features.GetComponent<InventoryPersistenceCoordinator>() : null;

        protected override void Awake()
        {
            base.Awake();
            if (save != null) save.button.onClick.AddListener(() => Save());
            if (load != null) load.button.onClick.AddListener(() => Load());
            if (encrypt != null) encrypt.button.onClick.AddListener(ToggleEncryption);
            if (themeButton != null) themeButton.button.onClick.AddListener(() => CycleTheme());
        }

        public IReadOnlyList<InventoryUITheme> DemoThemes => demoThemes;

        /// <summary>Switches the whole UI to the next demo theme, live. Returns the theme now in use.</summary>
        public InventoryUITheme CycleTheme()
        {
            InventoryThemeScope scope = GetComponentInParent<InventoryThemeScope>(true);
            List<InventoryUITheme> choices = demoThemes.Where(value => value != null).ToList();
            if (scope == null || choices.Count == 0) return scope != null ? scope.Theme : null;
            int index = choices.IndexOf(scope.Theme);
            scope.SetTheme(choices[(index + 1) % choices.Count]);
            Refresh();
            return scope.Theme;
        }

        private static string ShortName(InventoryUITheme value)
        {
            if (value == null) return "—";
            string name = value.name;
            if (name.StartsWith("InventoryV3")) name = name.Substring("InventoryV3".Length).TrimStart(' ');
            if (name.EndsWith("Theme")) name = name.Substring(0, name.Length - "Theme".Length).TrimEnd(' ');
            return name.Length > 0 ? name : value.name;
        }

        public override void Show()
        {
            base.Show();
            if (prompts != null)
            {
                prompts.Configure(theme, input);
                prompts.SetEntries(Prompts());
            }
            Refresh();
        }

        public bool Save()
        {
            InventoryPersistenceCoordinator coordinator = Coordinator;
            bool saved;
            string message;
            if (coordinator != null)
            {
                InventoryPersistenceResult result = coordinator.Save();
                saved = result.Succeeded;
                message = result.Message;
            }
            else
            {
                saved = features != null && features.SaveAll();
                message = features != null ? features.SavePath : string.Empty;
            }
            SetStatus(saved
                ? InventoryLocalization.Format("inventory-v3.developer.saved", "Saved at {0:HH:mm:ss}", DateTime.Now)
                : InventoryLocalization.Format("inventory-v3.developer.save-failed", "Save failed · {0}", message), saved);
            Refresh();
            return saved;
        }

        public bool Load()
        {
            InventoryPersistenceCoordinator coordinator = Coordinator;
            bool loaded;
            string message;
            if (coordinator != null)
            {
                InventoryPersistenceResult result = coordinator.Load();
                loaded = result.Succeeded;
                message = result.Message;
            }
            else
            {
                loaded = features != null && features.LoadAll();
                message = string.Empty;
            }
            SetStatus(loaded
                ? InventoryLocalization.Format("inventory-v3.developer.loaded", "Loaded at {0:HH:mm:ss}", DateTime.Now)
                : InventoryLocalization.Format("inventory-v3.developer.load-failed", "Load failed · {0}", message), loaded);
            Refresh();
            return loaded;
        }

        private void ToggleEncryption()
        {
            InventoryPersistenceCoordinator coordinator = Coordinator;
            if (coordinator == null || !coordinator.CanEncrypt) return;
            coordinator.SetProtection(coordinator.Protection == InventorySaveProtection.None
                ? InventorySaveProtection.AuthenticatedPassphrase
                : InventorySaveProtection.None);
            Refresh();
        }

        private void SetStatus(string text, bool ok)
        {
            if (status == null) return;
            status.text = text;
            InventoryUIKit.SetColor(status, ok ? P.Gain(theme) : P.Loss(theme));
        }

        public override void Refresh()
        {
            InventoryPersistenceCoordinator coordinator = Coordinator;
            if (fileName != null)
                fileName.text = InventoryLocalization.Format("inventory-v3.developer.file", "World snapshot · {0}",
                    coordinator != null ? coordinator.SaveFileName : "inventory-v3 feature save");
            InventoryWorldSnapshot snapshot = coordinator != null ? coordinator.LastSnapshot ?? coordinator.PreviewSnapshot() : null;
            Counts = Describe(snapshot, features != null ? features.GetComponent<InventoryInputRouter>() : null);
            if (sections != null)
            {
                sections.Begin();
                foreach (KeyValuePair<string, string> pair in Counts) sections.Add(pair.Key, pair.Value);
                if (Counts.Count == 0) sections.Add(InventoryLocalization.Get("inventory-v3.developer.no-coordinator", "No world coordinator"), "—");
                sections.End();
            }
            if (encrypt != null)
            {
                bool can = coordinator != null && coordinator.CanEncrypt;
                bool on = coordinator != null && coordinator.Protection == InventorySaveProtection.AuthenticatedPassphrase;
                encrypt.Interactable = can;
                encrypt.SetLabel(!can
                    ? InventoryLocalization.Get("inventory-v3.developer.encrypt-unavailable", "Encrypt · needs a key provider")
                    : on ? InventoryLocalization.Get("inventory-v3.developer.encrypt-on", "Encrypt · on")
                         : InventoryLocalization.Get("inventory-v3.developer.encrypt-off", "Encrypt · off"));
                if (encrypt.icon != null)
                {
                    encrypt.icon.sprite = InventoryUIKit.Diamond(theme, on ? InventoryThemeShape.DiamondCheck : InventoryThemeShape.DiamondOutline);
                    InventoryUIKit.SetColor(encrypt.icon, on ? P.Accent(theme) : P.Muted(theme));
                }
            }
            if (load != null) load.Interactable = coordinator == null || coordinator.SaveExists;
            if (themeButton != null)
            {
                themeButton.gameObject.SetActive(demoThemes.Count(value => value != null) > 1);
                InventoryThemeScope scope = GetComponentInParent<InventoryThemeScope>(true);
                themeButton.SetLabel(InventoryLocalization.Format("inventory-v3.developer.theme", "Theme · {0}", ShortName(scope != null ? scope.Theme : theme)));
            }
        }

        /// <summary>The snapshot's sections as label and count text.</summary>
        public static IReadOnlyList<KeyValuePair<string, string>> Describe(InventoryWorldSnapshot snapshot, InventoryInputRouter router)
        {
            var list = new List<KeyValuePair<string, string>>();
            if (snapshot == null) return list;
            int stacks = snapshot.player?.slots?.Count ?? 0;
            int equipped = snapshot.loadout?.equipment?.Count(slot => slot != null && !string.IsNullOrEmpty(slot.itemId)) ?? 0;
            int hotbar = snapshot.loadout?.hotbar?.Count(slot => slot != null && !string.IsNullOrEmpty(slot.itemId)) ?? 0;
            int balances = snapshot.accounts?.Sum(account => account?.balances?.Count ?? 0) ?? 0;
            int stations = snapshot.workbench?.stations?.Count ?? 0;
            int pinned = snapshot.workbench?.pinnedRecipeIds?.Count ?? 0;
            bool bindings = !string.IsNullOrEmpty(snapshot.inputBindingOverrides) && snapshot.inputBindingOverrides.Contains("\"path\"");
            list.Add(Pair("player", "Player", $"{stacks} stacks"));
            list.Add(Pair("loadout", "Loadout and hotbar", $"{equipped} equipped · {hotbar} on the hotbar"));
            list.Add(Pair("containers", "Chests and loot bags", $"{snapshot.chests?.Count ?? 0} chests · {snapshot.lootBags?.Count ?? 0} bags"));
            list.Add(Pair("commerce", "Wallet and vendors", $"{balances} balances · {snapshot.vendors?.Count ?? 0} vendors"));
            list.Add(Pair("workbench", "Workbench", $"{snapshot.learnedRecipeIds?.Count ?? 0} recipes · {pinned} pinned · {stations} stations"));
            list.Add(Pair("first-time", "First-time items and bindings",
                $"{snapshot.acquiredItemIds?.Count ?? 0} seen · {(bindings ? "bindings changed" : "default bindings")}"));
            return list;
        }

        private static KeyValuePair<string, string> Pair(string key, string label, string value) =>
            new KeyValuePair<string, string>(InventoryLocalization.Get("inventory-v3.developer.section-" + key, label), value);

        protected override IEnumerable<InventoryPromptEntry> Prompts()
        {
            yield return new InventoryPromptEntry("select", InventoryLocalization.Get("inventory-v3.prompt.select", "Select"), "Enter", "A",
                InventoryPromptGlyphStyle.FaceSouth).WithCommands(InventoryInputCommand.Submit);
            yield return new InventoryPromptEntry("close", InventoryLocalization.Get("inventory-v3.prompt.close", "Close"), "Esc", "B",
                InventoryPromptGlyphStyle.FaceEast).WithCommands(InventoryInputCommand.Cancel);
        }

        public static InventoryDeveloperScreen Build(RectTransform layer, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Developer", layer);
            InventoryUIKit.Stretch(root);
            var screen = root.gameObject.AddComponent<InventoryDeveloperScreen>();
            screen.panel = InventoryUIKit.Rect("Panel", root);
            InventoryUIKit.Anchor(screen.panel, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-800f, -380f), new Vector2(-120f, 380f));
            InventoryUIKit.Panel(screen.panel.gameObject, P.WithAlpha(P.Ink(theme), 0.97f), theme, true);
            InventoryUIKit.Id(screen.panel, "developer.panel");
            RectTransform rule = InventoryUIKit.Rect("Top Rule", screen.panel);
            InventoryUIKit.Anchor(rule, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -4f), Vector2.zero);
            InventoryUIKit.Img(rule.gameObject, P.Info(theme));

            TMP_Text title = InventoryUIKit.Label(screen.panel, "Title", "inventory-v3.developer.title", "Save and load", 34f, P.Info(theme), theme,
                TextAlignmentOptions.BottomLeft, true);
            title.fontStyle = FontStyles.Bold | FontStyles.Italic;
            InventoryUIKit.Anchor(title.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(32f, -74f), new Vector2(-32f, -20f));
            screen.fileName = InventoryUIKit.Truncate(InventoryUIKit.Text(screen.panel, "File", 18f, P.Muted(theme), theme, TextAlignmentOptions.TopLeft));
            InventoryUIKit.Anchor(screen.fileName.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(32f, -104f), new Vector2(-32f, -76f));
            InventoryUIKit.Rule(screen.panel, theme, new Vector2(0f, 1f), Vector2.one, new Vector2(32f, -117f), new Vector2(-32f, -116f));

            RectTransform factsArea = InventoryUIKit.Rect("Sections", screen.panel);
            InventoryUIKit.Anchor(factsArea, new Vector2(0f, 1f), Vector2.one, new Vector2(32f, -420f), new Vector2(-32f, -130f));
            screen.sections = InventoryUIKit.Facts(factsArea, theme, 46f, 19f);
            RectTransform factsRect = (RectTransform)screen.sections.transform;
            factsRect.anchorMin = new Vector2(0f, 1f);
            factsRect.anchorMax = Vector2.one;
            factsRect.pivot = new Vector2(0.5f, 1f);
            factsRect.anchoredPosition = Vector2.zero;
            factsRect.sizeDelta = Vector2.zero;

            screen.encrypt = InventoryUIKit.Button(screen.panel, "Encrypt", null, "Encrypt", InventoryKitButtonRole.Secondary, theme, -1f, 52f,
                "developer.encrypt", 18f, InventoryUIKit.Diamond(theme, InventoryThemeShape.DiamondOutline));
            InventoryUIKit.Anchor((RectTransform)screen.encrypt.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(32f, 196f), new Vector2(-32f, 248f));
            screen.status = InventoryUIKit.Truncate(InventoryUIKit.Text(screen.panel, "Status", 19f, P.Muted(theme), theme, TextAlignmentOptions.MidlineLeft));
            InventoryUIKit.Anchor(screen.status.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(32f, 150f), new Vector2(-32f, 188f));
            screen.status.text = InventoryLocalization.Get("inventory-v3.developer.idle", "Not saved in this session");

            RectTransform footer = InventoryUIKit.Rect("Footer", screen.panel);
            InventoryUIKit.Anchor(footer, Vector2.zero, new Vector2(1f, 0f), new Vector2(32f, 82f), new Vector2(-32f, 140f));
            HorizontalLayoutGroup row = InventoryUIKit.Row(footer.gameObject, 10f);
            row.childControlWidth = true;
            row.childForceExpandWidth = true;
            screen.save = InventoryUIKit.Button(footer, "Save", "inventory-v3.developer.save", "Save world", InventoryKitButtonRole.Primary, theme, -1f, 56f,
                "developer.save", 19f);
            screen.load = InventoryUIKit.Button(footer, "Load", "inventory-v3.developer.load", "Load world", InventoryKitButtonRole.Secondary, theme, -1f, 56f,
                "developer.load", 19f);
            screen.save.GetComponent<LayoutElement>().flexibleWidth = 1f;
            screen.load.GetComponent<LayoutElement>().flexibleWidth = 1f;
            screen.save.button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = screen.load.button, selectOnUp = screen.encrypt.button };
            screen.load.button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = screen.save.button, selectOnUp = screen.encrypt.button };
            screen.themeButton = InventoryUIKit.Button(screen.panel, "Theme", null, "Theme", InventoryKitButtonRole.Secondary, theme, -1f, 52f,
                "developer.theme", 18f, InventoryUIKit.Diamond(theme, InventoryThemeShape.DiamondFilled));
            InventoryUIKit.Anchor((RectTransform)screen.themeButton.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(32f, 262f), new Vector2(-32f, 314f));
            screen.themeButton.button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = screen.encrypt.button };
            screen.encrypt.button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = screen.save.button, selectOnUp = screen.themeButton.button };

            RectTransform promptRoot = InventoryUIKit.Rect("Prompt Bar", screen.panel);
            InventoryUIKit.Place(promptRoot, Vector2.zero, Vector2.zero, new Vector2(32f, 22f), new Vector2(560f, 40f));
            promptRoot.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            screen.prompts = promptRoot.gameObject.AddComponent<InventoryPromptBar>();
            screen.prompts.Configure(theme, null);

            root.gameObject.SetActive(false);
            return screen;
        }

#if UNITY_EDITOR
        /// <summary>Editor setup: the themes the demo's Theme button offers.</summary>
        public void EditorSetDemoThemes(IEnumerable<InventoryUITheme> values)
        {
            demoThemes = values != null ? values.Where(value => value != null).Distinct().ToList() : new List<InventoryUITheme>();
        }
#endif
    }
}
