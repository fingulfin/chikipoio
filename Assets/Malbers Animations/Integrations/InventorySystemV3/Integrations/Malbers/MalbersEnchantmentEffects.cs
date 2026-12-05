using System;
using System.Collections.Generic;
using MalbersAnimations.Controller;
using UnityEngine;
using UnityEngine.Events;
using MalbersAnimations.InventorySystem.V3.Malbers;
using MalbersAnimations.Utilities;

namespace MalbersAnimations.InventorySystem.V3.Integrations
{
    /// <summary>
    /// Brings item and enchantment effects to a Malbers character. While an enchanted item is equipped, its enchantment's
    /// equipped effect (for example frost particles) sits on the item's world object, in hand or holstered; and when the
    /// item hits something (Super Item attack triggers or legacy damagers), the item's and the enchantment's On Hit
    /// Effects are applied through the status effect system. Stats are not handled here; <see cref="InventoryInstanceStats"/> applies those.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Malbers/Inventory V3/Malbers Enchantment Effects")]
    public sealed class MalbersEnchantmentEffects : MonoBehaviour
    {
        [SerializeField] private InventoryV3Controller inventory;
        [SerializeField] private InventoryLoadoutController loadout;
        [Tooltip("Where enchantments are defined, usually the workbench's modification catalog.")]
        [SerializeField] private InventoryModificationCatalog catalog;
        [SerializeField] private MalbersEquipmentBridge equipment;
        [Tooltip("Optional: items presented as Super Items.")]
        [SerializeField] private MalbersSuperItemBridge superItems;
        [Tooltip("How often the item's world object is looked up again (it changes when the weapon is drawn or holstered).")]
        [SerializeField, Min(0.05f)] private float refreshSeconds = 0.25f;

        private sealed class Attached
        {
            public InventoryItemDefinition Item;
            public string InstanceId;
            public InventoryEnchantmentDefinition Enchantment;
            public GameObject Visual;
            public GameObject Effect;
            public readonly List<GameObject> ExtraEffects = new();
            public readonly List<(MDamager Damager, UnityAction<Transform> Hit, UnityAction<Vector3> Position)> Hooks = new();
            public readonly List<(TriggerProxy Trigger, UnityAction<Collider> Enter)> TriggerHooks = new();
            public readonly Dictionary<MAnimal, float> LastHitTime = new();
            public Vector3 LastHitPosition;
            public int LastHitFrame = -1;
        }

        private readonly Dictionary<string, Attached> attached = new Dictionary<string, Attached>(StringComparer.Ordinal);
        private readonly List<GameObject> pieceBuffer = new List<GameObject>();
        private readonly HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> stale = new List<string>();
        private float nextRefresh;

        /// <summary>Raised when an equipped item with on-hit effects hits something: the object hit and the item.</summary>
        public event Action<GameObject, InventoryItemDefinition> Hit;

        public int AttachedCount => attached.Count;

        /// <summary>The effect object on an equipped instance, or null.</summary>
        public GameObject GetEffect(string instanceId) =>
            instanceId != null && attached.TryGetValue(instanceId, out Attached value) ? value.Effect : null;

        private void Reset()
        {
            equipment = GetComponent<MalbersEquipmentBridge>();
            superItems = GetComponent<MalbersSuperItemBridge>();
        }

        private void Awake() => EnsureSpellBridge();

        private void OnEnable()
        {
            if (equipment == null) equipment = GetComponent<MalbersEquipmentBridge>();
            if (superItems == null) superItems = GetComponent<MalbersSuperItemBridge>();
            nextRefresh = 0f;
        }

