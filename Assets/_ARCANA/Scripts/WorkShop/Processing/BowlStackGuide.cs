using System.Collections.Generic;
using UnityEngine;

public sealed class BowlStackGuide : MonoBehaviour
{
    [SerializeField] private Transform arrow;
    [SerializeField] private Vector3 localOffset = new Vector3(0f, .27f, 0f);
    [SerializeField, Min(.001f)] private float size = 1f;
    [SerializeField, Min(0f)] private float bobHeight = .014f;
    [SerializeField, Min(0f)] private float bobSpeed = 1.4f;
    [SerializeField, Range(.1f, 15f)] private float guideDuration = 15f;
    [SerializeField, Min(0f)] private float itemHeight = .09f;
    [SerializeField, Min(0f)] private float leadDistance = .12f;

    [Header("Outline")]
    [SerializeField] private Material outlineMaterial;
    [SerializeField] private Color outlineColor = new Color(1f, .76f, .28f, 1f);
    [SerializeField, Range(.0005f, .012f)] private float outlineWidth = .0025f;
    [SerializeField, Range(0f, 2f)] private float pulseSpeed = .65f;
    [SerializeField, Range(0f, 1f)] private float highlightIntensity = .75f;

    private sealed class Guide
    {
        public B1CutResult Source;
        public bool PointsToWaste;
        public float ExpiresAt;
        public Transform Arrow;
    }

    private readonly List<Guide> guides = new List<Guide>();
    private readonly Dictionary<GameObject, ProcessingGuideOutline> outlines = new Dictionary<GameObject, ProcessingGuideOutline>();
    private readonly HashSet<GameObject> visibleOutlines = new HashSet<GameObject>();
    private readonly List<GameObject> expiredOutlines = new List<GameObject>();
    private Mesh arrowMesh;
    private bool primaryArrowInUse;

    private void OnEnable()
    {
        B1CutResult.InvalidPlacementReturned += ShowBowl;
        B1CutResult.FailedProcessingReady += ShowWaste;
        if (arrow != null)
        {
            arrowMesh = arrow.GetComponent<MeshFilter>()?.sharedMesh;
            arrow.gameObject.SetActive(false);
        }
    }

    private void OnDisable()
    {
        B1CutResult.InvalidPlacementReturned -= ShowBowl;
        B1CutResult.FailedProcessingReady -= ShowWaste;
        for (int i = guides.Count - 1; i >= 0; i--)
            RemoveGuide(i);
        UpdateOutlines();
    }

    private void ShowBowl(B1CutResult result) => Show(result, false);

    private void ShowWaste(B1CutResult result) => Show(result, true);

    private void Show(B1CutResult result, bool waste)
    {
        if (arrow == null || result.gameObject.scene != gameObject.scene)
            return;

        foreach (Guide guide in guides)
        {
            if (guide.Source == result && guide.PointsToWaste == waste)
            {
                if (!waste)
                    guide.ExpiresAt = GuideDeadline();
                UpdateGuides();
                return;
            }
        }

        Transform marker = primaryArrowInUse ? Instantiate(arrow, arrow.parent) : arrow;
        primaryArrowInUse = true;
        guides.Add(new Guide { Source = result, PointsToWaste = waste, ExpiresAt = GuideDeadline(), Arrow = marker });
        UpdateGuides();
    }

    private float GuideDeadline() => Time.time + Mathf.Clamp(guideDuration, .1f, 15f);

    public void HideBowlGuide()
    {
        for (int i = guides.Count - 1; i >= 0; i--)
            if (!guides[i].PointsToWaste)
                RemoveGuide(i);
        UpdateGuides();
    }

    private void RemoveGuide(int index)
    {
        Transform marker = guides[index].Arrow;
        guides.RemoveAt(index);
        if (marker != null)
            marker.gameObject.SetActive(false);
        if (marker == arrow)
            primaryArrowInUse = false;
        else if (marker != null)
            Destroy(marker.gameObject);
    }

    private void LateUpdate()
    {
        if (guides.Count > 0)
            UpdateGuides();
    }

    private void UpdateGuides()
    {
        visibleOutlines.Clear();
        for (int i = guides.Count - 1; i >= 0; i--)
        {
            Guide guide = guides[i];
            B1CutResult source = guide.Source;
            if (source == null || !source.gameObject.activeInHierarchy || source.IsStored ||
                (!guide.PointsToWaste && source.IsHeld) || Time.time >= guide.ExpiresAt)
            {
                RemoveGuide(i);
                continue;
            }

            Vector3 target = transform.TransformPoint(localOffset);
            GameObject destination = gameObject;
            if (guide.PointsToWaste)
            {
                if (!ProcessingWasteBin.TryGetMouth(gameObject.scene, source.transform.position, out target, out var bin))
                {
                    RemoveGuide(i);
                    continue;
                }
                destination = bin.gameObject;
            }

            UpdateArrow(guide.Arrow, source.transform.position, target);
            visibleOutlines.Add(destination);
            if (!source.IsHeld)
                visibleOutlines.Add(source.gameObject);
        }
        UpdateOutlines();
    }

    private void UpdateOutlines()
    {
        expiredOutlines.Clear();
        foreach (var entry in outlines)
        {
            if (isActiveAndEnabled && entry.Key != null && visibleOutlines.Contains(entry.Key))
                continue;
            entry.Value.Dispose();
            expiredOutlines.Add(entry.Key);
        }
        foreach (GameObject target in expiredOutlines)
            outlines.Remove(target);

        if (!isActiveAndEnabled || outlineMaterial == null)
            return;
        float pulse = .88f + .12f * Mathf.Cos(Time.time * 2f * Mathf.PI * pulseSpeed);
        foreach (GameObject target in visibleOutlines)
        {
            if (!outlines.TryGetValue(target, out var outline))
            {
                outline = new ProcessingGuideOutline(target, outlineMaterial, arrowMesh);
                outlines.Add(target, outline);
            }
            outline.Apply(outlineColor, outlineWidth, highlightIntensity * pulse);
        }
    }

    private void UpdateArrow(Transform marker, Vector3 sourcePosition, Vector3 target)
    {
        Vector3 origin = sourcePosition + Vector3.up * itemHeight;
        Vector3 direction = (target - origin).normalized;
        float pulse = Mathf.Sin(Time.time * 2f * Mathf.PI * bobSpeed);
        float advance = Mathf.Min(leadDistance + pulse * bobHeight, Vector3.Distance(origin, target) * .45f);
        if (direction == Vector3.zero)
            direction = Vector3.down;
        marker.SetPositionAndRotation(origin + direction * advance, Quaternion.FromToRotation(Vector3.down, direction));
        marker.localScale = Vector3.one * (size * (1f + pulse * .12f));
        marker.gameObject.SetActive(true);
    }
}
