using UnityEngine;
using UnityEngine.Serialization;

public class GrindingDetector : MonoBehaviour
{
    private const float CompletionProgress = 2f;

    public Transform grindingTip;
    public SphereCollider grindingZone;
    public MortarTrigger mortarTrigger;

    public GameObject groundHerb;
    [SerializeField] private GrindingPresentation presentation;

    [Header("Grinding Settings")]
    [Range(0f, CompletionProgress)] public float grindingProgress;
    [Tooltip("Effective horizontal distance in meters per point of grinding progress.")]
    [Min(0.001f)] public float requiredDistance = 0.35f;

    [FormerlySerializedAs("minStrokeDistance")]
    [Min(0.0001f)] public float minMovementDistance = 0.002f;

    [Min(0f)] public float zoneTolerance = 0.015f;

    [Header("Grinding Audio")]
    [SerializeField] private AudioClip grindingClip;
    [SerializeField, Range(0f, 1f)] private float grindingVolume = .58f;
    [SerializeField, Min(.01f)] private float grindingFadeOutTime = .22f;

    private const float GrindingAudioHoldTime = .12f;
    private AudioSource grindingAudio;
    private float lastAudibleStroke;
    private float strokeGain;

    private bool hasLastPosition;
    private bool isGrindingComplete;
    private Vector2 lastPosition;
    private ProcessingHerb currentHerb;

    public float ProgressFor(ProcessingHerb ingredient) =>
        ingredient != null && ingredient == currentHerb ? Mathf.Clamp01(grindingProgress / CompletionProgress) : 0f;

    public bool CompletedFor(ProcessingHerb ingredient) =>
        ingredient != null && ingredient == currentHerb && isGrindingComplete;

    private void Update()
    {
        if (mortarTrigger != null && mortarTrigger.hasHerb && currentHerb != mortarTrigger.ActiveHerb)
        {
            grindingProgress = 0f;
            currentHerb = mortarTrigger.ActiveHerb;
            isGrindingComplete = false;
            hasLastPosition = false;
            StopGrindingAudio();
            if (groundHerb != null)
                groundHerb.SetActive(false);
            if (presentation != null)
                presentation.Begin(currentHerb, mortarTrigger.SeatPosition, mortarTrigger.SeatRadius);
        }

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
        if (grindingProgress > previousProgress)
            SoundAcceptedStroke(movement.magnitude);

        if (presentation != null)
            presentation.Sample(grindingProgress / CompletionProgress, movement);

        if (grindingProgress >= CompletionProgress)
        {
            CompleteGrinding();
        }
        else if (Mathf.FloorToInt(grindingProgress * 10f) > Mathf.FloorToInt(previousProgress * 10f))
        {
            Debug.Log("研磨進度：" + grindingProgress.ToString("0.00"));
        }
    }

    private void SoundAcceptedStroke(float distance)
    {
        if (grindingClip == null || grindingVolume <= 0f)
            return;

        if (grindingAudio == null)
            grindingAudio = ProcessingWorkstationAudio.Create(transform, "Grinding Audio", mortarTrigger.SeatPosition);
        grindingAudio.transform.position = mortarTrigger.SeatPosition;
        lastAudibleStroke = Time.time;
        float speed = distance / Mathf.Max(.001f, Time.deltaTime);
        strokeGain = Mathf.Lerp(.48f, 1f, Mathf.InverseLerp(.02f, .32f, speed));
        if (!grindingAudio.isPlaying)
        {
            grindingAudio.clip = grindingClip;
            grindingAudio.loop = true;
            grindingAudio.volume = 0f;
            grindingAudio.Play();
        }
    }

    private void LateUpdate()
    {
        if (grindingAudio == null || !grindingAudio.isPlaying)
            return;

        if (grindingVolume <= 0f || grindingClip == null)
        {
            StopGrindingAudio();
            return;
        }

        bool strokeActive = mortarTrigger != null && mortarTrigger.hasHerb && hasLastPosition &&
                            Time.time - lastAudibleStroke <= GrindingAudioHoldTime;
        float target = strokeActive ? grindingVolume * strokeGain : 0f;
        float fadeTime = strokeActive ? .09f : Mathf.Max(.01f, grindingFadeOutTime);
        grindingAudio.volume = Mathf.MoveTowards(grindingAudio.volume, target, Time.deltaTime * grindingVolume / fadeTime);
        if (!strokeActive && grindingAudio.volume <= 0f)
            StopGrindingAudio();
    }

    private void OnDisable() => StopGrindingAudio();

    private void StopGrindingAudio()
    {
        if (grindingAudio == null)
            return;
        grindingAudio.Stop();
        grindingAudio.volume = 0f;
    }

    private bool IsInGrindingZone(Vector3 position)
    {
        Transform zone = grindingZone.transform;
        Vector3 center = zone.TransformPoint(grindingZone.center);
        Vector3 scale = zone.lossyScale;
        float radius = grindingZone.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        radius += zoneTolerance;
        return (position - center).sqrMagnitude <= radius * radius &&
               mortarTrigger.IsInGrindingCavity(position, zoneTolerance);
    }

    private void CompleteGrinding()
    {
        isGrindingComplete = true;
        StopGrindingAudio();

        mortarTrigger.ConsumeHerb();

        if (presentation != null)
            mortarTrigger.SetResult(presentation.Complete());
        else if (groundHerb != null)
            groundHerb.SetActive(true);

        Debug.Log("研磨完成！");
    }
}
