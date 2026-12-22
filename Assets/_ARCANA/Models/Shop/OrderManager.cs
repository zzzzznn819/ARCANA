
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System.Collections.Generic;

public class OrderManager : MonoBehaviour
{
    [Header("Order UI")]
    public GameObject orderPanel;
    public TMP_Text orderItemText;
    public TMP_Text statusText;
    public Button confirmButton;

    [Header("Delivery Tray")]
    public DeliveryTray deliveryTray;

    [Header("Customer")]
    public CustomerController customerController;

    [Header("Transaction Sound")]
    public AudioSource audioSource;
    public AudioClip successSound;

    [Header("Warning Popup")]
    public GameObject warningPanel;
    public TMP_Text warningText;
    public float warningDuration = 2f;

    private Coroutine warningCoroutine;

    private PotionType currentPotion;
    private int currentOrderQuantity;

    private bool hasActiveOrder = false;
    private bool isOrderPanelOpen = false;
    private bool isProcessingDelivery = false;
    private bool shopClosed;

    private bool hasReadOrder;

    public bool HasUnreadOrder => hasActiveOrder && !hasReadOrder;
    public bool MatchesActiveOrder(PotionType type) => hasActiveOrder && !isProcessingDelivery && currentPotion == type;

    // ==================================
    // START
    // ==================================

