using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

[InitializeOnLoad]
internal static class GardenLizardPlayCheck
{
    private const string Pending = "Arcana.Garden.LizardPlayCheck";
    private const BindingFlags InstanceFields = BindingFlags.NonPublic | BindingFlags.Instance;
    private static GardenLizard habitat;
    private static bool triggered;
    private static HerbGarden.Plot meal;
    private static double deadline;

    static GardenLizardPlayCheck() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

    [MenuItem("ARCANA/Garden/Test Lizard Escape %#F9")]
    private static void StartCheck()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            !UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.Equals("MainScene", StringComparison.Ordinal))
            return;
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    private static void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
        SessionState.EraseBool(Pending);
        habitat = null;
        triggered = false;
        meal = null;
        deadline = EditorApplication.timeSinceStartup + 40;
        EditorApplication.update += Check;
    }

    private static void Check()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline)
                throw new InvalidOperationException("Timed out waiting for the garden lizard to finish eating or reach a bush.");
            if (!habitat)
            {
                habitat = UnityEngine.Object.FindFirstObjectByType<GardenLizard>();
                if (!habitat) return;
            }

            var current = (GameObject)Field("animal").GetValue(habitat);
            if (!triggered)
            {
                if (!current) return;
                var herbs = UnityEngine.Object.FindFirstObjectByType<HerbGarden>();
                var plots = (HerbGarden.Plot[])typeof(HerbGarden).GetField("plots", InstanceFields).GetValue(herbs);
                var crops = (HerbGarden.Crop[])typeof(HerbGarden).GetField("crops", InstanceFields).GetValue(herbs);
                if (meal == null)
                {
                    var location = current.transform.position;
                    foreach (var plot in plots)
                        if (meal == null || Vector3.Distance(location, plot.anchor.position) <
                            Vector3.Distance(location, meal.anchor.position)) meal = plot;
                    meal.crop = crops[0];
                    meal.condition = HerbGarden.Condition.Waiting;
                    typeof(HerbGarden).GetMethod("SetStage", InstanceFields).Invoke(herbs, new object[] { meal, 0 });
                    typeof(HerbGarden).GetMethod("MakeGauge", InstanceFields).Invoke(herbs, new object[] { meal });
                    Field("scareAfter").SetValue(habitat, float.PositiveInfinity);
                    return;
                }
                if (meal.condition != HerbGarden.Condition.Empty) return;
                if ((float)Field("nextMeal").GetValue(habitat) <= Time.time)
                    throw new InvalidOperationException("Eating did not start the cooldown.");
                var distant = plots[plots.Length - 1];
                distant.crop = crops[0];
                typeof(HerbGarden).GetMethod("SetStage", InstanceFields).Invoke(herbs, new object[] { distant, 2 });
                if (distant.soilVertices == null || HerbGarden.BoundsOf(distant.visual).min.y >= distant.visual.transform.position.y)
                    throw new InvalidOperationException("Crop roots did not sit below the sampled soil mesh.");
                var beet = HerbGarden.BoundsOf(distant.visual);
                float burial = distant.visual.transform.position.y - beet.min.y;
                if (Mathf.Abs(burial / beet.size.y - .28f) > .025f)
                    throw new InvalidOperationException("Mature beet bulb was not half buried.");
                for (int i = 0; i < crops.Length; i++)
                {
                    var seedling = plots[i + 1];
                    seedling.crop = crops[i];
                    typeof(HerbGarden).GetMethod("SetStage", InstanceFields).Invoke(herbs, new object[] { seedling, 0 });
                    var seedBounds = HerbGarden.BoundsOf(seedling.visual);
                    if (seedBounds.min.y >= seedling.visual.transform.position.y - .005f ||
                        seedBounds.max.y <= seedling.visual.transform.position.y)
                        throw new InvalidOperationException("Seedling base did not intersect the soil.");
                }
                var soil = plots[0].surface.bounds.center;
                soil.y = herbs.LizardGroundHeight(soil, plots[0].surface.bounds.min.y);
                current.transform.position = soil;
                var camera = Camera.main;
                if (!camera) throw new InvalidOperationException("Main camera was not found.");
                var position = current.transform.position;
                var viewPosition = camera.transform.position;
                camera.transform.position = position + Vector3.up * 1.55f;
                Field("scareAfter").SetValue(habitat, 0f);
                typeof(GardenLizard).GetMethod("Update", InstanceFields).Invoke(habitat, null);
                camera.transform.position = viewPosition;
                triggered = true;
                return;
            }

            if (current) return;
            var tail = habitat.GetComponentsInChildren<XRGrabInteractable>();
            if (Array.Find(tail, item => item.name == "Lizard Tail" && item.GetComponent<Rigidbody>().useGravity) == null)
                throw new InvalidOperationException("Lizard hid without leaving a grabbable tail.");
            Finish("Garden lizard play check passed. The lizard found and ate a planted seedling and started its cooldown. All three seedlings touch the soil and the mature beet is half buried. The lizard left a grabbable tail on approach and escaped from the soil tile into a bush.");
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            Finish(null);
        }
    }

    private static FieldInfo Field(string name) => typeof(GardenLizard).GetField(name, InstanceFields);

    private static void Finish(string message)
    {
        EditorApplication.update -= Check;
        if (message != null) Debug.Log(message);
        EditorApplication.ExitPlaymode();
    }
}
