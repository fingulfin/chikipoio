using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    public sealed class InventoryNavigationTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in created) Object.DestroyImmediate(o);
            created.Clear();
        }

        private Button[] BuildGroup(int count, int columns, InventoryUINavigationLayout layout,
            bool wrap = false, bool trap = false)
        {
            var root = new GameObject("NavGroup", typeof(RectTransform));
            created.Add(root);
            var buttons = new Button[count];
            for (int i = 0; i < count; i++)
            {
                var item = new GameObject("Item" + i, typeof(RectTransform), typeof(Button));
                item.transform.SetParent(root.transform, false);
                buttons[i] = item.GetComponent<Button>();
            }

            InventoryUINavigationGroup group = root.AddComponent<InventoryUINavigationGroup>();
            group.EditorConfigure(layout, columns, null, wrap, trap);
            group.Rebuild();
            return buttons;
        }

        [Test]
        public void Grid_LinksRowsAndColumnsExplicitlyWithoutWrap()
        {
            // 6 items, 3 columns => [0 1 2] / [3 4 5]
            Button[] b = BuildGroup(6, 3, InventoryUINavigationLayout.Grid);

            Assert.That(b[0].navigation.mode, Is.EqualTo(Navigation.Mode.Explicit));
            Assert.That(b[0].navigation.selectOnRight, Is.EqualTo(b[1]));
            Assert.That(b[1].navigation.selectOnLeft, Is.EqualTo(b[0]));
            Assert.That(b[0].navigation.selectOnDown, Is.EqualTo(b[3]));
            Assert.That(b[3].navigation.selectOnUp, Is.EqualTo(b[0]));
            Assert.That(b[4].navigation.selectOnUp, Is.EqualTo(b[1]));

            // Edges hand off to nothing (no external neighbour, no wrap).
            Assert.That(b[0].navigation.selectOnUp, Is.Null);
            Assert.That(b[0].navigation.selectOnLeft, Is.Null);
            Assert.That(b[2].navigation.selectOnRight, Is.Null);
            Assert.That(b[5].navigation.selectOnDown, Is.Null);
        }

        [Test]
        public void VerticalList_LinksUpAndDownOnly()
        {
            Button[] b = BuildGroup(3, 1, InventoryUINavigationLayout.VerticalList);

            Assert.That(b[0].navigation.selectOnDown, Is.EqualTo(b[1]));
            Assert.That(b[1].navigation.selectOnUp, Is.EqualTo(b[0]));
            Assert.That(b[2].navigation.selectOnDown, Is.Null);
            Assert.That(b[0].navigation.selectOnLeft, Is.Null);
            Assert.That(b[0].navigation.selectOnRight, Is.Null);
        }

        [Test]
        public void HorizontalRow_LinksLeftAndRightOnly()
        {
            Button[] b = BuildGroup(3, 1, InventoryUINavigationLayout.HorizontalRow);

            Assert.That(b[0].navigation.selectOnRight, Is.EqualTo(b[1]));
            Assert.That(b[1].navigation.selectOnLeft, Is.EqualTo(b[0]));
            Assert.That(b[2].navigation.selectOnRight, Is.Null);
            Assert.That(b[0].navigation.selectOnUp, Is.Null);
            Assert.That(b[0].navigation.selectOnDown, Is.Null);
        }

        [Test]
        public void Rebuild_SkipsInactiveAndNonInteractableControls()
        {
            Button[] b = BuildGroup(4, 1, InventoryUINavigationLayout.VerticalList);
            // Disable the second control and rebuild: 0 should link straight to 2.
            b[1].gameObject.SetActive(false);
            b[0].transform.parent.GetComponent<InventoryUINavigationGroup>().Rebuild();

            Assert.That(b[0].navigation.selectOnDown, Is.EqualTo(b[2]));
            Assert.That(b[2].navigation.selectOnUp, Is.EqualTo(b[0]));
        }

        [Test]
        public void GridWrap_PreservesColumnAcrossUnevenRows()
        {
            Button[] b = BuildGroup(5, 3, InventoryUINavigationLayout.Grid);
            InventoryUINavigationGroup group = b[0].GetComponentInParent<InventoryUINavigationGroup>();
            group.EditorConfigure(InventoryUINavigationLayout.Grid, 3, null, true);
            group.Rebuild();

            Assert.That(b[0].navigation.selectOnUp, Is.EqualTo(b[3]));
            Assert.That(b[1].navigation.selectOnUp, Is.EqualTo(b[4]));
            Assert.That(b[2].navigation.selectOnUp, Is.EqualTo(b[2]),
                "A missing final-row column should retain the only valid control in that column.");
        }

        [Test]
        public void TrappedGridWithWrap_IgnoresFixedAndMappedExits()
        {
            // [0 1 2] / [3 4] — every outer edge must cycle inside this group even when exits are configured.
            Button[] b = BuildGroup(5, 3, InventoryUINavigationLayout.Grid, true, true);
            Button[] external = BuildGroup(4, 2, InventoryUINavigationLayout.Grid);
            InventoryUINavigationGroup group = b[0].GetComponentInParent<InventoryUINavigationGroup>();
            InventoryUINavigationGroup externalGroup = external[0].GetComponentInParent<InventoryUINavigationGroup>();
            group.SetExternalNeighbours(external[0], external[1], external[2], external[3]);
            group.SetExternalGroups(externalGroup, externalGroup, externalGroup, externalGroup);
            group.Rebuild();

            Assert.That(group.TrapNavigation, Is.True);
            Assert.That(b[0].navigation.selectOnUp, Is.EqualTo(b[3]));
            Assert.That(b[3].navigation.selectOnDown, Is.EqualTo(b[0]));
            Assert.That(b[0].navigation.selectOnLeft, Is.EqualTo(b[2]));
            Assert.That(b[2].navigation.selectOnRight, Is.EqualTo(b[0]));
            Assert.That(b[4].navigation.selectOnRight, Is.EqualTo(b[3]));
        }

        [Test]
        public void TrappedGridWithoutWrap_StopsAtEdgesInsteadOfUsingExits()
        {
            Button[] b = BuildGroup(4, 2, InventoryUINavigationLayout.Grid, false, true);
            Button[] external = BuildGroup(4, 2, InventoryUINavigationLayout.Grid);
            InventoryUINavigationGroup group = b[0].GetComponentInParent<InventoryUINavigationGroup>();
            InventoryUINavigationGroup externalGroup = external[0].GetComponentInParent<InventoryUINavigationGroup>();
            group.SetExternalNeighbours(external[0], external[1], external[2], external[3]);
            group.SetExternalGroups(externalGroup, externalGroup, externalGroup, externalGroup);
            group.Rebuild();

            Assert.That(b[0].navigation.selectOnUp, Is.Null);
            Assert.That(b[0].navigation.selectOnLeft, Is.Null);
            Assert.That(b[1].navigation.selectOnRight, Is.Null);
            Assert.That(b[3].navigation.selectOnDown, Is.Null);
        }

        [Test]
        public void TrappedGrid_RebuildsAClosedGraphFromEnabledControlsOnly()
        {
            Button[] b = BuildGroup(6, 2, InventoryUINavigationLayout.Grid, true, true);
            b[1].gameObject.SetActive(false);
            b[4].interactable = false;
            InventoryUINavigationGroup group = b[0].GetComponentInParent<InventoryUINavigationGroup>();
            group.Rebuild();

            var enabled = new HashSet<Selectable>(group.Items);
            Assert.That(enabled, Is.EquivalentTo(new Selectable[] { b[0], b[2], b[3], b[5] }));
            foreach (Selectable selectable in enabled)
            {
                Navigation navigation = selectable.navigation;
                Assert.That(enabled.Contains(navigation.selectOnUp), Is.True, selectable.name + " Up escaped the trap.");
                Assert.That(enabled.Contains(navigation.selectOnDown), Is.True, selectable.name + " Down escaped the trap.");
                Assert.That(enabled.Contains(navigation.selectOnLeft), Is.True, selectable.name + " Left escaped the trap.");
                Assert.That(enabled.Contains(navigation.selectOnRight), Is.True, selectable.name + " Right escaped the trap.");
            }
        }

        [Test]
        public void TrappedWrappedGroup_WithOneEnabledControlCyclesToItself()
        {
            Button[] b = BuildGroup(3, 1, InventoryUINavigationLayout.HorizontalRow, true, true);
            b[1].interactable = false;
            b[2].gameObject.SetActive(false);
            InventoryUINavigationGroup group = b[0].GetComponentInParent<InventoryUINavigationGroup>();
            group.Rebuild();

            Assert.That(b[0].navigation.selectOnUp, Is.EqualTo(b[0]));
            Assert.That(b[0].navigation.selectOnDown, Is.EqualTo(b[0]));
            Assert.That(b[0].navigation.selectOnLeft, Is.EqualTo(b[0]));
            Assert.That(b[0].navigation.selectOnRight, Is.EqualTo(b[0]));
        }

        [Test]
        public void PairedVerticalGroups_MapTheSameVisibleIndexAcrossPanes()
        {
            Button[] left = BuildGroup(4, 1, InventoryUINavigationLayout.VerticalList);
            Button[] right = BuildGroup(4, 1, InventoryUINavigationLayout.VerticalList);
            InventoryUINavigationGroup leftGroup = left[0].GetComponentInParent<InventoryUINavigationGroup>();
            InventoryUINavigationGroup rightGroup = right[0].GetComponentInParent<InventoryUINavigationGroup>();

            leftGroup.EditorConfigureEdges(null, null, null, null, null, null, null, rightGroup);
            rightGroup.EditorConfigureEdges(null, null, null, null, null, null, leftGroup, null);
            leftGroup.Rebuild();
            rightGroup.Rebuild();

            for (int i = 0; i < left.Length; i++)
            {
                Assert.That(left[i].navigation.selectOnRight, Is.EqualTo(right[i]));
                Assert.That(right[i].navigation.selectOnLeft, Is.EqualTo(left[i]));
            }
        }

        [Test]
        public void ParentGroup_DoesNotAbsorbControlsOwnedByNestedGroup()
        {
            var root = new GameObject("Root", typeof(RectTransform));
            created.Add(root);
            Button parentButton = new GameObject("Parent", typeof(RectTransform), typeof(Button)).GetComponent<Button>();
            parentButton.transform.SetParent(root.transform, false);
            var childRoot = new GameObject("ChildGroup", typeof(RectTransform));
            childRoot.transform.SetParent(root.transform, false);
            Button childButton = new GameObject("Child", typeof(RectTransform), typeof(Button)).GetComponent<Button>();
            childButton.transform.SetParent(childRoot.transform, false);

            InventoryUINavigationGroup parent = root.AddComponent<InventoryUINavigationGroup>();
            InventoryUINavigationGroup child = childRoot.AddComponent<InventoryUINavigationGroup>();
            parent.Rebuild();
            child.Rebuild();

            Assert.That(parent.Items, Is.EquivalentTo(new[] { parentButton }));
            Assert.That(child.Items, Is.EquivalentTo(new[] { childButton }));
        }

        [Test]
        public void VerticalGroup_GivesHorizontalSliderOnlyVerticalExitNeighbours()
        {
            var root = new GameObject("SliderGroup", typeof(RectTransform));
            created.Add(root);
            Button before = new GameObject("Before", typeof(RectTransform), typeof(Button)).GetComponent<Button>();
            before.transform.SetParent(root.transform, false);
            Slider slider = new GameObject("Slider", typeof(RectTransform), typeof(Slider)).GetComponent<Slider>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.transform.SetParent(root.transform, false);
            Button after = new GameObject("After", typeof(RectTransform), typeof(Button)).GetComponent<Button>();
            after.transform.SetParent(root.transform, false);

            InventoryUINavigationGroup group = root.AddComponent<InventoryUINavigationGroup>();
            group.EditorConfigure(InventoryUINavigationLayout.VerticalList, 1);
            group.Rebuild();

            Assert.That(slider.navigation.selectOnUp, Is.EqualTo(before));
            Assert.That(slider.navigation.selectOnDown, Is.EqualTo(after));
            Assert.That(slider.navigation.selectOnLeft, Is.Null);
            Assert.That(slider.navigation.selectOnRight, Is.Null);
        }
    }
}
