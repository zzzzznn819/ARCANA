
using System.Collections.Generic;
using UnityEngine;

public class DeliveryTray : MonoBehaviour
{
    [Header("Order System")]
    public OrderManager orderManager;

    private HashSet<PotionItem> potions =
        new HashSet<PotionItem>();

    // ==================================
    // POTION ENTER TRAY
    // ==================================

    private void OnTriggerEnter(Collider other)
    {
        PotionItem potion =
            other.GetComponentInParent<PotionItem>();

        if (potion == null)
            return;

        if (potions.Add(potion))
        {
            UpdateTray();
            Debug.Log("Potion Added To Tray: " +
                      potion.potionType);
        }
    }

    // ==================================
    // POTION EXIT TRAY
    // ==================================

    private void OnTriggerExit(Collider other)
    {
        PotionItem potion =
            other.GetComponentInParent<PotionItem>();

        if (potion == null)
            return;

        if (potions.Remove(potion))
        {
            UpdateTray();
            Debug.Log("Potion Removed From Tray: " +
                      potion.potionType);
        }
    }

    // ==================================
    // UPDATE TRAY
    // ==================================

    private void UpdateTray()
    {
        potions.RemoveWhere(p => p == null);

        if (orderManager != null)
            orderManager.UpdateDeliveryButton();
    }

    // ==================================
    // GET POTION COUNT
    // ==================================

    public int GetPotionCount()
    {
        potions.RemoveWhere(p => p == null);

        return potions.Count;
    }

    // ==================================
    // GET ALL POTIONS
    // ==================================

    public List<PotionItem> GetAllPotions()
    {
        potions.RemoveWhere(p => p == null);

        return new List<PotionItem>(potions);
    }

    // ==================================
    // CLEAR TRAY
    // ==================================

    public void ClearTray()
    {
        potions.Clear();

        if (orderManager != null)
            orderManager.UpdateDeliveryButton();
    }
}
