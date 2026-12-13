using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace Arcana.Brewing
{
    // The display is never selected. Both the ray and near pointer hand off to
    // the same controller's Direct Interactor, even when aiming from a distance.
    public sealed class BottleDispenser : XRBaseInteractable
    {
        [SerializeField] private EmptyBottle bottlePrefab;
        [SerializeField] private GameObject hoverInlay;

        private readonly List<IXRInteractable> targets = new List<IXRInteractable>();

        public EmptyBottle BottlePrefab => bottlePrefab;

        public override bool IsSelectableBy(IXRSelectInteractor interactor) => false;

        public override bool IsHoverableBy(IXRHoverInteractor interactor) =>
            (interactor is XRRayInteractor || interactor is XRDirectInteractor) &&
            base.IsHoverableBy(interactor);

        private void LateUpdate()
        {
            bool highlighted = false;
            for (int i = interactorsHovering.Count - 1; i >= 0; i--)
            {
                if (!(interactorsHovering[i] is XRBaseControllerInteractor pointer) ||
                    pointer.hasSelection || pointer.xrController == null)
                    continue;

                // XRI cone casts may hover both bays. Only the first hit counts.
                pointer.GetValidTargets(targets);
                if (targets.Count == 0 || !ReferenceEquals(targets[0], this))
                    continue;

                var controller = pointer.xrController;
                var hand = controller.GetComponentInChildren<XRDirectInteractor>();
                if (hand == null || !hand.isActiveAndEnabled || hand.hasSelection || !hand.allowSelect)
                    continue;

                highlighted = true;
                if (controller.activateInteractionState.activatedThisFrame ||
                    controller.selectInteractionState.activatedThisFrame)
                    Dispense(hand);
            }

            if (hoverInlay != null && hoverInlay.activeSelf != highlighted)
                hoverInlay.SetActive(highlighted);
        }

        private void Dispense(XRDirectInteractor hand)
        {
            if (bottlePrefab == null || hand.interactionManager != interactionManager)
                return;

            // State Change (XRI Starter Assets) retains this selection until Grip
            // is released. Releasing Trigger alone leaves the new bottle in hand.
            var grip = hand.GetAttachTransform(null);
            var bottle = Instantiate(bottlePrefab, grip.position, grip.rotation);
            if (interactionManager.IsSelectPossible(hand, bottle))
                interactionManager.SelectEnter((IXRSelectInteractor)hand, bottle);

            if (!hand.IsSelecting(bottle))
                Destroy(bottle.gameObject);
        }

        protected override void OnDisable()
        {
            if (hoverInlay != null)
                hoverInlay.SetActive(false);
            base.OnDisable();
        }
    }
}
