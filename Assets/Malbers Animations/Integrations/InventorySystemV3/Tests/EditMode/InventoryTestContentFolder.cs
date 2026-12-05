using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;
using UnityEditor;

/// <summary>
/// Runs once around every EditMode test (no namespace, so it covers the whole assembly). Tests create and copy content
/// through the Helper, which writes into the project's content folder (for example the project's own copies of shipped
/// catalogs), so for the run the content folder is a temporary one that is deleted afterwards.
/// </summary>
[SetUpFixture]
public sealed class InventoryTestContentFolder
{
    private const string Parent = "Assets/Malbers Animations/Integrations/InventorySystemV3/Tests/EditMode";
    private const string Folder = Parent + "/__ContentTmp";
    private string previous;

    [OneTimeSetUp]
    public void UseTemporaryContentFolder()
    {
        previous = InventoryV3HelperSettings.instance.ContentFolder;
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(Parent, "__ContentTmp");
        InventoryV3HelperSettings.instance.ContentFolder = Folder;
    }

    [OneTimeTearDown]
    public void RestoreContentFolder()
    {
        InventoryV3HelperSettings.instance.ContentFolder = previous;
        if (AssetDatabase.IsValidFolder(Folder)) AssetDatabase.DeleteAsset(Folder);
        InventoryV3ContentRegistrations.Invalidate();
    }
}
