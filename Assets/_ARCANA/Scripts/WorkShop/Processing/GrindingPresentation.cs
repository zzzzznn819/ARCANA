using System.Collections.Generic;
using UnityEngine;

public sealed class GrindingPresentation : MonoBehaviour
{
    private const int HerbGrainCount = 18;
    [SerializeField, Range(20, 35)] private int mushroomCrumbCount = 28;

    [SerializeField] private Mesh herbGranule;
    [SerializeField] private Material gritMaterial;
    [SerializeField] private Mesh mushroomCrumb;
    [SerializeField] private Material mushroomFlesh;
    [SerializeField] private GameObject groundHerbPile;
    [SerializeField] private B1CutResult resultPrefab;

    private ProcessingHerb ingredient;
    private GameObject preview;
    private Transform[] pieces;
    private Transform powder;
    private Vector3 seat;
    private float radius;
    private B1IngredientKind kind;
    private bool UsesChunks => kind != B1IngredientKind.Herb;
    private Color tint;
    private string sourceId;
    private Vector3 shape;

    public void Begin(ProcessingHerb herb, Vector3 position, float seatingRadius)
    {
        Clear();
        ingredient = herb;
        var settings = herb.GetComponent<B1Ingredient>();
        kind = settings == null ? B1IngredientKind.Herb : settings.Kind;
        sourceId = settings == null ? herb.StorageItemId : settings.ItemId;
        tint = settings == null ? new Color(.54f, .84f, 1f) : settings.CutColor;
        shape = settings == null ? Vector3.one : settings.GrindFragmentScale;
        seat = position;
        float scale = WorkshopScale.Factor(this);
        radius = seatingRadius / scale;
        preview = new GameObject(kind == B1IngredientKind.Other ? "Grinding ingredient" :
            UsesChunks ? "Crushing mushroom" : "Grinding herb");
        preview.transform.SetPositionAndRotation(seat, Quaternion.identity);
        preview.transform.localScale = Vector3.one * scale;
        pieces = new Transform[UsesChunks ? mushroomCrumbCount : HerbGrainCount];

        for (int i = 0; i < pieces.Length; i++)
        {
            var piece = new GameObject("Fragment " + (i + 1));
            piece.transform.SetParent(preview.transform, false);
            piece.AddComponent<MeshFilter>().sharedMesh = UsesChunks ? mushroomCrumb : herbGranule;
            var renderer = piece.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = UsesChunks ? new[] { gritMaterial, mushroomFlesh } : new[] { gritMaterial };
            pieces[i] = piece.transform;
        }
        if (!UsesChunks)
            powder = CreatePowder(preview.transform).transform;
        ApplyTint(preview);
        Sample(0f, Vector2.zero);
    }

