
using UnityEngine;
using System.Collections.Generic;

public class QueueManager : MonoBehaviour
{
    [Header("Scene Customers - No Prefab")]
    public GameObject[] sceneCustomers;

    [Header("Queue Positions")]
    public Transform spawnPoint;
    public Transform counterPoint;
    public Transform[] queuePoints;
    public Transform exitPoint;

    [Header("Customer Turn Point")]
    public Transform customerTurnPoint;

    [Header("Order System")]
    public OrderManager orderManager;

    [Header("Queue Settings")]
    public int maxCustomers = 3;

    private List<CustomerController> customers =
        new List<CustomerController>();

    private CustomerController currentFrontCustomer;

    private Dictionary<CustomerController, Transform> assignedQueuePoints =
        new Dictionary<CustomerController, Transform>();

    public enum ShopState { Ready, Open, Closing, Closed }

    public ShopState State { get; private set; }
    public bool IsOpen => State == ShopState.Open;
    public bool IsClosing => State == ShopState.Closing;
    public int CompletedOrders { get; private set; }
    public event System.Action ShopStateChanged;

    // 記錄第一位客人是否已經開始過移動
    private bool hasStartedFirstCustomer = false;

    private void Awake()
    {
        if (sceneCustomers != null)
        {
            foreach (GameObject customer in sceneCustomers)
            {
                if (customer != null)
                {
                    customer.SetActive(false);
                }
            }
        }
    }

    // ==================================
    // START QUEUE
    // ==================================

    public void StartQueue()
    {
        if (IsOpen || IsClosing)
            return;

        if (sceneCustomers == null ||
            sceneCustomers.Length < maxCustomers ||
            spawnPoint == null ||
            counterPoint == null ||
            exitPoint == null ||
            orderManager == null)
        {
            Debug.LogWarning(
                "QueueManager references are missing!"
            );
            return;
        }

        if (queuePoints == null ||
            queuePoints.Length < maxCustomers - 1)
        {
            Debug.LogWarning("Not enough Queue Points!");
            return;
        }

        customers.Clear();
        assignedQueuePoints.Clear();

        currentFrontCustomer = null;
        hasStartedFirstCustomer = false;

        for (int i = 0; i < maxCustomers; i++)
        {
            GameObject customerObject = sceneCustomers[i];

            if (customerObject == null)
                continue;

            CustomerController controller =
                customerObject.GetComponent<CustomerController>();

            if (controller == null)
            {
                Debug.LogWarning(
                    customerObject.name +
                    " is missing CustomerController!"
                );

                continue;
            }

            controller.queueManager = this;
            controller.orderManager = orderManager;
            controller.targetPoint = counterPoint;
            controller.customerTurnPoint = customerTurnPoint;
            controller.exitPoint = exitPoint;

            customerObject.transform.position = spawnPoint.position;

            customerObject.SetActive(true);

            customers.Add(controller);
        }

        if (customers.Count == 0)
            return;

        CompletedOrders = 0;
        orderManager.OpenShop();
        State = ShopState.Open;
        UpdateQueue();
        ShopStateChanged?.Invoke();

        Debug.Log("Customer Queue Started!");
    }

    // ==================================
    // UPDATE QUEUE
    // ==================================

    private void UpdateQueue()
    {
        if (!IsOpen) return;
        customers.RemoveAll(customer => customer == null);

        if (customers.Count == 0)
        {
            currentFrontCustomer = null;
            return;
        }

        CustomerController newFrontCustomer = customers[0];

        // 第一位客人更換時
        if (currentFrontCustomer != newFrontCustomer)
        {
            currentFrontCustomer = newFrontCustomer;

            if (!hasStartedFirstCustomer)
            {
                // 第一次進場：經過轉彎點
                currentFrontCustomer.StartWalking();

                hasStartedFirstCustomer = true;
            }
            else
            {
                // 排隊客人升到第一位：直接走向櫃檯
                currentFrontCustomer.StartWalkingDirect();
            }

            Debug.Log(
                "New Front Customer: " +
                currentFrontCustomer.gameObject.name
            );
        }

        // 安排後面的客人
        for (int i = 1; i < customers.Count; i++)
        {
            CustomerController customer = customers[i];

            int queueIndex = i - 1;

            if (queueIndex >= queuePoints.Length)
                continue;

            Transform targetQueuePoint = queuePoints[queueIndex];

            if (targetQueuePoint == null)
                continue;

            bool needsNewCommand =
                !assignedQueuePoints.ContainsKey(customer) ||
                assignedQueuePoints[customer] != targetQueuePoint;

            if (needsNewCommand)
            {
                assignedQueuePoints[customer] = targetQueuePoint;

                customer.MoveToQueuePosition(targetQueuePoint);
            }
        }
    }

    // ==================================
    // CUSTOMER ARRIVED
    // ==================================

    public void CustomerArrived(CustomerController customer)
    {
        if (!IsOpen || customer == null)
            return;

        if (GetFrontCustomer() != customer)
            return;

        bool created = orderManager.StartNewOrder(customer);

        if (created)
        {
            Debug.Log("Front Customer Order Created!");
        }
        else
        {
            Debug.LogWarning("Failed to create customer order!");
        }
    }

    // ==================================
    // CUSTOMER FINISHED
    // ==================================

    public void CustomerFinished(CustomerController customer)
    {
        if (customer == null)
            return;

        if (IsClosing)
        {
            customers.Remove(customer);
            assignedQueuePoints.Remove(customer);
            customer.gameObject.SetActive(false);
            return;
        }

        if (!customers.Contains(customer))
            return;

        if (GetFrontCustomer() != customer)
        {
            Debug.LogWarning(
                "Only the front customer can leave the queue!"
            );

            return;
        }

        customers.Remove(customer);
        assignedQueuePoints.Remove(customer);

        currentFrontCustomer = null;

        // 回到入口
        customer.transform.position = spawnPoint.position;

        // 重設角色狀態
        customer.ResetForQueueReuse();

        // 加入隊伍最後面
        customers.Add(customer);

        Debug.Log(
            customer.gameObject.name +
            " returned to the end of the queue."
        );

        UpdateQueue();
    }

    // ==================================
    // GET FRONT CUSTOMER
    // ==================================

    public void NotifyOrderCompleted(CustomerController customer)
    {
        if (!IsOpen || customer == null || GetFrontCustomer() != customer)
            return;

        CompletedOrders++;
        if (CompletedOrders == 1) ShopStateChanged?.Invoke();
    }

    public bool TryCloseShop()
    {
        if (!IsOpen || CompletedOrders == 0)
            return false;

        State = ShopState.Closing;
        currentFrontCustomer = null;
        assignedQueuePoints.Clear();

        orderManager.CloseShop();
        foreach (CustomerController customer in customers)
        {
            if (customer != null && customer.gameObject.activeInHierarchy)
                customer.LeaveShop();
        }

        ShopStateChanged?.Invoke();
        return true;
    }

    private void LateUpdate()
    {
        if (!IsClosing) return;

        customers.RemoveAll(customer => customer == null || !customer.gameObject.activeInHierarchy);
        if (customers.Count > 0) return;

        State = ShopState.Closed;
        ShopStateChanged?.Invoke();
    }

    public CustomerController GetFrontCustomer()
    {
        if (!IsOpen) return null;
        customers.RemoveAll(customer => customer == null);

        if (customers.Count == 0)
            return null;

        return customers[0];
    }

    // ==================================
    // GET CUSTOMER COUNT
    // ==================================

    public int GetCustomerCount()
    {
        customers.RemoveAll(customer => customer == null);

        return customers.Count;
    }
}
