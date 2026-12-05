using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MalbersAnimations.InventorySystem.V3
{
    /// <summary>
    /// Marks a UI element as having a tooltip. The built-in screens add one to each element kind that has a tooltip
    /// (<see cref="Attach"/>); nothing is found automatically. The tooltip's content comes from an
    /// <see cref="IInventoryTooltipSource"/> on the same object, or from the source registered for <see cref="Kind"/> with
    /// the subject the screen hands over. Customer UI uses <see cref="InventoryTooltip"/>.
    /// </summary>
    [InventoryDescription("Shows a tooltip while the mouse rests on this element")]
    [DisallowMultipleComponent]
    public class InventoryTooltipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [Tooltip("What this element shows. The theme's Tooltips switches turn each kind on or off.")]
        [SerializeField] protected InventoryTooltipKind kind = InventoryTooltipKind.Custom;

        private Func<object> subject;
        private IInventoryTooltipSource source;
        private bool sourceSearched;
        private InventoryTooltipPresenter presenter;

        public InventoryTooltipKind Kind => kind;

        /// <summary>The element whose rect the tooltip keeps clear of.</summary>
        public RectTransform Rect => (RectTransform)transform;

        /// <summary>
        /// Gives <paramref name="target"/> a tooltip of <paramref name="kind"/> whose subject is read when it shows. Adds a
        /// clear raycast target when the element has nothing the mouse can rest on. Returns the trigger.
        /// </summary>
        public static InventoryTooltipTrigger Attach(GameObject target, InventoryTooltipKind kind, Func<object> subject)
        {
            if (target == null) return null;
            InventoryTooltipTrigger trigger = target.GetComponent<InventoryTooltipTrigger>();
            if (trigger == null) trigger = target.AddComponent<InventoryTooltipTrigger>();
            trigger.Configure(kind, subject);
            EnsureRaycastTarget(target);
            return trigger;
        }

        /// <summary>Changes what this trigger shows.</summary>
        public void Configure(InventoryTooltipKind tooltipKind, Func<object> tooltipSubject)
        {
            kind = tooltipKind;
            subject = tooltipSubject;
            Refresh();
        }

        /// <summary>Makes sure the mouse can rest on <paramref name="target"/>.</summary>
        public static void EnsureRaycastTarget(GameObject target)
        {
            Graphic graphic = target.GetComponent<Graphic>();
            if (graphic != null)
            {
                graphic.raycastTarget = true;
                return;
            }
            // A clear image: invisible, so it needs no theme role.
            Image hit = target.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;
        }

        /// <summary>Fills the tooltip. Returns false when there is nothing to show.</summary>
        public virtual bool Fill(InventoryTooltipContent content, in InventoryTooltipRequest request)
        {
            if (!sourceSearched)
            {
                sourceSearched = true;
                source = GetComponent<IInventoryTooltipSource>();
            }
            if (source != null)
            {
                try
                {
                    return source.TryGetTooltip(content, request) && !content.IsEmpty;
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception, this);
                    return false;
                }
            }
            object value = subject?.Invoke();
            return value != null && InventoryTooltipProviders.Build(kind, value, content, request);
        }

        /// <summary>Redraws this element's tooltip if it is showing (call after its data changes).</summary>
        public void Refresh()
        {
            if (presenter != null && presenter.Shown == this) presenter.Rebuild();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            presenter = InventoryTooltipPresenter.For(this);
            presenter?.Enter(this, eventData);
        }

        public void OnPointerExit(PointerEventData eventData) => presenter?.Exit(this);

        protected virtual void OnDisable() => presenter?.Exit(this);
    }
}
