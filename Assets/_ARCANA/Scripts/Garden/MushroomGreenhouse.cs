using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public sealed class MushroomGreenhouse : MonoBehaviour
{
    [Serializable]
    public sealed class Species
    {
        public string label;
        public string storageItemId;
        public GameObject model;
        public Vector2 temperature;
        public Vector2 humidity;

        public bool Accepts(float degrees, float percent) =>
            degrees >= temperature.x && degrees <= temperature.y &&
            percent >= humidity.x && percent <= humidity.y;
    }

    [Serializable]
    public sealed class Bed
    {
        public Transform anchor;
        [NonSerialized] public Species currentSpecies;
        [NonSerialized] public GameObject crop;
        [NonSerialized] public GameObject lastHarvest;
        [NonSerialized] public XRGrabInteractable grab;
        [NonSerialized] public GameObject outline;
        [NonSerialized] public float growth;
        [NonSerialized] public float cooldown;
    }

    [Serializable]
    public sealed class Dial
    {
        public XRSimpleInteractable target;
        public Transform wheel;
        private IXRSelectInteractor hand;
        private Quaternion previous;
        private bool sampled;
        private Vector2 previousRadial;
        private bool hadRadial;
        private Quaternion rest;
        private float clickTravel;
        private float nextClickTime;

        public void Bind()
        {
            rest = wheel.localRotation;
            // Direct interactors need a physics body for their overlap callbacks.
            if (!target.TryGetComponent<Rigidbody>(out var body))
            {
                body = target.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
            }
            target.selectEntered.AddListener(Begin);
            target.selectExited.AddListener(End);
        }

        public void Unbind()
        {
            if (!target) return;
            target.selectEntered.RemoveListener(Begin);
            target.selectExited.RemoveListener(End);
        }

        private void Begin(SelectEnterEventArgs args)
        {
            hand = args.interactorObject;
            sampled = false;
            hadRadial = false;
            clickTravel = 0f;
        }

        private void End(SelectExitEventArgs args)
        {
            if (hand == args.interactorObject) hand = null;
        }

        public float ReadDelta()
        {
            if (hand == null || hand is UnityEngine.Object obj && !obj)
                return 0f;
            var attach = hand.GetAttachTransform(target);
            if (!attach) return 0f;
            var orientation = attach.rotation;
            var frame = target.transform;
            var point = attach.position;
            if (hand is XRRayInteractor ray && ray.rayOriginTransform)
            {
                var origin = ray.rayOriginTransform;
                var plane = new Plane(frame.forward, frame.position);
                var aim = new Ray(origin.position, origin.forward);
                if (plane.Raycast(aim, out float distance)) point = aim.GetPoint(distance);
            }
            var local = frame.InverseTransformPoint(point);
            var radial = new Vector2(local.x, local.y);
            bool hasRadial = radial.sqrMagnitude >= .000625f &&
                radial.sqrMagnitude <= .0324f && Mathf.Abs(local.z) <= .18f;
            float sweep = hadRadial && hasRadial ? -Vector2.SignedAngle(previousRadial, radial) : 0f;
            previousRadial = radial;
            hadRadial = hasRadial;
            var delta = orientation * Quaternion.Inverse(previous);
            previous = orientation;
            if (!sampled)
            {
                sampled = true;
                return 0f;
            }

            // Project the controller's incremental twist onto the dial's face axis.
            float axis = Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), -frame.forward);
            float twist = Mathf.DeltaAngle(0, 2f * Mathf.Atan2(axis, delta.w) * Mathf.Rad2Deg);
            // Use the stronger gesture without double-counting a combined wrist and hand movement.
            if (Mathf.Abs(sweep) <= 35f && Mathf.Abs(sweep) > Mathf.Abs(twist)) return sweep;
            return twist;
        }

        public void PlayClick(AudioClip clip, float change, float interval)
        {
            if (!clip || change == 0f) return;
            clickTravel += change;
            if (Mathf.Abs(clickTravel) < interval || Time.unscaledTime < nextClickTime) return;

            clickTravel %= interval;
            nextClickTime = Time.unscaledTime + .12f;
            AudioSource.PlayClipAtPoint(clip, target.transform.position, .65f);
        }

        public void Show(float normalized) =>
            wheel.localRotation = rest * Quaternion.AngleAxis(Mathf.Lerp(130f, -130f, normalized), Vector3.forward);
    }

    [SerializeField] private Species[] species;
    [SerializeField] private Bed[] beds;
    [SerializeField] private Dial temperatureDial;
    [SerializeField] private Dial humidityDial;
    [SerializeField] private TextMesh readout;
    [SerializeField] private AudioClip dialClickSound;
    [SerializeField] private AudioClip harvestSound;
    [Range(10, 35)] public float temperature = 17f;
    [Range(40, 100)] public float humidity = 65f;
    [Min(.1f)] public float matureScale = 1.6f;
    [Min(.1f)] public float growthSeconds = 10f;
    [Min(.1f)] public float wiltSeconds = 2.5f;
    [Min(0)] public float regrowDelay = 4f;

    private Material glow;
    private Material displayMaterial;
    private string displayed;

    public void Configure(Species[] kinds, Bed[] logs, Dial temperatureControl, Dial humidityControl, TextMesh screen)
    {
        species = kinds;
        beds = logs;
        temperatureDial = temperatureControl;
        humidityDial = humidityControl;
        readout = screen;
        UpdateReadout();
    }

    private void Start()
    {
        var font = Resources.Load<Font>("Garden/NotoSansCJKtc-Regular");
        foreach (var text in GetComponentsInChildren<TextMesh>(true))
        {
            if (!font || text.font == font) continue;
            text.font = font;
            text.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }
        var textShader = Resources.Load<Shader>("Garden/ClimatePanelText");
        if (font && textShader)
        {
            displayMaterial = new Material(textShader);
            readout.GetComponent<MeshRenderer>().sharedMaterial = displayMaterial;
            Font.textureRebuilt += RefreshDisplayAtlas;
            RefreshDisplayAtlas(font);
        }
        var outlineShader = Resources.Load<Shader>("Garden/MushroomHarvestOutline");
        if (outlineShader) glow = new Material(outlineShader);
        temperatureDial.Bind();
        humidityDial.Bind();
    }

    private void RefreshDisplayAtlas(Font font)
    {
        if (displayMaterial && font == readout.font)
            displayMaterial.mainTexture = font.material.mainTexture;
    }

    private void OnDestroy()
    {
        Font.textureRebuilt -= RefreshDisplayAtlas;
        if (displayMaterial) Destroy(displayMaterial);
        if (temperatureDial != null) temperatureDial.Unbind();
        if (humidityDial != null) humidityDial.Unbind();
        if (glow) Destroy(glow);
    }

    private void Update()
    {
        float previousTemperature = temperature;
        float previousHumidity = humidity;
        temperature = Mathf.Clamp(temperature + temperatureDial.ReadDelta() * 25f / 260f, 10f, 35f);
        humidity = Mathf.Clamp(humidity + humidityDial.ReadDelta() * 60f / 260f, 40f, 100f);
        temperatureDial.PlayClick(dialClickSound, temperature - previousTemperature, 1f);
        humidityDial.PlayClick(dialClickSound, humidity - previousHumidity, 2f);
        temperatureDial.Show(Mathf.InverseLerp(10f, 35f, temperature));
        humidityDial.Show(Mathf.InverseLerp(40f, 100f, humidity));
        foreach (var bed in beds) Advance(bed, Time.deltaTime);
        UpdateReadout();
    }

    private void Advance(Bed bed, float dt)
    {
        if (!bed.crop)
        {
            bed.cooldown = Mathf.Max(0, bed.cooldown - dt);
            if (bed.cooldown > 0 || bed.lastHarvest &&
                Vector3.Distance(bed.lastHarvest.transform.position, bed.anchor.position) < .25f)
                return;

            var candidate = ChooseSuitableSpecies();
            if (candidate == null)
                return;
            Spawn(bed, candidate);
        }

        bool suitable = bed.currentSpecies.Accepts(temperature, humidity);
        bed.growth = Mathf.MoveTowards(bed.growth, suitable ? 1f : 0f,
            dt / Mathf.Max(.1f, suitable ? growthSeconds : wiltSeconds));
        if (!suitable && bed.growth <= 0f)
        {
            Destroy(bed.crop);
            bed.crop = null;
            return;
        }

        bed.crop.transform.localScale = Vector3.one * Mathf.Lerp(.035f, 1f, bed.growth);
        bool ready = suitable && bed.growth >= 1f;
        if (bed.grab.enabled != ready) bed.grab.enabled = ready;
        bed.outline.SetActive(ready);
    }

    private Species ChooseSuitableSpecies()
    {
        Species selected = null;
        int matches = 0;
        foreach (var kind in species)
        {
            if (kind.Accepts(temperature, humidity) && UnityEngine.Random.Range(0, ++matches) == 0)
                selected = kind;
        }
        return selected;
    }

    private void Spawn(Bed bed, Species kind)
    {
        var crop = new GameObject(kind.label + " Mushroom");
        crop.transform.SetParent(bed.anchor, false);
        var visual = Instantiate(kind.model, crop.transform);
        visual.transform.localScale *= Mathf.Max(.1f, matureScale);
        var renderers = visual.GetComponentsInChildren<Renderer>();
        var bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        var center = crop.transform.InverseTransformPoint(bounds.center);
        var size = bounds.size;

        var hitbox = crop.AddComponent<BoxCollider>();
        hitbox.center = center;
        hitbox.size = size;
        var body = crop.AddComponent<Rigidbody>();
        body.mass = .07f;
        body.useGravity = true;
        body.constraints = RigidbodyConstraints.FreezeAll;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        var grab = crop.AddComponent<XRGrabInteractable>();
        grab.enabled = false;
        grab.movementType = XRBaseInteractable.MovementType.Kinematic;
        grab.useDynamicAttach = true;
        grab.forceGravityOnDetach = true;
        grab.throwVelocityScale = 1f;
        MaterialStorageSlot.BindHarvest(crop, kind.storageItemId, visual.transform);
        grab.selectEntered.AddListener(_ =>
        {
            if (bed.crop != crop) return;
            if (harvestSound) AudioSource.PlayClipAtPoint(harvestSound, crop.transform.position, .75f);
            bed.lastHarvest = crop;
            bed.crop = null;
            bed.cooldown = regrowDelay;
            bed.growth = 0f;
            bed.outline.SetActive(false);
            crop.transform.SetParent(null, true);
            body.constraints = RigidbodyConstraints.None;
        });

        bed.currentSpecies = kind;
        bed.crop = crop;
        bed.grab = grab;
        bed.growth = 0f;
        bed.outline = MakeOutline(crop.transform, visual.transform, glow);
    }

    public static GameObject MakeOutline(Transform parent, Transform visual, Material glow)
    {
        var frame = new GameObject("Harvest silhouette");
        frame.transform.SetParent(parent, false);
        if (glow)
        {
            foreach (var filter in visual.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (!mesh) continue;
                var outline = new GameObject("Outline - " + filter.name);
                outline.transform.SetParent(frame.transform, false);
                outline.transform.SetPositionAndRotation(filter.transform.position, filter.transform.rotation);
                outline.transform.localScale = filter.transform.lossyScale;
                outline.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = outline.AddComponent<MeshRenderer>();
                var materials = new Material[mesh.subMeshCount];
                for (int i = 0; i < materials.Length; i++) materials[i] = glow;
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                var properties = new MaterialPropertyBlock();
                properties.SetVector("_Center", mesh.bounds.center);
                renderer.SetPropertyBlock(properties);
            }
        }
        frame.SetActive(false);
        return frame;
    }

    private void UpdateReadout()
    {
        string text = $"Temperature {temperature:0.0} °C\nHumidity {humidity:0.0}%";
        if (displayed == text) return;
        displayed = text;
        readout.text = text;
    }
}