    public void Sample(float progress, Vector2 stroke)
    {
        if (preview == null)
            return;

        progress = Mathf.Clamp01(progress);
        if (progress >= (UsesChunks ? .32f : .38f))
            ingredient.HideVisual();

        float powderAmount = Mathf.InverseLerp(.60f, 1f, progress);
        if (powder != null)
        {
            powder.gameObject.SetActive(powderAmount > 0f);
            powder.localScale = PowderScale() * Mathf.Lerp(.25f, 1f, powderAmount);
        }

        Vector3 pressure = Vector3.ClampMagnitude(new Vector3(stroke.x, 0f, stroke.y) / preview.transform.localScale.x, .028f);
        for (int i = 0; i < pieces.Length; i++)
        {
            Transform piece = pieces[i];
            float appear = (i + 1f) / pieces.Length * (UsesChunks ? .44f : .56f);
            bool visible = progress >= appear && (UsesChunks || powderAmount < .98f);
            piece.gameObject.SetActive(visible);
            if (!visible)
                continue;

            float crush = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(appear, 1f, progress));
            float angle = i * 2.39996f;
            float radialIndex = Mathf.Sqrt((i + .5f) / pieces.Length);
            if (UsesChunks)
            {
                Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float spread = radius * radialIndex * Mathf.Lerp(.32f, .66f, crush);
                piece.localPosition = direction * spread + pressure * (.14f * (1f - crush)) + Vector3.up * (crush * (1f - radialIndex) * .021f);
                piece.localRotation = Quaternion.Euler(0f, i * 39f, 0f);
                float width = Mathf.Lerp(.027f, .017f, crush) * (.78f + .13f * (i % 5));
                float height = Mathf.Lerp(.037f, .016f, crush);
                piece.localScale = Vector3.Scale(shape, new Vector3(width, height, width));
            }
            else
            {
                angle -= Mathf.Lerp(0f, 8.5f, progress);
                Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float spread = radius * radialIndex * Mathf.Lerp(.84f, .26f, crush);
                piece.localPosition = direction * spread + pressure * (.16f * (1f - crush));
                piece.localRotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
                float width = Mathf.Lerp(.014f, .005f, crush) * (1f - powderAmount);
                piece.localScale = new Vector3(width, width * Mathf.Lerp(.75f, .28f, crush), width);
            }
        }
    }

    public B1CutResult Complete()
    {
        Sample(1f, Vector2.zero);
        var result = Instantiate(resultPrefab, seat, Quaternion.identity);
        GameObject visual = UsesChunks ? BakeMushroomPile(result) : CreatePowder(result.transform);
        visual.transform.localScale *= preview.transform.localScale.x;
        ApplyTint(visual);
        string id = kind == B1IngredientKind.Other ? sourceId + "_unclassified" :
            UsesChunks ? "spoiled_material" : sourceId + "_ground";
        string materialName = MaterialStorageSlot.MaterialName(gameObject.scene, sourceId);
        string resultName = kind == B1IngredientKind.Other ? "Unclassified " + materialName :
            UsesChunks ? "Spoiled " + materialName : "Ground " + materialName;
        var outcome = kind == B1IngredientKind.Other ? ProcessingMaterialKind.Unclassified :
            UsesChunks ? ProcessingMaterialKind.Spoiled : ProcessingMaterialKind.Processed;
        result.Configure(sourceId, id, outcome, resultName, visual, seat, ProcessingMethod.Grinding);
        Clear();
        return result;
    }

    private GameObject BakeMushroomPile(B1CutResult result)
    {
        var vertices = new List<Vector3>();
        var triangles = new[] { new List<int>(), new List<int>() };
        Vector3[] source = mushroomCrumb.vertices;
        int[][] indices = { mushroomCrumb.GetTriangles(0), mushroomCrumb.GetTriangles(1) };
        foreach (Transform piece in pieces)
        {
            Matrix4x4 pose = preview.transform.worldToLocalMatrix * piece.localToWorldMatrix;
            int start = vertices.Count;
            foreach (Vector3 vertex in source)
                vertices.Add(pose.MultiplyPoint3x4(vertex));
            for (int group = 0; group < indices.Length; group++)
                foreach (int index in indices[group])
                    triangles[group].Add(start + index);
        }

        float farthest = .001f;
        foreach (Vector3 point in vertices)
            farthest = Mathf.Max(farthest, new Vector2(point.x, point.z).magnitude);
        float fit = Mathf.Min(1f, radius * .96f / farthest);
        for (int i = 0; i < vertices.Count; i++)
            vertices[i] = Vector3.Scale(vertices[i], new Vector3(fit, 1f, fit));

        var mesh = new Mesh { name = "Ground Mushroom Pile", subMeshCount = 2 };
        mesh.SetVertices(vertices);
        for (int i = 0; i < triangles.Length; i++)
            mesh.SetTriangles(triangles[i], i);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var pile = new GameObject("Crushed Mushroom Pile");
        pile.transform.SetParent(result.transform, false);
        pile.AddComponent<MeshFilter>().sharedMesh = mesh;
        pile.AddComponent<MeshRenderer>().sharedMaterials = new[] { gritMaterial, mushroomFlesh };
        result.OwnVisualMesh(mesh);
        return pile;
    }

    private GameObject CreatePowder(Transform parent)
    {
        var pile = Instantiate(groundHerbPile, parent, false);
        pile.transform.localScale = PowderScale();
        return pile;
    }

    private Vector3 PowderScale()
    {
        Bounds bounds = groundHerbPile.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
        float footprint = new Vector2(bounds.extents.x, bounds.extents.z).magnitude;
        return groundHerbPile.transform.localScale * Mathf.Min(1f, radius * .89f / Mathf.Max(.001f, footprint));
    }

    private void ApplyTint(GameObject root)
    {
        var block = new MaterialPropertyBlock();
        block.SetColor("_Color", tint);
        block.SetColor("_BaseColor", tint);
        foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            renderer.SetPropertyBlock(block, 0);
    }

    private void OnDisable() => Clear();

    private void Clear()
    {
        if (preview == null)
            return;

        preview.SetActive(false);
        Destroy(preview);
        preview = null;
        powder = null;
    }
}