        /// <summary>
        /// The spell bridge on the Animator's object, added if missing. It must be there before the first attack: Malbers
        /// attack animations look for listeners on their first play and keep that list.
        /// </summary>
        public MalbersSpellBridge EnsureSpellBridge()
        {
            Animator animator = GetComponentInParent<MAnimal>() is MAnimal animal && animal.Anim != null ? animal.Anim : GetComponentInChildren<Animator>(true);
            if (animator == null) return null;
            MalbersSpellBridge bridge = animator.GetComponent<MalbersSpellBridge>();
            if (bridge == null) bridge = animator.gameObject.AddComponent<MalbersSpellBridge>();
            bridge.Bind(this);
            return bridge;
        }

        /// <summary>
        /// The character swung: casts the spell of the weapon in hand (a Super Item that is drawn, or the equipped weapon's
        /// visual when Super Item isn't used) when it fires On swing, or On a charged or heavy attack and the swing was one
        /// (<paramref name="charged"/>), or On a combo finisher and it was one (<paramref name="finisher"/>). It heads the way
        /// the character faces, or where the camera looks while strafing or aiming. Called by <see cref="MalbersSpellBridge"/>;
        /// call it from custom attacks.
        /// </summary>
        public void HandleSwing(bool charged = false, bool finisher = false)
        {
            GameObject wearer = InventoryStatusEffects.ResolveCharacter(gameObject) ?? transform.root.gameObject;
            foreach (Attached value in attached.Values)
            {
                InventoryEnchantmentDefinition enchantment = value.Enchantment;
                if (enchantment == null || !enchantment.HasSpell || value.Item == null) continue;
                InventorySpellWhen when = enchantment.Spell.when;
                if (!(when == InventorySpellWhen.OnSwing || when == InventorySpellWhen.OnChargedAttack && charged ||
                      when == InventorySpellWhen.OnComboFinisher && finisher)) continue;
                if (!InHand(value)) continue;
                Vector3 forward = Aim(wearer);
                InventorySpellCaster.Raise(when, wearer, enchantment, value.Item, wearer.transform.position + forward * 1.2f, forward);
            }
        }

        // The character's facing, or the camera's (flattened) while strafing or aiming.
        private static Vector3 Aim(GameObject wearer)
        {
            MAnimal animal = wearer.GetComponent<MAnimal>();
            Camera view = Camera.main;
            if (animal != null && animal.Strafe && view != null)
            {
                Vector3 look = view.transform.forward;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f) return look.normalized;
            }
            return wearer.transform.forward;
        }

        private bool InHand(Attached value)
        {
            if (superItems != null && superItems.TryGetSuperItem(value.InstanceId, value.Item.ItemId, out var superItem) && superItem != null)
                return superItem.IsEquipped;
            return value.Visual != null && value.Visual.activeInHierarchy;
        }

        private void OnDisable()
        {
            foreach (Attached value in attached.Values) Detach(value);
            attached.Clear();
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + refreshSeconds;
            Refresh();
        }

        /// <summary>Matches effects to what is equipped now. Runs on its own every few frames.</summary>
        public void Refresh()
        {
            seen.Clear();
            EquipmentLoadout equipped = loadout != null ? loadout.Equipment : null;
            InventoryContainer container = inventory != null ? inventory.Container : null;
            if (equipped != null && container != null)
            {
                foreach (EquipmentSlotSnapshot slot in equipped.Capture())
                {
                    if (string.IsNullOrEmpty(slot.InstanceId) ||
                        !container.TryGetByInstanceId(slot.InstanceId, out _, out InventorySlotState state) || state.IsEmpty) continue;
                    InventoryEnchantmentDefinition enchantment = state.Modifications.HasEnchantment && catalog != null
                        ? catalog.GetEnchantment(state.Modifications.EnchantmentId) : null;
                    bool itemHits = state.Definition.OnHitEffects.Count > 0 || state.Definition.BonusDamage.Count > 0 ||
                                    state.Definition.Triggers.Count > 0 || state.Definition.Category == InventoryItemCategory.Weapon;
                    if (!itemHits && (enchantment == null || enchantment.EquippedEffect == null && !enchantment.CaresAboutHits)) continue;
                    GameObject visual = FindVisual(state);
                    if (visual == null) continue;
                    seen.Add(slot.InstanceId);
                    if (attached.TryGetValue(slot.InstanceId, out Attached current) && current.Visual == visual &&
                        current.Enchantment == enchantment && current.Item == state.Definition) continue;
                    if (current != null) Detach(current);
                    attached[slot.InstanceId] = Attach(state.Definition, slot.InstanceId, enchantment, visual);
                }
            }

            stale.Clear();
            foreach (KeyValuePair<string, Attached> pair in attached)
                if (!seen.Contains(pair.Key)) stale.Add(pair.Key);
            foreach (string key in stale)
            {
                Detach(attached[key]);
                attached.Remove(key);
            }
        }

