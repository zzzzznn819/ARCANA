using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

// The XRI Starter Assets already translate ray grabs. Add the same stick
// gesture for direct grabs, including bottles handed out by the cabinet.
[DefaultExecutionOrder(XRInteractionUpdateOrder.k_LocomotionProviders - 1)]
public sealed class WorkshopReach : MonoBehaviour
{
    [SerializeField, Min(.2f)] private float metresPerSecond = 1.25f;
    [SerializeField, Min(.2f)] private float directReach = 2.4f;
    private readonly List<Hand> hands = new();
    private XRDeviceSimulator simulator;

    private void Awake()
    {
        foreach (var candidate in FindObjectsByType<XRDeviceSimulator>(FindObjectsSortMode.None))
            if (candidate.gameObject.scene == gameObject.scene) simulator = candidate;
        UseHardwareIfConnected();
    }

    private void UseHardwareIfConnected()
    {
        // Keep InputActionManager on the same object enabled for both modes.
        if (simulator == null || !simulator.enabled || !XRSettings.isDeviceActive) return;
        if (simulator.TryGetComponent(out B1SimulatorPositionMode keyboard)) keyboard.enabled = false;
        simulator.enabled = false;
    }

    private void OnEnable()
    {
        foreach (var near in GetComponentsInChildren<XRDirectInteractor>(true))
        {
            var controller = near.GetComponentInParent<ActionBasedController>();
            if (controller == null) continue;
            var axis = controller.translateAnchorAction.action;
            if (axis?.actionMap?.asset == null) continue;
            foreach (var ray in controller.GetComponentsInChildren<XRRayInteractor>(true))
            {
                if (ray.GetComponentInParent<ActionBasedController>() != controller) continue;
                ray.allowAnchorControl = true;
                ray.translateSpeed = metresPerSecond;
            }
            hands.Add(new Hand(near, axis));
        }
    }

    private void Update()
    {
        UseHardwareIfConnected();
        foreach (var hand in hands) hand.Update(metresPerSecond, directReach);
    }

    private void OnDisable()
    {
        foreach (var hand in hands) hand.Dispose();
        hands.Clear();
    }

    private sealed class Hand
    {
        private readonly XRDirectInteractor near;
        private readonly InputAction axis;
        private readonly InputActionMap movement;
        private readonly List<InputAction> suspended = new();
        private Transform anchor;
        private Vector3 home;
        private float distance;

        public Hand(XRDirectInteractor near, InputAction axis)
        {
            this.near = near;
            this.axis = axis;
            var map = axis.actionMap;
            movement = map.asset.FindActionMap(map.name.Replace(" Interaction", " Locomotion"));
            near.selectEntered.AddListener(Grab);
            near.selectExited.AddListener(Release);
        }

        private void Grab(SelectEnterEventArgs args)
        {
            if (args.interactableObject is not XRGrabInteractable || anchor != null) return;
            anchor = near.attachTransform;
            if (anchor == null) return;
            home = anchor.localPosition;
            distance = 0;
            if (movement == null) return;
            foreach (var action in movement.actions)
            {
                if (!action.enabled || (action.name != "Move" && action.name != "Turn" &&
                    action.name != "Snap Turn" && action.name != "Teleport Mode Activate")) continue;
                suspended.Add(action);
                action.Disable();
            }
        }

        public void Update(float speed, float limit)
        {
            if (anchor == null && suspended.Count == 0) return;
            float y = axis.ReadValue<Vector2>().y;
            if (anchor == null)
            {
                if (Mathf.Abs(y) < .15f) Resume();
                return;
            }
            if (Mathf.Abs(y) < .15f) return;
            distance = Mathf.Clamp(distance + y * speed * Time.deltaTime, 0, limit);
            anchor.localPosition = home + anchor.localRotation * Vector3.forward * distance;
        }

        private void Release(SelectExitEventArgs args)
        {
            if (anchor != null) anchor.localPosition = home;
            anchor = null;
        }

        private void Resume()
        {
            foreach (var action in suspended) action.Enable();
            suspended.Clear();
        }

        public void Dispose()
        {
            if (near != null)
            {
                near.selectEntered.RemoveListener(Grab);
                near.selectExited.RemoveListener(Release);
            }
            Release(null);
            Resume();
        }
    }
}
