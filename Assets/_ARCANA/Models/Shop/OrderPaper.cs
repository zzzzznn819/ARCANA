
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public class OrderPaper : MonoBehaviour
{
    [Header("XR Interaction")]
    public XRBaseInteractable paperInteractable;

    [Header("Order System")]
    public OrderManager orderManager;

    // 防止重複開啟
    private void OnEnable()
    {
        if (paperInteractable != null)
        {
            paperInteractable.selectEntered.AddListener(OnPaperPressed);
        }
    }

    private void OnDisable()
    {
        if (paperInteractable != null)
        {
            paperInteractable.selectEntered.RemoveListener(OnPaperPressed);
        }
    }

    // VR 控制器點擊
    private void OnPaperPressed(SelectEnterEventArgs args)
    {
        OpenOrderPanel();
    }

    // PC 滑鼠點擊
    private void OnMouseDown()
    {
        OpenOrderPanel();
    }

    // 共用開啟訂單 UI 功能
    private void OpenOrderPanel()
    {
        if (orderManager != null)
        {
            orderManager.ToggleOrderPanel();
        }
        else
        {
            Debug.LogWarning("OrderManager Not Found!");
        }
    }
}
