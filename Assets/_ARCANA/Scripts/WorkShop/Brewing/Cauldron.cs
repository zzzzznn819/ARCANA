using System.Collections.Generic;
using Arcana.Brewing;
using Arcana.Books;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;

[DefaultExecutionOrder(100)]
public class Cauldron : MonoBehaviour, IProcessingResultReceiver
{
    public enum BrewState { WaitingForIngredients, Preview, Stirring, ReadyToBottle, WaitingForWater, Filling, WaitingForBellows, Spoiled, Draining, Dispersing }

    [Header("Original recipes and reference point")]
    public List<PotionRecipe> recipes;
    public Transform potionSpawnPoint;

    [Header("Brewing")]
    [SerializeField] private CauldronLiquid liquid;
    [SerializeField] private XRGrabInteractable spoon;
    [SerializeField] private Transform spoonBowl;
    [SerializeField, Min(0.1f)] private float stirDuration = 3f;
    [Tooltip("Minimum horizontal spoon speed in metres per second.")]
    [SerializeField, Min(0.01f)] private float minimumStirSpeed = 0.09f;
    [SerializeField] private TMP_Text status;
    [Tooltip("Return these scene ingredients to the table after each batch.")]
    [SerializeField] private Ingredient[] reusableIngredients;

    [Header("Emptying the pot")]
    [SerializeField, Min(.5f)] private float drainSeconds = 1.8f;
    [SerializeField, Min(1f)] private float disperseSeconds = 2.2f;

    [Header("World space progress")]
    [SerializeField] private GameObject progressBar;
    [SerializeField] private Image progressFill;

    [Header("Brewing sounds")]
    [SerializeField] private AudioSource effectSource;
    [SerializeField] private AudioSource stirringSource;
    [SerializeField] private AudioClip splashClip;
    [SerializeField] private AudioClip stirringClip;
    [SerializeField] private AudioClip chimeClip;

    public BrewState State { get; private set; }
    public PotionRecipe CurrentRecipe { get; private set; }
    public CauldronLiquid Liquid => liquid;
    public float StirSeconds { get; private set; }
    public ClearingDrawer Drawer { get; private set; }
    internal bool CanPurge => isActiveAndEnabled && Drawer != null && !Emptying;
    internal bool NeedsPurge { get; private set; }
    public bool Spoiled => State == BrewState.Spoiled;
    private bool Emptying => State == BrewState.Draining || State == BrewState.Dispersing;
    private float elapsed;
    private BottleContents liftedBottle;
    public bool IsLocked => Emptying || Spoiled || State == BrewState.Stirring || State == BrewState.ReadyToBottle;

    private readonly HashSet<string> ingredients = new();
    private readonly Dictionary<Ingredient, Pose> supplies = new();
    private readonly List<Ingredient> consumed = new();
    private readonly List<Rigidbody> restocked = new();
    private Vector3 previousBowl;
    private bool tracking;
    private float stirVolume;
    private float stirSoundUntil;
    private int displayedTenths;

    private BrewTap tap;
    public HearthBellows Bellows { get; private set; }
    public bool NeedsBellows => State == BrewState.WaitingForBellows;
    private float fillTime;
    private bool watered;
    private Color fillColor;
    public bool NeedsWater => State == BrewState.WaitingForWater;
    public bool Filling => State == BrewState.Filling;

    public bool OpenTap()
    {
        if (!isActiveAndEnabled || !NeedsWater || tap == null || CurrentRecipe == null) return false;
        State = BrewState.Filling;
        fillTime = 0;
        tracking = false;
        status.text = "Adding water";
        fillColor = ActiveColor;
        tap.StartFlow();
        PlayEffect(splashClip);
        return true;
    }

