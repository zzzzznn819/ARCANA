using UnityEngine;

public enum B1IngredientKind { Herb, Mushroom, Other }

[DisallowMultipleComponent]
[RequireComponent(typeof(ProcessingHerb))]
public sealed class B1Ingredient : MonoBehaviour
{
    [SerializeField] private string itemId;
    [SerializeField] private B1IngredientKind kind;
    [SerializeField] private Color cutColor = Color.white;

    [SerializeField] private Vector3 boardSnapEuler;
    [SerializeField] private Vector3 grindFragmentScale = Vector3.one;

    public Quaternion BoardPose => Quaternion.Euler(boardSnapEuler);
    public Vector3 GrindFragmentScale => grindFragmentScale;

    public string ItemId => itemId;
    public B1IngredientKind Kind => kind;
    public Color CutColor => cutColor;
}
