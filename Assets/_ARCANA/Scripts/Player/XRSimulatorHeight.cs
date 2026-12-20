using UnityEngine;
using System.Collections;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

public class XRSimulatorHeight : MonoBehaviour
{
    [SerializeField]
    private float simulatorHeight = 1.6f;

#if UNITY_EDITOR
    private IEnumerator Start()
    {
        yield return null;

        XRDeviceSimulator simulator =
            FindFirstObjectByType<XRDeviceSimulator>();

        if (simulator != null && simulator.isActiveAndEnabled)
        {
            Vector3 position = transform.localPosition;
            position.y = simulatorHeight;
            transform.localPosition = position;

            Debug.Log("XR Simulator Height 已設定為 1.6 公尺");
        }
    }
#endif
}