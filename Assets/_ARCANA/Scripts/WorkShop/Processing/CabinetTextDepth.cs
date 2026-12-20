using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class CabinetTextDepth : MonoBehaviour
{
    [SerializeField] private Shader worldTextShader;

    private readonly Dictionary<Font, Material> materials = new Dictionary<Font, Material>();
    private readonly Dictionary<MeshRenderer, Material> originals = new Dictionary<MeshRenderer, Material>();

    private void OnEnable()
    {
        if (worldTextShader == null)
            return;

        foreach (TextMesh label in GetComponentsInChildren<TextMesh>(true))
        {
            MeshRenderer renderer = label.GetComponent<MeshRenderer>();
            if (renderer == null || label.font == null)
                continue;

            if (!materials.TryGetValue(label.font, out var material))
            {
                material = new Material(worldTextShader) { mainTexture = label.font.material.mainTexture };
                materials.Add(label.font, material);
            }
            originals.Add(renderer, renderer.sharedMaterial);
            renderer.sharedMaterial = material;
        }
        Font.textureRebuilt += UpdateAtlas;
    }

    private void OnDisable()
    {
        Font.textureRebuilt -= UpdateAtlas;
        foreach (var entry in originals)
            if (entry.Key != null)
                entry.Key.sharedMaterial = entry.Value;
        foreach (Material material in materials.Values)
            Destroy(material);
        originals.Clear();
        materials.Clear();
    }

    private void UpdateAtlas(Font font)
    {
        if (materials.TryGetValue(font, out var material))
            material.mainTexture = font.material.mainTexture;
    }
}
