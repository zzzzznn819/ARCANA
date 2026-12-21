using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

[RequireComponent(typeof(Rigidbody), typeof(XRGrabInteractable), typeof(BoxCollider))]
public sealed class ProcessingHerb : MonoBehaviour
{
    [SerializeField] private Transform visual;
    [SerializeField] private string storageItemId;
    [SerializeField] private bool cabinetOnly;

    public string StorageItemId => string.IsNullOrEmpty(storageItemId) ? ingredientId : storageItemId;
    private string ingredientId;

    private XRGrabInteractable grab;
    private Rigidbody body;
    private BoxCollider grabCollider;
    private Renderer[] renderers;
    private bool placementPending;
    private Bounds placementBounds;
    private Collider landingSurface;
    private Pose pickupWorld;
    private bool hasPickupPose;

    public ProcessingMaterialKind MaterialKind => ProcessingMaterialKind.Raw;

    public static event Action<ProcessingHerb, Bounds, Collider> PlacementRequested;
    public static event Action<ProcessingHerb, Bounds> BoardReleaseRequested;

    public bool IsSeated { get; private set; }
    public Vector3 SeatedVisualSize { get; private set; }

    private void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        body = GetComponent<Rigidbody>();
        grabCollider = GetComponent<BoxCollider>();
        ingredientId = GetComponent<B1Ingredient>()?.ItemId;
        if (visual == null)
            visual = transform.Find("Visual");
        renderers = visual != null ? visual.GetComponentsInChildren<Renderer>(true) : Array.Empty<Renderer>();
    }

    internal void ConfigureHarvest(string id, Transform model, ProcessingHerb definition)
    {
        storageItemId = id;
        cabinetOnly = definition.cabinetOnly;
        visual = model;
        renderers = model.GetComponentsInChildren<Renderer>(true);
    }

    private void OnEnable()
    {
        grab.firstSelectEntered.AddListener(SavePickupPose);
        grab.selectExited.AddListener(OnReleased);
    }

    private void OnDisable()
    {
        grab.firstSelectEntered.RemoveListener(SavePickupPose);
        grab.selectExited.RemoveListener(OnReleased);
        placementPending = false;
    }

    private void SavePickupPose(SelectEnterEventArgs args)
    {
        pickupWorld = new Pose(transform.position, transform.rotation);
        hasPickupPose = true;
        placementPending = false;
    }

    public void RejectFromCauldron()
    {
        if (!hasPickupPose || grab.isSelected || IsSeated) return;
        placementPending = false;
        ReturnRawMaterial();
    }

    private void ReturnRawMaterial()
    {
        XRGrabAudioFeedback.CancelPlacement(grab);
        Pose target = pickupWorld;
        if (!body.isKinematic)
        {
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        body.position = target.position;
        body.rotation = target.rotation;
        transform.SetPositionAndRotation(target.position, target.rotation);
        Physics.SyncTransforms();
    }

    private void OnReleased(SelectExitEventArgs args)
    {
        if (!args.isCanceled && !grab.isSelected)
        {
            // Prefer the pose at actual release over any queued physics contact.
            placementPending = false;
            Physics.SyncTransforms();
            QueuePlacement(null);
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (IsSeated || grab.isSelected)
            return;

        for (int i = 0; i < collision.contactCount; i++)
        {
            if (Vector3.Dot(collision.GetContact(i).normal, Vector3.up) < 0.65f)
                continue;
            QueuePlacement(collision.collider);
            return;
        }
    }

    private void QueuePlacement(Collider surface)
    {
        if (IsSeated || placementPending)
            return;

        placementBounds = GetVisualBounds(Matrix4x4.identity);
        landingSurface = surface;
        placementPending = true;
    }

    private void LateUpdate()
    {
        if (!placementPending)
            return;

        // XRI applies release velocity before seating changes the Rigidbody state.
        placementPending = false;
        if (!IsSeated && !grab.isSelected && grab.isActiveAndEnabled && !ProcessingWasteBin.IsPendingDiscard(grab))
        {
            if (landingSurface == null && hasPickupPose)
            {
                var storage = MaterialStorageSlot.ReceiveReleased(this, placementBounds.center);
                if (storage == MaterialStorageSlot.ReleaseResult.Stored)
                {
                    XRGrabAudioFeedback.ConfirmPlacement(grab, placementBounds.center);
                    gameObject.SetActive(false);
                    Destroy(gameObject);
                    return;
                }
                if (storage == MaterialStorageSlot.ReleaseResult.Rejected)
                {
                    ReturnRawMaterial();
                    return;
                }
            }
            if (landingSurface == null && hasPickupPose &&
                ProcessingBowl.RejectRaw(gameObject.scene, placementBounds.center))
            {
                ReturnRawMaterial();
                return;
            }
            if (!cabinetOnly && landingSurface == null)
                BoardReleaseRequested?.Invoke(this, placementBounds);
            if (!cabinetOnly && !IsSeated)
                PlacementRequested?.Invoke(this, placementBounds, landingSurface);
        }
        landingSurface = null;
    }

    public bool TrySeat(Transform anchor, Vector3 basePosition, Quaternion rotation, float maxRadius, Quaternion? localPose = null)
    {
        if (IsSeated || grab.isSelected || !grab.isActiveAndEnabled || maxRadius <= 0f)
            return false;

        Quaternion placement = localPose ?? Quaternion.identity;
        Matrix4x4 worldToSeat = Matrix4x4.TRS(Vector3.zero, placement, transform.lossyScale) *
                                transform.worldToLocalMatrix;
        Bounds offsets = GetVisualBounds(worldToSeat, true);
        float footprintRadius = new Vector2(offsets.extents.x, offsets.extents.z).magnitude;
        if (visual != null && footprintRadius > maxRadius)
        {
            visual.localScale *= maxRadius / footprintRadius;
            offsets = GetVisualBounds(worldToSeat, true);
        }

        grab.enabled = false;
        grabCollider.enabled = false;
        if (!body.isKinematic)
        {
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        body.useGravity = false;
        body.detectCollisions = false;
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;

        var offset = new Vector3(offsets.center.x, offsets.min.y, offsets.center.z);
        transform.SetPositionAndRotation(basePosition - rotation * offset, rotation * placement);
        transform.SetParent(anchor, true);
        SeatedVisualSize = offsets.size;
        IsSeated = true;
        XRGrabAudioFeedback.ConfirmPlacement(grab, basePosition);
        return true;
    }

    public void HideVisual()
    {
        if (visual == transform)
        {
            foreach (var renderer in renderers)
                renderer.enabled = false;
        }
        else if (visual != null)
            visual.gameObject.SetActive(false);
    }

    public Vector3 ClosestGrabPoint(Vector3 position) => grabCollider.ClosestPoint(position);

    private Bounds GetVisualBounds(Matrix4x4 worldToPose, bool fitMesh = false)
    {
        Bounds result = default;
        bool first = true;
        foreach (Renderer renderer in renderers)
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy)
                continue;
            Matrix4x4 toPose = worldToPose * renderer.localToWorldMatrix;
            if (fitMesh && renderer.TryGetComponent<MeshFilter>(out var filter) &&
                filter.sharedMesh != null && filter.sharedMesh.isReadable)
            {
                foreach (Vector3 vertex in filter.sharedMesh.vertices)
                    Include(toPose.MultiplyPoint3x4(vertex));
            }
            else
                IncludeBounds(renderer.localBounds, toPose);
        }

        if (first)
            IncludeBounds(new Bounds(grabCollider.center, grabCollider.size), worldToPose * grabCollider.transform.localToWorldMatrix);
        return result;

        void IncludeBounds(Bounds source, Matrix4x4 toPose)
        {
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    (i & 1) == 0 ? source.min.x : source.max.x,
                    (i & 2) == 0 ? source.min.y : source.max.y,
                    (i & 4) == 0 ? source.min.z : source.max.z);
                Include(toPose.MultiplyPoint3x4(corner));
            }
        }

        void Include(Vector3 point)
        {
            if (first)
            {
                result = new Bounds(point, Vector3.zero);
                first = false;
            }
            else
                result.Encapsulate(point);
        }
    }
}
