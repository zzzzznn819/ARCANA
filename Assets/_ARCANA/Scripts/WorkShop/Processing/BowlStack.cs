using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public sealed class BowlStack : XRSimpleInteractable
{
    [SerializeField] private XRGrabInteractable bowlPrefab;

    private readonly List<IXRInteractor> registeredInteractors = new List<IXRInteractor>();
    private XRBaseControllerInteractor pendingHand;

    public override bool IsSelectableBy(IXRSelectInteractor interactor)
    {
        return interactor is XRBaseControllerInteractor hand &&
               (hand is XRDirectInteractor || hand is XRRayInteractor) &&
               bowlPrefab != null && !HandIsBusy(hand) && base.IsSelectableBy(interactor);
    }

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);
        if (args.interactorObject is XRBaseControllerInteractor hand && !HandIsBusy(hand))
        {
            pendingHand = hand;
            GetComponent<BowlStackGuide>()?.HideBowlGuide();
        }
    }

    private void LateUpdate()
    {
        XRBaseControllerInteractor hand = pendingHand;
        pendingHand = null;
        if (hand == null || interactionManager == null || !interactorsSelecting.Contains(hand))
            return;

        bool dispense = hand.isActiveAndEnabled && hand.xrController != null &&
                        hand.xrController.selectInteractionState.active && !HandIsBusy(hand);
        // Finish the stack selection outside the manager's select-enter callback.
        interactionManager.SelectExit((IXRSelectInteractor)hand, this);
        if (!dispense)
            return;

        Transform handAttach = hand.GetAttachTransform(this);
        XRGrabInteractable bowl = Instantiate(bowlPrefab, handAttach.position, handAttach.rotation);
        bowl.name = bowlPrefab.name;
        Transform bowlAttach = bowl.GetAttachTransform(hand);
        Quaternion attachRotation = Quaternion.Inverse(bowl.transform.rotation) * bowlAttach.rotation;
        Vector3 attachOffset = bowl.transform.InverseTransformPoint(bowlAttach.position);
        Quaternion rotation = handAttach.rotation * Quaternion.Inverse(attachRotation);
        Vector3 position = handAttach.position - rotation * Vector3.Scale(attachOffset, bowl.transform.lossyScale);
        bowl.transform.SetPositionAndRotation(position, rotation);
        bowl.GetComponent<ProcessingBowl>().ClearDispenserCollisionWhenSeparated(GetComponent<Collider>());

        var ray = hand as XRRayInteractor;
        bool forceGrab = ray != null && ray.useForceGrab;
        try
        {
            // For this handoff, keep the ray attachment at the controller instead of the stack hit point.
            if (ray != null)
                ray.useForceGrab = true;
            interactionManager.SelectEnter((IXRSelectInteractor)hand, bowl);
        }
        finally
        {
            if (ray != null)
                ray.useForceGrab = forceGrab;
        }

        if (!hand.interactablesSelected.Contains(bowl))
        {
            Destroy(bowl.gameObject);
            return;
        }

    }

    private bool HandIsBusy(XRBaseControllerInteractor hand)
    {
        if (interactionManager == null)
            return true;

        interactionManager.GetRegisteredInteractors(registeredInteractors);
        foreach (IXRInteractor interactor in registeredInteractors)
        {
            if (!(interactor is XRBaseControllerInteractor other) ||
                (other != hand && (hand.xrController == null || other.xrController != hand.xrController)))
                continue;

            foreach (IXRSelectInteractable selected in other.interactablesSelected)
                if (!ReferenceEquals(selected, this))
                    return true;
        }
        return false;
    }
}
