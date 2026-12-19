using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace Arcana.Brewing
{
    // Reuse the same release, recovery and smoke behaviour for the covered
    // jar and the original sliding drawer. Only the loose capsule has physics.
    public sealed class ClearingDrawer : MonoBehaviour
    {
        [SerializeField] private XRSimpleInteractable pull;
        [SerializeField] private Transform tray, seat;
        [SerializeField] private XRGrabInteractable pill;
        [SerializeField] private ParticleSystem smoke;
        [SerializeField, Min(.1f)] private float travel = .31f;
        [SerializeField, Min(1f)] private float returnDelay = 2.5f;

        [Header("Drawer and potion sounds")]
        [SerializeField] private AudioSource drawerSource;
        [SerializeField] private AudioClip openClip, closeClip;
        [SerializeField] private AudioSource mistSource;

        [Header("Closed jar (optional)")]
        [SerializeField] private XRSimpleInteractable jar;
        private XRBaseControllerInteractor request;

        private Cauldron pot;
        private Rigidbody body;
        private Vector3 closed, previous;
        private float slide, looseTime;
        private bool open, loose, canClearBatch;
        private int toggledFrame = -1;

        public bool HoldingPill => pill.isSelected;
        public Vector3 GuidePoint => HoldingPill || loose ? pot.Liquid.transform.position :
            jar != null ? jar.transform.position : open ? seat.position : pull.transform.position;

        private void Awake()
        {
            pot = GetComponentInParent<Cauldron>();
            if (tray != null) closed = tray.localPosition;
            body = pill.GetComponent<Rigidbody>();
        }

        private void OnEnable()
        {
            if (jar != null) jar.selectEntered.AddListener(RequestCapsule);
            else pull.selectEntered.AddListener(Pull);
            pill.selectEntered.AddListener(Take);
            pill.selectExited.AddListener(Release);
        }

        private void OnDisable()
        {
            request = null;
            if (jar != null) jar.selectEntered.RemoveListener(RequestCapsule);
            else pull.selectEntered.RemoveListener(Pull);
            pill.selectEntered.RemoveListener(Take);
            pill.selectExited.RemoveListener(Release);
        }

        private void RequestCapsule(SelectEnterEventArgs args)
        {
            if (args.interactorObject is XRBaseControllerInteractor hand &&
                hand.xrController != null && hand.xrController.selectInteractionState.activatedThisFrame)
                request = hand;
        }

        private void HandOff()
        {
            // Transfer after XRI has finished selecting the stationary jar.
            var hand = request;
            request = null;
            if (hand == null || !hand.IsSelecting(jar)) return;
            var manager = jar.interactionManager;
            manager.SelectExit((IXRSelectInteractor)hand, jar);
            if (HoldingPill || hand.hasSelection || !hand.xrController.selectInteractionState.active) return;
            if (loose) ReturnPill();
            var grip = hand.GetAttachTransform(jar);
            pill.transform.SetPositionAndRotation(grip.position, grip.rotation);
            pill.gameObject.SetActive(true);
            if (manager.IsSelectPossible(hand, pill))
                manager.SelectEnter((IXRSelectInteractor)hand, pill);
            if (!HoldingPill) pill.gameObject.SetActive(false);
        }

        private void Pull(SelectEnterEventArgs args) => Toggle();

        private void Toggle()
        {
            if (toggledFrame == Time.frameCount || (slide > 0 && slide < 1)) return;
            toggledFrame = Time.frameCount;
            SetOpen(!open);
        }

        // Both the handle and automatic return use the same slide and stop sounds.
        private void SetOpen(bool value)
        {
            if (open == value) return;
            open = value;
            var clip = open ? openClip : closeClip;
            if (drawerSource == null || clip == null) return;
            drawerSource.clip = clip;
            drawerSource.Play();
        }

        private void Take(SelectEnterEventArgs args)
        {
            loose = false;
            // XRI 2.5 moves the ray anchor out to the hit point on selection.
            // Bring just this tablet to the hand without changing ray settings.
            if (args.interactorObject is XRRayInteractor ray && ray.interactablesSelected.Count == 1)
                ray.attachTransform.localPosition = ray.GetLocalAttachPoseOnSelect(pill).position;
        }

        private void Release(SelectExitEventArgs args)
        {
            // XR restores the docked kinematic state before selectExited.
            body.isKinematic = false;
            body.useGravity = true;
            canClearBatch = pot.CanPurge;
            previous = pill.transform.position;
            looseTime = 0;
            loose = true;
        }

        private void ReturnPill()
        {
            loose = false;
            body.velocity = body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
            body.useGravity = false;
            pill.transform.SetParent(seat, false);
            pill.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            pill.transform.localScale = Vector3.one;
            pill.gameObject.SetActive(open);
        }

        private bool EnteredPot(Vector3 point)
        {
            var liquid = pot.Liquid;

            // Include the tablet radius and sample the crossing for fast throws.
            // On a dry batch the opening is the target; never enable a fake liquid.
            float plane = liquid.IsVisible ? liquid.SurfaceY + .035f : liquid.Waterline;
            if (point.y > plane) return false;
            if (previous.y > plane)
                point = Vector3.Lerp(previous, point, Mathf.InverseLerp(previous.y, point.y, plane));
            return point.y >= liquid.Waterline - liquid.Depth && liquid.InFootprint(point);
        }

        private void SlideDrawer()
        {
            foreach (var hover in pull.interactorsHovering)
            {
                if (hover is XRBaseControllerInteractor hand && !hand.hasSelection &&
                    hand.xrController != null && hand.xrController.activateInteractionState.activatedThisFrame)
                {
                    Toggle();
                    break;
                }
            }
            slide = Mathf.MoveTowards(slide, open ? 1 : 0, Time.deltaTime * 2.8f);
            tray.localPosition = closed + Vector3.back * (travel * Mathf.SmoothStep(0, 1, slide));
            if (!HoldingPill && !loose)
            {
                if (open || slide == 0) pill.gameObject.SetActive(open);
                pill.enabled = slide == 1;
            }
        }

        private void LateUpdate()
        {
            if (jar != null) HandOff();
            else SlideDrawer();
            if (!loose || HoldingPill) return;

            Vector3 point = pill.transform.position;
            looseTime += Time.deltaTime;
            canClearBatch &= pot.CanPurge;
            if (canClearBatch && EnteredPot(point) && pot.TryPurge())
            {
                SetOpen(false);
                ReturnPill();
            }
            else if (looseTime >= returnDelay || point.y < pot.Liquid.Waterline - 2.5f)
                ReturnPill();
            previous = point;
        }

        public void PlaySmoke(float surfaceY, float duration)
        {
            var center = pot.Liquid.transform.position;
            center.y = surfaceY + .04f;
            smoke.transform.position = center;
            smoke.Play();
            if (mistSource == null || mistSource.clip == null) return;
            // Match the spell's fade to the batch even when its duration is edited.
            mistSource.pitch = Mathf.Clamp(mistSource.clip.length / Mathf.Max(.1f, duration), .1f, 3f);
            mistSource.Play();
        }

        public void StopSmoke()
        {
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (mistSource != null) mistSource.Stop();
        }
    }
}
