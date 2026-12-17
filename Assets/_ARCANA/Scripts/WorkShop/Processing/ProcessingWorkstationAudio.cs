using UnityEngine;

internal static class ProcessingWorkstationAudio
{
    public static AudioSource Create(Transform station, string name, Vector3 position)
    {
        var emitter = new GameObject(name);
        emitter.transform.SetParent(station, false);
        emitter.transform.position = position;
        var source = emitter.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = 1f;
        source.maxDistance = 7f;
        source.dopplerLevel = 0f;
        return source;
    }
}
