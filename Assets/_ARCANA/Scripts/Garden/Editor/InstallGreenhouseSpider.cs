using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;

internal static class InstallGreenhouseSpider
{
    private const string Main = "Assets/_ARCANA/Scenes/MainScene.unity";
    private const string Prefabs = "Assets/_ARCANA/Prefabs/Garden/BackyardReady/";

    [InitializeOnLoadMethod]
    private static void Schedule()
    {
        EditorApplication.delayCall += Install;
        EditorSceneManager.sceneOpened += (scene, mode) =>
        {
            if (scene.path == Main) EditorApplication.delayCall += Install;
        };
    }

    [MenuItem("ARCANA/Garden/Install Greenhouse Spider")]
    private static void Install()
    {
        var scene = SceneManager.GetSceneByPath(Main);
        if (!scene.isLoaded || EditorApplication.isPlayingOrWillChangePlaymode) return;
        var all = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
        var house = all.SingleOrDefault(item => item.name == "GardenHouse");
        if (!house || house.GetComponentInChildren<GreenhouseSpider>(true)) return;

        var shed = house.Cast<Transform>().FirstOrDefault(item =>
            item.name.StartsWith("Mushroom_Grow_Shed", StringComparison.Ordinal) && item.gameObject.activeInHierarchy);
        var broom = all.FirstOrDefault(item => item.name == "Garden_Broom");
        var head = broom ? broom.GetComponentsInChildren<MeshFilter>().FirstOrDefault(mesh =>
            mesh.name == "Tapered straw head" && mesh.sharedMesh) : null;
        var spider = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "Spider_Walk.prefab");
        var web = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "Cobweb.prefab");
        if (!shed || !broom || !head || !spider || !web)
        {
            Debug.LogError($"Greenhouse spider references. Shed {shed != null}, broom {broom != null}, brush mesh {head != null}, spider {spider != null}, web {web != null}.");
            return;
        }

        var brush = CreateChild("Broom Brush Center", broom);
        brush.localPosition = broom.InverseTransformPoint(head.transform.TransformPoint(head.sharedMesh.bounds.center));

        var grab = broom.GetComponent<XRGrabInteractable>();
        if (!grab)
        {
            var handle = Undo.AddComponent<CapsuleCollider>(broom.gameObject);
            handle.center = new Vector3(0f, .72f, 0f);
            handle.radius = .041f;
            handle.height = 1.18f;
            var headCollider = Undo.AddComponent<BoxCollider>(brush.gameObject);
            headCollider.size = new Vector3(.27f, .29f, .10f);

            var body = broom.GetComponent<Rigidbody>();
            if (!body) body = Undo.AddComponent<Rigidbody>(broom.gameObject);
            Undo.RecordObject(body, "Set broom physics");
            body.mass = .42f;
            body.useGravity = true;
            body.constraints = RigidbodyConstraints.FreezeAll;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            grab = Undo.AddComponent<XRGrabInteractable>(broom.gameObject);
            grab.useDynamicAttach = true;
            grab.forceGravityOnDetach = true;
            grab.movementType = XRBaseInteractable.MovementType.Kinematic;
        }

        var root = CreateChild("Greenhouse Spider", house);
        var configuration = new SerializedObject(Undo.AddComponent<GreenhouseSpider>(root.gameObject));
        configuration.FindProperty("shed").objectReferenceValue = shed;
        configuration.FindProperty("broom").objectReferenceValue = grab;
        configuration.FindProperty("brush").objectReferenceValue = brush;
        configuration.FindProperty("spiderPrefab").objectReferenceValue = spider;
        configuration.FindProperty("webPrefab").objectReferenceValue = web;
        configuration.ApplyModifiedProperties();

        var layout = all.SingleOrDefault(item => item.name == "GardenLayout");
        foreach (var sample in all.Where(item => layout && item.IsChildOf(layout) &&
            (item.name == "Spider" || item.name == "Cobweb") && item.gameObject.activeSelf))
        {
            Undo.RecordObject(sample.gameObject, "Disable staged spider model");
            sample.gameObject.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(sample.gameObject);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        Debug.Log($"Greenhouse spider installed with roof, animated spider, cobweb and broom. MainScene saved: {saved}.", root);
    }

    private static Transform CreateChild(string name, Transform parent)
    {
        var child = new GameObject(name);
        SceneManager.MoveGameObjectToScene(child, parent.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(child, name);
        Undo.SetTransformParent(child.transform, parent, name);
        child.transform.localPosition = Vector3.zero;
        child.transform.localRotation = Quaternion.identity;
        child.transform.localScale = Vector3.one;
        return child.transform;
    }
}
