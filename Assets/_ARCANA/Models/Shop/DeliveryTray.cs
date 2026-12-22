using System.Collections.Generic;
using Arcana.Brewing;
using UnityEngine;

public class DeliveryTray : MonoBehaviour
{
    [Header("Order System")]
    public OrderManager orderManager;
    [SerializeField] private Material outlineMaterial;

    private static readonly Color OutlineColor = new Color(1f, .76f, .28f, 1f);
    private ProcessingGuideOutline outline;

    private void UpdateHighlight()
    {
        if (outlineMaterial == null || orderManager == null)
        {
            ClearHighlight();
            return;
        }
        foreach (var bottle in BottleContents.Filled)
        {
            if (bottle == null || bottle.gameObject.scene != gameObject.scene ||
                !bottle.TryGetComponent<PotionItem>(out var potion) ||
                !orderManager.MatchesActiveOrder(potion.potionType))
                continue;

            if (outline == null)
            {
                outline = new ProcessingGuideOutline(gameObject, outlineMaterial, null);
                outline.Apply(OutlineColor, .0025f, 1f);
            }
            return;
        }

        ClearHighlight();
    }

    private void OnDisable() => ClearHighlight();

    private void ClearHighlight()
    {
        outline?.Dispose();
        outline = null;
    }

    private readonly HashSet<Collider> overlaps = new HashSet<Collider>();
    private int lastCount;

    private void OnTriggerEnter(Collider other) => Track(other);

    // A bottle may become full or sealed while already overlapping the tray.
    private void OnTriggerStay(Collider other) => Track(other);

    private void Track(Collider other)
    {
        if (other.GetComponentInParent<PotionItem>() != null)
            overlaps.Add(other);
    }

    private void OnTriggerExit(Collider other) => overlaps.Remove(other);

    private void LateUpdate()
    {
        UpdateHighlight();
        int count = GetPotionCount();
        if (count == lastCount) return;
        lastCount = count;
        if (orderManager != null)
            orderManager.UpdateDeliveryButton();
    }

    public int GetPotionCount() => GetAllPotions().Count;

    public List<PotionItem> GetAllPotions()
    {
        overlaps.RemoveWhere(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);
        var potions = new List<PotionItem>();
        foreach (var collider in overlaps)
        {
            var potion = collider.GetComponentInParent<PotionItem>();
            if (potion != null && potion.CanDeliver && !potions.Contains(potion))
                potions.Add(potion);
        }
        return potions;
    }

    public void ClearTray()
    {
        overlaps.Clear();
        lastCount = 0;
        if (orderManager != null)
            orderManager.UpdateDeliveryButton();
    }
}
