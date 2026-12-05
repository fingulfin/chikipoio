using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    public enum InventoryV3HelperGroup { Home, Build, LookAndControls, CheckAndTest, Ship, Help }

    /// <summary>
    /// One Helper page. The frame builds it the first time it's shown (<see cref="BuildPage"/>) and calls
    /// <see cref="Refresh"/> after changes, so a page updates in place and keeps its scroll position.
    /// </summary>
    public abstract class InventoryV3HelperPage
    {
        public abstract string Id { get; }
        public abstract string Title { get; }
        public abstract string Icon { get; }
        public abstract InventoryV3HelperGroup Group { get; }
        public int Badge { get; protected set; }
        public bool BadgeIsError { get; protected set; }
        public InventoryV3HelperFrame Frame { get; private set; }
        public ScrollView Root { get; private set; }
        protected VisualElement Content => Root.contentContainer;
        protected InventoryV3SceneReport Status => Frame.Status;

        /// <summary>
        /// Links the page to its window before it is built. The search bar lists every page's commands straight away, so a
        /// command from a page that hasn't been opened yet must still find the window.
        /// </summary>
        internal void Attach(InventoryV3HelperFrame frame) => Frame = frame;

        public VisualElement Build(InventoryV3HelperFrame frame)
        {
            Frame = frame;
            Root = new ScrollView(ScrollViewMode.Vertical);
            Root.AddToClassList("hlp-page");
            BuildPage();
            return Root;
        }

        /// <summary>Builds the page's fixed parts once.</summary>
        protected abstract void BuildPage();

        /// <summary>Updates the page after the scene or project changed.</summary>
        public abstract void Refresh();

        /// <summary>Recomputes <see cref="Badge"/> from the shared status (cheap; runs for every page, built or not).</summary>
        public virtual void UpdateBadge(InventoryV3SceneReport status) { }

        public virtual void PlayModeTick() { }

        /// <summary>Esc: close whatever is open on the page. Return true when something closed.</summary>
        public virtual bool HandleEscape() => false;

        /// <summary>Opens the page with an argument (a content kind, a scenario, an object...).</summary>
        public virtual void Open(object argument) { }

        /// <summary>What Find anything can jump to on this page.</summary>
        public virtual IEnumerable<InventoryV3HelperCommand> Commands => Enumerable.Empty<InventoryV3HelperCommand>();

        protected VisualElement Header(string title, string lede, out VisualElement actions) =>
            InventoryV3HelperUI.PageHeader(InventoryV3HelperFrame.GroupLabel(Group), title, lede, out _, out _, out actions);

        protected VisualElement Header(string title, string lede, out Label titleLabel, out Label ledeLabel, out VisualElement actions) =>
            InventoryV3HelperUI.PageHeader(InventoryV3HelperFrame.GroupLabel(Group), title, lede, out titleLabel, out ledeLabel, out actions);

        /// <summary>Adds a section that refills from <paramref name="fill"/> on every Refresh.</summary>
        protected InventoryV3HelperSection Section(Action<VisualElement> fill)
        {
            var section = new InventoryV3HelperSection(fill);
            Content.Add(section);
            return section;
        }

        /// <summary>Runs a change the user asked for, then refreshes everything straight away.</summary>
        protected void Do(Action change)
        {
            try { change(); }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("Inventory V3", "That didn't work: " + exception.Message, "OK");
            }
            InventoryV3ProjectScanner.Invalidate();
            Frame.RefreshNow();
        }
    }

    /// <summary>Something Find anything can run or open.</summary>
    public sealed class InventoryV3HelperCommand
    {
        public InventoryV3HelperCommand(string group, string title, string where, string icon, Action run, string keywords = null)
        {
            Group = group;
            Title = title;
            Where = where;
            Icon = icon;
            Run = run;
            Keywords = keywords ?? string.Empty;
        }

        public string Group { get; }
        public string Title { get; }
        public string Where { get; }
        public string Icon { get; }
        public Action Run { get; }
        public string Keywords { get; }
    }

    /// <summary>
    /// The Helper window's frame: slate header (logo, wordmark, Find anything, scene chip, Docs), the side menu grouped
    /// Home / Build / Look &amp; controls / Check &amp; test / Ship / Help with problem badges, the page area and a status bar.
    /// Pages refresh from debounced editor events, never every frame; live panels tick in Play Mode only.
    /// </summary>
    public sealed class InventoryV3HelperFrame
    {
        internal const string SelectedPref = "Malbers.InventoryV3.Helper.Page";

        private readonly VisualElement root;
        private readonly List<InventoryV3HelperPage> pages;
        private readonly Dictionary<string, VisualElement> built = new Dictionary<string, VisualElement>();
        private readonly Dictionary<string, VisualElement> navItems = new Dictionary<string, VisualElement>();
        private readonly Dictionary<string, Label> badges = new Dictionary<string, Label>();
        private readonly HashSet<string> stale = new HashSet<string>();
        private VisualElement pageArea;
        private Label chipName, chipNote, statusSave, statusChecked;
        private VisualElement chipDot;
        private IVisualElementScheduledItem pendingRefresh;
        private bool lastPlaying;
        private InventoryV3HelperFind find;

        public InventoryV3HelperFrame(VisualElement root, List<InventoryV3HelperPage> pages)
        {
            this.root = root;
            this.pages = pages;
            foreach (InventoryV3HelperPage page in pages) page.Attach(this);
            Status = InventoryV3HelperStatus.Evaluate();
            Build();
        }

        public InventoryV3HelperPage Current { get; private set; }
        public IReadOnlyList<InventoryV3HelperPage> Pages => pages;
        public VisualElement Root => root;

        /// <summary>The shared scene and project snapshot, refreshed with the pages.</summary>
        public InventoryV3SceneReport Status { get; private set; }

        public static string GroupLabel(InventoryV3HelperGroup group)
        {
            switch (group)
            {
                case InventoryV3HelperGroup.Build: return "Build";
                case InventoryV3HelperGroup.LookAndControls: return "Look & controls";
                case InventoryV3HelperGroup.CheckAndTest: return "Check & test";
                case InventoryV3HelperGroup.Ship: return "Ship";
                case InventoryV3HelperGroup.Help: return "Help";
                default: return "Home";
            }
        }

        private void Build()
        {
            root.Clear();
            InventoryV3HelperUI.ApplyTheme(root);

            // Header
            var header = InventoryV3HelperUI.Box("hlp-header");
            var logo = InventoryV3HelperUI.Box("hlp-logo");
            if (InventoryV3HelperUI.Logo != null) logo.style.backgroundImage = InventoryV3HelperUI.Logo;
            header.Add(logo);
            var brand = InventoryV3HelperUI.Box("hlp-brand");
            Label wordmark = InventoryV3HelperUI.Text("Inventory V3", "hlp-wordmark");
            InventoryV3HelperUI.UseDisplayFont(wordmark);
            brand.Add(wordmark);
            brand.Add(InventoryV3HelperUI.Text("HELPER TOOLS", "hlp-brand-sub"));
            header.Add(brand);
            header.Add(InventoryV3HelperUI.Box("hlp-grow"));
            var findButton = new Button(OpenFind) { tooltip = "Find a page, an item, a recipe, a shop, or something to do (Ctrl+K)." };
            findButton.AddToClassList("hlp-find");
            findButton.Add(InventoryV3HelperUI.Glyph("search"));
            findButton.Add(InventoryV3HelperUI.Text("Find anything…", "hlp-find-text"));
            findButton.Add(InventoryV3HelperUI.Text("Ctrl K", "hlp-kbd"));
            header.Add(findButton);
            var chip = InventoryV3HelperUI.Box("hlp-scene-chip");
            chipDot = InventoryV3HelperUI.Box("hlp-dot");
            chip.Add(chipDot);
            chipName = InventoryV3HelperUI.Text(string.Empty, "hlp-chip-name");
            chip.Add(chipName);
            chipNote = InventoryV3HelperUI.Text(string.Empty, "hlp-chip-note");
            chip.Add(chipNote);
            header.Add(chip);
            header.Add(InventoryV3HelperUI.Btn("Docs", InventoryV3HelperDocs.OpenOnlineDocs, InventoryV3HelperButton.Quiet,
                tooltip: "Open the Inventory V3 documentation on the Malbers Animations GitBook.", icon: "book"));
            root.Add(header);

            // Body: side menu + pages
            var body = InventoryV3HelperUI.Box("hlp-body");
            var nav = InventoryV3HelperUI.Box("hlp-nav");
            InventoryV3HelperGroup? group = null;
            foreach (InventoryV3HelperPage page in pages)
            {
                if (group != page.Group)
                {
                    if (page.Group != InventoryV3HelperGroup.Home)
                        nav.Add(InventoryV3HelperUI.Text(GroupLabel(page.Group).ToUpperInvariant(), "hlp-nav-group"));
                    group = page.Group;
                }
                nav.Add(NavItem(page));
            }
            nav.RegisterCallback<KeyDownEvent>(OnNavKey);
            body.Add(nav);
            pageArea = InventoryV3HelperUI.Box("hlp-page-area");
            body.Add(pageArea);
            root.Add(body);

            // Status bar
            var bar = InventoryV3HelperUI.Box("hlp-statusbar");
            bar.Add(InventoryV3HelperUI.Text("Inventory V3 for Animal Controller", "hlp-status-item"));
            bar.Add(InventoryV3HelperUI.Text("·", "hlp-status-sep"));
            statusSave = InventoryV3HelperUI.Text(string.Empty, "hlp-status-item");
            bar.Add(statusSave);
            bar.Add(InventoryV3HelperUI.Box("hlp-grow"));
            statusChecked = InventoryV3HelperUI.Text(string.Empty, "hlp-status-item");
            bar.Add(statusChecked);
            root.Add(bar);

            root.focusable = true;
            root.RegisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown);

            root.schedule.Execute(UpdateChrome).Every(1000);
            root.schedule.Execute(() => { if (EditorApplication.isPlaying) Current?.PlayModeTick(); }).Every(250);

            UpdateChrome();
            foreach (InventoryV3HelperPage page in pages) page.UpdateBadge(Status);
            UpdateBadges();
            statusChecked.text = "Checked " + DateTime.Now.ToString("HH:mm");
            Select(EditorPrefs.GetString(SelectedPref, pages[0].Id));
        }

        private VisualElement NavItem(InventoryV3HelperPage page)
        {
            var item = InventoryV3HelperUI.Box("hlp-nav-item");
            item.focusable = true;
            item.tooltip = page.Title;
            var icon = InventoryV3HelperUI.Box("hlp-nav-icon");
            Texture2D texture = InventoryV3HelperUI.Icon(page.Icon);
            if (texture != null) icon.style.backgroundImage = texture;
            item.Add(icon);
            item.Add(InventoryV3HelperUI.Text(page.Title, "hlp-nav-label"));
            Label badge = InventoryV3HelperUI.Text(string.Empty, "hlp-nav-badge", "hlp-hidden");
            item.Add(badge);
            badges[page.Id] = badge;
            string id = page.Id;
            InventoryV3HelperUI.MakeClickable(item, () => Select(id));
            navItems[page.Id] = item;
            return item;
        }

        private void OnNavKey(KeyDownEvent e)
        {
            if (e.keyCode != KeyCode.UpArrow && e.keyCode != KeyCode.DownArrow) return;
            int index = Current != null ? pages.IndexOf(Current) : 0;
            index = Mathf.Clamp(index + (e.keyCode == KeyCode.DownArrow ? 1 : -1), 0, pages.Count - 1);
            Select(pages[index].Id);
            navItems[pages[index].Id].Focus();
            e.StopPropagation();
        }

        private void OnKey(KeyDownEvent e)
        {
            if (e.keyCode == KeyCode.K && (e.ctrlKey || e.commandKey))
            {
                OpenFind();
                e.StopPropagation();
                return;
            }
            if (e.keyCode != KeyCode.Escape) return;
            if (find != null && find.IsOpen) { find.Close(); e.StopPropagation(); }
            else if (Current != null && Current.HandleEscape()) e.StopPropagation();
        }

        public InventoryV3HelperPage Find(string id) => pages.FirstOrDefault(page => page.Id == id);

        public T Page<T>() where T : InventoryV3HelperPage => pages.OfType<T>().FirstOrDefault();

        /// <summary>Shows a page (building it the first time), optionally passing it something to open.</summary>
        public void Select(string id, object argument = null)
        {
            InventoryV3HelperPage page = Find(id) ?? pages[0];
            if (!built.TryGetValue(page.Id, out VisualElement element))
            {
                element = page.Build(this);
                element.style.flexGrow = 1;
                built[page.Id] = element;
                pageArea.Add(element);
                stale.Remove(page.Id);
                SafeRefresh(page);
            }
            else if (stale.Remove(page.Id)) SafeRefresh(page);

            foreach (KeyValuePair<string, VisualElement> pair in built)
                pair.Value.style.display = pair.Key == page.Id ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (KeyValuePair<string, VisualElement> pair in navItems)
                pair.Value.EnableInClassList("hlp-nav-item--selected", pair.Key == page.Id);
            Current = page;
            EditorPrefs.SetString(SelectedPref, page.Id);
            if (argument != null) page.Open(argument);
        }

        public void Select<T>(object argument = null) where T : InventoryV3HelperPage
        {
            T page = Page<T>();
            if (page != null) Select(page.Id, argument);
        }

        /// <summary>Something changed: refresh the shown page and every badge shortly (debounced).</summary>
        public void RequestRefresh()
        {
            foreach (InventoryV3HelperPage page in pages) if (page != Current) stale.Add(page.Id);
            pendingRefresh?.Pause();
            pendingRefresh = root.schedule.Execute(RefreshNow);
            pendingRefresh.ExecuteLater(500);
        }

        public void RefreshNow()
        {
            pendingRefresh?.Pause();
            pendingRefresh = null;
            foreach (InventoryV3HelperPage page in pages) if (page != Current) stale.Add(page.Id);
            Status = InventoryV3HelperStatus.Evaluate();
            if (Current != null) SafeRefresh(Current);
            foreach (InventoryV3HelperPage page in pages) page.UpdateBadge(Status);
            UpdateBadges();
            UpdateChrome();
            statusChecked.text = "Checked " + DateTime.Now.ToString("HH:mm");
        }

        private static void SafeRefresh(InventoryV3HelperPage page)
        {
            try { page.Refresh(); }
            catch (Exception exception) { Debug.LogException(exception); }
        }

        private void UpdateBadges()
        {
            foreach (InventoryV3HelperPage page in pages)
            {
                if (!badges.TryGetValue(page.Id, out Label badge)) continue;
                badge.text = page.Badge > 99 ? "99+" : page.Badge.ToString();
                badge.EnableInClassList("hlp-hidden", page.Badge <= 0);
                badge.EnableInClassList("hlp-nav-badge--error", page.BadgeIsError);
            }
        }

        private void UpdateChrome()
        {
            InventoryV3HelperUI.SyncSkin(root);
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            chipName.text = string.IsNullOrEmpty(scene.name) ? "Untitled scene" : scene.name;
            bool playing = EditorApplication.isPlaying;
            chipNote.text = playing ? "playing" : scene.isDirty ? "unsaved changes" : "saved";
            chipDot.EnableInClassList("hlp-dot--warn", !playing && scene.isDirty);
            chipDot.EnableInClassList("hlp-dot--pass", !playing && !scene.isDirty);
            chipDot.EnableInClassList("hlp-dot--info", playing);

            InventoryV3SceneReport status = Status;
            statusSave.text = status == null || !status.HasInventory ? "No inventory in this scene"
                : !status.SavesReady ? "No save system in this scene"
                : status.AutoSave ? "Autosave on" : "Autosave off";

            if (playing != lastPlaying)
            {
                lastPlaying = playing;
                RequestRefresh();
            }
        }

        // ---------------------------------------------------------------------------------------------------------
        // Find anything
        // ---------------------------------------------------------------------------------------------------------

        public void OpenFind()
        {
            if (find == null) find = new InventoryV3HelperFind(this);
            find.Open();
        }

        /// <summary>Everything Find anything can offer: pages, their actions, and content assets.</summary>
        public IEnumerable<InventoryV3HelperCommand> AllCommands()
        {
            foreach (InventoryV3HelperPage page in pages)
            {
                string id = page.Id;
                yield return new InventoryV3HelperCommand("PAGES", page.Title, GroupLabel(page.Group), page.Icon, () => Select(id));
            }
            foreach (InventoryV3HelperPage page in pages)
                foreach (InventoryV3HelperCommand command in page.Commands)
                    yield return command;
        }
    }
}
