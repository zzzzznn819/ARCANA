using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class InstallHerbGarden
{
    private const string Main = "Assets/_ARCANA/Scenes/MainScene.unity";
    private const string Backyard = "Assets/_ARCANA/Models/Garden/Backyard/";
    private const string Seeds = "Assets/_ARCANA/Prefabs/Garden/BackyardReady/SeedPackets/Fixed/";

    [InitializeOnLoadMethod]
    private static void Schedule() => EditorApplication.delayCall += Install;

    [MenuItem("ARCANA/Garden/Install Herb Garden")]
    public static void Install()
    {
        var scene = SceneManager.GetSceneByPath(Main);
        if (!scene.isLoaded || EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        var all = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<Transform>(true)).ToArray();
        var layout = all.SingleOrDefault(item => item.name == "GardenLayout");
        if (!layout || layout.Find("Herb Cultivation"))
            return;

        bool alreadyDirty = scene.isDirty;
        var tiles = all.Where(item => IsModel(item, "Soil_Tile") && item.GetComponentInChildren<Renderer>()).ToArray();
        if (tiles.Length != 9 && tiles.Length != 18)
            throw new InvalidOperationException("Expected one or two 3x3 soil grids, found " + tiles.Length);

        var can = all.Single(item => IsModel(item, "07_WateringCan"));
        var mesh = can.GetComponentsInChildren<MeshFilter>().First(item => item.sharedMesh);
        var meshBounds = mesh.sharedMesh.bounds;
        var head = mesh.sharedMesh.subMeshCount > 2 ? mesh.sharedMesh.GetSubMesh(2).bounds : default;
        float side = Mathf.Abs(meshBounds.min.x) > Mathf.Abs(meshBounds.max.x) ? -1 : 1;
        var lip = head.size.x > .001f && Mathf.Abs(head.center.x) > .10f ? head.center :
            new Vector3(side * Mathf.Max(Mathf.Abs(meshBounds.min.x), Mathf.Abs(meshBounds.max.x)) * .89f,
                meshBounds.max.y - .033f, meshBounds.center.z);
        var shelves = all.Where(item => IsModel(item, "06_SmallHerbShelf"))
            .OrderBy(item => Vector3.Distance(item.position, can.position)).ToArray();
        var kinds = new[]
        {
            LoadCrop(layout, all, shelves, 0, "Beet", "Beet", "emberleaf", new[] { 1, 3, 4 }, new Vector2(1.4f, 2.2f)),
            LoadCrop(layout, all, shelves, 1, "BlueFlower", "Flower", "moonshade", new[] { 1, 2, 4 }, new Vector2(2.15f, 3.15f)),
            LoadCrop(layout, all, shelves, 2, "Rice", "Rice", "verdant_herb", new[] { 1, 3, 4 }, new Vector2(3.15f, 4.4f))
        };

        if (tiles.Length == 9)
        {
            var field = tiles[0].parent ? tiles[0].parent : layout;
            var floor = all.Single(item => item.name == "GardenFloor").GetComponent<Collider>().bounds;
            var offset = FindSecondGridOffset(tiles, field, floor);
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(tiles[0].gameObject));
            var extra = tiles.Select(tile =>
            {
                var copy = (GameObject)PrefabUtility.InstantiatePrefab(source, field);
                Undo.RegisterCreatedObjectUndo(copy, "Add second herb soil grid");
                copy.transform.SetPositionAndRotation(tile.position + offset, tile.rotation);
                copy.transform.localScale = tile.localScale;
                return copy.transform;
            }).ToArray();
            tiles = tiles.Concat(extra).ToArray();
        }

        var root = new GameObject("Herb Cultivation");
        Undo.RegisterCreatedObjectUndo(root, "Set up herb cultivation");
        root.transform.SetParent(layout, false);
        var plots = tiles.Select((tile, i) =>
        {
            var bounds = HerbGarden.BoundsOf(tile.gameObject);
            var anchor = new GameObject("Soil " + (i + 1).ToString("00")).transform;
            anchor.SetParent(root.transform, false);
            anchor.SetPositionAndRotation(new Vector3(bounds.center.x,bounds.max.y + .005f,bounds.center.z), Quaternion.identity);
            var collider = tile.GetComponentInChildren<Collider>();
            if (!collider)
            {
                collider = anchor.gameObject.AddComponent<BoxCollider>();
                var box = (BoxCollider)collider;
                box.center = anchor.InverseTransformPoint(bounds.center);
                box.size = bounds.size;
            }
            return new HerbGarden.Plot { anchor = anchor, surface = collider };
        }).ToArray();

        var nozzle = new GameObject("Watering Can Spout").transform;
        Undo.RegisterCreatedObjectUndo(nozzle.gameObject, "Add watering spout");
        nozzle.SetParent(can, false);
        var direction = new Vector3(Mathf.Sign(lip.x), .38f, 0f).normalized;
        nozzle.position = mesh.transform.TransformPoint(lip + direction * .025f);
        nozzle.rotation = Quaternion.LookRotation(mesh.transform.TransformDirection(direction), mesh.transform.up);
        root.AddComponent<HerbGarden>().Configure(kinds, plots, can.gameObject, nozzle);

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = !alreadyDirty && EditorSceneManager.SaveScene(scene);
        Debug.Log("Herb garden installed: 18 soil plots, three seed packets, nine staged models, tilting watering can. Saved=" + saved);
    }

    private static HerbGarden.Crop LoadCrop(Transform layout, Transform[] all, Transform[] shelves, int shelf, string packet, string plant, string storageId, int[] stages, Vector2 range)
    {
        string name = "SeedPacket_" + packet;
        var models = stages.Select(stage => AssetDatabase.LoadAssetAtPath<GameObject>(
            Backyard + "Nature Crops Pack - Jan 2020/FBX/" + plant + "/" + plant + "_" + stage + ".fbx")).ToArray();
        if (models.Any(item => !item || !item.GetComponentInChildren<Renderer>()))
            throw new InvalidOperationException("Missing growth model for " + plant);

        var existing = all.FirstOrDefault(item => IsModel(item, name));
        GameObject bag;
        if (existing)
            bag = existing.gameObject;
        else
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Seeds + name + ".prefab");
            if (!prefab || shelves.Length <= shelf)
                throw new InvalidOperationException("Missing placed seed packet or shelf: " + packet);
            bag = (GameObject)PrefabUtility.InstantiatePrefab(prefab, layout);
            Undo.RegisterCreatedObjectUndo(bag, "Place seed packet");
            var bounds = HerbGarden.BoundsOf(shelves[shelf].gameObject);
            var offset = shelf == 0 ? shelves[shelf].right * .18f : Vector3.zero;
            bag.transform.SetPositionAndRotation(new Vector3(bounds.center.x,bounds.max.y + .012f,bounds.center.z) + offset, shelves[shelf].rotation);
        }
        return new HerbGarden.Crop { packet = bag, storageItemId = storageId, stages = models, waterRange = range };
    }

    private static bool IsModel(Transform item, string name)
    {
        if (PrefabUtility.IsAnyPrefabInstanceRoot(item.gameObject))
        {
            var path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(item.gameObject);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == name)
                return true;
        }
        if (PrefabUtility.IsPartOfPrefabInstance(item.gameObject) &&
            !PrefabUtility.IsAnyPrefabInstanceRoot(item.gameObject))
            return false;
        return item.name == name || item.name.StartsWith(name + " (", StringComparison.Ordinal);
    }

    private static Vector3 FindSecondGridOffset(Transform[] tiles, Transform field, Bounds floor)
    {
        var footprint = HerbGarden.BoundsOf(tiles[0].gameObject);
        foreach (var tile in tiles) footprint.Encapsulate(HerbGarden.BoundsOf(tile.gameObject));
        var candidates = new[] { field.forward * 3.55f, -field.forward * 3.55f, field.right * 3.55f, -field.right * 3.55f };
        foreach (var offset in candidates)
        {
            var min = footprint.min + offset;
            var max = footprint.max + offset;
            if (min.x >= floor.min.x - .02f && max.x <= floor.max.x + .02f &&
                min.z >= floor.min.z - .02f && max.z <= floor.max.z + .02f)
                return offset;
        }
        throw new InvalidOperationException("The second soil grid will not fit within GardenFloor from the current tile positions.");
    }
}
