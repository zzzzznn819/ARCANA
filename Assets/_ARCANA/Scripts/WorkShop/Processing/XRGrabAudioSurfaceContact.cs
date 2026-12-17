using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

[DisallowMultipleComponent]
public sealed class XRGrabAudioSurfaceContact : MonoBehaviour
{
    private XRGrabInteractable grab;

    internal void Bind(XRGrabInteractable interactable) => grab = interactable;

    private void OnCollisionEnter(Collision collision) => Report(collision);
    private void OnCollisionStay(Collision collision) => Report(collision);

    private void Report(Collision collision)
    {
        if (grab == null || grab.isSelected)
            return;

        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint contact = collision.GetContact(i);
            if (Vector3.Dot(contact.normal, Vector3.up) < .5f)
                continue;
            XRGrabAudioFeedback.TouchSurface(grab, contact.point);
            return;
        }
    }
}
