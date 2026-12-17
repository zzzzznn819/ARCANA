
using UnityEngine;
using TMPro;
using System.Collections;

public class CustomerController : MonoBehaviour
{
    [Header("Movement")]
    public Transform targetPoint;
    public Transform exitPoint;
    public float moveSpeed = 1.5f;
    public float stopDistance = 0.1f;

    [Header("Ghost Model")]
    public Transform ghostModel;
    public float rotationSpeed = 5f;
    public float modelRotationOffset = 0f;

    [Header("Floating")]
    public float floatHeight = 0.15f;
    public float floatSpeed = 2f;

    [Header("Speech Bubble")]
    public GameObject speechBubble;
    public TMP_Text bubbleText;
    public float bubbleDuration = 5f;
    public float typingSpeed = 0.05f;

    [Header("Order System")]
    public OrderManager orderManager;

    private bool isMoving = false;
    private bool isLeaving = false;
    private bool hasArrived = false;

    private Vector3 basePosition;
    private float floatTimer = 0f;

    private Quaternion modelStartRotation;
    private Coroutine typingCoroutine;

    private void Awake()
    {
        if (ghostModel != null)
        {
            modelStartRotation = ghostModel.localRotation;
        }
    }

    private void OnEnable()
    {
        isMoving = false;
        isLeaving = false;
        hasArrived = false;

        floatTimer = 0f;
        basePosition = transform.position;

        if (ghostModel != null)
        {
            ghostModel.localRotation = modelStartRotation;
        }

        CancelInvoke(nameof(HideSpeechBubble));

        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
            typingCoroutine = null;
        }

        if (speechBubble != null)
        {
            speechBubble.SetActive(false);
        }
    }

    private void Update()
    {
        if (isMoving)
        {
            MoveToTarget();
        }
        else if (isLeaving)
        {
            MoveToExit();
        }
        else if (hasArrived)
        {
            FloatIdle();
        }
    }

    // 開始前往櫃檯
    public void StartWalking()
    {
        if (targetPoint == null)
        {
            Debug.LogWarning("Target Point is missing!");
            return;
        }

        CancelInvoke(nameof(HideSpeechBubble));

        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
            typingCoroutine = null;
        }

        isMoving = true;
        isLeaving = false;
        hasArrived = false;

        if (speechBubble != null)
        {
            speechBubble.SetActive(false);
        }
    }

    // 飄向櫃檯
    private void MoveToTarget()
    {
        transform.position = Vector3.MoveTowards(
            transform.position,
            targetPoint.position,
            moveSpeed * Time.deltaTime
        );

        if (Vector3.Distance(transform.position, targetPoint.position)
            <= stopDistance)
        {
            isMoving = false;
            hasArrived = true;

            basePosition = transform.position;

            ShowSpeechBubble();
        }
    }

    // 原地上下浮動
    private void FloatIdle()
    {
        floatTimer += Time.deltaTime;

        Vector3 position = basePosition;

        position.y += Mathf.Sin(floatTimer * floatSpeed)
                      * floatHeight;

        transform.position = position;
    }

    // 顯示訂單對話
    private void ShowSpeechBubble()
    {
        if (speechBubble != null)
        {
            speechBubble.SetActive(true);
        }

        string message;

        if (orderManager != null)
        {
            string potionName =
                orderManager.GetCurrentOrderPotionName();

            message = "Hello! I would like a bottle of "
                      + potionName + ".";
        }
        else
        {
            message = "Hello! I would like to place an order.";
        }

        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
        }

        typingCoroutine = StartCoroutine(TypeText(message));

        CancelInvoke(nameof(HideSpeechBubble));

        float typingTime = message.Length * typingSpeed;

        Invoke(
            nameof(HideSpeechBubble),
            typingTime + bubbleDuration
        );
    }

    // 逐字顯示文字
    private IEnumerator TypeText(string message)
    {
        if (bubbleText == null)
        {
            yield break;
        }

        bubbleText.text = "";

        foreach (char letter in message)
        {
            bubbleText.text += letter;

            yield return new WaitForSeconds(typingSpeed);
        }

        typingCoroutine = null;
    }

    // 隱藏對話框
    private void HideSpeechBubble()
    {
        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
            typingCoroutine = null;
        }

        if (speechBubble != null)
        {
            speechBubble.SetActive(false);
        }
    }

    // 訂單完成，準備離開
    public void LeaveShop()
    {
        if (exitPoint == null)
        {
            Debug.LogWarning("Exit Point is missing!");
            return;
        }

        CancelInvoke(nameof(HideSpeechBubble));

        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
            typingCoroutine = null;
        }

        isMoving = false;
        isLeaving = true;
        hasArrived = false;

        if (speechBubble != null)
        {
            speechBubble.SetActive(false);
        }
    }

    // 轉向出口並飄走
    private void MoveToExit()
    {
        Vector3 direction = exitPoint.position - transform.position;

        // 忽略高度差，只計算水平方向
        direction.y = 0f;

        if (direction.sqrMagnitude > 0.001f && ghostModel != null)
        {
            float targetAngle =
                Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

            targetAngle += modelRotationOffset;

            // 只旋轉模型的 Y 軸
            Quaternion targetRotation =
                Quaternion.Euler(0f, targetAngle, 0f)
                * modelStartRotation;

            ghostModel.rotation = Quaternion.Slerp(
                ghostModel.rotation,
                targetRotation,
                rotationSpeed * Time.deltaTime
            );
        }

        // 父物件只負責移動
        transform.position = Vector3.MoveTowards(
            transform.position,
            exitPoint.position,
            moveSpeed * Time.deltaTime
        );

        if (Vector3.Distance(transform.position, exitPoint.position)
            <= stopDistance)
        {
            isLeaving = false;
            gameObject.SetActive(false);
        }
    }

    public bool HasArrived()
    {
        return hasArrived;
    }
}
