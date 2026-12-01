using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Spearfish > Make Reefs Denser: more reefs, bigger reefs, more coral per reef, tighter spacing, and much bigger fan corals.
/// Only changes numbers on the CoralReefSpawner in the open scene (Ctrl+Z undoes it). Afterwards you can still tune
/// everything in the Inspector. Nothing is saved automatically.
/// </summary>
public static class ReefDensity
{
    const string FanPrefabFolder = "Assets/Imported Assets/Fan Coral/Prefabs";

    [MenuItem("Spearfish/Make Reefs Denser")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Fail("Exit Play mode first, then run this again."); return; }
        var s = Object.FindFirstObjectByType<CoralReefSpawner>(FindObjectsInactive.Include);
        if (s == null) { Fail("There is no CoralReefSpawner in the open scene."); return; }

        Undo.RecordObject(s, "Make reefs denser");

        // More and bigger reefs
        s.minimumPlateauCoverage = 0.6f;
        s.maximumPlateauCoverage = 0.9f;
        s.minimumFlatReefCount = 7;
        s.maximumFlatReefCount = 14;
        s.minimumFlatReefRadius = 10f;
        s.maximumFlatReefRadius = 24f;

        // Packed closer (how many coral per reef is set by the density sliders on the spawner)
        s.minimumSpacing = 0.5f;
        s.maximumSpacing = 1.3f;
        s.centerBias = 0.8f;      // a little less bunched in the middle so the edges fill in too
        s.edgeRoughness = 0.4f;

        // Undo of an earlier version of this menu: it moved the small (1.2 m) corals onto plateaus and raised their weight.
        // If that happened, put them back to flat-ground only at weight 3. Does nothing otherwise.
        int restored = 0;
        if (s.corals != null)
        {
            foreach (var e in s.corals)
            {
                if (e == null || e.prefab == null) continue;
                if (Mathf.Approximately(e.targetSizeMeters, 1.2f) && e.spawnsOn == CoralReefSpawner.Zone.Both && Mathf.Approximately(e.spawnWeight, 5f))
                {
                    e.spawnsOn = CoralReefSpawner.Zone.FlatGround;
                    e.spawnWeight = 3f;
                    restored++;
                }
            }
        }

        // Fan corals a lot bigger
        int fans = 0;
        if (s.corals != null)
        {
            foreach (var e in s.corals)
            {
                if (e == null || e.prefab == null) continue;
                if (!AssetDatabase.GetAssetPath(e.prefab).StartsWith(FanPrefabFolder)) continue;
                e.targetSizeMeters = 6f;
                e.spacingMultiplier = 1.6f;
                e.spawnWeight = 0.7f;
                fans++;
            }
        }

        EditorUtility.SetDirty(s);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        string msg = $"Reefs: plateau reefs at 60-90% coverage, 7-14 flat reefs of 10-24 m radius.\n" +
                     $"Coral spacing 0.5-1.3 m.\n" +
                     $"Fan corals: {fans} entries set to 6 m (was 1.8-2.5 m).\n\n" +
                     "The scene has unsaved changes. Press Play to look, then Ctrl+S to keep it.";
        Debug.Log("ReefDensity: " + msg.Replace("\n\n", "\n"));
        EditorUtility.DisplayDialog("Reefs denser", msg, "OK");
    }

    static void Fail(string m)
    {
        Debug.LogError("ReefDensity: " + m);
        EditorUtility.DisplayDialog("Make reefs denser", m, "OK");
    }
}
