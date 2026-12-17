
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using TMPro;

public class ReceptionBell : MonoBehaviour
{
    [Header("Bell")]
    public XRBaseInteractable bellInteractable;

    [Header("Bell Sound")]
    public AudioSource bellAudio;

    [Header("Order System")]
    public OrderManager orderManager;

    [Header("Customer")]
    public GameObject customerInScene;
    public CustomerController customerController;

    [Header("Notification UI")]
    public GameObject notificationUI;
    public TMP_Text notificationText;
    public float notificationDuration = 3f;

    private void Start()
    {
        // 一開始隱藏通知
        if (notificationUI != null)
            notificationUI.SetActive(false);

        // 遊戲開始時隱藏 NPC
        if (customerInScene != null)
            customerInScene.SetActive(false);
    }

    private void OnEnable()
    {
        if (bellInteractable != null)
        {
            bellInteractable.selectEntered.AddListener(OnBellPressed);
        }
    }

    private void OnDisable()
    {
        if (bellInteractable != null)
        {
            bellInteractable.selectEntered.RemoveListener(OnBellPressed);
        }
    }

    private void OnBellPressed(SelectEnterEventArgs args)
    {
        // 每次按下實體鈴鐺都播放音效
        if (bellAudio != null)
        {
            bellAudio.Play();
        }

        // 檢查訂單系統
        if (orderManager == null)
            return;

        // 如果客人還在場，不建立新訂單
        if (customerInScene != null && customerInScene.activeSelf)
        {
            ShowNotification("Please Complete Current Order First!");
            return;
        }

        // 建立新訂單
        bool created = orderManager.StartNewOrder();

        if (created)
        {
            // 顯示 NPC
            if (customerInScene != null)
            {
                customerInScene.SetActive(true);

                // 開始走向櫃檯
                if (customerController != null)
                {
                    customerController.StartWalking();
                }
                else
                {
                    Debug.LogWarning("Customer Controller is missing!");
                }
            }
            else
            {
                Debug.LogWarning("Customer In Scene is missing!");
            }

            ShowNotification("New Order Available!");
        }
        else
        {
            ShowNotification("Please Complete Current Order First!");
        }
    }

    private void ShowNotification(string message)
    {
        if (notificationUI != null)
            notificationUI.SetActive(true);

        if (notificationText != null)
            notificationText.text = message;

        CancelInvoke(nameof(HideNotification));
        Invoke(nameof(HideNotification), notificationDuration);
    }

    private void HideNotification()
    {
        if (notificationUI != null)
            notificationUI.SetActive(false);
    }
}
