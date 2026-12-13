using System;
using UnityEngine;

public enum PotionKind { Normal, Special }

[Serializable]
public class PotionRecipe
{
    public string[] ingredientIDs;
    public GameObject potionPrefab;
    [ColorUsage(false)] public Color liquidColor = Color.white;

    // The original recipe assets use the finished prefab as the identifier.
    public string PotionID => potionPrefab != null ? potionPrefab.name : string.Empty;
    public PotionKind Kind => ingredientIDs.Length == 3 ? PotionKind.Special : PotionKind.Normal;
}
