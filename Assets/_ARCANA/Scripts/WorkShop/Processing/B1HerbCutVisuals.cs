using System.Collections;
using UnityEngine;

/// <summary>Plays the board visuals for cuts already confirmed by the cutting system.</summary>
public sealed class B1HerbCutVisuals : MonoBehaviour
{
    private const int FinalCut = 3;

    [SerializeField] private GameObject intactHerb;
    [SerializeField] private GameObject[] cutStages = new GameObject[FinalCut];
    [SerializeField] private AnimationClip[] cutAnimations = new AnimationClip[FinalCut];
    [SerializeField] private GameObject choppedHerb;
    [SerializeField, Range(0.2f, 0.4f)] private float cutDuration = 0.3f;

    private int requestedCut;
    private int displayedCut;
    private Coroutine playback;

    public bool IsComplete => displayedCut == FinalCut;

    public void ApplyTint(Color tint) => Tint(gameObject, tint);

    public GameObject CopyFinishedVisual(Transform parent, Color tint, int extraPieces = 0)
    {
        GameObject copy = Instantiate(choppedHerb, parent, false);
        copy.SetActive(true);
        int originalCount = copy.transform.childCount;
        for (int i = 0; i < extraPieces && originalCount > 0; i++)
        {
            Transform slice = Instantiate(copy.transform.GetChild(i % originalCount), copy.transform, false);
            float angle = i * 2.39996f;
            slice.localPosition = new Vector3(Mathf.Cos(angle) * .026f, .012f + .002f * (i % 3), Mathf.Sin(angle) * .026f);
            slice.localScale *= .8f;
            slice.localRotation = Quaternion.Euler(74f + i % 3 * 5f, i * 51f, 0f);
        }
        // The detached result no longer inherits the station's animation scale.
        copy.transform.localScale *= WorkshopScale.Factor(this);
        Tint(copy, tint);
        return copy;
    }

    private static void Tint(GameObject root, Color tint)
    {
        var block = new MaterialPropertyBlock();
        foreach (Renderer mesh in root.GetComponentsInChildren<Renderer>(true))
        {
            mesh.GetPropertyBlock(block, 0);
            block.SetColor("_Color", tint);
            block.SetColor("_BaseColor", tint);
            mesh.SetPropertyBlock(block, 0);
        }
    }

    private void OnEnable()
    {
        ResetPresentation();
    }

    private void OnDisable()
    {
        StopPlayback();
    }

    /// <summary>Pass the cumulative number of confirmed cuts, from 1 to 3.</summary>
    public void PlayCut(int confirmedCut)
    {
        if (!isActiveAndEnabled || confirmedCut <= requestedCut || confirmedCut > FinalCut)
            return;

        requestedCut = confirmedCut;
        if (playback == null)
            playback = StartCoroutine(PlayQueuedCuts());
    }

    public void ResetPresentation()
    {
        StopPlayback();
        requestedCut = 0;
        displayedCut = 0;
        ShowStage(null, false);
    }

    [ContextMenu("Preview next cut (Play Mode)")]
    private void PreviewNextCut()
    {
        if (Application.isPlaying)
            PlayCut(requestedCut + 1);
    }

    private IEnumerator PlayQueuedCuts()
    {
        while (displayedCut < requestedCut)
        {
            AnimationClip clip = cutAnimations[displayedCut];
            ShowStage(cutStages[displayedCut], false);
            float duration = cutDuration;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                clip.SampleAnimation(gameObject, clip.length * elapsed / duration);
                yield return null;
            }

            clip.SampleAnimation(gameObject, clip.length);
            displayedCut++;
            if (displayedCut == FinalCut)
                ShowStage(null, true);
        }

        playback = null;
    }

    private void ShowStage(GameObject stage, bool finished)
    {
        intactHerb.SetActive(stage == null && !finished);
        foreach (GameObject piece in cutStages)
            piece.SetActive(piece == stage);
        choppedHerb.SetActive(finished);
    }

    private void StopPlayback()
    {
        if (playback == null)
            return;

        StopCoroutine(playback);
        playback = null;
    }
}
