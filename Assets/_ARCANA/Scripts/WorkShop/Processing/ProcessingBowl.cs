using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;

[DisallowMultipleComponent]
public sealed class ProcessingBowl : MonoBehaviour, IProcessingResultReceiver
{
    [SerializeField] private BoxCollider contentZone;
    [SerializeField] private Transform contentPoint;
    [SerializeField, Min(.001f)] private float openingRadius = .075f;
    [SerializeField, Min(.001f)] private float contentRadius = .045f;
    [SerializeField] private ProcessingPlacementFeedback feedback;
    [SerializeField] private Vector3 feedbackOffset = Vector3.up * .12f;
    [SerializeField, Range(25f, 175f)] private float pourAngle = 80f;
    [SerializeField, Min(.05f)] private float pourHold = .27f;
    [SerializeField, Min(.1f)] private float fallBeforeReturn = .8f;

    private static readonly List<ProcessingBowl> activeBowls = new List<ProcessingBowl>();
    [SerializeField, Range(1, 20)] private int capacity = 10;
    [SerializeField, Min(.1f)] private float portionScale = 1f;
    [SerializeField, Min(0f)] private float stackSpacing = .001f;
    [SerializeField, Range(0f, .49f)] private float stackOverlap = .28f;
    [SerializeField, Min(.01f)] private float maxStackHeight = .12f;
    [SerializeField, Min(0f)] private float stackScatter = .008f;

    private readonly List<B1CutResult> contents = new List<B1CutResult>();
    public IReadOnlyList<B1CutResult> Contents => contents;
    public B1CutResult Content => contents.Count == 0 ? null : contents[0];
    public int Count => contents.Count;
    public int Capacity => capacity;

    private XRGrabInteractable grab;
    private float tiltedFor;
    private Collider dispenser;
    private Collider[] bowlColliders;

    private void Awake() => grab = GetComponent<XRGrabInteractable>();

    private void OnEnable()
    {
        activeBowls.Add(this);
        ProcessingResultReceivers.Register(this);
    }

    private void OnDisable()
    {
        activeBowls.Remove(this);
        ProcessingResultReceivers.Unregister(this);
        tiltedFor = 0f;
        RestoreDispenserCollision();
    }

    public void ClearDispenserCollisionWhenSeparated(Collider stackCollider)
    {
        dispenser = stackCollider;
        bowlColliders = grab.colliders.ToArray();
        foreach (Collider collider in bowlColliders)
            Physics.IgnoreCollision(collider, dispenser);
    }

    private void FixedUpdate()
    {
        if (dispenser != null)
        {
            bool overlaps = false;
            foreach (Collider collider in bowlColliders)
                overlaps |= collider.bounds.Intersects(dispenser.bounds);
            if (!overlaps)
                RestoreDispenserCollision();
        }

        if (contents.Count == 0 || !grab.isSelected || Vector3.Angle(transform.up, Vector3.up) < pourAngle)
        {
            tiltedFor = 0f;
            return;
        }

        tiltedFor += Time.fixedDeltaTime;
        if (tiltedFor >= pourHold)
        {
            Vector3 exit = transform.TransformPoint(new Vector3(0f, .13f, 0f));
            for (int i = contents.Count - 1; i >= 0; i--)
            {
                Vector3 spread = transform.right * (.013f * (i % 5 - 2)) + transform.forward * (.012f * (i / 5));
                if (contents[i] == null || contents[i].PourFrom(this, exit + spread, transform.up * .32f + spread * 3f, fallBeforeReturn))
                    contents.RemoveAt(i);
            }
            tiltedFor = 0f;
        }
    }

    private void RestoreDispenserCollision()
    {
        if (dispenser == null)
            return;

        foreach (Collider collider in bowlColliders)
            if (collider != null)
                Physics.IgnoreCollision(collider, dispenser, false);
        dispenser = null;
        bowlColliders = null;
    }

    public static bool RejectRaw(Scene scene, Vector3 center)
    {
        foreach (ProcessingBowl bowl in activeBowls)
        {
            if (bowl.gameObject.scene != scene || !bowl.Contains(center))
                continue;

            if (bowl.feedback != null)
                bowl.feedback.ShowAbove(bowl.transform, bowl.feedbackOffset, true);
            return true;
        }

        return false;
    }

    public bool TryReceive(B1CutResult result, Vector3 releaseCenter)
    {
        if (result.IsContaminated)
            return false;
        contents.RemoveAll(item => item == null);
        if (contents.Count >= capacity || result.IsStored || result.gameObject.scene != gameObject.scene ||
            contentPoint == null || !Contains(releaseCenter) ||
            !result.TryMeasureForBowl(contentPoint, contentRadius, portionScale, out Vector3 scale, out Vector3 halfSize))
            return false;

        float height = halfSize.y * 2f;
        float bottom = .001f;
        if (contents.Count > 0)
        {
            B1CutResult previous = contents[contents.Count - 1];
            bottom = previous.StoredTop - Mathf.Min(previous.StoredHeight, height) * stackOverlap + stackSpacing;
        }
        if (bottom + height > maxStackHeight)
            return false;

        float angle = contents.Count * 2.39996f;
        float footprint = new Vector2(halfSize.x, halfSize.z).magnitude;
        float scatter = contents.Count == 0 ? 0f : Mathf.Min(stackScatter, Mathf.Max(0f, contentRadius - footprint));
        Vector3 position = new Vector3(Mathf.Cos(angle) * scatter, bottom, Mathf.Sin(angle) * scatter);
        Quaternion rotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
        result.StoreInBowl(contentPoint, scale, position, rotation);
        contents.Add(result);
        if (feedback != null)
            feedback.ShowAbove(transform, feedbackOffset, false);
        return true;
    }

    public bool RejectContaminated(B1CutResult result, Vector3 releaseCenter)
    {
        if (result.gameObject.scene != gameObject.scene || !Contains(releaseCenter))
            return false;
        CleanupManager.RejectContamination(feedback, transform.TransformPoint(feedbackOffset));
        return true;
    }

    public void SpillForBreak(Collider floor, Vector3 origin, float scatter, List<WorkshopWasteItem> waste)
    {
        contents.RemoveAll(item => item == null);
        for (int i = 0; i < contents.Count; i++)
        {
            float angle = i * 2.39996f;
            var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            float radius = scatter * (.45f + .65f * Mathf.Sqrt(i / (float)contents.Count));
            Vector3 landing = BowlBreakage.FindFloorPoint(floor, origin + direction * radius, origin);
            var item = contents[i].SpillFromBrokenBowl(this, landing, direction * .15f, .07f + i * .012f);
            if (item != null)
                waste.Add(item);
        }
        contents.Clear();
        tiltedFor = 0f;
    }

    private bool Contains(Vector3 center)
    {
        if (contentZone == null || !contentZone.enabled || !contentZone.gameObject.activeInHierarchy)
            return false;

        Vector3 local = contentZone.transform.InverseTransformPoint(center) - contentZone.center;
        Vector3 half = contentZone.size * .5f;
        return Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.z) <= half.z &&
               new Vector2(local.x, local.z).sqrMagnitude <= openingRadius * openingRadius;
    }
}
