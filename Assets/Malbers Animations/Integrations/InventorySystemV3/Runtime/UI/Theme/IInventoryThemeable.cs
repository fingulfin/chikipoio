namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// A component that holds a theme and colours itself from its state (selected, disabled, rarity, and so on). An
    /// <see cref="InventoryThemeScope"/> calls <see cref="ApplyTheme"/> when its theme changes; the component stores the
    /// theme and recolours from its current state. Every component with a theme field implements this.
    /// </summary>
    public interface IInventoryThemeable
    {
        void ApplyTheme(InventoryUITheme theme);
    }

    /// <summary>
    /// A screen or controller that rebuilds its content from data. Scopes call these after every other themeable, so a
    /// screen's refresh has the final word over colours its children set from state.
    /// </summary>
    public interface IInventoryThemeScreen : IInventoryThemeable
    {
    }
}
