using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class CleanupManager : MonoBehaviour
{
    [SerializeField] private Shader worldTextShader;
    [SerializeField] private Font noticeFont;
    [SerializeField, Min(.1f)] private float contaminationMessageDuration = 2f;
    [SerializeField, Min(.1f)] private float cleanupCompletionDuration = 2f;

    private static readonly List<CleanupManager> active = new List<CleanupManager>();
    private readonly Dictionary<WorkshopWasteItem, int> pending = new Dictionary<WorkshopWasteItem, int>();
    private readonly Dictionary<int, int> remainingByBatch = new Dictionary<int, int>();
    private Material noticeMaterial;
    private int nextBatch;

    public int PendingCount => pending.Count;
    public int ActiveBatchCount => remainingByBatch.Count;
    public int CompletedBatchCount { get; private set; }

    private void OnEnable()
    {
        active.Add(this);
        Font.textureRebuilt += UpdateAtlas;
    }

    private void OnDisable()
    {
        active.Remove(this);
        Font.textureRebuilt -= UpdateAtlas;
    }

    private void OnDestroy()
    {
        if (noticeMaterial != null)
            Destroy(noticeMaterial);
    }

    private void UpdateAtlas(Font font)
    {
        if (font == noticeFont && noticeMaterial != null)
            noticeMaterial.mainTexture = font.material.mainTexture;
    }

    public static CleanupManager Find(Scene scene) =>
        active.Find(manager => manager.gameObject.scene == scene);

    public void TrackBatch(List<WorkshopWasteItem> items)
    {
        int batch = ++nextBatch;
        int count = 0;
        foreach (var item in items)
        {
            if (item == null || pending.ContainsKey(item))
                continue;
            pending.Add(item, batch);
            count++;
        }
        if (count > 0)
            remainingByBatch.Add(batch, count);
    }

    public void RecordDiscard(WorkshopWasteItem item, ProcessingPlacementFeedback feedback, Vector3 position)
    {
        if (item == null || !pending.TryGetValue(item, out int batch))
            return;

        pending.Remove(item);
        int left = remainingByBatch[batch] - 1;
        if (left > 0)
            remainingByBatch[batch] = left;
        else
        {
            remainingByBatch.Remove(batch);
            CompletedBatchCount++;
        }
        if (pending.Count == 0)
            Show(feedback, position, false, "Cleanup complete!", cleanupCompletionDuration);
    }

    public static void RejectContamination(ProcessingPlacementFeedback feedback, Vector3 position)
    {
        if (feedback == null)
            return;
        var manager = Find(feedback.gameObject.scene);
        if (manager != null)
            manager.Show(feedback, position, true, "Discard it and make a new batch.", manager.contaminationMessageDuration);
    }

    private void Show(ProcessingPlacementFeedback feedback, Vector3 position, bool rejected, string message, float seconds)
    {
        if (feedback == null || worldTextShader == null || noticeFont == null)
            return;
        if (noticeMaterial == null)
            noticeMaterial = new Material(worldTextShader) { mainTexture = noticeFont.material.mainTexture };
        feedback.ShowWorkshopNotice(position, rejected, message, seconds, noticeFont, noticeMaterial);
    }
}
