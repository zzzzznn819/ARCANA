using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public sealed class B1KnifeCutting : MonoBehaviour
{
    public const int RequiredCuts = 3;
    private const int BladeSamples = 7;

    [SerializeField] private XRGrabInteractable knife;
    [SerializeField] private B1CuttingHerbPlacement board;
    [SerializeField] private Vector3 bladeHeel;
    [SerializeField] private Vector3 bladeMiddle;
    [SerializeField] private Vector3 bladeTip;
    [SerializeField, Min(0f)] private float minimumCutHeight = 0.026f;
    [SerializeField, Min(0f)] private float liftHeight = 0.068f;
    [SerializeField, Min(0f)] private float footprintPadding = 0.008f;

    [Header("Cut Audio")]
    [SerializeField] private AudioClip herbCutClip;
    [SerializeField] private AudioClip softCutClip;
    [SerializeField, Range(0f, 1f)] private float cutVolume = .66f;
    [SerializeField, Range(0f, .15f)] private float cutPitchVariation = .045f;

    private float stationScale;
    private void Awake() => stationScale = WorkshopScale.Factor(this);

    private ProcessingHerb currentHerb;
    private readonly Vector3[] previousBlade = new Vector3[BladeSamples];
    private bool armed;
    private AudioSource cutAudio;

    public int ConfirmedCuts { get; private set; }
    public B1CuttingHerbPlacement Board => board;
    public int ConfirmedCutsFor(ProcessingHerb ingredient) =>
        ingredient != null && ingredient == currentHerb ? ConfirmedCuts : 0;
    public int CutAudioPlayCount { get; private set; }

    private void OnDisable()
    {
        armed = false;
        if (cutAudio != null)
            cutAudio.Stop();
    }

    private void LateUpdate()
    {
        if (currentHerb != board.ActiveHerb)
        {
            currentHerb = board.ActiveHerb;
            ConfirmedCuts = 0;
            armed = false;
        }

        if (!board.IsPlaced || currentHerb == null || ConfirmedCuts >= RequiredCuts || knife == null || !knife.isSelected)
        {
            armed = false;
            return;
        }

        Vector3 seat = board.SeatPosition;
        Quaternion toHerbAxes = Quaternion.Inverse(board.BoardRotation);
        Vector3 BladeInHerbAxes(Vector3 point) => toHerbAxes * (knife.transform.TransformPoint(point) - seat);

        Vector3 heel = BladeInHerbAxes(bladeHeel);
        Vector3 middle = BladeInHerbAxes(bladeMiddle);
        Vector3 tip = BladeInHerbAxes(bladeTip);
        Vector3 size = currentHerb.SeatedVisualSize;
        var halfSize = new Vector2(size.x * 0.5f + footprintPadding, size.z * 0.5f + footprintPadding);
        float cutHeight = Mathf.Max(minimumCutHeight, Mathf.Min(size.y * 0.75f, 0.05f * stationScale));
        float resetHeight = Mathf.Max(liftHeight, cutHeight + 0.01f * stationScale);
        bool cut = false;

        for (int i = 0; i < previousBlade.Length; i++)
        {
            float sample = i / (float)(BladeSamples - 1);
            Vector3 point = sample <= 0.5f
                ? Vector3.Lerp(heel, middle, 2f * sample)
                : Vector3.Lerp(middle, tip, 2f * sample - 1f);
            cut |= armed && CrossedHerb(previousBlade[i], point, cutHeight, halfSize);
            previousBlade[i] = point;
        }

        if (cut)
        {
            armed = false;
            board.ShowCut(++ConfirmedCuts);
            PlayCutAudio(seat);
        }
        else if (Mathf.Min(middle.y, Mathf.Min(heel.y, tip.y)) >= resetHeight)
        {
            armed = true;
        }
    }

    private void PlayCutAudio(Vector3 seat)
    {
        var ingredient = currentHerb.GetComponent<B1Ingredient>();
        bool useSoft = ingredient != null && ingredient.Kind != B1IngredientKind.Herb;
        AudioClip clip = useSoft ? softCutClip : herbCutClip;
        if (clip == null || cutVolume <= 0f)
            return;

        if (cutAudio == null)
            cutAudio = ProcessingWorkstationAudio.Create(transform, "Cut Audio", seat);
        cutAudio.transform.position = seat;
        cutAudio.pitch = 1f + Random.Range(-cutPitchVariation, cutPitchVariation);
        cutAudio.PlayOneShot(clip, cutVolume);
        CutAudioPlayCount++;
    }

    private static bool CrossedHerb(Vector3 previous, Vector3 current, float cutHeight, Vector2 halfSize)
    {
        if (previous.y <= cutHeight || current.y > cutHeight)
            return false;

        Vector3 hit = Vector3.Lerp(previous, current, (previous.y - cutHeight) / (previous.y - current.y));
        return Mathf.Abs(hit.x) <= halfSize.x && Mathf.Abs(hit.z) <= halfSize.y;
    }
}
