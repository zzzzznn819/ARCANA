using UnityEngine;

[DisallowMultipleComponent]
public sealed class WorkshopWasteItem : MonoBehaviour
{
    public enum WasteKind { ContaminatedMaterial, BrokenCeramics }
    [SerializeField] private WasteKind kind;

    public WasteKind Kind => kind;

    public static WorkshopWasteItem Mark(GameObject root, WasteKind wasteKind)
    {
        var item = root.GetComponent<WorkshopWasteItem>();
        if (item == null)
            item = root.AddComponent<WorkshopWasteItem>();
        item.kind = wasteKind;
        return item;
    }
}
