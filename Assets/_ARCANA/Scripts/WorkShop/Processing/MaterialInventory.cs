using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class MaterialInventory : MonoBehaviour
{
    private readonly Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
    public event Action<string, int> CountChanged;

    public int GetCount(string itemId) =>
        !string.IsNullOrEmpty(itemId) && counts.TryGetValue(itemId, out int count) ? count : 0;

    public bool TryAdd(string itemId, int amount = 1)
    {
        if (string.IsNullOrWhiteSpace(itemId) || amount < 1)
            return false;

        int count = GetCount(itemId);
        if (count > int.MaxValue - amount)
            return false;

        SetCount(itemId, count + amount);
        return true;
    }

    public bool TryTake(string itemId)
    {
        int count = GetCount(itemId);
        if (count == 0)
            return false;

        SetCount(itemId, count - 1);
        return true;
    }

    private void SetCount(string itemId, int count)
    {
        if (count == 0)
            counts.Remove(itemId);
        else
            counts[itemId] = count;
        CountChanged?.Invoke(itemId, count);
    }
}