using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

[RequireComponent(typeof(SphereCollider))]
public class MortarTrigger : MonoBehaviour
{
    private const float BowlClearance = 0.002f;
    private const float ReleaseHeightAboveRim = 0.06f;

    [SerializeField] private XRGrabInteractable herb;
    [SerializeField] private BoxCollider herbCollider;
    [SerializeField] private MeshCollider mortarSurface;
    [SerializeField] private Collider pestleCollider;

    private SphereCollider mortarZone;
    private Rigidbody herbBody;
    private bool placementPending;
    private bool herbPlaced;
    private Vector3 releaseCenter;

    public bool hasHerb => herbPlaced && herb.gameObject.activeInHierarchy;

    private void Awake()
    {
        mortarZone = GetComponent<SphereCollider>();
        herbBody = herb.GetComponent<Rigidbody>();
    }

    private void OnEnable()
    {
        herb.selectExited.AddListener(OnHerbReleased);
    }

    private void OnDisable()
    {
        herb.selectExited.RemoveListener(OnHerbReleased);
        placementPending = false;
    }

    private void OnHerbReleased(SelectExitEventArgs args)
    {
        placementPending = !herbPlaced && !args.isCanceled && !herb.isSelected &&
                           mortarZone.enabled;
        if (placementPending)
            releaseCenter = herbCollider.bounds.center;
    }

    private bool TryGetPlacementFloor(out RaycastHit floor)
    {
        floor = default;
        if (!mortarSurface.enabled || mortarSurface.sharedMesh == null)
            return false;

        Bounds bowl = mortarSurface.bounds;
        Vector3 zoneCenter = mortarZone.transform.TransformPoint(mortarZone.center);
        Vector3 scale = mortarZone.transform.lossyScale;
        float radius = mortarZone.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        Vector2 offset = new Vector2(releaseCenter.x - zoneCenter.x, releaseCenter.z - zoneCenter.z);
        if (offset.sqrMagnitude > radius * radius ||
            releaseCenter.y < bowl.min.y || releaseCenter.y > bowl.max.y + ReleaseHeightAboveRim)
            return false;

        // Cast from above the rim against this bowl only, independent of scene layers.
        float rayHeight = bowl.max.y + BowlClearance;
        float rayDistance = bowl.size.y + 2f * BowlClearance;
        var releaseRay = new Ray(new Vector3(releaseCenter.x, rayHeight, releaseCenter.z), Vector3.down);
        if (!mortarSurface.Raycast(releaseRay, out RaycastHit surface, rayDistance) ||
            releaseCenter.y < surface.point.y)
            return false;

        var centerRay = new Ray(new Vector3(bowl.center.x, rayHeight, bowl.center.z), Vector3.down);
        return mortarSurface.Raycast(centerRay, out floor, rayDistance);
    }

    private void LateUpdate()
    {
        if (!placementPending)
            return;

        // XRI applies the release velocity in its earlier LateUpdate.
        placementPending = false;
        if (herb.isSelected || !herb.isActiveAndEnabled || !mortarZone.enabled ||
            !TryGetPlacementFloor(out RaycastHit floor))
            return;

        Quaternion upright = mortarZone.transform.rotation;
        Vector3 scale = herbCollider.transform.lossyScale;
        float halfHeight = herbCollider.size.y * Mathf.Abs(scale.y) * 0.5f;
        Vector3 centerOffset = upright * Vector3.Scale(herbCollider.center, scale);

        herb.enabled = false;
        herbBody.velocity = Vector3.zero;
        herbBody.angularVelocity = Vector3.zero;
        herbBody.useGravity = false;
        herbBody.isKinematic = true;
        Physics.IgnoreCollision(herbCollider, pestleCollider);
        herbBody.position = floor.point + Vector3.up * (halfHeight + BowlClearance) - centerOffset;
        herbBody.rotation = upright;
        herbPlaced = true;
        Debug.Log("材料已放入研磨碗！");
    }
}
