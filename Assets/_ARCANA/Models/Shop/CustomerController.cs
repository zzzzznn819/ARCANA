
using UnityEngine;
using TMPro;
using System.Collections;

public class CustomerController : MonoBehaviour
{
    [Header("Movement")]
    public Transform targetPoint;
    public Transform customerTurnPoint;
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

    [Header("Queue System")]
    public QueueManager queueManager;

    private bool isMoving = false;
    private bool isMovingToQueue = false;
    private bool isLeaving = false;
    private bool hasArrived = false;
    private bool isWaiting = false;

    private Transform queueTarget;

    private Transform[] activePath;
    private int currentPathIndex = 0;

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
        ResetMovementState();

        basePosition = transform.position;

        if (ghostModel != null)
        {
            ghostModel.localRotation = modelStartRotation;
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
            MoveAlongPath();
        }
        else if (isMovingToQueue)
        {
            MoveToQueue();
        }
        else if (isLeaving)
        {
            MoveToExit();
        }
        else if (hasArrived || isWaiting)
        {
            FloatIdle();
        }
    }

    // 重設狀態
    private void ResetMovementState()
    {
        isMoving = false;
        isMovingToQueue = false;
        isLeaving = false;
        hasArrived = false;
        isWaiting = false;

        queueTarget = null;
        activePath = null;
        currentPathIndex = 0;

        floatTimer = 0f;

        CancelInvoke(nameof(HideSpeechBubble));

        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
            typingCoroutine = null;
        }
    }

    // 第一位客人從入口經過轉彎點前往櫃檯
    public void StartWalking()
    {
        BeginWalking(true);
    }

    // 排隊客人升到第一位，直接前往櫃檯
    public void StartWalkingDirect()
    {
        BeginWalking(false);
    }

    // 共用移動設定
    private void BeginWalking(bool useTurnPoint)
    {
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

        isMoving = true;
        isMovingToQueue = false;
        isLeaving = false;
        hasArrived = false;
        isWaiting = false;

        currentPathIndex = 0;
        queueTarget = null;

        if (useTurnPoint &&
            customerTurnPoint != null &&
            targetPoint != null)
        {
            activePath = new Transform[]
            {
                customerTurnPoint,
                targetPoint
            };
        }
        else if (targetPoint != null)
        {
            activePath = new Transform[]
            {
                targetPoint
            };
        }
        else
        {
            Debug.LogWarning(
                gameObject.name + " 缺少 Target Point！"
            );

            isMoving = false;
        }
    }

    // 沿著路徑移動
    private void MoveAlongPath()
    {
        if (activePath == null ||
            currentPathIndex >= activePath.Length)
        {
            ArriveAtCounter();
            return;
        }

        Transform destination = activePath[currentPathIndex];

        if (destination == null)
        {
            Debug.LogWarning(
                gameObject.name + " 的移動路徑點沒有設定！"
            );

            isMoving = false;
            return;
        }

        MoveTowardsPoint(destination);

        if (Vector3.Distance(
            transform.position,
            destination.position
        ) <= stopDistance)
        {
            currentPathIndex++;

            if (currentPathIndex >= activePath.Length)
            {
                ArriveAtCounter();
            }
        }
    }

    // 移動到指定位置
    private void MoveTowardsPoint(Transform destination)
    {
        Vector3 direction = destination.position - transform.position;

        RotateGhostTowards(direction);

        transform.position = Vector3.MoveTowards(
            transform.position,
            destination.position,
            moveSpeed * Time.deltaTime
        );
    }

    // 抵達櫃檯
    private void ArriveAtCounter()
    {
        isMoving = false;
        hasArrived = true;
        isWaiting = false;

        basePosition = transform.position;
        floatTimer = 0f;

        if (queueManager != null)
        {
            queueManager.CustomerArrived(this);
        }

        ShowSpeechBubble();
    }

    // 前往排隊位置
    public void MoveToQueuePosition(Transform point)
    {
        if (point == null)
            return;

        queueTarget = point;

        isMoving = false;
        isMovingToQueue = true;
        isLeaving = false;
        hasArrived = false;
        isWaiting = false;

        if (speechBubble != null)
        {
            speechBubble.SetActive(false);
        }
    }

    // 移動到排隊位置
    private void MoveToQueue()
    {
        if (queueTarget == null)
        {
            isMovingToQueue = false;
            return;
        }

        MoveTowardsPoint(queueTarget);

        if (Vector3.Distance(
            transform.position,
            queueTarget.position
        ) <= stopDistance)
        {
            isMovingToQueue = false;
            isWaiting = true;

            basePosition = transform.position;
            floatTimer = 0f;
        }
    }

    // 原地上下飄浮
    private void FloatIdle()
    {
        floatTimer += Time.deltaTime;

        Vector3 position = basePosition;

        position.y += Mathf.Sin(floatTimer * floatSpeed)
                      * floatHeight;

        transform.position = position;
    }

    // 模型朝移動方向旋轉
    private void RotateGhostTowards(Vector3 direction)
    {
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f ||
            ghostModel == null)
        {
            return;
        }

        float targetAngle =
            Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

        targetAngle += modelRotationOffset;

        Quaternion targetRotation =
            Quaternion.Euler(0f, targetAngle, 0f);

        ghostModel.rotation = Quaternion.Slerp(
            ghostModel.rotation,
            targetRotation,
            rotationSpeed * Time.deltaTime
        );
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
            yield break;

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

    // 訂單完成後離開
    public void LeaveShop()
    {
        if (exitPoint == null)
        {
            Debug.LogWarning(
                gameObject.name + " 缺少 Exit Point！"
            );

            return;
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

        isMoving = false;
        isMovingToQueue = false;
        isLeaving = true;
        hasArrived = false;
        isWaiting = false;
    }

    // 前往出口
    private void MoveToExit()
    {
        Vector3 direction = exitPoint.position - transform.position;

        RotateGhostTowards(direction);

        transform.position = Vector3.MoveTowards(
            transform.position,
            exitPoint.position,
            moveSpeed * Time.deltaTime
        );

        if (Vector3.Distance(
            transform.position,
            exitPoint.position
        ) <= stopDistance)
        {
            isLeaving = false;

            if (queueManager != null)
            {
                queueManager.CustomerFinished(this);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }
    }

    // 客人重新加入隊伍時使用
    public void ResetForQueueReuse()
    {
        ResetMovementState();

        basePosition = transform.position;

        if (speechBubble != null)
        {
            speechBubble.SetActive(false);
        }

        if (ghostModel != null)
        {
            ghostModel.localRotation = modelStartRotation;
        }
    }

    public bool HasArrived()
    {
        return hasArrived;
    }
}
