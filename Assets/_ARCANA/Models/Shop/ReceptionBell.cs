using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;

public class ReceptionBell : MonoBehaviour
{
    [Header("Bell")]
    public XRBaseInteractable bellInteractable;
    public AudioSource bellAudio;
    public QueueManager queueManager;
    [SerializeField] private Material outlineMaterial;

    [Header("Notification UI")]
    public GameObject notificationUI;
    public TMP_Text notificationText;
    public float notificationDuration = 3f;

    [Header("PC Mouse")]
    public Camera mainCamera;
    public float mouseRayDistance = 100f;

    private static readonly Color OutlineColor = new Color(1f, .76f, .28f, 1f);
    private int lastPressFrame = -1;
    private ProcessingGuideOutline outline;
    private Canvas actionSign;
    private TMP_Text actionText;
    private Canvas closedSign;

    private void OnEnable()
    {
        if (bellInteractable != null)
            bellInteractable.selectEntered.AddListener(OnBellPressed);

        if (queueManager != null)
            queueManager.ShopStateChanged += UpdateSigns;

        UpdateSigns();
    }

    private void OnDisable()
    {
        if (bellInteractable != null)
            bellInteractable.selectEntered.RemoveListener(OnBellPressed);

        if (queueManager != null)
            queueManager.ShopStateChanged -= UpdateSigns;

        HideNotification();
        if (actionSign != null) actionSign.gameObject.SetActive(false);
        if (closedSign != null) closedSign.gameObject.SetActive(false);
        SetHighlight(false);
    }

    private void Start() => HideNotification();

    private void OnBellPressed(SelectEnterEventArgs args) => PressBell();

    private void Update()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null || !Input.GetMouseButtonDown(0)) return;

        Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out RaycastHit hit, mouseRayDistance) &&
            hit.transform.IsChildOf(transform))
        {
            PressBell();
        }
    }

    private void LateUpdate()
    {
        if (mainCamera == null) return;
        PlaceSign(actionSign, transform.position + Vector3.up * .48f);
        if (closedSign != null && queueManager != null && queueManager.counterPoint != null)
            PlaceSign(closedSign, queueManager.counterPoint.position + Vector3.up * .38f);
    }

    private void PressBell()
    {
        if (lastPressFrame == Time.frameCount) return;
        lastPressFrame = Time.frameCount;

        if (queueManager == null)
        {
            Debug.LogWarning("Queue Manager is missing!");
            ShowNotification("Queue System Error!");
            return;
        }

        if (queueManager.IsClosing) return;
        if (bellAudio != null) bellAudio.Play();

        if (queueManager.IsOpen)
        {
            if (queueManager.TryCloseShop())
                HideNotification();
            else
                ShowNotification("Complete one order first!");
            return;
        }

        queueManager.StartQueue();
        ShowNotification(queueManager.IsOpen ? "Customers Are Waiting!" : "Queue System Error!");
    }

    private void UpdateSigns()
    {
        if (queueManager == null) return;

        string instruction = queueManager.State switch
        {
            QueueManager.ShopState.Ready => "Ring the bell to open",
            QueueManager.ShopState.Open when queueManager.CompletedOrders > 0 => "Ring the bell to close",
            QueueManager.ShopState.Closed => "Ring the bell to reopen",
            _ => null
        };
        SetHighlight(instruction != null);

        if (instruction != null)
        {
            if (actionSign == null)
            {
                actionSign = CreateSign("Service Bell Action", new Vector2(380, 62),
                    new Color(.11f, .073f, .034f, .96f), 30, out actionText);
            }
            actionText.text = instruction;
        }
        if (actionSign != null) actionSign.gameObject.SetActive(instruction != null);

        bool showClosed = queueManager.IsClosing || queueManager.State == QueueManager.ShopState.Closed;
        if (showClosed && closedSign == null)
        {
            closedSign = CreateSign("Shop Closed Status", new Vector2(400, 86),
                new Color(.24f, .064f, .052f, .97f), 40, out TMP_Text closedText);
            closedText.text = "Shop Closed";
        }
        if (closedSign != null) closedSign.gameObject.SetActive(showClosed);
    }

    private void SetHighlight(bool active)
    {
        if (!active)
        {
            outline?.Dispose();
            outline = null;
            return;
        }

        if (outline != null || outlineMaterial == null) return;
        outline = new ProcessingGuideOutline(gameObject, outlineMaterial, null);
        outline.Apply(OutlineColor, .0025f, 1f);
    }

    private Canvas CreateSign(string objectName, Vector2 size, Color background, float fontSize, out TMP_Text text)
    {
        var sign = new GameObject(objectName, typeof(RectTransform), typeof(Canvas), typeof(Image));
        var rect = (RectTransform)sign.transform;
        rect.localScale = Vector3.one * .0025f;
        rect.SetParent(transform, true);
        rect.sizeDelta = size;

        var canvas = sign.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var image = sign.GetComponent<Image>();
        image.color = background;
        image.raycastTarget = false;

        var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        var labelRect = (RectTransform)label.transform;
        labelRect.SetParent(rect, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(12, 4);
        labelRect.offsetMax = new Vector2(-12, -4);

        text = label.GetComponent<TextMeshProUGUI>();
        if (notificationText != null) text.font = notificationText.font;
        text.alignment = TextAlignmentOptions.Center;
        text.fontStyle = FontStyles.Bold;
        text.fontSize = fontSize;
        text.enableAutoSizing = true;
        text.fontSizeMin = fontSize * .7f;
        text.fontSizeMax = fontSize;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.color = new Color(1f, .94f, .79f);
        text.raycastTarget = false;
        return canvas;
    }

    private void PlaceSign(Canvas sign, Vector3 point)
    {
        if (sign == null || !sign.gameObject.activeSelf) return;
        Vector3 direction = point - mainCamera.transform.position;
        if (direction.sqrMagnitude > .001f)
            sign.transform.SetPositionAndRotation(point, Quaternion.LookRotation(direction, Vector3.up));
    }

    private void ShowNotification(string message)
    {
        if (notificationUI != null) notificationUI.SetActive(true);
        if (notificationText != null)
        {
            notificationText.enableAutoSizing = true;
            notificationText.fontSizeMin = 8f;
            notificationText.fontSizeMax = 25f;
            notificationText.textWrappingMode = TextWrappingModes.NoWrap;
            notificationText.text = message;
        }

        CancelInvoke(nameof(HideNotification));
        Invoke(nameof(HideNotification), notificationDuration);
    }

    private void HideNotification()
    {
        CancelInvoke(nameof(HideNotification));
        if (notificationUI != null) notificationUI.SetActive(false);
    }
}
