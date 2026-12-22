using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public sealed class HerbGarden : MonoBehaviour
{
    [Serializable]
    public sealed class Crop
    {
        public GameObject packet;
        public string storageItemId;
        public GameObject[] stages;
        public Vector2 waterRange;
    }

    [Serializable]
    public sealed class Plot
    {
        public Transform anchor;
        public Collider surface;
        [NonSerialized] public Crop crop;
        [NonSerialized] public GameObject visual;
        [NonSerialized] public GameObject gauge;
        [NonSerialized] public Vector3[] soilVertices;
        [NonSerialized] public int[] soilTriangles;
        [NonSerialized] public Transform fill;
        [NonSerialized] public MeshRenderer fillRenderer;
        [NonSerialized] public float water, lastWater, elapsed;
        [NonSerialized] public int stage;
        [NonSerialized] public Condition condition;
    }

    public enum Condition { Empty, Waiting, Growing, Ready, Rotten }
    [SerializeField] private Crop[] crops;
    [SerializeField] private Plot[] plots;
    [SerializeField] private GameObject wateringCan;
    [SerializeField] private Transform nozzle;
    [SerializeField] private Collider[] toolShelves;
    [SerializeField] private Collider toolFloor;
    [SerializeField, Min(.1f)] private float growthSeconds = 15f;
    [SerializeField, Min(.1f)] private float waterPerSecond = 1f;
    [SerializeField, Range(0, 90)] private float tiltDegrees = 40f;

    private readonly Dictionary<Collider, Plot> targets = new Dictionary<Collider, Plot>();
    private readonly List<Material> materials = new List<Material>();
    private readonly Vector3[] streamPoints = new Vector3[22];
    private readonly RaycastHit[] hits = new RaycastHit[48];
    [SerializeField] private AudioClip plantingSound;
    [SerializeField] private AudioClip harvestSound;
    [SerializeField] private AudioClip wateringSound;
    private AudioSource wateringAudio;
    private XRGrabInteractable canGrab;
    private readonly List<ToolHome> toolHomes = new List<ToolHome>();

    private sealed class ToolHome
    {
        public XRGrabInteractable grab;
        public Rigidbody body;
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 localScale;
        public int releaseFrame = -1;
        public bool returnRequested;
    }
    private LineRenderer waterLine;
    private ParticleSystem droplets;
    private ParticleSystem splashes;
    private Material glow, barBack, barGreen, barBlue, barRed;
    private float effectTime;

    public void Configure(Crop[] kinds, Plot[] soil, GameObject can, Transform spout)
    {
        crops = kinds;
        plots = soil;
        wateringCan = can;
        nozzle = spout;
    }

    private void Start()
    {
        var gaugeShader = Resources.Load<Shader>("Garden/WaterGaugeXR");
        barBack = Material(gaugeShader, new Color(.10f, .12f, .13f));
        barGreen = Material(gaugeShader, new Color(.25f, .78f, .36f));
        barBlue = Material(gaugeShader, new Color(.18f, .64f, 1f));
        barRed = Material(gaugeShader, new Color(1f, .22f, .15f));
        glow = Material(Resources.Load<Shader>("Garden/MushroomHarvestOutline"), new Color(2.5f, 1.4f, .2f));
        IndexSoilMeshes();
        foreach (var plot in plots)
            targets.Add(plot.surface, plot);

        foreach (var kind in crops)
        {
            var grab = MakeToolGrabbable(kind.packet);
            grab.activated.AddListener(args => TrySow(kind, grab, args));
        }
        canGrab = MakeToolGrabbable(wateringCan);
        BuildWaterEffect();
        if (wateringSound)
        {
            var audioObject = new GameObject("Watering audio");
            audioObject.transform.SetParent(nozzle, false);
            wateringAudio = audioObject.AddComponent<AudioSource>();
            wateringAudio.clip = wateringSound;
            wateringAudio.playOnAwake = false;
            wateringAudio.loop = true;
            wateringAudio.spatialBlend = 1f;
            wateringAudio.minDistance = .5f;
            wateringAudio.maxDistance = 8f;
            wateringAudio.volume = .7f;
        }
    }

    private void OnDisable()
    {
        if (wateringAudio) wateringAudio.Stop();
    }

    private void OnDestroy()
    {
        if (wateringAudio) Destroy(wateringAudio.gameObject);
        foreach (var material in materials)
            if (material) Destroy(material);
    }

    private Material Material(Shader shader, Color color)
    {
        if (!shader) return null;
        var material = new Material(shader) { color = color };
        materials.Add(material);
        return material;
    }

    private void TrySow(Crop kind, XRGrabInteractable grab, ActivateEventArgs args)
    {
        if (!grab.isSelected) return;
        var hand = args.interactorObject.GetAttachTransform(grab);
        var origin = args.interactorObject is XRRayInteractor ray && ray.rayOriginTransform
            ? ray.rayOriginTransform : hand;
        if (!Trace(origin.position, origin.forward, 4f, kind.packet.transform, out var hit) ||
            !targets.TryGetValue(hit.collider, out var plot) || plot.condition != Condition.Empty)
            return;

        plot.crop = kind;
        plot.condition = Condition.Waiting;
        plot.water = 0;
        plot.elapsed = 0;
        SetStage(plot, 0);
        MakeGauge(plot);
        if (plantingSound) AudioSource.PlayClipAtPoint(plantingSound, plot.anchor.position, .75f);
    }

    private void Update()
    {
        var dt = Time.deltaTime;
        var wet = Pour(dt);
        foreach (var plot in plots)
        {
            switch (plot.condition)
            {
                case Condition.Waiting:
                    if (plot == wet)
                    {
                        plot.water += waterPerSecond * dt;
                        plot.lastWater = Time.time;
                        if (plot.water > plot.crop.waterRange.y)
                        {
                            plot.condition = Condition.Rotten;
                            plot.elapsed = 0f;
                        }
                    }
                    else if (plot.water >= plot.crop.waterRange.x && Time.time - plot.lastWater >= .35f)
                    {
                        plot.condition = Condition.Growing;
                        plot.elapsed = 0f;
                        plot.gauge.SetActive(false);
                    }
                    UpdateGauge(plot);
                    break;
                case Condition.Growing:
                    plot.elapsed += dt;
                    if (plot.elapsed >= growthSeconds)
                        Mature(plot);
                    else if (plot.stage == 0 && plot.elapsed >= growthSeconds * .45f)
                        SetStage(plot, 1);
                    break;
                case Condition.Rotten:
                    plot.elapsed += dt;
                    plot.visual.transform.localScale = Vector3.one * Mathf.Max(.01f, 1f - plot.elapsed / 1.5f);
                    UpdateGauge(plot);
                    if (plot.elapsed >= 1.5f) Clear(plot);
                    break;
            }
        }
    }

    private void IndexSoilMeshes()
    {
        var tiles = new List<MeshFilter>();
        foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var mesh in root.GetComponentsInChildren<MeshFilter>())
                if (mesh.sharedMesh && mesh.sharedMesh.isReadable && mesh.sharedMesh.name.StartsWith("Soil_Tile", StringComparison.Ordinal))
                    tiles.Add(mesh);

        foreach (var plot in plots)
        {
            MeshFilter closest = null;
            float best = float.PositiveInfinity;
            foreach (var tile in tiles)
            {
                var center = tile.transform.TransformPoint(tile.sharedMesh.bounds.center);
                var delta = center - plot.surface.bounds.center;
                delta.y = 0f;
                if (delta.sqrMagnitude >= best) continue;
                best = delta.sqrMagnitude;
                closest = tile;
            }

            if (!closest || best > .16f) continue;
            var vertices = closest.sharedMesh.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = closest.transform.TransformPoint(vertices[i]);
            plot.soilVertices = vertices;
            plot.soilTriangles = closest.sharedMesh.triangles;
        }
    }

    private static float SoilHeight(Plot plot, Vector3 position)
    {
        float highest = float.NegativeInfinity;
        var vertices = plot.soilVertices;
        var triangles = plot.soilTriangles;
        if (vertices != null)
        {
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var a = vertices[triangles[i]];
                var b = vertices[triangles[i + 1]] - a;
                var c = vertices[triangles[i + 2]] - a;
                var p = position - a;
                float determinant = b.x * c.z - b.z * c.x;
                if (Mathf.Abs(determinant) < .000001f) continue;
                float u = (p.x * c.z - p.z * c.x) / determinant;
                float v = (b.x * p.z - b.z * p.x) / determinant;
                if (u >= -.0001f && v >= -.0001f && u + v <= 1.0001f)
                    highest = Mathf.Max(highest, a.y + u * b.y + v * c.y);
            }
        }
        return float.IsNegativeInfinity(highest) ? plot.surface.bounds.max.y - .065f : highest;
    }

    public bool IsCultivationSurface(Collider item)
    {
        foreach (var plot in plots)
            if (plot.surface == item) return true;
        return false;
    }

    private static Vector3 PlantingPoint(Plot plot)
    {
        var center = plot.anchor.position;
        center.y = SoilHeight(plot, center);
        var best = center;
        var bounds = plot.surface.bounds;
        float xStep = Mathf.Min(.085f, bounds.extents.x * .23f);
        float zStep = Mathf.Min(.085f, bounds.extents.z * .23f);
        for (int x = -3; x <= 3; x++)
        for (int z = -3; z <= 3; z++)
        {
            var point = center + new Vector3(x * xStep, 0f, z * zStep);
            point.y = SoilHeight(plot, point);
            if (point.y - (point - center).sqrMagnitude * .20f >
                best.y - (best - center).sqrMagnitude * .20f) best = point;
        }
        return best;
    }

    private void SetStage(Plot plot, int stage)
    {
        if (plot.visual) Destroy(plot.visual);
        var root = new GameObject("Herb Stage " + (stage + 1));
        root.transform.SetParent(plot.anchor, false);
        root.transform.position = PlantingPoint(plot);
        var model = Instantiate(plot.crop.stages[stage], root.transform);
        var bounds = BoundsOf(model);
        model.transform.position += root.transform.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        bool beet = plot.crop.packet && plot.crop.packet.name.IndexOf("Beet", StringComparison.OrdinalIgnoreCase) >= 0;
        // The bulb's middle is about 28% of the mature model height, measured from the taproot tip.
        float depth = beet && stage > 0 ? bounds.size.y * (stage == 2 ? .28f : .30f) :
            Mathf.Min(stage == 0 ? .065f : .045f, bounds.size.y * .23f);
        model.transform.position -= Vector3.up * depth;
        plot.visual = root;
        plot.stage = stage;
    }

    private void Mature(Plot plot)
    {
        SetStage(plot, 2);
        plot.condition = Condition.Ready;
        var crop = plot.visual;
        var outline = MushroomGreenhouse.MakeOutline(crop.transform, crop.transform.GetChild(0), glow);
        outline.SetActive(true);
        var grab = MakeGrabbable(crop);
        MaterialStorageSlot.BindHarvest(crop, plot.crop.storageItemId, crop.transform.GetChild(0));
        grab.selectEntered.AddListener(_ =>
        {
            if (plot.visual != crop) return;
            outline.SetActive(false);
            crop.transform.SetParent(null, true);
            harvested.Add(grab);
            if (harvestSound) AudioSource.PlayClipAtPoint(harvestSound, crop.transform.position, .75f);
            plot.visual = null;
            Clear(plot);
        });
    }

    private readonly List<XRGrabInteractable> harvested = new List<XRGrabInteractable>();

    public void CollectLizardFood(List<GameObject> result)
    {
        result.Clear();
        foreach (var plot in plots)
            if (plot.visual && IsEdiblePlot(plot)) result.Add(plot.anchor.gameObject);

        harvested.RemoveAll(grab => !grab);
        foreach (var grab in harvested)
            if (IsDropped(grab)) result.Add(grab.gameObject);
    }

    public bool CanLizardEat(GameObject item)
    {
        if (!item) return false;
        foreach (var plot in plots)
            if (plot.anchor.gameObject == item) return plot.visual && IsEdiblePlot(plot);
        return harvested.Exists(grab => grab && grab.gameObject == item && IsDropped(grab));
    }

    public float LizardGroundHeight(Vector3 position, float ground)
    {
        foreach (var plot in plots)
        {
            if (!plot.surface) continue;
            var bounds = plot.surface.bounds;
            if (position.x >= bounds.min.x && position.x <= bounds.max.x &&
                position.z >= bounds.min.z && position.z <= bounds.max.z)
                ground = Mathf.Max(ground, SoilHeight(plot, position) + .004f);
        }
        return ground;
    }

    public bool ConsumeLizardFood(GameObject item)
    {
        if (!CanLizardEat(item)) return false;
        foreach (var plot in plots)
        {
            if (plot.anchor.gameObject != item) continue;
            Clear(plot);
            return true;
        }

        harvested.Remove(item.GetComponent<XRGrabInteractable>());
        Destroy(item);
        return true;
    }

    private static bool IsEdiblePlot(Plot plot) =>
        plot.condition == Condition.Waiting || plot.condition == Condition.Growing || plot.condition == Condition.Ready;

    private static bool IsDropped(XRGrabInteractable grab)
    {
        var body = grab.GetComponent<Rigidbody>();
        return !grab.isSelected && body && !body.isKinematic && body.velocity.sqrMagnitude < .09f;
    }

    private void Clear(Plot plot)
    {
        if (plot.visual) Destroy(plot.visual);
        if (plot.gauge) Destroy(plot.gauge);
        plot.visual = null;
        plot.gauge = null;
        plot.crop = null;
        plot.condition = Condition.Empty;
    }

    private void MakeGauge(Plot plot)
    {
        plot.gauge = new GameObject("Water amount");
        var t = plot.gauge.transform;
        t.SetParent(plot.anchor, false);
        t.localPosition = Vector3.up * Mathf.Max(.42f, BoundsOf(plot.visual).size.y + .15f);
        t.localScale = new Vector3(1.25f, 1.9f, 1f);
        Bar(t, "Track", Vector3.zero, new Vector3(.32f,.048f,.014f), barBack);
        var scale = plot.crop.waterRange.y * 1.18f;
        var lo = plot.crop.waterRange.x / scale;
        var hi = plot.crop.waterRange.y / scale;
        Bar(t, "Target", new Vector3(((lo + hi) * .5f - .5f) * .30f, .011f, -.009f),
            new Vector3((hi - lo) * .30f,.014f,.008f), barGreen);
        plot.fill = Bar(t, "Water received", new Vector3(-.15f,-.010f,-.01f),
            new Vector3(.001f,.016f,.009f), barBlue);
        plot.fillRenderer = plot.fill.GetComponent<MeshRenderer>();
        UpdateGauge(plot);
    }

    private void UpdateGauge(Plot plot)
    {
        var cam = Camera.main;
        var t = plot.gauge.transform;
        if (cam)
        {
            var away = t.position - cam.transform.position;
            if (away.sqrMagnitude > .001f) t.rotation = Quaternion.LookRotation(away, cam.transform.up);
        }
        float width = .30f * Mathf.Clamp01(plot.water / (plot.crop.waterRange.y * 1.18f));
        plot.fill.localPosition = new Vector3(-.15f + width * .5f, -.010f, -.01f);
        plot.fill.localScale = new Vector3(Mathf.Max(.001f, width), .016f, .009f);
        plot.fillRenderer.sharedMaterial = plot.condition == Condition.Rotten ? barRed :
            plot.water >= plot.crop.waterRange.x ? barGreen : barBlue;
    }

    private static Transform Bar(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.name = name;
        var t = obj.transform;
        t.SetParent(parent, false);
        t.localPosition = position;
        t.localScale = scale;
        Destroy(obj.GetComponent<Collider>());
        var mesh = obj.GetComponent<MeshRenderer>();
        mesh.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mesh.sharedMaterial = material;
        return t;
    }

    private void BuildWaterEffect()
    {
        var material = Material(Resources.Load<Shader>("Garden/WaterFlowXR"), Color.white);
        waterLine = new GameObject("Water stream").AddComponent<LineRenderer>();
        waterLine.transform.SetParent(transform, false);
        waterLine.sharedMaterial = material;
        waterLine.startColor = new Color(.55f,.85f,1f,.82f);
        waterLine.endColor = new Color(.32f,.68f,1f,.42f);
        waterLine.startWidth = .017f;
        waterLine.endWidth = .006f;
        waterLine.enabled = false;
        droplets = MakeParticles("Water droplets", material);
        splashes = MakeParticles("Water splashes", material);
    }

    private ParticleSystem MakeParticles(string name, Material material)
    {
        var obj = new GameObject(name);
        obj.transform.SetParent(transform, false);
        var system = obj.AddComponent<ParticleSystem>();
        var main = system.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = .17f;
        main.startSize = .027f;
        main.startColor = new Color(.45f, .79f, 1f, .8f);
        main.startSpeed = 0;
        var emission = system.emission;
        emission.enabled = false;
        var shape = system.shape;
        shape.enabled = false;
        obj.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        system.Play();
        return system;
    }

    private Plot Pour(float dt)
    {
        bool pouring = canGrab.isSelected && Vector3.Angle(Vector3.up, wateringCan.transform.up) >= tiltDegrees &&
            Vector3.Dot(nozzle.forward, Vector3.down) > .05f;
        waterLine.enabled = pouring;
        if (wateringAudio)
        {
            if (pouring && !wateringAudio.isPlaying) wateringAudio.Play();
            else if (!pouring && wateringAudio.isPlaying) wateringAudio.Stop();
        }
        if (!pouring) return null;

        streamPoints[0] = nozzle.position;
        var velocity = nozzle.forward * 1.05f;
        RaycastHit impact = default;
        int count = 1;
        for (int i = 1; i < streamPoints.Length; i++)
        {
            float time = i * .037f;
            var point = nozzle.position + velocity * time + Physics.gravity * (.5f * time * time);
            var segment = point - streamPoints[i - 1];
            if (Trace(streamPoints[i - 1], segment.normalized, segment.magnitude, wateringCan.transform, out impact))
            {
                streamPoints[count++] = impact.point;
                break;
            }
            streamPoints[count++] = point;
        }
        waterLine.positionCount = count;
        for (int i = 0; i < count; i++) waterLine.SetPosition(i, streamPoints[i]);
        effectTime += dt;
        if (effectTime >= .045f)
        {
            effectTime = 0;
            for (int i = 1; i < count; i += 3)
                droplets.Emit(new ParticleSystem.EmitParams
                {
                    position = streamPoints[i] + UnityEngine.Random.insideUnitSphere * .008f,
                    velocity = (streamPoints[i] - streamPoints[i - 1]).normalized * .30f
                }, 1);
            if (impact.collider)
                for (int i = 0; i < 4; i++)
                    splashes.Emit(new ParticleSystem.EmitParams
                    {
                        position = impact.point + impact.normal * .016f,
                        velocity = impact.normal * .25f + UnityEngine.Random.insideUnitSphere * .33f
                    }, 1);
        }
        return impact.collider && targets.TryGetValue(impact.collider, out var hitPlot) ? hitPlot : null;
    }

    private bool Trace(Vector3 origin, Vector3 direction, float length, Transform ignore, out RaycastHit nearest)
    {
        int count = Physics.RaycastNonAlloc(origin, direction, hits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = float.PositiveInfinity;
        nearest = default;
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (hit.distance >= best || hit.collider.transform.IsChildOf(ignore))
                continue;
            nearest = hit;
            best = hit.distance;
        }
        return nearest.collider;
    }

    // Only the reusable seed packets and watering can receive shelf return behavior.
    private XRGrabInteractable MakeToolGrabbable(GameObject obj)
    {
        var grab = MakeGrabbable(obj);
        if (toolShelves == null || toolShelves.Length == 0)
            return grab;

        var body = obj.GetComponent<Rigidbody>();
        grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        var home = new ToolHome
        {
            grab = grab,
            body = body,
            position = obj.transform.position,
            rotation = obj.transform.rotation,
            localScale = obj.transform.localScale
        };
        toolHomes.Add(home);
        grab.selectEntered.AddListener(_ => home.returnRequested = false);
        grab.selectExited.AddListener(_ =>
        {
            home.releaseFrame = Time.frameCount;
            home.returnRequested = AboveToolShelf(obj.transform.position) ||
                AboveToolShelf(body.position) || AboveToolShelf(body.worldCenterOfMass);
        });
        return grab;
    }

    private void FixedUpdate()
    {
        foreach (var home in toolHomes)
        {
            if (!home.grab || !home.body || home.grab.isSelected ||
                Time.frameCount <= home.releaseFrame)
                continue;
            if (!home.returnRequested && home.body.constraints == RigidbodyConstraints.FreezeAll)
                continue;

            var position = home.body.position;
            bool lostBelowFloor = toolFloor && position.y < toolFloor.bounds.min.y - .2f;
            if (!home.returnRequested && !lostBelowFloor &&
                !AboveToolShelf(position) && !AboveToolShelf(home.body.worldCenterOfMass))
                continue;

            home.returnRequested = false;
            home.body.velocity = Vector3.zero;
            home.body.angularVelocity = Vector3.zero;
            home.body.transform.localScale = home.localScale;
            home.body.transform.SetPositionAndRotation(home.position, home.rotation);
            home.body.position = home.position;
            home.body.rotation = home.rotation;
            home.body.constraints = RigidbodyConstraints.FreezeAll;
            Physics.SyncTransforms();
            home.body.Sleep();
        }
    }

    private bool AboveToolShelf(Vector3 center)
    {
        foreach (var shelf in toolShelves)
        {
            if (!shelf || !shelf.enabled || !shelf.gameObject.activeInHierarchy) continue;
            var bounds = shelf.bounds;
            if (center.y < bounds.max.y - .08f || center.y > bounds.max.y + .85f)
                continue;
            if (center.x >= bounds.min.x - .10f && center.x <= bounds.max.x + .10f &&
                center.z >= bounds.min.z - .10f && center.z <= bounds.max.z + .10f)
                return true;
        }
        return false;
    }

    private static XRGrabInteractable MakeGrabbable(GameObject obj)
    {
        if (!obj.GetComponentInChildren<Collider>())
        {
            var bounds = BoundsOf(obj);
            var collider = obj.AddComponent<BoxCollider>();
            collider.center = obj.transform.InverseTransformPoint(bounds.center);
            var size = bounds.size;
            var scale = obj.transform.lossyScale;
            collider.size = new Vector3(size.x / Mathf.Abs(scale.x), size.y / Mathf.Abs(scale.y), size.z / Mathf.Abs(scale.z));
        }
        var body = obj.GetComponent<Rigidbody>();
        if (!body) body = obj.AddComponent<Rigidbody>();
        var grab = obj.GetComponent<XRGrabInteractable>();
        if (!grab) grab = obj.AddComponent<XRGrabInteractable>();
        grab.useDynamicAttach = true;
        grab.movementType = XRBaseInteractable.MovementType.Kinematic;
        body.mass = .15f;
        body.isKinematic = false;
        body.useGravity = true;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        body.constraints = RigidbodyConstraints.FreezeAll;
        grab.forceGravityOnDetach = true;
        grab.throwVelocityScale = 1f;
        grab.selectEntered.AddListener(_ => body.constraints = RigidbodyConstraints.None);
        return grab;
    }

    public static Bounds BoundsOf(GameObject model)
    {
        var mesh = model.GetComponentsInChildren<Renderer>();
        var bounds = mesh[0].bounds;
        foreach (var renderer in mesh) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }
}
