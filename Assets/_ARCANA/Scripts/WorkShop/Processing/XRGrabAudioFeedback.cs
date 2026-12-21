using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

[DisallowMultipleComponent]
[DefaultExecutionOrder(1000)]
public sealed class XRGrabAudioFeedback : MonoBehaviour
{
    public enum AudioCategory { Organic, Ceramic, Metal, WoodOrStone, CeramicShards }

    [Serializable]
    private sealed class SoundProfile
    {
        public AudioCategory category;
        public AudioClip pickUpClip;
        public AudioClip putDownClip;
        [Range(0f, 1f)] public float pickUpVolume = .48f;
        [Range(0f, 1f)] public float putDownVolume = .58f;
    }

    [Serializable]
    private sealed class CategoryOverride
    {
        public XRGrabInteractable item;
        public AudioCategory category;
    }

    private sealed class Released
    {
        public float Deadline;
        public Vector3? SurfacePoint;
    }

    [SerializeField] private XRInteractionManager interactionManager;
    [SerializeField] private Transform workshopRoot;
    [SerializeField] private SoundProfile[] profiles = Array.Empty<SoundProfile>();
    [SerializeField] private CategoryOverride[] categoryOverrides = Array.Empty<CategoryOverride>();
    [SerializeField, Range(0f, .12f)] private float pitchVariation = .035f;
    [SerializeField, Range(1f, 1.5f)] private float seatedVolumeMultiplier = 1.16f;
    [SerializeField, Min(.1f)] private float surfaceWait = 2.5f;

    private static readonly Dictionary<int, XRGrabAudioFeedback> scenes = new Dictionary<int, XRGrabAudioFeedback>();
    private readonly HashSet<XRGrabInteractable> observed = new HashSet<XRGrabInteractable>();
    private readonly Dictionary<XRGrabInteractable, Released> released = new Dictionary<XRGrabInteractable, Released>();
    private readonly List<XRGrabInteractable> finished = new List<XRGrabInteractable>();
    private readonly List<AudioSource> speakers = new List<AudioSource>();
    private bool listening;

    public int PickUpPlayCount { get; private set; }
    public int PutDownPlayCount { get; private set; }

    private void OnEnable()
    {
        if (scenes.TryGetValue(gameObject.scene.handle, out var other) && other != this)
            return;
        scenes[gameObject.scene.handle] = this;
        Connect();
    }

    private void Start()
    {
        if (scenes.TryGetValue(gameObject.scene.handle, out var owner) && owner == this)
            Connect();
    }

    private void Connect()
    {
        if (listening)
            return;
        if (interactionManager == null)
            interactionManager = FindFirstObjectByType<XRInteractionManager>();
        if (interactionManager == null)
            return;

        interactionManager.interactableRegistered += OnRegistered;
        interactionManager.interactableUnregistered += OnUnregistered;
        var registered = new List<IXRInteractable>();
        interactionManager.GetRegisteredInteractables(registered);
        foreach (IXRInteractable interactable in registered)
            Watch(interactable);
        listening = true;
    }

    private void OnDisable()
    {
        if (scenes.TryGetValue(gameObject.scene.handle, out var owner) && owner == this)
            scenes.Remove(gameObject.scene.handle);
        if (listening && interactionManager != null)
        {
            interactionManager.interactableRegistered -= OnRegistered;
            interactionManager.interactableUnregistered -= OnUnregistered;
        }
        foreach (var grab in observed)
            Unsubscribe(grab);
        observed.Clear();
        released.Clear();
        listening = false;
    }

    private void OnRegistered(InteractableRegisteredEventArgs args) => Watch(args.interactableObject);

    private void OnUnregistered(InteractableUnregisteredEventArgs args)
    {
        if (args.interactableObject is XRGrabInteractable grab && observed.Remove(grab))
            Unsubscribe(grab);
    }

    private void Watch(IXRInteractable interactable)
    {
        if (interactable is XRGrabInteractable grab && grab.gameObject.scene == gameObject.scene &&
            IsWorkshopItem(grab) && observed.Add(grab))
        {
            grab.firstSelectEntered.AddListener(PickedUp);
            grab.lastSelectExited.AddListener(ReleasedByPlayer);
        }
    }

    private bool IsWorkshopItem(XRGrabInteractable grab)
    {
        // Workshop items can become scene roots when held, dispensed, processed or broken.
        return workshopRoot == null || grab.transform.IsChildOf(workshopRoot) ||
               grab.TryGetComponent<ProcessingHerb>(out _) || grab.TryGetComponent<B1CutResult>(out _) ||
               grab.TryGetComponent<ProcessingBowl>(out _) || grab.TryGetComponent<BrokenBowlGroup>(out _) ||
               grab.TryGetComponent<WorkshopStationTool>(out _) || grab is Arcana.Brewing.EmptyBottle;
    }

