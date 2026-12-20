using System;
using UnityEngine;

public enum PotionKind { Normal, Special }

[Serializable]
public class PotionRecipe
{
    public string[] ingredientIDs;
    public GameObject potionPrefab;
    [ColorUsage(false)] public Color liquidColor = Color.white;

    [Tooltip("新配方的固定識別碼。舊配方留空並沿用原 Prefab 名稱。")]
    public string id;
    public bool unlockedByDefault;
    public bool autoMix;
    public PotionKind bottle;
    public Color FinalColor(Arcana.Books.MagicBookPages book)
    {
        if (!autoMix || book == null) return liquidColor;
        Color mixed = Color.clear;
        for (int i = 0; i < ingredientIDs.Length; i++)
        {
            var item = book.Material(ingredientIDs[i]);
            if (item == null) return liquidColor;
            mixed = Color.Lerp(mixed, item.tint, i == 2 ? .38f : 1f / (i + 1));
        }
        mixed.a = 1;
        return mixed;
    }

    // The original recipe assets use the finished prefab as the identifier.
    public string PotionID => !string.IsNullOrEmpty(id) ? id : potionPrefab != null ? potionPrefab.name : string.Empty;
    public PotionKind Kind => ingredientIDs.Length == 3 ? PotionKind.Special : PotionKind.Normal;
}
