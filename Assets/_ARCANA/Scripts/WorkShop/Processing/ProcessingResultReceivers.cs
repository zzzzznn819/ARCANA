using System;
using System.Collections.Generic;
using UnityEngine;

public interface IProcessingResultReceiver
{
    bool TryReceive(B1CutResult result, Vector3 releaseCenter);
    bool RejectContaminated(B1CutResult result, Vector3 releaseCenter);
}

public static class ProcessingResultReceivers
{
    private static readonly List<IProcessingResultReceiver> receivers = new List<IProcessingResultReceiver>();
    public static event Func<B1CutResult, Bounds, bool> ContaminatedReleased;

    public static void Register(IProcessingResultReceiver receiver)
    {
        if (!receivers.Contains(receiver))
            receivers.Add(receiver);
    }

    public static void Unregister(IProcessingResultReceiver receiver) => receivers.Remove(receiver);

    public static bool AllowFlight(B1CutResult result, Vector3 center)
    {
        foreach (var receiver in receivers)
            if (receiver is Cauldron pot && pot.AllowFlight(result, center)) return true;
        return false;
    }

    public static bool TryReceive(B1CutResult result, Vector3 center, IProcessingResultReceiver ignored = null)
    {
        if (result.IsContaminated)
            return false;

        for (int i = 0; i < receivers.Count; i++)
        {
            var receiver = receivers[i];
            if (!ReferenceEquals(receiver, ignored) && receiver.TryReceive(result, center))
                return true;
        }
        return false;
    }

    public static bool RejectContaminated(B1CutResult result, Bounds bounds)
    {
        foreach (var receiver in receivers)
            if (receiver.RejectContaminated(result, bounds.center))
                return true;

        if (ContaminatedReleased != null)
            foreach (Func<B1CutResult, Bounds, bool> reject in ContaminatedReleased.GetInvocationList())
                if (reject(result, bounds))
                    return true;

        return MaterialStorageSlot.RejectContaminated(result, bounds.center);
    }
}
