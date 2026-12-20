using UnityEngine;

[RequireComponent(typeof(SphereCollider))]
public class MortarTrigger : MonoBehaviour
{
    private const float BowlClearance = 0.0015f;
    private const float ReleaseHeightAboveRim = 0.06f;
    private const float ReleaseFloorTolerance = 0.008f;
    private const float RimClearance = 0.006f;
    private const float SeatingFloorRise = 0.003f;
    private const float CavityFloorRise = 0.012f;
    private const float SeatingRingStep = 0.005f;
    private const int SeatingSamples = 16;

    [SerializeField] private MeshCollider mortarSurface;
    [SerializeField] private ProcessingPlacementFeedback feedback;

    [SerializeField] private Vector3 feedbackOffset = new Vector3(0f, .07f, 0f);

    private SphereCollider mortarZone;
    private B1CutResult lastResult;
    public Vector3 SeatPosition { get; private set; }
    public float SeatRadius { get; private set; }
    private float seatedFloorHeight;

    public ProcessingHerb ActiveHerb { get; private set; }
    public bool hasHerb => ActiveHerb != null && ActiveHerb.gameObject.activeInHierarchy;

    private float stationScale;

    private void Awake()
    {
        mortarZone = GetComponent<SphereCollider>();
        stationScale = WorkshopScale.Factor(this);
    }
    private void OnEnable()
    {
        ProcessingHerb.PlacementRequested += TryPlace;
        ProcessingResultReceivers.ContaminatedReleased += RejectContaminated;
    }

    private void OnDisable()
    {
        ProcessingHerb.PlacementRequested -= TryPlace;
        ProcessingResultReceivers.ContaminatedReleased -= RejectContaminated;
    }

    private bool RejectContaminated(B1CutResult result, Bounds bounds)
    {
        if (result.gameObject.scene != gameObject.scene || !mortarZone.enabled || !mortarSurface.enabled)
            return false;
        Bounds bowl = mortarSurface.bounds;
        if (!TryGetPlacementFloor(bowl, bounds, out _))
            return false;

        CleanupManager.RejectContamination(feedback, new Vector3(bowl.center.x, bowl.max.y, bowl.center.z) + feedbackOffset);
        return true;
    }

    private bool TryGetCavitySurface(Bounds bowl, Vector3 sample, out RaycastHit hit)
    {
        var start = new Vector3(sample.x, bowl.max.y + BowlClearance * stationScale, sample.z);
        return mortarSurface.Raycast(new Ray(start, Vector3.down), out hit, bowl.size.y + 2f * BowlClearance * stationScale) &&
               hit.point.y < bowl.max.y - RimClearance * stationScale;
    }

    public bool IsInGrindingCavity(Vector3 tip, float tolerance)
    {
        if (!hasHerb || !mortarSurface.enabled || mortarSurface.sharedMesh == null)
            return false;

        Bounds bowl = mortarSurface.bounds;
        return tip.y <= bowl.max.y + tolerance &&
               TryGetCavitySurface(bowl, tip, out RaycastHit surface) &&
               surface.point.y <= seatedFloorHeight + CavityFloorRise * stationScale &&
               tip.y >= surface.point.y - tolerance;
    }

    private bool TryGetPlacementFloor(Bounds bowl, Bounds releaseBounds, out RaycastHit floor)
    {
        floor = default;
        // Use the visible herb's footprint and the bowl's inner surface, not the oversized grab box.
        return releaseBounds.min.y <= bowl.max.y + ReleaseHeightAboveRim * stationScale &&
               TryGetCavitySurface(bowl, bowl.center, out floor) &&
               TryGetCavitySurface(bowl, releaseBounds.center, out RaycastHit surface) &&
               surface.point.y <= floor.point.y + CavityFloorRise * stationScale &&
               releaseBounds.max.y >= surface.point.y - ReleaseFloorTolerance * stationScale;
    }

