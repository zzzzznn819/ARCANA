using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;

internal static class InstallMushroomGreenhouse
{
    private const string ScenePath = "Assets/_ARCANA/Scenes/MainScene.unity";
    private const string Models = "Assets/_ARCANA/Models/Garden/Backyard/low_poly_mushrooms/Models/";
    private const string Art = "Assets/_ARCANA/Materials/Garden";
    private const string RootName = "Mushroom Cultivation";
    private const float ClimateCharacterSize = .011f;

    [InitializeOnLoadMethod]
    private static void Schedule() => EditorApplication.delayCall += Install;

    public static void ValidateScene()
    {
        if (!SceneManager.GetSceneByPath(ScenePath).isLoaded)
            EditorSceneManager.OpenScene(ScenePath);
        Install();
        var greenhouse = UnityEngine.Object.FindFirstObjectByType<MushroomGreenhouse>();
        if (!greenhouse || greenhouse.GetComponentsInChildren<XRSimpleInteractable>().Length != 2 ||
            greenhouse.GetComponentsInChildren<TextMesh>().Any(text => !text.font || !text.font.HasCharacter('T') || !text.font.HasCharacter('H')))
            throw new InvalidOperationException("Mushroom greenhouse scene validation failed.");
        Debug.Log("Mushroom greenhouse scene validated: 2 XR dials and assigned display fonts.");
    }

