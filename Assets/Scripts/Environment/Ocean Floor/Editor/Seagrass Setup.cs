using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Spearfish > Set Up Seagrass Meadows: adds a "Seagrass Meadows" object with a SeagrassMeadowSpawner to the open scene,
/// hooks it to your ocean floor, and gives it the seaweed prefab. Safe to run more than once (it reuses the existing object).
/// Nothing is saved automatically. Ctrl+Z undoes the scene change.
/// </summary>
public static class SeagrassSetup
{
    const string SeaweedPrefab = "Assets/Imported Assets/Reef Seaweed/Prefabs/ReefSeaweed.prefab";
    const string SeaweedFbx = "Assets/Imported Assets/Reef Seaweed/source/seaweed02.fbx";

    [MenuItem("Spearfish/Set Up Seagrass Meadows")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Fail("Exit Play mode first, then run this again."); return; }

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SeaweedPrefab);
        if (prefab == null) { Fail("Couldn't find the seaweed prefab at:\n" + SeaweedPrefab + "\n\nRun Spearfish > Update Reef Spawner once, or tell me and I'll rebuild it."); return; }

        // The meadow spawner merges the prefab's meshes at runtime, so the model must be readable.
        var importer = AssetImporter.GetAtPath(SeaweedFbx) as ModelImporter;
        string note = "";
        if (importer != null && !importer.isReadable)
        {
            importer.isReadable = true;
            importer.SaveAndReimport();
            note = "Turned on Read/Write for the seaweed model (needed to merge its meshes).\n";
        }

        var floor = Object.FindFirstObjectByType<RandomOceanFloor>(FindObjectsInactive.Include);
        Terrain terrain = floor != null ? floor.GetComponent<Terrain>() : Object.FindFirstObjectByType<Terrain>(FindObjectsInactive.Include);
        if (terrain == null) { Fail("Couldn't find the ocean floor Terrain in the open scene."); return; }

        var spawner = Object.FindFirstObjectByType<SeagrassMeadowSpawner>(FindObjectsInactive.Include);
        string created = "Reused the existing Seagrass Meadows object.\n";
        if (spawner == null)
        {
            var go = new GameObject("Seagrass Meadows");
            Undo.RegisterCreatedObjectUndo(go, "Set up seagrass meadows");
            spawner = Undo.AddComponent<SeagrassMeadowSpawner>(go);
            created = "Created a Seagrass Meadows object.\n";
        }
        else Undo.RecordObject(spawner, "Set up seagrass meadows");

        spawner.oceanFloor = terrain;
        spawner.floorGenerator = floor;
        if (spawner.plants == null) spawner.plants = new System.Collections.Generic.List<SeagrassMeadowSpawner.PlantEntry>();
        bool has = spawner.plants.Exists(p => p != null && p.prefab == prefab);
        if (!has)
            spawner.plants.Add(new SeagrassMeadowSpawner.PlantEntry { prefab = prefab, spawnWeight = 1f, sizeMultiplier = 1f });

        EditorUtility.SetDirty(spawner);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        string msg = created + note + (has ? "" : "Added the seaweed to the plant list.\n") +
                     "\nPress Play to see the meadows. The scene has unsaved changes: press Ctrl+S to keep them.";
        Debug.Log("SeagrassSetup: " + msg.Replace("\n\n", "\n"));
        EditorUtility.DisplayDialog("Seagrass meadows", msg, "OK");
    }

    static void Fail(string msg)
    {
        Debug.LogError("SeagrassSetup: " + msg);
        EditorUtility.DisplayDialog("Seagrass meadows", msg, "OK");
    }
}
