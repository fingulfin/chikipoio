using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MalbersAnimations.InventorySystem.V3.Editor;
using NUnit.Framework;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>The production UI's text goes through the localisation API, and the string table can be exported.</summary>
    public sealed class InventoryLocalizationTests
    {
        private const string Root = "Assets/Malbers Animations/Integrations/InventorySystemV3/Runtime/UI/";

        // Visible text set from a literal that contains words, outside the localisation API.
        private static readonly Regex LiteralText = new Regex(
            "(\\.text\\s*=\\s*|SetLabel\\(|SetTitle\\(|SetSubtitle\\(|SetTrailing\\()\\$?\"([^\"]*)\"", RegexOptions.CultureInvariant);

        [Test]
        public void ProductionScreens_SetVisibleTextOnlyThroughLocalization()
        {
            var offenders = new List<string>();
            foreach (string folder in new[] { "Screens", "Kit" })
            foreach (string file in Directory.GetFiles(Root + folder, "*.cs"))
            {
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (line.Contains("InventoryLocalization.")) continue;
                    foreach (Match match in LiteralText.Matches(line))
                    {
                        // Placeholders and formats ({0}, {price:N0}) are data, not words.
                        string words = Regex.Replace(match.Groups[2].Value, "\\{[^}]*\\}", string.Empty);
                        if (Regex.IsMatch(words, "[A-Za-z]{2,}")) offenders.Add($"{Path.GetFileName(file)}:{i + 1}: {line.Trim()}");
                    }
                }
            }
            Assert.That(offenders, Is.Empty, "Use InventoryLocalization for visible text:\n" + string.Join("\n", offenders));
        }

        [Test]
        public void StringTable_CollectsEveryKeyWithOneEnglishFallback()
        {
            List<InventoryV3StringTableExport.Entry> entries = InventoryV3StringTableExport.Collect();
            Assert.That(entries.Select(entry => entry.Key).Distinct().Count(), Is.GreaterThan(200));
            Assert.That(entries.Any(entry => entry.Key == "inventory-v3.chest.take-all"), Is.True);
            List<string> conflicts = InventoryV3StringTableExport.Conflicts(entries);
            Assert.That(conflicts, Is.Empty, "A key must have one English text:\n" + string.Join("\n", conflicts));
        }

        [Test]
        public void PickupCard_ShowsRarityCategoryStackWeightAndDurability()
        {
            var item = UnityEngine.ScriptableObject.CreateInstance<InventoryItemDefinition>();
            try
            {
                var serialized = new UnityEditor.SerializedObject(item);
                serialized.FindProperty("maxDurability").intValue = 100;
                serialized.FindProperty("weight").floatValue = 2f;
                serialized.FindProperty("rarity").intValue = (int)InventoryItemRarity.Rare;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                string facts = InventoryWorldPromptLabel.Facts(item, 2, 72);
                StringAssert.StartsWith("Rare · ", facts);
                StringAssert.Contains("4 kg", facts, "Weight is for the whole stack.");
                StringAssert.EndsWith("72 / 100", facts);
                Assert.That(InventoryWorldPromptLabel.Facts(item, 1, -1), Does.Not.Contain("/"), "No durability, no durability fact.");
            }
            finally { UnityEngine.Object.DestroyImmediate(item); }
        }

        [Test]
        public void PseudoLocalization_LengthensTextAndKeepsPlaceholders()
        {
            bool before = InventoryLocalization.Pseudo;
            try
            {
                InventoryLocalization.Pseudo = true;
                string text = InventoryLocalization.Format("inventory-v3.tests.pseudo", "Sell {0} items", 3);
                StringAssert.StartsWith("[", text);
                StringAssert.Contains("3", text, "The placeholder is still filled.");
                Assert.That(text.Length, Is.GreaterThanOrEqualTo((int)("Sell 3 items".Length * 1.3f)));
                Assert.That(InventoryLocalization.PseudoLocalize("<b>Buy</b>"), Does.Contain("<b>").And.Contain("</b>"));
            }
            finally { InventoryLocalization.Pseudo = before; }
        }
    }
}
