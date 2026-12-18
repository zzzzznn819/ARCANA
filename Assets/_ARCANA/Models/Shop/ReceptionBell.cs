
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using TMPro;

public class ReceptionBell : MonoBehaviour
{
    [Header("Bell")]
    public XRBaseInteractable bellInteractable;

    [Header("Bell Sound")]
    public AudioSource bellAudio;

    [Header("Queue System")]
    public QueueManager queueManager;

    [Header("Notification UI")]
    public GameObject notificationUI;
    public TMP_Text notificationText;
    public float notificationDuration = 3f;

    private void Start()
    {
        // 一開始隱藏通知
        if (notificationUI != null)
        {
            notificationUI.SetActive(false);
        }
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

        // 檢查排隊系統
        if (queueManager == null)
        {
            Debug.LogWarning("Queue Manager is missing!");
            ShowNotification("Queue System Error!");
            return;
        }

        // 啟動排隊系統
        // QueueManager 會自行判斷是否已經啟動
        queueManager.StartQueue();

        ShowNotification("Customers Are Waiting!");
    }

    private void ShowNotification(string message)
    {
        if (notificationUI != null)
        {
            notificationUI.SetActive(true);
        }

        if (notificationText != null)
        {
            notificationText.text = message;
        }

        CancelInvoke(nameof(HideNotification));

        Invoke(
            nameof(HideNotification),
            notificationDuration
        );
    }

    private void HideNotification()
    {
        if (notificationUI != null)
        {
            notificationUI.SetActive(false);
        }
    }
}
