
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

    [Header("PC Mouse")]
    public Camera mainCamera;
    public float mouseRayDistance = 100f;

    // ==================================
    // START
    // ==================================

    private void Start()
    {
        // 一開始隱藏通知
        if (notificationUI != null)
        {
            notificationUI.SetActive(false);
        }

        // 自動取得主相機
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }
    }

    // ==================================
    // XR INTERACTION
    // ==================================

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

    // VR 控制器按鈴
    private void OnBellPressed(SelectEnterEventArgs args)
    {
        PressBell();
    }

    // ==================================
    // PC MOUSE INTERACTION
    // ==================================

    private void Update()
    {
        // PC 滑鼠左鍵
        if (Input.GetMouseButtonDown(0))
        {
            // 如果沒有指定相機，重新尋找
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }

            if (mainCamera == null)
            {
                Debug.LogWarning("Main Camera Not Found!");
                return;
            }

            // 從滑鼠位置發射射線
            Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);

            if (Physics.Raycast(
                ray,
                out RaycastHit hit,
                mouseRayDistance
            ))
            {
                // 點到接待鈴本體或其子物件
                if (hit.transform == transform ||
                    hit.transform.IsChildOf(transform))
                {
                    PressBell();
                }
            }
        }
    }

    // ==================================
    // COMMON BELL FUNCTION
    // ==================================

    private void PressBell()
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

    // ==================================
    // NOTIFICATION UI
    // ==================================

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

        // 取消之前的隱藏計時
        CancelInvoke(nameof(HideNotification));

        // 延遲隱藏通知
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
