using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

[DefaultExecutionOrder(XRInteractionUpdateOrder.k_DeviceSimulator - 1)]
[RequireComponent(typeof(XRDeviceSimulator))]
public sealed class B1SimulatorPositionMode : MonoBehaviour
{
    private XRDeviceSimulator simulator;
    private Transform keyboardFrame;
    private Transform view;
    private XRDeviceSimulator.Space defaultKeyboardSpace;
    private InputActionAsset horizontalInput;
    private InputActionReference horizontalAction;
    private InputActionReference defaultHorizontalAction;

    private void Configure()
    {
        simulator = GetComponent<XRDeviceSimulator>();
        simulator.axis2DTargets = XRDeviceSimulator.Axis2DTargets.Position;
        defaultKeyboardSpace = simulator.keyboardTranslateSpace;
        defaultHorizontalAction = simulator.keyboardXTranslateAction;

        // Keep the simulator's action asset shared, with a scene-local F alias for D.
        horizontalInput = ScriptableObject.CreateInstance<InputActionAsset>();
        InputAction horizontal = horizontalInput.AddActionMap("Processing Movement").AddAction("Horizontal");
        horizontal.AddCompositeBinding("1DAxis")
            .With("Negative", "<Keyboard>/a")
            .With("Positive", "<Keyboard>/d")
            .With("Positive", "<Keyboard>/f");
        horizontalAction = InputActionReference.Create(horizontal);
        simulator.keyboardXTranslateAction = horizontalAction;
        horizontal.Enable();
    }

    private void Update()
    {
        if (horizontalInput == null)
            Configure();

        Camera main = Camera.main;
        if (main == null || (!simulator.manipulatingLeftDevice && !simulator.manipulatingRightDevice))
        {
            RestoreCamera();
            return;
        }

        view = main.transform;
        if (keyboardFrame == null)
            keyboardFrame = new GameObject("Simulator keyboard axes") { hideFlags = HideFlags.HideAndDontSave }.transform;

        // Flatten view pitch so Q/E stay vertical and W/S move along the work surface.
        Vector3 forward = Vector3.ProjectOnPlane(view.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.Cross(view.right, Vector3.up);
        keyboardFrame.SetParent(view.parent, false);
        keyboardFrame.SetPositionAndRotation(view.position, Quaternion.LookRotation(forward, Vector3.up));
        simulator.cameraTransform = keyboardFrame;
        simulator.keyboardTranslateSpace = XRDeviceSimulator.Space.Screen;
    }

    private void OnDisable()
    {
        if (horizontalInput == null)
            return;

        RestoreCamera();
        simulator.keyboardXTranslateAction = defaultHorizontalAction;
        horizontalInput.Disable();
        Destroy(horizontalAction);
        Destroy(horizontalInput);
        horizontalInput = null;
        if (keyboardFrame != null)
            Destroy(keyboardFrame.gameObject);
    }

    private void RestoreCamera()
    {
        if (simulator.cameraTransform == keyboardFrame && view != null)
            simulator.cameraTransform = view;
        simulator.keyboardTranslateSpace = defaultKeyboardSpace;
    }
}
