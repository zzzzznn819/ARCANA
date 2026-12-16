using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal static class RepairGardenGecko
{
    private const string Prefab = "Assets/_ARCANA/Prefabs/Garden/BackyardReady/Gecko/Gecko_Walk.prefab";
    private const string MaterialPath =
        "Assets/_ARCANA/Models/Garden/Backyard/BackyardReady/Gecko/Gecko.mat";
    private const string ModelGuid = "92a05bc5583bf174faada47a362c1b73";

    [InitializeOnLoadMethod]
    private static void Schedule() => EditorApplication.delayCall += Repair;

    [MenuItem("ARCANA/Garden/Repair Gecko Prefab")]
    private static void Repair()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (!material || !material.mainTexture)
        {
            Debug.LogError("Gecko material or base-color map missing.");
            return;
        }

        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        var plane = asset ? asset.GetComponentsInChildren<MeshRenderer>(true)
            .FirstOrDefault(renderer => IsHelper(renderer)) : null;
        if (!plane || !plane.enabled) return;

        var root = PrefabUtility.LoadPrefabContents(Prefab);
        var baked = new Mesh();
        try
        {
            var body = root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Single(renderer => renderer.name.StartsWith("lagarto", StringComparison.OrdinalIgnoreCase));
            foreach (var helper in root.GetComponentsInChildren<MeshRenderer>(true).Where(IsHelper))
            {
                helper.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(helper);
            }

            var materials = body.sharedMaterials;
            for (int i = 0; i < materials.Length; i++) materials[i] = material;
            body.sharedMaterials = materials;
            PrefabUtility.RecordPrefabInstancePropertyModifications(body);

            var model = body.transform;
            while (model.parent != root.transform) model = model.parent;
            var before = Measure(body, baked, root.transform);
            float length = Mathf.Max(before.size.x, before.size.z);
            if (length <= .001f) throw new InvalidOperationException("Gecko body mesh has no usable bounds.");
            model.localScale *= .30f / length;

            var after = Measure(body, baked, root.transform);
            model.localPosition -= new Vector3(after.center.x, after.min.y, after.center.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(model);

            PrefabUtility.SaveAsPrefabAsset(root, Prefab, out bool saved);
            if (!saved) throw new InvalidOperationException("Gecko prefab could not be saved.");
            Debug.Log($"Gecko repaired: disabled FBX Plane renderer, assigned {material.mainTexture.name}, and fitted the skinned body to 0.30 m ({baked.vertexCount} vertices).");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(baked);
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static bool IsHelper(MeshRenderer renderer)
    {
        var source = PrefabUtility.GetCorrespondingObjectFromSource(renderer);
        if (!source) source = renderer;
        var path = AssetDatabase.GetAssetPath(source);
        return renderer.name == "Plane" && AssetDatabase.AssetPathToGUID(path) == ModelGuid;
    }

    private static Bounds Measure(SkinnedMeshRenderer body, Mesh baked, Transform root)
    {
        body.BakeMesh(baked);
        var points = baked.vertices;
        if (points.Length == 0) throw new InvalidOperationException("Gecko body mesh is empty.");
        var matrix = root.worldToLocalMatrix * body.transform.localToWorldMatrix;
        var bounds = new Bounds(matrix.MultiplyPoint3x4(points[0]), Vector3.zero);
        foreach (var point in points) bounds.Encapsulate(matrix.MultiplyPoint3x4(point));
        return bounds;
    }
}
