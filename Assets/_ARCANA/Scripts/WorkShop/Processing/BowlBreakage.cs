using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;

[DisallowMultipleComponent]
[RequireComponent(typeof(ProcessingBowl), typeof(Rigidbody), typeof(XRGrabInteractable))]
public sealed class BowlBreakage : MonoBehaviour
{
    [SerializeField, Min(.1f)] private float breakImpactThreshold = 2.7f;
    [SerializeField] private LayerMask breakableFloorLayers;
    [SerializeField] private Collider[] breakableFloorColliders;
    [SerializeField, Range(5, 8)] private int shardCount = 7;
    [SerializeField, Min(.04f)] private float scatterStrength = .16f;
    [SerializeField, Range(.4f, 1.5f)] private float breakAnimationDuration = .72f;
    [SerializeField] private MeshRenderer bowlVisual;
    [SerializeField] private AudioClip breakSound;
    [SerializeField, Range(0f, 1f)] private float breakSoundVolume = .55f;

    private Rigidbody body;
    private XRGrabInteractable grab;
    private ProcessingBowl bowl;
    private Collider hitFloor;
    private Vector3 floorPoint;
    private BrokenBowlGroup fragments;
    private float revealAt;
    private bool breaking;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        grab = GetComponent<XRGrabInteractable>();
        bowl = GetComponent<ProcessingBowl>();
        scatterStrength *= WorkshopScale.Factor(this);
    }

    private void OnCollisionEnter(Collision collision)
    {
        Collider floor = collision.collider;
        if (breaking || grab.isSelected || body.isKinematic || bowlVisual == null || !IsBreakFloor(floor))
            return;

        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint contact = collision.GetContact(i);
            if (Vector3.Dot(contact.normal, Vector3.up) < .65f ||
                Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal)) < breakImpactThreshold)
                continue;

            BeginBreak(floor, contact);
            return;
        }
    }

    private bool IsBreakFloor(Collider floor)
    {
        if (floor == null)
            return false;
        if (((1 << floor.gameObject.layer) & breakableFloorLayers.value) != 0 ||
            floor.GetComponent<BowlBreakFloor>() != null)
            return true;
        return breakableFloorColliders != null && System.Array.IndexOf(breakableFloorColliders, floor) >= 0;
    }

    private void BeginBreak(Collider floor, ContactPoint contact)
    {
        XRGrabAudioFeedback.CancelPlacement(grab);
        breaking = true;
        hitFloor = floor;
        floorPoint = FindFloorPoint(floor, transform.position, contact.point);
        var root = new GameObject("BrokenBowlGroup");
        SceneManager.MoveGameObjectToScene(root, gameObject.scene);
        root.layer = gameObject.layer;
        root.transform.position = floorPoint;
        fragments = root.AddComponent<BrokenBowlGroup>();
        fragments.Initialize(grab, bowlVisual.sharedMaterials, floor, contact.normal, shardCount, scatterStrength,
            breakAnimationDuration - .1f, breakSound, breakSoundVolume);

        grab.enabled = false;
        bowl.enabled = false;
        body.velocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        body.isKinematic = true;
        body.detectCollisions = false;
        revealAt = Time.time + .1f;
    }

    private void Update()
    {
        if (!breaking || Time.time < revealAt)
            return;

        var waste = new List<WorkshopWasteItem>(bowl.Count + 1)
        {
            WorkshopWasteItem.Mark(fragments.gameObject, WorkshopWasteItem.WasteKind.BrokenCeramics)
        };
        bowl.SpillForBreak(hitFloor, floorPoint, scatterStrength, waste);
        CleanupManager.Find(gameObject.scene)?.TrackBatch(waste);
        fragments.Reveal();
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    internal static Vector3 FindFloorPoint(Collider floor, Vector3 candidate, Vector3 fallback)
    {
        if (floor != null)
        {
            var rayStart = new Vector3(candidate.x, fallback.y + .35f, candidate.z);
            if (floor.Raycast(new Ray(rayStart, Vector3.down), out var hit, .7f))
                return hit.point;
        }
        return fallback;
    }
}
