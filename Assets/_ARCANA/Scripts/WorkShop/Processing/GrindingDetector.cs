using UnityEngine;
using UnityEngine.Serialization;

public class GrindingDetector : MonoBehaviour
{
    private const float CompletionProgress = 2f;

    public Transform grindingTip;
    public SphereCollider grindingZone;
    public MortarTrigger mortarTrigger;

    public GameObject groundHerb;
    public GameObject originalHerb;

    [Header("Grinding Settings")]
    [Range(0f, CompletionProgress)] public float grindingProgress;
    [Tooltip("Effective horizontal distance in meters per point of grinding progress.")]
    [Min(0.001f)] public float requiredDistance = 0.35f;

    [FormerlySerializedAs("minStrokeDistance")]
    [Min(0.0001f)] public float minMovementDistance = 0.002f;

    [Min(0f)] public float zoneTolerance = 0.015f;

    private bool hasLastPosition;
    private bool isGrindingComplete;
    private Vector2 lastPosition;

    private void Update()
    {
        if (isGrindingComplete || mortarTrigger == null || !mortarTrigger.hasHerb ||
            grindingTip == null || grindingZone == null || !IsInGrindingZone(grindingTip.position))
        {
            hasLastPosition = false;
            return;
        }

        Vector3 tip = grindingTip.position;
        Vector2 position = new Vector2(tip.x, tip.z);
        if (!hasLastPosition)
        {
            lastPosition = position;
            hasLastPosition = true;
            return;
        }

        // Keep the last accepted sample so small, steady movements can cross the dead zone.
        Vector2 movement = position - lastPosition;
        if (movement.sqrMagnitude < minMovementDistance * minMovementDistance)
            return;

        lastPosition = position;
        float previousProgress = grindingProgress;
        grindingProgress = Mathf.Min(CompletionProgress, grindingProgress + movement.magnitude / requiredDistance);

        if (grindingProgress >= CompletionProgress)
        {
            CompleteGrinding();
        }
        else if (Mathf.FloorToInt(grindingProgress * 10f) > Mathf.FloorToInt(previousProgress * 10f))
        {
            Debug.Log("研磨進度：" + grindingProgress.ToString("0.00"));
        }
    }

    private bool IsInGrindingZone(Vector3 position)
    {
        Transform zone = grindingZone.transform;
        Vector3 center = zone.TransformPoint(grindingZone.center);
        Vector3 scale = zone.lossyScale;
        float radius = grindingZone.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        radius += zoneTolerance;
        return (position - center).sqrMagnitude <= radius * radius;
    }

    private void CompleteGrinding()
    {
        isGrindingComplete = true;

        if (originalHerb != null)
            originalHerb.SetActive(false);

        if (groundHerb != null)
            groundHerb.SetActive(true);

        Debug.Log("研磨完成！");
    }
}
