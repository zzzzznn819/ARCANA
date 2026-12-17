
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public class OrderPaper : MonoBehaviour
{
    [Header("XR Interaction")]
    public XRBaseInteractable paperInteractable;

    [Header("Order System")]
    public OrderManager orderManager;

    private void OnEnable()
    {
        if (paperInteractable != null)
            paperInteractable.selectEntered.AddListener(OnPaperPressed);
    }

    private void OnDisable()
    {
        if (paperInteractable != null)
            paperInteractable.selectEntered.RemoveListener(OnPaperPressed);
    }

    private void OnPaperPressed(SelectEnterEventArgs args)
    {
        if (orderManager != null)
        {
            orderManager.ToggleOrderPanel();
        }
    }
}
