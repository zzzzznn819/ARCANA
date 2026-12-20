using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public enum ProcessingMethod { Unspecified, Grinding, Cutting }
public enum ProcessingMaterialKind { Raw, Processed, Spoiled, Unclassified }
public enum ProcessingPlacementState { Loose, BowlStored }
public enum ProcessingSourceStation { None, Mortar, CuttingBoard }

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider), typeof(Rigidbody), typeof(XRGrabInteractable))]
public sealed class B1CutResult : MonoBehaviour
{
    private const float MinColliderThickness = .006f;
    private const float SurfaceClearance = .002f;

    private Rigidbody body;
    private XRGrabInteractable grab;
    private RigidbodyConstraints constraintsBeforePickup;

    private bool releasePending;
    private Vector3 releaseCenter;

    private Transform sourceAnchor;
    private Pose sourceLocalPose;
    private Pose sourceWorldPose;
    private BoxCollider box;
    private BoxCollider mortarPickup;
    private Mesh ownedVisualMesh;
    private MeshCollider mortarCavity;
    private Vector3 originalVisualScale;
    private Vector3 sourceScale;
    private ProcessingBowl pourSource;
    private float returnAfter;

    public static event Action<B1CutResult> InvalidPlacementReturned;
    public static event Action<B1CutResult> FailedProcessingReady;
    public bool IsHeld => grab != null && grab.isSelected;

    public ProcessingMaterialKind MaterialKind { get; private set; }
    public ProcessingPlacementState PlacementState => IsStored ? ProcessingPlacementState.BowlStored : ProcessingPlacementState.Loose;
    public ProcessingSourceStation SourceStation { get; private set; }
    public bool PendingCollection => SourceStation != ProcessingSourceStation.None && !IsStored && !IsContaminated;