        private GameObject FindVisual(InventorySlotState state)
        {
            if (superItems != null && superItems.TryGetSuperItem(state.InstanceId, state.Definition.ItemId, out var superItem) && superItem != null)
                return superItem.gameObject;
            return equipment != null && equipment.TryGetVisual(state.Definition, out GameObject visual) ? visual : null;
        }

        private Attached Attach(InventoryItemDefinition item, string instanceId, InventoryEnchantmentDefinition enchantment, GameObject visual)
        {
            var value = new Attached { Item = item, InstanceId = instanceId, Enchantment = enchantment, Visual = visual };
            if (enchantment != null && enchantment.EquippedEffect != null)
            {
                value.Effect = Instantiate(enchantment.EquippedEffect, visual.transform);
                value.Effect.name = enchantment.DisplayName + " Effect";
                value.Effect.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                InventoryEffectFitter.FitToRenderers(value.Effect, visual);

                // A pair with a mesh per side glows on every piece, not just the first.
                if (equipment != null)
                {
                    pieceBuffer.Clear();
                    equipment.GetVisuals(item, pieceBuffer);
                    foreach (GameObject piece in pieceBuffer)
                    {
                        if (piece == null || piece == visual) continue;
                        GameObject extra = Instantiate(enchantment.EquippedEffect, piece.transform);
                        extra.name = enchantment.DisplayName + " Effect";
                        extra.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                        InventoryEffectFitter.FitToRenderers(extra, piece);
                        value.ExtraEffects.Add(extra);
                    }
                    pieceBuffer.Clear();
                }
            }

            foreach (MDamager damager in visual.GetComponentsInChildren<MDamager>(true))
            {
                UnityAction<Vector3> position = point => { value.LastHitPosition = point; value.LastHitFrame = Time.frameCount; };
                UnityAction<Transform> hit = target => HandleHit(value, target);
                damager.OnHitPosition.AddListener(position);
                damager.OnHit.AddListener(hit);
                value.Hooks.Add((damager, hit, position));
            }

            // Super Items deal damage through their attack triggers, which are only live while an attack swings.
            foreach (TriggerProxy trigger in visual.GetComponentsInChildren<TriggerProxy>(true))
            {
                UnityAction<Collider> enter = collider => HandleTrigger(value, trigger, collider);
                trigger.OnTrigger_Enter.AddListener(enter);
                value.TriggerHooks.Add((trigger, enter));
            }

            return value;
        }

        private void HandleTrigger(Attached value, TriggerProxy trigger, Collider collider)
        {
            if (collider == null || collider.transform.IsChildOf(transform.root)) return;
            if (collider.GetComponentInParent<MDamageable>() == null) return; // only things that can be hurt
            MAnimal animal = collider.GetComponentInParent<MAnimal>();
            // One swing touches several colliders of the same body; count it once.
            if (animal != null && value.LastHitTime.TryGetValue(animal, out float last) && Time.time - last < 0.35f) return;
            if (animal != null) value.LastHitTime[animal] = Time.time;
            value.LastHitPosition = collider.ClosestPoint(trigger.transform.position);
            value.LastHitFrame = Time.frameCount;
            HandleHit(value, collider.transform);
        }

