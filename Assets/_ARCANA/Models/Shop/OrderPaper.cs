
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public class OrderPaper : MonoBehaviour
{
    [Header("XR Interaction")]
    public XRBaseInteractable paperInteractable;

    [Header("Order System")]
    public OrderManager orderManager;

    [SerializeField] private Material outlineMaterial;

    private static readonly Color OutlineColor = new Color(1f, .76f, .28f, 1f);
    private ProcessingGuideOutline outline;

    private void LateUpdate() => UpdateHighlight();

    private void UpdateHighlight()
    {
        if (orderManager == null || !orderManager.HasUnreadOrder)
        {
            ClearHighlight();
            return;
        }

        if (outline != null || outlineMaterial == null) return;
        outline = new ProcessingGuideOutline(gameObject, outlineMaterial, null);
        outline.Apply(OutlineColor, .0025f, 1f);
    }

    private void ClearHighlight()
    {
        outline?.Dispose();
        outline = null;
    }

    private void OnEnable()
    {
        if (paperInteractable != null)
        {
            paperInteractable.selectEntered.AddListener(OnPaperPressed);
        }
    }

    private void OnDisable()
    {
        ClearHighlight();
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
            UpdateHighlight();
        }
        else
        {
            Debug.LogWarning("OrderManager Not Found!");
        }
    }
}
