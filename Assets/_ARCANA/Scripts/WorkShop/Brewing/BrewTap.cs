using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace Arcana.Brewing
{
    // Attached only to the processing station. All positions follow the existing pot.
    [DefaultExecutionOrder(150)]
    public sealed class BrewTap : MonoBehaviour
    {
        [SerializeField] private XRSimpleInteractable valve;
        [SerializeField] private Transform handle, outlet, stream, arrow, orbit;
        [SerializeField] private Transform[] droplets;
        [SerializeField, Min(.6f)] private float fillDuration = 2f;
        public float FillDuration => Mathf.Max(.6f, fillDuration);

        private Cauldron pot;
        private Camera viewer;
        private Transform spoon;
        private CapsuleCollider shaft;
        private XRGrabInteractable grab;
        private float rotation;

        private void Awake()
        {
            pot = GetComponentInParent<Cauldron>();
            grab = pot.Spoon;
            shaft = grab.GetComponent<CapsuleCollider>();
            spoon = shaft.transform;
            viewer = Camera.main;
        }

        private void OnEnable() => valve.selectEntered.AddListener(SelectValve);

        private void OnDisable()
        {
            valve.selectEntered.RemoveListener(SelectValve);
            arrow.gameObject.SetActive(false);
            orbit.gameObject.SetActive(false);
        }

        private void SelectValve(SelectEnterEventArgs args) => pot.OpenTap();

        public void StartFlow()
        {
            arrow.gameObject.SetActive(false);
            stream.gameObject.SetActive(true);
            Pour(0, pot.Liquid.Waterline - pot.Liquid.Rise);
        }

        public void Pour(float progress, float waterY)
        {
            var top = outlet.position;
            float height = Mathf.Max(0, top.y - waterY);
            float travel = Mathf.SmoothStep(0,1,progress/.13f);
            float width = (.042f + .003f * Mathf.Sin(Time.time * 24)) * Mathf.Clamp01((1-progress)*10);
            stream.position = top - Vector3.up * (.5f * height * travel);
            // Height is measured in world metres; the stream mesh uses local scale.
            float parentScale = Mathf.Max(.001f, Mathf.Abs(stream.parent.lossyScale.y));
            stream.localScale = new Vector3(width, height * travel * .5f / parentScale, width);
            float splashScale = Mathf.Abs(transform.lossyScale.x);
            for (int i = 0; i < droplets.Length; i++)
            {
                var drop = droplets[i];
                drop.gameObject.SetActive(progress > .13f);
                float t = Mathf.Repeat(Time.time * 3.6f + .618f*i, 1);
                float a = i * 2.4f;
                drop.position = top - Vector3.up * height + new Vector3(
                    Mathf.Cos(a)*.086f*t,.31f*t*(1-t),Mathf.Sin(a)*.086f*t) * splashScale;
                drop.localScale = Vector3.one * (.022f*(1-t));
            }
        }

        public void StopFlow()
        {
            stream.gameObject.SetActive(false);
            foreach (var drop in droplets) drop.gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            bool wait = pot.isActiveAndEnabled && pot.NeedsWater;
            if (wait)
            {
                foreach (var hover in valve.interactorsHovering)
                {
                    if (hover is XRBaseControllerInteractor hand && !hand.hasSelection &&
                        hand.xrController != null && hand.xrController.activateInteractionState.activatedThisFrame)
                    {
                        pot.OpenTap();
                        break;
                    }
                }
            }
            rotation = Mathf.MoveTowards(rotation, pot.Filling ? 125 : 0, 480 * Time.deltaTime);
            handle.localRotation = Quaternion.AngleAxis(rotation,Vector3.forward);
            bool stir = pot.isActiveAndEnabled && (pot.State == Cauldron.BrewState.Preview ||
                pot.State == Cauldron.BrewState.Stirring);
            bool pump = pot.isActiveAndEnabled && pot.NeedsBellows;
            bool purge = pot.CanPurge && (pot.NeedsPurge || pot.Drawer.HoldingPill);
            bool circle = !purge && stir && grab.isSelected;
            orbit.gameObject.SetActive(circle);
            arrow.gameObject.SetActive(purge || pump || (wait && pot.NeedsWater) || (stir && !circle));
            if (circle)
            {
                orbit.position = pot.Liquid.transform.position + Vector3.up*.066f;
                orbit.rotation = Quaternion.Euler(0,Time.time*95,0);
            }
            else if (arrow.gameObject.activeSelf)
            {
                Vector3 point = pump ? pot.Bellows.PressPoint : handle.position;
                if (purge) point = pot.Drawer.GuidePoint;
                else if (stir) point = spoon.TransformPoint(shaft.center) + spoon.up *
                    (shaft.height * Mathf.Abs(spoon.lossyScale.y) * .42f);
                arrow.position = point + Vector3.up * ((stir ? .21f : .29f) + .028f*Mathf.Sin(Time.time*4.8f));
                if (!viewer) viewer = Camera.main;
                if (viewer) arrow.rotation = Quaternion.LookRotation(arrow.position-viewer.transform.position,Vector3.up);
            }
        }
    }
}
