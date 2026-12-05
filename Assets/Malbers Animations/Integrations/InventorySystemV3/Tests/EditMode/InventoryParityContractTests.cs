using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryParityContractTests
    {
        private const string AuditPath =
            "Assets/_InventoryV3Dev/Docs/V2_V3_FULL_PARITY_AUDIT.md";
        private const string ContractsPath =
            "Assets/_InventoryV3Dev/Docs/V3_PRODUCT_CONTRACTS.md";

        private static readonly Regex MatrixRow = new Regex(
            @"^\|\s*(?<id>[A-KWU]\d{2})\s*\|\s*(?<capability>[^|]+)\|\s*\*\*(?<status>[^*]+)\*\*\s*\|\s*(?<evidence>[^|]+)\|\s*$",
            RegexOptions.Multiline | RegexOptions.CultureInvariant);

        [Test]
        public void Audit_EveryFeatureRowHasAUniqueAcceptanceIdentityAndTrackableStatus()
        {
            string audit = LoadText(AuditPath);
            MatchCollection rows = MatrixRow.Matches(audit);
            Assert.That(rows.Count, Is.GreaterThanOrEqualTo(354),
                "The product-contract baseline unexpectedly lost feature rows.");

            var ids = new HashSet<string>();
            var allowedStatuses = new HashSet<string>
            {
                "Match", "Improved", "Partial", "Missing", "Unverified"
            };

            foreach (Match row in rows)
            {
                string id = "PAR-" + row.Groups["id"].Value;
                Assert.That(ids.Add(id), Is.True, $"Duplicate acceptance identity '{id}'.");
                Assert.That(row.Groups["capability"].Value.Trim(), Is.Not.Empty, $"{id} has no behavior contract.");
                Assert.That(row.Groups["evidence"].Value.Trim(), Is.Not.Empty, $"{id} has no acceptance evidence/target.");
                Assert.That(allowedStatuses, Does.Contain(row.Groups["status"].Value.Trim()),
                    $"{id} uses an undecided or unsupported tracking status.");
            }
        }

        [Test]
        public void Contracts_AllAcceptedDecisionsAreVersionedAndMappedToParityCases()
        {
            string contracts = LoadText(ContractsPath);
            Assert.That(contracts, Does.Contain("**Decision status:** Accepted"));
            Assert.That(contracts, Does.Contain("**Contract version:** 1.2"));

            for (int index = 1; index <= 11; index++)
            {
                string contractId = $"CTR-{index:000}";
                Assert.That(contracts, Does.Contain("## " + contractId),
                    $"Accepted product contract {contractId} is missing.");
            }

            Assert.That(contracts, Does.Contain("PAR-A04"));
            Assert.That(contracts, Does.Contain("PAR-D08"));
            Assert.That(contracts, Does.Contain("PAR-K23"));
            Assert.That(contracts, Does.Contain("PAR-W01"));
            Assert.That(contracts, Does.Contain("PAR-U01"));
        }

        [Test]
        public void Audit_ContainsNoUndecidedChangedOrDefectStatuses()
        {
            string audit = LoadText(AuditPath);
            Assert.That(audit, Does.Not.Contain("| **Changed** |"));
            Assert.That(audit, Does.Not.Contain("| **Do not port** |"));
            Assert.That(audit, Does.Not.Contain("| **Do not port as-is** |"));
        }

        private static string LoadText(string path)
        {
            TextAsset asset = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            // Internal documents live in the development project only; they aren't shipped.
            if (asset == null) Assert.Ignore($"Internal document not in this project: {path}");
            return asset.text;
        }
    }
}