    private void FillPot()
    {
        fillTime += Time.deltaTime;
        float t = Mathf.Clamp01(fillTime / tap.FillDuration);
        float level = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.13f, 1, t));
        if (CurrentRecipe != null) fillColor = ActiveColor;
        if (level > 0) liquid.Fill(fillColor, level);
        tap.Pour(t, liquid.Waterline - (1 - level) * liquid.Rise);
        if (t < 1) return;
        watered = true;
        tap.StopFlow();
        if (CurrentRecipe == null) MarkSpoiled();
        else StartPreview();
    }

    private void StartPreview()
    {
        tracking = false;
        fillColor = ActiveColor;
        liquid.Preview(fillColor);
        if (Bellows != null && !Bellows.Stoked)
        {
            State = BrewState.WaitingForBellows;
            status.text = Bellows.Strokes == 0 ? "Pump twice 0/2" : "Pump again 1/2";
            return;
        }
        State = BrewState.Preview;
        status.text = CurrentRecipe.Kind == PotionKind.Normal ? "Stir / add more" : "Stir to brew";
    }

    internal void BellowsPressed()
    {
        if (NeedsBellows) StartPreview();
    }

    private MagicBookPages codex;
    private Collider intake;
    private PotionRecipe sealedRecipe;
    public XRGrabInteractable Spoon => spoon;
    public float StirDuration => stirDuration;
    public Color ActiveColor => CurrentRecipe.FinalColor(codex);
    public PotionKind RequiredBottle => codex == null ? CurrentRecipe.Kind : CurrentRecipe.bottle;

    public void Bind(MagicBookPages book)
    {
        if (codex != null) codex.Changed -= RefreshKnowledge;
        codex = book;
        codex.Changed += RefreshKnowledge;
        intake = GetComponent<Collider>();
        recipes = book.pages.FindAll(p => p.IsRecipe).ConvertAll(p => p.recipe);
        RefreshKnowledge();
    }

    private void OnDestroy()
    {
        if (codex != null) codex.Changed -= RefreshKnowledge;
    }

    private void RefreshKnowledge()
    {
        if (codex == null || Emptying) return;
        if (CurrentRecipe != null && !codex.Known(CurrentRecipe)) ResetBatch();
        else if (sealedRecipe != null && codex.Known(sealedRecipe)) Evaluate();
    }

    // The workstations route released portions and bowl pours through the same receiver.
    public bool AllowFlight(B1CutResult portion, Vector3 center)
    {
        if (tap == null || IsLocked || !portion.IsRecipeIngredient ||
            portion.gameObject.scene != gameObject.scene) return false;
        float h = center.y - liquid.Waterline;
        return h >= -.2f && h <= 1.8f && liquid.InFootprint(center, 1.1f);
    }

    // Use the opening of the pot, not the wider rectangular trigger at the sides.
    private bool InsidePot(Vector3 center)
    {
        float h = center.y - liquid.Waterline;
        return h <= .15f && h >= -liquid.Depth && liquid.InFootprint(center);
    }

    public bool TryReceive(B1CutResult portion, Vector3 center)
    {
        if (codex == null || IsLocked || !portion.IsRecipeIngredient || portion.IsStored || portion.IsHeld ||
            portion.gameObject.scene != gameObject.scene || !intake.enabled) return false;
        if (tap != null ? !InsidePot(center) : (intake.ClosestPoint(center) - center).sqrMagnitude > .00001f)
            return false;
        var info = codex.Stored(portion.SourceItemId);
        if (info == null || info.method != portion.Method || !Accept(info.id)) return false;
        Destroy(portion.gameObject);
        return true;
    }

    public bool RejectContaminated(B1CutResult portion, Vector3 center) => false;

    private void OnTriggerStay(Collider other)
    {
        if (codex == null || (tap != null && !InsidePot(other.bounds.center))) return;
        var raw = other.GetComponentInParent<ProcessingHerb>();
        if (raw == null || raw.IsSeated || raw.GetComponent<XRGrabInteractable>().isSelected) return;
        var info = codex.Stored(raw.StorageItemId);
        if (info != null && info.method == ProcessingMethod.Unspecified && Accept(info.id))
            Destroy(raw.gameObject);
        else if (tap != null)
            raw.RejectFromCauldron();
    }

    private void Awake()
    {
        if (stirringSource != null) stirVolume = stirringSource.volume;
        tap = GetComponentInChildren<BrewTap>(true);
        Drawer = GetComponentInChildren<ClearingDrawer>(true);
        Bellows = GetComponentInChildren<HearthBellows>(true);
        if (spoon != null && spoonBowl != null && liquid != null)
        {
            var guide = spoon.gameObject.AddComponent<SpoonGrabTransformer>();
            guide.Fit(liquid.transform, spoonBowl, tap);
        }
        foreach (var item in reusableIngredients)
        {
            if (item == null) continue;
            // ProcessingTest uses real processed herbs and mushrooms. Keep the original
            // test props available in the standalone brewing scene.
            if (tap != null && codex?.Material(item.itemID) is MagicBookPages.MaterialInfo info &&
                info.method != ProcessingMethod.Unspecified)
            {
                item.gameObject.SetActive(false);
                continue;
            }
            supplies[item] = new Pose(item.transform.position, item.transform.rotation);
        }
        ResetBatch();
    }

    private void OnTriggerEnter(Collider other)
    {
        var item = other.GetComponentInParent<Ingredient>();
        if (item == null || !item.gameObject.activeInHierarchy) return;

        if (IsLocked)
        {
            // Do not consume or queue a late addition for the next recipe.
            if (supplies.ContainsKey(item)) ReturnToTable(item);
            return;
        }

        if (tap != null && codex?.Material(item.itemID) is MagicBookPages.MaterialInfo material &&
            material.method != ProcessingMethod.Unspecified) return;
        if (!Accept(item.itemID))
        {
            if (supplies.ContainsKey(item)) ReturnToTable(item);
            return;
        }
        if (supplies.ContainsKey(item))
        {
            consumed.Add(item);
            item.gameObject.SetActive(false);
        }
        else Destroy(item.gameObject);

    }

    private bool Accept(string id)
    {
        if (IsLocked || !ingredients.Add(id)) return false;
        PlayEffect(splashClip);
        Evaluate();
        return true;
    }

    private void Evaluate()
    {
        sealedRecipe = null;
        NeedsPurge = false;
        CurrentRecipe = recipes.Find(recipe => !string.IsNullOrEmpty(recipe.PotionID) &&
            recipe.ingredientIDs != null && ingredients.SetEquals(recipe.ingredientIDs));
        if (CurrentRecipe != null && codex != null && !codex.Known(CurrentRecipe))
        {
            sealedRecipe = CurrentRecipe;
            CurrentRecipe = null;
        }
        if (CurrentRecipe == null)
        {
            // Once the tap runs, keep the batch, even if a late ingredient
            // breaks the recipe. A sealed recipe can still be unlocked in the book.
            if (Drawer != null && (watered || Filling))
            {
                tracking = false;
                CancelDips();
                Bellows?.ResetFire();
                if (!Filling) MarkSpoiled();
                return;
            }
            State = BrewState.WaitingForIngredients;
            tracking = false;
            CancelDips();
            liquid.Hide();
            if (tap != null) tap.StopFlow();
            if (Bellows != null) Bellows.ResetFire();
            fillTime = 0;
            watered = false;
            NeedsPurge = sealedRecipe == null &&
                !recipes.Exists(r => ingredients.IsSubsetOf(r.ingredientIDs));
            status.text = sealedRecipe != null ? "Unlock in book" :
                !NeedsPurge ? "Add more" : Drawer != null ? "Use purge pill" : "Clear mix";
            return;
        }

        if (tap == null || watered) StartPreview();
        else if (!Filling)
        {
            State = BrewState.WaitingForWater;
            liquid.Hide();
            status.text = "Open tap";
        }
    }

    // Retain the scene's original button binding. It can clear incomplete or
    // invalid combinations, but may never lock, skip stirring, or spawn a bottle.
    public void BrewPotion()
    {
        if (State == BrewState.WaitingForIngredients && ingredients.Count > 0)
            ResetBatch();
    }

    private void LateUpdate()
    {
        // XRI applies pending throw velocity on the first LateUpdate after a
        // grabbed ingredient is re-enabled. Settle it after that deferred drop.
        foreach (var body in restocked)
            if (body != null && !body.isKinematic) StopMotion(body);
        restocked.Clear();

        if (Emptying)
        {
            EmptyPot();
            return;
        }
        if (Spoiled)
        {
            liquid.Apply(fillColor, false);
            return;
        }
        if (Filling)
        {
            FillPot();
            return;
        }
        if (CurrentRecipe == null || NeedsWater) return;
        if (NeedsBellows)
        {
            liquid.Apply(ActiveColor, false);
            return;
        }
        bool moving = State != BrewState.ReadyToBottle && IsStirring();
        liquid.Apply(ActiveColor, moving);
        if (moving) AdvanceStir();
        UpdateStirringSound(moving && State == BrewState.Stirring);
        CheckBottles();
    }

    private void PlayEffect(AudioClip clip)
    {
        if (effectSource != null && clip != null) effectSource.PlayOneShot(clip);
    }

    private void UpdateStirringSound(bool moving)
    {
        if (stirringSource == null || stirringClip == null) return;
        if (moving)
        {
            stirSoundUntil = Time.time + .28f;
            if (!stirringSource.isPlaying)
            {
                stirringSource.clip = stirringClip;
                stirringSource.loop = true;
                stirringSource.volume = 0f;
                stirringSource.Play();
            }
        }

        if (!stirringSource.isPlaying) return;
        bool audible = State == BrewState.Stirring && Time.time < stirSoundUntil;
        float fadeSeconds = audible ? .12f : .25f;
        stirringSource.volume = Mathf.MoveTowards(stirringSource.volume,
            audible ? stirVolume : 0f, stirVolume * Time.deltaTime / fadeSeconds);
        if (!audible && stirringSource.volume <= 0f) stirringSource.Stop();
    }

    private void StopStirringSound()
    {
        stirSoundUntil = 0f;
        if (stirringSource != null && stirringSource.isPlaying) stirringSource.Stop();
    }

    private void ShowProgress(bool visible)
    {
        if (progressBar != null) progressBar.SetActive(visible);
        if (progressFill == null) return;
        progressFill.fillAmount = 0f;
        if (visible) progressFill.color = ActiveColor;
    }

    private void OnDisable()
    {
        ProcessingResultReceivers.Unregister(this);
        if (liquid != null) liquid.StopDrainSound();
        StopStirringSound();
        if (progressBar != null) progressBar.SetActive(false);
    }

    private void OnEnable()
    {
        ProcessingResultReceivers.Register(this);
        if (State == BrewState.Stirring && progressBar != null)
            progressBar.SetActive(true);
    }

    private void AdvanceStir()
    {
        if (State == BrewState.Preview) ShowProgress(true);
        State = BrewState.Stirring;
        StirSeconds = Mathf.Min(StirSeconds + Time.deltaTime, stirDuration);
        if (progressFill != null) progressFill.fillAmount = StirSeconds / stirDuration;
        int tenths = Mathf.FloorToInt(StirSeconds * 10f);
        if (displayedTenths != tenths)
        {
            displayedTenths = tenths;
            status.SetText("Stir {0:1} / {1:1} s", StirSeconds, stirDuration);
        }

        if (StirSeconds < stirDuration) return;
        State = BrewState.ReadyToBottle;
        ShowProgress(false);
        liquid.Boil();
        PlayEffect(chimeClip);
    }

    private bool IsStirring()
    {
        Vector3 bowl = spoonBowl.position;
        bool inside = spoon.isSelected && liquid.Contains(bowl);
        Vector3 delta = bowl - previousBowl;
        previousBowl = bowl;
        delta.y = 0f;
        bool continuous = tracking && inside;
        tracking = inside;
        if (!continuous || Time.deltaTime <= 0f) return false;

        // Reject idle hand jitter, purely vertical travel and tracking jumps.
        float speed = delta.magnitude / Time.deltaTime;
        return speed >= minimumStirSpeed && speed <= 6f;
    }

    public bool CanFill(PotionKind kind) =>
        State == BrewState.ReadyToBottle && RequiredBottle == kind;

    private void CheckBottles()
    {
        var cue = BottleContents.Cue.None;
        var bottles = BottleContents.Held;
        for (int i = 0; i < bottles.Count; i++)
        {
            var step = bottles[i].SampleMouth(this);
            if (step == BottleContents.Cue.Filled)
            {
                BeginEmptying(bottles[i]);
                return;
            }
            // If both hands hold bottles, prioritize the one ready to lift.
            if (step > cue) cue = step;
        }

        if (State != BrewState.ReadyToBottle) return;
        bool normal = RequiredBottle == PotionKind.Normal;
        status.text = cue switch
        {
            BottleContents.Cue.WrongKind => normal ? "Use normal" : "Use special",
            BottleContents.Cue.Open => "Remove cork",
            BottleContents.Cue.Center => "Move to center",
            BottleContents.Cue.Lower => "Lower mouth",
            BottleContents.Cue.Retry => "Lift & dip again",
            BottleContents.Cue.Lift => "Lift bottle",
            _ => normal ? "Fill normal" : "Fill special"
        };
    }

    private void CancelDips()
    {
        var bottles = BottleContents.Held;
        for (int i = 0; i < bottles.Count; i++) bottles[i].CancelDip(this);
    }

    private void MarkSpoiled()
    {
        StopStirringSound();
        State = BrewState.Spoiled;
        NeedsPurge = true;
        status.text = sealedRecipe == null ? "Use purge pill" : "Unlock or purge";
    }

    internal bool TryPurge()
    {
        if (!CanPurge) return false;
        BeginEmptying(null);
        if (liquid.IsVisible) PlayEffect(splashClip);
        Drawer.PlaySmoke(liquid.IsVisible ? liquid.SurfaceY : liquid.Waterline, disperseSeconds);
        return true;
    }

    private void BeginEmptying(BottleContents bottle)
    {
        State = bottle == null ? BrewState.Dispersing : BrewState.Draining;
        liftedBottle = bottle;
        elapsed = 0;
        tracking = false;
        CancelDips();
        tap?.StopFlow();
        Bellows?.ResetFire();
        ShowProgress(false);
        StopStirringSound();
        if (liquid.IsVisible) liquid.BeginEmptying();
        status.text = bottle == null ? "Purging..." : "Draining...";
    }

    private void EmptyPot()
    {
        bool purge = State == BrewState.Dispersing;
        // A higher lift speeds up the fall slightly. Dropping the bottle
        // or lowering it again never reverses the flow or stalls a batch.
        float lift = liftedBottle == null ? 0 :
            Mathf.Clamp01((liftedBottle.MouthPosition.y - liquid.Waterline) / .6f);
        elapsed += Time.deltaTime * (1f + .35f * lift);
        float t = elapsed / Mathf.Max(.1f, purge ? disperseSeconds : drainSeconds);
        if (t >= 1) ResetBatch();
        else if (liquid.IsVisible) liquid.Empty(t, purge);
    }

    private void ResetBatch()
    {
        CancelDips();
        if (tap != null) tap.StopFlow();
        if (Bellows != null) Bellows.ResetFire();
        liftedBottle = null;
        Drawer?.StopSmoke();
        watered = false;
        fillTime = 0;
        State = BrewState.WaitingForIngredients;
        CurrentRecipe = null;
        sealedRecipe = null;
        ingredients.Clear();
        NeedsPurge = false;
        tracking = false;
        StirSeconds = 0f;
        displayedTenths = -1;
        StopStirringSound();
        ShowProgress(false);
        liquid.Hide();
        status.text = "Add ingredients";
        foreach (var item in consumed)
            if (item != null) ReturnToTable(item);
        consumed.Clear();
    }

    private void ReturnToTable(Ingredient item)
    {
        var pose = supplies[item];
        item.gameObject.SetActive(false);
        item.transform.SetPositionAndRotation(pose.position, pose.rotation);
        item.gameObject.SetActive(true);
        if (item.TryGetComponent(out Rigidbody body) && !body.isKinematic)
        {
            StopMotion(body);
            restocked.Add(body);
        }
    }

    private static void StopMotion(Rigidbody body)
    {
        body.velocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
    }
}
