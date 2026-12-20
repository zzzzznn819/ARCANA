using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;

public sealed class ProcessingWasteBin : MonoBehaviour
{
    [SerializeField] private BoxCollider dropZone;
    [SerializeField, Min(.01f)] private float openingRadius = .145f;
    [SerializeField] private ProcessingPlacementFeedback feedback;
    [SerializeField] private Vector3 feedbackOffset = Vector3.up * .70f;
    [SerializeField] private AudioSource disposalAudio;
    [SerializeField] private AudioClip disposalClip;
    [SerializeField, Range(0f, 1f)] private float disposalVolume = .82f;

    private static readonly List<ProcessingWasteBin> activeBins = new List<ProcessingWasteBin>();
    private readonly HashSet<XRGrabInteractable> observed = new HashSet<XRGrabInteractable>();
    private readonly HashSet<XRGrabInteractable> pending = new HashSet<XRGrabInteractable>();
    private readonly List<Collider> releaseShapes = new List<Collider>();
    private XRInteractionManager manager;

    public int DiscardCount { get; private set; }
    public int AudioPlaybackCount { get; private set; }

    private void OnEnable()
    {
        activeBins.Add(this);
        ConnectManager();
    }

    private void Start()
    {
        if (manager == null)
            ConnectManager();
    }

    private void ConnectManager()
    {
        manager = FindFirstObjectByType<XRInteractionManager>();
        if (manager == null)
            return;

        manager.interactableRegistered += OnRegistered;
        manager.interactableUnregistered += OnUnregistered;
        var registered = new List<IXRInteractable>();
        manager.GetRegisteredInteractables(registered);
        foreach (IXRInteractable interactable in registered)
            Watch(interactable);
    }

    private void OnDisable()
    {
        activeBins.Remove(this);
        if (manager != null)
        {
            manager.interactableRegistered -= OnRegistered;
            manager.interactableUnregistered -= OnUnregistered;
        }

        foreach (XRGrabInteractable grab in observed)
            if (grab != null)
                grab.selectExited.RemoveListener(QueueReleased);
        observed.Clear();
        pending.Clear();
        manager = null;
    }

    private void OnRegistered(InteractableRegisteredEventArgs args) => Watch(args.interactableObject);

    private void OnUnregistered(InteractableUnregisteredEventArgs args)
    {
        if (args.interactableObject is XRGrabInteractable grab && observed.Remove(grab))
            grab.selectExited.RemoveListener(QueueReleased);
    }

    private void Watch(IXRInteractable interactable)
    {
        if (interactable is XRGrabInteractable grab && grab.gameObject.scene == gameObject.scene && observed.Add(grab))
            grab.selectExited.AddListener(QueueReleased);
    }

    public static bool IsPendingDiscard(XRGrabInteractable grab)
    {
        foreach (ProcessingWasteBin bin in activeBins)
            if (bin.pending.Contains(grab))
                return true;
        return false;
    }

    public static bool TryGetMouth(Scene scene, Vector3 origin, out Vector3 mouth, out ProcessingWasteBin target)
    {
        mouth = default;
        target = null;
        float nearest = float.PositiveInfinity;
        foreach (ProcessingWasteBin bin in activeBins)
        {
            if (bin.gameObject.scene != scene || !bin.HasOpenZone)
                continue;

            Vector3 candidate = bin.dropZone.transform.position;
            float distance = (candidate - origin).sqrMagnitude;
            if (distance < nearest)
            {
                nearest = distance;
                mouth = candidate;
                target = bin;
            }
        }
        return target != null;
    }

    private bool HasOpenZone => dropZone != null && dropZone.enabled && dropZone.gameObject.activeInHierarchy;

    private void QueueReleased(SelectExitEventArgs args)
    {
        if (args.isCanceled || !(args.interactableObject is XRGrabInteractable grab) ||
            grab.isSelected || !grab.isActiveAndEnabled || !HasOpenZone || IsPendingDiscard(grab))
            return;

        // Select exit can happen after the interactor moved the object but before the next physics step.
        Physics.SyncTransforms();
        Vector3 half = dropZone.size * .5f;
        float radius = Mathf.Min(openingRadius, Mathf.Min(half.x, half.z));
        Rigidbody body = grab.GetComponent<Rigidbody>();
        grab.GetComponentsInChildren(false, releaseShapes);
        foreach (Collider shape in grab.colliders)
            if (shape != null && !releaseShapes.Contains(shape))
                releaseShapes.Add(shape);

        bool foundSolid = false;
        foreach (Collider shape in releaseShapes)
        {
            if (shape == null || !shape.enabled || !shape.gameObject.activeInHierarchy ||
                shape.isTrigger || body != shape.attachedRigidbody)
                continue;

            foundSolid = true;
            if (IntersectsOpening(shape, radius, half.y))
            {
                pending.Add(grab);
                return;
            }
        }

        if (!foundSolid && IsInsideOpening(ToOpeningCoordinates(grab.transform.position), radius, half.y))
            pending.Add(grab);
    }

    private void LateUpdate()
    {
        foreach (XRGrabInteractable grab in pending)
        {
            if (grab == null || grab.isSelected || !grab.gameObject.activeInHierarchy)
                continue;

            GameObject root = grab.gameObject;
            root.SetActive(false);
            Destroy(root);
            DiscardCount++;
            if (feedback != null)
                feedback.ShowAbove(transform, feedbackOffset, false);
            if (disposalAudio != null && disposalAudio.isActiveAndEnabled && disposalClip != null)
            {
                disposalAudio.PlayOneShot(disposalClip, disposalVolume);
                AudioPlaybackCount++;
            }
            if (root.TryGetComponent<WorkshopWasteItem>(out var waste))
                CleanupManager.Find(gameObject.scene)?.RecordDiscard(waste, feedback, transform.TransformPoint(feedbackOffset));
        }
        pending.Clear();
    }

    private bool IntersectsOpening(Collider shape, float radius, float halfHeight)
    {
        if (!dropZone.bounds.Intersects(shape.bounds))
            return false;

        if (!(shape is BoxCollider || shape is SphereCollider || shape is CapsuleCollider ||
              shape is MeshCollider mesh && mesh.convex))
            return IsInsideOpening(ToOpeningCoordinates(shape.bounds.center), radius, halfHeight);

        // Find a point on the actual shape inside the opening, including the ends of long tools.
        Vector3 point = ToOpeningCoordinates(shape.bounds.center);
        for (int attempt = 0; attempt < 8; attempt++)
        {
            Vector2 radial = Vector2.ClampMagnitude(new Vector2(point.x, point.z), radius * .98f);
            Vector3 probe = new Vector3(radial.x, Mathf.Clamp(point.y, -halfHeight * .98f, halfHeight * .98f), radial.y);
            Vector3 worldProbe = dropZone.transform.TransformPoint(probe + dropZone.center);
            point = ToOpeningCoordinates(shape.ClosestPoint(worldProbe));
            if (IsInsideOpening(point, radius, halfHeight))
                return true;
        }
        return false;
    }

    private Vector3 ToOpeningCoordinates(Vector3 world) => dropZone.transform.InverseTransformPoint(world) - dropZone.center;

    private static bool IsInsideOpening(Vector3 point, float radius, float halfHeight) =>
        Mathf.Abs(point.y) < halfHeight && point.x * point.x + point.z * point.z < radius * radius;
}
