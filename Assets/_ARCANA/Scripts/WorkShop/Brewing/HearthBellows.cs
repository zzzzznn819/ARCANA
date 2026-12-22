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
        [SerializeField, Min(.05f)] private float strokeTravel = .18f;

        [Header("Hearth")]
        [SerializeField] private Transform flames;
        [SerializeField] private ParticleSystem sparks;
        [SerializeField] private Light firelight;
        [SerializeField] private AudioSource puff;

        private Cauldron pot;
        private Collider target;
        private XRBaseControllerInteractor hand;
        private float raisedHeight;
        private float compression;
        private bool strokeReady;
        public int Strokes { get; private set; }
        public bool Stoked => Strokes >= 2;
        public Vector3 PressPoint => handle.position;

        private void Awake()
        {
            pot = GetComponentInParent<Cauldron>();
            target = press.GetComponent<Collider>();
            target.enabled = false;
        }

        private void OnEnable()
        {
            press.selectEntered.AddListener(GrabHandle);
            press.selectExited.AddListener(ReleaseHandle);
        }

        private void OnDisable()
        {
            press.selectEntered.RemoveListener(GrabHandle);
            press.selectExited.RemoveListener(ReleaseHandle);
            target.enabled = false;
            hand = null;
            compression = 0f;
            PoseLever(0f);
        }

        private void GrabHandle(SelectEnterEventArgs args)
        {
            if (hand != null || !target.enabled ||
                args.interactorObject is not XRBaseControllerInteractor controller ||
                controller.xrController == null)
                return;

            hand = controller;
            raisedHeight = ControllerHeight();
            strokeReady = compression <= .2f;
        }

        private void ReleaseHandle(SelectExitEventArgs args)
        {
            if (ReferenceEquals(args.interactorObject, hand))
                hand = null;
        }

        // Use tracking height so walking or teleporting does not pump the handle.
        private float ControllerHeight() => hand.xrController.transform.localPosition.y;

        private void UpdateCompression()
        {
            float height = ControllerHeight();
            raisedHeight = Mathf.Max(raisedHeight, height);
            compression = Mathf.Clamp01((raisedHeight - height) / strokeTravel);
            if (compression <= .2f) strokeReady = true;
            if (!strokeReady || compression < .85f) return;

            strokeReady = false;
            indicators[Strokes].SetActive(true);
            Strokes++;
            if (puff != null) puff.Play();
            flames.gameObject.SetActive(true);
            firelight.enabled = true;
            if (!sparks.isPlaying) sparks.Play();
            sparks.Emit(Stoked ? 38 : 20);
            pot.BellowsPressed();
        }

        private void LateUpdate()
        {
            bool available = pot.isActiveAndEnabled && pot.NeedsBellows && !Stoked;
            if (target.enabled != available) target.enabled = available;
            if (available && hand != null && hand.xrController != null)
                UpdateCompression();
            else
            {
                hand = null;
                compression = Mathf.MoveTowards(compression, 0f, 5f * Time.deltaTime);
            }
            PoseLever(compression);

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
            hand = null;
            compression = 0f;
            strokeReady = false;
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
