using System;

namespace MalbersAnimations.InventorySystem.V3.Editor
{
    /// <summary>
    /// The inspector bases used before the Malbers-style restyle, kept so custom editors written against them still
    /// compile. Each maps its old header onto the description bar and draws <see cref="DrawContent"/> as a single page.
    /// </summary>
    [Obsolete("Derive from InventoryV3Inspector instead. This base will be removed in a later major version.")]
    public abstract class InventoryV3LegacyEditorBase : InventoryV3Inspector
    {
        protected abstract string HeaderTitle { get; }
        protected virtual string HeaderSubtitle => null;
        protected abstract void DrawContent();

        protected override string Description => HeaderTitle;
        protected override void DrawTab(int tab) => Group(DrawContent);

        protected void Property(string name, string label = null) => Field(name, label);
        protected void DrawProperty(string name, string label = null) => Field(name, label);
    }

#pragma warning disable CS0618
    [Obsolete("Derive from InventoryV3Inspector instead.")]
    public abstract class InventoryV3ComponentEditorBase : InventoryV3LegacyEditorBase
    {
        protected override InventoryV3ValidationResult Validate(UnityEngine.Object value) => InventoryV3CoreValidationService.Validate(value);
    }

    [Obsolete("Derive from InventoryV3Inspector instead.")]
    public abstract class InventoryV3ContentEditorBase : InventoryV3LegacyEditorBase
    {
        protected override InventoryV3ValidationResult Validate(UnityEngine.Object value) => InventoryV3ContentValidationService.Validate(value);
    }

    [Obsolete("Derive from InventoryV3Inspector instead.")]
    public abstract class InventoryV3PresentationEditorBase : InventoryV3LegacyEditorBase
    {
        protected override InventoryV3ValidationResult Validate(UnityEngine.Object value) => InventoryV3PresentationValidationService.Validate(value);
    }

    [Obsolete("Derive from InventoryV3Inspector instead.")]
    public abstract class InventoryV3ControllerEditorBase : InventoryV3PresentationEditorBase { }

    [Obsolete("Derive from InventoryV3Inspector instead.")]
    public abstract class InventoryV3PeripheralEditorBase : InventoryV3LegacyEditorBase
    {
        protected override InventoryV3ValidationResult Validate(UnityEngine.Object value) => InventoryV3PeripheralValidationService.Validate(value);
    }
#pragma warning restore CS0618
}
