using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

[DisallowMultipleComponent]
[RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
public sealed class WorkshopStationTool : MonoBehaviour
{
    [SerializeField] private XRGrabAudioFeedback.AudioCategory audioCategory;

    public XRGrabAudioFeedback.AudioCategory AudioCategory => audioCategory;

    private void Awake()
    {
        // The prefab hierarchy defines the initial pose. The rigidbody moves independently in play.
        transform.SetParent(null, true);
    }
}