    private void Unsubscribe(XRGrabInteractable grab)
    {
        if (grab == null)
            return;
        grab.firstSelectEntered.RemoveListener(PickedUp);
        grab.lastSelectExited.RemoveListener(ReleasedByPlayer);
    }

    private void PickedUp(SelectEnterEventArgs args)
    {
        var grab = (XRGrabInteractable)args.interactableObject;
        released.Remove(grab);
        if (args.interactorObject is XRBaseControllerInteractor)
            Play(grab, grab.transform.position, true, false);
    }

    private void ReleasedByPlayer(SelectExitEventArgs args)
    {
        var grab = (XRGrabInteractable)args.interactableObject;
        if (args.isCanceled || grab.isSelected || !(args.interactorObject is XRBaseControllerInteractor))
            return;

        released[grab] = new Released { Deadline = Time.time + surfaceWait };
        if (!grab.TryGetComponent<XRGrabAudioSurfaceContact>(out var contact))
            contact = grab.gameObject.AddComponent<XRGrabAudioSurfaceContact>();
        contact.Bind(grab);
    }

    internal static void TouchSurface(XRGrabInteractable grab, Vector3 point)
    {
        if (TryFind(grab, out var feedback) && feedback.released.TryGetValue(grab, out var release) &&
            !release.SurfacePoint.HasValue)
            release.SurfacePoint = point;
    }

    public static void ConfirmPlacement(XRGrabInteractable grab, Vector3 point)
    {
        if (TryFind(grab, out var feedback) && feedback.released.Remove(grab) && !ProcessingWasteBin.IsPendingDiscard(grab))
            feedback.Play(grab, point, false, true);
    }

    public static void CancelPlacement(XRGrabInteractable grab)
    {
        if (TryFind(grab, out var feedback))
            feedback.released.Remove(grab);
    }

    private static bool TryFind(XRGrabInteractable grab, out XRGrabAudioFeedback feedback)
    {
        feedback = null;
        return grab != null && scenes.TryGetValue(grab.gameObject.scene.handle, out feedback);
    }

    private void LateUpdate()
    {
        finished.Clear();
        foreach (var entry in released)
        {
            var grab = entry.Key;
            var release = entry.Value;
            if (grab == null || !grab.isActiveAndEnabled || grab.isSelected ||
                Time.time > release.Deadline || ProcessingWasteBin.IsPendingDiscard(grab))
                finished.Add(grab);
            else if (release.SurfacePoint.HasValue)
            {
                Play(grab, release.SurfacePoint.Value, false, false);
                finished.Add(grab);
            }
        }
        foreach (var grab in finished)
            released.Remove(grab);
    }

    private AudioCategory GetCategory(XRGrabInteractable grab)
    {
        foreach (var entry in categoryOverrides)
            if (entry.item == grab)
                return entry.category;
        if (grab.TryGetComponent<WorkshopStationTool>(out var stationTool))
            return stationTool.AudioCategory;
        if (grab.TryGetComponent<BrokenBowlGroup>(out _))
            return AudioCategory.CeramicShards;
        if (grab.TryGetComponent<ProcessingBowl>(out _))
            return AudioCategory.Ceramic;
        return AudioCategory.Organic;
    }

    private void Play(XRGrabInteractable grab, Vector3 position, bool pickup, bool seated)
    {
        if (profiles == null)
            return;
        var category = GetCategory(grab);
        var profile = Array.Find(profiles, item => item.category == category);
        if (profile == null)
            return;
        AudioClip clip = pickup ? profile.pickUpClip : profile.putDownClip;
        float volume = pickup ? profile.pickUpVolume : profile.putDownVolume;
        if (clip == null || volume <= 0f)
            return;

        AudioSource speaker = speakers.Find(source => !source.isPlaying);
        if (speaker == null)
        {
            // Keep playback on the scene service when a stored or discarded object disappears.
            speaker = ProcessingWorkstationAudio.Create(transform, "Grab Audio Voice", position);
            speakers.Add(speaker);
        }
        speaker.transform.position = position;
        speaker.clip = clip;
        speaker.pitch = 1f + UnityEngine.Random.Range(-pitchVariation, pitchVariation);
        speaker.volume = Mathf.Clamp01(volume * (seated ? seatedVolumeMultiplier : 1f));
        speaker.Play();
        if (pickup)
            PickUpPlayCount++;
        else
            PutDownPlayCount++;
    }
}
