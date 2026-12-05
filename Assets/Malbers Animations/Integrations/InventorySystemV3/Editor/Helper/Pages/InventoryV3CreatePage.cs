using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// Create: pick what you're making, start from a shipped example or blank, name it, fill in the few fields that matter,
    /// and the Helper files it in the project's content folder, gives it an ID and adds it to the right catalog.
    /// </summary>
    public sealed class InventoryV3CreatePage : InventoryV3HelperPage
    {
        public const string PageId = "create";
        private const string AlsoGivePref = "Malbers.InventoryV3.Helper.Create.AlsoGive";

        private InventoryV3ContentType type;
        private Object template;
        private ScriptableObject draft;
        private string itemName = string.Empty;
        private InventoryV3ActionKind actionKind = InventoryV3ActionKind.ModifyPlayerStat;
        private InventoryItemDefinition attachItem;
        private InventoryItemActionPhase attachPhase = InventoryItemActionPhase.Use;
        private Object catalog;
        private bool addToCatalog = true;
        private MalbersAnimations.Items.SuperItem weapon;
        private bool useInScene;
        private Object lastCreated;
        private InventoryV3HelperSection picks, form;

        public override string Id => PageId;
        public override string Title => "Create";
        public override string Icon => "plus";
        public override InventoryV3HelperGroup Group => InventoryV3HelperGroup.Build;

        protected override void BuildPage()
        {
            Content.Add(Header("Create", "Pick what you're making. The Helper names it, files it in your content folder and adds it to the right catalog, so it works straight away.",
                out VisualElement actions));
            actions.Add(InventoryV3HelperUI.Btn("Open Library", () => Frame.Select<InventoryV3LibraryPage>(), icon: "grid"));
            actions.Add(InventoryV3HelperUI.Btn("How content fits together", InventoryV3HelperDocs.OpenOnlineDocs, InventoryV3HelperButton.Link));
            var columns = InventoryV3HelperUI.Box("hlp-columns");
            var left = InventoryV3HelperUI.Box("hlp-col-left");
            var main = InventoryV3HelperUI.Box("hlp-col-main");
            picks = new InventoryV3HelperSection(FillPicks);
            form = new InventoryV3HelperSection(FillForm);
            left.Add(picks);
            main.Add(form);
            columns.Add(left);
            columns.Add(main);
            Content.Add(columns);
            Root.RegisterCallback<DetachFromPanelEvent>(_ => DropDraft());
            if (type == null) Choose(InventoryV3ContentTypes.All[0], rebuild: false);
        }

        public override void Refresh()
        {
            // Only the pick cards react to project changes; the form keeps what the user is typing.
            picks.Rebuild();
            if (form.childCount == 0) form.Rebuild();
        }

        public override void Open(object argument)
        {
            if (argument is string id && InventoryV3ContentTypes.Get(id) is InventoryV3ContentType chosen) Choose(chosen);
        }

        public override bool HandleEscape()
        {
            if (lastCreated == null) return false;
            lastCreated = null;
            form.Rebuild();
            return true;
        }

        public override IEnumerable<InventoryV3HelperCommand> Commands =>
            InventoryV3ContentTypes.All.Select(value => new InventoryV3HelperCommand("THINGS TO DO", "Create a " + value.Title.ToLowerInvariant(), "Create",
                value.Icon, () => Frame.Select(PageId, value.Id), "new make add " + value.Detail));

        // ---------------------------------------------------------------------------------------------------------

        private void FillPicks(VisualElement host)
        {
            foreach (IGrouping<string, InventoryV3ContentType> group in InventoryV3ContentTypes.All.GroupBy(value => value.Group))
            {
                host.Add(InventoryV3HelperUI.Subhead(group.Key));
                var grid = InventoryV3HelperUI.Box("hlp-picks");
                foreach (InventoryV3ContentType value in group)
                {
                    InventoryV3ContentType captured = value;
                    grid.Add(InventoryV3HelperUI.Pick(value.Icon, value.Title, value.Detail, value == type, () => Choose(captured)));
                }
                host.Add(grid);
            }
        }

        private void Choose(InventoryV3ContentType chosen, bool rebuild = true)
        {
            type = chosen;
            lastCreated = null;
            List<Object> templates = InventoryV3ContentTypes.Templates(type);
            template = templates.FirstOrDefault();
            itemName = string.Empty;
            catalog = null;
            MakeDraft();
            if (!rebuild) return;
            picks.Rebuild();
            form.Rebuild();
        }

        private void MakeDraft()
        {
            DropDraft();
            if (type == null) return;
            if (type.IsAction)
            {
                draft = ScriptableObject.CreateInstance(InventoryV3ActionCatalog.Get(actionKind).ActionType);
            }
            else if (template != null)
            {
                draft = Object.Instantiate((ScriptableObject)template);
            }
            else
            {
                draft = ScriptableObject.CreateInstance(type.AssetType);
                if (type.Category.HasValue)
                {
                    var serialized = new SerializedObject(draft);
                    serialized.FindProperty("category").enumValueIndex = (int)type.Category.Value;
                    if (type.Category == InventoryItemCategory.Weapon || type.Category == InventoryItemCategory.Armour || type.Category == InventoryItemCategory.KeyItem)
                        serialized.FindProperty("stackable").boolValue = false;
                    if (type.Category == InventoryItemCategory.KeyItem)
                    {
                        serialized.FindProperty("sellable").boolValue = false;
                        serialized.FindProperty("droppable").boolValue = false;
                        serialized.FindProperty("discardable").boolValue = false;
                    }
                    // Ammo stacks, and fits the only (or first) kind of ammo in the project.
                    if (type.Category == InventoryItemCategory.Ammo)
                    {
                        serialized.FindProperty("stackable").boolValue = true;
                        serialized.FindProperty("stackLimit").intValue = 99;
                        serialized.FindProperty("weight").floatValue = 0.05f;
                        serialized.FindProperty("ammoType").objectReferenceValue = InventoryV3Ammo.AmmoTypes().FirstOrDefault();
                    }
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            draft.name = "Draft";
            draft.hideFlags = HideFlags.DontSave;
            if (catalog == null) catalog = InventoryV3ContentTypes.Catalogs(draft).FirstOrDefault();
            weapon = InventoryV3ContentRegistrations.SuperItemEntry(template as InventoryItemDefinition, out _)?.superItemPrefab;
            // Adding a currency to the wallet or a slot to the profile is safe; replacing the scene's profile or catalog is a choice.
            useInScene = draft is InventoryCurrencyDefinition || draft is InventoryEquipmentSlotDefinition;
        }

        private bool IsWeapon => type != null && type.Id == "weapon";
        private bool IsAmmo => type != null && type.Id == "ammo";
        // A bow's own ammo, made with it on the Weapon card.
        private bool makeAmmo = true;
        private string ammoName = "Arrows";
        private MalbersAnimations.ProjectileID FiredByWeapon => IsWeapon ? InventoryV3Ammo.FiredProjectile(weapon) : null;

        private void FillScenePanel(VisualElement host)
        {
            List<string> plan = InventoryV3ContentRegistrations.ScenePlan(draft);
            if (IsWeapon && InventoryV3ContentRegistrations.SuperItemCatalogs.Count > 0)
            {
                VisualElement weaponPanel = InventoryV3HelperUI.Panel("Malbers weapon");
                var field = new ObjectField { objectType = typeof(MalbersAnimations.Items.SuperItem), allowSceneObjects = false, value = weapon };
                field.RegisterValueChangedCallback(change => { weapon = change.newValue as MalbersAnimations.Items.SuperItem; form.Rebuild(); });
                weaponPanel.Add(InventoryV3HelperUI.Field("Super Item", field));
                weaponPanel.Add(InventoryV3HelperUI.Hint(weapon != null
                    ? "It gets its own prefab variant of this weapon, so it equips straight away and can have its own look."
                    : "Choose the Super Item prefab it equips. Without one, equipping it shows nothing.", weapon == null));
                host.Add(weaponPanel);

                // A bow or gun: its kind of ammo, and optionally the ammo itself, made in the same step.
                MalbersAnimations.ProjectileID fired = FiredByWeapon;
                if (fired != null)
                {
                    VisualElement ammoPanel = InventoryV3HelperUI.Panel("Ammo");
                    ammoPanel.Add(InventoryV3HelperUI.Hint($"It fires {fired.name} from the character's Pouch. Ammo of that kind in the bag feeds it, and every shot comes out of the bag."));
                    var also = new Toggle { value = makeAmmo };
                    also.RegisterValueChangedCallback(change => { makeAmmo = change.newValue; form.Rebuild(); });
                    ammoPanel.Add(InventoryV3HelperUI.Field("Also make its ammo", also));
                    if (makeAmmo)
                    {
                        var ammoField = new TextField { value = ammoName };
                        ammoField.RegisterValueChangedCallback(change => ammoName = change.newValue);
                        ammoPanel.Add(InventoryV3HelperUI.Field("Ammo name", ammoField));
                    }
                    host.Add(ammoPanel);
                }
            }
            if (plan.Count == 0) return;
            VisualElement panel = InventoryV3HelperUI.Panel("Use it in this scene");
            var toggle = new Toggle { value = useInScene };
            toggle.RegisterValueChangedCallback(change => { useInScene = change.newValue; form.Rebuild(); });
            panel.Add(InventoryV3HelperUI.Field(draft is InventoryCurrencyDefinition || draft is InventoryEquipmentSlotDefinition ? "Add it" : "Switch to it", toggle));
            foreach (string line in plan) panel.Add(InventoryV3HelperUI.Hint(line));
            if (!useInScene) panel.Add(InventoryV3HelperUI.Hint("Off: nothing in the scene uses it until you assign it.", true));
            host.Add(panel);
        }

        private void DropDraft()
        {
            if (draft != null && !EditorUtility.IsPersistent(draft)) Object.DestroyImmediate(draft);
            draft = null;
        }

        // ---------------------------------------------------------------------------------------------------------
        // The form
        // ---------------------------------------------------------------------------------------------------------

        private void FillForm(VisualElement host)
        {
            if (type == null) return;
            if (lastCreated != null) host.Add(CreatedPanel());
            if (draft == null) MakeDraft();

            VisualElement panel = InventoryV3HelperUI.Panel("New " + type.Title.ToLowerInvariant(), out Label meta);
            meta.text = type.Detail;
            if (type.IsAction) FillActionStart(panel); else FillTemplateStart(panel);

            var nameField = new TextField { value = itemName };
            nameField.textEdition.placeholder = type.IsAction ? "e.g. Drink Health Potion" : "e.g. Frost Brand";
            panel.Add(InventoryV3HelperUI.Field("Name", nameField));

            // Armour: one click makes a pair that covers both feet, hands, shoulders, lower arms or lower legs.
            if (type.Id == "armour" && draft is InventoryItemDefinition armour)
            {
                InventoryV3ArmourPairs.Preset current = InventoryV3ArmourPairs.Match(armour);
                int selected = Math.Max(0, InventoryV3ArmourPairs.Presets.ToList().FindIndex(preset => preset.Id == current.Id));
                panel.Add(InventoryV3HelperUI.Field("Covers", InventoryV3HelperUI.Segments(
                    InventoryV3ArmourPairs.Presets.Select(preset => preset.Label).ToList(), selected, index =>
                    {
                        if (!InventoryV3ArmourPairs.Apply(armour, InventoryV3ArmourPairs.Presets[index], out string problem))
                            Debug.LogWarning("[Inventory V3] " + problem);
                        form.Rebuild();
                    }), "A pair is one item: one bag slot, one durability, and its stats count once."));
                if (armour.IsMultiSlot)
                    panel.Add(InventoryV3HelperUI.Hint("Covers " + InventoryEquipmentCoverage.Describe(armour, null).ToLowerInvariant() +
                        ". One mesh for the pair is enough; give each side its own mesh under Side Visuals if your pack splits them."));
            }

            var serialized = new SerializedObject(draft);
            var fields = InventoryV3HelperUI.Box("hlp-form");
            if (type.IsAction) AddActionFields(fields, serialized);
            else if (InventoryV3ContentTypes.ShowsAllFields(type))
            {
                SerializedProperty property = serialized.GetIterator();
                for (bool enter = true; property.NextVisible(enter); enter = false)
                    if (property.name != "m_Script") fields.Add(new PropertyField(property.Copy()));
            }
            else
                foreach (string property in type.Fields)
                {
                    SerializedProperty found = serialized.FindProperty(property);
                    if (found == null) continue;
                    var field = new PropertyField(found);
                    fields.Add(field);
                }
            fields.Bind(serialized);
            panel.Add(fields);
            host.Add(panel);

            if (type.IsAction) host.Add(AttachPanel());
            else FillScenePanel(host);
            host.Add(WherePanel());
            var makes = new InventoryV3HelperSection(section => section.Add(MakesPanel()));
            makes.Rebuild();
            host.Add(makes);

            var createRow = InventoryV3HelperUI.Box("hlp-actions");
            Button create = InventoryV3HelperUI.Btn("Create " + type.Title.ToLowerInvariant(), CreateAsset, InventoryV3HelperButton.Primary, icon: "plus");
            Label needName = InventoryV3HelperUI.Text("Give it a name first.", "hlp-panel-note");
            void UpdateReady()
            {
                bool ready = !string.IsNullOrWhiteSpace(itemName);
                create.SetEnabled(ready);
                needName.EnableInClassList("hlp-hidden", ready);
            }
            nameField.RegisterValueChangedCallback(change =>
            {
                itemName = change.newValue;
                UpdateReady();
                makes.Rebuild();
            });
            nameField.RegisterCallback<KeyDownEvent>(e =>
            {
                if ((e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && !string.IsNullOrWhiteSpace(itemName)) CreateAsset();
            });
            UpdateReady();
            createRow.Add(create);
            createRow.Add(needName);
            if (type.IsItem)
            {
                var also = new Toggle { value = EditorPrefs.GetBool(AlsoGivePref, false), tooltip = "Adds it to the scene inventory's starting items, so it's in your bag when you press Play." };
                also.RegisterValueChangedCallback(change => { EditorPrefs.SetBool(AlsoGivePref, change.newValue); makes.Rebuild(); });
                also.style.marginLeft = 8;
                createRow.Add(also);
                createRow.Add(InventoryV3HelperUI.Text("Also put it in the player's bag", "hlp-toggle-label"));
            }
            host.Add(createRow);
        }

        private void FillTemplateStart(VisualElement panel)
        {
            List<Object> templates = InventoryV3ContentTypes.Templates(type);
            var labels = templates.Select(InventoryV3ContentTypes.DisplayName).ToList();
            labels.Add("Blank");
            int selected = template == null ? labels.Count - 1 : Mathf.Max(0, templates.IndexOf(template));
            Action<int> pick = index =>
            {
                template = index < templates.Count ? templates[index] : null;
                MakeDraft();
                form.Rebuild();
            };
            VisualElement control = labels.Count <= 4
                ? InventoryV3HelperUI.Segments(labels, selected, pick)
                : (VisualElement)MakePopup(labels, selected, pick);
            control.style.marginBottom = 0;
            panel.Add(InventoryV3HelperUI.Field("Start from", control));
            panel.Add(InventoryV3HelperUI.Hint(template != null
                ? $"Copies the look and settings of the demo's {InventoryV3ContentTypes.DisplayName(template)}. It gets its own ID, and you can change anything later."
                : "Starts empty with sensible defaults for a " + type.Title.ToLowerInvariant() + "."));
        }

        // Nineteen actions don't fit a dropdown: tiles in five groups, each with a one-line description (mockup plate 4).
        private void FillActionStart(VisualElement panel)
        {
            bool malbers = Status.Project != null && Status.Project.MalbersAvailable;
            List<InventoryV3ActionScenario> scenarios = InventoryV3ActionCatalog.All.Where(value => malbers || !value.RequiresMalbers).ToList();
            if (!scenarios.Any(value => value.Kind == actionKind)) actionKind = scenarios[0].Kind;
            panel.Add(InventoryV3HelperUI.Text("What it does", "hlp-field-label"));
            foreach (InventoryV3ActionGroup group in InventoryV3ActionCatalog.GroupOrder)
            {
                List<InventoryV3ActionScenario> inGroup = scenarios.Where(value => value.Group == group).ToList();
                if (inGroup.Count == 0) continue; // QuestForge's group only shows when QuestForge is installed
                panel.Add(InventoryV3HelperUI.Subhead(InventoryV3ActionCatalog.GroupTitle(group).ToUpperInvariant()));
                var grid = InventoryV3HelperUI.Box("hlp-picks");
                foreach (InventoryV3ActionScenario scenario in inGroup)
                {
                    InventoryV3ActionKind kind = scenario.Kind;
                    VisualElement tile = InventoryV3HelperUI.Pick(ActionIcon(kind), scenario.Title, scenario.Tagline, kind == actionKind, () =>
                    {
                        actionKind = kind;
                        if (scenario.UseOnly) attachPhase = InventoryItemActionPhase.Use;
                        MakeDraft();
                        form.Rebuild();
                    }, tooltip: scenario.Detail);
                    if (scenario.IsNew)
                    {
                        Label tag = InventoryV3HelperUI.Text("NEW", "hlp-new-tag");
                        tag.pickingMode = PickingMode.Ignore;
                        tile.Add(tag);
                    }
                    grid.Add(tile);
                }
                panel.Add(grid);
            }
            panel.Add(InventoryV3HelperUI.Hint(InventoryV3ActionCatalog.Get(actionKind).Detail));
        }

        private static string ActionIcon(InventoryV3ActionKind kind)
        {
            switch (kind)
            {
                case InventoryV3ActionKind.ModifyPlayerStat: return "pulse";
                case InventoryV3ActionKind.ModifyCombat:
                case InventoryV3ActionKind.SuperItemStat: return "sword";
                case InventoryV3ActionKind.ApplyStatusEffect: return "flame";
                case InventoryV3ActionKind.CureStatusEffect:
                case InventoryV3ActionKind.TurnInto: return "flask";
                case InventoryV3ActionKind.GiveItems: return "chest";
                case InventoryV3ActionKind.Currency: return "coin";
                case InventoryV3ActionKind.UpgradeItem: return "scroll";
                case InventoryV3ActionKind.BiggerBag: return "bag";
                case InventoryV3ActionKind.MalbersEvent: return "bell";
                case InventoryV3ActionKind.Spawn: return "cube";
                case InventoryV3ActionKind.Teleport: return "pin";
                case InventoryV3ActionKind.StartQuest: return "flag";
                case InventoryV3ActionKind.Random: return "dice";
                case InventoryV3ActionKind.ChangeDurability: return "wrench";
                case InventoryV3ActionKind.LearnRecipe: return "book";
                case InventoryV3ActionKind.MalbersReaction: return "spark";
                default: return "list";
            }
        }

        private static PopupField<string> MakePopup(List<string> labels, int selected, Action<int> onPick)
        {
            var popup = new PopupField<string>(labels, Mathf.Clamp(selected, 0, labels.Count - 1));
            popup.RegisterValueChangedCallback(change => onPick(labels.IndexOf(change.newValue)));
            return popup;
        }

        private void AddActionFields(VisualElement container, SerializedObject serialized)
        {
            InventoryV3ActionScenario scenario = InventoryV3ActionCatalog.Get(actionKind);
            void Prop(string name, string label)
            {
                SerializedProperty property = serialized.FindProperty(name);
                if (property != null) container.Add(new PropertyField(property, label));
            }
            if (scenario.Shows(InventoryV3ActionField.StatIdName)) container.Add(StatDropdown(serialized));
            if (scenario.Shows(InventoryV3ActionField.StatOperation)) Prop("operation", "Operation");
            if (scenario.Shows(InventoryV3ActionField.SuperItemStat)) Prop("stat", "Item stat");
            if (scenario.Shows(InventoryV3ActionField.SuperItemStatOp)) Prop("operation", "Operation");
            if (scenario.Shows(InventoryV3ActionField.SuperItemTarget)) Prop("target", "Target item");
            if (scenario.Shows(InventoryV3ActionField.CombatModifier)) Prop("modifier", "Combat value");
            if (scenario.Shows(InventoryV3ActionField.Value)) Prop("value", "Amount");
            if (scenario.Shows(InventoryV3ActionField.DurabilityAmount)) Prop("amount", "Durability change");
            if (scenario.Shows(InventoryV3ActionField.Recipe)) Prop("recipe", "Recipe (optional)");
            if (scenario.Shows(InventoryV3ActionField.ReactionInline)) { Prop("reaction", "Reaction"); Prop("description", "Description"); }
            if (scenario.Shows(InventoryV3ActionField.SequenceList)) Prop("actions", "Actions to run");
            if (scenario.Shows(InventoryV3ActionField.StatusEffects)) Prop("effects", "Effects");
            if (scenario.Kind == InventoryV3ActionKind.Teleport) container.Add(TeleportField(serialized));
            else if (scenario.Shows(InventoryV3ActionField.Properties))
                foreach (string name in scenario.Properties) Prop(name, ObjectNames.NicifyVariableName(name));
        }

        // Teleport: a list of the Teleport Points in the open scenes, and a button to add one where the Scene view looks.
        private VisualElement TeleportField(SerializedObject serialized)
        {
            var box = InventoryV3HelperUI.Box();
            SerializedProperty id = serialized.FindProperty("pointId");
            SerializedProperty title = serialized.FindProperty("pointName");
            List<InventoryTeleportPoint> points = InventoryV3TeleportPoints.InOpenScenes();
            if (points.Count == 0)
                box.Add(InventoryV3HelperUI.Hint("No Teleport Points in the open scenes yet. Add one: the player arrives there facing its blue arrow.", true));
            else
            {
                var labels = points.Select(point => $"{point.DisplayName} · {point.gameObject.scene.name}").ToList();
                int current = Mathf.Max(0, points.FindIndex(point => point.PointId == id.stringValue));
                void Apply(int index)
                {
                    id.stringValue = points[index].PointId;
                    title.stringValue = points[index].DisplayName;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                if (string.IsNullOrEmpty(id.stringValue) || points.All(point => point.PointId != id.stringValue)) Apply(current);
                box.Add(InventoryV3HelperUI.Field("Destination", MakePopup(labels, current, index => { Apply(index); form.Rebuild(); })));
            }
            box.Add(InventoryV3HelperUI.Btn("+ Add a Teleport Point here", () =>
            {
                InventoryTeleportPoint point = InventoryV3TeleportPoints.AddAtSceneView("Home");
                if (point == null) return;
                id.stringValue = point.PointId;
                title.stringValue = point.DisplayName;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                form.Rebuild();
            }, InventoryV3HelperButton.Link, true, icon: "pin"));
            return box;
        }

        private static VisualElement StatDropdown(SerializedObject serialized)
        {
            SerializedProperty property = serialized.FindProperty("statId");
            string current = property != null ? property.stringValue : string.Empty;
            var names = InventoryV3ActionFactory.StatIds().Select(stat => stat.name).ToList();
            if (names.Count == 0)
            {
                var text = new TextField("Player stat") { value = current, tooltip = "No Malbers StatID assets found — type the stat's name (e.g. Health)." };
                text.RegisterValueChangedCallback(change => { property.stringValue = change.newValue; serialized.ApplyModifiedPropertiesWithoutUndo(); });
                return text;
            }
            if (!string.IsNullOrEmpty(current) && !names.Contains(current)) names.Insert(0, current);
            if (string.IsNullOrEmpty(current))
            {
                current = names.Contains("Health") ? "Health" : names[0];
                property.stringValue = current;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            var popup = new PopupField<string>("Player stat", names, Mathf.Max(0, names.IndexOf(current))) { tooltip = "The Malbers stat on the player to change." };
            popup.RegisterValueChangedCallback(change => { property.stringValue = change.newValue; serialized.ApplyModifiedPropertiesWithoutUndo(); });
            return popup;
        }

        private VisualElement AttachPanel()
        {
            VisualElement panel = InventoryV3HelperUI.Panel("Add it to an item");
            var item = new ObjectField { objectType = typeof(InventoryItemDefinition), allowSceneObjects = false, value = attachItem };
            item.RegisterValueChangedCallback(change => attachItem = change.newValue as InventoryItemDefinition);
            panel.Add(InventoryV3HelperUI.Field("Item", item));
            if (InventoryV3ActionCatalog.Get(actionKind).UseOnly)
            {
                // Only makes sense when the item is used (a crate, a scroll): the phase is fixed.
                attachPhase = InventoryItemActionPhase.Use;
                panel.Add(InventoryV3HelperUI.Field("When", InventoryV3HelperUI.Text("Use  (only on Use)", "hlp-field-input")));
            }
            else
            {
                var phase = new EnumField(attachPhase);
                phase.RegisterValueChangedCallback(change => attachPhase = (InventoryItemActionPhase)change.newValue);
                panel.Add(InventoryV3HelperUI.Field("When", phase));
            }
            panel.Add(InventoryV3HelperUI.Hint("Optional. Leave the item empty to add it later from the item's Inspector."));
            return panel;
        }

        private VisualElement WherePanel()
        {
            VisualElement panel = InventoryV3HelperUI.Panel("Where it goes");
            InventoryV3HelperSettings settings = InventoryV3HelperSettings.instance;
            bool firstTime = string.IsNullOrEmpty(settings.ContentFolder);
            string root = firstTime ? InventoryV3ContentTypes.SuggestedContentFolder() : settings.ContentFolder;
            var folderRow = InventoryV3HelperUI.Box("hlp-field");
            folderRow.Add(InventoryV3HelperUI.Text("Save in", "hlp-field-label"));
            var path = new TextField { value = root + "/" + type.Subfolder, isReadOnly = true };
            path.AddToClassList("hlp-field-input");
            folderRow.Add(path);
            folderRow.Add(InventoryV3HelperUI.Btn("Change…", ChooseContentFolder, small: true));
            panel.Add(folderRow);
            panel.Add(InventoryV3HelperUI.Hint(firstTime
                ? "Your content folder is set once for the project and shared with your team. Change it now if you like."
                : "Your project's content folder (shared with your team). Each kind gets its own subfolder."));

            List<Object> catalogs = InventoryV3ContentTypes.Catalogs(draft);
            if (catalogs.Count > 0 || InventoryV3ContentAuthoring.CatalogTypeFor(draft) != null)
            {
                var catalogRow = InventoryV3HelperUI.Box("hlp-field");
                catalogRow.Add(InventoryV3HelperUI.Text("Add to catalog", "hlp-field-label"));
                var field = new ObjectField { objectType = InventoryV3ContentAuthoring.CatalogTypeFor(draft), allowSceneObjects = false, value = catalog };
                field.AddToClassList("hlp-field-input");
                field.RegisterValueChangedCallback(change => { catalog = change.newValue; form.Rebuild(); });
                catalogRow.Add(field);
                var toggle = new Toggle { value = addToCatalog, tooltip = "Catalogs are how saves, shops and pickups find content by ID." };
                toggle.style.marginLeft = 6;
                toggle.RegisterValueChangedCallback(change => { addToCatalog = change.newValue; form.Rebuild(); });
                catalogRow.Add(toggle);
                panel.Add(catalogRow);
                Object sceneCatalog = InventoryV3ContentTypes.SceneCatalog(InventoryV3ContentAuthoring.CatalogTypeFor(draft));
                if (catalog != null && catalog == sceneCatalog) panel.Add(InventoryV3HelperUI.Hint("This is the catalog the open scene uses."));
                else if (catalog == null) panel.Add(InventoryV3HelperUI.Hint("No catalog of this kind yet. Without one, saves can't restore it.", true));
            }
            return panel;
        }

        private VisualElement MakesPanel()
        {
            VisualElement panel = InventoryV3HelperUI.Panel("This will make");
            string name = string.IsNullOrWhiteSpace(itemName) ? "(your name)" : itemName.Trim();
            panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, $"{type.Title} “{name}”",
                $"{InventoryV3ContentTypes.FileName(name)}.asset with its own ID, ready to use"));
            if (catalog != null && addToCatalog && !type.IsAction)
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, $"Listed in “{catalog.name}”", "So saves, shops and pickups can find it"));
            if (type.IsAction && draft is InventoryItemAction described)
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, "What it does", described.Description));
            if (draft is InventoryItemDefinition pair && pair.IsMultiSlot)
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, "Covers " + InventoryEquipmentCoverage.Describe(pair, null).ToLowerInvariant(),
                    "One item: one bag slot, one durability, and its stats count once"));
            if (type.IsAction && attachItem != null)
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, $"Added to {InventoryV3ContentTypes.DisplayName(attachItem)}", $"Runs when it's {attachPhase.ToString().ToLowerInvariant()}d"));
            if (IsWeapon && weapon != null)
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, $"Its own Malbers weapon, “{InventoryV3ContentTypes.FileName(name)} (SI)”",
                    $"A prefab variant of {weapon.name}, so it equips straight away and can have its own look"));
            if (FiredByWeapon != null)
            {
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, $"Fires {FiredByWeapon.name} ammo", "Ammo of that kind in the bag feeds it"));
                if (makeAmmo && !string.IsNullOrWhiteSpace(ammoName))
                    panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, $"Ammo “{ammoName.Trim()}”",
                        "Stacks of 99, fires a V3 arrow that carries the weapon's upgrades and can be picked up again"));
            }
            if (IsAmmo)
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, "Linked to its Pouch reserve",
                    "Bows and guns that fire its kind fire it, and its shots carry their upgrades"));
            else if (IsWeapon && InventoryV3ContentRegistrations.SuperItemCatalogs.Count > 0)
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Warn, "No Malbers weapon", "Equipping it shows nothing until you choose a Super Item"));
            if (type.IsItem && template is InventoryItemDefinition example && ((InventoryItemActionPhase[])Enum.GetValues(typeof(InventoryItemActionPhase))).Any(phase => example.GetActions(phase).Count > 0))
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, "Its own copies of the example's actions",
                    "In Item Actions, so changing them never changes the demo's " + InventoryV3ContentTypes.DisplayName(example)));
            if (draft is InventorySocketableDefinition)
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, $"Its bag item, “{name}”",
                    "The item players carry and socket, listed in the scene's item catalog"));
            if (!type.IsAction && useInScene)
                foreach (string line in InventoryV3ContentRegistrations.ScenePlan(draft))
                    panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, line, "In the open scene"));
            if (type.IsItem && EditorPrefs.GetBool(AlsoGivePref, false))
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, "In the player's bag", "Added to the scene inventory's starting items"));
            else
                panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Info, "Nothing is added to the scene", "Use Scene to put it in a chest, a shop or on the ground"));
            InventoryV3HelperUI.MarkFirst(panel);
            return panel;
        }

        private VisualElement CreatedPanel()
        {
            VisualElement panel = InventoryV3HelperUI.Panel("Created", out Label meta);
            meta.text = AssetDatabase.GetAssetPath(lastCreated);
            panel.Add(InventoryV3HelperUI.StatusRow(InventoryV3HelperState.Pass, InventoryV3ContentTypes.DisplayName(lastCreated) + " is ready",
                "Change anything in the Library or the Inspector."));
            var row = InventoryV3HelperUI.Box("hlp-actions", "hlp-mt");
            Object created = lastCreated;
            row.Add(InventoryV3HelperUI.Btn("Open in Library", () => Frame.Select<InventoryV3LibraryPage>(created), InventoryV3HelperButton.Primary, true));
            row.Add(InventoryV3HelperUI.Btn("Select", () => InventoryV3HelperUI.Select(created), small: true));
            row.Add(InventoryV3HelperUI.Btn("Put it in the scene", () => Frame.Select<InventoryV3ScenePage>(created), small: true));
            panel.Add(row);
            return panel;
        }

        private void ChooseContentFolder()
        {
            InventoryV3HelperSettings settings = InventoryV3HelperSettings.instance;
            string start = string.IsNullOrEmpty(settings.ContentFolder) ? "Assets" : settings.ContentFolder;
            string picked = EditorUtility.OpenFolderPanel("Choose your content folder", start, string.Empty);
            if (string.IsNullOrEmpty(picked)) return;
            string dataPath = Application.dataPath.Replace('\\', '/');
            picked = picked.Replace('\\', '/');
            if (!picked.StartsWith(dataPath, StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog("Choose a folder inside Assets", "The content folder has to be inside this project's Assets folder.", "OK");
                return;
            }
            settings.ContentFolder = "Assets" + picked.Substring(dataPath.Length);
            form.Rebuild();
        }

        // ---------------------------------------------------------------------------------------------------------
        // Create
        // ---------------------------------------------------------------------------------------------------------

        private void CreateAsset()
        {
            if (draft == null || string.IsNullOrWhiteSpace(itemName)) return;
            InventoryV3HelperSettings settings = InventoryV3HelperSettings.instance;
            if (string.IsNullOrEmpty(settings.ContentFolder)) settings.ContentFolder = InventoryV3ContentTypes.SuggestedContentFolder();
            string name = itemName.Trim();
            string folder = InventoryV3ContentTypes.EnsureFolder(settings.ContentFolder + "/" + type.Subfolder);
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{InventoryV3ContentTypes.FileName(name)}.asset");

            ScriptableObject asset = draft;
            draft = null;
            var serialized = new SerializedObject(asset);
            InventoryV3ContentAuthoring.RegenerateStableIds(serialized);
            SerializedProperty display = serialized.FindProperty("displayName");
            if (display != null && display.propertyType == SerializedPropertyType.String) display.stringValue = name;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            asset.hideFlags = HideFlags.None;
            asset.name = System.IO.Path.GetFileNameWithoutExtension(path);

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            AssetDatabase.CreateAsset(asset, path);
            Undo.RegisterCreatedObjectUndo(asset, "Create " + type.Title);

            if (!type.IsAction && addToCatalog && catalog != null)
                InventoryV3ContentAuthoring.TryAddToCatalog(asset, catalog, out _);
            if (type.IsAction && attachItem != null && asset is InventoryItemAction action)
                InventoryV3ActionFactory.Attach(action, attachItem, attachPhase);
            if (!type.IsAction)
            {
                // The catalog is this page's own choice above; the weapon is the one picked on the form; the rest (a gem's own
                // bag item, pouch notes) follows the example it started from.
                InventoryV3ContentRegistrations.CopyFrom(template, asset, InventoryV3CatalogChoice.None, linkWeapon: false);
                if (asset is InventorySocketableDefinition gem && gem.Item == null)
                    InventoryV3ContentRegistrations.GiveGemItem(gem, null, InventoryV3CatalogChoice.Scene);
                if (useInScene) InventoryV3ContentRegistrations.UseInScene(asset);
            }
            if (type.IsItem && asset is InventoryItemDefinition item)
            {
                if (template != null) InventoryV3ContentRegistrations.OwnActions(item, settings.ContentFolder + "/" + InventoryV3ContentTypes.Get("action").Subfolder);
                if (IsWeapon && weapon != null)
                {
                    MalbersAnimations.InventorySystem.V3.Malbers.MalbersSuperItemCatalog.Entry like =
                        InventoryV3ContentRegistrations.SuperItemEntry(template as InventoryItemDefinition, out _);
                    InventoryV3ContentRegistrations.LinkWeapon(item, weapon, like != null && like.superItemPrefab == weapon ? like : null);
                    MalbersAnimations.ProjectileID fired = InventoryV3Ammo.FiredProjectile(weapon);
                    if (fired != null)
                    {
                        string ammoFolder = InventoryV3ContentTypes.EnsureFolder(settings.ContentFolder + "/" + InventoryV3ContentTypes.Get("ammo").Subfolder);
                        InventoryAmmoType kind = InventoryV3Ammo.EnsureAmmoType(fired.name, fired.name + "s", ammoFolder);
                        Undo.RecordObject(item, "Fires ammo");
                        item.SetAmmo(item.AmmoType, kind, item.RecoverChance, item.BrokenResult, item.DurabilityPerShot);
                        EditorUtility.SetDirty(item);
                        if (makeAmmo && !string.IsNullOrWhiteSpace(ammoName))
                            InventoryV3Ammo.CreateAmmoItem(ammoName.Trim(), kind, fired, ammoFolder, catalog as InventoryItemCatalog);
                    }
                }
                if (IsAmmo)
                {
                    if (item.AmmoType == null)
                    {
                        string ammoFolder = InventoryV3ContentTypes.EnsureFolder(settings.ContentFolder + "/" + type.Subfolder);
                        item.SetAmmo(InventoryV3Ammo.EnsureAmmoType("Arrow", "Arrows", ammoFolder), item.FiresAmmo, item.RecoverChance, item.BrokenResult, item.DurabilityPerShot);
                        EditorUtility.SetDirty(item);
                    }
                    if (InventoryV3Ammo.AmmoEntry(item, out _) == null) InventoryV3Ammo.LinkAmmo(item);
                }
                if (EditorPrefs.GetBool(AlsoGivePref, false)) GiveAtStart(item);
            }

            Undo.SetCurrentGroupName("Create " + name);
            Undo.CollapseUndoOperations(group);
            AssetDatabase.SaveAssets();
            lastCreated = asset;
            itemName = string.Empty;
            MakeDraft();
            InventoryV3ProjectScanner.Invalidate();
            Frame.RefreshNow();
            form.Rebuild();
        }

        private static void GiveAtStart(InventoryItemDefinition item)
        {
            InventoryV3Controller core = InventoryV3HelperStatus.FindInScene<InventoryV3Controller>(SceneManager.GetActiveScene()).FirstOrDefault();
            if (core == null) return;
            var serialized = new SerializedObject(core);
            SerializedProperty seeds = serialized.FindProperty("initialItems");
            if (seeds == null) return;
            Undo.RecordObject(core, "Give " + item.name + " at start");
            int index = seeds.arraySize;
            seeds.InsertArrayElementAtIndex(index);
            SerializedProperty seed = seeds.GetArrayElementAtIndex(index);
            seed.FindPropertyRelative("item").objectReferenceValue = item;
            seed.FindPropertyRelative("quantity").intValue = 1;
            serialized.ApplyModifiedProperties();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(core.gameObject.scene);
        }
    }
}
