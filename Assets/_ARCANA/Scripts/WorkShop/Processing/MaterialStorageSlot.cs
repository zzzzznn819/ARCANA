using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;

public sealed class MaterialStorageSlot : XRSimpleInteractable
{
    public enum ReleaseResult { Outside, Rejected, Stored }

    [SerializeField] private MaterialInventory inventory;
    [SerializeField] private string itemId;
    [SerializeField] private BoxCollider depositZone;
    [SerializeField] private XRGrabInteractable ingredientPrefab;
    [SerializeField] private TextMesh countDisplay;
    [SerializeField] private ProcessingPlacementFeedback feedback;

    private static readonly List<MaterialStorageSlot> slots = new List<MaterialStorageSlot>();
    private readonly List<IXRInteractor> interactors = new List<IXRInteractor>();
    private XRBaseControllerInteractor pendingHand;
    private static readonly Vector3 FeedbackOffset = new Vector3(0f, .075f, .07f);

    public string ItemId => itemId;
    public int Count => inventory.GetCount(itemId);

    // Slot names match the English cabinet labels. Keep display names separate from recipe IDs.
    public static string MaterialName(Scene scene, string id)
    {
        foreach (var slot in slots)
            if (slot.gameObject.scene == scene && slot.itemId == id)
                return slot.name;

        // A standalone processing station may have no cabinet.
        if (string.IsNullOrWhiteSpace(id)) return "Material";
        return System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(id.Replace('_', ' '));
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        slots.Add(this);
        inventory.CountChanged += RefreshCount;
        RefreshCount(itemId, Count);
    }

    protected override void OnDisable()
    {
        slots.Remove(this);
        if (inventory != null)
            inventory.CountChanged -= RefreshCount;
        pendingHand = null;
        base.OnDisable();
    }

    // Garden harvests retain their originals; use the matching cabinet material definition.
    internal static void BindHarvest(GameObject item, string id, Transform model)
    {
        foreach (var slot in slots)
        {
            if (slot.gameObject.scene != item.scene || slot.itemId != id || slot.ingredientPrefab == null)
                continue;
            var definition = slot.ingredientPrefab.GetComponent<ProcessingHerb>();
            if (definition == null) return;
            if (!item.TryGetComponent<BoxCollider>(out _))
            {
                // Use the existing bounds when the Garden model owns child colliders.
                var bounds = HerbGarden.BoundsOf(model.gameObject);
                var box = item.AddComponent<BoxCollider>();
                box.center = item.transform.InverseTransformPoint(bounds.center);
                Vector3 scale = item.transform.lossyScale;
                box.size = new Vector3(bounds.size.x / Mathf.Abs(scale.x),
                    bounds.size.y / Mathf.Abs(scale.y), bounds.size.z / Mathf.Abs(scale.z));
            }
            if (!item.TryGetComponent<ProcessingHerb>(out var ingredient))
                ingredient = item.AddComponent<ProcessingHerb>();
            ingredient.ConfigureHarvest(id, model, definition);
            if (slot.ingredientPrefab.TryGetComponent<B1Ingredient>(out var processingDefinition))
            {
                if (!item.TryGetComponent<B1Ingredient>(out var processing))
                    processing = item.AddComponent<B1Ingredient>();
                processing.CopyDefinition(processingDefinition);
            }
            return;
        }
    }

    public static ReleaseResult ReceiveReleased(ProcessingHerb ingredient, Vector3 center)
    {
        var target = FindDepositSlot(ingredient.gameObject.scene, center);
        if (target == null)
            return ReleaseResult.Outside;

        bool accepted = target.itemId == ingredient.StorageItemId && target.inventory.TryAdd(target.itemId);
        if (target.feedback != null)
            target.feedback.ShowAbove(target.transform, FeedbackOffset, !accepted);
        return accepted ? ReleaseResult.Stored : ReleaseResult.Rejected;
    }

    public static bool RejectContaminated(B1CutResult result, Vector3 center)
    {
        var target = FindDepositSlot(result.gameObject.scene, center);
        if (target != null)
            CleanupManager.RejectContamination(target.feedback, target.transform.TransformPoint(FeedbackOffset));
        return target != null;
    }

    private static MaterialStorageSlot FindDepositSlot(Scene scene, Vector3 center)
    {
        MaterialStorageSlot target = null;
        float nearest = float.PositiveInfinity;
        foreach (MaterialStorageSlot slot in slots)
        {
            if (slot.gameObject.scene != scene || !slot.depositZone.enabled)
                continue;

            var zone = slot.depositZone;
            Vector3 local = zone.transform.InverseTransformPoint(center) - zone.center;
            Vector3 half = zone.size * .5f;
            if (Mathf.Abs(local.x) > half.x || Mathf.Abs(local.y) > half.y || Mathf.Abs(local.z) > half.z)
                continue;

            float distance = local.sqrMagnitude;
            if (distance < nearest)
            {
                target = slot;
                nearest = distance;
            }
        }

        return target;
    }

    public override bool IsSelectableBy(IXRSelectInteractor interactor) =>
        Count > 0 && ingredientPrefab != null && interactor is XRBaseControllerInteractor hand &&
        (hand is XRDirectInteractor || hand is XRRayInteractor) && !HandIsBusy(hand) && base.IsSelectableBy(interactor);

    protected override void OnSelectEntered(SelectEnterEventArgs args)
    {
        base.OnSelectEntered(args);
        if (args.interactorObject is XRBaseControllerInteractor hand && !HandIsBusy(hand))
            pendingHand = hand;
    }

    private void LateUpdate()
    {
        XRBaseControllerInteractor hand = pendingHand;
        pendingHand = null;
        if (hand == null || interactionManager == null || !interactorsSelecting.Contains(hand))
            return;

        bool withdraw = hand.isActiveAndEnabled && hand.xrController != null &&
                        hand.xrController.selectInteractionState.active && !HandIsBusy(hand);
        interactionManager.SelectExit((IXRSelectInteractor)hand, this);
        if (!withdraw || !inventory.TryTake(itemId))
            return;

        Transform attach = hand.GetAttachTransform(this);
        var instance = WorkshopScale.Dispense(this, ingredientPrefab, attach);
        instance.gameObject.name = gameObject.name;
        var ray = hand as XRRayInteractor;
        bool force = ray != null && ray.useForceGrab;
        try
        {
            if (ray != null)
                ray.useForceGrab = true;
            interactionManager.SelectEnter((IXRSelectInteractor)hand, instance);
        }
        finally
        {
            if (ray != null)
                ray.useForceGrab = force;
        }

        if (!hand.interactablesSelected.Contains(instance))
        {
            Destroy(instance.gameObject);
            inventory.TryAdd(itemId);
        }
    }

    private bool HandIsBusy(XRBaseControllerInteractor hand)
    {
        if (interactionManager == null)
            return true;

        interactionManager.GetRegisteredInteractors(interactors);
        foreach (var interactor in interactors)
        {
            if (!(interactor is XRBaseControllerInteractor other) ||
                (other != hand && (hand.xrController == null || other.xrController != hand.xrController)))
                continue;

            foreach (var selected in other.interactablesSelected)
                if (!ReferenceEquals(selected, this))
                    return true;
        }
        return false;
    }

    private void RefreshCount(string changedId, int count)
    {
        if (changedId == itemId && countDisplay != null)
            countDisplay.text = count.ToString();
    }
}
