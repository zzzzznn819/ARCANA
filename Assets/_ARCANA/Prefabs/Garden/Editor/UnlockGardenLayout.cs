using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class UnlockGardenLayout
{
    [InitializeOnLoadMethod]
    private static void Schedule() => EditorApplication.delayCall += Unlock;

    private static void Unlock()
    {
        var scene = SceneManager.GetSceneByPath("Assets/_ARCANA/Scenes/MainScene.unity");
        if (!scene.isLoaded)
            return;
        var layout = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
            .SingleOrDefault(item => item.name == "GardenLayout");
        if (!layout || !PrefabUtility.IsAnyPrefabInstanceRoot(layout.gameObject))
            return;
        PrefabUtility.UnpackPrefabInstance(layout.gameObject, PrefabUnpackMode.OutermostRoot, InteractionMode.UserAction);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
        {
            Debug.LogError("GardenLayout unlocked but MainScene could not be saved.");
            return;
        }
        Selection.activeGameObject = layout.gameObject;
        Debug.Log("GardenLayout editable and saved; direct groups=" + layout.childCount + ", retained nested prefab roots=" + layout.GetComponentsInChildren<Transform>(true).Count(item => item != layout && PrefabUtility.IsAnyPrefabInstanceRoot(item.gameObject)) + ", rotation=" + layout.localEulerAngles);
    }
}
