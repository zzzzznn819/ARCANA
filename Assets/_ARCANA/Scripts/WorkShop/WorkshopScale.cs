using UnityEngine;

/// <summary>Marks a uniformly scaled station. Detached props and animation effects
/// need the same multiplier as the authored children of this root.</summary>
[DisallowMultipleComponent]
public sealed class WorkshopScale : MonoBehaviour
{
    public static float Factor(Component source)
    {
        var station = source.GetComponentInParent<WorkshopScale>();
        return station != null ? Mathf.Max(.001f, Mathf.Abs(station.transform.lossyScale.x)) : 1f;
    }

    // Awake runs while the item can still find the station. The player then
    // owns a free-standing rigidbody with the same world size as the display.
    public static T Dispense<T>(Component dispenser, T prefab, Transform grip) where T : Component
    {
        var station = dispenser.GetComponentInParent<WorkshopScale>();
        if (station == null)
            return Instantiate(prefab, grip.position, grip.rotation);

        var item = Instantiate(prefab, grip.position, grip.rotation, station.transform);
        item.transform.SetParent(null, true);
        return item;
    }
}
