using UnityEngine.XR.Interaction.Toolkit;

namespace Arcana.Brewing
{
    public sealed class EmptyBottle : XRGrabInteractable
    {
        // Do not let an overlapping second hand steal the bottle while pulling the cork.
        public override bool IsSelectableBy(IXRSelectInteractor interactor) =>
            (!isSelected || interactor.IsSelecting(this)) && base.IsSelectableBy(interactor);

        public override bool IsHoverableBy(IXRHoverInteractor interactor) =>
            (!isSelected || ReferenceEquals(interactor, firstInteractorSelecting)) && base.IsHoverableBy(interactor);
    }
}
