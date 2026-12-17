using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

namespace Arcana.Brewing
{
    // The simulator's FPS mode translates tracked poses without moving the
    // CharacterController. Stick locomotion and headsets use the solid treads.
    [DefaultExecutionOrder(-30)]
    public sealed class SimulatorStepAssist : MonoBehaviour
    {
        [SerializeField] private XROrigin origin;
        [SerializeField, Min(0.1f)] private float riseSpeed = 0.85f;

        private BoxCollider[] treads;
        private Transform trackingSpace;
        private CharacterController controller;
        private float top;
        private float applied;

        private void Awake()
        {
            if (origin == null) return;
            controller = origin.GetComponent<CharacterController>();
            trackingSpace = origin.CameraFloorOffsetObject.transform;
            treads = GetComponents<BoxCollider>();
            top = transform.position.y;
            foreach (var tread in treads)
                top = Mathf.Max(top, tread.bounds.max.y);
        }

        private void LateUpdate()
        {
            if (trackingSpace == null || origin.Camera == null) return;
            float target = 0f;
            if (InputSystem.GetDevice<XRSimulatedHMD>() != null &&
                controller != null && !controller.isGrounded)
            {
                Vector3 head = origin.Camera.transform.position;
                var offset = head - origin.transform.position;
                offset.y = 0f;
                // Only the tracked-pose walk can separate head and rig this far.
                if (offset.sqrMagnitude > 1f)
                {
                    foreach (var tread in treads)
                    {
                        var box = tread.bounds;
                        if (head.x < box.min.x || head.x > box.max.x ||
                            head.z < box.min.z || head.z > box.max.z) continue;

                        // The test rig starts above the floor. Ramp up only the
                        // remaining difference to the landing, in equal steps.
                        float fraction = Mathf.InverseLerp(transform.position.y, top, box.max.y);
                        target = Mathf.Max(target, fraction * Mathf.Max(0f, top - origin.transform.position.y));
                    }
                }
            }
            Apply(Mathf.MoveTowards(applied, target, riseSpeed * Time.deltaTime));
        }

        private void Apply(float height)
        {
            if (trackingSpace != null && applied != height)
                trackingSpace.position += Vector3.up * (height - applied);
            applied = height;
        }

        private void OnDisable() => Apply(0f);
    }
}