        private static void Detach(Attached value)
        {
            foreach ((MDamager damager, UnityAction<Transform> hit, UnityAction<Vector3> position) in value.Hooks)
            {
                if (damager == null) continue;
                damager.OnHit.RemoveListener(hit);
                damager.OnHitPosition.RemoveListener(position);
            }

            value.Hooks.Clear();
            foreach ((TriggerProxy trigger, UnityAction<Collider> enter) in value.TriggerHooks)
                if (trigger != null) trigger.OnTrigger_Enter.RemoveListener(enter);
            value.TriggerHooks.Clear();
            if (value.Effect != null) Destroy(value.Effect);
            value.Effect = null;
            foreach (GameObject extra in value.ExtraEffects) if (extra != null) Destroy(extra);
            value.ExtraEffects.Clear();
        }

        // A hit goes to the status system as one report: the item's and enchantment's on-hit effects (bursts play where the
        // hit landed when this frame's contact point is known), their chain and bonus damage, the wearer's "when I hit"
        // triggers and Lifesteal, and the target's side. The damage is what Malbers recorded for this hit, when it can tell.
        private void HandleHit(Attached value, Transform target)
        {
            if (target == null || target.IsChildOf(transform.root)) return;
            GameObject hit = target.gameObject;
            Vector3? point = value.LastHitFrame == Time.frameCount ? value.LastHitPosition : (Vector3?)null;
            GameObject wearer = InventoryStatusEffects.ResolveCharacter(gameObject) ?? transform.root.gameObject;
            float damage = HitDamage(hit, wearer, value.Item, out string damageType);
            InventoryStatusEffects.ReportHit(new InventoryHitReport
            {
                Attacker = wearer, Target = hit, InstanceId = value.InstanceId, Item = value.Item, Enchantment = value.Enchantment,
                Point = point, Damage = damage, DamageType = damageType
            });
            Hit?.Invoke(InventoryStatusEffects.ResolveRoot(hit), value.Item);
        }

        // The damage Malbers recorded on the target for this hit (when it came from the wearer), else the weapon's own damage.
        private static float HitDamage(GameObject hit, GameObject wearer, InventoryItemDefinition item, out string damageType)
        {
            damageType = string.Empty;
            MDamageable damageable = hit.GetComponentInParent<MDamageable>();
            if (damageable != null)
            {
                while (damageable.Root != null && damageable.Root != damageable) damageable = damageable.Root;
                DamageData last = damageable.LastDamage;
                if (!last.Missed && last.Damager != null && wearer != null && last.Damager.transform.IsChildOf(wearer.transform) && last.Damage > 0f)
                {
                    if (last.Element.element != null) damageType = MalbersDamageTypeMap.TypeOf(last.Element.element);
                    return Mathf.Abs(last.Damage);
                }
            }
            return item != null && InventoryWeaponDamage.TryGetBaseDamage(item, out float listed) ? listed : 0f;
        }

        /// <summary>
        /// Plays an enchanted hit on <paramref name="target"/> as if the equipped instance had struck it, landing at
        /// <paramref name="hitPoint"/> when given. For tests and custom damage.
        /// </summary>
        public bool SimulateHit(string instanceId, Transform target, Vector3? hitPoint = null)
        {
            if (!attached.TryGetValue(instanceId, out Attached value)) return false;
            if (hitPoint.HasValue)
            {
                value.LastHitPosition = hitPoint.Value;
                value.LastHitFrame = Time.frameCount;
            }
            HandleHit(value, target);
            return true;
        }

#if UNITY_EDITOR
        public void EditorConfigure(InventoryV3Controller inventoryController, InventoryLoadoutController loadoutController,
            InventoryModificationCatalog modificationCatalog, MalbersEquipmentBridge equipmentBridge, MalbersSuperItemBridge superItemBridge)
        {
            inventory = inventoryController;
            loadout = loadoutController;
            catalog = modificationCatalog;
            equipment = equipmentBridge;
            superItems = superItemBridge;
        }
#endif
    }
}
