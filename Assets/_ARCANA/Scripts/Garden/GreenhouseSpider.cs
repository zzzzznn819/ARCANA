using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public sealed class GreenhouseSpider : MonoBehaviour
{
    private const int WebLimit = 6;
    private const float WebHeight = 1.78f;
    private const float InnerWall = 3.194568f;
    private const float RoofAtWall = 2.851f;
    private const float Reach = .16f;
    private static readonly int Walk = Animator.StringToHash("Base Layer.Walk");
    private static readonly int Idle = Animator.StringToHash("Base Layer.SpiderArmature|Spider_Idle");
    private static readonly Vector2[] Stops =
    {
        new Vector2(-InnerWall, -2.4f), new Vector2(-InnerWall, 0f), new Vector2(-InnerWall, 2.4f),
        new Vector2(InnerWall, 2.4f), new Vector2(InnerWall, 0f), new Vector2(InnerWall, -2.4f)
    };

    [SerializeField] private Transform shed;
    [SerializeField] private XRGrabInteractable broom;
    [SerializeField] private Transform brush;
    [SerializeField] private GameObject spiderPrefab;
    [SerializeField] private GameObject webPrefab;
    [SerializeField] private AudioClip sweepSound;
    [SerializeField, Min(1f)] private float secondsPerWeb = 10f;

    private readonly GameObject[] hanging = new GameObject[WebLimit];
    private readonly Bounds[] sweepBounds = new Bounds[WebLimit];
    private Transform spider;
    private Animator animator;
    private Vector2 tripStart;
    private Vector3 previousBrush;
    private float elapsed;
    private int stop;
    private int animationState;
    private bool wasHolding;
    private int refillSlot = -1;
    private float earliestRefill;
    private Rigidbody broomBody;
    private bool releaseBroomOnGrab;

    private void Start()
    {
        if (!shed || !broom || !brush || !spiderPrefab || !webPrefab)
        {
            Debug.LogError("Greenhouse spider references are incomplete.", this);
            enabled = false;
            return;
        }

        broomBody = broom.GetComponent<Rigidbody>();
        releaseBroomOnGrab = broomBody && broomBody.constraints == RigidbodyConstraints.FreezeAll;
        if (releaseBroomOnGrab) broom.selectEntered.AddListener(ReleaseBroom);

        spider = Instantiate(spiderPrefab, transform).transform;
        spider.name = "Ceiling Spider";
        spider.localScale *= 1.2f;
        animator = spider.GetComponentInChildren<Animator>();
        if (animator) animator.applyRootMotion = false;

        tripStart = Stops[WebLimit - 1];
        spider.SetPositionAndRotation(WallPoint(tripStart, .035f), Quaternion.LookRotation(shed.up, Inward(tripStart)));
    }

    private void ReleaseBroom(SelectEnterEventArgs args)
    {
        broomBody.constraints = RigidbodyConstraints.None;
        broom.selectEntered.RemoveListener(ReleaseBroom);
        releaseBroomOnGrab = false;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        var target = Stops[stop];
        float travel = Mathf.Clamp01(elapsed / (secondsPerWeb * .88f));
        var next = CrawlPoint(tripStart, target, travel, out var outwardFromSurface);
        var direction = next - spider.position;
        if (direction.sqrMagnitude > .000001f)
        {
            var facing = Quaternion.LookRotation(direction.normalized, outwardFromSurface);
            spider.rotation = Quaternion.RotateTowards(spider.rotation, facing, 520f * Time.deltaTime);
        }
        spider.position = next;
        Animate(travel < 1f ? Walk : Idle);

        if (elapsed < secondsPerWeb) return;
        if (!hanging[stop] && (stop != refillSlot || Time.time >= earliestRefill))
        {
            AttachWeb(stop);
            if (stop == refillSlot) refillSlot = -1;
        }
        tripStart = target;
        stop = NextStop();
        elapsed = 0f;
    }

    private int NextStop()
    {
        if (refillSlot >= 0 && !hanging[refillSlot]) return refillSlot;
        for (int offset = 1; offset <= WebLimit; offset++)
        {
            int candidate = (stop + offset) % WebLimit;
            if (!hanging[candidate]) return candidate;
        }
        return (stop + 1) % WebLimit;
    }

    private Vector3 CrawlPoint(Vector2 from, Vector2 to, float progress, out Vector3 normal)
    {
        if (progress < .22f)
        {
            normal = Inward(from);
            return Vector3.Lerp(WallPoint(from, .035f), Ceiling(from), progress / .22f);
        }
        if (progress > .78f)
        {
            normal = Inward(to);
            return Vector3.Lerp(Ceiling(to), WallPoint(to, .035f), (progress - .78f) / .22f);
        }

        var roof = Vector2.Lerp(from, to, (progress - .22f) / .56f);
        float slope = roof.x < 0 ? .22725f : -.22725f;
        normal = Vector3.Cross(shed.TransformVector(Vector3.right + Vector3.up * slope),
            shed.TransformVector(Vector3.forward)).normalized;
        return Ceiling(roof);
    }

    private Vector3 Inward(Vector2 point) => -Mathf.Sign(point.x) * shed.right;

    private Vector3 WallPoint(Vector2 point, float gap) =>
        shed.TransformPoint(new Vector3(point.x, 0f, point.y)) + shed.up * WebHeight + Inward(point) * gap;

    private Vector3 Ceiling(Vector2 point)
    {
        // The two inner roof faces meet at local Y 3.5768 and slope down to the eaves.
        return shed.TransformPoint(new Vector3(point.x, Mathf.Max(RoofAtWall, 3.5768f - Mathf.Abs(point.x) * .22725f), point.y))
            - shed.up * .025f;
    }

    private void Animate(int state)
    {
        if (!animator || state == animationState || !animator.HasState(0, state)) return;
        animator.CrossFadeInFixedTime(state, .1f);
        animationState = state;
    }

    private void LateUpdate()
    {
        bool holding = broom && broom.isSelected;
        var position = brush.position;
        if (holding && wasHolding)
        {
            Vector3 motion = position - previousBrush;
            float distance = motion.magnitude;
            if (distance >= Mathf.Max(.002f, .18f * Time.deltaTime) && distance < .85f)
            {
                var ray = new Ray(previousBrush, motion / distance);
                var push = Vector3.ClampMagnitude(motion / Mathf.Max(Time.deltaTime, .001f), 1.2f);
                for (int i = 0; i < hanging.Length; i++)
                {
                    if (hanging[i] && (sweepBounds[i].Contains(previousBrush) ||
                        (sweepBounds[i].IntersectRay(ray, out float entry) && entry <= distance)))
                        DropWeb(i, push);
                }
            }
        }
        previousBrush = position;
        wasHolding = holding;
    }

    private void AttachWeb(int slot)
    {
        var point = Stops[slot];
        var web = new GameObject("Wall Spiderweb");
        web.transform.SetParent(transform, true);
        var model = Instantiate(webPrefab, web.transform);
        var bounds = HerbGarden.BoundsOf(model);
        var size = bounds.size;
        var thinAxis = size.x <= size.y && size.x <= size.z ? Vector3.right :
            size.z <= size.y ? Vector3.forward : Vector3.up;

        model.transform.rotation = Quaternion.FromToRotation(thinAxis, Vector3.forward) * model.transform.rotation;
        bounds = HerbGarden.BoundsOf(model);
        model.transform.localScale *= .52f / Mathf.Max(.001f, Mathf.Max(bounds.size.x, bounds.size.y));
        bounds = HerbGarden.BoundsOf(model);
        model.transform.position += web.transform.position - bounds.center;

        web.transform.rotation = Quaternion.LookRotation(Inward(point), shed.up);
        web.transform.position = WallPoint(point, bounds.extents.z + .012f);
        var hitBox = HerbGarden.BoundsOf(model);
        hitBox.Expand(Reach * 2f);
        sweepBounds[slot] = hitBox;
        hanging[slot] = web;
    }

    private void DropWeb(int slot, Vector3 push)
    {
        var web = hanging[slot];
        bool wasFull = true;
        foreach (var item in hanging) wasFull &= item != null;
        hanging[slot] = null;
        if (sweepSound) AudioSource.PlayClipAtPoint(sweepSound, web.transform.position, .75f);
        push += Inward(Stops[slot]) * .7f;
        web.name = "Spider Silk";
        web.transform.SetParent(null, true);

        // Physically simulate a thin sheet with a little thickness so it can settle and be grabbed.
        var shape = web.AddComponent<BoxCollider>();
        var model = web.transform.GetChild(0);
        var bounds = new Bounds(Vector3.zero, Vector3.zero);
        foreach (var mesh in model.GetComponentsInChildren<MeshFilter>())
        {
            if (!mesh.sharedMesh) continue;
            var local = mesh.sharedMesh.bounds;
            var toWeb = web.transform.worldToLocalMatrix * mesh.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var corner = local.center + Vector3.Scale(local.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                bounds.Encapsulate(toWeb.MultiplyPoint3x4(corner));
            }
        }
        shape.center = bounds.center;
        shape.size = Vector3.Max(bounds.size, Vector3.one * .065f);

        var body = web.AddComponent<Rigidbody>();
        body.mass = .035f;
        body.useGravity = true;
        body.drag = 1.6f;
        body.angularDrag = 1.5f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        body.velocity = push * .34f + Vector3.down * .4f;
        body.angularVelocity = new Vector3(2.5f, .4f, 1.2f);
        var grab = web.AddComponent<XRGrabInteractable>();
        grab.useDynamicAttach = true;
        grab.forceGravityOnDetach = true;
        grab.movementType = XRBaseInteractable.MovementType.Kinematic;
        MaterialStorageSlot.BindHarvest(web, "spider_web", model);

        if (wasFull)
        {
            // Finish the current trip before heading back to the emptied spot.
            refillSlot = slot;
            earliestRefill = Time.time + secondsPerWeb;
        }
    }

    private void OnDestroy()
    {
        if (releaseBroomOnGrab && broom) broom.selectEntered.RemoveListener(ReleaseBroom);
    }
}
