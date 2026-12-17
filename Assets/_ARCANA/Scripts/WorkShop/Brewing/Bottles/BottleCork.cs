using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace Arcana.Brewing
{
    // The parent is a stationary socket aligned to the neck. The cork shares
    // the bottle's rigidbody, but has its own solid collider and XRI selection.
    public sealed class BottleCork : XRBaseInteractable
    {
        [SerializeField, Min(0.01f)] private float clearance = 0.045f;
        [SerializeField, Min(0.03f)] private float reach = 0.14f;
        [SerializeField, Min(0.005f)] private float snapRadius = 0.028f;

        [Header("Cork sound")]
        [SerializeField] private AudioSource popSource;
        [SerializeField] private AudioClip popClip;

        private Transform grip;
        private Vector3 offset;
        private Vector3 parked;

        public bool IsOpen { get; private set; }

        public override bool IsSelectableBy(IXRSelectInteractor interactor) =>
            (interactor is XRDirectInteractor || interactor is XRRayInteractor) &&
            (!isSelected || interactor.IsSelecting(this)) && base.IsSelectableBy(interactor);

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            // A remote pull is a single action. Do not tether the stopper to
            // the ray's distant anchor or let its release push the cork back.
            if (!IsOpen && args.interactorObject is XRRayInteractor)
                PopFromRay();
            else
            {
                grip = args.interactorObject.GetAttachTransform(this);
                offset = transform.localPosition - transform.parent.InverseTransformPoint(grip.position);
            }
            base.OnSelectEntered(args);
        }

        private void LateUpdate()
        {
            if (!isSelected && !IsOpen)
                CheckRayTrigger();

            if (isSelected && grip != null)
                FollowGrip();
            else if (IsOpen)
                transform.localPosition = Vector3.MoveTowards(transform.localPosition, parked, Time.deltaTime);
        }

        private void CheckRayTrigger()
        {
            // In the Starter Assets, Grip selects and Trigger activates.
            // An unselected object only gets the latter through the hovering ray.
            foreach (var hover in interactorsHovering)
            {
                if (hover is not XRRayInteractor ray || ray.hasSelection || ray.xrController == null ||
                    !ray.xrController.activateInteractionState.activatedThisFrame)
                    continue;

                if (ray.TryGetCurrent3DRaycastHit(out var hit) && colliders.Contains(hit.collider))
                {
                    PopFromRay();
                    return;
                }
            }
        }

        private void PopFromRay()
        {
            grip = null;
            Open();
            transform.localPosition = Vector3.up * clearance;
            Park(Vector3.right);
        }

        private void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            if (popSource != null && popClip != null)
                popSource.PlayOneShot(popClip);
        }

        private void Park(Vector3 side)
        {
            if (side.sqrMagnitude < snapRadius * snapRadius)
                side = Vector3.right;
            parked = side.normalized * (reach * 0.75f) + Vector3.up * (clearance + 0.012f);
        }

        private void FollowGrip()
        {
            Vector3 desired = transform.parent.InverseTransformPoint(grip.position) + offset;
            Vector3 lateral = Vector3.ProjectOnPlane(desired, Vector3.up);
            float lift = Mathf.Clamp(desired.y, 0f, clearance + 0.07f);

            // Clear the lip vertically before allowing any sideways travel.
            if (!IsOpen)
            {
                transform.localPosition = Vector3.up * Mathf.Min(lift, clearance);
                if (lift >= clearance)
                    Open();
                return;
            }

            if (lateral.sqrMagnitude <= snapRadius * snapRadius)
            {
                transform.localPosition = Vector3.up * Mathf.Max(lift, clearance);
                if (lift < clearance * 0.65f)
                {
                    IsOpen = false;
                    transform.localPosition = Vector3.zero;
                }
                return;
            }

            transform.localPosition = Vector3.up * Mathf.Max(clearance, lift)
                + Vector3.ClampMagnitude(lateral, reach);
        }

        protected override void OnSelectExiting(SelectExitEventArgs args)
        {
            if (grip != null && !args.isCanceled)
                FollowGrip();
            grip = null;

            if (IsOpen)
            {
                // Leave the opening accessible and the stopper within reach.
                Park(Vector3.ProjectOnPlane(transform.localPosition, Vector3.up));
            }
            else
                transform.localPosition = Vector3.zero;

            base.OnSelectExiting(args);
        }
    }
}
