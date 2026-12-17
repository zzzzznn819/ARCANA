using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Canvas), typeof(CanvasGroup))]
[DefaultExecutionOrder(200)]
public sealed class ProcessingProgressBar : MonoBehaviour
{
    private const float Width = 124f;
    private const float Height = 14f;
    private const float SegmentGap = 4f;
    private const float Inset = 2f;
    private const float FadeDuration = .22f;
    private static readonly Color BorderColor = new Color(.35f, .27f, .20f, .94f);

    [SerializeField] private GrindingDetector grinding;
    [SerializeField] private B1KnifeCutting cutting;
    [Tooltip("Optional station frame that rotates the offset. With no frame, the offset is in world space.")]
    [SerializeField] private Transform offsetFrame;
    [Tooltip("Offset in meters from the ingredient seat.")]
    [SerializeField] private Vector3 uiPositionOffset = new Vector3(0f, .23f, -.19f);
    [Tooltip("World meters per UI unit.")]
    [SerializeField, Min(.0001f)] private float uiScale = .0011f;
    [SerializeField] private Color fillColor = new Color(.89f, .67f, .34f);
    [SerializeField] private Color backgroundColor = new Color(.18f, .145f, .12f, .96f);
    [Tooltip("Normalized fill per second for the continuous bar. Zero snaps to progress.")]
    [SerializeField, Min(0f)] private float fillSmoothingSpeed = 7f;
    [SerializeField, Min(0f)] private float completionFadeDelay = .4f;

    private Canvas canvas;
    private CanvasGroup opacity;
    private GameObject worldCanvasRoot;
    private Image[] tracks;
    private Image[] fills;
    private float innerWidth;
    private ProcessingHerb shownIngredient;
    private float displayed;
    private float previousTarget;
    private float completionTime = -1f;

    private void Awake()
    {
        canvas = GetComponent<Canvas>();
        opacity = GetComponent<CanvasGroup>();
        if (offsetFrame != null)
        {
            canvas.enabled = false;
            worldCanvasRoot = new GameObject(name + " Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(worldCanvasRoot, gameObject.scene);
            canvas = worldCanvasRoot.GetComponent<Canvas>();
            opacity = worldCanvasRoot.GetComponent<CanvasGroup>();
        }
        canvas.renderMode = RenderMode.WorldSpace;
        opacity.interactable = false;
        opacity.blocksRaycasts = false;
        canvas.enabled = false;

        var root = (RectTransform)canvas.transform;
        root.sizeDelta = new Vector2(Width, Height);
        int count = cutting != null ? B1KnifeCutting.RequiredCuts : 1;
        tracks = new Image[count];
        fills = new Image[count];
        float segmentWidth = (Width - SegmentGap * (count - 1)) / count;
        innerWidth = segmentWidth - Inset * 2f;
        for (int i = 0; i < count; i++)
        {
            float left = i * (segmentWidth + SegmentGap);
            Image border = CreateImage(root, $"Segment {i + 1}", left, 0f, segmentWidth, Height, BorderColor);
            tracks[i] = CreateImage(border.rectTransform, "Track", Inset, Inset, innerWidth, Height - Inset * 2f, backgroundColor);
            fills[i] = CreateImage(tracks[i].rectTransform, "Fill", 0f, 0f, 0f, Height - Inset * 2f, fillColor);
        }
    }

    private static Image CreateImage(RectTransform parent, string name, float x, float y, float width, float height, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
        RectTransform rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private void OnDisable() => Hide();

    private void OnDestroy()
    {
        if (worldCanvasRoot != null)
            Destroy(worldCanvasRoot);
    }

    private void LateUpdate()
    {
        var mortar = grinding != null ? grinding.mortarTrigger : null;
        var board = cutting != null ? cutting.Board : null;
        bool useBoard = board != null && cutting.isActiveAndEnabled && board.isActiveAndEnabled;
        bool useMortar = !useBoard && mortar != null && grinding.isActiveAndEnabled && mortar.isActiveAndEnabled;
        if (!useBoard && !useMortar)
        {
            Hide();
            return;
        }

        ProcessingHerb active = null;
        if (useBoard && board.IsPlaced)
            active = board.ActiveHerb;
        else if (useMortar && mortar.hasHerb)
            active = mortar.ActiveHerb;
        if (active != null && !active.gameObject.activeInHierarchy)
            active = null;

        bool started = active != null && active != shownIngredient;
        if (started)
        {
            shownIngredient = active;
            displayed = 0f;
            previousTarget = 0f;
            completionTime = -1f;
        }

        int cuts = useBoard ? cutting.ConfirmedCutsFor(shownIngredient) : 0;
        bool complete = useBoard ? cuts >= B1KnifeCutting.RequiredCuts : grinding.CompletedFor(shownIngredient);
        if (complete && completionTime < 0f)
            completionTime = Time.unscaledTime;
        if (active == null && completionTime < 0f)
        {
            Hide();
            return;
        }

        float alpha = completionTime < 0f ? 1f :
            1f - Mathf.Clamp01((Time.unscaledTime - completionTime - completionFadeDelay) / FadeDuration);
        if (alpha <= 0f)
        {
            // Keep the completed ingredient identity until the station clears or seats a new one.
            canvas.enabled = false;
            return;
        }

        if (useMortar)
        {
            float target = grinding.ProgressFor(shownIngredient);
            if (completionTime >= 0f)
                displayed = 1f;
            else if (started)
                displayed = 0f;
            else if (fillSmoothingSpeed <= 0f || target <= previousTarget)
                displayed = target;
            else
                displayed = Mathf.MoveTowards(displayed, target, fillSmoothingSpeed * Time.unscaledDeltaTime);
            previousTarget = target;
        }
        else if (completionTime >= 0f)
            cuts = B1KnifeCutting.RequiredCuts;

        Transform display = canvas.transform;
        Vector3 offset = offsetFrame != null ? offsetFrame.TransformDirection(uiPositionOffset) : uiPositionOffset;
        display.position = (useBoard ? board.SeatPosition : mortar.SeatPosition) + offset;
        Camera viewer = Camera.main;
        if (viewer != null)
        {
            Vector3 facing = display.position - viewer.transform.position;
            if (facing.sqrMagnitude > .0001f)
                display.rotation = Quaternion.LookRotation(facing, viewer.transform.up);
        }
        display.localScale = Vector3.one * uiScale;
        opacity.alpha = alpha;
        for (int i = 0; i < fills.Length; i++)
        {
            float fraction = useBoard ? i < cuts ? 1f : 0f : displayed;
            tracks[i].color = backgroundColor;
            fills[i].color = fillColor;
            fills[i].rectTransform.sizeDelta = new Vector2(innerWidth * fraction, Height - Inset * 2f);
            fills[i].enabled = fraction > 0f;
        }
        canvas.enabled = true;
    }

    private void Hide()
    {
        if (canvas != null)
            canvas.enabled = false;
        shownIngredient = null;
        displayed = 0f;
        previousTarget = 0f;
        completionTime = -1f;
    }
}
