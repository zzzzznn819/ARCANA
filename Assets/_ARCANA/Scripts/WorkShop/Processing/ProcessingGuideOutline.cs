using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

internal sealed class ProcessingGuideOutline : IDisposable
{
    private static readonly int ColorProperty = Shader.PropertyToID("_OutlineColor");
    private static readonly int WidthProperty = Shader.PropertyToID("_OutlineWidth");
    private static readonly int IntensityProperty = Shader.PropertyToID("_HighlightIntensity");

    private readonly List<MeshRenderer> shells = new List<MeshRenderer>();
    private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
    private Mesh combinedMesh;

    public ProcessingGuideOutline(GameObject target, Material material, Mesh arrowMesh)
    {
        var parts = new List<CombineInstance>();
        Transform root = target.transform;
        foreach (MeshFilter filter in target.GetComponentsInChildren<MeshFilter>())
        {
            Mesh mesh = filter.sharedMesh;
            MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
            if (mesh == null || mesh == arrowMesh || renderer == null || !renderer.enabled ||
                renderer.forceRenderingOff || renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly ||
                filter.GetComponent<TextMesh>() != null)
                continue;

            if (!mesh.isReadable)
            {
                // An imported mesh without CPU access can still render the outline on the GPU.
                AddShell(filter.transform, mesh, material);
                continue;
            }

            Matrix4x4 matrix = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            for (int subMesh = 0; subMesh < mesh.subMeshCount; subMesh++)
                parts.Add(new CombineInstance { mesh = mesh, subMeshIndex = subMesh, transform = matrix });
        }

        if (parts.Count == 0)
            return;

        combinedMesh = new Mesh { name = "Processing outline geometry", indexFormat = IndexFormat.UInt32 };
        combinedMesh.CombineMeshes(parts.ToArray(), true, true);
        SmoothSplitNormals(combinedMesh);
        AddShell(root, combinedMesh, material);
    }

    private static void SmoothSplitNormals(Mesh mesh)
    {
        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;
        if (normals.Length != vertices.Length)
        {
            mesh.RecalculateNormals();
            normals = mesh.normals;
        }

        var sums = new Dictionary<Vector3Int, Vector3>();
        var keys = new Vector3Int[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            // Join normals across hard edges and UV seams only on the separate outline mesh.
            keys[i] = Vector3Int.RoundToInt(vertices[i] * 100000f);
            sums.TryGetValue(keys[i], out Vector3 sum);
            sums[keys[i]] = sum + normals[i];
        }
        for (int i = 0; i < normals.Length; i++)
        {
            Vector3 normal = sums[keys[i]];
            if (normal.sqrMagnitude > .0001f)
                normals[i] = normal.normalized;
        }
        mesh.normals = normals;
    }

    private void AddShell(Transform parent, Mesh mesh, Material material)
    {
        var shell = new GameObject("Processing Guide Outline");
        shell.layer = parent.gameObject.layer;
        shell.transform.SetParent(parent, false);
        shell.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = shell.AddComponent<MeshRenderer>();
        var materials = new Material[mesh.subMeshCount];
        for (int i = 0; i < materials.Length; i++)
            materials[i] = material;
        renderer.sharedMaterials = materials;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        shells.Add(renderer);
    }

    public void Apply(Color color, float width, float intensity)
    {
        properties.SetColor(ColorProperty, color);
        properties.SetFloat(WidthProperty, width);
        properties.SetFloat(IntensityProperty, intensity);
        foreach (MeshRenderer renderer in shells)
        {
            if (renderer == null)
                continue;
            renderer.SetPropertyBlock(properties);
            Bounds bounds = renderer.GetComponent<MeshFilter>().sharedMesh.bounds;
            Vector3 scale = renderer.transform.lossyScale;
            bounds.Expand(new Vector3(
                2f * width / Mathf.Max(.001f, Mathf.Abs(scale.x)),
                2f * width / Mathf.Max(.001f, Mathf.Abs(scale.y)),
                2f * width / Mathf.Max(.001f, Mathf.Abs(scale.z))));
            renderer.localBounds = bounds;
        }
    }

    public void Dispose()
    {
        foreach (MeshRenderer renderer in shells)
        {
            if (renderer == null)
                continue;
            renderer.gameObject.SetActive(false);
            Object.Destroy(renderer.gameObject);
        }
        if (combinedMesh != null)
            Object.Destroy(combinedMesh);
    }
}