    [MenuItem("ARCANA/Garden/Install Mushroom Greenhouse")]
    public static void Install()
    {
        var scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.isLoaded || EditorApplication.isPlayingOrWillChangePlaymode)
            return;
        var all = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Transform>(true)).ToArray();
        var house = all.Single(t => t.name == "GardenHouse");
        var existing = house.Find(RootName);
        if (existing)
        {
            var controller = existing.GetComponent<MushroomGreenhouse>();
            var fields = new SerializedObject(controller);
            var kinds = fields.FindProperty("species");
            var existingScreen = (TextMesh)fields.FindProperty("readout").objectReferenceValue;
            var font = LoadDisplayFont();
            bool alreadyDirty = scene.isDirty;
            string climateText = $"Temperature {controller.temperature:0.0} °C\nHumidity {controller.humidity:0.0}%";
            bool alreadyConfigured = existingScreen.font == font &&
                (existingScreen.text.StartsWith("Temperature", StringComparison.Ordinal) ||
                 existingScreen.text.StartsWith("溫度", StringComparison.Ordinal));
            if (alreadyConfigured)
            {
                if (existingScreen.text != climateText) existingScreen.text = climateText;
                if (!Mathf.Approximately(existingScreen.characterSize, ClimateCharacterSize))
                    existingScreen.characterSize = ClimateCharacterSize;
            }
            if (existingScreen.transform.parent.name == "Raised Climate Panel" && alreadyConfigured)
            {
                ApplyPanelMaterial(existingScreen);
                return;
            }
            if (alreadyDirty && !alreadyConfigured)
                return;

            Undo.RecordObject(existingScreen.transform, "Raise climate display");
            var backing = existingScreen.transform.parent.Find("Display");
            if (backing) Undo.RecordObject(backing, "Raise climate display backing");
            MountDisplay(existingScreen);
            if (alreadyConfigured)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (!alreadyDirty && !EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Could not save raised climate display.");
                Debug.Log("Mushroom physical display mounted; saved=" + !alreadyDirty);
                return;
            }
            for (int i = 0; i < kinds.arraySize; i++)
            {
                var item = kinds.GetArrayElementAtIndex(i);
                var model = item.FindPropertyRelative("model").objectReferenceValue;
                switch (System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(model)))
                {
                    case "mushroom_cibarius_3": item.FindPropertyRelative("storageItemId").stringValue = "mightcap"; SetSpecies(item, "黃菇", 16, 22, 60, 70); break;
                    case "mushroom_magic_2": item.FindPropertyRelative("storageItemId").stringValue = "purifycap"; SetSpecies(item, "藍菇", 20, 24, 65, 75); break;
                    case "mushroom_red_spotted_3": item.FindPropertyRelative("storageItemId").stringValue = "shroomveil"; SetSpecies(item, "紅菇", 22, 28, 75, 80); break;
                }
            }
            fields.FindProperty("growthSeconds").floatValue = 10f;
            var humidityField = fields.FindProperty("humidity");
            if (Mathf.Approximately(fields.FindProperty("temperature").floatValue, 17f) && Mathf.Approximately(humidityField.floatValue, 78f))
                humidityField.floatValue = 65f;
            fields.ApplyModifiedProperties();
            ApplyFont(existingScreen);
            existingScreen.characterSize = ClimateCharacterSize;
            existingScreen.text = $"Temperature {controller.temperature:0.0} °C\nHumidity {controller.humidity:0.0}%";
            ApplyPanelMaterial(existingScreen);
            foreach (var label in existing.GetComponentsInChildren<TextMesh>(true))
                if (label != existingScreen) label.gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Could not save English climate display.");
            Debug.Log("Mushroom climate updated: three ranges, 10-second growth and English display.");
            return;
        }
        if (scene.isDirty)
        {
            Debug.LogWarning("Mushroom greenhouse installer: save MainScene and run ARCANA/Garden/Install Mushroom Greenhouse.");
            return;
        }
        var logs = house.Find("woods");
        if (!logs || logs.childCount == 0)
            throw new InvalidOperationException("No logs found under GardenHouse/woods.");
        var mushroomTypes = new[]
        {
            MakeSpecies("黃菇", "mushroom_cibarius_3", "mightcap", 16, 22, 60, 70),
            MakeSpecies("藍菇", "mushroom_magic_2", "purifycap", 20, 24, 65, 75),
            MakeSpecies("紅菇", "mushroom_red_spotted_3", "shroomveil", 22, 28, 75, 80)
        };
        var shed = house.Cast<Transform>().Single(t => t.name.StartsWith("Mushroom_Grow_Shed", StringComparison.Ordinal));
        var shedBounds = BoundsOf(shed);

        var system = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(system, "Install Mushroom Greenhouse");
        system.transform.SetParent(house, false);
        var beds = logs.Cast<Transform>().OrderBy(t => t.name, StringComparer.Ordinal).Select((log, i) =>
        {
            var bounds = BoundsOf(log);
            var anchor = new GameObject("Log " + (i + 1)).transform;
            anchor.SetParent(system.transform, false);
            anchor.SetPositionAndRotation(new Vector3(bounds.center.x, bounds.max.y + .006f, bounds.center.z), Quaternion.identity);
            if (!log.GetComponentInChildren<Collider>())
            {
                var stand = new GameObject("Log support collider").transform;
                stand.SetParent(anchor, false);
                stand.position = bounds.center;
                stand.gameObject.AddComponent<BoxCollider>().size = bounds.size;
            }
            return new MushroomGreenhouse.Bed { anchor = anchor };
        }).ToArray();

        var console = new GameObject("Climate Regulator").transform;
        console.SetParent(system.transform, false);
        console.SetPositionAndRotation(new Vector3(shedBounds.center.x, shedBounds.min.y, shedBounds.center.z),
            shed.rotation * Quaternion.Euler(0, 180, 0));
        var wood = Paint("Regulator Walnut", new Color(.23f, .13f, .075f));
        var metal = Paint("Regulator Brass", new Color(.66f, .43f, .19f), .45f);
        var glass = Paint("Regulator Screen", new Color(.040f, .094f, .078f));
        var amber = Paint("Temperature Amber", new Color(.91f, .46f, .16f));
        var aqua = Paint("Humidity Teal", new Color(.13f, .59f, .58f));
        Shape(console, "Foot", PrimitiveType.Cube, new Vector3(0,.06f,0), new Vector3(.60f,.12f,.42f), wood);
        Shape(console, "Pedestal", PrimitiveType.Cube, new Vector3(0,.52f,0), new Vector3(.24f,.92f,.26f), wood);
        Shape(console, "Housing", PrimitiveType.Cube, new Vector3(0,1.18f,0), new Vector3(.75f,.50f,.22f), wood);
        Shape(console, "Brass bezel", PrimitiveType.Cube, new Vector3(0,1.18f,-.114f), new Vector3(.71f,.46f,.025f), metal, false);
        Shape(console, "Display", PrimitiveType.Cube, new Vector3(0,1.33f,-.131f), new Vector3(.65f,.16f,.015f), glass, false);
        var screen = Text(console, new Vector3(0,1.33f,-.143f), "", ClimateCharacterSize);
        MountDisplay(screen);
        var temperature = Dial(console, -.176f, "Temperature knob", amber, metal);
        var humidity = Dial(console, .176f, "Humidity knob", aqua, metal);
        system.AddComponent<MushroomGreenhouse>().Configure(mushroomTypes, beds, temperature, humidity, screen);

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save mushroom greenhouse to MainScene.");
        Debug.Log("Mushroom greenhouse installed: " + beds.Length + " logs, three species, two XR dials, screen at " + console.position.ToString("F2") + ".");
    }

    private static MushroomGreenhouse.Species MakeSpecies(string label, string model, string storageId, int lo, int hi, int dry, int wet)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Models + model + ".glb");
        if (!asset || !asset.GetComponentInChildren<Renderer>())
            throw new InvalidOperationException("Missing mushroom mesh: " + model);
        return new MushroomGreenhouse.Species
        {
            label = label, storageItemId = storageId, model = asset, temperature = new Vector2(lo, hi), humidity = new Vector2(dry, wet)
        };
    }

    private static Bounds BoundsOf(Transform item)
    {
        var renderers = item.GetComponentsInChildren<Renderer>();
        var bounds = renderers.First().bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }

    private static Material Paint(string name, Color color, float metallic = 0f)
    {
        if (!AssetDatabase.IsValidFolder(Art))
            AssetDatabase.CreateFolder("Assets/_ARCANA/Materials", "Garden");
        string path = Art + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;
        material = new Material(Shader.Find("Standard")) { color = color };
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Glossiness", .29f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Transform Shape(Transform parent, string name, PrimitiveType type, Vector3 position,
        Vector3 scale, Material material, bool solid = true)
    {
        var obj = GameObject.CreatePrimitive(type);
        obj.name = name;
        var t = obj.transform;
        t.SetParent(parent, false);
        t.localPosition = position;
        t.localScale = scale;
        obj.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (!solid) UnityEngine.Object.DestroyImmediate(obj.GetComponent<Collider>());
        return t;
    }

    private static TextMesh Text(Transform parent, Vector3 position, string value, float size)
    {
        var text = new GameObject("Display text").AddComponent<TextMesh>();
        text.transform.SetParent(parent, false);
        text.transform.localPosition = position;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.fontSize = 48;
        text.characterSize = size;
        text.color = new Color(.78f, 1f, .88f);
        text.richText = false;
        text.text = value;
        ApplyFont(text);
        return text;
    }

    private static void SetSpecies(SerializedProperty item, string label, int minT, int maxT, int minH, int maxH)
    {
        item.FindPropertyRelative("label").stringValue = label;
        item.FindPropertyRelative("temperature").vector2Value = new Vector2(minT, maxT);
        item.FindPropertyRelative("humidity").vector2Value = new Vector2(minH, maxH);
    }

    private static void MountDisplay(TextMesh screen)
    {
        if (screen.transform.parent.name == "Raised Climate Panel") return;
        var console = screen.transform.parent;
        var display = console.Find("Display");
        var metal = Paint("Regulator Brass", new Color(.66f, .43f, .19f), .45f);
        var wood = Paint("Regulator Walnut", new Color(.23f, .13f, .075f));

        var panel = new GameObject("Raised Climate Panel").transform;
        panel.SetParent(console, false);
        panel.localPosition = new Vector3(0f, 1.72f, 0f);
        Undo.RegisterCreatedObjectUndo(panel.gameObject, "Mount climate display");
        Shape(panel, "Panel casing", PrimitiveType.Cube, new Vector3(0,0,-.012f),
            new Vector3(.73f,.24f,.15f), wood);
        Shape(panel, "Panel bezel", PrimitiveType.Cube, new Vector3(0,0,-.090f),
            new Vector3(.69f,.205f,.015f), metal, false);
        foreach (float x in new[] { -.23f, .23f })
        {
            var support = Shape(console, "Panel support", PrimitiveType.Cube, new Vector3(x,1.52f,.024f),
                new Vector3(.033f,.27f,.055f), metal, false);
            Undo.RegisterCreatedObjectUndo(support.gameObject, "Mount climate display");
        }
        Undo.SetTransformParent(display, panel, "Mount climate display backing");
        display.localPosition = new Vector3(0,0,-.104f);
        display.localScale = new Vector3(.65f,.17f,.014f);
        Undo.SetTransformParent(screen.transform, panel, "Mount climate display text");
        screen.transform.localPosition = new Vector3(0,0,-.115f);
        ApplyPanelMaterial(screen);
    }

    private static void ApplyPanelMaterial(TextMesh screen)
    {
        const string path = Art + "/Climate Panel Display.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            var shader = Resources.Load<Shader>("Garden/ClimatePanelText");
            if (!shader) throw new InvalidOperationException("Climate panel text shader is missing.");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        var renderer = screen.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        var properties = new MaterialPropertyBlock();
        screen.font.RequestCharactersInTexture(screen.text, screen.fontSize, screen.fontStyle);
        var atlas = screen.font.material.mainTexture;
        if (atlas) properties.SetTexture("_MainTex", atlas);
        renderer.SetPropertyBlock(properties);
    }

    private static Font LoadDisplayFont()
    {
        var font = Resources.Load<Font>("Garden/NotoSansCJKtc-Regular");
        if (!font) throw new InvalidOperationException("Climate display font is missing.");
        return font;
    }

    private static void ApplyFont(TextMesh text)
    {
        var font = LoadDisplayFont();
        text.font = font;
        text.GetComponent<MeshRenderer>().sharedMaterial = font.material;
    }

    private static MushroomGreenhouse.Dial Dial(Transform console, float x, string name, Material accent, Material metal)
    {
        var root = new GameObject(name).transform;
        root.SetParent(console, false);
        root.localPosition = new Vector3(x,1.085f,-.151f);
        var dial = root.gameObject.AddComponent<XRSimpleInteractable>();
        var collider = root.gameObject.AddComponent<SphereCollider>();
        collider.radius = .077f;
        dial.colliders.Add(collider);
        var wheel = new GameObject("Wheel").transform;
        wheel.SetParent(root, false);
        var ring = Shape(wheel, "Brass ring", PrimitiveType.Cylinder, new Vector3(0,0,.005f), new Vector3(.147f,.018f,.147f), metal, false);
        ring.localRotation = Quaternion.Euler(90,0,0);
        var cap = Shape(wheel, "Grip", PrimitiveType.Cylinder, new Vector3(0,0,-.02f), new Vector3(.115f,.018f,.115f), accent, false);
        cap.localRotation = Quaternion.Euler(90,0,0);
        Shape(wheel, "Pointer", PrimitiveType.Cube, new Vector3(0,.035f,-.041f), new Vector3(.012f,.045f,.008f), metal, false);
        return new MushroomGreenhouse.Dial { target = dial, wheel = wheel };
    }
}
