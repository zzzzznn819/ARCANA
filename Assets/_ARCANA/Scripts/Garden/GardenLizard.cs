using System.Collections.Generic;
using UnityEngine;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit;

public sealed class GardenLizard : MonoBehaviour
{
    [SerializeField] private Collider gardenFloor;
    [SerializeField] private Transform bush;
    [SerializeField] private HerbGarden herbs;
    [SerializeField] private GameObject lizardPrefab;
    [SerializeField] private float playerDistance = 1.25f;
    [SerializeField] private float modelYaw;
    [SerializeField] private float respawnSeconds = 30f;
    [SerializeField] private float eatSeconds = 5f;
    [SerializeField] private float mealCooldown = 10f;

    private const float CellSize = .25f;
    private const float BiteReach = 1.30f;
    private const float BodyRadius = .74f;
    private static readonly int Walk = Animator.StringToHash("Base Layer.Walk");
    private static readonly int Chew = Animator.StringToHash("Base Layer.rig_001|Attack");
    private static readonly int Idle = Animator.StringToHash("Base Layer.rig_001|Idle 1");
    private static readonly Vector2Int[] Neighbors =
    {
        Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left,
        new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1), new Vector2Int(-1, 1)
    };

    private readonly List<Bounds> scenery = new List<Bounds>();
    private readonly Collider[] overlaps = new Collider[32];
    private readonly List<int> foodApproaches = new List<int>();
    private Transform mouth;
    private Vector3 routedFoodPosition;
    private readonly List<GameObject> foods = new List<GameObject>();
    private readonly List<Vector3> route = new List<Vector3>();
    private readonly Queue<int> frontier = new Queue<int>();
    private GameObject animal;
    private Animator animator;
    private GameObject food;
    private readonly List<Mesh> pickupMeshes = new List<Mesh>();
    private Mesh shortenedBody;
    private Collider recentTail;
    private ParticleSystem crumbs;
    private Bounds floor;
    private Bounds shelter;
    private readonly List<Bounds> hidingBushes = new List<Bounds>();
    private Transform playerRig;
    private Vector3 hidingPoint;
    private bool hidingRouteReady;
    private bool[] open;
    private int[] previous;
    private int width, depth, routeIndex, homeCell, currentAnimation;
    private float respawnAt, nextMeal, nextSearch, eating, nextCrumbs, nextEscapeRoute;
    private bool fleeing;
    private float wanderAt;
    private float facingOffset;
    private float scareAfter;
    private int routeGoal = -1;

    private void Start()
    {
        if (!gardenFloor || !bush || !herbs || !lizardPrefab)
        {
            enabled = false;
            return;
        }

        floor = gardenFloor.bounds;
        var view = Camera.main;
        var origin = view ? view.GetComponentInParent<XROrigin>() : null;
        if (origin) playerRig = origin.transform;
        shelter = FoliageBounds(bush);
        hidingBushes.Add(shelter);
        if (bush.parent)
            foreach (Transform neighbor in bush.parent)
                if (neighbor != bush && neighbor.gameObject.activeInHierarchy && IsBush(neighbor))
                    hidingBushes.Add(FoliageBounds(neighbor));
        width = Mathf.FloorToInt(floor.size.x / CellSize);
        depth = Mathf.FloorToInt(floor.size.z / CellSize);
        open = new bool[width * depth];
        previous = new int[open.Length];
        IndexScenery();
        RefreshGrid();
        homeCell = NearestOpen(shelter.center);
        if (homeCell < 0)
        {
            Debug.LogError("Garden lizard has no walkable ground.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        if (!animal)
        {
            if (homeCell >= 0 && Time.time >= respawnAt && !PlayerNear(Point(homeCell), playerDistance)) Spawn();
            return;
        }

        if (!fleeing && Time.time >= scareAfter && PlayerNear(animal.transform.position, playerDistance))
        {
            fleeing = true;
            DropTail();
            nextEscapeRoute = Time.time;
            hidingRouteReady = false;
            food = null;
            route.Clear();
            routeIndex = 0;
        }

        if (fleeing)
        {
            if (hidingRouteReady && FlatDistance(animal.transform.position, hidingPoint) <= .02f)
            {
                Destroy(animal);
                if (shortenedBody) Destroy(shortenedBody);
                recentTail = null;
                animal = null;
                respawnAt = Time.time + respawnSeconds;
                fleeing = false;
                RefreshGrid();
                homeCell = NearestOpen(shelter.center);
            }
            else if (!Follow(2.8f) && Time.time >= nextEscapeRoute)
            {
                nextEscapeRoute = Time.time + .35f;
                RefreshGrid();
                hidingRouteReady = RouteIntoBush();
            }
            return;
        }

        if (food && (!Contains(food.transform.position) || food.transform.position.y > floor.max.y + .36f || !herbs.CanLizardEat(food)))
            LoseTarget();

        if (food)
        {
            if (FlatDistance(food.transform.position, animal.transform.position) <= BiteReach)
            {
                Face(food.transform.position, 540f);
                Eat();
                return;
            }

            eating = 0f;
            if (Time.time >= nextSearch)
            {
                nextSearch = Time.time + .35f;
                if ((food.transform.position - routedFoodPosition).sqrMagnitude > .09f &&
                    !RouteToFood(food.transform.position))
                    LoseTarget();
            }

            if (food && Follow(.95f)) return;
            LoseTarget();
        }

        if (Time.time >= nextSearch)
        {
            nextSearch = Time.time + .35f;
            if (Time.time >= nextMeal && FindFood()) return;
        }

        if (!Follow(.78f))
        {
            Animate(Idle, 1f);
            if (Time.time >= wanderAt)
            {
                wanderAt = Time.time + Random.Range(1.5f, 4f);
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    int cell = NearestOpen(animal.transform.position + Random.insideUnitSphere * 2.5f);
                    if (cell >= 0 && FlatDistance(Point(cell), animal.transform.position) >= .7f && SetRoute(cell)) break;
                }
            }
        }
    }

    private void Spawn()
    {
        animal = Instantiate(lizardPrefab, Point(homeCell), Quaternion.identity, transform);
        animal.transform.localScale *= 8f;
        animal.name = "Garden Lizard";
        animator = animal.GetComponentInChildren<Animator>();
        if (animator) animator.applyRootMotion = false;
        facingOffset = modelYaw;
        var bones = animal.GetComponentsInChildren<Transform>();
        Transform head = null;
        Transform tail = null;
        foreach (var bone in bones)
        {
            if (bone.name == "DEF-spine.010") head = bone;
            if (bone.name == "DEF-tail.004") tail = bone;
        }
        mouth = head;
        if (head && tail)
        {
            var forward = animal.transform.InverseTransformVector(head.position - tail.position);
            if (forward.x * forward.x + forward.z * forward.z > .00001f)
                facingOffset -= Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        }
        route.Clear();
        routeIndex = 0;
        routeGoal = -1;
        currentAnimation = 0;
        fleeing = false;
        food = null;
        eating = 0f;
        nextMeal = nextSearch = Time.time + 1f;
        wanderAt = Time.time;
        scareAfter = Time.time + .65f;
    }

    private void LoseTarget()
    {
        food = null;
        eating = 0f;
        route.Clear();
        routeIndex = 0;
        routeGoal = -1;
    }

    private bool FindFood()
    {
        herbs.CollectLizardFood(foods);
        foods.Sort((first, second) => FlatDistance(first.transform.position, animal.transform.position)
            .CompareTo(FlatDistance(second.transform.position, animal.transform.position)));
        foreach (var item in foods)
        {
            var position = item.transform.position;
            if (!Contains(position) || position.y > floor.max.y + .36f) continue;
            if (FlatDistance(position, animal.transform.position) > BiteReach && !RouteToFood(position))
                continue;
            routedFoodPosition = position;
            food = item;
            eating = 0f;
            return true;
        }
        return false;
    }

    private bool RouteToFood(Vector3 position)
    {
        foodApproaches.Clear();
        for (int i = 0; i < open.Length; i++)
            if (open[i] && FlatDistance(Point(i), position) <= BiteReach - .04f)
                foodApproaches.Add(i);

        foodApproaches.Sort((a, b) =>
            FlatDistance(Point(a), animal.transform.position).CompareTo(FlatDistance(Point(b), animal.transform.position)));
        foreach (int candidate in foodApproaches)
        {
            if (!SetRoute(candidate)) continue;
            routedFoodPosition = position;
            return true;
        }
        return false;
    }

    private void Eat()
    {
        bool hasChew = animator && animator.HasState(0, Chew);
        Animate(hasChew ? Chew : Idle, 1f);
        if (hasChew && !animator.IsInTransition(0) && animator.GetCurrentAnimatorStateInfo(0).normalizedTime >= 1f)
            animator.Play(Chew, 0, 0f);
        eating += Time.deltaTime;
        if (Time.time >= nextCrumbs)
        {
            nextCrumbs = Time.time + .22f;
            EmitCrumbs(mouth ? mouth.position : Vector3.Lerp(animal.transform.position, food.transform.position, .65f) + Vector3.up * .12f);
        }
        if (eating < eatSeconds) return;
        if (herbs.ConsumeLizardFood(food)) nextMeal = Time.time + mealCooldown;
        LoseTarget();
    }

    private bool Follow(float speed)
    {
        if (routeIndex >= route.Count) return false;
        var goal = route[routeIndex];
        Face(goal, 720f);
        var position = animal.transform.position;
        var flatStep = Vector3.MoveTowards(new Vector3(position.x, goal.y, position.z), goal, speed * Time.deltaTime);
        float surface = herbs.LizardGroundHeight(flatStep, goal.y);
        flatStep.y = Mathf.MoveTowards(position.y, surface, 1.5f * Time.deltaTime);
        if (Blocked(flatStep))
        {
            route.Clear();
            routeIndex = 0;
            routeGoal = -1;
            hidingRouteReady = false;
            RefreshGrid();
            return false;
        }
        animal.transform.position = flatStep;
        if (FlatDistance(flatStep, goal) < .002f) routeIndex++;
        Animate(Walk, fleeing ? 1.85f : 1f);
        return true;
    }

    private void Face(Vector3 goal, float turnRate)
    {
        var direction = goal - animal.transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < .00001f) return;
        var rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0f, facingOffset, 0f);
        animal.transform.rotation = Quaternion.RotateTowards(animal.transform.rotation, rotation, turnRate * Time.deltaTime);
    }

    private void Animate(int state, float speed)
    {
        if (!animator) return;
        animator.speed = speed;
        if (currentAnimation == state || !animator.HasState(0, state)) return;
        animator.CrossFadeInFixedTime(state, .12f);
        currentAnimation = state;
    }

    private void IndexScenery()
    {
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled || renderer.name.StartsWith("Soil_Tile", System.StringComparison.Ordinal) || IsBush(renderer.transform) || IsPlayer(renderer.transform) || renderer.GetComponentInParent<Rigidbody>())
                    continue;

                var bounds = renderer.bounds;
                if (bounds.max.y <= floor.max.y + .18f || bounds.min.y > floor.max.y + .45f ||
                    bounds.max.x < floor.min.x || bounds.min.x > floor.max.x ||
                    bounds.max.z < floor.min.z || bounds.min.z > floor.max.z)
                    continue;

                // Scene decoration can have a mesh but no collider. Keep its footprint for lizard movement.
                if (!renderer.GetComponent<Collider>())
                {
                    if (renderer.name == "Apple_Tree") bounds = TrunkBounds(renderer, bounds);
                    scenery.Add(bounds);
                }
            }
        }
    }

    private void RefreshGrid()
    {
        for (int i = 0; i < open.Length; i++)
            open[i] = !Blocked(Point(i));
    }

    private static Bounds TrunkBounds(MeshRenderer tree, Bounds bounds)
    {
        var filter = tree.GetComponent<MeshFilter>();
        if (!filter || !filter.sharedMesh || !filter.sharedMesh.isReadable) return bounds;
        float low = bounds.min.y + .48f;
        var vertices = filter.sharedMesh.vertices;
        bool found = false;
        var trunk = new Bounds();
        foreach (var vertex in vertices)
        {
            var point = tree.transform.TransformPoint(vertex);
            if (point.y > low) continue;
            if (!found) trunk = new Bounds(point, Vector3.zero);
            trunk.Encapsulate(point);
            found = true;
        }
        if (!found) return bounds;
        trunk.Encapsulate(new Vector3(trunk.center.x, low, trunk.center.z));
        trunk.Expand(new Vector3(.16f, 0f, .16f));
        return trunk;
    }

    private bool IsPlayer(Transform item) => playerRig && item.IsChildOf(playerRig);

    private bool IsBush(Transform item)
    {
        if (item == bush || item.IsChildOf(bush)) return true;
        while (item && item != bush.parent)
        {
            if (item.parent == bush.parent && item.name.StartsWith("Bush (", System.StringComparison.Ordinal))
                return true;
            item = item.parent;
        }
        return false;
    }

    private bool Blocked(Vector3 position)
    {
        float clearance = fleeing ? .17f : BodyRadius;
        if (position.x < floor.min.x + clearance || position.x > floor.max.x - clearance ||
            position.z < floor.min.z + clearance || position.z > floor.max.z - clearance)
            return true;

        float surface = herbs.LizardGroundHeight(position, floor.max.y);
        var center = new Vector3(position.x, surface + .18f, position.z);
        var extents = new Vector3(clearance, .165f, clearance);
        var envelope = new Bounds(center, extents * 2f);
        foreach (var bounds in scenery)
            if (envelope.Intersects(bounds)) return true;

        int count = Physics.OverlapBoxNonAlloc(center, extents, overlaps, Quaternion.identity,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var hit = overlaps[i];
            if (hit == gardenFloor || herbs.IsCultivationSurface(hit) || hit == recentTail || IsBush(hit.transform) || IsPlayer(hit.transform) || hit.bounds.max.y <= surface + .015f)
                continue;
            return true;
        }
        return count == overlaps.Length;
    }

    private static Bounds FoliageBounds(Transform shrub)
    {
        var foliage = shrub.GetComponentsInChildren<Renderer>();
        var bounds = foliage.Length > 0 ? foliage[0].bounds : new Bounds(shrub.position, Vector3.one * .4f);
        foreach (var renderer in foliage) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }

    private bool RouteIntoBush()
    {
        foreach (var foliage in hidingBushes)
        {
            var center = foliage.center;
            center.y = floor.max.y + .004f;
            var candidates = new List<int>();
            for (int i = 0; i < open.Length; i++)
                if (open[i] && FlatDistance(Point(i), center) < 1.7f) candidates.Add(i);

            candidates.Sort((a, b) => FlatDistance(Point(a), center).CompareTo(FlatDistance(Point(b), center)));
            foreach (int candidate in candidates)
            {
                var approach = Point(candidate);
                // Aim slightly inside the visible foliage, using the side the lizard can reach.
                var destination = new Vector3(
                    Mathf.Clamp(approach.x, foliage.min.x + .07f, foliage.max.x - .07f), center.y,
                    Mathf.Clamp(approach.z, foliage.min.z + .07f, foliage.max.z - .07f));
                destination = Vector3.Lerp(destination, center, .24f);
                if (Blocked(destination) || !ClearApproach(approach, destination) || !SetRoute(candidate))
                    continue;
                hidingPoint = destination;
                route.Add(hidingPoint);
                return true;
            }
        }
        return false;
    }

    private bool ClearApproach(Vector3 start, Vector3 end)
    {
        int samples = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(start, end) / .05f));
        for (int sample = 1; sample <= samples; sample++)
            if (Blocked(Vector3.Lerp(start, end, sample / (float)samples))) return false;
        return true;
    }

    private bool SetRoute(int goal)
    {
        if (goal < 0) return false;
        var current = animal.transform.position;
        int start = NearestOpen(current);
        if (start < 0) return false;
        for (int i = 0; i < previous.Length; i++) previous[i] = -1;
        frontier.Clear();
        previous[start] = start;
        frontier.Enqueue(start);
        while (frontier.Count > 0 && previous[goal] < 0)
        {
            int cell = frontier.Dequeue();
            foreach (var step in Neighbors)
            {
                int x = cell % width + step.x;
                int z = cell / width + step.y;
                if (x < 0 || x >= width || z < 0 || z >= depth) continue;
                int next = z * width + x;
                if (!open[next] || previous[next] >= 0) continue;
                if (step.x != 0 && step.y != 0 &&
                    (!open[(cell / width) * width + x] || !open[z * width + cell % width])) continue;
                previous[next] = cell;
                frontier.Enqueue(next);
            }
        }
        if (previous[goal] < 0) return false;

        route.Clear();
        for (int cell = goal; cell != start; cell = previous[cell]) route.Add(Point(cell));
        if (start == goal || FlatDistance(current, Point(start)) > .18f)
            route.Add(Point(start));
        route.Reverse();
        routeIndex = 0;
        routeGoal = goal;
        return true;
    }

    private int NearestOpen(Vector3 position)
    {
        int result = -1;
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < open.Length; i++)
        {
            if (!open[i]) continue;
            float distance = FlatDistance(position, Point(i));
            if (distance >= nearest) continue;
            nearest = distance;
            result = i;
        }
        return result;
    }

    private Vector3 Point(int cell) => new Vector3(
        floor.min.x + (cell % width + .5f) * CellSize, floor.max.y + .004f,
        floor.min.z + (cell / width + .5f) * CellSize);

    private bool PlayerNear(Vector3 point, float radius)
    {
        var view = Camera.main;
        if (!view) return false;
        var player = view.transform.position;
        return Contains(player) && Mathf.Abs(player.y - point.y) <= 2.35f &&
            FlatDistance(player, point) <= radius;
    }

    private bool Contains(Vector3 point) => point.x >= floor.min.x && point.x <= floor.max.x &&
        point.z >= floor.min.z && point.z <= floor.max.z;

    private static float FlatDistance(Vector3 first, Vector3 second) =>
        Vector2.Distance(new Vector2(first.x, first.z), new Vector2(second.x, second.z));

    private void EmitCrumbs(Vector3 origin)
    {
        if (!crumbs)
        {
            var effect = new GameObject("Herb Crumbs");
            effect.transform.SetParent(transform, false);
            crumbs = effect.AddComponent<ParticleSystem>();
            crumbs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = crumbs.main;
            main.startLifetime = .47f;
            main.startSize = new ParticleSystem.MinMaxCurve(.018f, .037f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(.46f, .68f, .20f), new Color(.85f, .69f, .28f));
            main.gravityModifier = .65f;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = crumbs.emission;
            emission.enabled = false;
            var shape = crumbs.shape;
            shape.enabled = false;
            var renderer = effect.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            renderer.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        }

        crumbs.transform.position = origin;
        for (int i = 0; i < 6; i++)
        {
            var velocity = Random.insideUnitSphere * .43f + Vector3.up * .72f;
            crumbs.Emit(new ParticleSystem.EmitParams
            {
                position = origin,
                velocity = velocity,
                rotation3D = Random.insideUnitSphere * 180f,
                angularVelocity3D = Random.insideUnitSphere * 270f
            }, 1);
        }
    }

    private void DropTail()
    {
        var skin = animal.GetComponentInChildren<SkinnedMeshRenderer>();
        var source = skin ? skin.sharedMesh : null;
        if (!source || !source.isReadable) return;
        var weights = source.boneWeights;
        if (weights.Length != source.vertexCount) return;

        var bones = skin.bones;
        var tailBones = new bool[bones.Length];
        for (int i = 0; i < bones.Length; i++)
            tailBones[i] = bones[i] && (bones[i].name == "DEF-tail.004" || bones[i].name == "DEF-tail.003" ||
                bones[i].name == "DEF-tail.002");

        var detached = new Mesh { name = "Detached Gecko Tail" };
        skin.BakeMesh(detached);
        var remaining = Instantiate(source);
        var vertices = detached.vertices;
        var cutBounds = new Bounds();
        bool hasTail = false;
        for (int sub = 0; sub < source.subMeshCount; sub++)
        {
            var triangles = source.GetTriangles(sub);
            var keep = new List<int>();
            var cut = new List<int>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                bool isTail = IsTip(weights[a], tailBones) && IsTip(weights[b], tailBones) &&
                    IsTip(weights[c], tailBones);
                var destination = isTail ? cut : keep;
                destination.Add(a);
                destination.Add(b);
                destination.Add(c);
                if (!isTail) continue;
                if (!hasTail) cutBounds = new Bounds(skin.transform.TransformPoint(vertices[a]), Vector3.zero);
                hasTail = true;
                cutBounds.Encapsulate(skin.transform.TransformPoint(vertices[a]));
                cutBounds.Encapsulate(skin.transform.TransformPoint(vertices[b]));
                cutBounds.Encapsulate(skin.transform.TransformPoint(vertices[c]));
            }
            remaining.SetTriangles(keep, sub, false);
            detached.SetTriangles(cut, sub, false);
        }

        if (!hasTail)
        {
            Destroy(detached);
            Destroy(remaining);
            Debug.LogWarning("Gecko tail could not be separated from its skin.", this);
            return;
        }

        float length = Mathf.Max(cutBounds.size.x, cutBounds.size.z);
        float pickupScale = Mathf.Min(.62f, .56f / Mathf.Max(length, .001f));
        var pickupSize = cutBounds.size * pickupScale;
        var pose = skin.transform.localToWorldMatrix;
        var normals = detached.normals;
        var tangents = detached.tangents;
        for (int i = 0; i < vertices.Length; i++)
        {
            vertices[i] = (pose.MultiplyPoint3x4(vertices[i]) - cutBounds.center) * pickupScale;
            if (i < normals.Length) normals[i] = skin.transform.TransformDirection(normals[i]);
            if (i < tangents.Length)
            {
                var tangent = skin.transform.TransformDirection(tangents[i]);
                tangents[i] = new Vector4(tangent.x, tangent.y, tangent.z, tangents[i].w);
            }
        }
        detached.vertices = vertices;
        detached.normals = normals;
        detached.tangents = tangents;
        detached.bounds = new Bounds(Vector3.zero, pickupSize);
        pickupMeshes.Add(detached);
        var skinBounds = skin.localBounds;
        skin.sharedMesh = shortenedBody = remaining;
        skin.localBounds = skinBounds;

        var tail = new GameObject("Lizard Tail");
        tail.transform.SetParent(transform, true);
        var drop = cutBounds.center;
        if (!Contains(drop) || Blocked(drop)) drop = animal.transform.position;
        drop.y = herbs.LizardGroundHeight(drop, floor.max.y) + pickupSize.y * .5f + .11f;
        tail.transform.position = drop;
        tail.AddComponent<MeshFilter>().sharedMesh = detached;
        tail.AddComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
        var collider = tail.AddComponent<BoxCollider>();
        collider.size = Vector3.Max(pickupSize, Vector3.one * .025f);
        recentTail = collider;

        var body = tail.AddComponent<Rigidbody>();
        body.mass = .12f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.useGravity = true;
        body.velocity = Vector3.up * .6f;
        var grab = tail.AddComponent<XRGrabInteractable>();
        grab.useDynamicAttach = true;
        grab.forceGravityOnDetach = true;
        MaterialStorageSlot.BindHarvest(tail, "lizard_tail", tail.transform);
    }

    private static bool IsTip(BoneWeight weight, bool[] tailBones) =>
        (tailBones[weight.boneIndex0] ? weight.weight0 : 0) + (tailBones[weight.boneIndex1] ? weight.weight1 : 0) +
        (tailBones[weight.boneIndex2] ? weight.weight2 : 0) + (tailBones[weight.boneIndex3] ? weight.weight3 : 0) > .65f;

    private void OnDestroy()
    {
        if (crumbs)
        {
            var material = crumbs.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            if (material) Destroy(material);
        }
        if (shortenedBody) Destroy(shortenedBody);
        foreach (var mesh in pickupMeshes) Destroy(mesh);
    }
}