    public bool IsStored { get; private set; }
    public bool IsWaitingForPickup { get; private set; }
    public ProcessingMethod Method { get; private set; }
    public string SourceItemId { get; private set; }
    public string ItemId { get; private set; }
    public bool WasSuccessfullyProcessed { get; private set; }
    public bool IsContaminated { get; private set; }
    public bool IsRecipeIngredient => WasSuccessfullyProcessed && !IsContaminated;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        grab = GetComponent<XRGrabInteractable>();
        box = GetComponent<BoxCollider>();
    }

    public void EnableMortarPickup(MeshCollider cavity)
    {
        mortarCavity = cavity;
        mortarPickup = gameObject.AddComponent<BoxCollider>();
        mortarPickup.isTrigger = true;
        float top = transform.InverseTransformPoint(new Vector3(transform.position.x,
            cavity.bounds.max.y + .025f, transform.position.z)).y;
        float bottom = box.center.y - box.size.y * .5f;
        mortarPickup.center = new Vector3(box.center.x, (top + bottom) * .5f, box.center.z);
        mortarPickup.size = new Vector3(Mathf.Clamp(box.size.x, .035f, .08f), Mathf.Max(.016f, top - bottom),
            Mathf.Clamp(box.size.z, .035f, .08f));
        grab.enabled = false;
        grab.colliders.Add(mortarPickup);
        grab.enabled = true;
    }

    public void OwnVisualMesh(Mesh mesh) => ownedVisualMesh = mesh;

    private void OnDestroy()
    {
        if (ownedVisualMesh != null)
            Destroy(ownedVisualMesh);
    }

    private void SetMortarPickupState(bool atSource)
    {
        if (mortarPickup == null)
            return;

        // Keep the visual in the cavity while letting a player's hand reach the item from above.
        mortarPickup.enabled = atSource;
        if (mortarCavity != null)
            Physics.IgnoreCollision(box, mortarCavity, !atSource);
    }

    public void PresentForPickup(Vector3 surface)
    {
        if (IsWaitingForPickup)
            return;

        Vector3 bottom = new Vector3(box.center.x, box.center.y - box.size.y * .5f, box.center.z);
        Vector3 position = surface - transform.TransformVector(bottom);
        body.position = position;
        transform.position = position;
        body.velocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        HoldForPickup();
    }

    private void HoldForPickup()
    {
        if (IsWaitingForPickup)
            return;

        constraintsBeforePickup = body.constraints;
        body.constraints = RigidbodyConstraints.FreezeAll;
        IsWaitingForPickup = true;
    }

    private void OnPickedUp(SelectEnterEventArgs args)
    {
        releasePending = false;
        returnAfter = 0f;
        pourSource = null;
        ClearPickupHold();
        SetMortarPickupState(false);
    }
    private void OnDisable()
    {
        grab.selectExited.RemoveListener(QueueRelease);
        grab.selectEntered.RemoveListener(OnPickedUp);
        returnAfter = 0f;
        releasePending = false;
        ClearPickupHold();
    }

    private void ClearPickupHold()
    {
        if (!IsWaitingForPickup)
            return;

        body.constraints = constraintsBeforePickup;
        IsWaitingForPickup = false;
    }

    public float StoredHeight => box.size.y * transform.localScale.y;
    public float StoredTop => transform.localPosition.y + (box.center.y + box.size.y * .5f) * transform.localScale.y;

    public bool TryMeasureForBowl(Transform contentPoint, float radius, float multiplier,
        out Vector3 scale, out Vector3 halfSize)
    {
        scale = default;
        halfSize = default;
        if (IsStored || IsContaminated || grab.isSelected || string.IsNullOrEmpty(ItemId))
            return false;

        Vector3 parentScale = contentPoint.lossyScale;
        if (Mathf.Min(Mathf.Abs(parentScale.x), Mathf.Abs(parentScale.y), Mathf.Abs(parentScale.z)) < .0001f)
            return false;

        scale = new Vector3(
            Mathf.Abs(originalVisualScale.x / parentScale.x),
            Mathf.Abs(originalVisualScale.y / parentScale.y),
            Mathf.Abs(originalVisualScale.z / parentScale.z)) * multiplier;
        halfSize = Vector3.Scale(box.size * .5f, scale);
        float footprint = new Vector2(halfSize.x, halfSize.z).magnitude;
        float fit = Mathf.Min(1f, radius / Mathf.Max(.001f, footprint));
        scale *= fit;
        halfSize *= fit;
        return true;
    }

    public void StoreInBowl(Transform contentPoint, Vector3 scale, Vector3 basePosition, Quaternion rotation)
    {
        SetMortarPickupState(true);
        if (mortarPickup != null)
            mortarPickup.enabled = false;

        IsStored = true;
        returnAfter = 0f;
        pourSource = null;
        grab.enabled = false;
        box.enabled = false;
        if (!body.isKinematic)
        {
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        body.useGravity = false;
        body.detectCollisions = false;
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;

        transform.SetParent(contentPoint, false);
        Vector3 bottom = box.center - Vector3.up * (box.size.y * .5f);
        transform.localRotation = rotation;
        transform.localScale = scale;
        transform.localPosition = basePosition - rotation * Vector3.Scale(bottom, scale);
        XRGrabAudioFeedback.ConfirmPlacement(grab, contentPoint.TransformPoint(basePosition));
    }

    private void OnEnable()
    {
        grab.selectExited.AddListener(QueueRelease);
        grab.selectEntered.AddListener(OnPickedUp);
    }

    private void QueueRelease(SelectExitEventArgs args)
    {
        if (args.isCanceled || IsStored || grab.isSelected)
            return;

        releaseCenter = transform.TransformPoint(box.center);
        releasePending = true;
    }

    private void LateUpdate()
    {
        if (IsStored || grab.isSelected || ProcessingWasteBin.IsPendingDiscard(grab))
            return;

        if (releasePending)
        {
            releasePending = false;
            if (IsContaminated)
            {
                Physics.SyncTransforms();
                var bounds = box.bounds;
                bounds.center = releaseCenter;
                if (ProcessingResultReceivers.RejectContaminated(this, bounds))
                    XRGrabAudioFeedback.CancelPlacement(grab);
            }
            else if (!ProcessingResultReceivers.TryReceive(this, releaseCenter))
            {
                // Near a pot let gravity and the XR release velocity carry the portion
                // across the rim. Use the same landing checks as a bowl pour.
                if (ProcessingResultReceivers.AllowFlight(this, releaseCenter))
                    returnAfter = Time.time + 1.15f;
                else ReturnToSource(true);
            }
        }
        else if (returnAfter > 0f && !ProcessingResultReceivers.TryReceive(this,
                     transform.TransformPoint(box.center), pourSource) && Time.time >= returnAfter)
        {
            returnAfter = 0f;
            bool wasThrown = pourSource == null;
            pourSource = null;
            ReturnToSource(wasThrown);
        }
    }

    public void SetReturnSource(Transform station, ProcessingSourceStation source)
    {
        bool firstPlacement = SourceStation == ProcessingSourceStation.None;
        SourceStation = source;
        sourceAnchor = station;
        sourceScale = transform.localScale;
        sourceWorldPose = new Pose(transform.position, transform.rotation);
        sourceLocalPose = new Pose(station.InverseTransformPoint(transform.position),
            Quaternion.Inverse(station.rotation) * transform.rotation);
        HoldForPickup();
        if (firstPlacement && MaterialKind == ProcessingMaterialKind.Spoiled)
            FailedProcessingReady?.Invoke(this);
    }

    public bool PourFrom(ProcessingBowl bowl, Vector3 exitCenter, Vector3 velocity, float fallTime)
    {
        if (!CanReleaseFrom(bowl))
            return false;

        ReleaseStoredBody(exitCenter, velocity);
        pourSource = bowl;
        returnAfter = Time.time + fallTime;
        return true;
    }

    private bool CanReleaseFrom(ProcessingBowl bowl) => IsStored && !grab.isSelected && transform.IsChildOf(bowl.transform);

    public WorkshopWasteItem SpillFromBrokenBowl(ProcessingBowl bowl, Vector3 floorPoint, Vector3 velocity, float lift)
    {
        if (!CanReleaseFrom(bowl))
            return null;

        IsContaminated = true;
        returnAfter = 0f;
        pourSource = null;
        releasePending = false;
        SetMortarPickupState(false);
        float halfHeight = Mathf.Abs(transform.lossyScale.y) * box.size.y * .5f;
        ReleaseStoredBody(floorPoint + Vector3.up * (lift + halfHeight), velocity);
        return WorkshopWasteItem.Mark(gameObject, WorkshopWasteItem.WasteKind.ContaminatedMaterial);
    }

    private void ReleaseStoredBody(Vector3 exitCenter, Vector3 velocity)
    {
        IsStored = false;
        ClearPickupHold();
        Vector3 pouredScale = transform.lossyScale;
        transform.SetParent(null, false);
        transform.localScale = pouredScale;
        transform.SetPositionAndRotation(exitCenter - Vector3.Scale(box.center, pouredScale), Quaternion.identity);
        body.position = transform.position;
        body.rotation = transform.rotation;
        body.isKinematic = false;
        body.useGravity = true;
        body.detectCollisions = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        box.enabled = true;
        grab.enabled = true;
        body.velocity = velocity;
        body.angularVelocity = Vector3.zero;
    }

    private void ReturnToSource(bool wasReleased = false)
    {
        if (SourceStation == ProcessingSourceStation.None || IsContaminated)
            return;

        XRGrabAudioFeedback.CancelPlacement(grab);
        Pose target = sourceAnchor == null ? sourceWorldPose : new Pose(
            sourceAnchor.TransformPoint(sourceLocalPose.position), sourceAnchor.rotation * sourceLocalPose.rotation);
        transform.localScale = sourceScale;
        transform.SetPositionAndRotation(target.position, target.rotation);
        body.position = target.position;
        body.rotation = target.rotation;
        body.velocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        HoldForPickup();
        SetMortarPickupState(true);
        Physics.SyncTransforms();
        if (wasReleased && IsRecipeIngredient && GetComponent<WorkshopWasteItem>() == null)
            InvalidPlacementReturned?.Invoke(this);
    }

    public void Initialize(string sourceId, B1IngredientKind kind, B1HerbCutVisuals presentation, Color tint)
    {
        bool valid = kind == B1IngredientKind.Mushroom;
        bool defined = kind != B1IngredientKind.Other;
        GameObject visual = presentation.CopyFinishedVisual(transform, tint, kind == B1IngredientKind.Herb ? 0 : 6);
        if (kind != B1IngredientKind.Herb)
            CombineCutMushroom(visual);
        string id = !defined ? sourceId + "_unclassified" : valid ? sourceId + "_chopped" : "spoiled_material";
        string materialName = MaterialStorageSlot.MaterialName(gameObject.scene, sourceId);
        Configure(sourceId, id, !defined ? ProcessingMaterialKind.Unclassified :
            valid ? ProcessingMaterialKind.Processed : ProcessingMaterialKind.Spoiled,
            !defined ? "Unclassified " + materialName : valid ? "Chopped " + materialName : "Spoiled " + materialName,
            visual, transform.position, ProcessingMethod.Cutting);
    }

    private void CombineCutMushroom(GameObject visual)
    {
        var pieces = visual.GetComponentsInChildren<MeshRenderer>();
        if (pieces.Length < 2)
            return;

        Material[] materials = pieces[0].sharedMaterials;
        var collected = new CombineInstance[materials.Length];
        for (int submesh = 0; submesh < materials.Length; submesh++)
        {
            var inputs = new CombineInstance[pieces.Length];
            for (int i = 0; i < pieces.Length; i++)
            {
                inputs[i] = new CombineInstance
                {
                    mesh = pieces[i].GetComponent<MeshFilter>().sharedMesh,
                    subMeshIndex = submesh,
                    transform = visual.transform.worldToLocalMatrix * pieces[i].localToWorldMatrix
                };
            }
            var group = new Mesh();
            group.CombineMeshes(inputs, true, true);
            collected[submesh] = new CombineInstance { mesh = group };
        }

        var combined = new Mesh { name = "Chopped Mushroom Portion" };
        combined.CombineMeshes(collected, false, false);
        foreach (CombineInstance group in collected)
            Destroy(group.mesh);

        var rendered = new GameObject("Combined Slices");
        rendered.transform.SetParent(visual.transform, false);
        rendered.AddComponent<MeshFilter>().sharedMesh = combined;
        var renderer = rendered.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = materials;
        var block = new MaterialPropertyBlock();
        for (int submesh = 0; submesh < materials.Length; submesh++)
        {
            pieces[0].GetPropertyBlock(block, submesh);
            renderer.SetPropertyBlock(block, submesh);
        }
        // Exclude the source pieces when fitting the final collider.
        foreach (MeshRenderer piece in pieces)
            piece.gameObject.SetActive(false);
        OwnVisualMesh(combined);
    }

    public void Configure(string sourceId, string resultId, bool recipeIngredient, string objectName, GameObject visual, Vector3 surface, ProcessingMethod method = ProcessingMethod.Unspecified)
    {
        Configure(sourceId, resultId, recipeIngredient ? ProcessingMaterialKind.Processed : ProcessingMaterialKind.Spoiled,
            objectName, visual, surface, method);
    }

    public void Configure(string sourceId, string resultId, ProcessingMaterialKind outcome, string objectName,
        GameObject visual, Vector3 surface, ProcessingMethod method)
    {
        SourceItemId = sourceId;
        Method = method;
        ItemId = resultId;
        MaterialKind = outcome;
        WasSuccessfullyProcessed = outcome == ProcessingMaterialKind.Processed;
        gameObject.name = objectName;
        visual.name = objectName + " Visual";
        originalVisualScale = transform.lossyScale;
        visual.transform.SetParent(transform, false);

        Bounds bounds = new Bounds();
        bool hasPoint = false;
        foreach (MeshFilter filter in visual.GetComponentsInChildren<MeshFilter>())
        {
            Mesh mesh = filter.sharedMesh;
            if (mesh == null)
                continue;
            Matrix4x4 matrix = transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            if (mesh.isReadable)
            {
                foreach (Vector3 vertex in mesh.vertices)
                    Include(matrix.MultiplyPoint3x4(vertex));
            }
            else
            {
                Bounds source = mesh.bounds;
                for (int i = 0; i < 8; i++)
                    Include(matrix.MultiplyPoint3x4(new Vector3(
                        (i & 1) == 0 ? source.min.x : source.max.x,
                        (i & 2) == 0 ? source.min.y : source.max.y,
                        (i & 4) == 0 ? source.min.z : source.max.z)));
            }
        }

        if (!hasPoint)
            bounds = new Bounds(box.center, box.size);

        Vector3 size = bounds.size;
        size.y = Mathf.Max(size.y, MinColliderThickness);
        box.size = size;
        box.center = new Vector3(bounds.center.x, bounds.min.y + size.y * .5f, bounds.center.z);
        transform.position = surface + transform.up * (SurfaceClearance - bounds.min.y);
        body.position = transform.position;

        void Include(Vector3 point)
        {
            if (hasPoint)
                bounds.Encapsulate(point);
            else
            {
                bounds = new Bounds(point, Vector3.zero);
                hasPoint = true;
            }
        }
    }
}
