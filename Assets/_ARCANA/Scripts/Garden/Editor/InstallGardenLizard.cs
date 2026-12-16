using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class InstallGardenLizard
{
    private const string Main = "Assets/_ARCANA/Scenes/MainScene.unity";
    private const string Gecko = "Assets/_ARCANA/Prefabs/Garden/BackyardReady/Gecko/Gecko_Walk.prefab";

    [InitializeOnLoadMethod]
    private static void Schedule()
    {
        EditorApplication.delayCall += Install;
        EditorSceneManager.sceneOpened += (scene, mode) =>
        {
            if (scene.path == Main) EditorApplication.delayCall += Install;
        };
    }

    [MenuItem("ARCANA/Garden/Install Lizard")]
    private static void Install()
    {
        var scene = SceneManager.GetSceneByPath(Main);
        if (!scene.isLoaded || EditorApplication.isPlayingOrWillChangePlaymode) return;
        var all = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
        if (all.Any(item => item.GetComponent<GardenLizard>())) return;
        var layout = all.SingleOrDefault(item => item.name == "GardenLayout");
        var floor = all.SingleOrDefault(item => item.name == "GardenFloor")?.GetComponent<Collider>();
        var herbs = all.Select(item => item.GetComponent<HerbGarden>()).FirstOrDefault(item => item);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Gecko);
        var bush = layout && floor ? all.Where(item => item.name == "Bush" && item.parent && item.parent.name == "Decoration")
            .OrderBy(item => Vector3.SqrMagnitude(item.position - floor.bounds.ClosestPoint(item.position)))
            .FirstOrDefault() : null;
        if (!layout || !floor || !herbs || !prefab || !bush)
        {
            Debug.LogError($"Garden lizard setup references. Layout {layout != null}, floor {floor != null}, herbs {herbs != null}, prefab {prefab != null}, bush {bush != null}.");
            return;
        }

        var root = new GameObject("Lizard Habitat");
        SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, "Install garden lizard");
        Undo.SetTransformParent(root.transform, layout, "Parent lizard habitat");
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;

        var configuration = new SerializedObject(Undo.AddComponent<GardenLizard>(root));
        configuration.FindProperty("gardenFloor").objectReferenceValue = floor;
        configuration.FindProperty("bush").objectReferenceValue = bush;
        configuration.FindProperty("herbs").objectReferenceValue = herbs;
        configuration.FindProperty("lizardPrefab").objectReferenceValue = prefab;
        configuration.ApplyModifiedProperties();

        foreach (var sample in all.Where(item => (item.name == "lizard" || (item.name == "Gecko_Walk" && item.IsChildOf(layout))) && item.gameObject.activeSelf))
        {
            Undo.RecordObject(sample.gameObject, "Disable staged lizard model");
            sample.gameObject.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(sample.gameObject);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        Debug.Log($"Garden lizard installed at {bush.position:F2} in {scene.name}. Saved: {saved}.", root);
    }
}
