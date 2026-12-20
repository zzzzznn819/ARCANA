using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public sealed class ProcessingPlacementFeedback : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float duration = 0.65f;
    [SerializeField, Min(.1f)] private float completionDuration = 1.25f;
    [SerializeField, Min(.01f)] private float symbolSize = 1f;
    [SerializeField] private LineRenderer crossStroke;
    [SerializeField] private TextMesh resultMessage;
    [SerializeField, Min(0f)] private float messageHeight = .036f;
    private bool showFailureMessage;
    private TextMesh workshopNotice;
    private bool showWorkshopNotice;

    private static readonly Vector3[] CheckPoints =
    {
        new Vector3(-.015f, .001f, 0f),
        new Vector3(-.006f, -.009f, 0f),
        new Vector3(.016f, .013f, 0f)
    };
    private static readonly Vector3[] CrossPoints =
    {
        new Vector3(-.012f, -.012f, 0f), new Vector3(.012f, .012f, 0f)
    };
    private static readonly Color Rejected = new Color(1f, .18f, .15f);

    private LineRenderer line;
    private Color accepted;
    private float shownUntil;
    private bool rejection;
    private float activeDuration;
    public int CompletionCount { get; private set; }
    private Transform anchor;
    private Vector3 localAnchorOffset;

    private void Awake()
    {
        float scale = WorkshopScale.Factor(this);
        line = GetComponent<LineRenderer>();
        line.widthMultiplier *= scale;
        symbolSize *= scale;
        messageHeight *= scale;
        line.useWorldSpace = true;
        line.positionCount = CheckPoints.Length;
        accepted = line.startColor;
        line.enabled = false;
        if (resultMessage != null)
        {
            resultMessage.transform.SetParent(null, false);
            resultMessage.transform.localScale = Vector3.one * scale;
            resultMessage.gameObject.SetActive(false);
        }
        if (crossStroke != null)
        {
            crossStroke.useWorldSpace = true;
            crossStroke.widthMultiplier *= scale;
            crossStroke.positionCount = CrossPoints.Length;
            crossStroke.enabled = false;
        }
    }

    private void OnDisable()
    {
        shownUntil = 0f;
        if (line != null)
            line.enabled = false;
        if (crossStroke != null)
            crossStroke.enabled = false;
        if (resultMessage != null)
            resultMessage.gameObject.SetActive(false);
        if (workshopNotice != null)
            workshopNotice.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (resultMessage != null)
            Destroy(resultMessage.gameObject);
        if (workshopNotice != null)
            Destroy(workshopNotice.gameObject);
    }

    public void Show(Vector3 position)
    {
        anchor = null;
        transform.position = position;
        StartSymbol(false);
    }

    public void ShowCompletion(Vector3 position, bool success)
    {
        anchor = null;
        transform.position = position;
        CompletionCount++;
        StartSymbol(!success, completionDuration, !success);
    }

    public void ShowAbove(Transform target, Vector3 localOffset, bool rejected)
    {
        anchor = target;
        localAnchorOffset = localOffset;
        StartSymbol(rejected);
    }

    public void ShowWorkshopNotice(Vector3 position, bool rejected, string message, float seconds, Font font, Material material)
    {
        if (workshopNotice == null)
        {
            var notice = new GameObject("Workshop Notice");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(notice, gameObject.scene);
            workshopNotice = notice.AddComponent<TextMesh>();
            workshopNotice.anchor = TextAnchor.MiddleCenter;
            workshopNotice.alignment = TextAlignment.Center;
            workshopNotice.fontSize = 48;
            workshopNotice.characterSize = .0036f * WorkshopScale.Factor(this);
        }
        workshopNotice.font = font;
        workshopNotice.GetComponent<MeshRenderer>().sharedMaterial = material;
        workshopNotice.text = message;
        anchor = null;
        transform.position = position;
        StartSymbol(rejected, seconds, withWorkshopNotice: true);
    }

    private void StartSymbol(bool rejected, float displayTime = 0f, bool withFailureMessage = false, bool withWorkshopNotice = false)
    {
        rejection = rejected;
        showFailureMessage = withFailureMessage;
        showWorkshopNotice = withWorkshopNotice;
        activeDuration = displayTime > 0f ? displayTime : duration;
        shownUntil = Time.time + activeDuration;
        Draw();
    }

    private void LateUpdate()
    {
        if (shownUntil > 0f)
            Draw();
    }

    private void Draw()
    {
        float remaining = shownUntil - Time.time;
        line.enabled = remaining > 0f;
        if (crossStroke != null)
            crossStroke.enabled = line.enabled && rejection;
        if (resultMessage != null)
            resultMessage.gameObject.SetActive(line.enabled && showFailureMessage);
        if (workshopNotice != null)
            workshopNotice.gameObject.SetActive(line.enabled && showWorkshopNotice);
        if (!line.enabled)
        {
            shownUntil = 0f;
            return;
        }

        Camera viewer = Camera.main;
        Quaternion facing = viewer != null ? viewer.transform.rotation : Quaternion.identity;
        Vector3 center = anchor != null ? anchor.TransformPoint(localAnchorOffset) : transform.position;
        if (showFailureMessage && resultMessage != null)
        {
            resultMessage.text = "Incorrect processing method!";
            resultMessage.transform.SetPositionAndRotation(center + facing * (Vector3.up * messageHeight), facing);
        }
        if (showWorkshopNotice && workshopNotice != null)
            workshopNotice.transform.SetPositionAndRotation(center + facing * (Vector3.up * messageHeight), facing);
        Vector3[] points = rejection ? CrossPoints : CheckPoints;
        line.positionCount = points.Length;
        for (int i = 0; i < points.Length; i++)
        {
            line.SetPosition(i, center + facing * (symbolSize * points[i]));
            if (rejection && crossStroke != null)
                crossStroke.SetPosition(i, center + facing * (symbolSize * new Vector3(-points[i].x, points[i].y, 0f)));
        }

        Color color = rejection ? Rejected : accepted;
        color.a = Mathf.Clamp01(remaining / (activeDuration * 0.35f));
        line.startColor = line.endColor = color;
        if (resultMessage != null)
            resultMessage.color = color;
        if (workshopNotice != null)
            workshopNotice.color = color;
        if (crossStroke != null)
            crossStroke.startColor = crossStroke.endColor = color;
    }
}
