using System.Collections.Generic;
using UnityEngine;

public class DeliveryTray : MonoBehaviour
{
    [Header("Order System")]
    public OrderManager orderManager;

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
