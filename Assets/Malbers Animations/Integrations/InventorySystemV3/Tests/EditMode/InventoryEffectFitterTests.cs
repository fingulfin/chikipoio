using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MalbersAnimations.InventorySystem.V3.Tests
{
    /// <summary>
    /// Auras are fitted to what is showing of the body: hidden or switched-off renderers (a glider, an umbrella) and, on a
    /// character, meshes that aren't its skinned body (an Animal Controller slash) never make the effect bigger.
    /// </summary>
    public sealed class InventoryEffectFitterTests
    {
        private const string StevePath = "Assets/Malbers Animations/Integrations/InventorySystemV3/Prefabs/Player/Steve Player (Inventory V3).prefab";

        private static GameObject Aura()
        {
            var aura = new GameObject("Aura");
            var system = aura.AddComponent<ParticleSystem>();
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            return aura;
        }

        [Test]
        public void HiddenAndSwitchedOffRenderers_AreLeftOut()
        {
            var target = new GameObject("Target");
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.transform.SetParent(target.transform, false);
            var hidden = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hidden.transform.SetParent(target.transform, false);
            hidden.transform.localScale = Vector3.one * 6f;
            hidden.SetActive(false);
            var off = GameObject.CreatePrimitive(PrimitiveType.Cube);
            off.transform.SetParent(target.transform, false);
            off.transform.localScale = Vector3.one * 5f;
            off.GetComponent<Renderer>().enabled = false;
            GameObject aura = Aura();
            try
            {
                aura.transform.SetParent(target.transform, false);
                InventoryEffectFitter.FitToRenderers(aura, target);
                Vector3 size = aura.GetComponent<ParticleSystem>().shape.scale;
                Assert.That(size.x, Is.EqualTo(1f).Within(0.01f), "Only the 1 m body counts.");
                Assert.That(size.y, Is.EqualTo(1f).Within(0.01f));
            }
            finally { Object.DestroyImmediate(target); }
        }

        [Test]
        public void Character_IsMeasuredByItsSkinnedBody()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(StevePath);
            Assert.That(prefab, Is.Not.Null);
            var steve = Object.Instantiate(prefab);
            steve.hideFlags = HideFlags.DontSave;
            GameObject aura = Aura();
            try
            {
                aura.transform.SetParent(steve.transform, false);
                InventoryEffectFitter.FitToRenderers(aura, steve);
                Vector3 size = aura.GetComponent<ParticleSystem>().shape.scale;
                // Steve's body is about 1.3 m wide (arms out) and 1.9 m tall; his Animal Controller slash mesh is 2.7 m wide.
                Assert.That(size.x, Is.LessThan(1.6f), "The slash and other props don't widen the aura.");
                Assert.That(size.y, Is.InRange(1.6f, 2.2f), "The aura covers his height.");
            }
            finally { Object.DestroyImmediate(steve); }
        }
    }
}
