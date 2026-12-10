using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class IntegrateGardenLayout
{
    private const string Main = "Assets/_ARCANA/Scenes/MainScene.unity";
    private const string Source = "Assets/_ARCANA/Scenes/TestScenes/GardenBackyardTest.unity";
    private const string Garden = "Assets/_ARCANA/Prefabs/Garden/Garden.prefab";
    private const string Layout = "Assets/_ARCANA/Prefabs/Garden/GardenLayout.prefab";
    private const string Complete = "ARCANA garden layout integration complete";

    private static void Integrate()
    {
        if (SessionState.GetBool(Complete, false))
            return;
        Scene previous = SceneManager.GetActiveScene();
        Scene main = SceneManager.GetSceneByPath(Main);
        Scene source = SceneManager.GetSceneByPath(Source);
        bool alreadyDirty = main.isDirty;
        if (source.isLoaded)
        {
            Debug.LogWarning("Garden integration deferred: the source test scene is open.");
            return;
        }
        bool closeMain = !main.isLoaded;
        if (closeMain)
            main = EditorSceneManager.OpenScene(Main, OpenSceneMode.Additive);

        try
        {
            var roots = main.GetRootGameObjects();
            var garden = roots.Single(obj => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(obj) == Garden);
            if (garden.transform.Find("GardenLayout"))
                return;
            var floor = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Single(transform => transform.name == "GardenFloor");
            var collider = floor.GetComponent<Collider>();
            if (!collider)
                throw new InvalidOperationException("GardenFloor has no collider.");
            var bounds = collider.bounds;
            var layout = AssetDatabase.LoadAssetAtPath<GameObject>(Layout);
            if (!layout)
                layout = BuildLayout(source);
            Undo.RecordObject(garden.transform, "Position Garden at GardenFloor");
            garden.transform.position = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(garden.transform);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(layout, garden.transform);
            if (!instance)
                throw new InvalidOperationException("Failed to instantiate GardenLayout.");
            Undo.RegisterCreatedObjectUndo(instance, "Place GardenLayout");
            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                throw new InvalidOperationException("GardenLayout contains no visual models.");
            var total = renderers[0].bounds;
            foreach (var renderer in renderers)
                total.Encapsulate(renderer.bounds);
            string groups = string.Join("; ", instance.transform.Cast<Transform>().Select(group =>
            {
                var children = group.GetComponentsInChildren<Renderer>(true);
                if (children.Length == 0) return group.name;
                var area = children[0].bounds;
                foreach (var child in children) area.Encapsulate(child.bounds);
                return group.name + " min " + area.min.ToString("F2") + " max " + area.max.ToString("F2");
            }));
            EditorSceneManager.MarkSceneDirty(main);
            if (!alreadyDirty && !EditorSceneManager.SaveScene(main))
                throw new InvalidOperationException("Could not save MainScene.");
            SessionState.SetBool(Complete, true);
            Debug.Log("GardenLayout integrated: " + renderers.Length + " renderers at " + garden.transform.position.ToString("F2") + "; floor " + bounds.min.ToString("F2") + " to " + bounds.max.ToString("F2") + "; saved " + !alreadyDirty + "; groups " + groups);
        }
        finally
        {
            if (previous.IsValid() && previous.isLoaded)
                SceneManager.SetActiveScene(previous);
            if (closeMain && !main.isDirty)
                EditorSceneManager.CloseScene(main, true);
        }
    }

    private static GameObject BuildLayout(Scene original)
    {
        bool closeSource = !original.isLoaded;
        var source = closeSource ? EditorSceneManager.OpenScene(Source, OpenSceneMode.Additive) : original;
        var scratch = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            var group = new GameObject("GardenLayout");
            SceneManager.MoveGameObjectToScene(group, scratch);
            var expected = new[] { "Garden", "Farmland", "Decoration", "GardenHouse" };
            foreach (var name in expected)
            {
                var originalRoot = source.GetRootGameObjects().Single(obj => obj.name == name);
                // Save each source root temporarily through prefab serialization so existing nested model links survive.
                // An unsaved copy of the source scene is moved instead of cloning its prefab instances.
                SceneManager.MoveGameObjectToScene(originalRoot, scratch);
                originalRoot.transform.SetParent(group.transform, true);
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(group, Layout);
            if (!prefab)
                throw new InvalidOperationException("Could not build GardenLayout prefab.");
            return prefab;
        }
        finally
        {
            // Restore the four roots when the user's test scene was already open.
            if (!closeSource)
            {
                var container = scratch.GetRootGameObjects().SingleOrDefault(obj => obj.name == "GardenLayout");
                if (container)
                {
                    foreach (Transform child in container.transform.Cast<Transform>().ToArray())
                    {
                        child.SetParent(null, true);
                        SceneManager.MoveGameObjectToScene(child.gameObject, source);
                    }
                }
            }
            EditorSceneManager.CloseScene(scratch, true);
            if (closeSource)
                EditorSceneManager.CloseScene(source, true);
        }
    }
}
