using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Turns kelp entries that point at scene objects into real prefab assets (Assets/Prefabs/Kelp/*.prefab) and
/// re-assigns them on the Kelp Forest Spawner. Weights, rotations and the other entry settings are kept.
/// </summary>
public static class FixKelpPrefabs
{
    const string Dir = "Assets/Prefabs/Kelp";

    [MenuItem("Spearfish/Environment/Fix Kelp Prefabs (scene objects to assets)")]
    static void Fix()
    {
        var sp = Object.FindAnyObjectByType<KelpForestSpawner>();
        if (sp == null) { Debug.LogError("Fix Kelp Prefabs: no Kelp Forest Spawner in the scene."); return; }

        if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Prefabs", "Kelp");

        Undo.RecordObject(sp, "Fix Kelp Prefabs");
        int fixedCount = 0;
        foreach (var k in sp.kelpPrefabs)
        {
            if (k == null || k.prefab == null || !k.prefab.scene.IsValid()) continue;   // already a real asset

            var src = k.prefab;
            var copy = Object.Instantiate(src);
            copy.name = src.name;
            copy.transform.SetParent(null, true);
            copy.SetActive(true);
            if (PrefabUtility.IsPartOfPrefabInstance(copy))
                PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(copy), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            // Keep the size and rotation the scene object had; the position does not matter.
            copy.transform.SetPositionAndRotation(Vector3.zero, src.transform.rotation);
            copy.transform.localScale = src.transform.lossyScale;

            string path = AssetDatabase.GenerateUniqueAssetPath(Dir + "/" + src.name + ".prefab");
            var asset = PrefabUtility.SaveAsPrefabAsset(copy, path);
            Object.DestroyImmediate(copy);
            if (asset == null) { Debug.LogError("Fix Kelp Prefabs: could not save " + path); continue; }
            k.prefab = asset;
            fixedCount++;
            Debug.Log("Fix Kelp Prefabs: saved " + path);
        }

        EditorUtility.SetDirty(sp);
        if (fixedCount > 0) EditorSceneManager.MarkSceneDirty(sp.gameObject.scene);
        AssetDatabase.SaveAssets();
        Debug.Log(fixedCount > 0
            ? "Fix Kelp Prefabs: replaced " + fixedCount + " scene object(s) with prefab assets. Save the scene (Ctrl+S)."
            : "Fix Kelp Prefabs: nothing to fix, every kelp entry is already a prefab asset.");
    }
}
