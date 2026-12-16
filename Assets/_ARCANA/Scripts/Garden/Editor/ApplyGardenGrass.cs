using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class ApplyGardenGrass
{
    private const string MaterialPath = "Assets/_ARCANA/Materials/Garden/GardenGrass.mat";

    [InitializeOnLoadMethod]
    private static void Schedule() => EditorApplication.delayCall += Apply;

    [MenuItem("ARCANA/Garden/Apply Grass Material")]
    private static void Apply()
    {
        var scene = SceneManager.GetSceneByPath("Assets/_ARCANA/Scenes/MainScene.unity");
        if (!scene.isLoaded || EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        var floor = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(true))
            .SingleOrDefault(renderer => renderer.name == "GardenFloor");
        if (!floor) return;

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (!material)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_ARCANA/Materials/Garden/GardenGrass.shader");
            if (!shader || !shader.isSupported)
                throw new InvalidOperationException("Garden grass shader unavailable.");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        if (floor.sharedMaterial == material) return;

        Undo.RecordObject(floor, "Apply garden grass");
        floor.sharedMaterial = material;
        PrefabUtility.RecordPrefabInstancePropertyModifications(floor);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save GardenFloor material.");
        Debug.Log("Garden grass assigned and MainScene saved.");
    }
}
