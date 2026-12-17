
using UnityEngine;
using UnityEngine.UI;
using TMPro;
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

    [Header("Order Settings")]
    public PotionType[] allPotions;

    [Header("Customer")]
    public CustomerController customerController;

    private PotionType currentPotion;
    private int currentOrderQuantity;

    private bool hasActiveOrder = false;
    private bool isOrderPanelOpen = false;
    private bool isProcessingDelivery = false;

    private void Start()
    {
        if (orderPanel != null)
            orderPanel.SetActive(false);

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
    }

    // ==================================
    // CHECK POTION UNLOCK STATUS
    // ==================================

    private bool IsPotionUnlocked(PotionType potion)
    {
        if (GameManager.Instance == null)
            return false;

        SeedType seed1;
        SeedType seed2;

        if (!GetRequiredSeeds(potion, out seed1, out seed2))
            return false;

        return
            GameManager.Instance.IsUnlocked(seed1) &&
            GameManager.Instance.IsUnlocked(seed2);
    }

    // ==================================
    // POTION RECIPE REQUIREMENTS
    // ==================================

    private bool GetRequiredSeeds(
        PotionType potion,
        out SeedType seed1,
        out SeedType seed2)
    {
        seed1 = SeedType.GreenHerbSeed;
        seed2 = SeedType.PurificationMushroomSpore;

        switch (potion)
        {
            case PotionType.antidote_potion:
                seed1 = SeedType.GreenHerbSeed;
                seed2 = SeedType.PurificationMushroomSpore;
                break;

            case PotionType.healing_potion:
            case PotionType.spider_silk_bandage_potion:
                seed1 = SeedType.GreenHerbSeed;
                seed2 = SeedType.GiantMushroomSpore;
                break;

            case PotionType.strength_potion:
            case PotionType.spider_strength_potion:
                seed1 = SeedType.FlameHerbSeed;
                seed2 = SeedType.PurificationMushroomSpore;
                break;

            case PotionType.speed_potion:
            case PotionType.climbing_potion:
                seed1 = SeedType.FlameHerbSeed;
                seed2 = SeedType.GiantMushroomSpore;
                break;

            case PotionType.invisibility_potion:
            case PotionType.silence_potion:
                seed1 = SeedType.MoonlightHerbSeed;
                seed2 = SeedType.PurificationMushroomSpore;
                break;

            case PotionType.night_vision_potion:
            case PotionType.tracking_potion:
                seed1 = SeedType.GreenHerbSeed;
                seed2 = SeedType.MutantMushroomSpore;
                break;

            case PotionType.levitation_potion:
            case PotionType.suspended_thread_potion:
                seed1 = SeedType.FlameHerbSeed;
                seed2 = SeedType.MutantMushroomSpore;
                break;

            case PotionType.growth_potion:
            case PotionType.spider_armor_potion:
                seed1 = SeedType.MoonlightHerbSeed;
                seed2 = SeedType.GiantMushroomSpore;
                break;

            case PotionType.voice_changing_potion:
            case PotionType.phantom_sound_potion:
                seed1 = SeedType.MoonlightHerbSeed;
                seed2 = SeedType.MutantMushroomSpore;
                break;

            default:
                return false;
        }

        return true;
    }

    // ==================================
    // GET AVAILABLE POTIONS
    // ==================================

    private List<PotionType> GetAvailablePotions()
    {
        List<PotionType> available = new List<PotionType>();

        if (allPotions == null)
            return available;

        foreach (PotionType potion in allPotions)
        {
            if (IsPotionUnlocked(potion) &&
                !available.Contains(potion))
            {
                available.Add(potion);
            }
        }

        return available;
    }

    // ==================================
    // CREATE NEW ORDER
    // ==================================

    public bool StartNewOrder()
    {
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

        currentPotion = availablePotions[
            Random.Range(0, availablePotions.Count)
        ];

        currentOrderQuantity = 1;

        hasActiveOrder = true;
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
            currentPotion +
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

        if (potions.Count != currentOrderQuantity)
        {
            ShowMessage(
                "Wrong Quantity! Required: " +
                currentOrderQuantity
            );
            return;
        }

        int totalReward = 0;

        foreach (PotionItem potion in potions)
        {
            if (potion == null ||
                potion.potionType != currentPotion)
            {
                ShowMessage(
                    "Wrong Potion! Please check the order."
                );
                return;
            }

            totalReward += Mathf.Max(
                0,
                potion.reward_per_potion
            );
        }

        if (GameManager.Instance == null)
        {
            ShowMessage("GameManager Not Found!");
            return;
        }

        isProcessingDelivery = true;

        GameManager.Instance.AddCoins(totalReward);

        foreach (PotionItem potion in potions)
        {
            if (potion != null)
                Destroy(potion.gameObject);
        }

        deliveryTray.ClearTray();

        hasActiveOrder = false;
        isOrderPanelOpen = false;
        if (customerController != null)
            customerController.LeaveShop();

        if (orderPanel != null)
            orderPanel.SetActive(false);

        if (confirmButton != null)
            confirmButton.gameObject.SetActive(false);

        if (statusText != null)
            statusText.text =
                "Delivery Successful! +" +
                totalReward + " Coins";

        if (orderItemText != null)
            orderItemText.text = "Order Completed!";

        Debug.Log("Delivery Successful! Reward: " + totalReward);
    }

    // ==================================
    // MESSAGE
    // ==================================

    private void ShowMessage(string message)
    {
        if (statusText != null)
            statusText.text = message;

        Debug.Log(message);
    }

    // ==================================
    // POTION NAME
    // ==================================
    // 提供 NPC 取得目前訂單的藥水名稱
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

            case PotionType.night_vision_potion:
                return "Night Vision Potion";

            case PotionType.levitation_potion:
                return "Levitation Potion";

            case PotionType.growth_potion:
                return "Growth Potion";

            case PotionType.voice_changing_potion:
                return "Voice Changing Potion";

            case PotionType.spider_silk_bandage_potion:
                return "Spider Silk Bandage Potion";

            case PotionType.spider_strength_potion:
                return "Spider Strength Potion";

            case PotionType.climbing_potion:
                return "Climbing Potion";

            case PotionType.silence_potion:
                return "Silence Potion";

            case PotionType.tracking_potion:
                return "Tracking Potion";

            case PotionType.suspended_thread_potion:
                return "Suspended Thread Potion";

            case PotionType.spider_armor_potion:
                return "Spider Armor Potion";

            case PotionType.phantom_sound_potion:
                return "Phantom Sound Potion";

            default:
                return type.ToString();
        }
    }
}
