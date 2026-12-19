using UnityEngine;

public sealed class B1CuttingHerbPlacement : MonoBehaviour
{
    private const float BoardClearance = 0.002f;
    private const float BelowBoardTolerance = 0.012f;

    [SerializeField] private BoxCollider boardSurface;
    [SerializeField] private Transform snapPoint;
    [SerializeField, Min(0f)] private float maxDropHeight = 0.10f;
    [SerializeField] private B1HerbCutVisuals cutVisuals;
    [SerializeField] private B1HerbCutVisuals mushroomVisuals;
    [SerializeField] private B1CutResult resultPrefab;
    [SerializeField] private ProcessingHerb sceneBlueflower;
    [SerializeField] private ProcessingPlacementFeedback feedback;

    private B1HerbCutVisuals presentation;
    private B1CutResult result;
    private string itemId;
    private B1IngredientKind kind;
    private Color tint;
    private bool resultCreated;

    public ProcessingHerb ActiveHerb { get; private set; }
    public bool IsPlaced => ActiveHerb != null && !resultCreated;
    public Quaternion BoardRotation => snapPoint.rotation;
    public Vector3 SeatPosition => snapPoint.position;

    private void OnEnable()
    {
        ProcessingHerb.BoardReleaseRequested += TryPlace;
        ProcessingResultReceivers.ContaminatedReleased += RejectContaminated;
    }

    private void OnDisable()
    {
        ProcessingHerb.BoardReleaseRequested -= TryPlace;
        ProcessingResultReceivers.ContaminatedReleased -= RejectContaminated;
    }

    private bool RejectContaminated(B1CutResult result, Bounds bounds)
    {
        if (result.gameObject.scene != gameObject.scene || !boardSurface.enabled || !IsOverBoard(bounds))
            return false;

        CleanupManager.RejectContamination(feedback, SeatPosition + snapPoint.up * (.09f * WorkshopScale.Factor(this)));
        return true;
    }

    private void TryPlace(ProcessingHerb herb, Bounds bounds)
    {
        if (herb.gameObject.scene != gameObject.scene || herb.IsSeated || IsPlaced || ResultOnBoard() ||
            !boardSurface.enabled || !boardSurface.gameObject.activeInHierarchy)
            return;

        var ingredient = herb.GetComponent<B1Ingredient>();
        if (ingredient == null && herb != sceneBlueflower)
            return;

        B1IngredientKind materialKind = ingredient == null ? B1IngredientKind.Herb : ingredient.Kind;
        var visuals = materialKind == B1IngredientKind.Herb ? cutVisuals : mushroomVisuals;
        string sourceId = ingredient == null ? herb.StorageItemId : ingredient.ItemId;
        if (visuals == null || string.IsNullOrWhiteSpace(sourceId))
            return;

        if (!IsOverBoard(bounds))
            return;

        Transform board = boardSurface.transform;
        Vector3 halfSize = boardSurface.size * .5f;
        Vector3 scale = Abs(board.lossyScale);
        float radius = Mathf.Min(halfSize.x * scale.x, halfSize.z * scale.z) - BoardClearance;
        if (!herb.TrySeat(snapPoint, SeatPosition, BoardRotation, radius, ingredient == null ? Quaternion.identity : ingredient.BoardPose))
            return;

        ActiveHerb = herb;
        resultCreated = false;
        itemId = sourceId;
        kind = materialKind;
        tint = ingredient == null ? new Color(.54f, .84f, 1f) : ingredient.CutColor;
        presentation = visuals;
        presentation.ResetPresentation();
        if (feedback != null)
            feedback.Show(SeatPosition + board.up * (.09f * WorkshopScale.Factor(this)));
    }

    private bool IsOverBoard(Bounds bounds)
    {
        Transform board = boardSurface.transform;
        Vector3 relative = board.InverseTransformPoint(bounds.center) - boardSurface.center;
        Vector3 halfSize = boardSurface.size * .5f;
        float height = Vector3.Dot(bounds.center - SeatPosition, board.up);
        float extent = Vector3.Dot(bounds.extents, Abs(board.up));
        return Mathf.Abs(relative.x) <= halfSize.x && Mathf.Abs(relative.z) <= halfSize.z &&
               height + extent >= -BelowBoardTolerance && height - extent <= maxDropHeight;
    }

    public void ShowCut(int confirmedCut)
    {
        if (confirmedCut == 1)
        {
            ActiveHerb.HideVisual();
            presentation.transform.SetPositionAndRotation(SeatPosition, BoardRotation);
            presentation.gameObject.SetActive(true);
            presentation.ApplyTint(tint);
        }
        presentation.PlayCut(confirmedCut);
    }

    private void LateUpdate()
    {
        if (!IsPlaced || presentation == null || !presentation.IsComplete)
            return;

        result = Instantiate(resultPrefab, SeatPosition, BoardRotation);
        result.Initialize(itemId, kind, presentation, tint);
        result.SetReturnSource(snapPoint, ProcessingSourceStation.CuttingBoard);
        resultCreated = true;
        presentation.gameObject.SetActive(false);
        ActiveHerb.gameObject.SetActive(false);
        if (feedback != null && result.MaterialKind != ProcessingMaterialKind.Unclassified)
            feedback.ShowCompletion(SeatPosition + snapPoint.up * (.09f * WorkshopScale.Factor(this)), result.IsRecipeIngredient);
    }

    private bool ResultOnBoard()
    {
        if (result == null || !result.gameObject.activeInHierarchy)
            return false;

        if (result.PendingCollection)
            return true;

        Vector3 local = boardSurface.transform.InverseTransformPoint(result.transform.position) - boardSurface.center;
        Vector3 halfSize = boardSurface.size * .5f;
        float height = Vector3.Dot(result.transform.position - SeatPosition, snapPoint.up);
        return Mathf.Abs(local.x) <= halfSize.x && Mathf.Abs(local.z) <= halfSize.z && height >= -.025f && height <= .13f;
    }

    private static Vector3 Abs(Vector3 value) => new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
}