    private bool TryGetIngredientFloor(Bounds bowl, ProcessingHerb herb, Bounds bounds, out RaycastHit floor)
    {
        floor = default;
        if (bounds.min.y > bowl.max.y + ReleaseHeightAboveRim * stationScale ||
            !TryGetCavitySurface(bowl, bowl.center, out floor))
            return false;

        // The opening is wider than the flat area used to seat the ingredient and grind it.
        if (TryGetCavitySurface(bowl, bounds.center, out var underCenter) &&
            bounds.max.y >= underCenter.point.y - ReleaseFloorTolerance * stationScale)
            return true;

        // A long ingredient may reach the inner opening even when its center is past the rim.
        float innerRadius = Mathf.Min(bowl.extents.x, bowl.extents.z) * .48f;
        Vector3 probe = new Vector3(bowl.center.x, Mathf.Clamp(bowl.max.y, bounds.min.y, bounds.max.y), bowl.center.z);
        Vector3 contact = herb.ClosestGrabPoint(probe);
        var offset = new Vector2(contact.x - probe.x, contact.z - probe.z);
        return offset.sqrMagnitude <= innerRadius * innerRadius &&
               TryGetCavitySurface(bowl, contact, out var surface) &&
               bounds.max.y >= surface.point.y - ReleaseFloorTolerance * stationScale;
    }

    private float GetSeatingRadius(Bounds bowl, Vector3 floor)
    {
        float limit = Mathf.Min(bowl.extents.x, bowl.extents.z);
        float supportedRadius = 0f;
        for (float radius = SeatingRingStep * stationScale; radius < limit; radius += SeatingRingStep * stationScale)
        {
            for (int i = 0; i < SeatingSamples; i++)
            {
                float angle = i * (2f * Mathf.PI / SeatingSamples);
                var sample = floor + radius * new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                if (!TryGetCavitySurface(bowl, sample, out RaycastHit surface) ||
                    surface.point.y > floor.y + SeatingFloorRise * stationScale)
                    return Mathf.Max(0f, supportedRadius - BowlClearance * stationScale);
            }
            supportedRadius = radius;
        }

        return Mathf.Max(0f, supportedRadius - BowlClearance * stationScale);
    }

    private void TryPlace(ProcessingHerb herb, Bounds releaseBounds, Collider surface)
    {
        if (herb.gameObject.scene != gameObject.scene || herb.IsSeated || hasHerb || !mortarZone.enabled ||
            !mortarSurface.enabled || mortarSurface.sharedMesh == null || surface != null)
            return;

        Bounds bowl = mortarSurface.bounds;
        if (lastResult != null && lastResult.gameObject.activeInHierarchy &&
            (lastResult.PendingCollection || lastResult.IsWaitingForPickup || bowl.Contains(lastResult.transform.position)))
            return;

        if (!TryGetIngredientFloor(bowl, herb, releaseBounds, out RaycastHit floor))
            return;

        float seatRadius = GetSeatingRadius(bowl, floor.point);
        Quaternion rotation = Quaternion.Euler(0f, mortarSurface.transform.eulerAngles.y, 0f);
        var ingredient = herb.GetComponent<B1Ingredient>();
        Quaternion pose = ingredient != null && ingredient.Kind != B1IngredientKind.Herb ? ingredient.BoardPose : Quaternion.identity;
        if (!herb.TrySeat(mortarSurface.transform, floor.point + Vector3.up * BowlClearance * stationScale, rotation, seatRadius, pose))
            return;

        seatedFloorHeight = floor.point.y;
        ActiveHerb = herb;
        SeatPosition = floor.point + Vector3.up * BowlClearance * stationScale;
        SeatRadius = seatRadius;
        if (feedback != null)
            feedback.Show(new Vector3(bowl.center.x, bowl.max.y, bowl.center.z) + feedbackOffset);
        Debug.Log("材料已放入研磨碗！");
    }

    public void SetResult(B1CutResult result)
    {
        lastResult = result;
        Bounds bowl = mortarSurface.bounds;
        result.EnableMortarPickup(mortarSurface);
        result.SetReturnSource(mortarSurface.transform, ProcessingSourceStation.Mortar);
        if (feedback != null && result.MaterialKind != ProcessingMaterialKind.Unclassified)
            feedback.ShowCompletion(new Vector3(bowl.center.x, bowl.max.y, bowl.center.z) + feedbackOffset, result.IsRecipeIngredient);
    }

    public void ConsumeHerb()
    {
        if (hasHerb)
            ActiveHerb.gameObject.SetActive(false);
        ActiveHerb = null;
    }
}
