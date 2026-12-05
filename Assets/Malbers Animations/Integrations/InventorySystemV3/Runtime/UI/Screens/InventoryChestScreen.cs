using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using P = MalbersAnimations.InventorySystem.V3.InventoryUIKitPalette;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Production UI (v2) chest screen (feature 3): the backpack grid, a centre column with the Move amount switch
    /// (1 / Half / All), Take all, Store resources, and the last move, and the chest grid. A carries a stack to another
    /// cell, X quick-transfers it across, Y takes all, LT / RT change the amount, and LB / RB switch sides.
    /// </summary>
    [InventoryDescription("Moves items between the backpack and a chest", PrefabWiring = true)]
    [DisallowMultipleComponent]
    public sealed class InventoryChestScreen : InventoryFeatureScreen
    {
        public const int ChestFeatureIndex = 3;
        public const float CellSize = 96f;
        public const float CellGap = 8f;
        public const int Columns = 6;
        public const float GridWidth = Columns * CellSize + (Columns - 1) * CellGap;
        public const float CentreWidth = 236f;

        /// <summary>Move amount choices.</summary>
        public enum Amount { One, Half, All }

        [SerializeField] private RectTransform playerContent;
        [SerializeField] private RectTransform chestContent;
        [SerializeField] private TMP_Text playerLabel;
        [SerializeField] private TMP_Text chestLabel;
        [SerializeField] private TMP_Text carryText;
        [SerializeField] private InventoryKitSegmented amount;
        [SerializeField] private InventoryKitButton takeAll;
        [SerializeField] private InventoryKitButton storeResources;
        [SerializeField] private TMP_Text lastMove;
        [SerializeField] private TMP_Text focusName;
        [SerializeField] private TMP_Text focusFacts;

        private readonly List<InventoryChestCell> playerCells = new List<InventoryChestCell>();
        private readonly List<InventoryChestCell> chestCells = new List<InventoryChestCell>();
        private InventoryContainer watchedPlayer;
        private InventoryContainer watchedChest;
        private bool dirty;
        private InventoryChestGrid side = InventoryChestGrid.Chest;
        private bool carrying;
        private InventoryChestGrid carryGrid;
        private int carryIndex = -1;
        private bool dragging;
        private InventoryChestGrid dragGrid;
        private int dragIndex = -1;

        public override int FeatureIndex => ChestFeatureIndex;
        public override Selectable FirstSelectable => chestCells.Count > 0 ? Button(chestCells[0]) : takeAll != null ? takeAll.button : null;

        public Amount MoveAmount => amount != null ? (Amount)Mathf.Clamp(amount.Selected, 0, 2) : Amount.All;
        public InventoryChestGrid FocusedSide => side;
        public bool Carrying => carrying;
        public string LastMove => lastMove != null ? lastMove.text : string.Empty;
        public IReadOnlyList<InventoryChestCell> PlayerCells => playerCells;
        public IReadOnlyList<InventoryChestCell> ChestCells => chestCells;
        public InventoryKitButton TakeAllButton => takeAll;
        public InventoryKitButton StoreResourcesButton => storeResources;

        private InventoryContainer PlayerContainer => features != null && features.Inventory != null ? features.Inventory.Container : null;
        private InventoryContainer ChestContainer => features != null ? features.Chest : null;

        protected override void Awake()
        {
            base.Awake();
            if (takeAll != null) takeAll.button.onClick.AddListener(() => TakeAll());
            if (storeResources != null) storeResources.button.onClick.AddListener(() => StoreResources());
            if (amount != null)
            {
                amount.Select((int)Amount.All);
                amount.Changed += _ => Refresh();
            }
        }

        public override void Show()
        {
            base.Show();
            carrying = false;
            dragging = false;
            side = InventoryChestGrid.Chest;
            if (lastMove != null) lastMove.text = InventoryLocalization.Get("inventory-v3.chest.no-moves", "Nothing moved yet.");
            Watch();
        }

        public override void Hide()
        {
            Unwatch();
            carrying = false;
            dragging = false;
            base.Hide();
        }

        private void OnDisable() => Unwatch();

        private void LateUpdate()
        {
            if (!dirty) return;
            dirty = false;
            Refresh();
        }

        // A world chest's container changes outside the showcase's own events; redraw on either side's change.
        private void Watch()
        {
            Unwatch();
            watchedPlayer = PlayerContainer;
            watchedChest = ChestContainer;
            if (watchedPlayer != null) watchedPlayer.Changed += MarkDirty;
            if (watchedChest != null) watchedChest.Changed += MarkDirty;
        }

        private void Unwatch()
        {
            if (watchedPlayer != null) watchedPlayer.Changed -= MarkDirty;
            if (watchedChest != null) watchedChest.Changed -= MarkDirty;
            watchedPlayer = null;
            watchedChest = null;
        }

        private void MarkDirty() => dirty = true;

        public void SetAmount(Amount value) => amount?.Select((int)value);

        /// <summary>How many of <paramref name="slot"/> the current amount moves: 0 means the whole stack.</summary>
        public int QuantityFor(InventorySlotState slot)
        {
            if (slot == null || slot.IsEmpty || !slot.Definition.Stackable) return 0;
            switch (MoveAmount)
            {
                case Amount.One: return 1;
                case Amount.Half: return (slot.Quantity + 1) / 2;
                default: return 0;
            }
        }

        // ─── Commands ─────────────────────────────────────────────────────────────────────────────────────────────

        public override bool HandleCommand(InventoryInputCommand command)
        {
            switch (command)
            {
                case InventoryInputCommand.PreviousPage:
                case InventoryInputCommand.NextPage:
                    amount?.Step(command == InventoryInputCommand.PreviousPage ? -1 : 1);
                    return true;
                case InventoryInputCommand.PreviousTab:
                case InventoryInputCommand.NextTab:
                    FocusSide(side == InventoryChestGrid.Player ? InventoryChestGrid.Chest : InventoryChestGrid.Player);
                    return true;
                case InventoryInputCommand.FocusActions:
                    TakeAll();
                    return true;
                case InventoryInputCommand.QuickTransfer:
                    QuickTransfer(side, SelectedIndex(side));
                    return true;
                default:
                    return false;
            }
        }

        public override bool TryStepBack()
        {
            if (!carrying) return false;
            carrying = false;
            Refresh();
            return true;
        }

        public void Focus(InventoryChestGrid grid, int index)
        {
            side = grid;
            if (features == null) return;
            if (grid == InventoryChestGrid.Player) features.SelectPlayerChestSlot(index);
            else features.SelectChestSlot(index);
            Refresh();
        }

        /// <summary>Moves controller focus to the other grid's selected cell.</summary>
        public void FocusSide(InventoryChestGrid grid)
        {
            List<InventoryChestCell> cells = grid == InventoryChestGrid.Player ? playerCells : chestCells;
            if (cells.Count == 0) return;
            int index = Mathf.Clamp(SelectedIndex(grid), 0, cells.Count - 1);
            side = grid;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(cells[index].gameObject);
            Focus(grid, index);
        }

        /// <summary>A picks up the stack under focus; A on another cell places the chosen amount there.</summary>
        public InventoryOperationResult Submit(InventoryChestGrid grid, int index)
        {
            if (!carrying)
            {
                InventorySlotState slot = SlotAt(grid, index);
                Focus(grid, index);
                if (slot == null || slot.IsEmpty)
                    return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "The slot is empty.");
                carrying = true;
                carryGrid = grid;
                carryIndex = index;
                Refresh();
                return InventoryOperationResult.Success(0);
            }

            carrying = false;
            if (carryGrid == grid && carryIndex == index)
            {
                Refresh();
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Put back.");
            }
            return Move(carryGrid, carryIndex, grid, index);
        }

        /// <summary>The icon of the item in a cell, for the drag ghost; null when the cell is empty.</summary>
        public Sprite IconAt(InventoryChestGrid grid, int index)
        {
            InventorySlotState slot = SlotAt(grid, index);
            return slot != null && !slot.IsEmpty ? slot.Definition.Icon : null;
        }

        public void BeginDrag(InventoryChestGrid grid, int index)
        {
            InventorySlotState slot = SlotAt(grid, index);
            dragging = slot != null && !slot.IsEmpty;
            dragGrid = grid;
            dragIndex = index;
        }

        public void EndDrag() => dragging = false;

        public InventoryOperationResult DropOn(InventoryChestGrid grid, int index)
        {
            if (!dragging) return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Nothing is being dragged.");
            dragging = false;
            if (dragGrid == grid && dragIndex == index)
                return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "Dropped on itself.");
            return Move(dragGrid, dragIndex, grid, index);
        }

        private InventoryOperationResult Move(InventoryChestGrid fromGrid, int fromIndex, InventoryChestGrid toGrid, int toIndex)
        {
            InventorySlotState slot = SlotAt(fromGrid, fromIndex);
            if (slot == null || slot.IsEmpty || features == null)
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "The slot is empty.");
            string name = slot.Definition.DisplayName;
            InventoryOperationResult result = features.MoveChestStack(fromGrid, fromIndex, toGrid, toIndex, QuantityFor(slot));
            if (result.Succeeded) Record(fromGrid, toGrid, name, result.QuantityChanged);
            Focus(toGrid, toIndex);
            return result;
        }

        /// <summary>Moves the chosen amount of a stack straight across: deposit from the backpack, withdraw from the chest.</summary>
        public InventoryOperationResult QuickTransfer(InventoryChestGrid grid, int index)
        {
            InventorySlotState slot = SlotAt(grid, index);
            if (slot == null || slot.IsEmpty || features == null)
                return InventoryOperationResult.Failure(InventoryOperationCode.MissingItem, "The slot is empty.");
            carrying = false;
            string name = slot.Definition.DisplayName;
            int quantity = QuantityFor(slot);
            if (grid == InventoryChestGrid.Player) features.SelectPlayerChestSlot(index);
            else features.SelectChestSlot(index);
            InventoryOperationResult result = grid == InventoryChestGrid.Player
                ? features.DepositSelected(quantity)
                : features.WithdrawSelected(quantity);
            if (result.Succeeded)
                Record(grid, grid == InventoryChestGrid.Player ? InventoryChestGrid.Chest : InventoryChestGrid.Player, name, result.QuantityChanged);
            Refresh();
            return result;
        }

        public InventoryOperationResult TakeAll()
        {
            if (features == null) return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "No feature controller.");
            carrying = false;
            InventoryOperationResult result = features.TakeAllFromChest(out int moved, out int remaining);
            RecordBulk(result, moved, remaining, "inventory-v3.chest.last-took", "Took {0} stacks");
            Refresh();
            return result;
        }

        public InventoryOperationResult StoreResources()
        {
            if (features == null) return InventoryOperationResult.Failure(InventoryOperationCode.NoChange, "No feature controller.");
            carrying = false;
            InventoryOperationResult result = features.StoreResourcesInChest(out int moved, out int remaining);
            RecordBulk(result, moved, remaining, "inventory-v3.chest.last-stored", "Stored {0} resource stacks");
            Refresh();
            return result;
        }

        private void Record(InventoryChestGrid from, InventoryChestGrid to, string item, int quantity)
        {
            if (lastMove == null) return;
            InventoryUIKit.SetColor(lastMove, P.Text(theme));
            lastMove.text = from == to
                ? InventoryLocalization.Format("inventory-v3.chest.last-moved", "Moved {0} ×{1}", item, quantity)
                : to == InventoryChestGrid.Chest
                    ? InventoryLocalization.Format("inventory-v3.chest.last-stored-item", "Stored {0} ×{1}", item, quantity)
                    : InventoryLocalization.Format("inventory-v3.chest.last-took-item", "Took {0} ×{1}", item, quantity);
        }

        private void RecordBulk(InventoryOperationResult result, int moved, int remaining, string key, string fallback)
        {
            if (lastMove == null) return;
            if (!result.Succeeded)
            {
                InventoryUIKit.SetColor(lastMove, P.Loss(theme));
                lastMove.text = result.Message;
                return;
            }
            string text = InventoryLocalization.Format(key, fallback, moved);
            if (remaining > 0)
                text += "\n" + InventoryLocalization.Format("inventory-v3.chest.stayed", "{0} stayed · no room", remaining);
            InventoryUIKit.SetColor(lastMove, remaining > 0 ? P.Loss(theme) : P.Text(theme));
            lastMove.text = text;
        }

        // ─── Drawing ──────────────────────────────────────────────────────────────────────────────────────────────

        public override void Refresh()
        {
            InventoryContainer player = PlayerContainer;
            InventoryContainer chest = ChestContainer;
            if (player == null || chest == null) return;
            if (player != watchedPlayer || chest != watchedChest) Watch();

            bool rebuilt = EnsureCells(playerCells, playerContent, InventoryChestGrid.Player, player.Capacity);
            rebuilt |= EnsureCells(chestCells, chestContent, InventoryChestGrid.Chest, chest.Capacity);
            if (rebuilt) Wire();

            int selectedPlayer = SelectedIndex(InventoryChestGrid.Player);
            int selectedChest = SelectedIndex(InventoryChestGrid.Chest);
            for (int i = 0; i < playerCells.Count; i++)
                Bind(playerCells[i], player.GetSlot(i), features.Inventory.IsEquippedAt(i),
                    side == InventoryChestGrid.Player && i == selectedPlayer, carrying && carryGrid == InventoryChestGrid.Player && carryIndex == i);
            for (int i = 0; i < chestCells.Count; i++)
                Bind(chestCells[i], chest.GetSlot(i), false,
                    side == InventoryChestGrid.Chest && i == selectedChest, carrying && carryGrid == InventoryChestGrid.Chest && carryIndex == i);

            string chestName = ChestName();
            if (window != null)
            {
                window.SetTitle(chestName);
                InventoryChestCoordinator coordinator = features.ChestCoordinator;
                string id = coordinator != null && coordinator.ActiveChest != null ? coordinator.ActiveChest.ChestId : null;
                window.SetSubtitle(string.IsNullOrEmpty(id)
                    ? InventoryLocalization.Format("inventory-v3.chest.subtitle", "Chest · {0} / {1}", chest.OccupiedSlotCount, chest.Capacity)
                    : InventoryLocalization.Format("inventory-v3.chest.subtitle-id", "Chest · {0} / {1} · saved as {2}", chest.OccupiedSlotCount, chest.Capacity, id));
            }
            if (playerLabel != null)
                playerLabel.text = InventoryLocalization.Format("inventory-v3.chest.backpack", "Backpack · {0} / {1}", player.OccupiedSlotCount, player.Capacity);
            if (chestLabel != null)
                chestLabel.text = InventoryLocalization.Format("inventory-v3.chest.contents", "{0} · {1} / {2}", chestName, chest.OccupiedSlotCount, chest.Capacity);
            if (carryText != null)
            {
                float max = features.Inventory.MaxCarryWeight;
                float weight = features.Inventory.CarryWeight;
                carryText.text = max > 0f
                    ? InventoryLocalization.Format("inventory-v3.chest.carry", "Carry {0:0.#} / {1:0.#} kg", weight, max)
                    : InventoryLocalization.Format("inventory-v3.chest.carry-unlimited", "Carry {0:0.#} kg", weight);
                InventoryUIKit.SetColor(carryText, max > 0f && weight > max ? P.Loss(theme) : P.Muted(theme));
            }

            if (takeAll != null) takeAll.Interactable = chest.OccupiedSlotCount > 0;
            if (storeResources != null) storeResources.Interactable = HasResources(player);
            if (takeAll != null && storeResources != null)
            {
                Selectable left = playerCells.Count > 0 ? Button(playerCells[Mathf.Clamp(selectedPlayer, 0, playerCells.Count - 1)]) : null;
                Selectable right = chestCells.Count > 0 ? Button(chestCells[Mathf.Clamp(selectedChest, 0, chestCells.Count - 1)]) : null;
                SetNavigation(takeAll.button, null, storeResources.button, left, right);
                SetNavigation(storeResources.button, takeAll.button, null, left, right);
            }

            InventorySlotState focused = SlotAt(side, SelectedIndex(side));
            bool hasFocus = focused != null && !focused.IsEmpty;
            if (focusName != null)
            {
                focusName.text = hasFocus ? focused.Definition.DisplayName : InventoryLocalization.Get("inventory-v3.chest.empty-slot", "Empty slot");
                InventoryUIKit.SetColor(focusName, hasFocus ? P.Rarity(theme, focused.Definition.Rarity) : P.Muted(theme));
            }
            if (focusFacts != null)
            {
                focusFacts.text = !hasFocus ? string.Empty
                    : carrying ? InventoryLocalization.Get("inventory-v3.chest.carrying", "Carrying · choose a slot")
                    : !focused.Definition.Stackable
                        ? InventoryLocalization.Format("inventory-v3.chest.whole", "×{0} · {1:0.#} kg · moves whole", focused.Quantity, focused.Definition.Weight * focused.Quantity)
                        : InventoryLocalization.Format("inventory-v3.chest.moves", "×{0} · {1:0.#} kg · moves {2}", focused.Quantity,
                            focused.Definition.Weight * focused.Quantity, QuantityFor(focused) > 0 ? QuantityFor(focused) : focused.Quantity);
            }
        }

        private void Bind(InventoryChestCell cell, InventorySlotState state, bool equipped, bool selected, bool carried)
        {
            if (cell == null || cell.Visual == null) return;
            cell.Visual.Bind(InventoryKitSlotData.From(state, equipped, theme, cell.Visual.modifications));
            cell.Visual.SetSelected(selected || carried);
            cell.Visual.SetHovered(carried);
            if (cell.Visual.selection != null && carried) InventoryUIKit.SetColor(cell.Visual.selection, P.Gain(theme));
            else if (cell.Visual.selection != null) InventoryUIKit.SetColor(cell.Visual.selection, P.Accent(theme));
        }

        private bool EnsureCells(List<InventoryChestCell> cells, RectTransform content, InventoryChestGrid grid, int count)
        {
            if (content == null) return false;
            bool changed = false;
            while (cells.Count < count)
            {
                int number = cells.Count + 1;
                InventoryKitSlot slot = InventoryUIKit.Slot(content, theme, CellSize, (grid == InventoryChestGrid.Player ? "Backpack " : "Chest ") + number,
                    grid == InventoryChestGrid.Player ? InventoryUIIds.ChestPlayerSlot(number) : InventoryUIIds.ChestSlot(number));
                var cell = slot.gameObject.AddComponent<InventoryChestCell>();
                cell.Configure(this, grid, cells.Count);
                cells.Add(cell);
                changed = true;
            }
            if (cells.Count > count)
            {
                for (int i = count; i < cells.Count; i++) if (cells[i] != null) Destroy(cells[i].gameObject);
                cells.RemoveRange(count, cells.Count - count);
                changed = true;
            }
            return changed;
        }

        // Grid-aware explicit navigation: the backpack's right edge and the chest's left edge lead to the centre column.
        private void Wire()
        {
            Selectable centre = takeAll != null ? takeAll.button : null;
            WireGrid(playerCells, null, centre);
            WireGrid(chestCells, centre, null);
        }

        private static void WireGrid(List<InventoryChestCell> cells, Selectable leftEdge, Selectable rightEdge)
        {
            int count = cells.Count;
            for (int i = 0; i < count; i++)
            {
                int column = i % Columns;
                Selectable up = i - Columns >= 0 ? Button(cells[i - Columns]) : null;
                Selectable down = i + Columns < count ? Button(cells[i + Columns]) : null;
                Selectable left = column > 0 ? Button(cells[i - 1]) : leftEdge;
                Selectable right = column < Columns - 1 && i + 1 < count ? Button(cells[i + 1]) : rightEdge;
                SetNavigation(Button(cells[i]), up, down, left, right);
            }
        }

        private static void SetNavigation(Selectable target, Selectable up, Selectable down, Selectable left, Selectable right)
        {
            if (target == null) return;
            target.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = up,
                selectOnDown = down,
                selectOnLeft = left,
                selectOnRight = right
            };
        }

        private static Selectable Button(InventoryChestCell cell) => cell != null ? cell.GetComponent<Button>() : null;

        private int SelectedIndex(InventoryChestGrid grid) =>
            features == null ? 0 : grid == InventoryChestGrid.Player ? features.SelectedPlayerChestSlot : features.SelectedChestSlot;

        /// <summary>The item in a cell for its tooltip, or null when the cell is empty.</summary>
        public InventorySlotState TooltipSlot(InventoryChestGrid grid, int index)
        {
            InventorySlotState slot = SlotAt(grid, index);
            return slot != null && !slot.IsEmpty ? slot : null;
        }

        private InventorySlotState SlotAt(InventoryChestGrid grid, int index)
        {
            InventoryContainer container = grid == InventoryChestGrid.Player ? PlayerContainer : ChestContainer;
            return container != null && index >= 0 && index < container.Capacity ? container.GetSlot(index) : null;
        }

        private static bool HasResources(InventoryContainer container)
        {
            for (int i = 0; i < container.Capacity; i++)
            {
                InventorySlotState slot = container.GetSlot(i);
                if (slot != null && !slot.IsEmpty && slot.Definition.Category == InventoryItemCategory.Resource) return true;
            }
            return false;
        }

        private string ChestName()
        {
            InventoryChestCoordinator coordinator = features != null ? features.ChestCoordinator : null;
            InventoryChest active = coordinator != null ? coordinator.ActiveChest : null;
            if (active != null)
            {
                foreach (InventoryWorldInteractable interactable in active.GetComponents<InventoryWorldInteractable>())
                    if (interactable != null && interactable.Chest == active && !string.IsNullOrWhiteSpace(interactable.Title) && interactable.Title != "Interact")
                        return interactable.Title;
                return active.gameObject.name;
            }
            return InventoryLocalization.Get("inventory-v3.chest.default-name", "Wooden Chest");
        }

        protected override IEnumerable<InventoryPromptEntry> Prompts()
        {
            yield return new InventoryPromptEntry("carry", InventoryLocalization.Get("inventory-v3.prompt.carry", "Carry"), "Enter", "A",
                InventoryPromptGlyphStyle.FaceSouth).WithCommands(InventoryInputCommand.Submit);
            yield return new InventoryPromptEntry("transfer", InventoryLocalization.Get("inventory-v3.prompt.transfer", "Quick transfer"), "L Shift", "X",
                InventoryPromptGlyphStyle.FaceWest).WithCommands(InventoryInputCommand.QuickTransfer);
            yield return new InventoryPromptEntry("take-all", InventoryLocalization.Get("inventory-v3.prompt.take-all", "Take all"), "F", "Y",
                InventoryPromptGlyphStyle.FaceNorth).WithCommands(InventoryInputCommand.FocusActions);
            yield return new InventoryPromptEntry("amount", InventoryLocalization.Get("inventory-v3.prompt.amount", "Amount"), "[ ]", "LT RT",
                InventoryPromptGlyphStyle.Shoulder).WithCommands(InventoryInputCommand.PreviousPage, InventoryInputCommand.NextPage);
            yield return new InventoryPromptEntry("side", InventoryLocalization.Get("inventory-v3.prompt.side", "Switch side"), "Q E", "LB RB",
                InventoryPromptGlyphStyle.Shoulder).WithCommands(InventoryInputCommand.PreviousTab, InventoryInputCommand.NextTab);
            yield return new InventoryPromptEntry("close", InventoryLocalization.Get("inventory-v3.prompt.close", "Close"), "Esc", "B",
                InventoryPromptGlyphStyle.FaceEast).WithCommands(InventoryInputCommand.Cancel);
        }

        // ─── Builder ──────────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Builds the chest screen into a screen layer. Cells are created at runtime to match each chest's capacity.</summary>
        public static InventoryChestScreen Build(RectTransform layer, InventoryUITheme theme)
        {
            RectTransform root = InventoryUIKit.Rect("Chest", layer);
            float width = 34f + GridWidth + 24f + CentreWidth + 24f + GridWidth + 34f;
            InventoryKitWindow window = InventoryUIKit.Window(root, theme, "inventory-v3.chest.title", "Chest", new Vector2(width, 860f), InventoryUIIds.ChestWindow);
            var screen = root.gameObject.AddComponent<InventoryChestScreen>();
            screen.window = window;
            RectTransform body = window.body;

            screen.carryText = InventoryUIKit.Text(window.headerRight, "Carry", 19f, P.Muted(theme), theme, TextAlignmentOptions.MidlineRight);
            InventoryUIKit.Fixed(screen.carryText.gameObject, 236f, 40f);

            float playerLeft = 34f;
            float centreLeft = playerLeft + GridWidth + 24f;
            float chestLeft = centreLeft + CentreWidth + 24f;
            screen.playerContent = BuildGrid(body, theme, "Backpack", playerLeft, InventoryUIIds.ChestPlayerGrid, out screen.playerLabel);
            screen.chestContent = BuildGrid(body, theme, "Chest Grid", chestLeft, InventoryUIIds.ChestGrid, out screen.chestLabel);

            // Centre column.
            RectTransform centre = InventoryUIKit.Rect("Centre", body);
            InventoryUIKit.Anchor(centre, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(centreLeft, 16f), new Vector2(centreLeft + CentreWidth, -12f));
            TMP_Text amountLabel = InventoryUIKit.Eyebrow(centre, "Amount Label", "inventory-v3.chest.amount", "Move amount", theme);
            InventoryUIKit.Anchor(amountLabel.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -40f), Vector2.zero);
            screen.amount = InventoryUIKit.Segmented(centre, theme,
                new[] { "inventory-v3.chest.amount-one", "inventory-v3.chest.amount-half", "inventory-v3.chest.amount-all" },
                new[] { "1", "Half", "All" }, 46f, InventoryUIIds.ChestAmount);
            InventoryUIKit.Anchor((RectTransform)screen.amount.transform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -92f), new Vector2(0f, -46f));
            // LT / RT change the amount; the switch stays out of the navigation graph so focus moves grid → buttons → grid.
            Object.DestroyImmediate(screen.amount.GetComponent<InventoryUINavigationGroup>());
            foreach (InventoryKitButton option in screen.amount.options) option.button.navigation = new Navigation { mode = Navigation.Mode.None };
            TMP_Text whole = InventoryUIKit.Label(centre, "Whole Note", "inventory-v3.chest.whole-note", "Tools and armour move whole.", 16f,
                P.Muted(theme), theme, TextAlignmentOptions.TopLeft);
            InventoryUIKit.Anchor(whole.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -130f), new Vector2(0f, -100f));

            screen.takeAll = InventoryUIKit.Button(centre, "Take All", "inventory-v3.chest.take-all", "Take all", InventoryKitButtonRole.Primary, theme,
                CentreWidth, 56f, InventoryUIIds.ChestTakeAll, 20f);
            InventoryUIKit.Anchor((RectTransform)screen.takeAll.transform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -210f), new Vector2(0f, -154f));
            screen.storeResources = InventoryUIKit.Button(centre, "Store Resources", "inventory-v3.chest.store-resources", "Store resources",
                InventoryKitButtonRole.Secondary, theme, CentreWidth, 56f, InventoryUIIds.ChestStoreResources, 20f);
            InventoryUIKit.Anchor((RectTransform)screen.storeResources.transform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -276f), new Vector2(0f, -220f));

            InventoryUIKit.Rule(centre, theme, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -301f), new Vector2(0f, -300f));
            TMP_Text lastLabel = InventoryUIKit.Eyebrow(centre, "Last Move Label", "inventory-v3.chest.last-move", "Last move", theme);
            InventoryUIKit.Anchor(lastLabel.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -350f), new Vector2(0f, -318f));
            screen.lastMove = InventoryUIKit.Text(centre, "Last Move", 18f, P.Text(theme), theme, TextAlignmentOptions.TopLeft);
            screen.lastMove.textWrappingMode = TextWrappingModes.Normal;
            InventoryUIKit.Anchor(screen.lastMove.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -450f), new Vector2(0f, -356f));
            InventoryUIKit.Id(screen.lastMove, InventoryUIIds.ChestLastMove);

            InventoryUIKit.Rule(centre, theme, Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 150f), new Vector2(0f, 151f));
            TMP_Text focusLabel = InventoryUIKit.Eyebrow(centre, "Focus Label", "inventory-v3.chest.selected", "Selected", theme);
            InventoryUIKit.Anchor(focusLabel.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 104f), new Vector2(0f, 136f));
            screen.focusName = InventoryUIKit.Truncate(InventoryUIKit.Text(centre, "Focus Name", 21f, P.Text(theme), theme, TextAlignmentOptions.TopLeft, true));
            InventoryUIKit.Anchor(screen.focusName.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 66f), new Vector2(0f, 100f));
            screen.focusFacts = InventoryUIKit.Text(centre, "Focus Facts", 16f, P.Muted(theme), theme, TextAlignmentOptions.TopLeft);
            screen.focusFacts.textWrappingMode = TextWrappingModes.Normal;
            InventoryUIKit.Anchor(screen.focusFacts.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 62f));

            root.gameObject.SetActive(false);
            return screen;
        }

        private static RectTransform BuildGrid(RectTransform body, InventoryUITheme theme, string name, float left, string id, out TMP_Text label)
        {
            RectTransform area = InventoryUIKit.Rect(name, body);
            InventoryUIKit.Anchor(area, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(left, 16f), new Vector2(left + GridWidth, -12f));
            label = InventoryUIKit.Truncate(InventoryUIKit.Text(area, "Label", 19f, P.Muted(theme), theme, TextAlignmentOptions.MidlineLeft, true));
            InventoryUIKit.Anchor(label.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -40f), Vector2.zero);
            ScrollRect scroll = InventoryUIKit.ScrollArea(area, "Scroll", theme, out RectTransform content);
            InventoryUIKit.Anchor((RectTransform)scroll.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, -48f));
            InventoryUIKit.Grid(content.gameObject, CellSize, CellGap, Columns);
            InventoryUIKit.Id(content, id);
            return content;
        }
    }
}
