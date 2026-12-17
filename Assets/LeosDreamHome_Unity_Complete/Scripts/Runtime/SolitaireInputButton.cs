using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LeosDreamHome
{
    // Standard Unity pointer events and direct device polling both feed the
    // controller's SAME gesture. The controller de-duplicates press/release events.
    // Regular Button submit/navigation stays available for keyboard users.
    public sealed class SolitaireInputButton : Button, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private EmojiSolitaire owner;

        public void Bind(EmojiSolitaire controller) { owner = controller; }

        public override void OnPointerDown(PointerEventData eventData)
        {
            base.OnPointerDown(eventData);
            if (owner != null && IsInteractable()) owner.EventPointerDown(eventData);
        }

        public override void OnPointerUp(PointerEventData eventData)
        {
            base.OnPointerUp(eventData);
            if (owner != null) owner.EventPointerUp(eventData);
        }

        public override void OnPointerClick(PointerEventData eventData)
        {
            // Pointer release already feeds the unified gesture; do not also invoke
            // Button's onClick here. Keyboard OnSubmit still invokes it normally.
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (owner != null) owner.EventPointerDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (owner != null) owner.EventPointerDrag(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (owner != null) owner.EventPointerUp(eventData);
        }
    }
}
