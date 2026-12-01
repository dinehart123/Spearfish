using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Spearfish > Corals Grow Everywhere: sets every coral in the reef spawner to "Both", so every kind can
/// spawn on plateau reefs and flat-ground reefs. Only changes "Spawns On". Ctrl+Z undoes it. Nothing is saved automatically.
/// </summary>
public static class ReefAllZones
{
    [MenuItem("Spearfish/Corals Grow Everywhere")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Corals grow everywhere", "Exit Play mode first, then run this again.", "OK");
            return;
        }
        var s = Object.FindFirstObjectByType<CoralReefSpawner>(FindObjectsInactive.Include);
        if (s == null || s.corals == null)
        {
            EditorUtility.DisplayDialog("Corals grow everywhere", "There is no CoralReefSpawner in the open scene.", "OK");
            return;
        }

        Undo.RecordObject(s, "Corals grow everywhere");
        int changed = 0;
        foreach (var e in s.corals)
        {
            if (e == null || e.spawnsOn == CoralReefSpawner.Zone.Both) continue;
            e.spawnsOn = CoralReefSpawner.Zone.Both;
            changed++;
        }
        EditorUtility.SetDirty(s);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        string msg = $"Changed {changed} coral(s) to spawn on plateaus and flat ground. All {s.corals.Count} corals are now set to Both.\n\nThe scene has unsaved changes. Press Ctrl+S to keep it.";
        Debug.Log("ReefAllZones: " + msg.Replace("\n\n", "\n"));
        EditorUtility.DisplayDialog("Corals grow everywhere", msg, "OK");
    }
}
