using System.Collections.Generic;
using Arcana.Brewing;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;

[DefaultExecutionOrder(100)]
public class Cauldron : MonoBehaviour
{
    public enum BrewState { WaitingForIngredients, Preview, Stirring, ReadyToBottle }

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
    public bool IsLocked => State == BrewState.Stirring || State == BrewState.ReadyToBottle;

    private readonly HashSet<string> ingredients = new();
    private readonly Dictionary<Ingredient, Pose> supplies = new();
    private readonly List<Ingredient> consumed = new();
    private readonly List<Rigidbody> restocked = new();
    private Vector3 previousBowl;
    private bool tracking;
    private int displayedTenths;

    private void Awake()
    {
        foreach (var item in reusableIngredients)
            if (item != null)
                supplies[item] = new Pose(item.transform.position, item.transform.rotation);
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

        ingredients.Add(item.itemID);
        PlayEffect(splashClip);
        if (supplies.ContainsKey(item))
        {
            consumed.Add(item);
            item.gameObject.SetActive(false);
        }
        else Destroy(item.gameObject);

        CurrentRecipe = recipes.Find(recipe => recipe.potionPrefab != null &&
            recipe.ingredientIDs != null && ingredients.SetEquals(recipe.ingredientIDs));
        if (CurrentRecipe == null)
        {
            State = BrewState.WaitingForIngredients;
            tracking = false;
            CancelDips();
            liquid.Hide();
            status.text = "Clear mix";
            return;
        }

        State = BrewState.Preview;
        liquid.Preview(CurrentRecipe.liquidColor);
        status.text = CurrentRecipe.Kind == PotionKind.Normal ? "Stir / add more" : "Stir to brew";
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

        if (CurrentRecipe == null) return;
        bool moving = State != BrewState.ReadyToBottle && IsStirring();
        liquid.Apply(CurrentRecipe.liquidColor, moving);
        if (moving) AdvanceStir();
        SetStirringSound(moving && State == BrewState.Stirring);
        CheckBottles();
    }

    private void PlayEffect(AudioClip clip)
    {
        if (effectSource != null && clip != null) effectSource.PlayOneShot(clip);
    }

    private void SetStirringSound(bool moving)
    {
        if (stirringSource == null) return;
        if (!moving || stirringClip == null)
        {
            if (stirringSource.isPlaying) stirringSource.Stop();
            return;
        }
        if (stirringSource.isPlaying) return;
        stirringSource.clip = stirringClip;
        stirringSource.loop = true;
        stirringSource.Play();
    }

    private void ShowProgress(bool visible)
    {
        if (progressBar != null) progressBar.SetActive(visible);
        if (progressFill == null) return;
        progressFill.fillAmount = 0f;
        if (visible) progressFill.color = CurrentRecipe.liquidColor;
    }

    private void OnDisable()
    {
        SetStirringSound(false);
        if (progressBar != null) progressBar.SetActive(false);
    }

    private void OnEnable()
    {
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
        State == BrewState.ReadyToBottle && CurrentRecipe.Kind == kind;

    private void CheckBottles()
    {
        var cue = BottleContents.Cue.None;
        var bottles = BottleContents.Held;
        for (int i = 0; i < bottles.Count; i++)
        {
            var step = bottles[i].SampleMouth(this);
            if (step == BottleContents.Cue.Filled)
            {
                ResetBatch();
                return;
            }
            // If both hands hold bottles, prioritize the one ready to lift.
            if (step > cue) cue = step;
        }

        if (State != BrewState.ReadyToBottle) return;
        bool normal = CurrentRecipe.Kind == PotionKind.Normal;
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

    private void ResetBatch()
    {
        CancelDips();
        State = BrewState.WaitingForIngredients;
        CurrentRecipe = null;
        ingredients.Clear();
        tracking = false;
        StirSeconds = 0f;
        displayedTenths = -1;
        SetStirringSound(false);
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