    private void Start()
    {
        if (orderPanel != null)
            orderPanel.SetActive(false);

        if (warningPanel != null)
            warningPanel.SetActive(false);

        if (confirmButton != null)
        {
            confirmButton.onClick.RemoveListener(ConfirmDelivery);
            confirmButton.onClick.AddListener(ConfirmDelivery);
            confirmButton.gameObject.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (confirmButton != null)
            confirmButton.onClick.RemoveListener(ConfirmDelivery);

        if (warningCoroutine != null)
            StopCoroutine(warningCoroutine);
    }

    // ==================================
    // GET AVAILABLE POTIONS
    // ==================================

    private List<PotionType> GetAvailablePotions()
    {
        // 不檢查種子解鎖狀態
        // 訂單固定只使用以下五種藥水

        var book = FindFirstObjectByType<Arcana.Books.MagicBook>();
        if (book != null && book.Content != null)
        {
            var available = new List<PotionType>();
            foreach (var page in book.Content.pages)
                if (page.IsRecipe && book.Content.Known(page.recipe) &&
                    page.recipe.TryGetShopPotionType(out var type) && !available.Contains(type))
                    available.Add(type);
            return available;
        }

        return new List<PotionType>
        {
            PotionType.antidote_potion,
            PotionType.healing_potion,
            PotionType.strength_potion,
            PotionType.speed_potion,
            PotionType.invisibility_potion
        };
    }

    // ==================================
    // CREATE ORDER FOR CUSTOMER
    // ==================================

    public bool StartNewOrder(CustomerController customer)
    {
        if (shopClosed) return false;
        if (customer == null)
        {
            Debug.LogWarning("Customer is missing!");
            return false;
        }

        if (hasActiveOrder)
        {
            Debug.Log("Please complete the current order first!");
            return false;
        }

        customerController = customer;

        return StartNewOrder();
    }

    // ==================================
    // CREATE NEW ORDER
    // ==================================

    public bool StartNewOrder()
    {
        if (shopClosed) return false;
        if (hasActiveOrder)
        {
            Debug.Log("Please complete the current order first!");
            return false;
        }

        if (GameManager.Instance == null)
        {
            Debug.LogWarning("GameManager Not Found!");
            return false;
        }

        List<PotionType> availablePotions =
            GetAvailablePotions();

        if (availablePotions.Count == 0)
        {
            Debug.LogWarning("No available potions!");
            return false;
        }

        // 隨機抽出五種藥水其中一種
        currentPotion = availablePotions[
            Random.Range(0, availablePotions.Count)
        ];

        // 每張訂單需求數量為 1
        currentOrderQuantity = 1;

        hasActiveOrder = true;
        hasReadOrder = false;
        isOrderPanelOpen = false;
        isProcessingDelivery = false;

        if (orderPanel != null)
            orderPanel.SetActive(false);

        if (statusText != null)
            statusText.text = "Waiting for delivery...";

        if (deliveryTray != null)
            deliveryTray.ClearTray();

        if (confirmButton != null)
            confirmButton.gameObject.SetActive(false);

        Debug.Log(
            "New Order: " +
            GetPotionName(currentPotion) +
            " x " +
            currentOrderQuantity
        );

        return true;
    }

    // ==================================
    // ORDER PAPER UI
    // ==================================

    public void ToggleOrderPanel()
    {
        if (!hasActiveOrder)
        {
            Debug.Log("No active order!");
            return;
        }

        isOrderPanelOpen = !isOrderPanelOpen;
        if (isOrderPanelOpen) hasReadOrder = true;

        if (orderPanel != null)
            orderPanel.SetActive(isOrderPanelOpen);

        if (isOrderPanelOpen)
            ShowOrderDetails();
    }

    private void ShowOrderDetails()
    {
        if (orderItemText != null)
        {
            orderItemText.text =
                GetPotionName(currentPotion) +
                "\nQuantity: " +
                currentOrderQuantity;
        }
    }

    // ==================================
    // UPDATE CONFIRM BUTTON
    // ==================================

    public void UpdateDeliveryButton()
    {
        if (confirmButton == null || deliveryTray == null)
            return;

        bool canShowButton =
            hasActiveOrder &&
            !isProcessingDelivery &&
            deliveryTray.GetPotionCount() > 0;

        confirmButton.gameObject.SetActive(canShowButton);
    }

    // ==================================
    // CONFIRM DELIVERY
    // ==================================

    public void ConfirmDelivery()
    {
        if (!hasActiveOrder || isProcessingDelivery)
            return;

        if (deliveryTray == null)
        {
            ShowMessage("Delivery Tray Not Found!");
            return;
        }

        List<PotionItem> potions =
            deliveryTray.GetAllPotions();

        // 檢查數量
        if (potions.Count != currentOrderQuantity)
        {
            ShowMessage(
                "Wrong Quantity! Required: " +
                currentOrderQuantity +
                ". Please check your delivery."
            );
            return;
        }

        int totalReward = 0;

        // 檢查藥水種類
        foreach (PotionItem potion in potions)
        {
            if (potion == null ||
                potion.potionType != currentPotion)
            {
                ShowMessage(
                    "Incorrect Item! Please place the correct potion."
                );
                return;
            }

            totalReward += Mathf.Max(
                0,
                potion.reward_per_potion
            );
        }

        // 檢查 GameManager
        if (GameManager.Instance == null)
        {
            ShowMessage("GameManager Not Found!");
            return;
        }

        isProcessingDelivery = true;

        // 增加金幣
        GameManager.Instance.AddCoins(totalReward);

        // 播放交易成功音效
        if (audioSource != null && successSound != null)
        {
            audioSource.PlayOneShot(successSound);
        }

        // 移除已交付的藥水
        foreach (PotionItem potion in potions)
        {
            if (potion != null)
                Destroy(potion.gameObject);
        }

        deliveryTray.ClearTray();

        // 保存這次交易的客人
        CustomerController finishedCustomer =
            customerController;

        hasActiveOrder = false;
        isOrderPanelOpen = false;

        // 清除客人引用
        customerController = null;

        // 客人離開
        if (finishedCustomer != null)
        {
            if (finishedCustomer.queueManager != null)
                finishedCustomer.queueManager.NotifyOrderCompleted(finishedCustomer);
            finishedCustomer.LeaveShop();
        }

        if (orderPanel != null)
            orderPanel.SetActive(false);

        if (confirmButton != null)
            confirmButton.gameObject.SetActive(false);

        // 顯示交易成功訊息
        if (statusText != null)
        {
            statusText.text =
                "Delivery Successful! +" +
                totalReward + " Coins";
        }

        if (orderItemText != null)
            orderItemText.text = "Order Completed!";

        Debug.Log("Delivery Successful! Reward: " + totalReward);
    }

    // ==================================
    // WARNING POPUP MESSAGE
    // ==================================

    public void OpenShop()
    {
        shopClosed = false;
        if (statusText != null) statusText.text = string.Empty;
    }

    public void CloseShop()
    {
        shopClosed = true;
        hasActiveOrder = false;
        isOrderPanelOpen = false;
        isProcessingDelivery = false;
        customerController = null;
        currentOrderQuantity = 0;

        if (orderPanel != null) orderPanel.SetActive(false);
        if (confirmButton != null) confirmButton.gameObject.SetActive(false);
        if (statusText != null) statusText.text = string.Empty;
        if (orderItemText != null) orderItemText.text = string.Empty;
        if (warningCoroutine != null)
        {
            StopCoroutine(warningCoroutine);
            warningCoroutine = null;
        }
        if (warningPanel != null) warningPanel.SetActive(false);
        if (deliveryTray != null) deliveryTray.ClearTray();
    }

    private void ShowMessage(string message)
    {
        Debug.Log(message);

        if (warningPanel == null || warningText == null)
        {
            Debug.LogWarning(
                "Warning Popup is not assigned in Inspector!"
            );
            return;
        }

        warningText.text = message;
        warningPanel.SetActive(true);

        if (warningCoroutine != null)
        {
            StopCoroutine(warningCoroutine);
        }

        warningCoroutine = StartCoroutine(HideWarningAfterDelay());
    }

    private IEnumerator HideWarningAfterDelay()
    {
        yield return new WaitForSeconds(warningDuration);

        if (warningPanel != null)
            warningPanel.SetActive(false);

        warningCoroutine = null;
    }

    // ==================================
    // POTION NAME
    // ==================================

    public string GetCurrentOrderPotionName()
    {
        if (!hasActiveOrder)
            return "";

        return GetPotionName(currentPotion);
    }

    private string GetPotionName(PotionType type)
    {
        switch (type)
        {
            case PotionType.antidote_potion:
                return "Antidote Potion";

            case PotionType.healing_potion:
                return "Healing Potion";

            case PotionType.strength_potion:
                return "Strength Potion";

            case PotionType.speed_potion:
                return "Speed Potion";

            case PotionType.invisibility_potion:
                return "Invisibility Potion";

            default:
                var book = FindFirstObjectByType<Arcana.Books.MagicBook>();
                if (book != null && book.Content != null)
                    foreach (var page in book.Content.pages)
                        if (page.IsRecipe && page.recipe.TryGetShopPotionType(out var recipeType) && recipeType == type)
                            return page.title;
                return System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(type.ToString().Replace('_', ' '));
        }
    }
}
