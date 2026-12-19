using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace Arcana.Brewing
{
    [DefaultExecutionOrder(140)]
    public sealed class HearthBellows : MonoBehaviour
    {
        [Header("Hinged bellows")]
        [SerializeField] private XRSimpleInteractable press;
        [SerializeField] private Transform lever, handle;
        [SerializeField] private SkinnedMeshRenderer leather;
        [SerializeField] private GameObject[] indicators;
        [SerializeField, Min(.25f)] private float strokeSeconds = .54f;

        [Header("Hearth")]
        [SerializeField] private Transform flames;
        [SerializeField] private ParticleSystem sparks;
        [SerializeField] private Light firelight;
        [SerializeField] private AudioSource puff;

        private Cauldron pot;
        private Collider target;
        private float elapsed;
        private bool pressing, counted;
        private XRDirectInteractor raisedHand;
        public int Strokes { get; private set; }
        public bool Stoked => Strokes >= 2;
        public Vector3 PressPoint => handle.position;

        private void Awake()
        {
            pot = GetComponentInParent<Cauldron>();
            target = press.GetComponent<Collider>();
            target.enabled = false;
        }

        private void OnEnable() => press.selectEntered.AddListener(Select);
        private void OnDisable()
        {
            press.selectEntered.RemoveListener(Select);
            target.enabled = false;
            raisedHand = null;
        }

        private void Select(SelectEnterEventArgs args)
        {
            if (args.interactorObject is XRBaseControllerInteractor hand && hand.xrController != null &&
                hand.xrController.selectInteractionState.activatedThisFrame)
                BeginStroke();
        }

        private void BeginStroke()
        {
            if (pressing || !pot.isActiveAndEnabled || !pot.NeedsBellows || Stoked) return;
            raisedHand = null;
            pressing = true;
            counted = false;
            elapsed = 0;
            if (puff != null) puff.Play();
        }

        private void ReadInput()
        {
            XRDirectInteractor near = null;
            foreach (var hover in press.interactorsHovering)
            {
                if (!(hover is XRBaseControllerInteractor hand) || hand.hasSelection ||
                    hand.xrController == null) continue;
                if (hand.xrController.activateInteractionState.activatedThisFrame)
                {
                    BeginStroke();
                    return;
                }
                // A bare tracked controller can also press down through the handle.
                if (hand is XRDirectInteractor direct)
                {
                    float height = direct.transform.position.y - PressPoint.y;
                    if (height > .055f) near = direct;
                    else if (direct == raisedHand)
                    {
                        if (height < -.015f) { BeginStroke(); return; }
                        near = direct;
                    }
                }
            }
            raisedHand = near;
        }

        private void LateUpdate()
        {
            // Keep the adjacent bottle cabinet reachable when the fire is not being stoked.
            bool available = pot.isActiveAndEnabled && pot.NeedsBellows;
            if (target.enabled != available) target.enabled = available;
            if (!pot.isActiveAndEnabled) return;
            if (pot.NeedsBellows && !pressing) ReadInput();
            if (pressing)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(.25f, strokeSeconds));
                PoseLever(Mathf.SmoothStep(0, 1, t < .4f ? t / .4f : (1 - t) / .6f));
                if (!counted && t >= .4f && pot.NeedsBellows)
                {
                    counted = true;
                    indicators[Strokes].SetActive(true);
                    Strokes++;
                    flames.gameObject.SetActive(true);
                    firelight.enabled = true;
                    if (!sparks.isPlaying) sparks.Play();
                    sparks.Emit(Stoked ? 38 : 20);
                    pot.BellowsPressed();
                }
                if (t >= 1) pressing = false;
            }

            if (Strokes == 0) return;
            float flicker = Mathf.PerlinNoise(3.6f * Time.time, 1.7f);
            flames.localScale = new Vector3(1, (Stoked ? 1 : .48f) * (.88f + .24f * flicker), 1);
            firelight.intensity = (Stoked ? 3.4f : 1.5f) * (.74f + .5f * flicker);
        }

        private void PoseLever(float compression)
        {
            lever.localRotation = Quaternion.Euler(Mathf.Lerp(23, 4, compression), 0, 0);
            leather.SetBlendShapeWeight(0, compression * 100);
        }

        public void ResetFire()
        {
            pressing = false;
            raisedHand = null;
            Strokes = 0;
            PoseLever(0);
            foreach (var indicator in indicators) indicator.SetActive(false);
            firelight.enabled = false;
            flames.gameObject.SetActive(false);
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (puff != null) puff.Stop();
        }
    }
}
